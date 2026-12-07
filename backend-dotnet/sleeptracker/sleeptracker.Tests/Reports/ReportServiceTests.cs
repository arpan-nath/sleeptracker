// Rapports premium (cahier des charges 4.F) : exactement 1 crédit par rapport, double demande comprise ; aucun débit
// avec un solde de 0, si l'IA échoue ou si sa réponse est invalide ; le PDF d'un autre utilisateur est introuvable.
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using MailKit.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using sleeptracker.Data;
using sleeptracker.DTOs.Email;
using sleeptracker.DTOs.Habits;
using sleeptracker.DTOs.Reports;
using sleeptracker.Enums;
using sleeptracker.Models;
using sleeptracker.Services;
using sleeptracker.Services.Background;
using sleeptracker.Services.Email;
using sleeptracker.Services.Identity;
using sleeptracker.Services.Reports;
using sleeptracker.Services.Reports.Ai;
using sleeptracker.Services.Reports.Pdf;
using sleeptracker.Services.Scoring;
using sleeptracker.Tests.Scoring;
using sleeptracker.Tests.Support;

namespace sleeptracker.Tests.Reports;

public sealed class ReportServiceTests : IDisposable
{
    private static readonly DateTime Now = new(2026, 11, 20, 15, 0, 0, DateTimeKind.Utc);
    private static readonly DateOnly Today = new(2026, 11, 20);

    private readonly SqliteConnection connection = new("DataSource=:memory:");
    private readonly ApplicationDbContext db;
    private readonly string storageDirectory = Path.Combine(Path.GetTempPath(), "st-reports-" + Guid.NewGuid().ToString("N"));
    private readonly Queue queue = new();
    private readonly Writer writer = new();
    private readonly Notifier notifier = new();
    private readonly Mail mail = new();
    private readonly ListLogger<ReportGenerator> generatorLog = new();
    private readonly FileReportStorage storage;
    private readonly ReportService service;

    public ReportServiceTests()
    {
        connection.Open();
        db = NewContext();
        db.Database.EnsureCreated();
        db.Users.AddRange(
            new AppUser { Id = "alice", Email = "alice@exemple.com", Timezone = "UTC", TargetSleepHours = 8, Goal = "Test", DateOfBirth = new(2000, 1, 1) },
            new AppUser { Id = "bob", Email = "bob@exemple.com", Timezone = "UTC", TargetSleepHours = 8, Goal = "Test", DateOfBirth = new(2000, 1, 1) });
        db.SaveChanges();
        storage = new FileReportStorage(Options.Create(new ReportOptions { StorageDirectory = storageDirectory }), new Host());
        service = new ReportService(db, new UserClock(db, new Clock(), NullLogger<UserClock>.Instance), writer, PdfSource(db), queue,
            mail, Localizer(), new Clock(), NullLogger<ReportService>.Instance);
    }

    public void Dispose()
    {
        db.Dispose();
        connection.Dispose();
        if (Directory.Exists(storageDirectory)) Directory.Delete(storageDirectory, recursive: true);
    }

    [Fact]
    public async Task Le_resume_compare_les_semaines_completes_et_ne_part_qu_une_fois()
    {
        var role = new IdentityRole("User");
        db.Roles.Add(role);
        db.UserRoles.AddRange(
            new IdentityUserRole<string> { UserId = "alice", RoleId = role.Id },
            new IdentityUserRole<string> { UserId = "bob", RoleId = role.Id });
        db.SaveChanges();

        // Vendredi 20 novembre : la semaine complète la plus récente est du 9 au 15.
        AddNights("alice", new(2026, 11, 8), 3, [50, 60, 70]);
        AddNights("alice", new(2026, 11, 16), 1, [80]);
        AddNights("bob", new(2026, 11, 10), 1, [79]);

        var summary = new WeeklySummaryService(db, mail, Options.Create(new PasswordResetOptions
        {
            PublicBaseUrl = "https://sleeptrack.example/app/"
        }), Localizer(), new Clock());
        Assert.True(await summary.SetSubscriptionAsync("alice", true, default));

        mail.Result = EmailSendStatus.Failed;
        await summary.SendDueAsync(default);
        mail.Result = EmailSendStatus.Sent;
        await summary.SendDueAsync(default);
        await summary.SendDueAsync(default);

        var message = Assert.Single(mail.Sent);
        Assert.Equal("alice@exemple.com", message.ToAddress);
        Assert.Contains("65/100", message.TextBody);
        Assert.Contains("+15 points", message.TextBody);
        Assert.Contains("https://sleeptrack.example/app/Reports", message.TextBody);
        Assert.True((await service.GetPageAsync("alice", null)).WeeklySummarySubscribed);
        Assert.True(await summary.SetSubscriptionAsync("alice", false, default));
        Assert.False((await service.GetPageAsync("alice", null)).WeeklySummarySubscribed);
    }

