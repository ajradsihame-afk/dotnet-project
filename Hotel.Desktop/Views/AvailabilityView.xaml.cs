using System.Windows;
using System.Windows.Controls;
using Hotel.Core.Entities;
using Hotel.Data.Services;
using Hotel.Desktop.Common;

namespace Hotel.Desktop.Views;

public partial class AvailabilityView : UserControl
{
    public AvailabilityView() => InitializeComponent();

    private async void OnLoaded(object s, RoutedEventArgs e)
    {
        if (FromPicker.SelectedDate == null)
        {
            FromPicker.SelectedDate = DateTime.Today; ToPicker.SelectedDate = DateTime.Today.AddDays(1);
            try
            {
                await using var db = DbFactory.Create();
                var types = await new RoomTypeService(db, DbFactory.RoomImagesFolder).GetAllAsync();
                var list = new List<RoomType> { new() { Id = 0, Name = "(Tous les types)" } }; list.AddRange(types);
                TypeBox.ItemsSource = list; TypeBox.SelectedIndex = 0;
            }
            catch (Exception ex) { UI.Error("Chargement des types", ex); return; }
        }
        OnSearch(s, e);
    }

    private async void OnSearch(object s, RoutedEventArgs e)
    {
        if (FromPicker.SelectedDate is not DateTime from || ToPicker.SelectedDate is not DateTime to)
        { UI.Info("Choisissez les deux dates."); return; }
        try
        {
            int? typeId = TypeBox.SelectedItem is RoomType { Id: > 0 } t ? t.Id : null;
            await using var db = DbFactory.Create();
            var all = await new RoomService(db).GetAvailabilityAsync(from.Date, to.Date, typeId);
            var free = all.Count(a => a.State == "Libre");
            Summary.Text = $"{free} chambre(s) libre(s) sur {all.Count}";
            Grid.ItemsSource = OnlyFreeBox.IsChecked == true ? all.Where(a => a.State == "Libre").ToList() : all;
        }
        catch (Exception ex) { UI.Error("Recherche de disponibilité", ex); }
    }
}
