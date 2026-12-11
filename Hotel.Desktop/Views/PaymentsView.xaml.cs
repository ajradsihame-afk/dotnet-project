using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Hotel.Core.Enums;
using Hotel.Data.Models;
using Hotel.Data.Services;
using Hotel.Desktop.Common;

namespace Hotel.Desktop.Views;

public partial class PaymentsView : UserControl
{
    private string? _sortBy; private bool _desc = true;
    private record MethodItem(PaymentMethod? Value, string Label) { public override string ToString() => Label; }

    public PaymentsView()
    {
        InitializeComponent();
        Pager.PageChanged += async (_, _) => await LoadAsync(Pager.Page);
        var items = new List<MethodItem> { new(null, "Tous les modes") };
        items.AddRange(Enum.GetValues<PaymentMethod>().Select(m => new MethodItem(m, FrLabels.Method(m))));
        MethodBox.ItemsSource = items; MethodBox.SelectedIndex = 0;
    }

    private async void OnLoaded(object s, RoutedEventArgs e) => await LoadAsync();
    private async void OnSearch(object s, RoutedEventArgs e) => await LoadAsync();
    private async void OnSearchKey(object s, KeyEventArgs e) { if (e.Key == Key.Enter) await LoadAsync(); }
    private async void OnReset(object s, RoutedEventArgs e)
    { SearchBox.Clear(); MethodBox.SelectedIndex = 0; FromPicker.SelectedDate = null; ToPicker.SelectedDate = null; _sortBy = null; _desc = true; await LoadAsync(); }
    private async void OnSorting(object s, DataGridSortingEventArgs e)
    { e.Handled = true; var k = e.Column.SortMemberPath; _desc = _sortBy == k ? !_desc : false; _sortBy = k; await LoadAsync(); }

    private async Task LoadAsync(int page = 1)
    {
        try
        {
            var method = (MethodBox.SelectedItem as MethodItem)?.Value;
            await using var db = DbFactory.Create();
            var svc = new PaymentService(db);
            var res = await svc.GetPagedAsync(SearchBox.Text.Trim(), method, FromPicker.SelectedDate, ToPicker.SelectedDate, _sortBy, _desc, page, Pager.PageSize);
            Grid.ItemsSource = res.Items;
            Pager.SetResult(res.Page, res.TotalCount);
            SumText.Text = $"Total encaissé (filtre actuel) : {await svc.SumAsync(SearchBox.Text.Trim(), method, FromPicker.SelectedDate, ToPicker.SelectedDate):N2} MAD";
        }
        catch (Exception ex) { UI.Error("Chargement des paiements", ex); }
    }

    private async void OnAdd(object s, RoutedEventArgs e) { if (await AddPaymentDialogAsync(null)) await LoadAsync(); }

    private async void OnDelete(object s, RoutedEventArgs e)
    {
        if (Grid.SelectedItem is not PaymentRow p) { UI.Info("Sélectionnez un paiement."); return; }
        if (!UI.Confirm($"Supprimer le paiement de {p.Amount:N2} MAD sur {p.Reference} ?")) return;
        try { await using var db = DbFactory.Create(); await new PaymentService(db).DeleteAsync(p.Id); await LoadAsync(Pager.Page); }
        catch (Exception ex) { UI.Error("Suppression du paiement", ex); }
    }

    /// <summary>Saisie d'un paiement (utilisée aussi depuis l'écran des réservations).</summary>
    public static async Task<bool> AddPaymentDialogAsync(int? reservationId)
    {
        List<ReservationRow> open;
        await using (var db = DbFactory.Create()) open = await new ReservationService(db).GetOpenForPaymentAsync();
        if (open.Count == 0) { UI.Info("Aucune réservation avec un solde à encaisser."); return false; }

        var d = new FormDialog("Nouveau paiement", 480);
        var res = d.AddCombo("Réservation", open, open.FirstOrDefault(r => r.Id == reservationId), "Display");
        var amount = d.AddText("Montant (MAD)", ((ReservationRow)res.SelectedItem).Balance.ToString("0.##"));
        var methods = Enum.GetValues<PaymentMethod>().Select(m => new MethodItem(m, FrLabels.Method(m))).ToList();
        var method = d.AddCombo("Mode de paiement", methods);
        var date = d.AddDate("Date", DateTime.Today);
        res.SelectionChanged += (_, _) => { if (res.SelectedItem is ReservationRow r) amount.Text = r.Balance.ToString("0.##"); };

        decimal a = 0;
        d.Validate = () =>
            res.SelectedItem == null ? "Choisissez une réservation." :
            !UI.TryDecimal(amount.Text, out a) || a <= 0 ? "Montant invalide." :
            a > ((ReservationRow)res.SelectedItem).Balance ? $"Le montant dépasse le solde ({((ReservationRow)res.SelectedItem).Balance:N2} MAD)." :
            date.SelectedDate == null ? "Date invalide." : null;
        if (d.ShowDialog() != true) return false;

        try
        {
            await using var db = DbFactory.Create();
            var paidAt = date.SelectedDate!.Value.Date == DateTime.Today ? DateTime.Now : date.SelectedDate.Value.Date.AddHours(12);
            await new PaymentService(db).AddAsync(((ReservationRow)res.SelectedItem).Id, a, ((MethodItem)method.SelectedItem).Value!.Value, paidAt);
            return true;
        }
        catch (Exception ex) { UI.Error("Enregistrement du paiement", ex); return false; }
    }
}
