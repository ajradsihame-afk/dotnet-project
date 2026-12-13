using Hotel.Core.Common;
using Hotel.Core.Entities;
using Hotel.Core.Enums;
using Hotel.Data.Extensions;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace Hotel.Data.Services;

/// <summary>Gestion des utilisateurs du back-office (Admin et Employé).</summary>
public class UserService
{
    private readonly HotelDbContext _db;
    public UserService(HotelDbContext db) => _db = db;

    // Compte administrateur créé au premier démarrage (base vide)
    public const string DefaultAdminEmail = "admin@hotel.ma";
    public const string DefaultAdminPassword = "Admin123!";

    /// <summary>Si aucun utilisateur n'existe, on crée un admin par défaut. Retourne true si créé.</summary>
    public async Task<bool> EnsureDefaultAdminAsync()
    {
        if (await _db.Users.AnyAsync(u => u.Role == UserRole.Admin)) return false;

        _db.Users.Add(new User
        {
            Email = DefaultAdminEmail,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(DefaultAdminPassword),
            Role = UserRole.Admin
        });
        await _db.SaveChangesAsync();
        Log.Information("Admin par défaut créé : {Email}", DefaultAdminEmail);
        return true;
    }

    /// <summary>Liste paginée des employés/admins avec recherche, filtre par rôle et tri.</summary>
    public Task<PagedResult<User>> GetPagedAsync(string? search, UserRole? role, string? sortBy, bool desc, int page, int pageSize)
    {
        // On ne montre que le personnel (pas les comptes clients du site web)
        var q = _db.Users.AsNoTracking().Where(u => u.Role != UserRole.Client);

        if (!string.IsNullOrWhiteSpace(search))
            q = q.Where(u => u.Email.Contains(search));

        if (role != null)
            q = q.Where(u => u.Role == role);

        q = (sortBy, desc) switch
        {
            ("Email", false)       => q.OrderBy(u => u.Email),
            ("Email", true)        => q.OrderByDescending(u => u.Email),
            ("Role", false)        => q.OrderBy(u => u.Role),
            ("Role", true)         => q.OrderByDescending(u => u.Role),
            ("LastLoginAt", false) => q.OrderBy(u => u.LastLoginAt),
            ("LastLoginAt", true)  => q.OrderByDescending(u => u.LastLoginAt),
            ("CreatedAt", false)   => q.OrderBy(u => u.CreatedAt),
            _                      => q.OrderByDescending(u => u.CreatedAt)
        };

        return q.ToPagedAsync(page, pageSize);
    }

    public async Task AddAsync(string email, string password, UserRole role, bool isActive)
    {
        if (await _db.Users.AnyAsync(u => u.Email == email))
            throw new InvalidOperationException("Cet e-mail existe déjà.");

        _db.Users.Add(new User
        {
            Email = email,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(password),   // mot de passe haché
            Role = role,
            IsActive = isActive
        });
        await _db.SaveChangesAsync();
        Log.Information("Utilisateur ajouté : {Email} ({Role})", email, role);
    }

    /// <summary>Modifie un utilisateur. Si newPassword est vide, on garde l'ancien mot de passe.</summary>
    public async Task UpdateAsync(int id, string email, string? newPassword, UserRole role, bool isActive)
    {
        var user = await _db.Users.FindAsync(id) ?? throw new InvalidOperationException("Utilisateur introuvable.");

        if (await _db.Users.AnyAsync(u => u.Email == email && u.Id != id))
            throw new InvalidOperationException("Cet e-mail existe déjà.");

        user.Email = email;
        user.Role = role;
        user.IsActive = isActive;
        if (!string.IsNullOrWhiteSpace(newPassword))
            user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(newPassword);

        await _db.SaveChangesAsync();
        Log.Information("Utilisateur modifié : {Id}", id);
    }

    public async Task DeleteAsync(int id)
    {
        var user = await _db.Users.FindAsync(id);
        if (user == null) return;

        // On garde toujours au moins un admin
        if (user.Role == UserRole.Admin && await _db.Users.CountAsync(u => u.Role == UserRole.Admin) == 1)
            throw new InvalidOperationException("Impossible de supprimer le dernier administrateur.");

        _db.Users.Remove(user);
        await _db.SaveChangesAsync();
        Log.Information("Utilisateur supprimé : {Id}", id);
    }
}