    // ---------- Demande ----------

    [Fact]
    public async Task Avec_un_solde_de_0_aucun_rapport_n_est_cree_ni_debite()
    {
        AddNights("alice", Today.AddDays(-6), 7);

        var result = await service.RequestAsync("alice", Today.AddDays(-6), Today);

        Assert.Equal(ReportRequestStatus.InsufficientCredits, result.Status);
        Assert.Empty(db.Reports);
        Assert.Empty(queue.Work);
        Assert.Empty(db.CreditTransactions);
    }

    [Fact]
    public async Task Double_demande_sur_la_meme_plage_ne_cree_qu_un_rapport_et_un_debit()
    {
        Grant("alice", 10);
        AddNights("alice", Today.AddDays(-6), 7);

        var first = await service.RequestAsync("alice", Today.AddDays(-6), Today);
        var second = await service.RequestAsync("alice", Today.AddDays(-6), Today);
        await RunQueueAsync();

        Assert.Equal(ReportRequestStatus.Queued, first.Status);
        Assert.Equal(ReportRequestStatus.AlreadyPending, second.Status);
        var spend = Assert.Single(db.CreditTransactions.Where(t => t.Type == CreditTransactionType.Spend));
        Assert.Equal(-1, spend.Amount);
        Assert.Equal(9, spend.Balance);
        Assert.Equal($"report:{first.ReportId}", spend.ReferenceId);
        Assert.NotNull(Assert.Single(db.Reports).PdfPath);
    }

    [Fact]
    public async Task Un_rapport_en_cours_reserve_son_credit()
    {
        Grant("alice", 1);
        AddNights("alice", Today.AddDays(-29), 30);

        var first = await service.RequestAsync("alice", Today.AddDays(-6), Today);
        var second = await service.RequestAsync("alice", Today.AddDays(-29), Today);

        Assert.Equal(ReportRequestStatus.Queued, first.Status);
        Assert.Equal(ReportRequestStatus.InsufficientCredits, second.Status);
        Assert.Single(db.Reports);
        Assert.Equal(0, (await service.GetPageAsync("alice", null)).AvailableCredits);
    }

    [Fact]
    public async Task Generer_deux_fois_le_meme_rapport_ne_debite_qu_une_fois()
    {
        Grant("alice", 5);
        AddNights("alice", Today.AddDays(-6), 7);
        var result = await service.RequestAsync("alice", Today.AddDays(-6), Today);

        await Generator().GenerateAsync(result.ReportId!.Value, "fr");
        await Generator().GenerateAsync(result.ReportId!.Value, "fr");

        Assert.Single(db.CreditTransactions.Where(t => t.Type == CreditTransactionType.Spend));
        Assert.Equal(4, await Balance("alice"));
    }

    [Theory]
    [InlineData(null, 0, "DateRangeStart", "required")]
    [InlineData(-6, 1, "DateRangeEnd", "future")]
    [InlineData(0, -1, "DateRangeStart", "order")]
    [InlineData(-90, 0, "DateRangeStart", "too_long")]
    public async Task Plage_invalide_est_refusee_avec_une_erreur_par_champ(int? startOffset, int endOffset, string field, string code)
    {
        Grant("alice", 10);
        AddNights("alice", Today.AddDays(-6), 7);

        var result = await service.RequestAsync("alice", startOffset is { } s ? Today.AddDays(s) : null, Today.AddDays(endOffset));

        Assert.Equal(ReportRequestStatus.InvalidRange, result.Status);
        Assert.Contains(result.Errors, e => e.Field == field && e.Code == code);
        Assert.Empty(db.Reports);
    }

    [Fact]
    public async Task Une_plage_de_90_jours_est_acceptee()
    {
        Grant("alice", 1);
        AddNights("alice", Today.AddDays(-2), 3);

        var result = await service.RequestAsync("alice", Today.AddDays(-89), Today);

        Assert.Equal(ReportRequestStatus.Queued, result.Status);
    }

