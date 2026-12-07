// Langue des rapports (issue #104) : un rapport généré dans une langue s'affiche, se télécharge et s'envoie dans la
// langue courante de l'utilisateur (CurrentUICulture), avec les mêmes chiffres et sans nouveau débit. Les rapports
// enregistrés avant le correctif (texte figé dans une seule langue) ont un repli : texte de démonstration recalculé
// à partir des chiffres, conseils IA retraduits à partir de leurs libellés. Le PDF est rendu à chaque lecture ; si
// c'est impossible, le fichier enregistré à la génération est servi.
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using sleeptracker.Data;
using sleeptracker.DTOs.Email;
using sleeptracker.DTOs.Reports;
using sleeptracker.Enums;
using sleeptracker.Models;
using sleeptracker.Services;
using sleeptracker.Services.Background;
using sleeptracker.Services.Email;
using sleeptracker.Services.Reports;
using sleeptracker.Services.Reports.Ai;
using sleeptracker.Services.Reports.Pdf;
using sleeptracker.Services.Scoring;
using sleeptracker.Tests.Scoring;
using sleeptracker.Tests.Support;

namespace sleeptracker.Tests.Reports;

public sealed class ReportLanguageTests : IDisposable
{
    private static readonly DateTime Now = new(2026, 11, 20, 15, 0, 0, DateTimeKind.Utc);
    private static readonly DateOnly Today = new(2026, 11, 20);

    // Valeurs lues dans Resources/SharedResource.es.resx (clés anglaises "Keep regular hours.", etc.)
    private const string EsKeepRegularHours = "Mantenga horarios regulares.";
    private const string EsSummaryTitle = "Resumen y recomendaciones";
    private const string EsDemoDisclaimer = "SleepTrack ofrece seguimiento e información, nunca un diagnóstico médico. La puntuación la calcula SleepTrack.";
    private const string FrSummaryTitle = "Résumé et recommandations";

    private readonly SqliteConnection connection = new("DataSource=:memory:");
    private readonly ApplicationDbContext db;
    private readonly string storageDirectory = Path.Combine(Path.GetTempPath(), "st-reports-lang-" + Guid.NewGuid().ToString("N"));
    private readonly Queue queue = new();
    private readonly Writer writer = new();
    private readonly Notifier notifier = new();
    private readonly Mail mail = new();
    private readonly ListLogger<ReportGenerator> generatorLog = new();
    private readonly FileReportStorage storage;
    private readonly ReportService service;

    public ReportLanguageTests()
    {
        connection.Open();
        db = NewContext();
        db.Database.EnsureCreated();
        db.Users.AddRange(
            new AppUser { Id = "alice", Email = "alice@exemple.com", Timezone = "UTC", TargetSleepHours = 8, Goal = "Test", DateOfBirth = new(2000, 1, 1) },
            new AppUser { Id = "bob", Email = "bob@exemple.com", Timezone = "UTC", TargetSleepHours = 8, Goal = "Test", DateOfBirth = new(2000, 1, 1) });
        db.SaveChanges();
        storage = new FileReportStorage(Options.Create(new ReportOptions { StorageDirectory = storageDirectory }), new Host());
        service = Service(PdfSource(db, new QuestPdfReportRenderer()));
    }

    public void Dispose()
    {
        db.Dispose();
        connection.Dispose();
        if (Directory.Exists(storageDirectory)) Directory.Delete(storageDirectory, recursive: true);
    }

    // ---------- Page « Mes rapports » ----------

