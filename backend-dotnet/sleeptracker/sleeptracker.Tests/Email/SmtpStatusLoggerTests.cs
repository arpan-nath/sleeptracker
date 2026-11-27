// SmtpStatusLogger : au démarrage, la console dit clairement si l'envoi de courriels est activé ou non.
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using sleeptracker.Services.Email;
using sleeptracker.Tests.Support;

namespace sleeptracker.Tests.Email;

public class SmtpStatusLoggerTests
{
    private static (LogLevel Level, string Message, Exception? Exception) StartAndLog(SmtpOptions options)
    {
        var logger = new ListLogger<SmtpStatusLogger>();
        new SmtpStatusLogger(Options.Create(options), logger).StartAsync(CancellationToken.None);
        return Assert.Single(logger.Entries);
    }

    [Fact]
    public void Sans_serveur_SMTP_un_avertissement_indique_que_l_envoi_est_desactive()
    {
        var entry = StartAndLog(new SmtpOptions());

        Assert.Equal(LogLevel.Warning, entry.Level);
        Assert.Contains("Envoi de courriels désactivé", entry.Message);
        Assert.Contains("Smtp:Host", entry.Message);
    }

    [Fact]
    public void Avec_serveur_SMTP_le_serveur_utilise_est_indique()
    {
        var entry = StartAndLog(new SmtpOptions { Host = "localhost", Port = 1025 });

        Assert.Equal(LogLevel.Information, entry.Level);
        Assert.Contains("localhost:1025", entry.Message);
    }
}
