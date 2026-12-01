using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using sleeptracker.Models;
using sleeptracker.Tests.Api;

namespace sleeptracker.Tests.Support;

internal static class TestAccounts
{
    public const string Password = "CompteTest123!";
    public static async Task<AppUser> CreateAsync(ApiFactory factory, params string[] names)
    {
        _ = factory.Server;
        using var scope = factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var email = $"test-{Guid.NewGuid():N}@example.test";
        var user = new AppUser { UserName=email, Email=email, Timezone="America/Toronto", DateOfBirth=new(2000,1,1), TargetSleepHours=8, Goal="Test", CreatedAt=DateTime.UtcNow };
        Assert.True((await users.CreateAsync(user,Password)).Succeeded);
        foreach(var name in names)
        {
            if(!await roles.RoleExistsAsync(name)) Assert.True((await roles.CreateAsync(new(name))).Succeeded);
            Assert.True((await users.AddToRoleAsync(user,name)).Succeeded);
        }
        return user;
    }
    public static string Token(string html) => Regex.Match(html,"name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value;
    public static async Task<HttpClient> LoginAsync(ApiFactory factory, AppUser user, string? returnUrl=null)
    {
        var client=factory.CreateClient(new WebApplicationFactoryClientOptions {AllowAutoRedirect=false});
        var token=Token(await client.GetStringAsync("/Identity/Account/Login"));
        var response=await client.PostAsync("/Identity/Account/Login"+(returnUrl is null ? "" : "?returnUrl="+Uri.EscapeDataString(returnUrl)),new FormUrlEncodedContent(new Dictionary<string,string> {
            ["Input.Email"]=user.Email!,["Input.Password"]=Password,["__RequestVerificationToken"]=token }));
        Assert.Equal(System.Net.HttpStatusCode.Redirect,response.StatusCode);
        return client;
    }
}
