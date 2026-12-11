using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Hotel.Core.Entities;
using Hotel.Data.Services;
using Hotel.Desktop.Common;

namespace Hotel.Desktop.Views;

public partial class RoomTypesView : UserControl
{
    private string? _sortBy; private bool _desc;

    public RoomTypesView()
    {
        InitializeComponent();
        Pager.PageChanged += async (_, _) => await LoadAsync(Pager.Page);
    }

    private async void OnLoaded(object s, RoutedEventArgs e) => await LoadAsync();
    private async void OnSearch(object s, RoutedEventArgs e) => await LoadAsync();
    private async void OnSearchKey(object s, KeyEventArgs e) { if (e.Key == Key.Enter) await LoadAsync(); }
    private async void OnReset(object s, RoutedEventArgs e)
    { SearchBox.Clear(); MaxPriceBox.Clear(); CapacityBox.SelectedIndex = 0; _sortBy = null; await LoadAsync(); }

    private async void OnSorting(object s, DataGridSortingEventArgs e)
    {
        e.Handled = true;
        var key = e.Column.SortMemberPath;
        _desc = _sortBy == key && !_desc; _sortBy = key;
        await LoadAsync();
    }

    private async Task LoadAsync(int page = 1)
    {
        try
        {
            int? cap = CapacityBox.SelectedIndex > 0 ? CapacityBox.SelectedIndex : null;
            decimal? max = UI.TryDecimal(MaxPriceBox.Text, out var m) ? m : null;
            await using var db = DbFactory.Create();
            var res = await new RoomTypeService(db, DbFactory.RoomImagesFolder)
                .GetPagedAsync(SearchBox.Text, cap, max, _sortBy, _desc, page, Pager.PageSize);
            Grid.ItemsSource = res.Items;
            Pager.SetResult(res.Page, res.TotalCount);
        }
        catch (Exception ex) { UI.Error("Chargement des types de chambres", ex); }
    }

    private bool Edit(RoomType? t, out RoomType result)
    {
        var d = new FormDialog(t == null ? "Nouveau type de chambre" : "Modifier le type");
        var name = d.AddText("Nom", t?.Name);
        var desc = d.AddText("Description", t?.Description, multiline: true);
        var price = d.AddText("Tarif par nuit (MAD)", t?.PricePerNight.ToString("0.##"));
        var cap = d.AddText("Capacité (personnes)", t?.Capacity.ToString() ?? "2");
        decimal p = 0; int c = 0;
        d.Validate = () =>
            string.IsNullOrWhiteSpace(name.Text) ? "Le nom est obligatoire." :
            !UI.TryDecimal(price.Text, out p) || p <= 0 ? "Tarif invalide (nombre supérieur à 0)." :
            !int.TryParse(cap.Text, out c) || c < 1 || c > 20 ? "Capacité invalide (1 à 20)." : null;
        var ok = d.ShowDialog() == true;
        result = new RoomType { Id = t?.Id ?? 0, Name = name.Text.Trim(), Description = desc.Text.Trim(), PricePerNight = p, Capacity = c };
        return ok;
    }

    private async void OnAdd(object s, RoutedEventArgs e)
    {
        if (!Edit(null, out var t)) return;
        try { await using var db = DbFactory.Create(); await new RoomTypeService(db, DbFactory.RoomImagesFolder).AddAsync(t); await LoadAsync(); }
        catch (Exception ex) { UI.Error("Ajout du type", ex); }
    }

    private async void OnEdit(object s, RoutedEventArgs e)
    {
        if (Grid.SelectedItem is not RoomType sel) { UI.Info("Sélectionnez un type de chambre."); return; }
        if (!Edit(sel, out var t)) return;
        try { await using var db = DbFactory.Create(); await new RoomTypeService(db, DbFactory.RoomImagesFolder).UpdateAsync(t); await LoadAsync(Pager.Page); }
        catch (Exception ex) { UI.Error("Modification du type", ex); }
    }

    private async void OnDelete(object s, RoutedEventArgs e)
    {
        if (Grid.SelectedItem is not RoomType sel) { UI.Info("Sélectionnez un type de chambre."); return; }
        if (!UI.Confirm($"Supprimer le type « {sel.Name} » et ses images ?")) return;
        try { await using var db = DbFactory.Create(); await new RoomTypeService(db, DbFactory.RoomImagesFolder).DeleteAsync(sel.Id); await LoadAsync(); }
        catch (Exception ex) { UI.Error("Suppression du type", ex); }
    }

    private async void OnImages(object s, RoutedEventArgs e)
    {
        if (Grid.SelectedItem is not RoomType sel) { UI.Info("Sélectionnez un type de chambre."); return; }
        new RoomImagesWindow(sel).ShowDialog();
        await LoadAsync(Pager.Page);
    }
}
