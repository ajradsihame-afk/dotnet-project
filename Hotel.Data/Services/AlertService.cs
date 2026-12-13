using Hotel.Core.Enums;
using Hotel.Data.Models;
using Microsoft.EntityFrameworkCore;

namespace Hotel.Data.Services;

/// <summary>Les 4 listes d'alertes affichées dans le back-office.</summary>
public class AlertsResult
{
    public List<ReservationRow> ArrivalsToday { get; set; } = new();
    public List<ReservationRow> DeparturesToday { get; set; } = new();
    public List<ReservationRow> Pending { get; set; } = new();
    public List<ReservationRow> Unpaid { get; set; } = new();

    public int Total => ArrivalsToday.Count + DeparturesToday.Count + Pending.Count + Unpaid.Count;
}

/// <summary>Alertes : arrivées et départs du jour, réservations en attente, paiements non soldés.</summary>
public class AlertService
{
    private readonly HotelDbContext _db;
    public AlertService(HotelDbContext db) => _db = db;

    public async Task<AlertsResult> GetAlertsAsync()
    {
        var today = DateTime.Today;

        // On charge les réservations non annulées et non terminées, puis on trie en mémoire (simple à lire)
        var reservations = await new ReservationService(_db).Full()
            .Where(r => r.Status != ReservationStatus.Cancelled && r.Status != ReservationStatus.CheckedOut)
            .ToListAsync();
        var rows = reservations.Select(ReservationService.ToRow).ToList();

        return new AlertsResult
        {
            // Clients attendus aujourd'hui (pas encore arrivés)
            ArrivalsToday = rows.Where(r => r.CheckIn.Date == today && r.Status != ReservationStatus.CheckedIn).ToList(),
            // Clients qui doivent partir aujourd'hui
            DeparturesToday = rows.Where(r => r.CheckOut.Date == today && r.Status == ReservationStatus.CheckedIn).ToList(),
            // Réservations à confirmer
            Pending = rows.Where(r => r.Status == ReservationStatus.Pending).OrderBy(r => r.CheckIn).ToList(),
            // Clients déjà arrivés (ou arrivée passée) qui n'ont pas tout payé
            Unpaid = rows.Where(r => r.Balance > 0 && r.CheckIn.Date <= today).OrderBy(r => r.CheckIn).ToList()
        };
    }
}
