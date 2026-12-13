using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Hotel.Core.Entities;
using Hotel.Core.Enums;
using Hotel.Data.Services;
using Hotel.Desktop.Common;

namespace Hotel.Desktop.Views;

/// <summary>Onglet « Utilisateurs » : CRUD des employés et administrateurs.</summary>
public partial class UsersView : UserControl
{
    private string? _sortBy; private bool _desc;

    // Rôles proposés dans le formulaire
    private static readonly string[] Roles = { "Administrateur", "Employé" };

    public UsersView()
    {
        InitializeComponent();
        Pager.PageChanged += async (_, _) => await LoadAsync(Pager.Page);
    }

    private async void OnLoaded(object s, RoutedEventArgs e) => await LoadAsync();
    private async void OnSearch(object s, RoutedEventArgs e) => await LoadAsync();
    private async void OnSearchKey(object s, KeyEventArgs e) { if (e.Key == Key.Enter) await LoadAsync(); }
    private async void OnReset(object s, RoutedEventArgs e)
    { SearchBox.Clear(); RoleBox.SelectedIndex = 0; _sortBy = null; await LoadAsync(); }

    // Clic sur un en-tête de colonne : tri croissant puis décroissant
    private async void OnSorting(object s, DataGridSortingEventArgs e)
    { e.Handled = true; var k = e.Column.SortMemberPath; _desc = _sortBy == k && !_desc; _sortBy = k; await LoadAsync(); }

    private async Task LoadAsync(int page = 1)
    {
        try
        {
            // 0 = tous, 1 = Admin, 2 = Employé
            UserRole? role = RoleBox.SelectedIndex switch { 1 => UserRole.Admin, 2 => UserRole.Employee, _ => null };
            await using var db = DbFactory.Create();
            var res = await new UserService(db).GetPagedAsync(SearchBox.Text.Trim(), role, _sortBy, _desc, page, Pager.PageSize);
            Grid.ItemsSource = res.Items.Select(u => new UserVm(u)).ToList();
            Pager.SetResult(res.Page, res.TotalCount);
        }
        catch (Exception ex) { UI.Error("Chargement des utilisateurs", ex); }
    }

    /// <summary>Ligne affichée dans la grille (libellés en français).</summary>
    public class UserVm
    {
        public User User { get; }
        public UserVm(User u) => User = u;
        public string Email => User.Email;
        public UserRole Role => User.Role;
        public string RoleLabel => User.Role == UserRole.Admin ? "Administrateur" : "Employé";
        public string ActiveLabel => User.IsActive ? "Oui" : "Non";
        public DateTime CreatedAt => User.CreatedAt;
        public DateTime? LastLoginAt => User.LastLoginAt;
    }

    /// <summary>Formulaire d'ajout / modification. u == null : ajout.</summary>
    private bool Edit(User? u, out string email, out string password, out UserRole role, out bool active)
    {
        var d = new FormDialog(u == null ? "Nouvel utilisateur" : "Modifier l'utilisateur");
        var emailBox = d.AddText("E-mail", u?.Email);
        var passBox = d.AddText(u == null ? "Mot de passe (6 caractères min.)" : "Nouveau mot de passe (vide = inchangé)");
        var roleBox = d.AddCombo("Rôle", Roles, u?.Role == UserRole.Admin ? Roles[0] : Roles[1]);
        var activeBox = d.AddCombo("Compte actif", new[] { "Oui", "Non" }, u == null || u.IsActive ? "Oui" : "Non");

        d.Validate = () =>
            !emailBox.Text.Contains('@') ? "E-mail invalide." :
            u == null && passBox.Text.Length < 6 ? "Le mot de passe doit avoir au moins 6 caractères." :
            u != null && passBox.Text != "" && passBox.Text.Length < 6 ? "Le mot de passe doit avoir au moins 6 caractères." :
            null;

        var ok = d.ShowDialog() == true;
        email = emailBox.Text.Trim();
        password = passBox.Text;
        role = roleBox.SelectedIndex == 0 ? UserRole.Admin : UserRole.Employee;
        active = activeBox.SelectedIndex == 0;
        return ok;
    }

    private async void OnAdd(object s, RoutedEventArgs e)
    {
        if (!Edit(null, out var email, out var pass, out var role, out var active)) return;
        try { await using var db = DbFactory.Create(); await new UserService(db).AddAsync(email, pass, role, active); await LoadAsync(); }
        catch (Exception ex) { UI.Error("Ajout de l'utilisateur", ex); }
    }

    private async void OnEdit(object s, RoutedEventArgs e)
    {
        if (Grid.SelectedItem is not UserVm sel) { UI.Info("Sélectionnez un utilisateur."); return; }
        if (!Edit(sel.User, out var email, out var pass, out var role, out var active)) return;
        try { await using var db = DbFactory.Create(); await new UserService(db).UpdateAsync(sel.User.Id, email, pass, role, active); await LoadAsync(Pager.Page); }
        catch (Exception ex) { UI.Error("Modification de l'utilisateur", ex); }
    }

    private async void OnDelete(object s, RoutedEventArgs e)
    {
        if (Grid.SelectedItem is not UserVm sel) { UI.Info("Sélectionnez un utilisateur."); return; }
        // On ne peut pas supprimer son propre compte
        if (sel.User.Id == Session.CurrentUser?.Id) { UI.Info("Vous ne pouvez pas supprimer votre propre compte."); return; }
        if (!UI.Confirm($"Supprimer l'utilisateur « {sel.Email} » ?")) return;
        try { await using var db = DbFactory.Create(); await new UserService(db).DeleteAsync(sel.User.Id); await LoadAsync(); }
        catch (Exception ex) { UI.Error("Suppression de l'utilisateur", ex); }
    }
}
