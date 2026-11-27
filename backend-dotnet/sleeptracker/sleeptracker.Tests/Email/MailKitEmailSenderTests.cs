// MailKitEmailSender : rien n'est envoyé sans configuration ni avec un message invalide, un serveur injoignable
// donne Failed (journalisé, sans exception), et un vrai courriel arrive dans Mailpit avec sa pièce jointe.
// Le test Mailpit est ignoré si Mailpit ne tourne pas (docker compose up -d mailpit).
using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Text.Json.Serialization;
using MailKit.Security;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using sleeptracker.DTOs.Email;
using sleeptracker.Services.Email;
using sleeptracker.Tests.Support;

namespace sleeptracker.Tests.Email;

public class MailKitEmailSenderTests
{
    private const string MailpitHost = "localhost";
    private const int MailpitSmtpPort = 1025;
    private static readonly Uri MailpitApi = new("http://localhost:8025/api/v1/");

    private static readonly EmailMessage Message = new("utilisateur@exemple.com", "Objet", "Corps du courriel");

    private static (MailKitEmailSender Sender, ListLogger<MailKitEmailSender> Logger) Create(SmtpOptions options)
    {
        var logger = new ListLogger<MailKitEmailSender>();
        return (new MailKitEmailSender(Options.Create(options), logger), logger);
    }

    private static SmtpOptions Mailpit() =>
        new() { Host = MailpitHost, Port = MailpitSmtpPort, Security = SecureSocketOptions.None, TimeoutSeconds = 5 };

    // Port local libre au moment du test : la connexion y est refusée immédiatement.
    private static int ClosedPort()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }

    [Fact]
    public async Task Sans_serveur_SMTP_rien_n_est_envoye_et_un_avertissement_est_journalise()
    {
        var (sender, logger) = Create(new SmtpOptions());

        var status = await sender.SendAsync(Message);

        Assert.False(sender.IsEnabled);
        Assert.Equal(EmailSendStatus.Disabled, status);
        var entry = Assert.Single(logger.Entries);
        Assert.Equal(LogLevel.Warning, entry.Level);
        Assert.Contains("désactivé", entry.Message);
    }

    [Theory]
    [InlineData("pas-une-adresse", "Objet")]
    [InlineData("a@exemple.com, b@exemple.com", "Objet")]
    [InlineData("utilisateur@exemple.com", " ")]
    public async Task Message_invalide_n_est_pas_envoye(string to, string subject)
    {
        // Port fermé : si le message partait quand même, le statut serait Failed et non InvalidMessage.
        var (sender, _) = Create(new SmtpOptions { Host = "127.0.0.1", Port = ClosedPort() });

        var status = await sender.SendAsync(Message with { ToAddress = to, Subject = subject });

        Assert.Equal(EmailSendStatus.InvalidMessage, status);
    }

    [Fact]
    public async Task Piece_jointe_de_type_invalide_n_est_pas_envoyee()
    {
        var (sender, _) = Create(new SmtpOptions { Host = "127.0.0.1", Port = ClosedPort() });

        var status = await sender.SendAsync(Message with { Attachments = [new("rapport.pdf", "pas un type", [1])] });

        Assert.Equal(EmailSendStatus.InvalidMessage, status);
    }

    [Fact]
    public async Task Serveur_injoignable_donne_Failed_journalise_sans_exception()
    {
        var (sender, logger) = Create(new SmtpOptions
        {
            Host = "127.0.0.1", Port = ClosedPort(), Security = SecureSocketOptions.None, TimeoutSeconds = 5
        });

        var status = await sender.SendAsync(Message);

        Assert.Equal(EmailSendStatus.Failed, status);
        var entry = Assert.Single(logger.Entries, e => e.Level == LogLevel.Error);
        Assert.NotNull(entry.Exception);
        Assert.DoesNotContain(Message.ToAddress, entry.Message);
    }

    [Fact]
    public async Task Annulation_est_propagee()
    {
        var (sender, _) = Create(new SmtpOptions { Host = "127.0.0.1", Port = ClosedPort(), Security = SecureSocketOptions.None });
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => sender.SendAsync(Message, cts.Token));
    }

    [SkippableFact]
    public async Task Courriel_avec_piece_jointe_arrive_dans_Mailpit()
    {
        Skip.IfNot(await MailpitIsRunningAsync(), "Mailpit ne tourne pas : docker compose up -d mailpit");

        var subject = $"Test #33 {Guid.NewGuid():N}";
        byte[] pdf = "%PDF-1.4 rapport de test"u8.ToArray();
        var (sender, logger) = Create(Mailpit());

        var status = await sender.SendAsync(new EmailMessage(
            "utilisateur@exemple.com", subject, "Votre rapport est en pièce jointe.",
            "<p>Votre rapport est en pièce jointe.</p>",
            [new EmailAttachment("rapport.pdf", "application/pdf", pdf)]));

        Assert.True(status == EmailSendStatus.Sent, string.Join(" | ", logger.Entries.Select(e => e.Message)));

        using var http = new HttpClient { BaseAddress = MailpitApi };
        var search = await http.GetFromJsonAsync<MailpitSearch>($"search?query=subject:\"{subject}\"");
        var summary = Assert.Single(search!.Messages);
        Assert.Equal("utilisateur@exemple.com", Assert.Single(summary.To).Address);
        Assert.Equal("no-reply@sleeptracker.local", summary.From.Address);

        var message = await http.GetFromJsonAsync<MailpitMessage>($"message/{summary.Id}");
        var attachment = Assert.Single(message!.Attachments);
        Assert.Equal("rapport.pdf", attachment.FileName);
        Assert.Equal("application/pdf", attachment.ContentType);
        Assert.Equal(pdf, await http.GetByteArrayAsync($"message/{summary.Id}/part/{attachment.PartId}"));

        // Ménage dans la boîte Mailpit du développeur
        await http.SendAsync(new HttpRequestMessage(HttpMethod.Delete, "messages")
        {
            Content = JsonContent.Create(new { IDs = new[] { summary.Id } })
        });
    }

    private static async Task<bool> MailpitIsRunningAsync()
    {
        try
        {
            using var http = new HttpClient { BaseAddress = MailpitApi, Timeout = TimeSpan.FromSeconds(2) };
            return (await http.GetAsync("info")).IsSuccessStatusCode;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            return false;
        }
    }

    private sealed record MailpitAddress(string Address);

    private sealed record MailpitSummary(
        [property: JsonPropertyName("ID")] string Id, MailpitAddress From, IReadOnlyList<MailpitAddress> To);

    private sealed record MailpitSearch(IReadOnlyList<MailpitSummary> Messages);

    private sealed record MailpitAttachment(string PartId, string FileName, string ContentType);

    private sealed record MailpitMessage(IReadOnlyList<MailpitAttachment> Attachments);
}
