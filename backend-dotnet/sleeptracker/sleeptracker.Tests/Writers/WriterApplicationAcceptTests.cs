// Accepter une candidature passe par une page de confirmation (issue #64) ; après la décision, l'administrateur lit un
// texte qui parle du CV du candidat, et la confirmation n'est plus proposée.
using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using sleeptracker.Models;
using sleeptracker.Services.Writers;
using sleeptracker.Tests.Api;

namespace sleeptracker.Tests.Writers;

public sealed partial class WriterApplicationAcceptTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Accepter_demande_une_confirmation_puis_n_est_plus_propose()
    {
        var (applicantId, _) = await UserAsync("User");
        var (_, admin) = await UserAsync("AdminUtilisateur", signIn: true);
        int id;
        using (var scope = factory.Services.CreateScope())
        {
            var service = scope.ServiceProvider.GetRequiredService<IWriterApplicationService>();
            using var cv = new MemoryStream(WriterApplicationServiceTests.Pdf());
            await service.SubmitAsync(applicantId, "Motivation confirmation", "cv.pdf", cv);
            id = (await service.GetMineAsync(applicantId))!.Id;
        }

        var details = await admin!.GetStringAsync($"/Admin/WriterApplications/{id}");
        Assert.DoesNotContain("name=\"accepted\" value=\"true\"", details);
        Assert.Contains($"href=\"/Admin/WriterApplications/{id}/accept?returnUrl=%2FAdmin%2FWriterApplications\"", details);

        var confirm = await admin.GetAsync($"/Admin/WriterApplications/{id}/accept");
        var page = await confirm.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, confirm.StatusCode);
        Assert.Contains("name=\"accepted\" value=\"true\"", page);

        var decided = await admin.PostAsync($"/Admin/WriterApplications/{id}/decision", new FormUrlEncodedContent(
            new Dictionary<string, string> { ["accepted"] = "true", ["__RequestVerificationToken"] = Token(page) }));
        Assert.Equal(HttpStatusCode.Redirect, decided.StatusCode);

        var again = await admin.GetAsync($"/Admin/WriterApplications/{id}/accept");
        Assert.Equal(HttpStatusCode.Redirect, again.StatusCode);
        // Razor encode les lettres accentuées (é → &#xE9;) : on cherche un passage sans accent
        Assert.Contains("le CV du candidat a ", await admin.GetStringAsync($"/Admin/WriterApplications/{id}"));
    }

    [Fact]
    public async Task Confirmation_reservee_aux_examinateurs()
    {
        var (_, user) = await UserAsync("AdminArticle", signIn: true);

        var response = await user!.GetAsync("/Admin/WriterApplications/1/accept");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/Identity/Account/AccessDenied", response.Headers.Location?.OriginalString);
    }

    private async Task<(string Id, HttpClient? Client)> UserAsync(string role, bool signIn = false)
    {
        _ = factory.Server;
        var email = $"{Guid.NewGuid():N}@accept.test";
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
        if (!signIn) return (id, null);
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("fr");
        var page = await client.GetStringAsync("/Identity/Account/Login");
        var login = await client.PostAsync("/Identity/Account/Login", new FormUrlEncodedContent(new Dictionary<string, string>
            { ["Input.Email"] = email, ["Input.Password"] = "MotDePasse123!", ["__RequestVerificationToken"] = Token(page) }));
        Assert.Equal(HttpStatusCode.Redirect, login.StatusCode);
        return (id, client);
    }

    private static string Token(string page) => AntiforgeryToken().Match(page).Groups[1].Value;

    [GeneratedRegex("name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"")]
    private static partial Regex AntiforgeryToken();
}
