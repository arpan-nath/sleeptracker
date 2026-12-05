using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using sleeptracker.Data;
using sleeptracker.Tests.Api;
using sleeptracker.Tests.Support;

namespace sleeptracker.Tests.Admin;

public sealed class AdminFormValidationTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Theory]
    [InlineData("fr")]
    [InlineData("en")]
    [InlineData("es")]
    public async Task Materiel_refuse_url_avec_identifiants_meme_sans_javascript(string language)
    {
        var actor=await TestAccounts.CreateAsync(factory,"AdminMateriel");
        using var client=await TestAccounts.LoginAsync(factory,actor);
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd(language);
        var page=await client.GetStringAsync("/Admin/Equipment/new");
        var name="validation-"+Guid.NewGuid().ToString("N");
        var response=await client.PostAsync("/Admin/Equipment/new",AdminListContextTests.Fields(page,
            ("Form.Name",name),("Form.Description","Description"),("Form.CategoryId","1"),("Form.DisplayOrder","0"),
            ("Form.AffiliateUrl","https://identifiant:motdepasse@example.com")));
        Assert.Equal(HttpStatusCode.BadRequest,response.StatusCode);
        var html=await response.Content.ReadAsStringAsync();
        Assert.Contains("aria-invalid=\"true\"",html);
        Assert.Contains(name,html);
        using var scope=factory.Services.CreateScope();
        Assert.False(await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Equipment.AnyAsync(e=>e.Name==name));
    }

    [Fact]
    public async Task Compte_refuse_confirmation_incorrecte_et_conserve_erreur_localisee()
    {
        var actor=await TestAccounts.CreateAsync(factory,"SuperAdmin");
        using var client=await TestAccounts.LoginAsync(factory,actor);
        var page=await client.GetStringAsync("/Admin/Users/new");
        var email="validation-"+Guid.NewGuid().ToString("N")+"@example.test";
        var response=await client.PostAsync("/Admin/Users/new",AdminListContextTests.Fields(page,
            ("Roles","AdminArticle"),("Email",email),("Password","Valide123!"),("ConfirmPassword","Autre123!")));
        Assert.Equal(HttpStatusCode.UnprocessableEntity,response.StatusCode);
        var html=await response.Content.ReadAsStringAsync();
        Assert.Contains("id=\"error-ConfirmPassword\"",html);
        using var scope=factory.Services.CreateScope();
        Assert.False(await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Users.AnyAsync(u=>u.Email==email));
    }
}
