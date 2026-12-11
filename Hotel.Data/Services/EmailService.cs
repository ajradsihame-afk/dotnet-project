using Hotel.Core.Interfaces;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;
using Serilog;

namespace Hotel.Data.Services;

/// <summary>Paramètres SMTP (section "Email" du fichier appsettings.json).</summary>
public class EmailSettings
{
    public string Host { get; set; } = "smtp.gmail.com";
    public int Port { get; set; } = 587;
    public string User { get; set; } = "";
    public string Password { get; set; } = "";
    public string FromName { get; set; } = "Hôtel Atlas";
    public string FromAddress { get; set; } = "";
    public bool Enabled { get; set; } = true;
}

/// <summary>Envoi d'e-mails asynchrone avec MailKit (SMTP).</summary>
public class EmailService : IEmailService
{
    private readonly EmailSettings _settings;
    public EmailService(EmailSettings settings) => _settings = settings;

    public async Task SendAsync(string to, string subject, string htmlBody,
                                byte[]? attachment = null, string? attachmentName = null)
    {
        // Si l'envoi est désactivé dans la configuration, on écrit seulement dans les logs.
        if (!_settings.Enabled)
        {
            Log.Information("E-mail non envoyé (désactivé) : {To} - {Subject}", to, subject);
            return;
        }

        try
        {
            // 1. Construire le message
            var message = new MimeMessage();
            message.From.Add(new MailboxAddress(_settings.FromName, _settings.FromAddress));
            message.To.Add(MailboxAddress.Parse(to));
            message.Subject = subject;

            var body = new BodyBuilder { HtmlBody = htmlBody };
            if (attachment != null)
                body.Attachments.Add(attachmentName ?? "piece-jointe.pdf", attachment);
            message.Body = body.ToMessageBody();

            // 2. Se connecter au serveur SMTP et envoyer (tout est "await" : l'interface ne se bloque pas)
            using var smtp = new SmtpClient();
            await smtp.ConnectAsync(_settings.Host, _settings.Port, SecureSocketOptions.StartTls);
            await smtp.AuthenticateAsync(_settings.User, _settings.Password);
            await smtp.SendAsync(message);
            await smtp.DisconnectAsync(true);

            Log.Information("E-mail envoyé à {To} : {Subject}", to, subject);
        }
        catch (Exception ex)
        {
            // Un problème d'e-mail ne doit pas faire échouer la réservation : on le note dans les logs.
            Log.Error(ex, "Échec de l'envoi de l'e-mail à {To}", to);
        }
    }
}
