using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Hotel.Data.Services;
using Hotel.Desktop.Common;

namespace Hotel.Desktop.Views;

/// <summary>Écran des alertes. Il se met à jour tout seul toutes les 5 minutes.</summary>
public partial class AlertsView : UserControl
{
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMinutes(5) };

    public AlertsView()
    {
        InitializeComponent();
        _timer.Tick += async (_, _) => await LoadAsync();   // contrôle périodique
    }

    private async void OnLoaded(object s, RoutedEventArgs e)
    {
        await LoadAsync();
        _timer.Start();
    }

    private async void OnRefresh(object s, RoutedEventArgs e) => await LoadAsync();

    private async Task LoadAsync()
    {
        try
        {
            await using var db = DbFactory.Create();
            var alerts = await new AlertService(db).GetAlertsAsync();

            ArrivalsGrid.ItemsSource = alerts.ArrivalsToday;
            DeparturesGrid.ItemsSource = alerts.DeparturesToday;
            PendingGrid.ItemsSource = alerts.Pending;
            UnpaidGrid.ItemsSource = alerts.Unpaid;

            // Le nombre d'alertes est affiché dans le titre de chaque cadre
            ArrivalsBox.Header = $"Arrivées du jour ({alerts.ArrivalsToday.Count})";
            DeparturesBox.Header = $"Départs du jour ({alerts.DeparturesToday.Count})";
            PendingBox.Header = $"Réservations en attente ({alerts.Pending.Count})";
            UnpaidBox.Header = $"Paiements non soldés ({alerts.Unpaid.Count})";
            LastUpdate.Text = $"Mis à jour à {DateTime.Now:HH:mm}";
        }
        catch (Exception ex) { UI.Error("Chargement des alertes", ex); }
    }
}
