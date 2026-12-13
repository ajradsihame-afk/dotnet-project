using System.Windows;
using Hotel.Core.Enums;
using Hotel.Data.Services;
using Hotel.Desktop.Common;

namespace Hotel.Desktop;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();

        // Affiche l'utilisateur connecté
        var user = Session.CurrentUser;
        if (user != null)
            UserText.Text = $"Connecté : {user.Email} ({(user.Role == UserRole.Admin ? "Administrateur" : "Employé")})";

        // Seul l'admin gère les utilisateurs : on cache l'onglet pour un employé
        if (user?.Role != UserRole.Admin)
        {
            UsersTab.Visibility = Visibility.Collapsed;
            Tabs.SelectedIndex = 1;   // on ouvre directement l'onglet Clients
        }
    }

    /// <summary>Déconnexion : on revient à la fenêtre de connexion.</summary>
    private void OnLogout(object sender, RoutedEventArgs e)
    {
        if (!UI.Confirm("Voulez-vous vous déconnecter ?")) return;
        Session.CurrentUser = null;
        var login = new LoginWindow();
        Application.Current.MainWindow = login;
        login.Show();
        Close();
    }

    /// <summary>Partie Mohssine : contrôle des alertes au démarrage de l'application.</summary>
    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        try
        {
            await using var db = DbFactory.Create();
            var alerts = await new AlertService(db).GetAlertsAsync();
            if (alerts.Total > 0)
                UI.Info($"Alertes du jour :\n"
                      + $"- {alerts.ArrivalsToday.Count} arrivée(s)\n"
                      + $"- {alerts.DeparturesToday.Count} départ(s)\n"
                      + $"- {alerts.Pending.Count} réservation(s) en attente\n"
                      + $"- {alerts.Unpaid.Count} paiement(s) non soldé(s)\n\n"
                      + "Voir l'onglet « Alertes » pour le détail.");
        }
        catch (Exception ex) { UI.Error("Contrôle des alertes", ex); }
    }
}
