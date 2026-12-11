using Hotel.Core.Entities;
using Hotel.Core.Enums;

namespace Hotel.Data.Models;

/// <summary>Libellés français des énumérations.</summary>
public static class FrLabels
{
    public static string Status(ReservationStatus s) => s switch
    {
        ReservationStatus.Pending => "En attente",
        ReservationStatus.Confirmed => "Confirmée",
        ReservationStatus.CheckedIn => "Arrivée effectuée",
        ReservationStatus.CheckedOut => "Séjour terminé",
        ReservationStatus.Cancelled => "Annulée",
        _ => s.ToString()
    };
    public static string Method(PaymentMethod m) => m switch
    {
        PaymentMethod.Cash => "Espèces",
        PaymentMethod.Card => "Carte bancaire",
        PaymentMethod.Transfer => "Virement",
        _ => m.ToString()
    };
    public static string Room(RoomStatus s) => s switch
    {
        RoomStatus.Available => "Disponible",
        RoomStatus.Occupied => "Occupée",
        RoomStatus.Maintenance => "En maintenance",
        _ => s.ToString()
    };
}

public class RoomAvailability
{
    public int RoomId { get; set; }
    public string Number { get; set; } = "";
    public int Floor { get; set; }
    public string TypeName { get; set; } = "";
    public decimal PricePerNight { get; set; }
    public string State { get; set; } = "Libre";          // Libre | Occupée | Maintenance
    public string? Reference { get; set; }
    public string? ClientName { get; set; }
    public string? Period { get; set; }
}

public class ReservationRow
{
    public int Id { get; set; }
    public string Reference { get; set; } = "";
    public int ClientId { get; set; }
    public string ClientName { get; set; } = "";
    public int RoomId { get; set; }
    public string RoomNumber { get; set; } = "";
    public string RoomType { get; set; } = "";
    public DateTime CheckIn { get; set; }
    public DateTime CheckOut { get; set; }
    public int Nights { get; set; }
    public int Guests { get; set; }
    public decimal Total { get; set; }
    public decimal Paid { get; set; }
    public decimal Balance => Total - Paid;
    public ReservationStatus Status { get; set; }
    public string StatusLabel => FrLabels.Status(Status);
    public string Display => $"{Reference} – {ClientName} – solde {Balance:N2} MAD";
}

public class PaymentRow
{
    public int Id { get; set; }
    public int ReservationId { get; set; }
    public string Reference { get; set; } = "";
    public string ClientName { get; set; } = "";
    public decimal Amount { get; set; }
    public PaymentMethod Method { get; set; }
    public string MethodLabel => FrLabels.Method(Method);
    public DateTime PaidAt { get; set; }
}
