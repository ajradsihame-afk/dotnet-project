using Hotel.Core.Enums;
using Hotel.Data.Models;
using Microsoft.EntityFrameworkCore;

namespace Hotel.Data.Services;

/// <summary>Une ligne d'un petit graphique : un libellé, une valeur et un pourcentage (pour la barre).</summary>
public class ChartItem
{
    public string Label { get; set; } = "";
    public decimal Value { get; set; }
    public double Percent { get; set; }          // 0 à 100, sert à la longueur de la barre
    public string ValueText { get; set; } = "";
}

/// <summary>Tous les chiffres du tableau de bord.</summary>
public class DashboardStats
{
    public int TotalRooms { get; set; }
    public int OccupiedRooms { get; set; }
    public double OccupancyRate { get; set; }    // en %
    public int ReservationsThisMonth { get; set; }
    public decimal RevenueThisMonth { get; set; }
    public decimal RevenueTotal { get; set; }
    public List<ChartItem> ByStatus { get; set; } = new();
    public List<ChartItem> ByRoomType { get; set; } = new();
    public List<ChartItem> RevenueByMonth { get; set; } = new();
}

/// <summary>Calcul des indicateurs : taux d'occupation, chiffre d'affaires, réservations par statut et par type.</summary>
public class DashboardService
{
    private readonly HotelDbContext _db;
    public DashboardService(HotelDbContext db) => _db = db;

    public async Task<DashboardStats> GetStatsAsync()
    {
        var today = DateTime.Today;
        var firstDayOfMonth = new DateTime(today.Year, today.Month, 1);
        var active = RoomService.Blocking; // En attente, Confirmée, Arrivée effectuée

        var stats = new DashboardStats();

        // 1. Taux d'occupation aujourd'hui = chambres réservées aujourd'hui / nombre total de chambres
        stats.TotalRooms = await _db.Rooms.CountAsync();
        stats.OccupiedRooms = await _db.Reservations
            .Where(r => active.Contains(r.Status) && r.CheckIn <= today && r.CheckOut > today)
            .Select(r => r.RoomId).Distinct().CountAsync();
        stats.OccupancyRate = stats.TotalRooms == 0 ? 0 : 100.0 * stats.OccupiedRooms / stats.TotalRooms;

        // 2. Réservations créées ce mois-ci
        stats.ReservationsThisMonth = await _db.Reservations.CountAsync(r => r.CreatedAt >= firstDayOfMonth);

        // 3. Chiffre d'affaires = somme des paiements encaissés
        var payments = await _db.Payments.AsNoTracking().ToListAsync();
        stats.RevenueTotal = payments.Sum(p => p.Amount);
        stats.RevenueThisMonth = payments.Where(p => p.PaidAt >= firstDayOfMonth).Sum(p => p.Amount);

        // 4. Réservations par statut
        var reservations = await _db.Reservations.AsNoTracking().Include(r => r.Room).ThenInclude(r => r.RoomType).ToListAsync();
        stats.ByStatus = MakeChart(reservations
            .GroupBy(r => r.Status)
            .Select(g => (FrLabels.Status(g.Key), (decimal)g.Count())), "");

        // 5. Répartition des réservations (non annulées) par type de chambre
        stats.ByRoomType = MakeChart(reservations
            .Where(r => r.Status != ReservationStatus.Cancelled)
            .GroupBy(r => r.Room.RoomType.Name)
            .Select(g => (g.Key, (decimal)g.Count())), "");

        // 6. Chiffre d'affaires des 6 derniers mois
        var months = new List<(string, decimal)>();
        for (int i = 5; i >= 0; i--)
        {
            var start = firstDayOfMonth.AddMonths(-i);
            var end = start.AddMonths(1);
            var sum = payments.Where(p => p.PaidAt >= start && p.PaidAt < end).Sum(p => p.Amount);
            months.Add((start.ToString("MM/yyyy"), sum));
        }
        stats.RevenueByMonth = MakeChart(months, " MAD");

        return stats;
    }

    /// <summary>Transforme une liste (libellé, valeur) en barres : la plus grande valeur = 100 %.</summary>
    private static List<ChartItem> MakeChart(IEnumerable<(string Label, decimal Value)> data, string unit)
    {
        var list = data.ToList();
        var max = list.Count == 0 ? 0 : list.Max(x => x.Value);
        return list.Select(x => new ChartItem
        {
            Label = x.Label,
            Value = x.Value,
            Percent = max == 0 ? 0 : (double)(x.Value / max * 100),
            ValueText = x.Value.ToString("N0") + unit
        }).ToList();
    }
}