    [Fact]
    public async Task Un_rapport_de_demonstration_genere_en_francais_s_affiche_dans_la_langue_courante_sans_nouveau_debit()
    {
        var id = await GenerateInFrenchAsync();

        ReportDetailDto fr;
        using (CultureScope.Use("fr")) fr = (await service.GetPageAsync("alice", id)).Selected!;
        var transactionsBefore = await db.CreditTransactions.AsNoTracking().CountAsync();

        var read = new Dictionary<string, ReportsPageDto>();
        foreach (var culture in new[] { "en", "es" })
        {
            using (CultureScope.Use(culture))
            {
                read[culture] = await service.GetPageAsync("alice", id);
                Assert.NotNull(await service.GetPdfAsync("alice", id));
                Assert.NotNull(await service.GetPreviewPdfAsync("alice", id));
                Assert.Equal(ReportEmailStatus.Queued, await service.SendByEmailAsync("alice", id));
            }
        }
        await RunQueueAsync();

        // Mêmes chiffres, aucun nouveau débit : seule la langue du texte change
        Assert.Equal(9, read["es"].CreditBalance);
        Assert.Equal(9, await Balance("alice"));
        Assert.Equal(transactionsBefore, await db.CreditTransactions.AsNoTracking().CountAsync());
        Assert.Single(db.CreditTransactions.AsNoTracking().Where(t => t.Type == CreditTransactionType.Spend));
        foreach (var culture in new[] { "en", "es" })
            Assert.Equal(Json(fr.Scores), Json(read[culture].Selected!.Scores));

        foreach (var culture in new[] { "en", "es" })
        {
            var expected = await DemoTextAsync(culture, fr.Scores);
            var actual = read[culture].Selected!.Recommendations;
            Assert.NotEqual(fr.Recommendations.Summary, actual.Summary);
            Assert.Equal(expected.Summary, actual.Summary);
            Assert.Equal(Json(expected.Items), Json(actual.Items));
            Assert.Equal(ReportRecommendationsDto.DemoSource, actual.Source);
        }
        Assert.Contains(read["es"].Selected!.Recommendations.Items, item => item.Title == EsKeepRegularHours);
    }

    // ---------- PDF ----------

    [Theory]
    [InlineData("en", false, "Summary and recommendations",
        "SleepTrack provides tracking and information, never a medical diagnosis. The score is calculated by SleepTrack.")]
    [InlineData("en", true, "Summary and recommendations",
        "SleepTrack provides tracking and information, never a medical diagnosis. The score is calculated by SleepTrack.")]
    [InlineData("es", false, EsSummaryTitle, EsDemoDisclaimer)]
    [InlineData("es", true, EsSummaryTitle, EsDemoDisclaimer)]
    public async Task Un_rapport_genere_en_francais_a_son_PDF_dans_la_langue_courante(
        string culture, bool preview, string adviceTitle, string disclaimer)
    {
        var id = await GenerateInFrenchAsync();
        ReportDetailDto fr;
        string frText;
        using (CultureScope.Use("fr"))
        {
            fr = (await service.GetPageAsync("alice", id)).Selected!;
            frText = PdfText((await service.GetPdfAsync("alice", id))!.Content);
        }
        // Témoin : l'extraction de texte retrouve bien le résumé dans le PDF français
        Assert.Contains(Compact(fr.Recommendations.Summary), frText);

        string text;
        using (CultureScope.Use(culture))
            text = PdfText((preview ? await service.GetPreviewPdfAsync("alice", id) : await service.GetPdfAsync("alice", id))!.Content);

        var expected = await DemoTextAsync(culture, fr.Scores);
        Assert.DoesNotContain(Compact(FrSummaryTitle), text);
        Assert.Contains(Compact(adviceTitle), text);
        Assert.Contains(Compact(disclaimer), text);
        Assert.Contains(Compact(expected.Summary), text);
        Assert.Equal(9, await Balance("alice"));
    }

    // ---------- Repli sur le fichier enregistré ----------

