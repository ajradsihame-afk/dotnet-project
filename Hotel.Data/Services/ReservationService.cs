using System.Data;
using Hotel.Core.Common;
using Hotel.Core.Entities;
using Hotel.Core.Enums;
using Hotel.Data.Extensions;
using Hotel.Data.Models;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace Hotel.Data.Services;

/// <summary>Gestion et suivi des réservations (back-office).</summary>
public class ReservationService
{
    /// <summary>Workflow : statut actuel → statuts autorisés.</summary>
    public static readonly Dictionary<ReservationStatus, ReservationStatus[]> Transitions = new()
    {
        [ReservationStatus.Pending]    = new[] { ReservationStatus.Confirmed, ReservationStatus.Cancelled },
        [ReservationStatus.Confirmed]  = new[] { ReservationStatus.CheckedIn, ReservationStatus.Cancelled },
        [ReservationStatus.CheckedIn]  = new[] { ReservationStatus.CheckedOut },
        [ReservationStatus.CheckedOut] = Array.Empty<ReservationStatus>(),
        [ReservationStatus.Cancelled]  = Array.Empty<ReservationStatus>()
    };

    private readonly HotelDbContext _db;
    public ReservationService(HotelDbContext db) => _db = db;

    internal static ReservationRow ToRow(Reservation r) => new()
    {
        Id = r.Id, Reference = r.Reference, ClientId = r.ClientId,
        ClientName = $"{r.Client.FirstName} {r.Client.LastName}",
        RoomId = r.RoomId, RoomNumber = r.Room.Number, RoomType = r.Room.RoomType.Name,
        CheckIn = r.CheckIn, CheckOut = r.CheckOut, Nights = (r.CheckOut.Date - r.CheckIn.Date).Days,
        Guests = r.Guests, Total = r.TotalAmount, Paid = r.Payments.Sum(p => p.Amount), Status = r.Status
    };

    internal IQueryable<Reservation> Full() => _db.Reservations.AsNoTracking()
        .Include(r => r.Client).Include(r => r.Room).ThenInclude(r => r.RoomType).Include(r => r.Payments);

    // ---------------- Liste : recherche, filtre, tri, pagination ----------------

    public async Task<PagedResult<ReservationRow>> GetPagedAsync(string? search, ReservationStatus? status,
        DateTime? from, DateTime? to, string? sortBy, bool desc, int page, int pageSize)
    {
        var q = Full();
        if (!string.IsNullOrWhiteSpace(search))
            q = q.Where(r => r.Reference.Contains(search) || r.Client.FirstName.Contains(search)
                          || r.Client.LastName.Contains(search) || r.Room.Number.Contains(search));
        if (status.HasValue) q = q.Where(r => r.Status == status.Value);
        if (from.HasValue) q = q.Where(r => r.CheckIn >= from.Value.Date);
        if (to.HasValue) q = q.Where(r => r.CheckIn <= to.Value.Date);

        q = (sortBy, desc) switch
        {
            ("Reference", false) => q.OrderBy(r => r.Reference),
            ("Reference", true)  => q.OrderByDescending(r => r.Reference),
            ("CheckIn", false)   => q.OrderBy(r => r.CheckIn),
            ("CheckIn", true)    => q.OrderByDescending(r => r.CheckIn),
            ("Total", false)     => q.OrderBy(r => r.TotalAmount),
            ("Total", true)      => q.OrderByDescending(r => r.TotalAmount),
            ("ClientName", false) => q.OrderBy(r => r.Client.LastName),
            ("ClientName", true)  => q.OrderByDescending(r => r.Client.LastName),
            ("Status", false)    => q.OrderBy(r => r.Status),
            ("Status", true)     => q.OrderByDescending(r => r.Status),
            _                    => q.OrderByDescending(r => r.CreatedAt)
        };
        var paged = await q.ToPagedAsync(page, pageSize);
        return new PagedResult<ReservationRow>
        {
            Items = paged.Items.Select(ToRow).ToList(), TotalCount = paged.TotalCount, Page = paged.Page, PageSize = paged.PageSize
        };
    }

    /// <summary>Réservations non annulées ayant un solde à payer (pour la saisie d'un paiement).</summary>
    public async Task<List<ReservationRow>> GetOpenForPaymentAsync()
    {
        var list = await Full().Where(r => r.Status != ReservationStatus.Cancelled)
            .OrderByDescending(r => r.CreatedAt).ToListAsync();
        return list.Select(ToRow).Where(r => r.Balance > 0).ToList();
    }

    public Task<List<Client>> GetClientsAsync() =>
        _db.Clients.AsNoTracking().OrderBy(c => c.LastName).ThenBy(c => c.FirstName).ToListAsync();

    // ---------------- Partie Mohssine : front-office et bon de réservation ----------------

    /// <summary>Réservations d'un client (page « Mes réservations » du site web).</summary>
    public async Task<List<ReservationRow>> GetByClientAsync(int clientId)
    {
        var list = await Full().Where(r => r.ClientId == clientId)
            .OrderByDescending(r => r.CheckIn).ToListAsync();
        return list.Select(ToRow).ToList();
    }

    /// <summary>Une réservation avec tout ce qu'il faut pour le bon PDF et l'e-mail (client, e-mail, chambre, paiements).</summary>
    public Task<Reservation?> GetDetailsAsync(int id) => _db.Reservations.AsNoTracking()
        .Include(r => r.Client).ThenInclude(c => c.User)
        .Include(r => r.Room).ThenInclude(r => r.RoomType)
        .Include(r => r.Payments)
        .FirstOrDefaultAsync(r => r.Id == id);

    // ---------------- Création / modification ----------------

