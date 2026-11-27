// Services/Email/MailKitEmailSender.cs — envoi SMTP avec MailKit : une connexion par courriel
// (SmtpClient n'est pas thread-safe), fermée après l'envoi.
// L'adresse du destinataire et le contenu ne sont jamais journalisés (données personnelles).
using MailKit.Net.Smtp;
using Microsoft.Extensions.Options;
using MimeKit;
using sleeptracker.DTOs.Email;

namespace sleeptracker.Services.Email;

public sealed class MailKitEmailSender(IOptions<SmtpOptions> options, ILogger<MailKitEmailSender> logger) : IEmailSender
{
    private readonly SmtpOptions _smtp = options.Value;

    public bool IsEnabled => _smtp.IsEnabled;

    public async Task<EmailSendStatus> SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);

        if (!_smtp.IsEnabled)
        {
            logger.LogWarning("Courriel non envoyé : envoi désactivé, aucun serveur SMTP configuré (Smtp:Host).");
            return EmailSendStatus.Disabled;
        }

        if (!TryBuild(message, out var mime, out var reason))
        {
            logger.LogWarning("Courriel non envoyé : {Reason}.", reason);
            return EmailSendStatus.InvalidMessage;
        }

        using var client = new SmtpClient { Timeout = _smtp.TimeoutSeconds * 1000 };
        try
        {
            await client.ConnectAsync(_smtp.Host, _smtp.Port, _smtp.Security, cancellationToken);
            // Username et Password vont ensemble (vérifié au démarrage par SmtpOptions)
            if (!string.IsNullOrEmpty(_smtp.Username))
                await client.AuthenticateAsync(_smtp.Username, _smtp.Password ?? "", cancellationToken);
            await client.SendAsync(mime, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            // Serveur injoignable, délai dépassé, authentification ou destinataire refusés, TLS impossible…
            logger.LogError(ex, "Envoi du courriel {MessageId} impossible par {Host}:{Port}.",
                mime.MessageId, _smtp.Host, _smtp.Port);
            return EmailSendStatus.Failed;
        }

        logger.LogInformation("Courriel {MessageId} envoyé par {Host}:{Port}.", mime.MessageId, _smtp.Host, _smtp.Port);
        await DisconnectQuietlyAsync(client);
        return EmailSendStatus.Sent;
    }

    private bool TryBuild(EmailMessage message, out MimeMessage mime, out string reason)
    {
        mime = new MimeMessage();
        reason = "";

        if (!SmtpOptions.IsMailboxAddress(message.ToAddress))
        {
            reason = "adresse du destinataire invalide";
            return false;
        }
        if (string.IsNullOrWhiteSpace(message.Subject))
        {
            reason = "objet vide";
            return false;
        }

        var body = new BodyBuilder { TextBody = message.TextBody, HtmlBody = message.HtmlBody };
        foreach (var attachment in message.Attachments ?? [])
        {
            if (string.IsNullOrWhiteSpace(attachment.FileName)
                || !ContentType.TryParse(attachment.ContentType, out var contentType))
            {
                reason = "pièce jointe sans nom ou de type MIME invalide";
                return false;
            }
            body.Attachments.Add(attachment.FileName, attachment.Content, contentType);
        }

        mime.From.Add(new MailboxAddress(_smtp.FromName, _smtp.FromAddress));
        mime.To.Add(MailboxAddress.Parse(message.ToAddress.Trim()));
        mime.Subject = message.Subject;
        mime.Body = body.ToMessageBody();
        mime.MessageId = MimeKit.Utils.MimeUtils.GenerateMessageId();
        return true;
    }

    // Le courriel est déjà accepté par le serveur : une fermeture ratée ne doit pas le faire passer pour un échec.
    private async Task DisconnectQuietlyAsync(SmtpClient client)
    {
        try
        {
            await client.DisconnectAsync(quit: true, CancellationToken.None);
        }
        catch (Exception ex)
        {
            logger.LogDebug(ex, "Fermeture de la connexion SMTP impossible après l'envoi.");
        }
    }
}