    [Fact]
    public async Task Sans_nuit_dans_la_plage_aucun_rapport_n_est_cree()
    {
        Grant("alice", 10);
        AddNights("bob", Today.AddDays(-6), 7);

        var result = await service.RequestAsync("alice", Today.AddDays(-6), Today);

        Assert.Equal(ReportRequestStatus.NoNights, result.Status);
        Assert.Empty(db.Reports);
    }

    [Fact]
    public async Task Sans_redacteur_IA_la_demande_est_refusee_sans_rapport()
    {
        Grant("alice", 10);
        AddNights("alice", Today.AddDays(-6), 7);
        writer.Available = false;

        var result = await service.RequestAsync("alice", Today.AddDays(-6), Today);

        Assert.Equal(ReportRequestStatus.Unavailable, result.Status);
        Assert.Empty(db.Reports);
        Assert.False((await service.GetPageAsync("alice", null)).GenerationAvailable);
    }

    // ---------- Génération ----------

    [Fact]
    public async Task Rapport_compare_les_habitudes_de_la_veille_avec_les_nuits_de_la_plage()
    {
        Grant("alice", 10);
        // Nuits du jour -9 au jour 0 : les 5 premières (score 60) suivent une journée avec alcool, les 5 autres (80) non
        AddNights("alice", Today.AddDays(-9), 10, scores: [60, 60, 60, 60, 60, 80, 80, 80, 80, 80]);
        for (var d = 10; d >= 1; d--)
            db.HabitEntries.Add(new HabitEntry { UserId = "alice", Date = Today.AddDays(-d), AlcoholDrinks = d > 5 ? 2 : 0, StressLevel = 1 });
        // Ignorées : la journée d'aujourd'hui (sa nuit n'est pas dans la plage) et celle d'un autre utilisateur
        db.HabitEntries.Add(new HabitEntry { UserId = "alice", Date = Today, AlcoholDrinks = 5, StressLevel = 1 });
        db.HabitEntries.Add(new HabitEntry { UserId = "bob", Date = Today.AddDays(-3), AlcoholDrinks = 5, StressLevel = 1 });
        db.SaveChanges();

        var result = await service.RequestAsync("alice", Today.AddDays(-9), Today);
        await RunQueueAsync();

        var report = Assert.Single(db.Reports);
        var links = JsonSerializer.Deserialize<ReportScoresDto>(report.ScoresJson, ReportJson.Options)!.HabitLinks!;
        Assert.Equal((Today.AddDays(-9), Today, 10, 10), (links.Start, links.End, links.WindowDays, links.PairedNights));
        var alcohol = links.Habits.Single(h => h.Key == "alcohol");
        Assert.Equal((5, 5, 60m, 80m, HabitLinkStatus.Lower),
            (alcohol.NightsWith, alcohol.NightsWithout, alcohol.AverageWith!.Value, alcohol.AverageWithout!.Value, alcohol.Status));
        Assert.Equal(links.PairedNights, writer.Received!.HabitLinks!.PairedNights);
        var file = await service.GetPdfAsync("alice", result.ReportId!.Value);
        Assert.StartsWith("%PDF", System.Text.Encoding.ASCII.GetString(file!.Content, 0, 4));
    }

    [Fact]
    public async Task Le_score_d_habitudes_moyen_compte_les_jours_saisis_et_un_vrai_zero()
    {
        Grant("alice", 10);
        AddNights("alice", Today.AddDays(-4), 5, scores: [65, 65, 65, 65, 65]);
        db.SleepScores.Single(s => s.UserId == "alice" && s.Date == Today.AddDays(-2)).HabitScore = 75;
        db.SleepScores.Add(new SleepScore { UserId = "alice", Date = Today.AddDays(-5), HabitScore = 100, ComponentsJson = "{}" });
        db.SleepScores.Add(new SleepScore { UserId = "bob", Date = Today, HabitScore = 100, ComponentsJson = "{}" });
        db.HabitEntries.AddRange(
            new HabitEntry { UserId = "alice", Date = Today.AddDays(-5), StressLevel = 1 },
            new HabitEntry { UserId = "alice", Date = Today.AddDays(-4), StressLevel = 1 },
            new HabitEntry { UserId = "alice", Date = Today.AddDays(-2), StressLevel = 1 },
            new HabitEntry { UserId = "bob", Date = Today, StressLevel = 1 });
        db.SaveChanges();

        await service.RequestAsync("alice", Today.AddDays(-4), Today);
        await RunQueueAsync();

        var scores = (await service.GetPageAsync("alice", null)).Selected!.Scores;
        Assert.Equal(new ReportHabitScoreDto(2, 37.5m), scores.HabitScore);
        Assert.Equal(ReportScoresDto.NightlyHabitScoresVersion, scores.Version);
        Assert.Equal(new int?[] { 100, 0, null, 75, null }, scores.NightList.Select(n => n.PreviousHabitScore));
    }

