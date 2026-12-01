using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using sleeptracker.Data;
using sleeptracker.DTOs.Admin;
using sleeptracker.Services;
using sleeptracker.Tests.Api;
using sleeptracker.Tests.Support;

namespace sleeptracker.Tests.Admin;

public sealed class AdminAccountCreationTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static AdminAccountCreationCommand Command(params string[] roles) => new(
        new($"created-{Guid.NewGuid():N}@example.test","InitialTest123!","InitialTest123!",new(2000,1,1),"America/Toronto",8,"Objectif de test",false),roles);

    [Theory]
    [InlineData("AdminUtilisateur", "User", true)]
    [InlineData("AdminUtilisateur", "SuperAdmin", false)]
    [InlineData("AdminUtilisateur", "Redacteur", false)]
    [InlineData("GestionnaireAdministrateur", "User", false)]
    [InlineData("AdminArticle", "User", false)]
    [InlineData("User", "User", false)]
    [InlineData("SuperAdmin", "SuperAdmin", true)]
    [InlineData("SuperAdmin", "AdminArticle", true)]
    [InlineData("SuperAdmin", "Redacteur", true)]
    public async Task Creation_verifie_les_roles_en_base_et_ecrit_credit_et_audit(string actorRole,string targetRole,bool allowed)
    {
        var actor=await TestAccounts.CreateAsync(factory,actorRole);
        using var scope=factory.Services.CreateScope();
        var service=scope.ServiceProvider.GetRequiredService<IAdminAccountCreationService>();
        var db=scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var cmd=Command(targetRole);
        var result=await service.CreateAsync(actor.Id,cmd);
        Assert.Equal(!allowed,result.Forbidden);
        if(!allowed) {Assert.False(await db.Users.AnyAsync(u=>u.Email==cmd.Account.Email));return;}
        Assert.NotNull(result.UserId);Assert.Empty(result.Errors);
        var user=await db.Users.SingleAsync(u=>u.Id==result.UserId);
        Assert.NotEqual(cmd.Account.Password,user.PasswordHash);
        Assert.Single(await db.AuditLogs.Where(a=>a.AffectedUserId==user.Id && a.PerformedByUserId==actor.Id).ToListAsync());
        var credits=await db.CreditTransactions.Where(t=>t.UserId==user.Id).ToListAsync();
        if(targetRole is "User" or "Redacteur") Assert.Equal(10,Assert.Single(credits).Balance);else Assert.Empty(credits);
    }

    [Fact]
    public async Task Role_injecte_et_mot_de_passe_invalide_ne_laissent_aucun_compte_partiel()
    {
        var actor=await TestAccounts.CreateAsync(factory,"AdminUtilisateur");
        using var scope=factory.Services.CreateScope();
        var service=scope.ServiceProvider.GetRequiredService<IAdminAccountCreationService>();
        var db=scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var forged=Command("User","SuperAdmin");
        Assert.True((await service.CreateAsync(actor.Id,forged)).Forbidden);
        Assert.False(await db.Users.AnyAsync(u=>u.Email==forged.Account.Email));
        var invalid=Command("User");invalid=invalid with {Account=invalid.Account with {Password="123",ConfirmPassword="123"}};
        Assert.NotEmpty((await service.CreateAsync(actor.Id,invalid)).Errors);
        Assert.False(await db.Users.AnyAsync(u=>u.Email==invalid.Account.Email));
    }

    [Fact]
    public async Task Formulaire_refuse_les_roles_admin_injectes_et_ne_change_pas_la_session()
    {
        var actor=await TestAccounts.CreateAsync(factory,"AdminUtilisateur");
        using var client=await TestAccounts.LoginAsync(factory,actor);
        var page=await client.GetStringAsync("/Admin/Users/new");
        Assert.DoesNotContain("value=\"SuperAdmin\"",page);
        var fields=new Dictionary<string,string> {["Roles"]="SuperAdmin",["__RequestVerificationToken"]=TestAccounts.Token(page)};
        var denied=await client.PostAsync("/Admin/Users/new",new FormUrlEncodedContent(fields));
        Assert.Contains("AccessDenied",denied.Headers.Location!.ToString());
        Assert.Equal(System.Net.HttpStatusCode.OK,(await client.GetAsync("/Admin")).StatusCode);
    }
}