    private static void ValidateDates(DateTime checkIn, DateTime checkOut)
    {
        if (checkOut.Date <= checkIn.Date) throw new InvalidOperationException("La date de départ doit être postérieure à la date d'arrivée.");
        if ((checkOut.Date - checkIn.Date).Days > 90) throw new InvalidOperationException("Séjour limité à 90 nuits.");
    }

    public async Task<Reservation> CreateAsync(int clientId, int roomId, DateTime checkIn, DateTime checkOut, int guests,
                                              ReservationStatus status = ReservationStatus.Confirmed)
    {
        ValidateDates(checkIn, checkOut);
        checkIn = checkIn.Date; checkOut = checkOut.Date;
        if (!await _db.Clients.AnyAsync(c => c.Id == clientId)) throw new InvalidOperationException("Client introuvable.");
        var room = await _db.Rooms.Include(r => r.RoomType).FirstOrDefaultAsync(r => r.Id == roomId)
                   ?? throw new InvalidOperationException("Chambre introuvable.");
        if (guests < 1 || guests > room.RoomType.Capacity)
            throw new InvalidOperationException($"Cette chambre accueille de 1 à {room.RoomType.Capacity} personne(s).");

        await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        if (!await RoomService.IsFreeAsync(_db, roomId, checkIn, checkOut))
            throw new InvalidOperationException("Cette chambre n'est pas disponible sur la période choisie.");

        var r = new Reservation
        {
            Reference = await NewReferenceAsync(), ClientId = clientId, RoomId = roomId,
            CheckIn = checkIn, CheckOut = checkOut, Guests = guests,
            TotalAmount = (checkOut - checkIn).Days * room.RoomType.PricePerNight,
            Status = status   // Confirmed depuis le back-office, Pending depuis le site web
        };
        _db.Reservations.Add(r);
        await _db.SaveChangesAsync();
        await tx.CommitAsync();
        Log.Information("Réservation {Ref} créée ({Status}) : chambre {Room}, {In:d} → {Out:d}", r.Reference, status, room.Number, checkIn, checkOut);
        return r;
    }

    public async Task UpdateAsync(int id, int roomId, DateTime checkIn, DateTime checkOut, int guests)
    {
        ValidateDates(checkIn, checkOut);
        checkIn = checkIn.Date; checkOut = checkOut.Date;
        var r = await _db.Reservations.FindAsync(id) ?? throw new InvalidOperationException("Réservation introuvable.");
        if (r.Status is not (ReservationStatus.Pending or ReservationStatus.Confirmed))
            throw new InvalidOperationException("Seules les réservations en attente ou confirmées peuvent être modifiées.");
        var room = await _db.Rooms.Include(x => x.RoomType).FirstOrDefaultAsync(x => x.Id == roomId)
                   ?? throw new InvalidOperationException("Chambre introuvable.");
        if (guests < 1 || guests > room.RoomType.Capacity)
            throw new InvalidOperationException($"Cette chambre accueille de 1 à {room.RoomType.Capacity} personne(s).");

        await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        if (!await RoomService.IsFreeAsync(_db, roomId, checkIn, checkOut, id))
            throw new InvalidOperationException("Cette chambre n'est pas disponible sur la période choisie.");

        r.RoomId = roomId; r.CheckIn = checkIn; r.CheckOut = checkOut; r.Guests = guests;
        r.TotalAmount = (checkOut - checkIn).Days * room.RoomType.PricePerNight;
        await _db.SaveChangesAsync();
        await tx.CommitAsync();
        Log.Information("Réservation {Ref} modifiée", r.Reference);
    }

    // ---------------- Suivi : changement de statut ----------------

    public async Task ChangeStatusAsync(int id, ReservationStatus newStatus)
    {
        var r = await _db.Reservations.Include(x => x.Room).FirstOrDefaultAsync(x => x.Id == id)
                ?? throw new InvalidOperationException("Réservation introuvable.");
        if (!Transitions[r.Status].Contains(newStatus))
            throw new InvalidOperationException($"Passage impossible : « {FrLabels.Status(r.Status)} » → « {FrLabels.Status(newStatus)} ».");

        if (newStatus == ReservationStatus.CheckedIn)
        {
            if (r.Room.Status == RoomStatus.Maintenance) throw new InvalidOperationException("La chambre est en maintenance.");
            r.Room.Status = RoomStatus.Occupied;
        }
        else if (newStatus == ReservationStatus.CheckedOut && r.Room.Status == RoomStatus.Occupied)
            r.Room.Status = RoomStatus.Available;

        var old = r.Status;
        r.Status = newStatus;
        await _db.SaveChangesAsync();
        Log.Information("Réservation {Ref} : {Old} → {New}", r.Reference, old, newStatus);
    }

    public async Task DeleteAsync(int id)
    {
        var r = await _db.Reservations.Include(x => x.Payments).FirstOrDefaultAsync(x => x.Id == id);
        if (r == null) return;
        if (r.Status != ReservationStatus.Cancelled) throw new InvalidOperationException("Annulez d'abord la réservation avant de la supprimer.");
        if (r.Payments.Any()) throw new InvalidOperationException("Cette réservation a des paiements enregistrés : suppression impossible.");
        _db.Reservations.Remove(r);
        await _db.SaveChangesAsync();
        Log.Information("Réservation supprimée : {Ref}", r.Reference);
    }

    private async Task<string> NewReferenceAsync()
    {
        const string chars = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        while (true)
        {
            var suffix = new string(Enumerable.Range(0, 5).Select(_ => chars[Random.Shared.Next(chars.Length)]).ToArray());
            var reference = $"RES-{DateTime.UtcNow:yyMMdd}-{suffix}";
            if (!await _db.Reservations.AnyAsync(x => x.Reference == reference)) return reference;
        }
    }
}
