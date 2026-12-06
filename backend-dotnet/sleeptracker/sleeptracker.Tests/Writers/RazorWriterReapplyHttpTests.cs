using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using sleeptracker.Enums;
using sleeptracker.Models;
using sleeptracker.Tests.Api;
namespace sleeptracker.Tests.Writers;

/// <summary>Page membre et fiche admin après un refus (#65), en FR / EN / ES.</summary>
public sealed class RazorWriterReapplyHttpTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static string Token(string html) => Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value;

    private async Task<(HttpClient Client, string Id)> Login(string role, string culture)
    {
        _ = factory.Server;
        var email = $"{Guid.NewGuid():N}@reapply.test";
        string id;
        using (var scope = factory.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
            if (!await roles.RoleExistsAsync(role)) Assert.True((await roles.CreateAsync(new(role))).Succeeded);
            var user = new AppUser { UserName = email, Email = email, DateOfBirth = new(2000, 1, 1), Timezone = "UTC", TargetSleepHours = 8, Goal = "Test" };
            Assert.True((await users.CreateAsync(user, "MotDePasse123!")).Succeeded);
            Assert.True((await users.AddToRoleAsync(user, role)).Succeeded);
            id = user.Id;
        }
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd(culture);
        var page = await client.GetStringAsync("/Identity/Account/Login");
        var login = await client.PostAsync("/Identity/Account/Login", new FormUrlEncodedContent(new Dictionary<string, string>
            { ["Input.Email"] = email, ["Input.Password"] = "MotDePasse123!", ["__RequestVerificationToken"] = Token(page) }));
        Assert.Equal(HttpStatusCode.Redirect, login.StatusCode);
        return (client, id);
    }

    private async Task<List<int>> Rejected(string userId, params int[] daysAgo)
    {
        using var db = factory.NewDb();
        var list = daysAgo.Select(d => new WriterApplication { UserId = userId, Motivation = "Motivation", Status = WriterApplicationStatus.Rejected,
            SubmittedAt = DateTime.UtcNow.AddDays(-d - 1), DecidedAt = DateTime.UtcNow.AddDays(-d), RejectionReason = "Motif du refus" }).ToList();
        db.WriterApplications.AddRange(list); await db.SaveChangesAsync();
        return list.Select(a => a.Id).ToList();
    }

    [Theory]
    [InlineData("fr", "Vous pourrez déposer une nouvelle candidature à partir du", "Candidatures restantes pour ce compte : 4.")]
    [InlineData("en", "You can submit a new application from", "Applications remaining for this account: 4.")]
    [InlineData("es", "Podrá enviar una nueva solicitud a partir del", "Solicitudes restantes para esta cuenta: 4.")]
    public async Task Apres_un_refus_la_page_donne_la_date_puis_le_formulaire(string culture, string waitText, string remainingText)
    {
        var (client, id) = await Login("User", culture);
        await Rejected(id, 1);
        var html = WebUtility.HtmlDecode(await client.GetStringAsync("/WriterApplications"));
        Assert.Contains("Motif du refus", html);
        Assert.Contains(waitText, html);
        Assert.DoesNotContain("enctype=\"multipart/form-data\"", html);

        // Délai écoulé : le formulaire revient, avec le nombre de candidatures restantes
        var (client2, id2) = await Login("User", culture);
        await Rejected(id2, 20);
        html = WebUtility.HtmlDecode(await client2.GetStringAsync("/WriterApplications"));
        Assert.Contains("enctype=\"multipart/form-data\"", html);
        Assert.Contains(remainingText, html);
    }

    [Theory]
    [InlineData("fr", "La limite pour ce compte est de 5")]
    [InlineData("en", "The limit for this account is 5")]
    [InlineData("es", "El límite para esta cuenta es 5")]
    public async Task Limite_atteinte_sans_formulaire(string culture, string text)
    {
        var (client, id) = await Login("User", culture);
        await Rejected(id, 200, 150, 100, 60, 30);
        var html = WebUtility.HtmlDecode(await client.GetStringAsync("/WriterApplications"));
        Assert.Contains(text, html);
        Assert.DoesNotContain("enctype=\"multipart/form-data\"", html);
    }

    [Fact]
    public async Task La_fiche_admin_indique_le_rang_de_la_candidature()
    {
        var (_, applicant) = await Login("User", "fr");
        var ids = await Rejected(applicant, 30, 10);
        var (admin, _) = await Login("AdminUtilisateur", "fr");
        var html = WebUtility.HtmlDecode(await admin.GetStringAsync($"/Admin/WriterApplications/{ids[1]}"));
        Assert.Contains("Candidature n° 2 de ce compte", html);
    }

    [Theory]
    [InlineData("WriterApplications:ReapplyDelayDays", "-1")]
    [InlineData("WriterApplications:ReapplyDelayDays", "366")]
    [InlineData("WriterApplications:MaxApplications", "0")]
    [InlineData("WriterApplications:MaxApplications", "21")]
    public void Configuration_invalide_bloque_le_demarrage(string key, string value)
    {
        using var invalid = factory.WithWebHostBuilder(b => b.UseSetting(key, value));
        Assert.Throws<OptionsValidationException>(() => invalid.Server);
    }
}
