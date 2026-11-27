// Services/Email/SmtpStatusLogger.cs — indique au démarrage si l'envoi de courriels est activé,
// pour qu'une configuration SMTP oubliée se voie tout de suite dans la console.
using Microsoft.Extensions.Options;

namespace sleeptracker.Services.Email;

public sealed class SmtpStatusLogger(IOptions<SmtpOptions> options, ILogger<SmtpStatusLogger> logger) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        var smtp = options.Value;
        if (smtp.IsEnabled)
            logger.LogInformation("Envoi de courriels activé : serveur SMTP {Host}:{Port} ({Security}).",
                smtp.Host, smtp.Port, smtp.Security);
        else
            logger.LogWarning("Envoi de courriels désactivé : aucun serveur SMTP configuré (Smtp:Host). " +
                              "Aucun courriel ne sera envoyé. Voir documentation/setup-courriel.md.");
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
