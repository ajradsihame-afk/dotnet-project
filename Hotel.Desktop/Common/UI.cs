using System.Globalization;
using System.Windows;
using Serilog;

namespace Hotel.Desktop.Common;

public static class UI
{
    public static void Error(string context, Exception ex)
    {
        Log.Error(ex, context);
        // Les erreurs métier (InvalidOperationException) s'affichent telles quelles
        var msg = ex is InvalidOperationException ? ex.Message : $"{context} : {ex.Message}";
        MessageBox.Show(msg, ex is InvalidOperationException ? "Opération impossible" : "Erreur", MessageBoxButton.OK,
            ex is InvalidOperationException ? MessageBoxImage.Warning : MessageBoxImage.Error);
    }

    public static bool Confirm(string message) =>
        MessageBox.Show(message, "Confirmation", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;

    public static void Info(string message) => MessageBox.Show(message, "Information", MessageBoxButton.OK, MessageBoxImage.Information);

    /// <summary>Accepte « 1200,50 » comme « 1200.50 ».</summary>
    public static bool TryDecimal(string? text, out decimal value) =>
        decimal.TryParse((text ?? "").Trim().Replace(',', '.'), NumberStyles.Number, CultureInfo.InvariantCulture, out value);
}
