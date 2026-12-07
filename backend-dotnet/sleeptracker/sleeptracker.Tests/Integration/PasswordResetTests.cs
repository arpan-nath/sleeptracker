// Mot de passe oublié par l'app complète (issue #64) : demande, courriel (expéditeur de test), lien, nouveau mot de passe,
// lien à usage unique, réponse identique pour un courriel inconnu, limite de débit et lien jamais construit à partir de
// l'en-tête Host de la requête.
using System.Net;
using System.Text.RegularExpressions;
using System.Threading.Channels;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using sleeptracker.DTOs.Email;
using sleeptracker.Enums;
using sleeptracker.Models;
using sleeptracker.Services.Email;
using sleeptracker.Services.Identity;
using sleeptracker.Tests.Api;

namespace sleeptracker.Tests.Integration;

public sealed partial class PasswordResetTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string OldPassword = "MotDePasse123!";
    private const string NewPassword = "NouveauMotDePasse456!";
    private const string PublicBaseUrl = "https://sleeptrack.test";
    private const string Forgot = "/Identity/Account/ForgotPassword";
    private const string Reset = "/Identity/Account/ResetPassword";
    private const string ReactOrigin = "http://localhost:5173";
    private const string LocalBackend = "http://localhost:5175";

    [Fact]
    public async Task Lien_recu_par_courriel_permet_de_choisir_un_nouveau_mot_de_passe()
    {
        var (app, mail) = App();
        var email = await CreateUserAsync(app);
        using var browser = Browser(app);

        var requested = await RequestLinkAsync(browser, email);
        Assert.Equal(HttpStatusCode.Redirect, requested.StatusCode);
        Assert.Equal("/Identity/Account/ForgotPasswordConfirmation", requested.Headers.Location?.OriginalString);

        var message = await mail.NextAsync();
        Assert.Equal(email, message.ToAddress);
        var link = ResetLink().Match(message.TextBody);
        Assert.True(link.Success, message.TextBody);
        Assert.StartsWith($"{PublicBaseUrl}{Reset}?code=", link.Value);

        var changed = await ResetAsync(browser, CodeOf(link.Value), email, NewPassword);
        Assert.Equal(HttpStatusCode.Redirect, changed.StatusCode);
        Assert.Equal("/Identity/Account/ResetPasswordConfirmation", changed.Headers.Location?.OriginalString);

        Assert.Equal(HttpStatusCode.Redirect, (await LogInAsync(Browser(app), email, NewPassword)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await LogInAsync(Browser(app), email, OldPassword)).StatusCode);
    }

    [Fact]
    public async Task Lien_demande_depuis_React_ramene_a_React_apres_la_connexion()
    {
        var (app, mail) = App(publicBaseUrl: LocalBackend);
        var email = await CreateUserAsync(app);
        using var browser = Browser(app);
        const string returnUrl = "%2Fapp%2Freports";

        var requested = await RequestLinkFromAsync(browser, $"?ReturnUrl={returnUrl}", email, ReactOrigin);
        Assert.Equal(HttpStatusCode.Redirect, requested.StatusCode);

        // Le lien s'ouvre sur l'origine qui sert React (autorisée par IdentityServer:ReactOrigins), pas sur le backend local
        var body = (await mail.NextAsync()).TextBody;
        var link = ResetLink().Match(body);
        Assert.StartsWith($"{ReactOrigin}{Reset}?code=", link.Value);
        Assert.Contains($"{link.Value}&returnUrl={returnUrl}", body);

        var resetUrl = $"{Reset}?code={CodeOf(link.Value)}&returnUrl={returnUrl}";
        var page = await browser.GetStringAsync(resetUrl);
        Assert.Contains("name=\"ReturnUrl\" value=\"/app/reports\"", page);
        Assert.Contains($"href=\"/Identity/Account/Login?returnUrl={returnUrl}\"", page);

        var changed = await browser.PostAsync(Reset, Form(page, new()
        {
            ["Input.Code"] = CodeOf(link.Value), ["Input.Email"] = email,
            ["Input.Password"] = NewPassword, ["Input.ConfirmPassword"] = NewPassword, ["ReturnUrl"] = "/app/reports"
        }));
        Assert.Equal(HttpStatusCode.Redirect, changed.StatusCode);
        var confirmation = changed.Headers.Location!.OriginalString;
        Assert.Equal($"/Identity/Account/ResetPasswordConfirmation?returnUrl={returnUrl}", confirmation);
        Assert.Contains($"href=\"/Identity/Account/Login?returnUrl={returnUrl}\"", await browser.GetStringAsync(confirmation));
    }

    [Fact]
    public async Task Lien_demande_depuis_React_avec_une_origine_non_autorisee_part_du_backend_sans_retour()
    {
        var (app, mail) = App(publicBaseUrl: LocalBackend);
        var email = await CreateUserAsync(app);
        using var browser = Browser(app);

        await RequestLinkFromAsync(browser, "?ReturnUrl=%2Fapp%2Freports", email, "https://attaquant.example");

        // Le backend local ne sert pas React : pas de retour React promis
        var body = (await mail.NextAsync()).TextBody;
        Assert.DoesNotContain("attaquant.example", body);
        Assert.Contains($"{LocalBackend}{Reset}?code=", body);
        Assert.DoesNotContain("returnUrl", body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Lien_demande_depuis_React_garde_l_adresse_publique_qui_sert_React()
    {
        var (app, mail) = App(publicAddressServesReact: true);
        var email = await CreateUserAsync(app);
        using var browser = Browser(app);

        await RequestLinkFromAsync(browser, "?ReturnUrl=%2Fapp%2Freports", email, ReactOrigin);

        // L'adresse publique figure dans IdentityServer:ReactOrigins : elle reste la base, avec le retour React
        var body = (await mail.NextAsync()).TextBody;
        Assert.DoesNotContain(ReactOrigin, body);
        Assert.Contains($"{PublicBaseUrl}{Reset}?code=", body);
        Assert.Contains("&returnUrl=%2Fapp%2Freports", body);
    }

    [Fact]
    public async Task Lien_demande_depuis_React_garde_une_adresse_publique_qui_ne_sert_pas_React_sans_retour()
    {
        var (app, mail) = App();
        var email = await CreateUserAsync(app);
        using var browser = Browser(app);

        await RequestLinkFromAsync(browser, "?ReturnUrl=%2Fapp%2Freports", email, ReactOrigin);

        // Ex. un tunnel vers le seul backend Razor : joignable d'un autre appareil, mais /app/… y mènerait à une 404
        var body = (await mail.NextAsync()).TextBody;
        Assert.DoesNotContain(ReactOrigin, body);
        Assert.Contains($"{PublicBaseUrl}{Reset}?code=", body);
        Assert.DoesNotContain("returnUrl", body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Origine_React_en_HTTP_sur_le_reseau_ne_remplace_pas_l_adresse_du_lien()
    {
        const string lanOrigin = "http://192.168.1.20:5173";
        var mail = new RecordingEmailSender();
        var app = factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("PasswordReset:PublicBaseUrl", LocalBackend);
            builder.UseSetting("IdentityServer:ReactOrigins:2", lanOrigin);
            builder.ConfigureTestServices(services => services.AddSingleton<IEmailSender>(mail));
        });
        var email = await CreateUserAsync(app);
        using var browser = Browser(app);

        await RequestLinkFromAsync(browser, "?ReturnUrl=%2Fapp%2Freports", email, lanOrigin);

        // Le jeton circulerait en clair sur le réseau : le lien garde l'adresse locale, sans retour React
        var body = (await mail.NextAsync()).TextBody;
        Assert.DoesNotContain(lanOrigin, body);
        Assert.Contains($"{LocalBackend}{Reset}?code=", body);
        Assert.DoesNotContain("returnUrl", body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Retour_React_racine_devient_le_chemin_servi_par_le_client()
    {
        var (app, mail) = App(publicBaseUrl: LocalBackend);
        var email = await CreateUserAsync(app);
        using var browser = Browser(app);

        await RequestLinkFromAsync(browser, "?ReturnUrl=%2Fapp", email, ReactOrigin);

        Assert.Contains("&returnUrl=%2Fapp%2F", (await mail.NextAsync()).TextBody);
    }

    [Theory]
    [InlineData("%2FReports")]
    [InlineData("%2Fapp%2F..%2FReports")]
    [InlineData("%2Fapp%2F%252e%252e%2FReports")]
    [InlineData("%2Fapp%2F..%5CReports")]
    public async Task Lien_demande_depuis_Razor_ne_reprend_pas_un_retour_hors_de_React(string returnUrl)
    {
        var (app, mail) = App();
        var email = await CreateUserAsync(app);
        using var browser = Browser(app);

        // Même avec une origine React autorisée, une demande Razor garde PublicBaseUrl et aucun retour
        await RequestLinkFromAsync(browser, $"?ReturnUrl={returnUrl}", email, ReactOrigin);

        var body = (await mail.NextAsync()).TextBody;
        Assert.Contains($"{PublicBaseUrl}{Reset}?code=", body);
        Assert.DoesNotContain("returnUrl", body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Lien_deja_utilise_ou_illisible_est_refuse_avec_un_seul_message()
    {
        var (app, mail) = App();
        var email = await CreateUserAsync(app);
        using var browser = Browser(app);
        await RequestLinkAsync(browser, email);
        var code = CodeOf(ResetLink().Match((await mail.NextAsync()).TextBody).Value);
        Assert.Equal(HttpStatusCode.Redirect, (await ResetAsync(browser, code, email, NewPassword)).StatusCode);

        var reused = await ResetAsync(browser, code, email, "EncoreUnAutre789!");
        var garbled = await ResetAsync(browser, "pas-un-code", email, "EncoreUnAutre789!");
        var otherEmail = await ResetAsync(browser, code, "inconnu@test.local", "EncoreUnAutre789!");
        var noCode = await browser.GetAsync(Reset);

        foreach (var response in new[] { reused, garbled, otherEmail })
        {
            Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
            Assert.Contains("st-status--error", await response.Content.ReadAsStringAsync());
        }
        Assert.Equal(HttpStatusCode.BadRequest, noCode.StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await LogInAsync(Browser(app), email, NewPassword)).StatusCode);
    }

    [Fact]
    public async Task Courriel_inconnu_ou_compte_suspendu_meme_reponse_et_aucun_courriel()
    {
        var (app, mail) = App();
        var suspended = await CreateUserAsync(app, AccountStatus.Suspended);
        using var browser = Browser(app);

        var unknown = await RequestLinkAsync(browser, $"inconnu-{Guid.NewGuid():N}@test.local");
        var blocked = await RequestLinkAsync(browser, suspended);
        Assert.Equal("/Identity/Account/ForgotPasswordConfirmation", unknown.Headers.Location?.OriginalString);
        Assert.Equal("/Identity/Account/ForgotPasswordConfirmation", blocked.Headers.Location?.OriginalString);

        // Le service, appelé directement, n'envoie rien non plus (l'envoi en arrière-plan ne fait que l'appeler)
        using (var scope = app.Services.CreateScope())
        {
            var mailer = scope.ServiceProvider.GetRequiredService<IPasswordResetMailer>();
            await mailer.SendAsync("inconnu@test.local", PublicBaseUrl, "fr");
            await mailer.SendAsync(suspended, PublicBaseUrl, "fr");
        }
        Assert.Null(await mail.NextOrNullAsync(TimeSpan.FromMilliseconds(500)));
    }

    [Fact]
    public async Task Lien_ne_part_jamais_de_l_en_tete_Host_de_la_requete()
    {
        var (app, mail) = App();
        var email = await CreateUserAsync(app);
        using var browser = Browser(app);
        var page = await browser.GetStringAsync(Forgot);
        using var request = new HttpRequestMessage(HttpMethod.Post, Forgot)
        {
            Content = Form(page, new() { ["Input.Email"] = email })
        };
        request.Headers.Host = "attaquant.example";

        await browser.SendAsync(request);

        var body = (await mail.NextAsync()).TextBody;
        Assert.DoesNotContain("attaquant.example", body);
        Assert.Contains($"{PublicBaseUrl}{Reset}?code=", body);
    }

    [Fact]
    public async Task Trop_de_demandes_depuis_la_meme_connexion_ramene_au_formulaire_avec_un_message()
    {
        var (app, _) = App(maxRequests: 2);
        using var browser = Browser(app);

        Assert.Equal(HttpStatusCode.Redirect, (await RequestLinkAsync(browser, "a@test.local")).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await RequestLinkAsync(browser, "b@test.local")).StatusCode);
        var limited = await RequestLinkAsync(browser, "c@test.local");

        Assert.Equal(HttpStatusCode.SeeOther, limited.StatusCode);
        Assert.Equal($"{Forgot}?limited=true", limited.Headers.Location?.OriginalString);
        var page = await browser.GetAsync(limited.Headers.Location!.OriginalString);
        Assert.Equal(HttpStatusCode.TooManyRequests, page.StatusCode);
        Assert.Contains("role=\"alert\"", await page.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Limite_atteinte_depuis_React_garde_le_retour_React()
    {
        var (app, _) = App(maxRequests: 1, publicBaseUrl: LocalBackend);
        using var browser = Browser(app);

        Assert.Equal(HttpStatusCode.Redirect, (await RequestLinkFromAsync(browser, "?ReturnUrl=%2Fapp%2Freports", "a@test.local", ReactOrigin)).StatusCode);
        var limited = await RequestLinkFromAsync(browser, "?ReturnUrl=%2Fapp%2Freports", "b@test.local", ReactOrigin);

        Assert.Equal(HttpStatusCode.SeeOther, limited.StatusCode);
        Assert.Equal($"{Forgot}?limited=true&returnUrl=%2Fapp%2Freports", limited.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task Connexion_propose_le_lien_mot_de_passe_oublie()
    {
        var (app, _) = App();
        var login = await Browser(app).GetStringAsync("/Identity/Account/Login");
        Assert.Contains($"href=\"{Forgot}\"", login);
    }

    // ---------- Outils ----------

    private (WebApplicationFactory<Program> App, RecordingEmailSender Mail) App(
        int maxRequests = 50, string publicBaseUrl = PublicBaseUrl, bool publicAddressServesReact = false)
    {
        var mail = new RecordingEmailSender();
        var app = factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("PasswordReset:PublicBaseUrl", publicBaseUrl);
            // Comme en déploiement quand l'image sert React : l'adresse publique est une origine React
            if (publicAddressServesReact) builder.UseSetting("IdentityServer:ReactOrigins:2", publicBaseUrl);
            builder.UseSetting("PasswordReset:MaxRequestsPerWindow", maxRequests.ToString());
            builder.ConfigureTestServices(services => services.AddSingleton<IEmailSender>(mail));
        });
        return (app, mail);
    }

    private static HttpClient Browser(WebApplicationFactory<Program> app) =>
        app.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    private static async Task<string> CreateUserAsync(WebApplicationFactory<Program> app, AccountStatus status = AccountStatus.Active)
    {
        var email = $"oubli-{Guid.NewGuid():N}@test.local";
        using var scope = app.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var user = new AppUser { UserName = email, Email = email, Timezone = "UTC", TargetSleepHours = 8,
            Goal = "Test", DateOfBirth = new DateOnly(2000, 1, 1), Status = status };
        Assert.True((await users.CreateAsync(user, OldPassword)).Succeeded);
        return email;
    }

    private static async Task<HttpResponseMessage> RequestLinkAsync(HttpClient client, string email)
    {
        var page = await client.GetStringAsync(Forgot);
        return await client.PostAsync(Forgot, Form(page, new() { ["Input.Email"] = email }));
    }

    private static async Task<HttpResponseMessage> RequestLinkFromAsync(HttpClient client, string query, string email, string origin)
    {
        var page = await client.GetStringAsync(Forgot + query);
        using var request = new HttpRequestMessage(HttpMethod.Post, Forgot + query)
        {
            Content = Form(page, new() { ["Input.Email"] = email })
        };
        request.Headers.Add("Origin", origin);
        return await client.SendAsync(request);
    }

    private static async Task<HttpResponseMessage> ResetAsync(HttpClient client, string code, string email, string password)
    {
        var page = await client.GetStringAsync($"{Reset}?code={code}");
        return await client.PostAsync(Reset, Form(page, new()
        {
            ["Input.Code"] = code, ["Input.Email"] = email, ["Input.Password"] = password, ["Input.ConfirmPassword"] = password
        }));
    }

    private static async Task<HttpResponseMessage> LogInAsync(HttpClient client, string email, string password)
    {
        var page = await client.GetStringAsync("/Identity/Account/Login");
        return await client.PostAsync("/Identity/Account/Login", Form(page, new()
        {
            ["Input.Email"] = email, ["Input.Password"] = password
        }));
    }

    private static string CodeOf(string link) => link[(link.IndexOf("?code=", StringComparison.Ordinal) + "?code=".Length)..];

    private static FormUrlEncodedContent Form(string page, Dictionary<string, string> fields)
    {
        fields["__RequestVerificationToken"] = AntiforgeryToken().Match(page).Groups[1].Value;
        return new FormUrlEncodedContent(fields);
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"")]
    private static partial Regex AntiforgeryToken();

    [GeneratedRegex(@"https?://\S+/Identity/Account/ResetPassword\?code=[A-Za-z0-9_-]+")]
    private static partial Regex ResetLink();

    /// <summary>Expéditeur de test : garde les courriels au lieu de les envoyer.</summary>
    private sealed class RecordingEmailSender : IEmailSender
    {
        private readonly Channel<EmailMessage> _messages = Channel.CreateUnbounded<EmailMessage>();

        public bool IsEnabled => true;

        public Task<EmailSendStatus> SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
        {
            _messages.Writer.TryWrite(message);
            return Task.FromResult(EmailSendStatus.Sent);
        }

        public async Task<EmailMessage> NextAsync() =>
            await NextOrNullAsync(TimeSpan.FromSeconds(10)) ?? throw new TimeoutException("Aucun courriel reçu.");

        public async Task<EmailMessage?> NextOrNullAsync(TimeSpan timeout)
        {
            using var cancel = new CancellationTokenSource(timeout);
            try { return await _messages.Reader.ReadAsync(cancel.Token); }
            catch (OperationCanceledException) { return null; }
        }
    }
}
