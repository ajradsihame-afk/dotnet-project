using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Hotel.Core.Entities;
using Hotel.Core.Enums;
using Hotel.Data.Models;
using Hotel.Data.Services;
using Hotel.Desktop.Common;

namespace Hotel.Desktop.Views;

public partial class RoomsView : UserControl
{
    private string? _sortBy; private bool _desc;
    private List<RoomType> _types = new();
    private static readonly string AllTypes = "(Tous les types)";
    private record StatusItem(RoomStatus? Value, string Label) { public override string ToString() => Label; }

    public RoomsView()
    {
        InitializeComponent();
        Pager.PageChanged += async (_, _) => await LoadAsync(Pager.Page);
        var statuses = new List<StatusItem> { new(null, "Tous les statuts") };
        statuses.AddRange(Enum.GetValues<RoomStatus>().Select(s => new StatusItem(s, FrLabels.Room(s))));
        StatusBox.ItemsSource = statuses; StatusBox.SelectedIndex = 0;
    }

    private async void OnLoaded(object s, RoutedEventArgs e)
    {
        try
        {
            await using var db = DbFactory.Create();
            _types = await new RoomTypeService(db, DbFactory.RoomImagesFolder).GetAllAsync();
            var list = new List<RoomType> { new() { Id = 0, Name = AllTypes } }; list.AddRange(_types);
            TypeBox.ItemsSource = list; TypeBox.SelectedIndex = 0;
        }
        catch (Exception ex) { UI.Error("Chargement des types", ex); }
        await LoadAsync();
    }

    private async void OnSearch(object s, RoutedEventArgs e) => await LoadAsync();
    private async void OnSearchKey(object s, KeyEventArgs e) { if (e.Key == Key.Enter) await LoadAsync(); }
    private async void OnReset(object s, RoutedEventArgs e)
    { SearchBox.Clear(); FloorBox.Clear(); TypeBox.SelectedIndex = 0; StatusBox.SelectedIndex = 0; _sortBy = null; await LoadAsync(); }
    private async void OnSorting(object s, DataGridSortingEventArgs e)
    { e.Handled = true; var k = e.Column.SortMemberPath; _desc = _sortBy == k && !_desc; _sortBy = k; await LoadAsync(); }

    private async Task LoadAsync(int page = 1)
    {
        try
        {
            int? typeId = TypeBox.SelectedItem is RoomType { Id: > 0 } t ? t.Id : null;
            var status = (StatusBox.SelectedItem as StatusItem)?.Value;
            int? floor = int.TryParse(FloorBox.Text, out var f) ? f : null;
            await using var db = DbFactory.Create();
            var res = await new RoomService(db).GetPagedAsync(SearchBox.Text.Trim(), typeId, status, floor, _sortBy, _desc, page, Pager.PageSize);
            Grid.ItemsSource = res.Items.Select(r => new RoomVm(r)).ToList();
            Pager.SetResult(res.Page, res.TotalCount);
        }
        catch (Exception ex) { UI.Error("Chargement des chambres", ex); }
    }

    /// <summary>Enveloppe d'affichage (libellé français du statut).</summary>
    public class RoomVm
    {
        public Room Room { get; }
        public RoomVm(Room r) => Room = r;
        public string Number => Room.Number;
        public int Floor => Room.Floor;
        public RoomType RoomType => Room.RoomType;
        public RoomStatus Status => Room.Status;
        public string StatusLabel => FrLabels.Room(Room.Status);
    }

    private bool Edit(Room? r, out string number, out int floor, out int typeId, out RoomStatus status)
    {
        var d = new FormDialog(r == null ? "Nouvelle chambre" : "Modifier la chambre");
        var num = d.AddText("Numéro", r?.Number);
        var fl = d.AddText("Étage", r?.Floor.ToString() ?? "0");
        var type = d.AddCombo("Type de chambre", _types, _types.FirstOrDefault(t => t.Id == r?.RoomTypeId), "Name");
        var st = d.AddCombo("Statut", Enum.GetValues<RoomStatus>().Select(s => new StatusItem(s, FrLabels.Room(s))).ToList(),
                            r == null ? null : new StatusItem(r.Status, FrLabels.Room(r.Status)));
        if (r != null) st.SelectedIndex = (int)r.Status - 1;
        int f = 0;
        d.Validate = () =>
            string.IsNullOrWhiteSpace(num.Text) ? "Le numéro est obligatoire." :
            !int.TryParse(fl.Text, out f) || f < 0 ? "Étage invalide." :
            type.SelectedItem == null ? "Choisissez un type de chambre." : null;
        var ok = d.ShowDialog() == true;
        number = num.Text.Trim(); floor = f;
        typeId = (type.SelectedItem as RoomType)?.Id ?? 0;
        status = (st.SelectedItem as StatusItem)?.Value ?? RoomStatus.Available;
        return ok;
    }

    private async void OnAdd(object s, RoutedEventArgs e)
    {
        if (!Edit(null, out var n, out var f, out var t, out var st)) return;
        try { await using var db = DbFactory.Create(); await new RoomService(db).AddAsync(n, f, t, st); await LoadAsync(); }
        catch (Exception ex) { UI.Error("Ajout de la chambre", ex); }
    }

    private async void OnEdit(object s, RoutedEventArgs e)
    {
        if (Grid.SelectedItem is not RoomVm vm) { UI.Info("Sélectionnez une chambre."); return; }
        if (!Edit(vm.Room, out var n, out var f, out var t, out var st)) return;
        try { await using var db = DbFactory.Create(); await new RoomService(db).UpdateAsync(vm.Room.Id, n, f, t, st); await LoadAsync(Pager.Page); }
        catch (Exception ex) { UI.Error("Modification de la chambre", ex); }
    }

    private async void OnDelete(object s, RoutedEventArgs e)
    {
        if (Grid.SelectedItem is not RoomVm vm) { UI.Info("Sélectionnez une chambre."); return; }
        if (!UI.Confirm($"Supprimer la chambre {vm.Number} ?")) return;
        try { await using var db = DbFactory.Create(); await new RoomService(db).DeleteAsync(vm.Room.Id); await LoadAsync(); }
        catch (Exception ex) { UI.Error("Suppression de la chambre", ex); }
    }
}
