namespace Hotel.Core.Interfaces;

/// <summary>
/// Envoi d'e-mails. L'interface est dans Core, l'implémentation (MailKit) est dans Data.
/// Ainsi le Desktop et le Web utilisent le même code.
/// </summary>
public interface IEmailService
{
    /// <summary>Envoie un e-mail (avec une pièce jointe optionnelle, par exemple le bon PDF).</summary>
    Task SendAsync(string to, string subject, string htmlBody,
                   byte[]? attachment = null, string? attachmentName = null);
}
