using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using sleeptracker.Models;
using sleeptracker.Tests.Api;

namespace sleeptracker.Tests.Articles;

public sealed class AdminArticlesHttpTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static string Token(string html) => Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value;
    private static Dictionary<string,string> Form(string slug) => new()
    {
        ["Form.Title"]="Article de test", ["Form.Slug"]=slug, ["Form.TypeId"]="1", ["Form.Summary"]="Résumé de test",
        ["Form.Body"]="## Un titre\n- Un conseil\n\nUn paragraphe.", ["Form.TagsText"]="repos, Routine, routine"
    };

    private async Task<HttpClient> Login(string role, string culture = "fr")
    {
        _ = factory.Server;
        var email = $"{Guid.NewGuid():N}@articles.test";
        using (var scope = factory.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
            if (!await roles.RoleExistsAsync(role)) Assert.True((await roles.CreateAsync(new(role))).Succeeded);
            var user = new AppUser { UserName=email, Email=email, DateOfBirth=new(2000,1,1), Timezone="UTC",TargetSleepHours=8,Goal="Test" };
            Assert.True((await users.CreateAsync(user,"MotDePasse123!")).Succeeded);
            Assert.True((await users.AddToRoleAsync(user,role)).Succeeded);
        }
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect=false });
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd(culture);
        var page = await client.GetStringAsync("/Identity/Account/Login");
        var login = await client.PostAsync("/Identity/Account/Login",new FormUrlEncodedContent(new Dictionary<string,string>
        { ["Input.Email"]=email, ["Input.Password"]="MotDePasse123!", ["__RequestVerificationToken"]=Token(page) }));
        Assert.Equal(HttpStatusCode.Redirect,login.StatusCode);
        return client;
    }

    private static async Task<HttpResponseMessage> Post(HttpClient client, string url, Dictionary<string,string> data)
    {
        var page = await client.GetStringAsync("/Admin/Articles/new");
        data["__RequestVerificationToken"]=Token(page);
        return await client.PostAsync(url,new FormUrlEncodedContent(data));
    }

    [Fact]
    public async Task Anonyme_redirige_sans_exposer_les_articles()
    {
        using var client=factory.ClientFor(null);
        var response=await client.GetAsync("/Admin/Articles");
        Assert.Equal(HttpStatusCode.Redirect,response.StatusCode);
        Assert.Contains("/Identity/Account/Login",response.Headers.Location!.ToString());
    }

    [Theory]
    [InlineData("SuperAdmin",true)]
    [InlineData("AdminArticle",true)]
    [InlineData("AdminUtilisateur",false)]
    [InlineData("AdminMateriel",false)]
    [InlineData("GestionnaireAdministrateur",false)]
    [InlineData("User",false)]
    public async Task Roles_et_navigation_limites_a_la_gestion_des_articles(string role,bool allowed)
    {
        using var client=await Login(role);
        foreach(var path in new[]{"/Admin/Articles","/Admin/Articles/new","/Admin/Articles/999999/edit","/Admin/Articles/999999/delete"})
        {
            var response=await client.GetAsync(path);
            if(allowed) Assert.Equal(path.Contains("999999")?HttpStatusCode.NotFound:HttpStatusCode.OK,response.StatusCode);
            else { Assert.Equal(HttpStatusCode.Redirect,response.StatusCode);Assert.Contains("AccessDenied",response.Headers.Location!.ToString()); }
        }
        if(role!="User")
        {
            var html=await client.GetStringAsync("/Admin");
            Assert.Equal(allowed,html.Contains("href=\"/Admin/Articles\""));
        }
        foreach(var path in new[]{"/Admin/Articles/new","/Admin/Articles/999999/edit","/Admin/Articles/999999/publish","/Admin/Articles/999999/unpublish","/Admin/Articles/999999/delete"})
        {
            var response=await client.PostAsync(path,new FormUrlEncodedContent(Form("refus")));
            if(allowed) Assert.Equal(HttpStatusCode.BadRequest,response.StatusCode); // antiforgery absent
            else { Assert.Equal(HttpStatusCode.Redirect,response.StatusCode);Assert.Contains("AccessDenied",response.Headers.Location!.ToString()); }
        }
    }

    [Fact]
    public async Task Parcours_complet_brouillon_publication_edition_depublication_suppression()
    {
        using var client=await Login("AdminArticle");
        using var publicClient=factory.ClientFor(null);
        var slug="parcours-"+Guid.NewGuid().ToString("N");
        var form=Form(slug);
        form["AuthorUserId"]=ApiFactory.UserB; form["PublishedAt"]="2020-01-01"; form["IsFeatured"]="true";
        Assert.Equal(HttpStatusCode.Redirect,(await Post(client,"/Admin/Articles/new",form)).StatusCode);
        int id;
        using(var db=factory.NewDb())
        {
            var a=await db.Articles.SingleAsync(a=>a.Slug==slug);id=a.Id;
            Assert.Null(a.PublishedAt);Assert.False(a.IsFeatured);Assert.NotEqual(ApiFactory.UserB,a.AuthorUserId);
            db.ArticleComments.Add(new(){ArticleId=id,UserId=ApiFactory.UserA,Content="Commentaire"});
            db.ArticleLikes.Add(new(){ArticleId=id,UserId=ApiFactory.UserA});
            await db.SaveChangesAsync();
        }
        Assert.Equal(HttpStatusCode.NotFound,(await publicClient.GetAsync("/Articles/"+slug)).StatusCode);
        Assert.Contains((await client.GetAsync($"/Admin/Articles/{id}/publish")).StatusCode, new[] { HttpStatusCode.NotFound, HttpStatusCode.MethodNotAllowed });
        using(var db=factory.NewDb())Assert.Null((await db.Articles.SingleAsync(a=>a.Id==id)).PublishedAt);
        Assert.Equal(HttpStatusCode.Redirect,(await Post(client,$"/Admin/Articles/{id}/publish",new())).StatusCode);
        var published=await publicClient.GetStringAsync("/Articles/"+slug);
        Assert.Contains("<h2>Un titre</h2>",published);
        form=Form(slug);form["Form.Title"]="Titre modifié";
        Assert.Equal(HttpStatusCode.Redirect,(await Post(client,$"/Admin/Articles/{id}/edit",form)).StatusCode);
        Assert.Contains("Titre modifi",await publicClient.GetStringAsync("/Articles/"+slug));
        Assert.Equal(HttpStatusCode.Redirect,(await Post(client,$"/Admin/Articles/{id}/unpublish",new())).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,(await publicClient.GetAsync("/Articles/"+slug)).StatusCode);
        Assert.Equal(HttpStatusCode.OK,(await client.GetAsync($"/Admin/Articles/{id}/delete")).StatusCode);
        using(var db=factory.NewDb())Assert.True(await db.Articles.AnyAsync(a=>a.Id==id));
        Assert.Equal(HttpStatusCode.Redirect,(await Post(client,$"/Admin/Articles/{id}/delete",new())).StatusCode);
        using(var db=factory.NewDb())
        {
            Assert.False(await db.Articles.AnyAsync(a=>a.Id==id));
            Assert.False(await db.ArticleComments.AnyAsync(a=>a.ArticleId==id));
            Assert.False(await db.ArticleLikes.AnyAsync(a=>a.ArticleId==id));
            Assert.True(await db.Tags.AnyAsync(t=>t.Name=="routine"));
        }
    }

    [Theory]
    [InlineData("fr","Un article utilise déjà ce slug.")]
    [InlineData("en","An article already uses this slug.")]
    [InlineData("es","Ya hay un artículo con este slug.")]
    public async Task Doublon_localise_et_formulaire_conserve(string culture,string message)
    {
        using var client=await Login("SuperAdmin",culture);
        var slug="doublon-"+Guid.NewGuid().ToString("N");
        Assert.Equal(HttpStatusCode.Redirect,(await Post(client,"/Admin/Articles/new",Form(slug))).StatusCode);
        var response=await Post(client,"/Admin/Articles/new",Form(slug));
        Assert.Equal(HttpStatusCode.Conflict,response.StatusCode);
        var html=WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
        Assert.Contains(message,html); Assert.Contains("value=\""+slug+"\"",html);
        Assert.Contains("aria-invalid=\"true\"",html);
    }

    [Fact]
    public async Task Champs_invalides_sans_ecriture_et_HTML_non_interprete()
    {
        using var client=await Login("AdminArticle");
        var form=Form("invalide");form["Form.Body"]="<script>alert(1)</script>";form["Form.CoverImageUrl"]="javascript:alert(1)";
        var response=await Post(client,"/Admin/Articles/new",form);
        Assert.Equal(HttpStatusCode.BadRequest,response.StatusCode);
        Assert.DoesNotContain("<script>alert(1)</script>",await response.Content.ReadAsStringAsync());
        using var db=factory.NewDb();Assert.False(await db.Articles.AnyAsync(a=>a.Slug=="invalide"));
        form=Form("invalide");form["Form.TypeId"]="abc";
        Assert.Equal(HttpStatusCode.BadRequest,(await Post(client,"/Admin/Articles/new",form)).StatusCode);
    }

    [Theory]
    [InlineData("fr","chemin local")]
    [InlineData("en","local path")]
    [InlineData("es","ruta local")]
    public async Task Couverture_locale_conservee_par_le_formulaire_et_chemin_dangereux_refuse(string culture,string localPath)
    {
        using var client=await Login("AdminArticle",culture);
        const string newUrl="/Admin/Articles/new";

        var page=WebUtility.HtmlDecode(await client.GetStringAsync(newUrl));
        var input=Regex.Match(page,"<input[^>]*name=\"Form\\.CoverImageUrl\"[^>]*>").Value;
        Assert.Contains("type=\"text\"",input);
        Assert.Contains("inputmode=\"url\"",input);
        Assert.Contains("aria-describedby=\"cover-help cover-error\"",input);
        var help=Regex.Match(page,"id=\"cover-help\">([^<]*)<").Groups[1].Value;
        Assert.Contains("https://",help);Assert.Contains("/img/demo/articles/",help);Assert.Contains(localPath,help);

        var slug="couverture-"+Guid.NewGuid().ToString("N");var form=Form(slug);
        form["Form.CoverImageUrl"]="/img/../appsettings.json";
        var refused=await Post(client,newUrl,form);
        Assert.Equal(HttpStatusCode.BadRequest,refused.StatusCode);
        var html=WebUtility.HtmlDecode(await refused.Content.ReadAsStringAsync());
        Assert.Contains(localPath,Regex.Match(html,"id=\"cover-error\"[^>]*>([^<]*)<").Groups[1].Value);

        form["Form.CoverImageUrl"]="/img/demo/articles/routine-du-soir.webp";
        Assert.Equal(HttpStatusCode.Redirect,(await Post(client,newUrl,form)).StatusCode);
        int id;using(var db=factory.NewDb()) id=(await db.Articles.SingleAsync(a=>a.Slug==slug)).Id;
        var edit=await client.GetStringAsync($"/Admin/Articles/{id}/edit");
        Assert.Contains($"value=\"{form["Form.CoverImageUrl"]}\"",edit);
        Assert.Equal(HttpStatusCode.Redirect,(await Post(client,$"/Admin/Articles/{id}/edit",form)).StatusCode);
    }
}
