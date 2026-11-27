// Hôte de test de l'app complète (WebApplicationFactory) : SQLite en mémoire à la place de SQL Server, environnement
// « Testing » (pas de seed), et un schéma d'authentification de test. Avec l'en-tête X-Test-User, la requête est
// authentifiée pour cet utilisateur ; sans lui, c'est le vrai cookie Identity qui répond (401 sur /api).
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
using sleeptracker.Tests.Scoring;

namespace sleeptracker.Tests.Api;

public sealed class ApiFactory : WebApplicationFactory<Program>
{
    public const string UserHeader = "X-Test-User";
    public const string UserA = "api-user-a";
    public const string UserB = "api-user-b";

    private const string TestScheme = "Test";
    private const string SelectScheme = "TestOrCookie";

    private readonly SqliteConnection _connection = new("DataSource=:memory:");

    public ApiFactory()
    {
        _connection.Open();
        using var db = NewDb();
        db.Database.EnsureCreated();
        foreach (var id in new[] { UserA, UserB })
        {
            db.Users.Add(new AppUser
            {
                Id = id, UserName = $"{id}@test", NormalizedUserName = $"{id}@TEST".ToUpperInvariant(),
                Email = $"{id}@test", NormalizedEmail = $"{id}@TEST".ToUpperInvariant(),
                Timezone = "America/Toronto", TargetSleepHours = 8, Goal = "Test", DateOfBirth = new DateOnly(2000, 1, 1)
            });
        }
        db.SaveChanges();
    }

    public ApplicationDbContext NewDb() =>
        new SqliteApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(_connection).Options);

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
        builder.ConfigureTestServices(services =>
        {
            foreach (var descriptor in services.Where(d =>
                         d.ServiceType == typeof(DbContextOptions<ApplicationDbContext>)
                         || d.ServiceType == typeof(ApplicationDbContext)
                         || d.ServiceType == typeof(IDbContextOptionsConfiguration<ApplicationDbContext>)).ToList())
                services.Remove(descriptor);
            services.AddScoped<ApplicationDbContext>(_ => NewDb());

            services.AddAuthentication(o =>
                {
                    o.DefaultScheme = SelectScheme;
                    o.DefaultAuthenticateScheme = SelectScheme;
                    o.DefaultChallengeScheme = SelectScheme;
                    o.DefaultForbidScheme = SelectScheme;
                })
                .AddPolicyScheme(SelectScheme, SelectScheme, o => o.ForwardDefaultSelector = ctx =>
                    ctx.Request.Headers.ContainsKey(UserHeader) ? TestScheme : IdentityConstants.ApplicationScheme)
                .AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(TestScheme, _ => { });
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing) _connection.Dispose();
    }

    private sealed class TestAuthHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (!Request.Headers.TryGetValue(UserHeader, out var userId) || string.IsNullOrEmpty(userId))
                return Task.FromResult(AuthenticateResult.NoResult());

            var identity = new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, userId!)], Scheme.Name);
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name)));
        }
    }
}
