using Hotel.Core.Entities;

namespace Hotel.Web.Models;

/// <summary>Page « Nos chambres » : les types de chambres + le résultat de la recherche par dates.</summary>
public class RoomsPageViewModel
{
    public List<RoomType> RoomTypes { get; set; } = new();

    // Formulaire de recherche
    public DateTime CheckIn { get; set; } = DateTime.Today.AddDays(1);
    public DateTime CheckOut { get; set; } = DateTime.Today.AddDays(2);
    public int Guests { get; set; } = 1;

    // Résultat : null tant que le client n'a pas cherché
    public List<Room>? FreeRooms { get; set; }
    public int Nights => (CheckOut.Date - CheckIn.Date).Days;
}

/// <summary>Page de confirmation avant de réserver.</summary>
public class BookingViewModel
{
    public int RoomId { get; set; }
    public string RoomNumber { get; set; } = "";
    public string RoomTypeName { get; set; } = "";
    public decimal PricePerNight { get; set; }
    public DateTime CheckIn { get; set; }
    public DateTime CheckOut { get; set; }
    public int Guests { get; set; }
    public int Nights => (CheckOut.Date - CheckIn.Date).Days;
    public decimal Total => Nights * PricePerNight;
}
