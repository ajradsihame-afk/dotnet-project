using Hotel.Core.Common;
using Hotel.Core.Entities;
using Hotel.Data.Extensions;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace Hotel.Data.Services;

public class ClientService
{
    private readonly HotelDbContext _db;
    public ClientService(HotelDbContext db) => _db = db;

    public Task<PagedResult<Client>> GetPagedAsync(
        string? search, string? sortBy, bool desc, int page, int pageSize, string? city = null)
    {
        var q = _db.Clients.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
            q = q.Where(c => c.FirstName.Contains(search) || c.LastName.Contains(search)
                          || (c.Phone != null && c.Phone.Contains(search)));

        // Filtre par ville (ajout pour le back-office)
        if (!string.IsNullOrWhiteSpace(city))
            q = q.Where(c => c.City == city);

        q = (sortBy, desc) switch
        {
            ("LastName", false) => q.OrderBy(c => c.LastName),
            ("LastName", true)  => q.OrderByDescending(c => c.LastName),
            ("City", false)     => q.OrderBy(c => c.City),
            ("City", true)      => q.OrderByDescending(c => c.City),
            ("FirstName", false) => q.OrderBy(c => c.FirstName),
            ("FirstName", true)  => q.OrderByDescending(c => c.FirstName),
            ("Country", false)   => q.OrderBy(c => c.Country),
            ("Country", true)    => q.OrderByDescending(c => c.Country),
            ("CreatedAt", false) => q.OrderBy(c => c.CreatedAt),
            _                   => q.OrderByDescending(c => c.CreatedAt)
        };

        return q.ToPagedAsync(page, pageSize);
    }

    /// <summary>Liste des villes connues (pour le filtre du back-office).</summary>
    public Task<List<string>> GetCitiesAsync() =>
        _db.Clients.Where(c => c.City != null && c.City != "").Select(c => c.City!).Distinct().OrderBy(c => c).ToListAsync();

    public Task<Client?> GetByIdAsync(int id) => _db.Clients.FindAsync(id).AsTask();

    public async Task AddAsync(Client c)
    {
        _db.Clients.Add(c);
        await _db.SaveChangesAsync();
        Log.Information("Client ajouté : {Name}", $"{c.FirstName} {c.LastName}");
    }

    public async Task UpdateAsync(Client c)
    {
        _db.Clients.Update(c);
        await _db.SaveChangesAsync();
        Log.Information("Client modifié : {Id}", c.Id);
    }

    public async Task DeleteAsync(int id)
    {
        var c = await _db.Clients.FindAsync(id);
        if (c == null) return;
        // Un client qui a des réservations ne peut pas être supprimé
        if (await _db.Reservations.AnyAsync(r => r.ClientId == id))
            throw new InvalidOperationException("Ce client a des réservations : suppression impossible.");
        _db.Clients.Remove(c);
        await _db.SaveChangesAsync();
        Log.Information("Client supprimé : {Id}", id);
    }
}