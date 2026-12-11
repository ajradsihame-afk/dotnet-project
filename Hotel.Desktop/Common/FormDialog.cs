using System.Collections;
using System.Windows;
using System.Windows.Controls;

namespace Hotel.Desktop.Common;

/// <summary>Petite fenêtre de saisie construite en code : libellé + champ par ligne, validation avant fermeture.</summary>
public class FormDialog : Window
{
    private readonly StackPanel _fields = new() { Margin = new Thickness(16, 14, 16, 4) };

    /// <summary>Retourne un message d'erreur, ou null si la saisie est valide.</summary>
    public Func<string?>? Validate { get; set; }

    public FormDialog(string title, double width = 440)
    {
        Title = title; Width = width; SizeToContent = SizeToContent.Height;
        WindowStartupLocation = WindowStartupLocation.CenterOwner; ResizeMode = ResizeMode.NoResize;
        Owner = Application.Current?.MainWindow;

        var ok = new Button { Content = "Enregistrer", IsDefault = true, Width = 100, Margin = new Thickness(0, 0, 8, 0) };
        var cancel = new Button { Content = "Annuler", IsCancel = true, Width = 90 };
        ok.Click += (_, _) =>
        {
            var err = Validate?.Invoke();
            if (err != null) { MessageBox.Show(err, "Saisie incomplète", MessageBoxButton.OK, MessageBoxImage.Warning); return; }
            DialogResult = true;
        };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(16, 8, 16, 14) };
        buttons.Children.Add(ok); buttons.Children.Add(cancel);

        var root = new DockPanel();
        DockPanel.SetDock(buttons, Dock.Bottom);
        root.Children.Add(buttons); root.Children.Add(_fields);
        Content = root;
    }

    private T Row<T>(string label, T control) where T : FrameworkElement
    {
        _fields.Children.Add(new TextBlock { Text = label, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 6, 0, 2) });
        _fields.Children.Add(control);
        return control;
    }

    public TextBox AddText(string label, string? value = "", bool multiline = false)
    {
        var tb = new TextBox { Text = value ?? "", Padding = new Thickness(4) };
        if (multiline) { tb.AcceptsReturn = true; tb.TextWrapping = TextWrapping.Wrap; tb.Height = 70; tb.VerticalScrollBarVisibility = ScrollBarVisibility.Auto; }
        return Row(label, tb);
    }

    public ComboBox AddCombo(string label, IEnumerable items, object? selected = null, string? displayPath = null)
    {
        var cb = new ComboBox { ItemsSource = items, Padding = new Thickness(4) };
        if (displayPath != null) cb.DisplayMemberPath = displayPath;
        if (selected != null) cb.SelectedItem = selected; else if (cb.Items.Count > 0) cb.SelectedIndex = 0;
        return Row(label, cb);
    }

    public DatePicker AddDate(string label, DateTime? value) => Row(label, new DatePicker { SelectedDate = value });

    public TextBlock AddInfo(string label, string text) => Row(label, new TextBlock { Text = text, FontSize = 15, Foreground = System.Windows.Media.Brushes.DarkGoldenrod, TextWrapping = TextWrapping.Wrap });
}
