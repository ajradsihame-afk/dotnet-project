using System.Security.Claims;
using Hotel.Core.Enums;
using Hotel.Core.Interfaces;
using Hotel.Data;
using Hotel.Data.Services;
using Hotel.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Hotel.Web.Controllers;

/// <summary>Réserver, voir ses réservations, annuler, télécharger le bon PDF.
/// [Authorize] : il faut être connecté avec un compte client.</summary>
[Authorize(Roles = "Client")]
public class ReservationsController : Controller
{
    private readonly ReservationService _reservations;
    private readonly IEmailService _email;
    private readonly HotelDbContext _db;

    public ReservationsController(ReservationService reservations, IEmailService email, HotelDbContext db)
    {
        _reservations = reservations;
        _email = email;
        _db = db;
    }

    private int CurrentClientId() => int.Parse(User.FindFirstValue("ClientId")!);

    // ---------- Mes réservations ----------

    public async Task<IActionResult> Index()
    {
        var list = await _reservations.GetByClientAsync(CurrentClientId());
        return View(list);
    }

    // ---------- Réserver : 1) page de confirmation ----------

    [HttpGet]
    public async Task<IActionResult> Create(int roomId, DateTime checkIn, DateTime checkOut, int guests)
    {
        var room = await _db.Rooms.AsNoTracking().Include(r => r.RoomType).FirstOrDefaultAsync(r => r.Id == roomId);
        if (room == null) return NotFound();

        return View(new BookingViewModel
        {
            RoomId = room.Id, RoomNumber = room.Number, RoomTypeName = room.RoomType.Name,
            PricePerNight = room.RoomType.PricePerNight,
            CheckIn = checkIn, CheckOut = checkOut, Guests = guests
        });
    }

    // ---------- Réserver : 2) enregistrement + e-mail ----------

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(BookingViewModel model)
    {
        try
        {
            // On réutilise le service d'Oumayma (contrôle de capacité et de disponibilité).
            // Depuis le site, la réservation est « En attente » : l'hôtel la confirme ensuite.
            var created = await _reservations.CreateAsync(CurrentClientId(), model.RoomId,
                model.CheckIn, model.CheckOut, model.Guests, ReservationStatus.Pending);

            // E-mail de confirmation avec le bon PDF en pièce jointe (envoi asynchrone avec await)
            var details = await _reservations.GetDetailsAsync(created.Id);
            if (details?.Client.User != null)
            {
                var pdf = VoucherService.CreatePdf(details);
                await _email.SendAsync(details.Client.User.Email, $"Confirmation de votre réservation {details.Reference}",
                    EmailTemplates.Confirmation(details), pdf, $"Bon-{details.Reference}.pdf");
            }

            TempData["Success"] = $"Réservation {created.Reference} enregistrée ! Un e-mail de confirmation vous a été envoyé.";
            return RedirectToAction(nameof(Details), new { id = created.Id });
        }
        catch (InvalidOperationException ex)   // chambre plus libre, trop de personnes...
        {
            TempData["Error"] = ex.Message;
            return RedirectToAction("Index", "Rooms");
        }
    }

    // ---------- Détail d'une réservation (avec QR Code) ----------

    public async Task<IActionResult> Details(int id)
    {
        var r = await _reservations.GetDetailsAsync(id);
        if (r == null || r.ClientId != CurrentClientId()) return NotFound();   // un client ne voit que ses réservations
        return View(r);
    }

    /// <summary>Image du QR Code (utilisée par la balise img de la page Détails).</summary>
    public async Task<IActionResult> QrCode(int id)
    {
        var r = await _reservations.GetDetailsAsync(id);
        if (r == null || r.ClientId != CurrentClientId()) return NotFound();
        return File(VoucherService.CreateQrCode(r.Reference), "image/png");
    }

    /// <summary>Téléchargement du bon de réservation en PDF.</summary>
    public async Task<IActionResult> Voucher(int id)
    {
        var r = await _reservations.GetDetailsAsync(id);
        if (r == null || r.ClientId != CurrentClientId()) return NotFound();
        return File(VoucherService.CreatePdf(r), "application/pdf", $"Bon-{r.Reference}.pdf");
    }

    // ---------- Annuler ----------

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(int id)
    {
        var r = await _reservations.GetDetailsAsync(id);
        if (r == null || r.ClientId != CurrentClientId()) return NotFound();

        try
        {
            await _reservations.ChangeStatusAsync(id, ReservationStatus.Cancelled);

            if (r.Client.User != null)
                await _email.SendAsync(r.Client.User.Email, $"Annulation de votre réservation {r.Reference}",
                    EmailTemplates.Cancellation(r));

            TempData["Success"] = $"La réservation {r.Reference} a été annulée.";
        }
        catch (InvalidOperationException ex)   // ex : séjour déjà commencé
        {
            TempData["Error"] = ex.Message;
        }
        return RedirectToAction(nameof(Index));
    }
}
