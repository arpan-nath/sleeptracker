// Hôte de test de l'app complète (WebApplicationFactory) : SQLite (fichier temporaire) à la place de SQL Server, environnement
// « Testing » (pas de seed), clés de signature des jetons dans un dossier temporaire, et un schéma d'authentification
// de test. Avec l'en-tête X-Test-User, une requête /api est authentifiée pour cet utilisateur (portée « sleeptrack.api ») ;
// sans lui, ce sont les vrais mécanismes qui répondent : jeton d'accès sur /api, cookie Identity sur les pages Razor.
using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using sleeptracker.Data;
using sleeptracker.Models;
using sleeptracker.Services.Identity;
using sleeptracker.Tests.Scoring;

namespace sleeptracker.Tests.Api;

public sealed class ApiFactory : WebApplicationFactory<Program>
{
    public const string UserHeader = "X-Test-User";
    public const string UserA = "api-user-a";
    public const string UserB = "api-user-b";

    public const string McpSecret = "secret-mcp-de-test";
    /// <summary>Secret synthétique des signatures de webhook Stripe de test ; aucun compte Stripe associé.</summary>
    public const string StripeWebhookSecret = "whsec_signature_locale_integration";

    private const string TestScheme = "Test";

    // Base SQLite fichier, une connexion par DbContext : requêtes, travail en arrière-plan (rapports) et test
    // accèdent à la base en parallèle. Une seule connexion en mémoire partagée entre fils n'est pas sûre
    // (« database is locked », « unable to delete/modify user-function due to active statements »).
    private readonly string _dbDirectory = Path.Combine(Path.GetTempPath(), "sleeptracker-tests-db", Guid.NewGuid().ToString("N"));
    private readonly string _connectionString;
    private readonly string _keyPath = Path.Combine(Path.GetTempPath(), "sleeptracker-tests-keys", Guid.NewGuid().ToString("N"));
    private readonly string _reportPath = Path.Combine(Path.GetTempPath(), "sleeptracker-tests-reports", Guid.NewGuid().ToString("N"));

    public ApiFactory()
    {
        Directory.CreateDirectory(_dbDirectory);
        _connectionString = new SqliteConnectionStringBuilder { DataSource = Path.Combine(_dbDirectory, "tests.db"), Pooling = false }.ToString();
        using var db = NewDb();
        db.Database.EnsureCreated();
        // WAL : les lectures ne bloquent pas l'écriture du travail en arrière-plan ; le délai d'attente
        // de Microsoft.Data.Sqlite (30 s) absorbe les écritures concurrentes.
        db.Database.ExecuteSqlRaw("PRAGMA journal_mode=WAL;");
        var userRole = new IdentityRole("User") { NormalizedName = "USER" };
        db.Roles.Add(userRole);
        foreach (var id in new[] { UserA, UserB })
        {
            db.Users.Add(new AppUser
            {
                Id = id, UserName = $"{id}@test", NormalizedUserName = $"{id}@TEST".ToUpperInvariant(),
                Email = $"{id}@test", NormalizedEmail = $"{id}@TEST".ToUpperInvariant(),
                Timezone = "America/Toronto", TargetSleepHours = 8, Goal = "Test", DateOfBirth = new DateOnly(2000, 1, 1)
            });
            db.UserRoles.Add(new IdentityUserRole<string> { UserId = id, RoleId = userRole.Id });
        }
        db.SaveChanges();
    }

    public ApplicationDbContext NewDb() =>
        new SqliteApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(_connectionString).Options);

    /// <summary>Client authentifié pour <paramref name="userId"/>, ou anonyme si null.</summary>
    public HttpClient ClientFor(string? userId, string culture = "fr")
    {
        var client = CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        if (userId is not null)
            client.DefaultRequestHeaders.Add(UserHeader, userId);
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd(culture);
        return client;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        // Program.cs exige une chaîne de connexion ; le DbContext SQL Server est remplacé plus bas.
        builder.UseSetting("ConnectionStrings:DefaultConnection", "Server=remplace-par-sqlite");
        builder.UseSetting("IdentityServer:KeyPath", _keyPath);
        builder.UseSetting("IdentityServer:McpClientSecret", McpSecret);
        builder.UseSetting("Stripe:WebhookSecret", StripeWebhookSecret);
        // PDF des rapports dans un dossier temporaire, jamais dans le dossier de l'app
        builder.UseSetting("Reports:StorageDirectory", _reportPath);
        builder.ConfigureTestServices(services =>
        {
            foreach (var descriptor in services.Where(d =>
                         d.ServiceType == typeof(DbContextOptions<ApplicationDbContext>)
                         || d.ServiceType == typeof(ApplicationDbContext)
                         || d.ServiceType == typeof(IDbContextOptionsConfiguration<ApplicationDbContext>)).ToList())
                services.Remove(descriptor);
            services.AddScoped<ApplicationDbContext>(_ => NewDb());

            // X-Test-User : utilisateur de test sur /api ; sinon la validation réelle des jetons
            services.AddAuthentication().AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(TestScheme, _ => { });
            services.PostConfigure<PolicySchemeOptions>(ApiAuth.Scheme, o => o.ForwardDefaultSelector = ctx =>
                ctx.Request.Headers.ContainsKey(UserHeader) ? TestScheme : null);
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (!disposing) return;
        foreach (var path in new[] { _keyPath, _reportPath, _dbDirectory })
            try { Directory.Delete(path, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    private sealed class TestAuthHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (!Request.Headers.TryGetValue(UserHeader, out var userId) || string.IsNullOrEmpty(userId))
                return Task.FromResult(AuthenticateResult.NoResult());

            var identity = new ClaimsIdentity(
                [new Claim(ClaimTypes.NameIdentifier, userId!), new Claim("scope", ApiAuth.ApiScope)], Scheme.Name);
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name)));
        }
    }
}
