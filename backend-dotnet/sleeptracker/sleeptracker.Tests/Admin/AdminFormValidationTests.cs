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
    [InlineData("fr", "Saisissez le titre de l’article.", "Saisissez le nom du produit.", "Saisissez l’adresse courriel du compte.")]
    [InlineData("en", "Enter an article title.", "Enter the product name.", "Enter the account email address.")]
    [InlineData("es", "Introduce el título del artículo.", "Introduce el nombre del producto.", "Introduce el correo electrónico de la cuenta.")]
    public async Task Champs_vides_affichent_une_erreur_precise_sous_le_champ(string language, string article, string equipment, string account)
    {
        var actor = await TestAccounts.CreateAsync(factory, "SuperAdmin");
        using var client = await TestAccounts.LoginAsync(factory, actor);
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd(language);
        foreach (var (route, field, expected) in new[] {
            ("/Admin/Articles/new", "Form.Title", article),
            ("/Admin/Equipment/new", "Form.Name", equipment),
            ("/Admin/Users/new", "Email", account) })
        {
            var page = await client.GetStringAsync(route);
            var response = await client.PostAsync(route, AdminListContextTests.Fields(page, (field, ""), ("Roles", "AdminArticle")));
            Assert.True(response.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.UnprocessableEntity);
            var body = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
            Assert.Matches("<input[^>]*name=\"" + System.Text.RegularExpressions.Regex.Escape(field) + "\"[^>]*>\\s*<(?:span|p)[^>]*>" + System.Text.RegularExpressions.Regex.Escape(expected), body);
        }
    }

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

    [Theory]
    [InlineData("fr","Utilisez du texte brut, des titres et des listes, sans HTML.","Choisissez le français, l’anglais ou l’espagnol.")]
    [InlineData("en","Use plain text, headings and lists, without HTML.","Choose French, English or Spanish.")]
    [InlineData("es","Usa texto sin formato, títulos y listas, sin HTML.","Elige francés, inglés o español.")]
    public async Task Creation_article_et_compte_refusent_les_valeurs_invalides_dans_la_langue_active(string language,string bodyError,string languageError)
    {
        var actor=await TestAccounts.CreateAsync(factory,"SuperAdmin");
        using var client=await TestAccounts.LoginAsync(factory,actor);
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd(language);
        var title="validation-html-"+Guid.NewGuid().ToString("N");
        var page=await client.GetStringAsync("/Admin/Articles/new");
        var response=await client.PostAsync("/Admin/Articles/new",AdminListContextTests.Fields(page,
            ("Form.Title",title),("Form.TypeId","1"),("Form.Summary","Résumé"),("Form.Body","<b>Texte interdit</b>")));
        Assert.Equal(HttpStatusCode.BadRequest,response.StatusCode);
        Assert.Contains(bodyError,WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync()));
        page=await client.GetStringAsync("/Admin/Users/new");
        var email="validation-lang-"+Guid.NewGuid().ToString("N")+"@example.test";
        response=await client.PostAsync("/Admin/Users/new",AdminListContextTests.Fields(page,
            ("Roles","AdminArticle"),("Email",email),("Password","Valide123!"),("ConfirmPassword","Valide123!"),("PreferredLanguage","de")));
        Assert.Equal(HttpStatusCode.UnprocessableEntity,response.StatusCode);
        Assert.Contains(languageError,WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync()));
        using var scope=factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.False(await db.Articles.AnyAsync(a=>a.Title==title));
        Assert.False(await db.Users.AnyAsync(u=>u.Email==email));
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