    [Fact]
    public async Task Si_le_PDF_ne_peut_pas_etre_rendu_le_fichier_enregistre_est_servi()
    {
        var id = await GenerateInFrenchAsync();
        var stored = await storage.ReadAsync(PdfPathOf(id));
        var log = new ListLogger<ReportPdfSource>();
        var failing = Service(new ReportPdfSource(db, new FailingRenderer(), storage, Localizer(), log));

        ReportFileDto? file;
        using (CultureScope.Use("en")) file = await failing.GetPdfAsync("alice", id);

        // Version française enregistrée à la génération, servie telle quelle ; le téléchargement reste tracé
        Assert.Equal(stored, file!.Content);
        Assert.Contains(Compact(FrSummaryTitle), PdfText(file.Content));
        Assert.Contains(log.Entries, e => e.Level == LogLevel.Warning && e.Message.Contains($"{id}"));
        Assert.Single(db.AuditLogs.AsNoTracking().Where(a => a.Action == AuditAction.DownloadReport));
        Assert.Equal(9, await Balance("alice"));
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("illisible")]
    public async Task Avec_des_chiffres_illisibles_le_fichier_enregistre_est_servi_sinon_rien(string scoresJson)
    {
        var id = await GenerateInFrenchAsync();
        var pdfPath = PdfPathOf(id);
        var stored = await storage.ReadAsync(pdfPath);
        await db.Reports.Where(r => r.Id == id).ExecuteUpdateAsync(s => s.SetProperty(r => r.ScoresJson, scoresJson));

        using (CultureScope.Use("en"))
        {
            Assert.Equal(stored, (await service.GetPreviewPdfAsync("alice", id))!.Content);
            storage.Delete(pdfPath);
            Assert.Null(await service.GetPreviewPdfAsync("alice", id));
        }
    }

    // ---------- Courriel ----------

    [Fact]
    public async Task Un_rapport_genere_en_francais_envoye_en_anglais_a_un_PDF_anglais()
    {
        var id = await GenerateInFrenchAsync();
        ReportScoresDto scores;
        using (CultureScope.Use("fr")) scores = (await service.GetPageAsync("alice", id)).Selected!.Scores;

        using (CultureScope.Use("en"))
            Assert.Equal(ReportEmailStatus.Queued, await service.SendByEmailAsync("alice", id));
        // La culture a été capturée à la mise en file : la tâche s'exécute ici sous une autre culture
        using (CultureScope.Use("fr")) await RunQueueAsync();

        var message = Assert.Single(mail.Sent);
        Assert.StartsWith("Your SleepTrack sleep report", message.Subject);
        var text = PdfText(Assert.Single(message.Attachments!).Content);
        Assert.DoesNotContain(Compact(FrSummaryTitle), text);
        Assert.Contains(Compact("Summary and recommendations"), text);
        Assert.Contains(Compact((await DemoTextAsync("en", scores)).Summary), text);
        Assert.Equal(9, await Balance("alice"));
    }

    // ---------- Rapports enregistrés avant le correctif ----------

    [Fact]
    public async Task Un_rapport_de_demonstration_existant_en_francais_s_affiche_en_anglais()
    {
        var scores = LegacyScores();
        ReportRecommendationsDto frDemo;
        using (CultureScope.Use("fr"))
            frDemo = await new DemoAiReportWriter(Localizer(), NullLogger<DemoAiReportWriter>.Instance).WriteAsync(scores);
        var id = await InsertLegacyReportAsync(scores, LegacyJson(frDemo.Source, frDemo.Summary,
            frDemo.Items.Select(i => (i.Title, i.Text)).ToArray()));

        ReportDetailDto en;
        using (CultureScope.Use("en")) en = (await service.GetPageAsync("alice", id)).Selected!;

        var expected = await DemoTextAsync("en", scores);
        Assert.Equal(Json(scores), Json(en.Scores));
        Assert.Equal(expected.Summary, en.Recommendations.Summary);
        Assert.Equal(Json(expected.Items), Json(en.Recommendations.Items));
    }

