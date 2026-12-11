using System.Windows;
using System.Windows.Controls;
using Hotel.Data.Services;
using Hotel.Desktop.Common;

namespace Hotel.Desktop.Views;

/// <summary>Tableau de bord : indicateurs + petits graphiques en barres.</summary>
public partial class DashboardView : UserControl
{
    public DashboardView() => InitializeComponent();

    private async void OnLoaded(object s, RoutedEventArgs e) => await LoadAsync();
    private async void OnRefresh(object s, RoutedEventArgs e) => await LoadAsync();

    private async Task LoadAsync()
    {
        try
        {
            await using var db = DbFactory.Create();
            var stats = await new DashboardService(db).GetStatsAsync();

            OccupancyText.Text = $"{stats.OccupancyRate:0} %  ({stats.OccupiedRooms}/{stats.TotalRooms})";
            ReservationsText.Text = stats.ReservationsThisMonth.ToString();
            RevenueMonthText.Text = $"{stats.RevenueThisMonth:N0} MAD";
            RevenueTotalText.Text = $"{stats.RevenueTotal:N0} MAD";

            RevenueChart.ItemsSource = stats.RevenueByMonth;
            StatusChart.ItemsSource = stats.ByStatus;
            TypeChart.ItemsSource = stats.ByRoomType;
        }
        catch (Exception ex) { UI.Error("Chargement du tableau de bord", ex); }
    }
}
