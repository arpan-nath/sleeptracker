// DTOs/Email/EmailMessage.cs — courriel à envoyer avec IEmailSender : un destinataire, un texte brut,
// et au besoin une version HTML et des pièces jointes (ex. le PDF d'un rapport).
namespace sleeptracker.DTOs.Email;

public sealed record EmailMessage(
    string ToAddress,
    string Subject,
    string TextBody,
    string? HtmlBody = null,
    IReadOnlyList<EmailAttachment>? Attachments = null);

/// <summary>Pièce jointe : nom affiché, type MIME (ex. « application/pdf ») et contenu.</summary>
public sealed record EmailAttachment(string FileName, string ContentType, byte[] Content);

public enum EmailSendStatus
{
    /// <summary>Le serveur SMTP a accepté le courriel.</summary>
    Sent,

    /// <summary>Aucun serveur SMTP configuré : rien n'a été envoyé.</summary>
    Disabled,

    /// <summary>Destinataire, objet ou pièce jointe invalide : rien n'a été envoyé.</summary>
    InvalidMessage,

    /// <summary>Le serveur SMTP est injoignable ou a refusé le courriel (erreur journalisée).</summary>
    Failed
}
