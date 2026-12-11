using Hotel.Core.Entities;

namespace Hotel.Data.Services;

/// <summary>Textes des e-mails envoyés aux clients (HTML simple).</summary>
public static class EmailTemplates
{
    public static string Confirmation(Reservation r) => $@"
        <h2>Merci pour votre réservation, {r.Client.FirstName} !</h2>
        <p>Votre réservation <b>{r.Reference}</b> est bien enregistrée.</p>
        <ul>
            <li>Chambre : {r.Room.Number} ({r.Room.RoomType.Name})</li>
            <li>Arrivée : {r.CheckIn:dd/MM/yyyy}</li>
            <li>Départ : {r.CheckOut:dd/MM/yyyy}</li>
            <li>Personnes : {r.Guests}</li>
            <li>Total : {r.TotalAmount:N2} MAD</li>
        </ul>
        <p>Vous trouverez votre bon de réservation (avec QR Code) en pièce jointe.</p>
        <p>À bientôt,<br/>Hôtel Atlas</p>";

    public static string Cancellation(Reservation r) => $@"
        <h2>Réservation annulée</h2>
        <p>Bonjour {r.Client.FirstName},</p>
        <p>Votre réservation <b>{r.Reference}</b> du {r.CheckIn:dd/MM/yyyy} au {r.CheckOut:dd/MM/yyyy} a été annulée.</p>
        <p>Hôtel Atlas</p>";
}