    [Fact]
    public async Task Rapport_genere_contient_les_chiffres_de_l_app_et_un_PDF()
    {
        Grant("alice", 10);
        AddNights("alice", Today.AddDays(-2), 3, scores: [80, 70, 75]);

        var result = await service.RequestAsync("alice", Today.AddDays(-2), Today);
        await RunQueueAsync();

        var report = Assert.Single(db.Reports);
        var scores = JsonSerializer.Deserialize<ReportScoresDto>(report.ScoresJson, ReportJson.Options)!;
        Assert.Equal(3, scores.Nights);
        Assert.Equal(75, scores.AverageScore);
        Assert.Equal(480, scores.TargetSleepMinutes);
        Assert.Equal(scores.AverageScore, writer.Received!.AverageScore);

        var id = result.ReportId!.Value;
        Assert.True(await service.IsReadyAsync("alice", id));
        var preview = Assert.IsType<ReportFileDto>(await service.GetPreviewPdfAsync("alice", id));
        Assert.DoesNotContain(db.AuditLogs, audit => audit.Action == AuditAction.DownloadReport);
        var file = await service.GetPdfAsync("alice", id);
        Assert.NotNull(file);
        // Chaque lecture rend le PDF à nouveau (langue courante, issue #104) : QuestPDF y inscrit l'heure de création,
        // deux rendus peuvent donc différer d'octets. On compare le contenu affiché, extrait par PdfPig.
        Assert.Equal(ReportLanguageTests.PdfText(file.Content), ReportLanguageTests.PdfText(preview.Content));
        Assert.StartsWith("%PDF", System.Text.Encoding.ASCII.GetString(file.Content, 0, 4));
        Assert.Equal($"sleeptrack-report-{Today.AddDays(-2):yyyy-MM-dd}-{Today:yyyy-MM-dd}.pdf", file.FileName);
        Assert.Equal((result.ReportId.Value, true), Assert.Single(notifier.Sent));

        var page = await service.GetPageAsync("alice", null);
        Assert.Equal(9, page.CreditBalance);
        Assert.Equal(result.ReportId, page.Selected?.Id);
        Assert.Equal(75, Assert.Single(page.Reports).AverageScore);
    }

    [Fact]
    public async Task Le_pdf_utilise_le_fuseau_du_profil_a_la_generation()
    {
        Grant("alice", 10);
        var date = Today.AddDays(-1);
        AddNights("alice", date, 1);
        var entry = Assert.Single(db.SleepEntries);
        entry.RecordedTimeZoneId = "America/Toronto";
        (await db.Users.FindAsync("alice"))!.Timezone = "Asia/Shanghai";
        await db.SaveChangesAsync();

        var request = await service.RequestAsync("alice", date, date);
        await RunQueueAsync();

        var night = Assert.Single((await service.GetPageAsync("alice", request.ReportId)).Selected!.Scores.NightList);
        Assert.Equal(new TimeOnly(20, 0), night.WakeTime);
        Assert.Equal(new TimeOnly(12, 0), night.Bedtime);
        Assert.Equal(date, night.DisplayBedtimeDate);
        var pdf = (await service.GetPreviewPdfAsync("alice", request.ReportId!.Value))!;
        using var document = UglyToad.PdfPig.PdfDocument.Open(pdf.Content);
        Assert.Contains("20:00", string.Concat(document.GetPages().Select(page => page.Text)));
    }

