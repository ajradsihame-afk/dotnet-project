using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Hotel.Core.Entities;
using Hotel.Data.Services;
using Hotel.Desktop.Common;

namespace Hotel.Desktop.Views;

/// <summary>Onglet « Clients » : CRUD des clients de l'hôtel.</summary>
public partial class ClientsView : UserControl
{
    private string? _sortBy; private bool _desc;
    private const string AllCities = "(Toutes les villes)";

    public ClientsView()
    {
        InitializeComponent();
        Pager.PageChanged += async (_, _) => await LoadAsync(Pager.Page);
    }

    private async void OnLoaded(object s, RoutedEventArgs e)
    {
        await LoadCitiesAsync();
        await LoadAsync();
    }

    private async void OnSearch(object s, RoutedEventArgs e) => await LoadAsync();
    private async void OnSearchKey(object s, KeyEventArgs e) { if (e.Key == Key.Enter) await LoadAsync(); }
    private async void OnReset(object s, RoutedEventArgs e)
    { SearchBox.Clear(); CityBox.SelectedIndex = 0; _sortBy = null; await LoadAsync(); }

    // Clic sur un en-tête de colonne : tri croissant puis décroissant
    private async void OnSorting(object s, DataGridSortingEventArgs e)
    { e.Handled = true; var k = e.Column.SortMemberPath; _desc = _sortBy == k && !_desc; _sortBy = k; await LoadAsync(); }

    /// <summary>Remplit la liste des villes pour le filtre.</summary>
    private async Task LoadCitiesAsync()
    {
        try
        {
            await using var db = DbFactory.Create();
            var cities = new List<string> { AllCities };
            cities.AddRange(await new ClientService(db).GetCitiesAsync());
            CityBox.ItemsSource = cities;
            CityBox.SelectedIndex = 0;
        }
        catch (Exception ex) { UI.Error("Chargement des villes", ex); }
    }

    private async Task LoadAsync(int page = 1)
    {
        try
        {
            string? city = CityBox.SelectedIndex > 0 ? CityBox.SelectedItem as string : null;
            await using var db = DbFactory.Create();
            var res = await new ClientService(db).GetPagedAsync(SearchBox.Text.Trim(), _sortBy, _desc, page, Pager.PageSize, city);
            Grid.ItemsSource = res.Items;
            Pager.SetResult(res.Page, res.TotalCount);
        }
        catch (Exception ex) { UI.Error("Chargement des clients", ex); }
    }

    /// <summary>Formulaire d'ajout / modification. c == null : ajout.</summary>
    private bool Edit(Client? c, out Client result)
    {
        var d = new FormDialog(c == null ? "Nouveau client" : "Modifier le client");
        var last = d.AddText("Nom", c?.LastName);
        var first = d.AddText("Prénom", c?.FirstName);
        var phone = d.AddText("Téléphone", c?.Phone);
        var address = d.AddText("Adresse", c?.Address);
        var city = d.AddText("Ville", c?.City);
        var country = d.AddText("Pays", c?.Country ?? "Maroc");
        var idDoc = d.AddText("N° pièce d'identité (CIN / passeport)", c?.IdDocumentNumber);

        d.Validate = () =>
            string.IsNullOrWhiteSpace(last.Text) ? "Le nom est obligatoire." :
            string.IsNullOrWhiteSpace(first.Text) ? "Le prénom est obligatoire." :
            null;

        var ok = d.ShowDialog() == true;
        result = new Client
        {
            Id = c?.Id ?? 0,
            UserId = c?.UserId,                          // on garde le lien avec le compte web
            CreatedAt = c?.CreatedAt ?? DateTime.UtcNow,
            LastName = last.Text.Trim(),
            FirstName = first.Text.Trim(),
            Phone = phone.Text.Trim(),
            Address = address.Text.Trim(),
            City = city.Text.Trim(),
            Country = country.Text.Trim(),
            IdDocumentNumber = idDoc.Text.Trim()
        };
        return ok;
    }

    private async void OnAdd(object s, RoutedEventArgs e)
    {
        if (!Edit(null, out var c)) return;
        try { await using var db = DbFactory.Create(); await new ClientService(db).AddAsync(c); await LoadCitiesAsync(); await LoadAsync(); }
        catch (Exception ex) { UI.Error("Ajout du client", ex); }
    }

    private async void OnEdit(object s, RoutedEventArgs e)
    {
        if (Grid.SelectedItem is not Client sel) { UI.Info("Sélectionnez un client."); return; }
        if (!Edit(sel, out var c)) return;
        try { await using var db = DbFactory.Create(); await new ClientService(db).UpdateAsync(c); await LoadAsync(Pager.Page); }
        catch (Exception ex) { UI.Error("Modification du client", ex); }
    }

    private async void OnDelete(object s, RoutedEventArgs e)
    {
        if (Grid.SelectedItem is not Client sel) { UI.Info("Sélectionnez un client."); return; }
        if (!UI.Confirm($"Supprimer le client « {sel.FirstName} {sel.LastName} » ?")) return;
        try { await using var db = DbFactory.Create(); await new ClientService(db).DeleteAsync(sel.Id); await LoadAsync(); }
        catch (Exception ex) { UI.Error("Suppression du client", ex); }
    }
}
