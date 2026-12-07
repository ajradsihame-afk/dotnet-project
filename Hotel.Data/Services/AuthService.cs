using Hotel.Core.Entities;
using Hotel.Core.Enums;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace Hotel.Data.Services;

public class AuthService
{
    private readonly HotelDbContext _db;
    public AuthService(HotelDbContext db) => _db = db;

    public async Task<User?> LoginAsync(string email, string password)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Email == email && u.IsActive);
        if (user == null || !BCrypt.Net.BCrypt.Verify(password, user.PasswordHash))
        {
            Log.Warning("Échec de connexion pour {Email}", email);
            return null;
        }
        user.LastLoginAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        Log.Information("Connexion réussie : {Email} ({Role})", email, user.Role);
        return user;
    }

    public async Task<User> RegisterAsync(string email, string password, UserRole role,
                                          string firstName = "", string lastName = "")
    {
        if (await _db.Users.AnyAsync(u => u.Email == email))
            throw new InvalidOperationException("Cet email existe déjà.");

        var user = new User
        {
            Email = email,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(password),
            Role = role
        };
        if (role == UserRole.Client)
            user.Client = new Client { FirstName = firstName, LastName = lastName };

        _db.Users.Add(user);
        await _db.SaveChangesAsync();
        Log.Information("Nouvel utilisateur créé : {Email} ({Role})", email, role);
        return user;
    }
}