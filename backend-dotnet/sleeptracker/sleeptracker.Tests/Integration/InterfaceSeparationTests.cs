// Séparation des deux interfaces (issue #86, étape 8) : Razor fonctionne seul, sans client React ni Vite ; le client
// React ne mène qu'à ses écrans (/app/...), à l'API et aux pages d'authentification partagées ; Vite ne relaie aucune
// page Razor, pour qu'une vue Razor vue à travers le proxy ne passe jamais pour un écran React.
using System.Net;
using System.Reflection;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using sleeptracker.Tests.Api;
using sleeptracker.Tests.Support;

namespace sleeptracker.Tests.Integration;

public sealed partial class InterfaceSeparationTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    /// <summary>Premier segment des adresses servies par les contrôleurs MVC (Razor) : nom du contrôleur et routes.</summary>
    private static readonly string[] RazorSegments = typeof(sleeptracker.SharedResource).Assembly.GetTypes()
        .Where(t => !t.IsAbstract && typeof(Controller).IsAssignableFrom(t))
        .SelectMany(t => t.GetCustomAttributes<RouteAttribute>().Select(r => r.Template)
            .Concat(t.GetMethods().SelectMany(m => m.GetCustomAttributes<Microsoft.AspNetCore.Mvc.Routing.HttpMethodAttribute>())
                .Select(a => a.Template)
                // Seuls les modèles d'action absolus (« / » ou « ~/ ») ouvrent une adresse de premier niveau
                .Where(template => template is not null && (template.StartsWith('/') || template.StartsWith("~/"))))
            .Where(template => template is not null)
            .Select(template => template!.TrimStart('~', '/').Split('/')[0])
            .Append(t.Name[..^"Controller".Length]))
        .Where(segment => segment.Length > 0 && !segment.Contains('{') && !segment.Contains('['))
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .ToArray();

    private static string RepositoryRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
            if (Directory.Exists(Path.Combine(dir.FullName, "frontend-react", "src")))
                return dir.FullName;
        throw new InvalidOperationException("Dossier frontend-react introuvable : lancer les tests depuis une copie complète du dépôt.");
    }

    [Fact]
    public void Les_segments_Razor_sont_bien_detectes()
    {
        foreach (var expected in new[] { "Dashboard", "Tracking", "Reports", "Credits", "Articles", "Equipment", "Admin",
                     "Writer", "WriterApplications", "Home", "Culture" })
            Assert.Contains(expected, RazorSegments, StringComparer.OrdinalIgnoreCase);
    }

    // ---------- Razor sans React ni Vite ----------

    [Theory]
    [InlineData("/")]
    [InlineData("/Home/Privacy")]
    [InlineData("/Articles")]
    [InlineData("/Equipment")]
    [InlineData("/Identity/Account/Login")]
    [InlineData("/Identity/Account/Register")]
    public async Task Pages_Razor_publiques_servies_sans_lien_vers_React(string path)
    {
        // Fabrique par défaut : aucun build React configuré (ReactClient:RootPath absent), aucun Vite
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        using var response = await client.GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        AssertNoReactLink(await response.Content.ReadAsStringAsync(), path);
    }

    [Theory]
    [InlineData("/Dashboard")]
    [InlineData("/Tracking")]
    [InlineData("/Tracking/Habits")]
    [InlineData("/Reports")]
    [InlineData("/Credits")]
    [InlineData("/WriterApplications")]
    [InlineData("/Identity/Account/Manage")]
    [InlineData("/Identity/Account/Manage/PersonalData")]
    public async Task Pages_Razor_de_l_usager_servies_sans_lien_vers_React(string path)
    {
        var user = await TestAccounts.CreateAsync(factory, "User");
        using var client = await TestAccounts.LoginAsync(factory, user);
        using var response = await client.GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        AssertNoReactLink(await response.Content.ReadAsStringAsync(), path);
    }

    [Theory]
    [InlineData("/Admin")]
    [InlineData("/Admin/Users")]
    [InlineData("/Admin/Articles")]
    [InlineData("/Admin/Equipment")]
    [InlineData("/Admin/Audit")]
    [InlineData("/Admin/WriterApplications")]
    [InlineData("/Writer/Articles")]
    [InlineData("/Dashboard")]
    public async Task Pages_Razor_d_un_compte_mixte_redacteur_et_admin_servies_sans_lien_vers_React(string path)
    {
        var user = await TestAccounts.CreateAsync(factory, "Redacteur", "SuperAdmin");
        using var client = await TestAccounts.LoginAsync(factory, user);
        using var response = await client.GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        AssertNoReactLink(await response.Content.ReadAsStringAsync(), path);
    }

    private static void AssertNoReactLink(string html, string path)
    {
        Assert.False(ReactLink().IsMatch(html), $"{path} contient un lien vers le client React : {ReactLink().Match(html).Value}");
        Assert.DoesNotContain(":5173", html);
    }

    [GeneratedRegex("(href|action|src)=\"(https?://[^/\"]+)?/app(/|\"|\\?)", RegexOptions.IgnoreCase)]
    private static partial Regex ReactLink();

    // ---------- Vite ne relaie aucune page Razor ----------

    [Fact]
    public void Vite_ne_relaie_que_l_API_le_hub_et_l_authentification()
    {
        var config = File.ReadAllText(Path.Combine(RepositoryRoot(), "frontend-react", "vite.config.ts"));
        var list = Regex.Match(config, @"const relayed = \[(?<items>[^\]]*)\]");
        Assert.True(list.Success, "Liste « relayed » introuvable dans vite.config.ts");
        var relayed = Regex.Matches(list.Groups["items"].Value, "'([^']+)'").Select(m => m.Groups[1].Value.Replace("\\\\", "")).ToArray();

        Assert.Contains("api", relayed);
        Assert.Contains("hubs", relayed);
        Assert.Contains("connect", relayed);
        Assert.Contains("Identity", relayed);
        Assert.Contains("base: '/app/'", config);
        var razor = relayed.Where(r => RazorSegments.Contains(r, StringComparer.OrdinalIgnoreCase)
                                       && !r.Equals("Culture", StringComparison.OrdinalIgnoreCase)).ToArray();
        Assert.True(razor.Length == 0, "Vite relaie des pages Razor : " + string.Join(", ", razor));
    }

    // ---------- Le client React reste sous /app ----------

    [Fact]
    public void Le_client_React_ne_mene_a_aucune_page_Razor()
    {
        var src = Path.Combine(RepositoryRoot(), "frontend-react", "src");
        var forbidden = RazorSegments.Where(s => !s.Equals("Culture", StringComparison.OrdinalIgnoreCase)).ToArray();
        var literal = new Regex("['\"`]/(?<segment>[A-Za-z][A-Za-z0-9]*)(?=[/?'\"`#])");
        var found = new List<string>();
        foreach (var file in Directory.EnumerateFiles(src, "*.*", SearchOption.AllDirectories)
                     .Where(f => f.EndsWith(".ts") || f.EndsWith(".tsx")))
        {
            var lines = File.ReadAllLines(file);
            for (var i = 0; i < lines.Length; i++)
                foreach (Match match in literal.Matches(lines[i]))
                    if (forbidden.Contains(match.Groups["segment"].Value, StringComparer.OrdinalIgnoreCase))
                        found.Add($"{Path.GetRelativePath(src, file)}:{i + 1} {match.Value}");
        }
        Assert.True(found.Count == 0, "Liens React vers des pages Razor :\n" + string.Join("\n", found));
    }

    [Fact]
    public void Les_retours_OpenID_Connect_du_client_React_restent_sous_app()
    {
        var settings = new sleeptracker.Services.Identity.IdentityServerSettings
        {
            ReactOrigins = ["http://localhost:5173", "https://sleeptrack.example/"]
        };
        var react = sleeptracker.Services.Identity.IdentityServerConfig.Clients(settings)
            .Single(c => c.ClientId == sleeptracker.Services.Identity.ApiAuth.ReactClientId);
        Assert.Equal(["http://localhost:5173/app/callback", "https://sleeptrack.example/app/callback"], react.RedirectUris);
        Assert.Equal(["http://localhost:5173/app/", "http://localhost:5173/app/home", "https://sleeptrack.example/app/", "https://sleeptrack.example/app/home"], react.PostLogoutRedirectUris);
    }
}