    [Fact]
    public async Task Si_l_IA_echoue_le_rapport_est_retire_sans_debit_et_l_erreur_est_journalisee()
    {
        Grant("alice", 10);
        AddNights("alice", Today.AddDays(-6), 7);
        writer.Fail = true;

        var result = await service.RequestAsync("alice", Today.AddDays(-6), Today);
        await RunQueueAsync();

        Assert.Empty(db.Reports);
        Assert.DoesNotContain(db.CreditTransactions, t => t.Type == CreditTransactionType.Spend);
        Assert.Equal(10, await Balance("alice"));
        Assert.Contains(generatorLog.Entries, e => e.Level == LogLevel.Error && e.Message.Contains($"{result.ReportId}"));
        Assert.Equal((result.ReportId!.Value, false), Assert.Single(notifier.Sent));
        Assert.False(Directory.Exists(storageDirectory) && Directory.EnumerateFiles(storageDirectory).Any());
    }

    [Fact]
    public async Task Une_reponse_IA_invalide_fait_echouer_le_rapport_sans_debit()
    {
        Grant("alice", 10);
        AddNights("alice", Today.AddDays(-6), 7);
        writer.Response = new ReportRecommendationsDto("test", " ", [new("Titre", "Texte")]);

        var result = await service.RequestAsync("alice", Today.AddDays(-6), Today);
        await RunQueueAsync();

        Assert.Empty(db.Reports);
        Assert.Null(await service.IsReadyAsync("alice", result.ReportId!.Value));
        Assert.Equal(10, await Balance("alice"));
    }

    [Fact]
    public async Task Le_PDF_d_un_autre_utilisateur_est_introuvable()
    {
        Grant("alice", 10);
        AddNights("alice", Today.AddDays(-6), 7);
        var result = await service.RequestAsync("alice", Today.AddDays(-6), Today);
        await RunQueueAsync();

        Assert.Null(await service.GetPdfAsync("bob", result.ReportId!.Value));
        Assert.Null(await service.GetPreviewPdfAsync("bob", result.ReportId.Value));
        Assert.Null(await service.IsReadyAsync("bob", result.ReportId.Value));
        Assert.Null((await service.GetPageAsync("bob", result.ReportId)).Selected);
        Assert.Empty((await service.GetPageAsync("bob", null)).Reports);
    }

    [Fact]
    public async Task Un_rapport_en_cours_n_a_pas_de_PDF()
    {
        Grant("alice", 10);
        AddNights("alice", Today.AddDays(-6), 7);
        var result = await service.RequestAsync("alice", Today.AddDays(-6), Today);

        Assert.Null(await service.GetPdfAsync("alice", result.ReportId!.Value));
        Assert.Null(await service.GetPreviewPdfAsync("alice", result.ReportId.Value));
        Assert.False(await service.IsReadyAsync("alice", result.ReportId.Value));
        var item = Assert.Single((await service.GetPageAsync("alice", null)).Reports);
        Assert.True(item.IsPending);
    }

    [Fact]
    public async Task Au_demarrage_les_rapports_interrompus_sont_retires_sans_debit()
    {
        Grant("alice", 10);
        AddNights("alice", Today.AddDays(-6), 7);
        await service.RequestAsync("alice", Today.AddDays(-6), Today);
        var services = new ServiceCollection().AddScoped<ApplicationDbContext>(_ => NewContext()).BuildServiceProvider();

        await new PendingReportCleanup(services.GetRequiredService<IServiceScopeFactory>(), NullLogger<PendingReportCleanup>.Instance)
            .StartAsync(CancellationToken.None);

        Assert.Empty(db.Reports.AsNoTracking());
        Assert.Equal(10, await Balance("alice"));
    }

    // ---------- Envoi par courriel (#35) ----------

    [Fact]
    public async Task Rapport_termine_est_envoye_a_l_adresse_du_compte_avec_son_PDF()
    {
        var id = await CompletedReportAsync();

        var status = await service.SendByEmailAsync("alice", id);
        await RunQueueAsync();

        Assert.Equal(ReportEmailStatus.Queued, status);
        var message = Assert.Single(mail.Sent);
        Assert.Equal("alice@exemple.com", message.ToAddress);
        var attachment = Assert.Single(message.Attachments!);
        Assert.Equal("application/pdf", attachment.ContentType);
        // Pièce jointe et téléchargement sont deux rendus du même rapport (heure de création propre à chacun) : même
        // contenu affiché, comparé sur le texte extrait par PdfPig plutôt qu'octet par octet
        Assert.Equal(ReportLanguageTests.PdfText((await service.GetPdfAsync("alice", id))!.Content),
            ReportLanguageTests.PdfText(attachment.Content));
        Assert.Equal($"sleeptrack-report-{Today.AddDays(-6):yyyy-MM-dd}-{Today:yyyy-MM-dd}.pdf", attachment.FileName);
    }

