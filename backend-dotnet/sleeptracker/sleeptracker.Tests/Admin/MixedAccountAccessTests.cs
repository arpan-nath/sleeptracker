using System.Net;
using Microsoft.Extensions.DependencyInjection;
using sleeptracker.Services.Account;
using sleeptracker.DTOs.Account;
using sleeptracker.Services;
using sleeptracker.Tests.Api;
using sleeptracker.Tests.Support;

namespace sleeptracker.Tests.Admin;

public sealed class MixedAccountAccessTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    public static IEnumerable<object[]> Roles => AdminAccess.Roles.SelectMany(a=>new[]{"User","Redacteur"}.Select(u=>new object[]{a,u}));
    [Theory, MemberData(nameof(Roles))]
    public async Task Compte_mixte_garde_les_deux_espaces_sans_elargir_ses_droits(string admin,string member)
    {
        var user=await TestAccounts.CreateAsync(factory,admin,member);
        using var client=await TestAccounts.LoginAsync(factory,user,"/Dashboard");
        var dashboard=await client.GetStringAsync("/Dashboard");
        Assert.Contains("href=\"/Admin\"",dashboard);
        var administration=await client.GetStringAsync("/Admin");
        Assert.Contains("href=\"/Dashboard\"",administration);
        Assert.DoesNotContain("href=\"/Tracking\"",administration);
        Assert.Equal(HttpStatusCode.OK,(await client.GetAsync("/Tracking")).StatusCode);
        // Profil : écran React (issue #86), atteint depuis l'ancienne adresse
        var manage=await client.GetAsync("/Identity/Account/Manage");
        Assert.Equal(HttpStatusCode.Redirect,manage.StatusCode);
        Assert.EndsWith("/app/profile",manage.Headers.Location!.ToString());
        using (var scope = factory.Services.CreateScope())
            Assert.Equal(AccountDeletionStatus.AdministrativeAccount, await scope.ServiceProvider.GetRequiredService<IAccountService>().DeleteAsync(user.Id));
        using var api=factory.ClientFor(user.Id);
        Assert.Equal(HttpStatusCode.OK,(await api.GetAsync("/api/account/profile")).StatusCode);
        Assert.Equal(HttpStatusCode.OK,(await api.GetAsync("/api/dashboard")).StatusCode);
        Assert.Equal(HttpStatusCode.OK,(await api.PostAsync("/hubs/score/negotiate?negotiateVersion=1",null)).StatusCode);
        if(admin=="AdminArticle")
            Assert.Contains("AccessDenied",(await client.GetAsync("/Admin/Users")).Headers.Location!.ToString());
        if(member=="Redacteur") Assert.Equal(HttpStatusCode.OK,(await client.GetAsync("/Writer/Articles")).StatusCode);
    }
}