    [Fact]
    public async Task Un_rapport_IA_existant_en_francais_a_ses_conseils_traduits_et_garde_son_resume_en_francais()
    {
        const string frSummary = "Sur 2 nuits, votre Score de Sommeil moyen est de 75/100 et vous avez dormi 7 h 45 par nuit en moyenne.";
        var localizer = Localizer();
        (string Title, string Text)[] Advice()
        {
            return
            [
                (localizer["Keep regular hours."].Value, localizer["Aim for consistent bedtimes and wake-up times."].Value),
                (localizer["Protect your sleep time."].Value, localizer["Leave enough time in bed to meet your sleep goal."].Value)
            ];
        }
        (string Title, string Text)[] frAdvice, esAdvice;
        using (CultureScope.Use("fr")) frAdvice = Advice();
        using (CultureScope.Use("es")) esAdvice = Advice();
        Assert.Equal(EsKeepRegularHours, esAdvice[0].Title);
        var id = await InsertLegacyReportAsync(LegacyScores(), LegacyJson("ollama:test", frSummary, frAdvice));

        ReportRecommendationsDto fr, es;
        using (CultureScope.Use("fr")) fr = (await service.GetPageAsync("alice", id)).Selected!.Recommendations;
        using (CultureScope.Use("es")) es = (await service.GetPageAsync("alice", id)).Selected!.Recommendations;

        Assert.Equal(frSummary, fr.Summary);
        Assert.Equal(frAdvice, fr.Items.Select(i => (i.Title, i.Text)).ToArray());
        Assert.Equal(esAdvice, es.Items.Select(i => (i.Title, i.Text)).ToArray());
        Assert.False(string.IsNullOrWhiteSpace(es.Summary));
        Assert.NotEqual(frSummary, es.Summary);
    }

    // ---------- Rapports IA neufs ----------

    [Fact]
    public async Task Un_rapport_IA_genere_en_francais_s_affiche_avec_le_texte_IA_de_la_langue_courante()
    {
        writer.Respond = MultilingualAi;

        var id = await GenerateInFrenchAsync();

        ReportRecommendationsDto fr, en, es;
        using (CultureScope.Use("fr")) fr = (await service.GetPageAsync("alice", id)).Selected!.Recommendations;
        using (CultureScope.Use("en")) en = (await service.GetPageAsync("alice", id)).Selected!.Recommendations;
        using (CultureScope.Use("es")) es = (await service.GetPageAsync("alice", id)).Selected!.Recommendations;

        Assert.Single(db.CreditTransactions.AsNoTracking().Where(t => t.Type == CreditTransactionType.Spend));
        Assert.Equal(9, await Balance("alice"));
        Assert.Equal("Résumé IA fr", fr.Summary);
        Assert.Equal("Résumé IA en", en.Summary);
        Assert.Equal("Résumé IA es", es.Summary);
        Assert.Equal(EsKeepRegularHours, Assert.Single(es.Items).Title);
        Assert.Equal("Keep regular hours.", Assert.Single(en.Items).Title);
    }

    [Fact]
    public async Task Un_rapport_IA_reste_genere_si_le_redacteur_echoue_pour_une_autre_langue()
    {
        writer.Respond = MultilingualAi;
        writer.FailFor = "es";

        var id = await GenerateInFrenchAsync();

        // Partie « génération » : le rapport est terminé, débité une fois, notifié comme prêt
        Assert.True(await service.IsReadyAsync("alice", id));
        Assert.Single(db.CreditTransactions.AsNoTracking().Where(t => t.Type == CreditTransactionType.Spend));
        Assert.Equal((id, true), Assert.Single(notifier.Sent));

        ReportRecommendationsDto es;
        using (CultureScope.Use("es")) es = (await service.GetPageAsync("alice", id)).Selected!.Recommendations;
        Assert.False(string.IsNullOrWhiteSpace(es.Summary));
        Assert.NotEqual("Résumé IA fr", es.Summary);
    }

    // ---------- Outils ----------

    // Réponse d'une IA multilingue : résumé propre à la culture, conseil « horaires réguliers » traduit
    private static ReportRecommendationsDto MultilingualAi(string culture, ReportScoresDto scores)
    {
        var localizer = Localizer();
        return new ReportRecommendationsDto("ollama:test", "Résumé IA " + culture,
            [new(localizer["Keep regular hours."], localizer["Aim for consistent bedtimes and wake-up times."])]);
    }

