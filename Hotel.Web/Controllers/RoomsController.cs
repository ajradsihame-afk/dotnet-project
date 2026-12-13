using Hotel.Data;
using Hotel.Data.Services;
using Hotel.Web.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Hotel.Web.Controllers;

/// <summary>Consultation des chambres (visible sans être connecté).</summary>
public class RoomsController : Controller
{
    private readonly HotelDbContext _db;
    private readonly RoomService _rooms;

    public RoomsController(HotelDbContext db, RoomService rooms)
    {
        _db = db;
        _rooms = rooms;
    }

    // GET /Rooms                       → liste des types de chambres
    // GET /Rooms?checkIn=..&checkOut=.. → + chambres libres sur la période
    public async Task<IActionResult> Index(DateTime? checkIn, DateTime? checkOut, int guests = 1)
    {
        var model = new RoomsPageViewModel
        {
            // Types de chambres avec leurs photos (ajoutées par le back-office)
            RoomTypes = await _db.RoomTypes.AsNoTracking().Include(t => t.Images).OrderBy(t => t.PricePerNight).ToListAsync(),
            Guests = guests
        };

        // Le client a lancé une recherche ?
        if (checkIn.HasValue && checkOut.HasValue)
        {
            model.CheckIn = checkIn.Value.Date;
            model.CheckOut = checkOut.Value.Date;

            if (model.CheckIn < DateTime.Today)
                ModelState.AddModelError("", "La date d'arrivée ne peut pas être dans le passé.");
            else if (model.CheckOut <= model.CheckIn)
                ModelState.AddModelError("", "La date de départ doit être après la date d'arrivée.");
            else
            {
                // Méthode d'Oumayma : chambres sans réservation sur la période
                var free = await _rooms.GetFreeRoomsAsync(model.CheckIn, model.CheckOut);
                model.FreeRooms = free.Where(r => r.RoomType.Capacity >= guests).ToList();
            }
        }

        return View(model);
    }
}
