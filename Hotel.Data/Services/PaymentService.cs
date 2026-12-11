using Hotel.Core.Common;
using Hotel.Core.Entities;
using Hotel.Core.Enums;
using Hotel.Data.Extensions;
using Hotel.Data.Models;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace Hotel.Data.Services;

/// <summary>Gestion des paiements rattachés aux réservations.</summary>
public class PaymentService
{
    private readonly HotelDbContext _db;
    public PaymentService(HotelDbContext db) => _db = db;

    private IQueryable<Payment> Filtered(string? search, PaymentMethod? method, DateTime? from, DateTime? to)
    {
        var q = _db.Payments.AsNoTracking().Include(p => p.Reservation).ThenInclude(r => r.Client).AsQueryable();
        if (!string.IsNullOrWhiteSpace(search))
            q = q.Where(p => p.Reservation.Reference.Contains(search)
                          || p.Reservation.Client.FirstName.Contains(search) || p.Reservation.Client.LastName.Contains(search));
        if (method.HasValue) q = q.Where(p => p.Method == method.Value);
        if (from.HasValue) q = q.Where(p => p.PaidAt >= from.Value.Date);
        if (to.HasValue) { var end = to.Value.Date.AddDays(1); q = q.Where(p => p.PaidAt < end); }
        return q;
    }

    public async Task<PagedResult<PaymentRow>> GetPagedAsync(string? search, PaymentMethod? method, DateTime? from, DateTime? to,
        string? sortBy, bool desc, int page, int pageSize)
    {
        var q = Filtered(search, method, from, to);
        q = (sortBy, desc) switch
        {
            ("Amount", false)    => q.OrderBy(p => p.Amount),
            ("Amount", true)     => q.OrderByDescending(p => p.Amount),
            ("Reference", false) => q.OrderBy(p => p.Reservation.Reference),
            ("Reference", true)  => q.OrderByDescending(p => p.Reservation.Reference),
            ("PaidAt", false)    => q.OrderBy(p => p.PaidAt),
            _                    => q.OrderByDescending(p => p.PaidAt)
        };
        var paged = await q.ToPagedAsync(page, pageSize);
        return new PagedResult<PaymentRow>
        {
            Items = paged.Items.Select(p => new PaymentRow
            {
                Id = p.Id, ReservationId = p.ReservationId, Reference = p.Reservation.Reference,
                ClientName = $"{p.Reservation.Client.FirstName} {p.Reservation.Client.LastName}",
                Amount = p.Amount, Method = p.Method, PaidAt = p.PaidAt
            }).ToList(),
            TotalCount = paged.TotalCount, Page = paged.Page, PageSize = paged.PageSize
        };
    }

    /// <summary>Somme des paiements correspondant au filtre (toutes pages confondues).</summary>
    public async Task<decimal> SumAsync(string? search, PaymentMethod? method, DateTime? from, DateTime? to) =>
        (await Filtered(search, method, from, to).Select(p => p.Amount).ToListAsync()).Sum();

    public async Task<decimal> GetBalanceAsync(int reservationId)
    {
        var r = await _db.Reservations.AsNoTracking().Include(x => x.Payments).FirstOrDefaultAsync(x => x.Id == reservationId)
                ?? throw new InvalidOperationException("Réservation introuvable.");
        return r.TotalAmount - r.Payments.Sum(p => p.Amount);
    }

    public async Task AddAsync(int reservationId, decimal amount, PaymentMethod method, DateTime paidAt)
    {
        var r = await _db.Reservations.Include(x => x.Payments).FirstOrDefaultAsync(x => x.Id == reservationId)
                ?? throw new InvalidOperationException("Réservation introuvable.");
        if (r.Status == ReservationStatus.Cancelled) throw new InvalidOperationException("Impossible d'encaisser sur une réservation annulée.");
        if (amount <= 0) throw new InvalidOperationException("Le montant doit être supérieur à 0.");
        var due = r.TotalAmount - r.Payments.Sum(p => p.Amount);
        if (amount > due) throw new InvalidOperationException($"Le montant dépasse le solde restant ({due:N2} MAD).");

        _db.Payments.Add(new Payment { ReservationId = reservationId, Amount = amount, Method = method, PaidAt = paidAt });
        if (r.Status == ReservationStatus.Pending) r.Status = ReservationStatus.Confirmed;   // 1er paiement = confirmation
        await _db.SaveChangesAsync();
        Log.Information("Paiement de {Amount} MAD ({Method}) enregistré pour {Ref}", amount, method, r.Reference);
    }

    public async Task DeleteAsync(int paymentId)
    {
        var p = await _db.Payments.Include(x => x.Reservation).FirstOrDefaultAsync(x => x.Id == paymentId);
        if (p == null) return;
        _db.Payments.Remove(p);
        await _db.SaveChangesAsync();
        Log.Information("Paiement {Id} supprimé ({Amount} MAD, {Ref})", paymentId, p.Amount, p.Reservation.Reference);
    }
}
