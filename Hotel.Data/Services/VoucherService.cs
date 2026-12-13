using Hotel.Core.Entities;
using Hotel.Data.Models;
using QRCoder;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace Hotel.Data.Services;

/// <summary>
/// Bon de réservation : QR Code (QRCoder) + document PDF (QuestPDF).
/// Utilisé par le back-office (Desktop) et le front-office (Web).
/// </summary>
public static class VoucherService
{
    /// <summary>Image PNG d'un QR Code qui contient le texte donné (ici la référence de la réservation).</summary>
    public static byte[] CreateQrCode(string text)
    {
        return PngByteQRCodeHelper.GetQRCode(text, QRCodeGenerator.ECCLevel.Q, 10);
    }

    /// <summary>
    /// Crée le PDF du bon de réservation.
    /// La réservation doit être chargée avec Client, Room.RoomType et Payments
    /// (voir ReservationService.GetDetailsAsync).
    /// </summary>
    public static byte[] CreatePdf(Reservation r)
    {
        // Licence gratuite de QuestPDF pour les projets étudiants / petites structures
        QuestPDF.Settings.License = LicenseType.Community;

        var qrCode = CreateQrCode(r.Reference);
        var nights = (r.CheckOut - r.CheckIn).Days;
        var paid = r.Payments.Sum(p => p.Amount);
        var email = r.Client.User?.Email ?? "-";

        var document = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(40);
                page.DefaultTextStyle(x => x.FontSize(12));

                // En-tête
                page.Header().Column(col =>
                {
                    col.Item().Text("Hôtel Atlas").FontSize(24).Bold().FontColor(Colors.Blue.Darken2);
                    col.Item().Text("Bon de réservation").FontSize(16);
                    col.Item().PaddingVertical(5).LineHorizontal(1);
                });

                // Contenu : informations à gauche, QR Code à droite
                page.Content().PaddingVertical(10).Row(row =>
                {
                    row.RelativeItem().Column(col =>
                    {
                        col.Spacing(6);
                        col.Item().Text($"Référence : {r.Reference}").Bold().FontSize(14);
                        col.Item().Text($"Statut : {FrLabels.Status(r.Status)}");
                        col.Item().PaddingTop(10).Text("Client").Bold();
                        col.Item().Text($"{r.Client.FirstName} {r.Client.LastName}");
                        col.Item().Text($"E-mail : {email}");
                        col.Item().Text($"Téléphone : {r.Client.Phone ?? "-"}");
                        col.Item().PaddingTop(10).Text("Séjour").Bold();
                        col.Item().Text($"Chambre {r.Room.Number} - {r.Room.RoomType.Name}");
                        col.Item().Text($"Arrivée : {r.CheckIn:dd/MM/yyyy}    Départ : {r.CheckOut:dd/MM/yyyy}");
                        col.Item().Text($"{nights} nuit(s) - {r.Guests} personne(s)");
                        col.Item().PaddingTop(10).Text("Montant").Bold();
                        col.Item().Text($"Total : {r.TotalAmount:N2} MAD");
                        col.Item().Text($"Déjà payé : {paid:N2} MAD");
                        col.Item().Text($"Reste à payer : {r.TotalAmount - paid:N2} MAD").Bold();
                    });

                    row.ConstantItem(150).Column(col =>
                    {
                        col.Item().Image(qrCode);
                        col.Item().AlignCenter().Text("Présentez ce QR Code à la réception").FontSize(9);
                    });
                });

                // Pied de page
                page.Footer().AlignCenter()
                    .Text($"Document généré le {DateTime.Now:dd/MM/yyyy HH:mm}").FontSize(9).FontColor(Colors.Grey.Medium);
            });
        });

        return document.GeneratePdf();
    }
}