    /// <summary>Rapport demandé et généré en français (culture capturée à la demande), 1 crédit débité sur 10.</summary>
    private async Task<int> GenerateInFrenchAsync()
    {
        Grant("alice", 10);
        AddNights("alice", Today.AddDays(-2), 3, [80, 70, 75]);
        ReportRequestResult result;
        using (CultureScope.Use("fr")) result = await service.RequestAsync("alice", Today.AddDays(-2), Today);
        await RunQueueAsync();
        queue.Work.Clear();
        Assert.Equal(9, await Balance("alice"));
        return result.ReportId!.Value;
    }

    private static async Task<ReportRecommendationsDto> DemoTextAsync(string culture, ReportScoresDto scores)
    {
        using (CultureScope.Use(culture))
            return await new DemoAiReportWriter(Localizer(), NullLogger<DemoAiReportWriter>.Instance).WriteAsync(scores);
    }

    private static ReportScoresDto LegacyScores() => new()
    {
        Version = ReportScoresDto.NightlyHabitScoresVersion,
        Start = Today.AddDays(-1), End = Today, Nights = 2, ScoredNights = 2, AverageScore = 75,
        AverageDurationScore = 30m, AverageQualityScore = 20m, AverageRoutineScore = 25m,
        AverageSleepMinutes = 465, TargetSleepMinutes = 480, AverageGapMinutes = -15, AverageQuality = 7m,
        BedtimeStdDevMinutes = 0, WakeTimeStdDevMinutes = 0,
        NightList =
        [
            new(Today.AddDays(-1), new(23, 0), new(7, 0), 465, 7, 80),
            new(Today, new(23, 0), new(7, 0), 465, 7, 70)
        ]
    };

    // Format enregistré jusqu'ici dans Report.RecommendationsJson (camelCase), écrit sans passer par le DTO
    private static string LegacyJson(string source, string summary, (string Title, string Text)[] items) =>
        JsonSerializer.Serialize(new { source, summary, items = items.Select(i => new { title = i.Title, text = i.Text }) }, ReportJson.Options);

    /// <summary>Rapport terminé enregistré avant le correctif : chiffres, texte figé en français et PDF français.</summary>
    private async Task<int> InsertLegacyReportAsync(ReportScoresDto scores, string recommendationsJson)
    {
        // PDF français réel, produit par une génération ordinaire pour un autre compte
        Grant("bob", 1);
        AddNights("bob", scores.Start, 2, [80, 70]);
        int bobReport;
        using (CultureScope.Use("fr")) bobReport = (await service.RequestAsync("bob", scores.Start, scores.End)).ReportId!.Value;
        await RunQueueAsync();
        queue.Work.Clear();
        byte[] frPdf;
        using (CultureScope.Use("fr")) frPdf = (await service.GetPdfAsync("bob", bobReport))!.Content;

        var report = new Report
        {
            UserId = "alice", DateRangeStart = scores.Start, DateRangeEnd = scores.End, CreatedAt = Now.AddDays(-1),
            ScoresJson = JsonSerializer.Serialize(scores, ReportJson.Options), RecommendationsJson = recommendationsJson,
            PdfPath = "en-cours.pdf"
        };
        db.Reports.Add(report);
        await db.SaveChangesAsync();
        report.PdfPath = await storage.SaveAsync(report.Id, frPdf);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        return report.Id;
    }

    private static string Json<T>(T value) => JsonSerializer.Serialize(value, ReportJson.Options);

    // PdfPig coupe les lignes et perd ou ajoute des espaces : on compare sans aucun blanc
    internal static string Compact(string text) => new(text.Where(c => !char.IsWhiteSpace(c)).ToArray());

    internal static string PdfText(byte[] pdf)
    {
        using var document = UglyToad.PdfPig.PdfDocument.Open(pdf);
        return Compact(string.Concat(document.GetPages().Select(page => page.Text)));
    }

