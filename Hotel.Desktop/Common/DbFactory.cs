using System.IO;
using System.Text.Json;
using Hotel.Data;
using Hotel.Data.Services;
using Microsoft.EntityFrameworkCore;

namespace Hotel.Desktop.Common;

/// <summary>Création du contexte EF (appsettings.json) et localisation du dossier des images du site web.</summary>
public static class DbFactory
{
    private static readonly Lazy<string> ConnectionString = new(() =>
    {
        var path = Path.Combine(AppContext.BaseDirectory, "appsettings.json");
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        return doc.RootElement.GetProperty("ConnectionStrings").GetProperty("Default").GetString()!;
    });

    public static HotelDbContext Create()
    {
        var cs = ConnectionString.Value;
        return new HotelDbContext(new DbContextOptionsBuilder<HotelDbContext>().UseMySql(cs, ServerVersion.AutoDetect(cs)).Options);
    }

    /// <summary>Paramètres e-mail (section "Email" de appsettings.json) - partie Mohssine.</summary>
    public static EmailSettings EmailSettings { get; } = ReadEmailSettings();

    private static EmailSettings ReadEmailSettings()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "appsettings.json");
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        if (!doc.RootElement.TryGetProperty("Email", out var section)) return new EmailSettings { Enabled = false };
        return section.Deserialize<EmailSettings>() ?? new EmailSettings { Enabled = false };
    }

    /// <summary>Dossier wwwroot de Hotel.Web (recherché en remontant depuis l'exécutable), sinon un dossier local.</summary>
    public static string WebRoot { get; } = FindWebRoot();

    /// <summary>Dossier physique où sont copiées les images des chambres.</summary>
    public static string RoomImagesFolder => Path.Combine(WebRoot, "images", "rooms");

    private static string FindWebRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            var candidate = Path.Combine(dir.FullName, "Hotel.Web", "wwwroot");
            if (Directory.Exists(candidate)) return candidate;
            dir = dir.Parent;
        }
        return Path.Combine(AppContext.BaseDirectory, "wwwroot");
    }
}
