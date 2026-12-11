using Hotel.Core.Common;
using Hotel.Core.Entities;
using Hotel.Data.Extensions;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace Hotel.Data.Services;

/// <summary>Gestion des types de chambres : tarifs, capacité et images.</summary>
public class RoomTypeService
{
    private static readonly string[] AllowedExt = { ".jpg", ".jpeg", ".png", ".webp" };
    private const long MaxImageBytes = 5 * 1024 * 1024;

    private readonly HotelDbContext _db;
    private readonly string _imagesFolder;   // dossier physique (ex. Hotel.Web/wwwroot/images/rooms)

    public RoomTypeService(HotelDbContext db, string imagesFolder)
    { _db = db; _imagesFolder = imagesFolder; }

    public Task<PagedResult<RoomType>> GetPagedAsync(string? search, int? minCapacity, decimal? maxPrice,
        string? sortBy, bool desc, int page, int pageSize)
    {
        var q = _db.RoomTypes.AsNoTracking().Include(t => t.Rooms).Include(t => t.Images).AsQueryable();
        if (!string.IsNullOrWhiteSpace(search))
            q = q.Where(t => t.Name.Contains(search) || (t.Description != null && t.Description.Contains(search)));
        if (minCapacity.HasValue) q = q.Where(t => t.Capacity >= minCapacity.Value);
        if (maxPrice.HasValue) q = q.Where(t => t.PricePerNight <= maxPrice.Value);

        q = (sortBy, desc) switch
        {
            ("PricePerNight", false) => q.OrderBy(t => t.PricePerNight),
            ("PricePerNight", true)  => q.OrderByDescending(t => t.PricePerNight),
            ("Capacity", false)      => q.OrderBy(t => t.Capacity),
            ("Capacity", true)       => q.OrderByDescending(t => t.Capacity),
            ("Name", true)           => q.OrderByDescending(t => t.Name),
            _                        => q.OrderBy(t => t.Name)
        };
        return q.ToPagedAsync(page, pageSize);
    }

    public Task<List<RoomType>> GetAllAsync() => _db.RoomTypes.AsNoTracking().OrderBy(t => t.Name).ToListAsync();

    private static void Validate(RoomType t)
    {
        if (string.IsNullOrWhiteSpace(t.Name)) throw new InvalidOperationException("Le nom est obligatoire.");
        if (t.PricePerNight <= 0) throw new InvalidOperationException("Le tarif par nuit doit être supérieur à 0.");
        if (t.Capacity < 1 || t.Capacity > 20) throw new InvalidOperationException("La capacité doit être comprise entre 1 et 20.");
    }

    public async Task AddAsync(RoomType t)
    {
        Validate(t);
        if (await _db.RoomTypes.AnyAsync(x => x.Name == t.Name))
            throw new InvalidOperationException("Un type de chambre porte déjà ce nom.");
        _db.RoomTypes.Add(new RoomType { Name = t.Name.Trim(), Description = t.Description, PricePerNight = t.PricePerNight, Capacity = t.Capacity });
        await _db.SaveChangesAsync();
        Log.Information("Type de chambre ajouté : {Name} ({Price} MAD)", t.Name, t.PricePerNight);
    }

    public async Task UpdateAsync(RoomType t)
    {
        Validate(t);
        var e = await _db.RoomTypes.FindAsync(t.Id) ?? throw new InvalidOperationException("Type introuvable.");
        if (await _db.RoomTypes.AnyAsync(x => x.Name == t.Name && x.Id != t.Id))
            throw new InvalidOperationException("Un autre type de chambre porte déjà ce nom.");
        var oldPrice = e.PricePerNight;
        e.Name = t.Name.Trim(); e.Description = t.Description; e.PricePerNight = t.PricePerNight; e.Capacity = t.Capacity;
        await _db.SaveChangesAsync();
        Log.Information("Type de chambre {Id} modifié (tarif {Old} → {New})", t.Id, oldPrice, t.PricePerNight);
    }

    public async Task DeleteAsync(int id)
    {
        var t = await _db.RoomTypes.Include(x => x.Images).Include(x => x.Rooms).FirstOrDefaultAsync(x => x.Id == id);
        if (t == null) return;
        if (t.Rooms.Any()) throw new InvalidOperationException($"Impossible : {t.Rooms.Count} chambre(s) utilisent ce type.");
        foreach (var img in t.Images) DeleteFile(img.ImagePath);
        _db.RoomTypes.Remove(t);
        await _db.SaveChangesAsync();
        Log.Information("Type de chambre supprimé : {Id}", id);
    }

    // ---------------- Images ----------------

    public Task<List<RoomImage>> GetImagesAsync(int roomTypeId) =>
        _db.RoomImages.AsNoTracking().Where(i => i.RoomTypeId == roomTypeId).OrderByDescending(i => i.IsMain).ThenBy(i => i.Id).ToListAsync();

    /// <summary>Copie l'image dans le dossier du site web et l'enregistre (chemin relatif à wwwroot).</summary>
    public async Task<RoomImage> AddImageAsync(int roomTypeId, string sourcePath)
    {
        var ext = Path.GetExtension(sourcePath).ToLowerInvariant();
        if (!AllowedExt.Contains(ext)) throw new InvalidOperationException("Formats acceptés : JPG, PNG, WEBP.");
        if (new FileInfo(sourcePath).Length > MaxImageBytes) throw new InvalidOperationException("Image trop lourde (5 Mo maximum).");
        if (!await _db.RoomTypes.AnyAsync(t => t.Id == roomTypeId)) throw new InvalidOperationException("Type introuvable.");

        Directory.CreateDirectory(_imagesFolder);
        var name = $"{Guid.NewGuid():N}{ext}";
        File.Copy(sourcePath, Path.Combine(_imagesFolder, name));

        var first = !await _db.RoomImages.AnyAsync(i => i.RoomTypeId == roomTypeId);
        var img = new RoomImage { RoomTypeId = roomTypeId, ImagePath = $"images/rooms/{name}", IsMain = first };
        _db.RoomImages.Add(img);
        await _db.SaveChangesAsync();
        Log.Information("Image ajoutée au type {Id} : {Path}", roomTypeId, img.ImagePath);
        return img;
    }

    public async Task SetMainImageAsync(int imageId)
    {
        var img = await _db.RoomImages.FindAsync(imageId) ?? throw new InvalidOperationException("Image introuvable.");
        var all = await _db.RoomImages.Where(i => i.RoomTypeId == img.RoomTypeId).ToListAsync();
        foreach (var i in all) i.IsMain = i.Id == imageId;
        await _db.SaveChangesAsync();
    }

    public async Task DeleteImageAsync(int imageId)
    {
        var img = await _db.RoomImages.FindAsync(imageId);
        if (img == null) return;
        var typeId = img.RoomTypeId; var wasMain = img.IsMain;
        DeleteFile(img.ImagePath);
        _db.RoomImages.Remove(img);
        await _db.SaveChangesAsync();
        if (wasMain)   // une autre image devient principale
        {
            var next = await _db.RoomImages.Where(i => i.RoomTypeId == typeId).OrderBy(i => i.Id).FirstOrDefaultAsync();
            if (next != null) { next.IsMain = true; await _db.SaveChangesAsync(); }
        }
    }

    private void DeleteFile(string imagePath)
    {
        try
        {
            var file = Path.Combine(_imagesFolder, Path.GetFileName(imagePath));
            if (File.Exists(file)) File.Delete(file);
        }
        catch (Exception ex) { Log.Warning(ex, "Suppression du fichier image impossible : {Path}", imagePath); }
    }
}