    private ApplicationDbContext NewContext() =>
        new SqliteApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options);

    private ReportGenerator Generator() =>
        new(NewContext(), writer, new QuestPdfReportRenderer(), storage, notifier,
            Options.Create(new ScoringOptions()), Localizer(), new Clock(), generatorLog);

    private ReportService Service(IReportPdfSource pdfs) =>
        new(db, new UserClock(db, new Clock(), NullLogger<UserClock>.Instance), writer, pdfs, queue,
            mail, Localizer(), new Clock(), NullLogger<ReportService>.Instance);

    private ReportPdfSource PdfSource(ApplicationDbContext context, IReportPdfRenderer renderer) =>
        new(context, renderer, storage, Localizer(), NullLogger<ReportPdfSource>.Instance);

    private string PdfPathOf(int reportId) => db.Reports.AsNoTracking().Single(r => r.Id == reportId).PdfPath!;

    // Exécute les tâches mises en file, chacune avec sa propre portée (comme QueuedTaskWorker)
    private async Task RunQueueAsync()
    {
        var services = new ServiceCollection()
            .AddScoped<IReportGenerator>(_ => Generator())
            .AddScoped<IReportMailer>(_ =>
            {
                // Même contexte pour le courriel et son PDF, comme une portée de QueuedTaskWorker
                var context = NewContext();
                return new ReportMailer(context, PdfSource(context, new QuestPdfReportRenderer()), mail, Localizer(),
                    NullLogger<ReportMailer>.Instance);
            })
            .BuildServiceProvider();
        foreach (var work in queue.Work.ToList())
        {
            await using var scope = services.CreateAsyncScope();
            await work(scope.ServiceProvider, CancellationToken.None);
        }
    }

    private static IStringLocalizer<SharedResource> Localizer() => ReportServiceTests.Localizer();

    private void Grant(string userId, int credits)
    {
        db.CreditTransactions.Add(new CreditTransaction { UserId = userId, Type = CreditTransactionType.FreeGrant,
            Amount = credits, Balance = credits, ReferenceId = "registration", CreatedAt = Now.AddDays(-30) });
        db.SaveChanges();
    }

    private void AddNights(string userId, DateOnly first, int count, int[] scores)
    {
        for (var i = 0; i < count; i++)
        {
            var date = first.AddDays(i);
            db.SleepEntries.Add(new SleepEntry { UserId = userId, Date = date, Bedtime = new(23, 0), WakeTime = new(7, 0),
                SleepOnsetMinutes = 15, Awakenings = 1, QualityRating = 7, RefreshmentRating = 7, CreatedAt = Now });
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

    /// <summary>
    /// Rédacteur de test : par défaut le vrai texte de démonstration ; sinon une réponse par culture
    /// (CurrentUICulture au moment de l'appel), avec un échec possible pour une culture donnée.
    /// </summary>
    private sealed class Writer : IAiReportWriter
    {
        private readonly DemoAiReportWriter demo = new(Localizer(), NullLogger<DemoAiReportWriter>.Instance);
        public Func<string, ReportScoresDto, ReportRecommendationsDto>? Respond { get; set; }
        public string? FailFor { get; set; }
        public bool IsAvailable => true;

        public Task<ReportRecommendationsDto> WriteAsync(ReportScoresDto scores, CancellationToken cancellationToken = default)
        {
            var culture = System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
            if (culture == FailFor) throw new HttpRequestException($"Fournisseur d'IA injoignable en {culture} (simulé).");
            return Respond is null ? demo.WriteAsync(scores, cancellationToken) : Task.FromResult(Respond(culture, scores));
        }
    }

    private sealed class FailingRenderer : IReportPdfRenderer
    {
        public byte[] Render(ReportPdfModel model) => throw new InvalidOperationException("Rendu PDF impossible (simulé).");
    }

    private sealed class Mail : IEmailSender
    {
        public List<EmailMessage> Sent { get; } = [];
        public bool IsEnabled => true;

        public Task<EmailSendStatus> SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
        {
            Sent.Add(message);
            return Task.FromResult(EmailSendStatus.Sent);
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