    [Fact]
    public async Task Un_utilisateur_ne_peut_pas_envoyer_le_rapport_d_un_autre()
    {
        var id = await CompletedReportAsync();
        mail.Sent.Clear();

        Assert.Equal(ReportEmailStatus.NotFound, await service.SendByEmailAsync("bob", id));
        await RunQueueAsync();

        Assert.Empty(mail.Sent);
    }

    [Fact]
    public async Task Un_rapport_en_cours_ne_peut_pas_etre_envoye()
    {
        Grant("alice", 10);
        AddNights("alice", Today.AddDays(-6), 7);
        var pending = await service.RequestAsync("alice", Today.AddDays(-6), Today);

        Assert.Equal(ReportEmailStatus.NotFound, await service.SendByEmailAsync("alice", pending.ReportId!.Value));
    }

    [Fact]
    public async Task Sans_serveur_SMTP_l_envoi_n_est_pas_propose()
    {
        var id = await CompletedReportAsync();
        mail.Enabled = false;

        Assert.Equal(ReportEmailStatus.Unavailable, await service.SendByEmailAsync("alice", id));
        var page = await service.GetPageAsync("alice", null);
        Assert.False(page.EmailAvailable);
        Assert.Equal("a•••@exemple.com", page.MaskedEmail);
    }

    [SkippableFact]
    public async Task Le_courriel_du_rapport_arrive_dans_Mailpit_avec_le_bon_PDF()
    {
        var mailpit = new HttpClient { BaseAddress = new Uri("http://localhost:8025/api/v1/"), Timeout = TimeSpan.FromSeconds(3) };
        var running = false;
        try { running = (await mailpit.GetAsync("info")).IsSuccessStatusCode; }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException) { }
        Skip.IfNot(running, "Mailpit ne tourne pas : docker compose up -d mailpit");

        // Adresse unique : retrouve ce courriel parmi ceux déjà dans la boîte Mailpit
        var address = $"rapport-{Guid.NewGuid():N}@exemple.com";
        var user = db.Users.Single(u => u.Id == "alice");
        user.Email = address;
        db.SaveChanges();
        var id = await CompletedReportAsync();
        var smtp = new MailKitEmailSender(Options.Create(new SmtpOptions
            { Host = "localhost", Port = 1025, Security = SecureSocketOptions.None, TimeoutSeconds = 5 }),
            NullLogger<MailKitEmailSender>.Instance);

        await Mailer(smtp).SendAsync("alice", id, "fr");

