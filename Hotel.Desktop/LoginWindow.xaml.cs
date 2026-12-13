using System.Windows;
using Hotel.Core.Enums;
using Hotel.Data.Services;
using Hotel.Desktop.Common;

namespace Hotel.Desktop;

/// <summary>Fenêtre de connexion affichée au démarrage du back-office.</summary>
public partial class LoginWindow : Window
{
    public LoginWindow()
    {
        InitializeComponent();
    }

    // Au démarrage : si la base n'a pas d'admin, on en crée un par défaut
    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        try
        {
            await using var db = DbFactory.Create();
            if (await new UserService(db).EnsureDefaultAdminAsync())
                UI.Info("Premier démarrage : un compte administrateur a été créé.\n\n"
                      + $"E-mail : {UserService.DefaultAdminEmail}\n"
                      + $"Mot de passe : {UserService.DefaultAdminPassword}");
        }
        catch (Exception ex) { UI.Error("Connexion à la base", ex); }
        EmailBox.Focus();
    }

    private async void OnLogin(object sender, RoutedEventArgs e)
    {
        var email = EmailBox.Text.Trim();
        var password = PasswordBox.Password;
        if (email == "" || password == "")
        {
            UI.Info("Saisissez l'e-mail et le mot de passe.");
            return;
        }

        LoginBtn.IsEnabled = false;
        try
        {
            await using var db = DbFactory.Create();
            var user = await new AuthService(db).LoginAsync(email, password);

            if (user == null)
            {
                UI.Info("E-mail ou mot de passe incorrect.");
                return;
            }
            // Les clients du site web n'ont pas accès au back-office
            if (user.Role == UserRole.Client)
            {
                UI.Info("Accès réservé aux administrateurs et employés.");
                return;
            }

            // Connexion OK : on ouvre la fenêtre principale
            Session.CurrentUser = user;
            var main = new MainWindow();
            Application.Current.MainWindow = main;
            main.Show();
            Close();
        }
        catch (Exception ex) { UI.Error("Connexion", ex); }
        finally { LoginBtn.IsEnabled = true; }
    }
}
