using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using sleeptracker.Data.Seed;
using sleeptracker.Models;
using sleeptracker.Tests.Api;

namespace sleeptracker.Tests.Admin;

public sealed class DemoAdministratorTests
{
    private sealed class EnvironmentStub(string name) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = name;
        public string ApplicationName { get; set; } = "Tests";
        public string ContentRootPath { get; set; } = "";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private static ServiceProvider Services(string environment, string? password, UserManager<AppUser>? users = null)
    {
        var services = new ServiceCollection();
        services.AddSingleton<IHostEnvironment>(new EnvironmentStub(environment));
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string,string?> { ["Seed:AdminPassword"] = password }).Build());
        if (users is not null) services.AddSingleton(users);
        return services.BuildServiceProvider();
    }

    [Theory]
    [InlineData("Production", "MotDePasse123!")]
    [InlineData("Staging", "MotDePasse123!")]
    [InlineData("Development", null)]
    public async Task Hors_developpement_ou_sans_secret_aucun_acces_aux_comptes(string environment, string? password)
    {
        using var services = Services(environment, password);
        await DemoAdministrator.SeedAsync(services);
    }

    [Fact]
    public async Task Creation_admin_repetable_sans_changer_le_mot_de_passe()
    {
        using var factory = new ApiFactory();
        _ = factory.Server;
        using var scope = factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        if (!await roles.RoleExistsAsync("SuperAdmin"))
            Assert.True((await roles.CreateAsync(new("SuperAdmin"))).Succeeded);
        using (var services = Services("Development", "MotDePasse123!", users))
        {
            await DemoAdministrator.SeedAsync(services);
            await DemoAdministrator.SeedAsync(services);
        }
        var admin = await users.FindByEmailAsync(DemoAdministrator.Email);
        Assert.NotNull(admin);
        Assert.True(await users.IsInRoleAsync(admin, "SuperAdmin"));
        Assert.True(await users.CheckPasswordAsync(admin, "MotDePasse123!"));
    }

    [Fact]
    public async Task Compte_existant_jamais_promu()
    {
        using var factory = new ApiFactory();
        _ = factory.Server;
        using var scope = factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var user = new AppUser { Email = DemoAdministrator.Email, UserName = DemoAdministrator.Email,
            DateOfBirth = new(2000,1,1), Timezone = "America/Toronto", Goal = "Test", TargetSleepHours = 8 };
        Assert.True((await users.CreateAsync(user, "MotDePasse123!")).Succeeded);
        using var services = Services("Development", "AutreMotDePasse123!", users);
        await DemoAdministrator.SeedAsync(services);
        Assert.Empty(await users.GetRolesAsync(user));
        Assert.True(await users.CheckPasswordAsync(user, "MotDePasse123!"));
    }
}