        var search = await mailpit.GetFromJsonAsync<MailpitSearch>($"search?query=to:\"{address}\"");
        var summary = Assert.Single(search!.Messages);
        Assert.StartsWith("Votre rapport de sommeil SleepTrack\u00a0: Du ", summary.Subject);
        var message = await mailpit.GetFromJsonAsync<MailpitMessage>($"message/{summary.Id}");
        var attachment = Assert.Single(message!.Attachments);
        Assert.Equal("application/pdf", attachment.ContentType);
        // Deux rendus du même rapport dans la langue du courriel : même texte, octets possiblement différents (heure
        // de création du PDF)
        ReportFileDto download;
        using (CultureScope.Use("fr")) download = (await service.GetPdfAsync("alice", id))!;
        Assert.Equal(ReportLanguageTests.PdfText(download.Content),
            ReportLanguageTests.PdfText(await mailpit.GetByteArrayAsync($"message/{summary.Id}/part/{attachment.PartId}")));
        await mailpit.SendAsync(new HttpRequestMessage(HttpMethod.Delete, "messages") { Content = JsonContent.Create(new { IDs = new[] { summary.Id } }) });
    }

    private sealed record MailpitSummary([property: JsonPropertyName("ID")] string Id, string Subject);
    private sealed record MailpitSearch(IReadOnlyList<MailpitSummary> Messages);
    private sealed record MailpitAttachment(string PartId, string FileName, string ContentType);
    private sealed record MailpitMessage(IReadOnlyList<MailpitAttachment> Attachments);

    private async Task<int> CompletedReportAsync()
    {
        Grant("alice", 10);
        AddNights("alice", Today.AddDays(-6), 7);
        var result = await service.RequestAsync("alice", Today.AddDays(-6), Today);
        await RunQueueAsync();
        queue.Work.Clear();
        return result.ReportId!.Value;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Echec_HTTP_ou_JSON_Ollama_ne_debite_pas_le_credit(bool invalidJson)
    {
        Grant("alice", 10);
        AddNights("alice", Today.AddDays(-2), 3);
        var request = await service.RequestAsync("alice", Today.AddDays(-2), Today);
        using var client = new HttpClient(new LocalAiReportWriterTests.Handler((_, _) => Task.FromResult(
            invalidJson ? LocalAiReportWriterTests.Envelope("invalide")
                : new HttpResponseMessage(System.Net.HttpStatusCode.ServiceUnavailable))));
        using var context = NewContext();
        var generator = new ReportGenerator(context, new LocalAiReportWriter(client, Options.Create(new LocalAiOptions()), Localizer()),
            new QuestPdfReportRenderer(), storage, notifier, Options.Create(new ScoringOptions()), Localizer(), new Clock(), generatorLog);
        await generator.GenerateAsync(request.ReportId!.Value, "fr");
        Assert.Empty(db.Reports);
        Assert.Equal(10, await Balance("alice"));
        Assert.Equal((request.ReportId.Value, false), Assert.Single(notifier.Sent));
    }

    [SkippableTheory]
    [InlineData("fr")]
    [InlineData("en")]
    [InlineData("es")]
    public async Task Ollama_local_produit_un_vrai_PDF_et_un_seul_debit(string culture)
    {
        Skip.If(Environment.GetEnvironmentVariable("SLEEPTRACK_TEST_OLLAMA") != "1",
            "Essai manuel : SLEEPTRACK_TEST_OLLAMA=1 et Ollama local avec qwen3:8b requis.");
        Grant("alice", 10);
        AddNights("alice", Today.AddDays(-2), 3, scores: [80, 70, 75]);
        var request = await service.RequestAsync("alice", Today.AddDays(-2), Today);
        using var client = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
        using var context = NewContext();
        var generator = new ReportGenerator(context, new LocalAiReportWriter(client, Options.Create(new LocalAiOptions()), Localizer()),
            new QuestPdfReportRenderer(), storage, notifier, Options.Create(new ScoringOptions()), Localizer(), new Clock(), generatorLog);
        var started = System.Diagnostics.Stopwatch.StartNew();
        await generator.GenerateAsync(request.ReportId!.Value, culture);
        var report = Assert.Single(db.Reports);
        var text = JsonSerializer.Deserialize<ReportRecommendationsDto>(report.RecommendationsJson, ReportJson.Options)!;
        Assert.True(text.IsValid());
        Assert.Equal("ollama:qwen3:8b", text.Source);
        var file = await service.GetPdfAsync("alice", request.ReportId.Value);
        Assert.NotNull(file);
        Assert.StartsWith("%PDF", System.Text.Encoding.ASCII.GetString(file.Content, 0, 4));
        await generator.GenerateAsync(request.ReportId.Value, culture);
        Assert.Equal(9, await Balance("alice"));
        Assert.Single(db.CreditTransactions.Where(t => t.Type == CreditTransactionType.Spend));
        // Export facultatif de données synthétiques pour la revue humaine, jamais de données utilisateur réelles.
        var export = Environment.GetEnvironmentVariable("SLEEPTRACK_TEST_OLLAMA_OUTPUT");
        if (!string.IsNullOrWhiteSpace(export))
        {
            Directory.CreateDirectory(export);
            await File.WriteAllBytesAsync(Path.Combine(export, $"rapport-{culture}.pdf"), file.Content);
            await File.WriteAllTextAsync(Path.Combine(export, $"rapport-{culture}.json"),
                JsonSerializer.Serialize(new { culture, seconds = started.Elapsed.TotalSeconds, text }, ReportJson.Options));
        }
    }

    // ---------- Outils ----------

    private ApplicationDbContext NewContext() =>
        new SqliteApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options);

    private ReportGenerator Generator()
    {
        var context = NewContext();
        return new ReportGenerator(context, writer, new QuestPdfReportRenderer(), storage, notifier,
            Options.Create(new ScoringOptions()), Localizer(), new Clock(), generatorLog);
    }

    private ReportPdfSource PdfSource(ApplicationDbContext context) =>
        new(context, new QuestPdfReportRenderer(), storage, Localizer(), NullLogger<ReportPdfSource>.Instance);

    // Même contexte pour le courriel et son PDF, comme une portée de QueuedTaskWorker
    private ReportMailer Mailer(IEmailSender sender)
    {
        var context = NewContext();
        return new ReportMailer(context, PdfSource(context), sender, Localizer(), NullLogger<ReportMailer>.Instance);
    }

    // Exécute les tâches mises en file, chacune avec sa propre portée (comme QueuedTaskWorker)
    private async Task RunQueueAsync()
    {
        var services = new ServiceCollection()
            .AddScoped<IReportGenerator>(_ => Generator())
            .AddScoped<IReportMailer>(_ => Mailer(mail))
            .BuildServiceProvider();
        foreach (var work in queue.Work.ToList())
        {
            await using var scope = services.CreateAsyncScope();
            await work(scope.ServiceProvider, CancellationToken.None);
        }
    }

    internal static IStringLocalizer<SharedResource> Localizer() =>
        new StringLocalizer<SharedResource>(new ResourceManagerStringLocalizerFactory(
            Options.Create(new LocalizationOptions { ResourcesPath = "Resources" }), NullLoggerFactory.Instance));

    private void Grant(string userId, int credits)
    {
        db.CreditTransactions.Add(new CreditTransaction { UserId = userId, Type = CreditTransactionType.FreeGrant,
            Amount = credits, Balance = credits, ReferenceId = "registration", CreatedAt = Now.AddDays(-30) });
        db.SaveChanges();
    }

    private void AddNights(string userId, DateOnly first, int count, int[]? scores = null)
    {
        for (var i = 0; i < count; i++)
        {
            var date = first.AddDays(i);
            db.SleepEntries.Add(new SleepEntry { UserId = userId, Date = date, Bedtime = new(23, 0), WakeTime = new(7, 0),
                SleepOnsetMinutes = 15, Awakenings = 1, QualityRating = 7, RefreshmentRating = 7, CreatedAt = Now });
            if (scores is not null)
                db.SleepScores.Add(new SleepScore { UserId = userId, Date = date, TotalScore = scores[i],
                    DurationScore = 30, QualityScore = 20, RoutineScore = scores[i] - 50, ComponentsJson = "{}" });
        }
        db.SaveChanges();
    }

    private async Task<int> Balance(string userId) =>
        await db.CreditTransactions.AsNoTracking().Where(t => t.UserId == userId)
            .OrderByDescending(t => t.CreatedAt).ThenByDescending(t => t.Id)
            .Select(t => t.Balance).FirstAsync();

    private sealed class Clock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(Now);
    }

    private sealed class Host : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Testing";
        public string ApplicationName { get; set; } = "sleeptracker";
        public string ContentRootPath { get; set; } = Path.GetTempPath();
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private sealed class Queue : IBackgroundTaskQueue
    {
        public List<BackgroundWork> Work { get; } = [];

        public ValueTask<Guid> EnqueueAsync(string name, BackgroundWork work, CancellationToken cancellationToken = default)
        {
            Work.Add(work);
            return ValueTask.FromResult(Guid.NewGuid());
        }
    }

    private sealed class Writer : IAiReportWriter
    {
        public bool Available { get; set; } = true;
        public bool Fail { get; set; }
        public ReportRecommendationsDto? Response { get; set; }
        public ReportScoresDto? Received { get; private set; }
        public bool IsAvailable => Available;

        public Task<ReportRecommendationsDto> WriteAsync(ReportScoresDto scores, CancellationToken cancellationToken = default)
        {
            Received = scores;
            if (Fail) throw new HttpRequestException("Fournisseur d'IA injoignable (simulé).");
            return Task.FromResult(Response ?? new ReportRecommendationsDto("test", "Résumé.", [new("Titre", "Texte.")]));
        }
    }

    private sealed class Mail : IEmailSender
    {
        public bool Enabled { get; set; } = true;
        public EmailSendStatus Result { get; set; } = EmailSendStatus.Sent;
        public List<EmailMessage> Sent { get; } = [];
        public bool IsEnabled => Enabled;

        public Task<EmailSendStatus> SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
        {
            if (Result == EmailSendStatus.Sent) Sent.Add(message);
            return Task.FromResult(Result);
        }
    }

    private sealed class Notifier : IReportNotifier
    {
        public List<(int ReportId, bool Ready)> Sent { get; } = [];

        public Task ReportUpdatedAsync(string userId, int reportId, bool ready, CancellationToken cancellationToken = default)
        {
            Sent.Add((reportId, ready));
            return Task.CompletedTask;
        }
    }
}
