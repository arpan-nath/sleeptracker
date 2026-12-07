using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using sleeptracker.Models;
using sleeptracker.Tests.Api;

namespace sleeptracker.Tests.Articles;

public sealed class WriterArticlesHttpTests(ApiFactory factory) : IClassFixture<ApiFactory>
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

    private static async Task<HttpResponseMessage> Post(HttpClient client,string page,string url,Dictionary<string,string> data)
    {
        var html=await client.GetStringAsync(page);
        data["__RequestVerificationToken"]=Token(html);
        var version=Regex.Match(html,"name=\"submissionToken\"[^>]*value=\"([^\"]+)\"");
        if(version.Success) data["submissionToken"]=version.Groups[1].Value;
        return await client.PostAsync(url,new FormUrlEncodedContent(data));
    }
    [Theory]
    [InlineData("fr")] [InlineData("en")] [InlineData("es")]
    public async Task Parcours_refus_correction_publication_et_formulaires_forces(string culture)
    {
        using var writer=await Login("Redacteur",culture);using var other=await Login("Redacteur",culture);using var admin=await Login("AdminArticle",culture);
        var slug="redaction-"+Guid.NewGuid().ToString("N");var form=Form(slug);
        form["Status"]="Published";form["RequiresReview"]="false";form["AuthorUserId"]="autre";form["PublishedAt"]="2020-01-01";
        Assert.Equal(HttpStatusCode.Redirect,(await Post(writer,"/Writer/Articles/new","/Writer/Articles/new",form)).StatusCode);
        int id;using(var db=factory.NewDb()) { var a=await db.Articles.SingleAsync(a=>a.Slug==slug);id=a.Id;Assert.True(a.RequiresReview);Assert.Equal(sleeptracker.Enums.ArticleStatus.Draft,a.Status);Assert.Null(a.PublishedAt); }
        var detail=$"/Writer/Articles/{id}";var review=$"/Admin/Articles/{id}/review";
        Assert.Equal(HttpStatusCode.NotFound,(await other.GetAsync(detail)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,(await Post(other,"/Writer/Articles/new",detail+"/edit",form)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,(await writer.PostAsync(detail+"/submit",new FormUrlEncodedContent(new Dictionary<string,string>()))).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect,(await Post(writer,detail,detail+"/submit",new())).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect,(await Post(writer,detail,detail+"/edit",form)).StatusCode); // accès refusé
        Assert.Equal(HttpStatusCode.Redirect,(await writer.GetAsync(review)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,(await Post(admin,review,review,new(){{"accepted","false"},{"reason",""}})).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect,(await Post(admin,review,review,new(){{"accepted","false"},{"reason","Préciser les sources"}})).StatusCode);
        Assert.Contains("Préciser les sources",WebUtility.HtmlDecode(await writer.GetStringAsync(detail)));
        Assert.Equal(HttpStatusCode.Redirect,(await Post(writer,detail,detail+"/edit",form)).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect,(await Post(writer,detail,detail+"/submit",new())).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect,(await Post(admin,review,review,new(){{"accepted","true"}})).StatusCode);
        using(var db=factory.NewDb()) { var a=await db.Articles.SingleAsync(a=>a.Id==id);Assert.Equal(sleeptracker.Enums.ArticleStatus.Published,a.Status);Assert.Null(a.RejectionReason); }
        Assert.Equal(HttpStatusCode.Conflict,(await Post(admin,review,review,new(){{"accepted","false"},{"reason","Trop tard"}})).StatusCode);
    }
    [Theory]
    [InlineData("User")] [InlineData("AdminUtilisateur")] [InlineData("AdminMateriel")] [InlineData("GestionnaireAdministrateur")]
    public async Task Roles_non_redacteurs_refuses(string role)
    {
        using var client=await Login(role);
        Assert.Equal(HttpStatusCode.Redirect,(await client.GetAsync("/Writer/Articles")).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect,(await client.GetAsync("/Admin/Articles/1/review")).StatusCode);
    }
    [Fact]
    public async Task Antiforgery_et_validation_champs()
    {
        using var writer=await Login("Redacteur");using var admin=await Login("SuperAdmin");
        Assert.Equal(HttpStatusCode.BadRequest,(await writer.PostAsync("/Writer/Articles/new",new FormUrlEncodedContent(Form("sans-token")))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,(await admin.PostAsync("/Admin/Articles/1/review",new FormUrlEncodedContent(new Dictionary<string,string>{{"accepted","true"}}))).StatusCode);
        var invalid=Form("invalid-"+Guid.NewGuid().ToString("N"));invalid["Form.Body"]="<script>x</script>";
        var response=await Post(writer,"/Writer/Articles/new","/Writer/Articles/new",invalid);
        Assert.Equal(HttpStatusCode.BadRequest,response.StatusCode);Assert.Contains("aria-invalid=\"true\"",await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task En_tete_mes_articles_aligne_le_bouton_sans_l_etirer()
    {
        using var writer = await Login("Redacteur");
        var response = await writer.GetAsync("/Writer/Articles");
        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Matches(@"<header[^>]*class=""[^""]*st-admin__head[^""]*align-items-(center|start)[^""]*""", html);
    }

    [Theory]
    [InlineData("wwwroot/css/pages/articles.css")]
    [InlineData("wwwroot/css/pages/equipment.css")]
    [InlineData("wwwroot/css/pages/admin-articles.css")]
    public void Feuilles_css_respectent_les_tokens_sans_couleurs_en_dur(string relativePath)
    {
        var root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "sleeptracker"));
        var css = File.ReadAllText(Path.Combine(root, relativePath));

        Assert.DoesNotContain(":root", css);
        Assert.DoesNotMatch(@"#[0-9a-fA-F]{3,8}\b", css);
        Assert.DoesNotMatch(@"\b(rgb|rgba|hsl|hsla)\s*\(", css);
        if (relativePath.EndsWith("admin-articles.css", StringComparison.Ordinal))
            Assert.Matches(@"\.st-article-admin\s+\.st-admin__intro\s*\{[^}]*max-width\s*:", css);
    }

    [Theory]
    [InlineData("fr","chemin local")]
    [InlineData("en","local path")]
    [InlineData("es","ruta local")]
    public async Task Couverture_locale_conservee_par_le_formulaire_redacteur(string culture,string localPath)
    {
        using var client=await Login("Redacteur",culture);
        const string newUrl="/Writer/Articles/new";

        var page=WebUtility.HtmlDecode(await client.GetStringAsync(newUrl));
        var input=Regex.Match(page,"<input[^>]*name=\"Form\\.CoverImageUrl\"[^>]*>").Value;
        Assert.Contains("type=\"text\"",input);
        Assert.Contains("inputmode=\"url\"",input);
        Assert.Contains("aria-describedby=\"cover-help cover-error\"",input);
        var help=Regex.Match(page,"id=\"cover-help\">([^<]*)<").Groups[1].Value;
        Assert.Contains("https://",help);Assert.Contains("/img/demo/articles/",help);Assert.Contains(localPath,help);

        var slug="couverture-"+Guid.NewGuid().ToString("N");var form=Form(slug);
        form["Form.CoverImageUrl"]="//example.com/a.webp";
        Assert.Equal(HttpStatusCode.BadRequest,(await Post(client,newUrl,newUrl,form)).StatusCode);
        form["Form.CoverImageUrl"]="/img/demo/articles/routine-du-soir.webp";
        Assert.Equal(HttpStatusCode.Redirect,(await Post(client,newUrl,newUrl,form)).StatusCode);
        int id;using(var db=factory.NewDb()) id=(await db.Articles.SingleAsync(a=>a.Slug==slug)).Id;
        Assert.Equal(HttpStatusCode.Redirect,(await Post(client,newUrl,$"/Writer/Articles/{id}/edit",form)).StatusCode);
        using(var db=factory.NewDb()) Assert.Equal(form["Form.CoverImageUrl"],(await db.Articles.SingleAsync(a=>a.Id==id)).CoverImageUrl);
    }
}
