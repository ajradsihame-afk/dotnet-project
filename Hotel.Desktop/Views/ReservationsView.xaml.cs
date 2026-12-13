using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Hotel.Core.Entities;
using Hotel.Core.Enums;
using Hotel.Data.Models;
using Hotel.Data.Services;
using Hotel.Desktop.Common;
using Microsoft.Win32;

namespace Hotel.Desktop.Views;

public partial class ReservationsView : UserControl
{
    private string? _sortBy; private bool _desc = true;
    private record StatusItem(ReservationStatus? Value, string Label) { public override string ToString() => Label; }

    public ReservationsView()
    {
        InitializeComponent();
        Pager.PageChanged += async (_, _) => await LoadAsync(Pager.Page);
        var items = new List<StatusItem> { new(null, "Tous les statuts") };
        items.AddRange(Enum.GetValues<ReservationStatus>().Select(s => new StatusItem(s, FrLabels.Status(s))));
        StatusBox.ItemsSource = items; StatusBox.SelectedIndex = 0;
    }

    private async void OnLoaded(object s, RoutedEventArgs e) => await LoadAsync();
    private async void OnSearch(object s, RoutedEventArgs e) => await LoadAsync();
    private async void OnSearchKey(object s, KeyEventArgs e) { if (e.Key == Key.Enter) await LoadAsync(); }
    private async void OnReset(object s, RoutedEventArgs e)
    { SearchBox.Clear(); StatusBox.SelectedIndex = 0; FromPicker.SelectedDate = null; ToPicker.SelectedDate = null; _sortBy = null; _desc = true; await LoadAsync(); }
    private async void OnSorting(object s, DataGridSortingEventArgs e)
    { e.Handled = true; var k = e.Column.SortMemberPath; _desc = _sortBy == k ? !_desc : false; _sortBy = k; await LoadAsync(); }

    private async Task LoadAsync(int page = 1)
    {
        try
        {
            await using var db = DbFactory.Create();
            var res = await new ReservationService(db).GetPagedAsync(SearchBox.Text.Trim(), (StatusBox.SelectedItem as StatusItem)?.Value,
                FromPicker.SelectedDate, ToPicker.SelectedDate, _sortBy, _desc, page, Pager.PageSize);
            Grid.ItemsSource = res.Items;
            Pager.SetResult(res.Page, res.TotalCount);
        }
        catch (Exception ex) { UI.Error("Chargement des réservations", ex); }
    }

    private ReservationRow? Selected()
    {
        if (Grid.SelectedItem is ReservationRow r) return r;
        UI.Info("Sélectionnez une réservation."); return null;
    }

    // ---------- Création / modification ----------

    private async Task<bool> EditAsync(ReservationRow? existing)
    {
        List<Client> clients; 
        await using (var db = DbFactory.Create()) clients = await new ReservationService(db).GetClientsAsync();
        if (clients.Count == 0) { UI.Info("Aucun client : créez d'abord un client."); return false; }

        var d = new FormDialog(existing == null ? "Nouvelle réservation" : $"Modifier {existing.Reference}", 480);
        var client = d.AddCombo("Client", clients.Select(c => new ClientItem(c)).ToList(),
                                existing == null ? null : clients.Where(c => c.Id == existing.ClientId).Select(c => new ClientItem(c)).FirstOrDefault(), "Label");
        client.IsEnabled = existing == null;
        var checkIn = d.AddDate("Date d'arrivée", existing?.CheckIn ?? DateTime.Today);
        var checkOut = d.AddDate("Date de départ", existing?.CheckOut ?? DateTime.Today.AddDays(1));
        var guests = d.AddText("Nombre de voyageurs", existing?.Guests.ToString() ?? "1");
        var room = d.AddCombo("Chambre (libres sur la période)", new List<RoomItem>(), null, "Label");
        var total = d.AddInfo("Total estimé", "—");

        async Task RefreshRoomsAsync()
        {
            if (checkIn.SelectedDate is not DateTime i || checkOut.SelectedDate is not DateTime o || o <= i)
            { room.ItemsSource = null; total.Text = "—"; return; }
            try
            {
                await using var db = DbFactory.Create();
                var free = await new RoomService(db).GetFreeRoomsAsync(i.Date, o.Date, existing?.Id);
                var keep = (room.SelectedItem as RoomItem)?.Room.Id ?? existing?.RoomId;
                room.ItemsSource = free.Select(r => new RoomItem(r)).ToList();
                room.SelectedItem = room.Items.Cast<RoomItem>().FirstOrDefault(x => x.Room.Id == keep) ?? room.Items.Cast<RoomItem>().FirstOrDefault();
            }
            catch (Exception ex) { UI.Error("Chargement des chambres libres", ex); }
        }
        void RefreshTotal()
        {
            if (room.SelectedItem is RoomItem ri && checkIn.SelectedDate is DateTime i && checkOut.SelectedDate is DateTime o && o > i)
                total.Text = $"{(o.Date - i.Date).Days} nuit(s) × {ri.Room.RoomType.PricePerNight:N2} = {(o.Date - i.Date).Days * ri.Room.RoomType.PricePerNight:N2} MAD";
            else total.Text = "—";
        }
        checkIn.SelectedDateChanged += async (_, _) => await RefreshRoomsAsync();
        checkOut.SelectedDateChanged += async (_, _) => await RefreshRoomsAsync();
        room.SelectionChanged += (_, _) => RefreshTotal();
        d.Loaded += async (_, _) => await RefreshRoomsAsync();

        int g = 0;
        d.Validate = () =>
            client.SelectedItem == null ? "Choisissez un client." :
            checkIn.SelectedDate == null || checkOut.SelectedDate == null ? "Renseignez les deux dates." :
            checkOut.SelectedDate <= checkIn.SelectedDate ? "Le départ doit être après l'arrivée." :
            !int.TryParse(guests.Text, out g) || g < 1 ? "Nombre de voyageurs invalide." :
            room.SelectedItem == null ? "Aucune chambre libre sur cette période." : null;
        if (d.ShowDialog() != true) return false;

        try
        {
            await using var db = DbFactory.Create();
            var svc = new ReservationService(db);
            var roomId = ((RoomItem)room.SelectedItem!).Room.Id;
            if (existing == null)
                await svc.CreateAsync(((ClientItem)client.SelectedItem!).Client.Id, roomId, checkIn.SelectedDate!.Value, checkOut.SelectedDate!.Value, g);
            else
                await svc.UpdateAsync(existing.Id, roomId, checkIn.SelectedDate!.Value, checkOut.SelectedDate!.Value, g);
            return true;
        }
        catch (Exception ex) { UI.Error("Enregistrement de la réservation", ex); return false; }
    }

