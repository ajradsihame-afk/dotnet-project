using Hotel.Core.Enums;
namespace Hotel.Core.Entities;
public class Payment
{
    public int Id { get; set; }
    public int ReservationId { get; set; }
    public decimal Amount { get; set; }
    public PaymentMethod Method { get; set; }
    public DateTime PaidAt { get; set; } = DateTime.UtcNow;

    public Reservation Reservation { get; set; } = null!;
}