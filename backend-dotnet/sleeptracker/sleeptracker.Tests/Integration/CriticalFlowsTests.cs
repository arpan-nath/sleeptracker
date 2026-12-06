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
public sealed partial class CriticalFlowsTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Password = "MotDePasse123!";

    // Hier (UTC) moins quelques jours : toujours dans le passé, quel que soit le fuseau de l'utilisateur.
    private static DateOnly Day(int daysAgo) => DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-1 - daysAgo);

    // ---------- Inscription ----------

    [Theory]
    [InlineData(null, "/Dashboard")]
    [InlineData("/app/articles?type=1", "/app/articles?type=1")]
    [InlineData("/Reports", "/Reports")]
    [InlineData("https://example.com", "/Dashboard")]
    [InlineData("//example.com", "/Dashboard")]
    public async Task Inscription_par_la_page_offre_exactement_10_credits(string? returnUrl, string destination)
    {
        var email = $"inscription-{Guid.NewGuid():N}@test.local";
        var client = Browser();
        var page = await client.GetStringAsync("/Identity/Account/Register");

        var response = await client.PostAsync("/Identity/Account/Register", Form(page, new()
        {
            ["ReturnUrl"] = returnUrl ?? "",
            ["Input.Email"] = email, ["Input.Password"] = Password, ["Input.ConfirmPassword"] = Password,
            ["Input.DateOfBirth"] = "2000-01-01", ["Input.Timezone"] = "America/Toronto", ["Input.TargetSleepHours"] = "8",
            ["Input.Goal"] = "Dormir plus régulièrement", ["Input.AcceptSleepDataProcessing"] = "true"
        }));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(destination, response.Headers.Location!.ToString());
        await using var db = factory.NewDb();
        var userId = await db.Users.Where(u => u.Email == email).Select(u => u.Id).SingleAsync();
        var grant = Assert.Single(await db.CreditTransactions.Where(t => t.UserId == userId).ToListAsync());
        Assert.Equal((CreditTransactionType.FreeGrant, 10, 10), (grant.Type, grant.Amount, grant.Balance));
        // L'écran des crédits (/api/credits, issue #86) affiche ce solde
        using var api = factory.ClientFor(userId);
        Assert.Contains("\"balance\":10,", await api.GetStringAsync("/api/credits"));
    }

    [Fact]
    public async Task Le_lien_de_parrainage_des_credits_est_repris_par_l_inscription()
    {
        var (referrer, referrerId) = await SignedInAsync();
        referrer.Dispose();
        // L'écran React des crédits construit le lien d'inscription à partir de ce code (issue #86)
        using var api = factory.ClientFor(referrerId);
        using var credits = JsonDocument.Parse(await api.GetStringAsync("/api/credits"));
        var referralCode = credits.RootElement.GetProperty("referralCode").GetString();
        Assert.False(string.IsNullOrEmpty(referralCode));

        using var guest = Browser();
        var page = await guest.GetStringAsync($"/Identity/Account/Register?referral={Uri.EscapeDataString(referralCode!)}");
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

        // Pages Razor : la nuit de Bob n'est pas proposée à la modification, ses PDF déjà publiés sont introuvables
        var edit = await alice.GetAsync($"/Tracking?edit={bobNight}");
        Assert.Equal(HttpStatusCode.Redirect, edit.StatusCode);
        Assert.DoesNotContain("note-privee-de-bob", await alice.GetStringAsync("/Tracking"));
        Assert.Equal(HttpStatusCode.NotFound, (await alice.GetAsync($"/Reports/Download/{bobReport}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await alice.GetAsync($"/Reports/Preview/{bobReport}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await alice.GetAsync($"/Reports/PreviewStatus/{bobReport}")).StatusCode);

        // /api : même règle pour un autre utilisateur authentifié (nuits, et rapports de l'écran React, issue #86)
        var api = factory.ClientFor(ApiFactory.UserA);
        Assert.Equal(HttpStatusCode.NotFound, (await api.GetAsync($"/api/sleep-entries/{bobNight}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await api.DeleteAsync($"/api/sleep-entries/{bobNight}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await api.GetAsync($"/api/reports?id={bobReport}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await api.GetAsync($"/api/reports/{bobReport}/pdf/download")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await api.PostAsync($"/api/reports/{bobReport}/email", null)).StatusCode);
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
        using var browser = client;
        // L'ancien formulaire MVC exige toujours le jeton antiforgery
        var rejected = await browser.PostAsync("/Reports/WeeklySummary", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["enabled"] = "true"
        }));
        Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);

        // Écran React des rapports (issue #86)
        using var reports = ApiClient(app, userId);
        using (var page = JsonDocument.Parse(await reports.GetStringAsync("/api/reports")))
            Assert.True(page.RootElement.GetProperty("weeklySummaryAvailable").GetBoolean());
        var enabled = await reports.PostAsJsonAsync("/api/reports/weekly-summary", new { enabled = true });
        Assert.Equal(HttpStatusCode.OK, enabled.StatusCode);
        Assert.Contains("\"subscribed\":true", await enabled.Content.ReadAsStringAsync());
        await using var db = factory.NewDb();
        var user = await db.Users.AsNoTracking().SingleAsync(u => u.Id == userId);
        Assert.Equal(user.Email, user.WeeklySummaryEmail);

        var disabled = await reports.PostAsJsonAsync("/api/reports/weekly-summary", new { enabled = false });
        Assert.Equal(HttpStatusCode.OK, disabled.StatusCode);
        Assert.Null(await db.Users.Where(u => u.Id == userId).Select(u => u.WeeklySummaryEmail).SingleAsync());
        // Choix absent : refusé avant d'atteindre le service (400 de [ApiController], ApiProblems.InvalidModelState)
        Assert.Equal(HttpStatusCode.BadRequest,
            (await reports.PostAsJsonAsync("/api/reports/weekly-summary", new { })).StatusCode);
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
        // Demande par l'écran React (/api/reports, issue #86)
        using var api = ApiClient(app, userId);
        var body = new { dateRangeStart = Day(4), dateRangeEnd = Day(0) };

        var first = await api.PostAsJsonAsync("/api/reports", body);
        var second = await api.PostAsJsonAsync("/api/reports", body);
        writer.Release();
        await WaitForReportsAsync(userId);

        Assert.Equal(HttpStatusCode.Accepted, first.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        await using var check = factory.NewDb();
        var report = Assert.Single(await check.Reports.Where(r => r.UserId == userId).ToListAsync());
        var spend = Assert.Single(await check.CreditTransactions
            .Where(t => t.UserId == userId && t.Type == CreditTransactionType.Spend).ToListAsync());
        Assert.Equal((-1, 2, $"report:{report.Id}"), (spend.Amount, spend.Balance, spend.ReferenceId));
        // PDF de l'écran React : téléchargement nommé, aperçu en ligne, mêmes octets
        var pdf = await api.GetAsync($"/api/reports/{report.Id}/pdf/download");
        var fileName = pdf.Content.Headers.ContentDisposition!.FileNameStar;
        Assert.EndsWith(".pdf", fileName);
        Assert.Equal("application/pdf", pdf.Content.Headers.ContentType?.MediaType);
        var inlinePdf = await api.GetAsync($"/api/reports/{report.Id}/pdf");
        Assert.Equal(HttpStatusCode.OK, inlinePdf.StatusCode);
        Assert.Equal("application/pdf", inlinePdf.Content.Headers.ContentType!.MediaType);
        Assert.Equal("inline", inlinePdf.Content.Headers.ContentDisposition!.DispositionType);
        var bytes = await pdf.Content.ReadAsByteArrayAsync();
        Assert.Equal(bytes, await inlinePdf.Content.ReadAsByteArrayAsync());
        // Liens déjà publiés (courriels, favoris) : l'ancienne adresse en ligne sert toujours le même PDF
        var legacy = await client.GetAsync($"/Reports/Pdf/{report.Id}/{fileName}");
        Assert.Equal(HttpStatusCode.OK, legacy.StatusCode);
        Assert.Equal(bytes, await legacy.Content.ReadAsByteArrayAsync());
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
        client.Dispose();
        using var api = factory.ClientFor(userId);

        var response = await api.PostAsJsonAsync("/api/reports", new { dateRangeStart = Day(0), dateRangeEnd = Day(0) });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Contains("insufficient_credits", await response.Content.ReadAsStringAsync());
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

    /// <summary>Client /api de l'écran React (jeton de test X-Test-User), aussi pour une app reconfigurée.</summary>
    private static HttpClient ApiClient(WebApplicationFactory<Program> app, string userId)
    {
        var client = app.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        client.DefaultRequestHeaders.Add(ApiFactory.UserHeader, userId);
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("fr");
        return client;
    }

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
