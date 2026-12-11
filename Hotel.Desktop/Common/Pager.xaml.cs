using System.Windows;
using System.Windows.Controls;

namespace Hotel.Desktop.Common;

/// <summary>Barre de pagination réutilisable : l'hôte écoute PageChanged et recharge ses données.</summary>
public partial class Pager : UserControl
{
    private int _total;
    public int Page { get; private set; } = 1;
    public int PageSize => int.Parse(((ComboBoxItem)SizeBox.SelectedItem).Content.ToString()!);
    public int TotalPages => Math.Max(1, (int)Math.Ceiling(_total / (double)PageSize));
    public event EventHandler? PageChanged;

    public Pager() => InitializeComponent();

    public void SetResult(int page, int totalCount)
    {
        Page = page; _total = totalCount;
        InfoText.Text = totalCount == 0 ? "Aucun résultat" : $"Page {Page} / {TotalPages}  ({totalCount} résultat(s))";
        FirstBtn.IsEnabled = PrevBtn.IsEnabled = Page > 1;
        NextBtn.IsEnabled = LastBtn.IsEnabled = Page < TotalPages;
    }

    private void Go(int page) { Page = Math.Clamp(page, 1, TotalPages); PageChanged?.Invoke(this, EventArgs.Empty); }
    private void OnFirst(object s, RoutedEventArgs e) => Go(1);
    private void OnPrev(object s, RoutedEventArgs e) => Go(Page - 1);
    private void OnNext(object s, RoutedEventArgs e) => Go(Page + 1);
    private void OnLast(object s, RoutedEventArgs e) => Go(TotalPages);
    private void OnSizeChanged(object s, SelectionChangedEventArgs e) { if (IsLoaded) Go(1); }
}
