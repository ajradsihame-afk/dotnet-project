using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using Hotel.Core.Entities;
using Hotel.Data;
using Hotel.Data.Services;
using Microsoft.Win32;

namespace Hotel.Desktop.Common;

/// <summary>Gestion des images d'un type de chambre : ajout, image principale, suppression, aperçu.</summary>
public class RoomImagesWindow : Window
{
    private readonly RoomType _type;
    private readonly ListBox _list = new() { Width = 240, DisplayMemberPath = "Label" };
    private readonly Image _preview = new() { Stretch = System.Windows.Media.Stretch.Uniform };

    private record Item(RoomImage Image) { public string Label => (Image.IsMain ? "★ " : "") + Path.GetFileName(Image.ImagePath); }

    public RoomImagesWindow(RoomType type)
    {
        _type = type;
        Title = $"Images – {type.Name}"; Width = 760; Height = 460;
        WindowStartupLocation = WindowStartupLocation.CenterOwner; Owner = Application.Current?.MainWindow;

        var add = new Button { Content = "Ajouter…", Margin = new Thickness(0, 0, 6, 0), Padding = new Thickness(10, 3, 10, 3) };
        var main = new Button { Content = "Définir comme principale", Margin = new Thickness(0, 0, 6, 0), Padding = new Thickness(10, 3, 10, 3) };
        var del = new Button { Content = "Supprimer", Padding = new Thickness(10, 3, 10, 3) };
        add.Click += async (_, _) => await AddAsync();
        main.Click += async (_, _) => await SetMainAsync();
        del.Click += async (_, _) => await DeleteAsync();
        _list.SelectionChanged += (_, _) => ShowPreview();

        var bar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(10) };
        bar.Children.Add(add); bar.Children.Add(main); bar.Children.Add(del);
        var root = new DockPanel();
        DockPanel.SetDock(bar, Dock.Bottom); DockPanel.SetDock(_list, Dock.Left);
        root.Children.Add(bar); root.Children.Add(_list);
        root.Children.Add(new Border { Margin = new Thickness(10), BorderBrush = System.Windows.Media.Brushes.LightGray, BorderThickness = new Thickness(1), Child = _preview });
        Content = root;
        Loaded += async (_, _) => await ReloadAsync();
    }

    private RoomTypeService Svc(HotelDbContext db) => new(db, DbFactory.RoomImagesFolder);

    private async Task ReloadAsync()
    {
        try
        {
            await using var db = DbFactory.Create();
            var imgs = await Svc(db).GetImagesAsync(_type.Id);
            _list.ItemsSource = imgs.Select(i => new Item(i)).ToList();
            if (_list.Items.Count > 0) _list.SelectedIndex = 0; else _preview.Source = null;
        }
        catch (Exception ex) { UI.Error("Chargement des images", ex); }
    }

    private void ShowPreview()
    {
        _preview.Source = null;
        if (_list.SelectedItem is not Item it) return;
        var file = Path.Combine(DbFactory.WebRoot, it.Image.ImagePath.Replace('/', Path.DirectorySeparatorChar));
        if (!File.Exists(file)) return;
        var bmp = new BitmapImage();
        bmp.BeginInit(); bmp.CacheOption = BitmapCacheOption.OnLoad; bmp.UriSource = new Uri(file); bmp.EndInit();   // OnLoad : ne verrouille pas le fichier
        _preview.Source = bmp;
    }

    private async Task AddAsync()
    {
        var dlg = new OpenFileDialog { Filter = "Images|*.jpg;*.jpeg;*.png;*.webp", Multiselect = true };
        if (dlg.ShowDialog() != true) return;
        try
        {
            foreach (var f in dlg.FileNames)
            {
                await using var db = DbFactory.Create();
                await Svc(db).AddImageAsync(_type.Id, f);
            }
            await ReloadAsync();
        }
        catch (Exception ex) { UI.Error("Ajout d'une image", ex); }
    }

    private async Task SetMainAsync()
    {
        if (_list.SelectedItem is not Item it) return;
        try { await using var db = DbFactory.Create(); await Svc(db).SetMainImageAsync(it.Image.Id); await ReloadAsync(); }
        catch (Exception ex) { UI.Error("Image principale", ex); }
    }

    private async Task DeleteAsync()
    {
        if (_list.SelectedItem is not Item it || !UI.Confirm("Supprimer cette image ?")) return;
        try { await using var db = DbFactory.Create(); await Svc(db).DeleteImageAsync(it.Image.Id); await ReloadAsync(); }
        catch (Exception ex) { UI.Error("Suppression de l'image", ex); }
    }
}
