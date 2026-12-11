using System.Windows;
using System.Windows.Controls;
using Hotel.Data.Services;
using Hotel.Desktop.Common;
using Microsoft.Win32;

namespace Hotel.Desktop.Views;

/// <summary>Export des listes en Excel / CSV et import des clients.</summary>
public partial class ImportExportView : UserControl
{
    public ImportExportView() => InitializeComponent();

    private async void OnExportExcel(object s, RoutedEventArgs e) => await ExportAsync(excel: true);
    private async void OnExportCsv(object s, RoutedEventArgs e) => await ExportAsync(excel: false);

    private async Task ExportAsync(bool excel)
    {
        try
        {
            // 1. Lire les données choisies
            await using var db = DbFactory.Create();
            var service = new ImportExportService(db);
            DataTableSimple table = ListBox.SelectedIndex switch
            {
                1 => await service.GetReservationsAsync(),
                2 => await service.GetPaymentsAsync(),
                _ => await service.GetClientsAsync()
            };

            // 2. Demander où enregistrer le fichier
            var dialog = new SaveFileDialog
            {
                FileName = $"{table.Name}-{DateTime.Now:yyyyMMdd}",
                Filter = excel ? "Excel (*.xlsx)|*.xlsx" : "CSV (*.csv)|*.csv"
            };
            if (dialog.ShowDialog() != true) return;

            // 3. Écrire le fichier
            if (excel) ImportExportService.SaveExcel(table, dialog.FileName);
            else ImportExportService.SaveCsv(table, dialog.FileName);

            UI.Info($"{table.Rows.Count} ligne(s) exportée(s) dans {dialog.FileName}");
        }
        catch (Exception ex) { UI.Error("Export", ex); }
    }

    private async void OnImport(object s, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Filter = "Excel ou CSV (*.xlsx;*.csv)|*.xlsx;*.csv" };
        if (dialog.ShowDialog() != true) return;

        try
        {
            await using var db = DbFactory.Create();
            var report = await new ImportExportService(db).ImportClientsAsync(dialog.FileName);
            ReportBox.Text = string.Join(Environment.NewLine, report);   // une ligne par message
        }
        catch (Exception ex) { UI.Error("Import", ex); }
    }
}
