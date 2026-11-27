// Services/Email/IEmailSender.cs — envoi d'un courriel par le serveur SMTP configuré.
// À ne pas confondre avec Microsoft.AspNetCore.Identity.UI.Services.IEmailSender (pages Identity par défaut).
using sleeptracker.DTOs.Email;

namespace sleeptracker.Services.Email;

public interface IEmailSender
{
    /// <summary>Faux quand aucun serveur SMTP n'est configuré : SendAsync retourne alors Disabled.</summary>
    bool IsEnabled { get; }

    /// <summary>
    /// Envoie le courriel. Ne lève pas d'exception si le serveur est injoignable ou refuse le courriel :
    /// l'erreur est journalisée et le statut Failed est retourné. Seule l'annulation est propagée.
    /// </summary>
    Task<EmailSendStatus> SendAsync(EmailMessage message, CancellationToken cancellationToken = default);
}
