// Tests d'intégration des fonctions critiques (cahier des charges 8, issue #48) : l'app complète (WebApplicationFactory,
// SQLite en mémoire), par de vraies requêtes HTTP, pages Razor et file de tâches comprises. Chaque test protège une
// règle qui ne doit jamais casser :
//   - inscription : 10 crédits offerts ;
//   - isolation des données entre utilisateurs (pages Razor et /api) ;
//   - recalcul du score après un changement ;
//   - 1 crédit par rapport, même avec un double clic pendant la génération ;
//   - webhook Stripe : signature vérifiée, une session ne crédite qu'une fois.
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using sleeptracker.DTOs.Reports;
using sleeptracker.DTOs.Sleep;
using sleeptracker.Enums;
using sleeptracker.Models;
using sleeptracker.Services.Reports.Ai;
using sleeptracker.Tests.Api;
using Stripe;

namespace sleeptracker.Tests.Integration;

[Collection(SequentialCollection.Name)]
public sealed partial class RazorCriticalFlowsTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Password = "MotDePasse123!";

    // Hier (UTC) moins quelques jours : toujours dans le passé, quel que soit le fuseau de l'utilisateur.
    private static DateOnly Day(int daysAgo) => DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-1 - daysAgo);

    // ---------- Inscription ----------

    [Fact]
    public async Task Inscription_par_la_page_offre_exactement_10_credits()
    {
        var email = $"inscription-{Guid.NewGuid():N}@test.local";
        var client = Browser();
        var page = await client.GetStringAsync("/Identity/Account/Register");

        var response = await client.PostAsync("/Identity/Account/Register", Form(page, new()
        {
            ["Input.Email"] = email, ["Input.Password"] = Password, ["Input.ConfirmPassword"] = Password,
            ["Input.DateOfBirth"] = "2000-01-01", ["Input.Timezone"] = "America/Toronto", ["Input.TargetSleepHours"] = "8",
            ["Input.Goal"] = "Dormir plus régulièrement", ["Input.AcceptSleepDataProcessing"] = "true"
        }));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        await using var db = factory.NewDb();
        var userId = await db.Users.Where(u => u.Email == email).Select(u => u.Id).SingleAsync();
        var grant = Assert.Single(await db.CreditTransactions.Where(t => t.UserId == userId).ToListAsync());
        Assert.Equal((CreditTransactionType.FreeGrant, 10, 10), (grant.Type, grant.Amount, grant.Balance));
        // Connecté par l'inscription : la page des crédits affiche ce solde
        Assert.Contains("st-credits__balance-value mb-0\">10<", await client.GetStringAsync("/Credits"));
    }

    [Fact]
    public async Task Le_lien_de_parrainage_des_credits_est_repris_par_l_inscription()
    {
        var (referrer, referrerId) = await SignedInAsync();
        using var referrerClient = referrer;
        var creditsPage = await referrerClient.GetStringAsync("/Credits");
        var link = Regex.Match(creditsPage, "id=\"st-referral-link\"[^>]*value=\"([^\"]+)\"").Groups[1].Value;
        var registration = new Uri(WebUtility.HtmlDecode(link));

        using var guest = Browser();
        var page = await guest.GetStringAsync(registration.PathAndQuery);
        var code = Regex.Match(page, "name=\"Input.ReferralCode\"[^>]*value=\"([^\"]+)\"").Groups[1].Value;
        Assert.NotEmpty(code);
        var email = $"filleul-{Guid.NewGuid():N}@test.local";
        var response = await guest.PostAsync("/Identity/Account/Register", Form(page, new()
        {
            ["Input.Email"] = email, ["Input.Password"] = Password, ["Input.ConfirmPassword"] = Password,
            ["Input.DateOfBirth"] = "2000-01-01", ["Input.Timezone"] = "America/Toronto", ["Input.TargetSleepHours"] = "8",
            ["Input.Goal"] = "Dormir régulièrement", ["Input.AcceptSleepDataProcessing"] = "true", ["Input.ReferralCode"] = code
        }));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        await using var db = factory.NewDb();
        var referred = await db.Users.SingleAsync(u => u.Email == email);
        var referral = await db.Referrals.SingleAsync(r => r.ReferredUserId == referred.Id);
        Assert.Equal(referrerId, referral.ReferrerUserId);
        Assert.Null(referral.RewardedAt);
        Assert.False(await db.CreditTransactions.AnyAsync(t => t.UserId == referrerId && t.Type == CreditTransactionType.ReferralReward));
    }

    // ---------- Isolation entre utilisateurs ----------

    [Fact]
    public async Task Un_utilisateur_ne_voit_ni_ne_touche_les_donnees_d_un_autre()
    {
        var (alice, _) = await SignedInAsync();
        var (_, bobId) = await SignedInAsync();
        int bobNight, bobReport;
        await using (var db = factory.NewDb())
        {
            var night = NewNight(bobId, Day(40), notes: "note-privee-de-bob");
            db.SleepEntries.Add(night);
            var report = new Report { UserId = bobId, DateRangeStart = Day(40), DateRangeEnd = Day(40), ScoresJson = "{}",
                RecommendationsJson = "{}", PdfPath = "report-0-inexistant.pdf", CreatedAt = DateTime.UtcNow };
            db.Reports.Add(report);
            await db.SaveChangesAsync();
            (bobNight, bobReport) = (night.Id, report.Id);
        }

        // Pages Razor : la nuit de Bob n'est pas proposée à la modification, ses rapports sont introuvables
        var edit = await alice.GetAsync($"/Tracking?edit={bobNight}");
        Assert.Equal(HttpStatusCode.Redirect, edit.StatusCode);
        Assert.DoesNotContain("note-privee-de-bob", await alice.GetStringAsync("/Tracking"));
        Assert.Equal(HttpStatusCode.NotFound, (await alice.GetAsync($"/Reports?id={bobReport}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await alice.GetAsync($"/Reports/Download/{bobReport}")).StatusCode);
        var reports = await alice.GetStringAsync("/Reports");
        Assert.Equal(HttpStatusCode.NotFound, (await alice.PostAsync($"/Reports/Email/{bobReport}", Form(reports, new()))).StatusCode);

        // /api : même règle pour un autre utilisateur authentifié
        var api = factory.ClientFor(ApiFactory.UserA);
        Assert.Equal(HttpStatusCode.NotFound, (await api.GetAsync($"/api/sleep-entries/{bobNight}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await api.DeleteAsync($"/api/sleep-entries/{bobNight}")).StatusCode);
        await using var check = factory.NewDb();
        Assert.True(await check.SleepEntries.AnyAsync(e => e.Id == bobNight));
    }

    [Fact]
    public async Task Le_resume_hebdomadaire_s_active_et_se_desactive_depuis_les_rapports()
    {
        using var app = factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Smtp:Host", "localhost");
            builder.UseSetting("PasswordReset:PublicBaseUrl", "https://sleeptrack.example");
        });
        var (client, userId) = await SignedInAsync(app: app);
        using var reports = client;
        var page = await reports.GetStringAsync("/Reports");
        Assert.Contains("name=\"enabled\" value=\"true\"", page);

        var rejected = await reports.PostAsync("/Reports/WeeklySummary", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["enabled"] = "true"
        }));
        Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);
        var enabled = await reports.PostAsync("/Reports/WeeklySummary", Form(page, new() { ["enabled"] = "true" }));
        Assert.Equal(HttpStatusCode.Redirect, enabled.StatusCode);
        page = await reports.GetStringAsync(enabled.Headers.Location);
        Assert.Contains("name=\"enabled\" value=\"false\"", page);
        await using var db = factory.NewDb();
        var user = await db.Users.AsNoTracking().SingleAsync(u => u.Id == userId);
        Assert.Equal(user.Email, user.WeeklySummaryEmail);

        var disabled = await reports.PostAsync("/Reports/WeeklySummary", Form(page, new() { ["enabled"] = "false" }));
        Assert.Equal(HttpStatusCode.Redirect, disabled.StatusCode);
        Assert.Null(await db.Users.Where(u => u.Id == userId).Select(u => u.WeeklySummaryEmail).SingleAsync());
    }

    // ---------- Recalcul du score ----------

    [Fact]
    public async Task Le_score_est_recalcule_apres_chaque_changement_d_une_nuit()
    {
        var client = factory.ClientFor(ApiFactory.UserB);
        var date = Day(60);
        var created = await client.PostAsJsonAsync("/api/sleep-entries", NightBody(date, quality: 9));
        var entry = (await created.Content.ReadFromJsonAsync<SleepEntryDto>())!;
        var first = await ScoreOfAsync(ApiFactory.UserB, date);

        var updated = await client.PutAsJsonAsync($"/api/sleep-entries/{entry.Id}", NightBody(date, quality: 2));
        var second = await ScoreOfAsync(ApiFactory.UserB, date);
        var deleted = await client.DeleteAsync($"/api/sleep-entries/{entry.Id}");

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        Assert.NotNull(first);
        Assert.True(second < first, $"Qualité 9 → 2 : le score doit baisser ({first} → {second}).");
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Null(await ScoreOfAsync(ApiFactory.UserB, date));
    }

    // ---------- 1 crédit par rapport ----------

    [Fact]
    public async Task Double_clic_pendant_la_generation_ne_consomme_qu_un_credit()
    {
        // Rédacteur retenu : le premier rapport reste « en cours » pendant le second clic
        var writer = new HeldWriter();
        using var app = factory.WithWebHostBuilder(b => b.ConfigureTestServices(services =>
        {
            services.RemoveAll<IAiReportWriter>();
            services.AddSingleton<IAiReportWriter>(writer);
        }));
        var (client, userId) = await SignedInAsync(credits: 3, app);
        await using (var db = factory.NewDb())
        {
            for (var i = 0; i < 5; i++) db.SleepEntries.Add(NewNight(userId, Day(i)));
            await db.SaveChangesAsync();
        }
        var page = await client.GetStringAsync("/Reports");
        var body = new Dictionary<string, string>
        {
            ["Form.DateRangeStart"] = Day(4).ToString("yyyy-MM-dd"), ["Form.DateRangeEnd"] = Day(0).ToString("yyyy-MM-dd")
        };

        var first = await client.PostAsync("/Reports/Create", Form(page, new(body)));
        var second = await client.PostAsync("/Reports/Create", Form(page, new(body)));
        writer.Release();
        await WaitForReportsAsync(userId);

        Assert.Equal(HttpStatusCode.Redirect, first.StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, second.StatusCode);
        await using var check = factory.NewDb();
        var report = Assert.Single(await check.Reports.Where(r => r.UserId == userId).ToListAsync());
        var spend = Assert.Single(await check.CreditTransactions
            .Where(t => t.UserId == userId && t.Type == CreditTransactionType.Spend).ToListAsync());
        Assert.Equal((-1, 2, $"report:{report.Id}"), (spend.Amount, spend.Balance, spend.ReferenceId));
        var pdf = await client.GetAsync($"/Reports/Download/{report.Id}");
        var fileName = pdf.Content.Headers.ContentDisposition!.FileNameStar;
        Assert.EndsWith(".pdf", fileName);
        var inlineUrl = $"/Reports/Pdf/{report.Id}/{fileName}";
        var reportPage = await client.GetStringAsync($"/Reports?id={report.Id}");
        Assert.Contains($"href=\"{inlineUrl}\"", reportPage);
        Assert.Contains("target=\"_blank\"", reportPage);
        var inlinePdf = await client.GetAsync(inlineUrl);
        Assert.Equal(HttpStatusCode.OK, inlinePdf.StatusCode);
        Assert.Equal("application/pdf", inlinePdf.Content.Headers.ContentType!.MediaType);
        Assert.Equal("inline", inlinePdf.Content.Headers.ContentDisposition!.DispositionType);
        Assert.Equal(await pdf.Content.ReadAsByteArrayAsync(), await inlinePdf.Content.ReadAsByteArrayAsync());
        Assert.Equal("application/pdf", pdf.Content.Headers.ContentType?.MediaType);
    }

    private sealed class HeldWriter : IAiReportWriter
    {
        private readonly TaskCompletionSource _gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public bool IsAvailable => true;
        public void Release() => _gate.TrySetResult();

        public async Task<ReportRecommendationsDto> WriteAsync(ReportScoresDto scores, CancellationToken cancellationToken = default)
        {
            await _gate.Task.WaitAsync(TimeSpan.FromSeconds(30), cancellationToken);
            return new ReportRecommendationsDto("test", "Résumé.", [new("Titre", "Texte.")]);
        }
    }

    [Fact]
    public async Task Sans_credit_aucun_rapport_n_est_genere()
    {
        var (client, userId) = await SignedInAsync(credits: 0);
        await using (var db = factory.NewDb())
        {
            db.SleepEntries.Add(NewNight(userId, Day(0)));
            await db.SaveChangesAsync();
        }
        var page = await client.GetStringAsync("/Reports");

        var response = await client.PostAsync("/Reports/Create", Form(page, new()
        {
            ["Form.DateRangeStart"] = Day(0).ToString("yyyy-MM-dd"), ["Form.DateRangeEnd"] = Day(0).ToString("yyyy-MM-dd")
        }));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        await using var check = factory.NewDb();
        Assert.False(await check.Reports.AnyAsync(r => r.UserId == userId));
        Assert.False(await check.CreditTransactions.AnyAsync(t => t.UserId == userId));
    }

    // ---------- Webhook Stripe ----------

    [Fact]
    public async Task Webhook_Stripe_signe_credite_une_seule_fois_et_une_fausse_signature_est_refusee()
    {
        var (_, userId) = await SignedInAsync(credits: 10);
        var sessionId = $"cs_test_{Guid.NewGuid():N}";
        await using (var db = factory.NewDb())
        {
            db.Orders.Add(new Order { UserId = userId, StripeSessionId = sessionId, AmountUsd = 10m, CreditsGranted = 30,
                Status = OrderStatus.Pending, CreatedAt = DateTime.UtcNow });
            await db.SaveChangesAsync();
        }
        var payload = CheckoutCompleted(sessionId);
        var anonymous = factory.ClientFor(null);

        var forged = await anonymous.SendAsync(Webhook(payload, Sign(payload, "whsec_mauvais_secret")));
        var balanceAfterForged = await BalanceAsync(userId);
        var first = await anonymous.SendAsync(Webhook(payload, Sign(payload, ApiFactory.StripeWebhookSecret)));
        var replay = await anonymous.SendAsync(Webhook(payload, Sign(payload, ApiFactory.StripeWebhookSecret)));

        Assert.Equal(HttpStatusCode.BadRequest, forged.StatusCode);
        Assert.Equal(10, balanceAfterForged);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
        Assert.Equal(40, await BalanceAsync(userId));
        await using var check = factory.NewDb();
        Assert.Single(await check.CreditTransactions
            .Where(t => t.UserId == userId && t.Type == CreditTransactionType.Purchase).ToListAsync());
        Assert.Equal(OrderStatus.Completed, (await check.Orders.SingleAsync(o => o.StripeSessionId == sessionId)).Status);
    }

    // ---------- Outils ----------

    private HttpClient Browser() =>
        factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    /// <summary>Compte créé directement, puis connecté par la vraie page de connexion (cookie conservé).</summary>
    private async Task<(HttpClient Client, string UserId)> SignedInAsync(int? credits = null,
        WebApplicationFactory<Program>? app = null)
    {
        app ??= factory;
        _ = app.Server;
        var email = $"integration-{Guid.NewGuid():N}@test.local";
        string userId;
        using (var scope = app.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            var user = new AppUser { UserName = email, Email = email, Timezone = "UTC", TargetSleepHours = 8,
                Goal = "Test", DateOfBirth = new DateOnly(2000, 1, 1) };
            Assert.True((await users.CreateAsync(user, Password)).Succeeded);
            Assert.True((await users.AddToRoleAsync(user, "User")).Succeeded);
            userId = user.Id;
        }
        if (credits is { } amount and > 0)
        {
            await using var db = factory.NewDb();
            db.CreditTransactions.Add(new CreditTransaction { UserId = userId, Type = CreditTransactionType.FreeGrant,
                Amount = amount, Balance = amount, ReferenceId = "registration", CreatedAt = DateTime.UtcNow.AddDays(-1) });
            await db.SaveChangesAsync();
        }

        var client = app.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var page = await client.GetStringAsync("/Identity/Account/Login");
        var login = await client.PostAsync("/Identity/Account/Login", Form(page, new()
        {
            ["Input.Email"] = email, ["Input.Password"] = Password
        }));
        Assert.Equal(HttpStatusCode.Redirect, login.StatusCode);
        return (client, userId);
    }

    private static FormUrlEncodedContent Form(string page, Dictionary<string, string> fields)
    {
        fields["__RequestVerificationToken"] = AntiforgeryToken().Match(page).Groups[1].Value;
        return new FormUrlEncodedContent(fields);
    }

    private static SleepEntry NewNight(string userId, DateOnly date, string? notes = null) => new()
    {
        UserId = userId, Date = date, Bedtime = new(23, 0), WakeTime = new(7, 0), SleepOnsetMinutes = 15,
        Awakenings = 1, QualityRating = 7, RefreshmentRating = 7, Notes = notes, CreatedAt = DateTime.UtcNow
    };

    private static object NightBody(DateOnly date, int quality) => new
    {
        date, bedtime = "23:00:00", wakeTime = "07:00:00", sleepOnsetMinutes = 15, awakenings = 1,
        qualityRating = quality, refreshmentRating = quality, notes = "recalcul"
    };

    private async Task<int?> ScoreOfAsync(string userId, DateOnly date)
    {
        await using var db = factory.NewDb();
        return await db.SleepScores.Where(s => s.UserId == userId && s.Date == date)
            .Select(s => (int?)s.TotalScore).SingleOrDefaultAsync();
    }

    private async Task<int> BalanceAsync(string userId)
    {
        await using var db = factory.NewDb();
        return await db.CreditTransactions.Where(t => t.UserId == userId)
            .OrderByDescending(t => t.CreatedAt).ThenByDescending(t => t.Id)
            .Select(t => t.Balance).FirstAsync();
    }

    // La génération tourne dans la vraie file de tâches de l'app : on attend qu'aucun rapport ne soit en cours
    private async Task WaitForReportsAsync(string userId)
    {
        for (var i = 0; i < 100; i++)
        {
            await using var db = factory.NewDb();
            if (await db.Reports.AnyAsync(r => r.UserId == userId)
                && !await db.Reports.AnyAsync(r => r.UserId == userId && r.PdfPath == null))
                return;
            await Task.Delay(100);
        }
        Assert.Fail("Le rapport n'a pas été généré à temps.");
    }

    private static string CheckoutCompleted(string sessionId) => JsonSerializer.Serialize(new
    {
        id = $"evt_{Guid.NewGuid():N}", @object = "event", api_version = StripeConfiguration.ApiVersion,
        type = "checkout.session.completed", livemode = false,
        data = new { @object = new { id = sessionId, @object = "checkout.session",
            payment_status = "paid", mode = "payment", currency = "usd", amount_total = 1000, livemode = false } }
    });

    private static string Sign(string payload, string secret)
    {
        var timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var hash = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes($"{timestamp}.{payload}"));
        return $"t={timestamp},v1={Convert.ToHexString(hash).ToLowerInvariant()}";
    }

    private static HttpRequestMessage Webhook(string payload, string signature) =>
        new(HttpMethod.Post, "/payments/stripe/webhook")
        {
            Content = new StringContent(payload, Encoding.UTF8, "application/json"),
            Headers = { { "Stripe-Signature", signature } }
        };

    [GeneratedRegex("name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"")]
    private static partial Regex AntiforgeryToken();
}