    private record ClientItem(Client Client) { public string Label => $"{Client.LastName} {Client.FirstName}" + (string.IsNullOrEmpty(Client.Phone) ? "" : $" – {Client.Phone}"); }
    private record RoomItem(Room Room) { public string Label => $"{Room.Number} – {Room.RoomType.Name} ({Room.RoomType.PricePerNight:N0} MAD/nuit, {Room.RoomType.Capacity} pers.)"; }

    private async void OnAdd(object s, RoutedEventArgs e) { if (await EditAsync(null)) await LoadAsync(); }

    private async void OnEdit(object s, RoutedEventArgs e)
    {
        if (Selected() is not ReservationRow r) return;
        if (r.Status is not (ReservationStatus.Pending or ReservationStatus.Confirmed))
        { UI.Info("Seules les réservations en attente ou confirmées peuvent être modifiées."); return; }
        if (await EditAsync(r)) await LoadAsync(Pager.Page);
    }

    // ---------- Suivi du statut ----------

    private async Task ChangeAsync(ReservationStatus status, string? confirmText = null)
    {
        if (Selected() is not ReservationRow r) return;
        if (confirmText != null && !UI.Confirm(confirmText.Replace("{ref}", r.Reference))) return;
        try
        {
            await using var db = DbFactory.Create();
            await new ReservationService(db).ChangeStatusAsync(r.Id, status);
            await LoadAsync(Pager.Page);
        }
        catch (Exception ex) { UI.Error("Changement de statut", ex); }
    }

    private async void OnConfirm(object s, RoutedEventArgs e) => await ChangeAsync(ReservationStatus.Confirmed);
    private async void OnCheckIn(object s, RoutedEventArgs e) => await ChangeAsync(ReservationStatus.CheckedIn);
    private async void OnCheckOut(object s, RoutedEventArgs e) => await ChangeAsync(ReservationStatus.CheckedOut);
    private async void OnCancel(object s, RoutedEventArgs e) => await ChangeAsync(ReservationStatus.Cancelled, "Annuler la réservation {ref} ?");

    private async void OnDelete(object s, RoutedEventArgs e)
    {
        if (Selected() is not ReservationRow r || !UI.Confirm($"Supprimer définitivement {r.Reference} ?")) return;
        try { await using var db = DbFactory.Create(); await new ReservationService(db).DeleteAsync(r.Id); await LoadAsync(); }
        catch (Exception ex) { UI.Error("Suppression", ex); }
    }

    private async void OnPay(object s, RoutedEventArgs e)
    {
        if (Selected() is not ReservationRow r) return;
        if (await PaymentsView.AddPaymentDialogAsync(r.Id)) await LoadAsync(Pager.Page);
    }

    // ---------- Partie Mohssine : bon de réservation (PDF + QR Code) ----------

    /// <summary>Crée le PDF du bon, demande où l'enregistrer, puis l'ouvre.</summary>
    private async void OnVoucher(object s, RoutedEventArgs e)
    {
        if (Selected() is not ReservationRow row) return;
        try
        {
            await using var db = DbFactory.Create();
            var r = await new ReservationService(db).GetDetailsAsync(row.Id);
            if (r == null) return;

            var dialog = new SaveFileDialog { FileName = $"Bon-{r.Reference}.pdf", Filter = "PDF (*.pdf)|*.pdf" };
            if (dialog.ShowDialog() != true) return;

            File.WriteAllBytes(dialog.FileName, VoucherService.CreatePdf(r));
            // Ouvre le PDF avec le lecteur par défaut de Windows
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(dialog.FileName) { UseShellExecute = true });
        }
        catch (Exception ex) { UI.Error("Création du bon PDF", ex); }
    }

    /// <summary>Envoie le bon PDF au client par e-mail (de façon asynchrone : la fenêtre ne se bloque pas).</summary>
    private async void OnSendVoucher(object s, RoutedEventArgs e)
    {
        if (Selected() is not ReservationRow row) return;
        try
        {
            await using var db = DbFactory.Create();
            var r = await new ReservationService(db).GetDetailsAsync(row.Id);
            if (r == null) return;
            if (r.Client.User == null) { UI.Info("Ce client n'a pas de compte, donc pas d'adresse e-mail."); return; }

            var pdf = VoucherService.CreatePdf(r);
            var email = new EmailService(DbFactory.EmailSettings);
            await email.SendAsync(r.Client.User.Email, $"Votre réservation {r.Reference}",
                EmailTemplates.Confirmation(r), pdf, $"Bon-{r.Reference}.pdf");
            UI.Info($"Le bon a été envoyé à {r.Client.User.Email} (voir les logs en cas de problème).");
        }
        catch (Exception ex) { UI.Error("Envoi de l'e-mail", ex); }
    }
}
