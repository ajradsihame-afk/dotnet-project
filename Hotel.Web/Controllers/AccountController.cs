using System.Security.Claims;
using Hotel.Core.Enums;
using Hotel.Data;
using Hotel.Data.Services;
using Hotel.Web.Models;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Hotel.Web.Controllers;

/// <summary>Création de compte, connexion, déconnexion et profil du client.</summary>
public class AccountController : Controller
{
    private readonly AuthService _auth;
    private readonly ClientService _clients;
    private readonly HotelDbContext _db;

    public AccountController(AuthService auth, ClientService clients, HotelDbContext db)
    {
        _auth = auth;
        _clients = clients;
        _db = db;
    }

    // ---------- Inscription ----------

    [HttpGet]
    public IActionResult Register() => View(new RegisterViewModel());

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterViewModel model)
    {
        if (!ModelState.IsValid) return View(model);
        try
        {
            // AuthService (Sihame) hache le mot de passe et crée aussi la fiche Client
            await _auth.RegisterAsync(model.Email, model.Password, UserRole.Client, model.FirstName, model.LastName);
            await SignInAsync(model.Email, model.Password);
            TempData["Success"] = "Votre compte a été créé. Bienvenue !";
            return RedirectToAction("Index", "Rooms");
        }
        catch (InvalidOperationException ex)   // par exemple « Cet email existe déjà. »
        {
            ModelState.AddModelError("", ex.Message);
            return View(model);
        }
    }

    // ---------- Connexion / déconnexion ----------

    [HttpGet]
    public IActionResult Login(string? returnUrl) => View(new LoginViewModel { ReturnUrl = returnUrl });

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid) return View(model);

        if (!await SignInAsync(model.Email, model.Password))
        {
            ModelState.AddModelError("", "E-mail ou mot de passe incorrect (le site est réservé aux comptes clients).");
            return View(model);
        }

        // Url.IsLocalUrl évite de rediriger vers un autre site
        if (!string.IsNullOrEmpty(model.ReturnUrl) && Url.IsLocalUrl(model.ReturnUrl))
            return Redirect(model.ReturnUrl);
        return RedirectToAction("Index", "Home");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction("Index", "Home");
    }

    /// <summary>
    /// Vérifie l'e-mail et le mot de passe, puis crée le cookie de connexion.
    /// On garde dans le cookie l'Id du client : on en a besoin pour réserver.
    /// </summary>
    private async Task<bool> SignInAsync(string email, string password)
    {
        var user = await _auth.LoginAsync(email, password);
        if (user == null || user.Role != UserRole.Client) return false;

        var client = await _db.Clients.FirstOrDefaultAsync(c => c.UserId == user.Id);
        if (client == null) return false;

        var claims = new List<Claim>
        {
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ClaimTypes.Name, client.FirstName),
            new Claim(ClaimTypes.Email, user.Email),
            new Claim(ClaimTypes.Role, "Client"),
            new Claim("ClientId", client.Id.ToString())
        };
        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(identity));
        return true;
    }

    // ---------- Profil ----------

    [Authorize(Roles = "Client")]
    [HttpGet]
    public async Task<IActionResult> Profile()
    {
        var client = await _clients.GetByIdAsync(CurrentClientId());
        if (client == null) return NotFound();

        return View(new ProfileViewModel
        {
            Email = User.FindFirstValue(ClaimTypes.Email) ?? "",
            FirstName = client.FirstName, LastName = client.LastName,
            Phone = client.Phone, Address = client.Address, City = client.City, Country = client.Country
        });
    }

    [Authorize(Roles = "Client")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Profile(ProfileViewModel model)
    {
        model.Email = User.FindFirstValue(ClaimTypes.Email) ?? "";
        if (!ModelState.IsValid) return View(model);

        var client = await _clients.GetByIdAsync(CurrentClientId());
        if (client == null) return NotFound();

        client.FirstName = model.FirstName;
        client.LastName = model.LastName;
        client.Phone = model.Phone;
        client.Address = model.Address;
        client.City = model.City;
        client.Country = model.Country;
        await _clients.UpdateAsync(client);

        TempData["Success"] = "Profil enregistré.";
        return RedirectToAction(nameof(Profile));
    }

    private int CurrentClientId() => int.Parse(User.FindFirstValue("ClientId")!);
}
