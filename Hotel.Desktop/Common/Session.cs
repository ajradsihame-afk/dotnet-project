using Hotel.Core.Entities;

namespace Hotel.Desktop.Common;

/// <summary>Garde en mémoire l'utilisateur connecté au back-office.</summary>
public static class Session
{
    public static User? CurrentUser { get; set; }
}
