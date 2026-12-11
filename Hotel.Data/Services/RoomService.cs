using Hotel.Core.Common;
using Hotel.Core.Entities;
using Hotel.Core.Enums;
using Hotel.Data.Extensions;
using Hotel.Data.Models;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace Hotel.Data.Services;

/// <summary>Gestion des chambres et de leur disponibilité.</summary>
public class RoomService
{
    /// <summary>Statuts de réservation qui bloquent une chambre.</summary>
    internal static readonly ReservationStatus[] Blocking =
        { ReservationStatus.Pending, ReservationStatus.Confirmed, ReservationStatus.CheckedIn };

    private readonly HotelDbContext _db;
    public RoomService(HotelDbContext db) => _db = db;

    public Task<PagedResult<Room>> GetPagedAsync(string? search, int? roomTypeId, RoomStatus? status, int? floor,
        string? sortBy, bool desc, int page, int pageSize)
    {
        var q = _db.Rooms.AsNoTracking().Include(r => r.RoomType).AsQueryable();
        if (!string.IsNullOrWhiteSpace(search)) q = q.Where(r => r.Number.Contains(search));
        if (roomTypeId.HasValue) q = q.Where(r => r.RoomTypeId == roomTypeId.Value);
        if (status.HasValue) q = q.Where(r => r.Status == status.Value);
        if (floor.HasValue) q = q.Where(r => r.Floor == floor.Value);

        q = (sortBy, desc) switch
        {
            ("Floor", false)  => q.OrderBy(r => r.Floor).ThenBy(r => r.Number),
            ("Floor", true)   => q.OrderByDescending(r => r.Floor).ThenBy(r => r.Number),
            ("Number", true)  => q.OrderByDescending(r => r.Number),
            ("Status", false) => q.OrderBy(r => r.Status),
            ("Status", true)  => q.OrderByDescending(r => r.Status),
            _                 => q.OrderBy(r => r.Number)
        };
        return q.ToPagedAsync(page, pageSize);
    }

    public async Task AddAsync(string number, int floor, int roomTypeId, RoomStatus status)
    {
        number = number.Trim();
        if (number.Length == 0) throw new InvalidOperationException("Le numéro est obligatoire.");
        if (floor < 0) throw new InvalidOperationException("L'étage ne peut pas être négatif.");
        if (await _db.Rooms.AnyAsync(r => r.Number == number)) throw new InvalidOperationException("Ce numéro de chambre existe déjà.");
        _db.Rooms.Add(new Room { Number = number, Floor = floor, RoomTypeId = roomTypeId, Status = status });
        await _db.SaveChangesAsync();
        Log.Information("Chambre ajoutée : {Number}", number);
    }

    public async Task UpdateAsync(int id, string number, int floor, int roomTypeId, RoomStatus status)
    {
        number = number.Trim();
        var r = await _db.Rooms.FindAsync(id) ?? throw new InvalidOperationException("Chambre introuvable.");
        if (number.Length == 0) throw new InvalidOperationException("Le numéro est obligatoire.");
        if (await _db.Rooms.AnyAsync(x => x.Number == number && x.Id != id)) throw new InvalidOperationException("Ce numéro de chambre existe déjà.");
        if (status == RoomStatus.Maintenance && await HasUpcomingReservationsAsync(id))
            throw new InvalidOperationException("Cette chambre a des réservations actives à venir : déplacez-les avant de la mettre en maintenance.");
        r.Number = number; r.Floor = floor; r.RoomTypeId = roomTypeId; r.Status = status;
        await _db.SaveChangesAsync();
        Log.Information("Chambre {Id} modifiée (statut {Status})", id, status);
    }

    private Task<bool> HasUpcomingReservationsAsync(int roomId)
    {
        var today = DateTime.Today; var blocking = Blocking;
        return _db.Reservations.AnyAsync(x => x.RoomId == roomId && blocking.Contains(x.Status) && x.CheckOut > today);
    }

    public async Task DeleteAsync(int id)
    {
        var r = await _db.Rooms.Include(x => x.Reservations).FirstOrDefaultAsync(x => x.Id == id);
        if (r == null) return;
        if (r.Reservations.Any()) throw new InvalidOperationException("Cette chambre a un historique de réservations : mettez-la en maintenance plutôt que de la supprimer.");
        _db.Rooms.Remove(r);
        await _db.SaveChangesAsync();
        Log.Information("Chambre supprimée : {Id}", id);
    }

    // ---------------- Disponibilité ----------------

    /// <summary>Vrai si aucune réservation active ne chevauche [from, to[ et que la chambre n'est pas en maintenance.</summary>
    internal static async Task<bool> IsFreeAsync(HotelDbContext db, int roomId, DateTime from, DateTime to, int? excludeReservationId = null)
    {
        var blocking = Blocking;
        var room = await db.Rooms.AsNoTracking().FirstOrDefaultAsync(r => r.Id == roomId);
        if (room == null || room.Status == RoomStatus.Maintenance) return false;
        return !await db.Reservations.AnyAsync(x => x.RoomId == roomId && blocking.Contains(x.Status)
            && (excludeReservationId == null || x.Id != excludeReservationId)
            && x.CheckIn < to && x.CheckOut > from);
    }

    public Task<List<Room>> GetFreeRoomsAsync(DateTime from, DateTime to, int? excludeReservationId = null, int? roomTypeId = null)
    {
        var blocking = Blocking;
        return _db.Rooms.AsNoTracking().Include(r => r.RoomType)
            .Where(r => r.Status != RoomStatus.Maintenance
                && (roomTypeId == null || r.RoomTypeId == roomTypeId)
                && !r.Reservations.Any(x => blocking.Contains(x.Status)
                    && (excludeReservationId == null || x.Id != excludeReservationId)
                    && x.CheckIn < to && x.CheckOut > from))
            .OrderBy(r => r.Number).ToListAsync();
    }

    /// <summary>État de chaque chambre sur une période (planning de disponibilité).</summary>
    public async Task<List<RoomAvailability>> GetAvailabilityAsync(DateTime from, DateTime to, int? roomTypeId = null)
    {
        if (to <= from) throw new InvalidOperationException("La date de fin doit être postérieure à la date de début.");
        var blocking = Blocking;
        var rooms = await _db.Rooms.AsNoTracking().Include(r => r.RoomType)
            .Where(r => roomTypeId == null || r.RoomTypeId == roomTypeId).OrderBy(r => r.Number).ToListAsync();
        var conflicts = await _db.Reservations.AsNoTracking().Include(r => r.Client)
            .Where(x => blocking.Contains(x.Status) && x.CheckIn < to && x.CheckOut > from).ToListAsync();

        return rooms.Select(r =>
        {
            var c = conflicts.Where(x => x.RoomId == r.Id).OrderBy(x => x.CheckIn).FirstOrDefault();
            var a = new RoomAvailability
            {
                RoomId = r.Id, Number = r.Number, Floor = r.Floor, TypeName = r.RoomType.Name, PricePerNight = r.RoomType.PricePerNight
            };
            if (r.Status == RoomStatus.Maintenance) a.State = "Maintenance";
            else if (c != null)
            {
                a.State = "Occupée"; a.Reference = c.Reference;
                a.ClientName = $"{c.Client.FirstName} {c.Client.LastName}";
                a.Period = $"{c.CheckIn:dd/MM/yyyy} → {c.CheckOut:dd/MM/yyyy}";
            }
            return a;
        }).ToList();
    }
}
