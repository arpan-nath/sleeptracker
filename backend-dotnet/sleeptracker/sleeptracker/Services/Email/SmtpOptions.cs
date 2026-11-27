// Services/Email/SmtpOptions.cs — serveur SMTP, lu dans la section "Smtp" de la configuration.
// Aucune valeur secrète dans le dépôt : en local, dotnet user-secrets ; en déploiement, variables d'environnement
// (Smtp__Host, Smtp__Port, Smtp__Username, Smtp__Password…). Voir documentation/setup-courriel.md.
// Sans Smtp:Host, l'envoi est désactivé et l'app démarre quand même.
using System.ComponentModel.DataAnnotations;
using System.Diagnostics.CodeAnalysis;
using MailKit.Security;
using MimeKit;

namespace sleeptracker.Services.Email;

public sealed class SmtpOptions : IValidatableObject
{
    public const string SectionName = "Smtp";

    /// <summary>Nom ou adresse du serveur SMTP. Vide : envoi de courriels désactivé.</summary>
    public string? Host { get; set; }

    [Range(1, 65535)]
    public int Port { get; set; } = 587;

    /// <summary>Chiffrement de la connexion. StartTls par défaut ; None pour Mailpit en local.</summary>
    public SecureSocketOptions Security { get; set; } = SecureSocketOptions.StartTls;

    /// <summary>Compte SMTP. Vide : aucune authentification (Mailpit).</summary>
    public string? Username { get; set; }

    public string? Password { get; set; }

    public string FromAddress { get; set; } = "no-reply@sleeptracker.local";

    public string FromName { get; set; } = "SleepTrack";

    /// <summary>Délai maximal de chaque opération SMTP (connexion, authentification, envoi).</summary>
    [Range(1, 300)]
    public int TimeoutSeconds { get; set; } = 30;

    [MemberNotNullWhen(true, nameof(Host))]
    public bool IsEnabled => !string.IsNullOrWhiteSpace(Host);

    // Les règles ci-dessous ne s'appliquent que si l'envoi est activé : sans Host, l'app doit démarrer.
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!IsEnabled)
            yield break;

        if (!IsMailboxAddress(FromAddress))
            yield return new ValidationResult(
                $"{SectionName}:FromAddress : adresse d'expéditeur invalide.", [nameof(FromAddress)]);

        if (string.IsNullOrEmpty(Username) != string.IsNullOrEmpty(Password))
            yield return new ValidationResult(
                $"{SectionName} : Username et Password doivent être fournis ensemble.", [nameof(Username), nameof(Password)]);
    }

    /// <summary>Adresse seule (« nom@domaine »), sans nom affiché ni liste.</summary>
    internal static bool IsMailboxAddress(string? address) =>
        !string.IsNullOrWhiteSpace(address)
        && MailboxAddress.TryParse(address, out var mailbox)
        && mailbox.Address == address.Trim()
        && mailbox.Address.Contains('@');
}
