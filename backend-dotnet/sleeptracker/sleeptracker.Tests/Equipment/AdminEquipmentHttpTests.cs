using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using sleeptracker.Data.Seed;
using sleeptracker.Models;
using sleeptracker.Tests.Api;

namespace sleeptracker.Tests.Equipment;

public sealed class AdminEquipmentHttpTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static string Token(string html) => Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value;
    private static Dictionary<string,string> Form(string name) => new()
    {
        ["Form.Name"]=name, ["Form.Description"]="Description factuelle", ["Form.CategoryId"]="1",
        ["Form.AffiliateUrl"]="https://example.com/product", ["Form.DisplayOrder"]="1"
    };

    private async Task<HttpClient> Login(string role, string culture = "fr")
    {
        _ = factory.Server;
        var email = $"{Guid.NewGuid():N}@equipment.test";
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
        var page = await client.GetStringAsync("/Admin/Equipment/new");
        data["__RequestVerificationToken"]=Token(page);
        return await client.PostAsync(url,new FormUrlEncodedContent(data));
    }

    [Theory]
    [InlineData("SuperAdmin",true)]
    [InlineData("AdminMateriel",true)]
    [InlineData("AdminArticle",false)]
    [InlineData("AdminUtilisateur",false)]
    [InlineData("GestionnaireAdministrateur",false)]
    [InlineData("User",false)]
    public async Task Roles_navigation_et_antiforgery(string role,bool allowed)
    {
        using var client=await Login(role);
        foreach(var path in new[]{"/Admin/Equipment","/Admin/Equipment/new","/Admin/Equipment/999999/edit","/Admin/Equipment/999999/delete"})
        {
            var response=await client.GetAsync(path);
            if(allowed) Assert.Equal(path.Contains("999999")?HttpStatusCode.NotFound:HttpStatusCode.OK,response.StatusCode);
            else { Assert.Equal(HttpStatusCode.Redirect,response.StatusCode);Assert.Contains("AccessDenied",response.Headers.Location!.ToString()); }
        }
        if(role!="User") Assert.Equal(allowed,(await client.GetStringAsync("/Admin")).Contains("href=\"/Admin/Equipment\""));
        foreach(var path in new[]{"/Admin/Equipment/new","/Admin/Equipment/999999/edit","/Admin/Equipment/999999/delete"})
        {
            var response=await client.PostAsync(path,new FormUrlEncodedContent(Form("refus")));
            Assert.Equal(allowed?HttpStatusCode.BadRequest:HttpStatusCode.Redirect,response.StatusCode);
        }
    }
    [Fact]
    public async Task Anonyme_redirige_vers_connexion()
    {
        using var client=factory.ClientFor(null);
        var response=await client.GetAsync("/Admin/Equipment");
        Assert.Equal(HttpStatusCode.Redirect,response.StatusCode);
        Assert.Contains("/Identity/Account/Login",response.Headers.Location!.ToString());
    }
    [Fact]
    public async Task Parcours_complet_avec_redirection_et_compteur_protege()
    {
        using var client=await Login("AdminMateriel");using var visitor=factory.ClientFor(null);
        var name="Produit-"+Guid.NewGuid().ToString("N");var form=Form(name);
        form["Form.AffiliateClickCount"]="999";form["Form.IsFeatured"]="true";form["Form.IsSponsored"]="true";
        Assert.Equal(HttpStatusCode.Redirect,(await Post(client,"/Admin/Equipment/new",form)).StatusCode);
        int id;
        using(var db=factory.NewDb())
        {
            var e=await db.Equipment.SingleAsync(e=>e.Name==name);id=e.Id;
            Assert.Equal(0,e.AffiliateClickCount);Assert.False(e.IsFeatured);Assert.False(e.IsSponsored);
            db.EquipmentComments.Add(new EquipmentComment {EquipmentId=id,UserId=ApiFactory.UserA,Content="Test",CreatedAt=DateTime.UtcNow});
            db.EquipmentLikes.Add(new EquipmentLike {EquipmentId=id,UserId=ApiFactory.UserA,CreatedAt=DateTime.UtcNow});
            await db.SaveChangesAsync();
        }
        // Catalogue public des deux interfaces (issue #86) : la page Razor lie la route comptée, l'API (écran React) liste le produit
        Assert.Contains($"/Equipment/{id}/merchant",await visitor.GetStringAsync("/Equipment"));
        Assert.Contains($"\"id\":{id},",await visitor.GetStringAsync("/api/equipment"));
        var redirect=await visitor.GetAsync($"/Equipment/{id}/merchant");
        Assert.Equal(HttpStatusCode.Redirect,redirect.StatusCode);Assert.Equal("https://example.com/product",redirect.Headers.Location!.ToString());
        Assert.True(redirect.Headers.CacheControl!.NoStore);
        form["Form.Name"]=name+" modifié";
        Assert.Equal(HttpStatusCode.Redirect,(await Post(client,$"/Admin/Equipment/{id}/edit",form)).StatusCode);
        using(var db=factory.NewDb()) Assert.Equal(1,(await db.Equipment.SingleAsync(e=>e.Id==id)).AffiliateClickCount);
        Assert.Equal(HttpStatusCode.OK,(await client.GetAsync($"/Admin/Equipment/{id}/delete")).StatusCode);
        using(var db=factory.NewDb()) Assert.True(await db.Equipment.AnyAsync(e=>e.Id==id));
        Assert.Equal(HttpStatusCode.Redirect,(await Post(client,$"/Admin/Equipment/{id}/delete",new())).StatusCode);
        using(var db=factory.NewDb())
        {
            Assert.False(await db.Equipment.AnyAsync(e=>e.Id==id));Assert.False(await db.EquipmentComments.AnyAsync(e=>e.EquipmentId==id));
            Assert.False(await db.EquipmentLikes.AnyAsync(e=>e.EquipmentId==id));Assert.True(await db.EquipmentCategories.AnyAsync(c=>c.Id==1));
        }
        Assert.Equal(HttpStatusCode.NotFound,(await visitor.GetAsync($"/Equipment/{id}/merchant")).StatusCode);
    }
    [Theory]
    [InlineData("fr","Le produit")]
    [InlineData("en","The product")]
    [InlineData("es","El producto")]
    public async Task Erreurs_localisees_et_saisie_preservee(string culture,string message)
    {
        using var client=await Login("AdminMateriel",culture);
        var form=Form("Conserver ma saisie");form["Form.AffiliateUrl"]="javascript:alert(1)";
        var response=await Post(client,"/Admin/Equipment/new",form);
        Assert.Equal(HttpStatusCode.BadRequest,response.StatusCode);
        var html=WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
        Assert.Contains(message,html);Assert.Contains("Conserver ma saisie",html);Assert.Contains("aria-invalid=\"true\"",html);
        form["Form.DisplayOrder"]="pas un nombre";
        Assert.Equal(HttpStatusCode.BadRequest,(await Post(client,"/Admin/Equipment/new",form)).StatusCode);
    }
    private static string Input(string html,string name) => Regex.Match(html,$"<input[^>]*name=\"{Regex.Escape(name)}\"[^>]*>").Value;
    private static string Value(string html,string name) => WebUtility.HtmlDecode(Regex.Match(Input(html,name),"value=\"([^\"]*)\"").Groups[1].Value);

    [Fact]
    public async Task Produit_de_demo_enregistre_par_le_formulaire_sans_changer_son_image()
    {
        using(var db=factory.NewDb()) await DemoEquipment.SeedAsync(db);
        Models.Equipment product;
        using(var db=factory.NewDb()) product=await db.Equipment.FirstAsync(e=>e.ImageUrl!.StartsWith("/img/demo/"));
        using var client=await Login("AdminMateriel");
        var page=await client.GetStringAsync($"/Admin/Equipment/{product.Id}/edit");
        var form=new Dictionary<string,string>
        {
            ["Form.Name"]=product.Name, ["Form.Description"]=product.Description, ["Form.CategoryId"]=product.CategoryId.ToString(),
            ["Form.AffiliateUrl"]=Value(page,"Form.AffiliateUrl"), ["Form.DisplayOrder"]=Value(page,"Form.DisplayOrder"),
            ["Form.ImageUrl"]=Value(page,"Form.ImageUrl")
        };
        Assert.Equal(product.ImageUrl,form["Form.ImageUrl"]);

        Assert.Equal(HttpStatusCode.Redirect,(await Post(client,$"/Admin/Equipment/{product.Id}/edit",form)).StatusCode);

        using(var db=factory.NewDb()) Assert.Equal(product.ImageUrl,(await db.Equipment.SingleAsync(e=>e.Id==product.Id)).ImageUrl);
        using var visitor=factory.ClientFor(null);
        Assert.Contains($"src=\"{product.ImageUrl}\"",await visitor.GetStringAsync("/Equipment"));
    }

    [Theory]
    [InlineData("fr","chemin local")]
    [InlineData("en","local path")]
    [InlineData("es","ruta local")]
    public async Task Champ_image_accessible_et_chemin_dangereux_refuse(string culture,string localPath)
    {
        using var client=await Login("AdminMateriel",culture);
        var page=WebUtility.HtmlDecode(await client.GetStringAsync("/Admin/Equipment/new"));
        var input=Input(page,"Form.ImageUrl");
        Assert.Contains("type=\"text\"",input);
        Assert.Contains("inputmode=\"url\"",input);
        Assert.Contains("aria-describedby=\"ImageUrl-help ImageUrl-error\"",input);
        Assert.Contains("data-st-image-url=",input);
        var help=Regex.Match(page,"id=\"ImageUrl-help\">([^<]*)<").Groups[1].Value;
        Assert.Contains("https://",help);Assert.Contains("/img/",help);Assert.Contains(localPath,help);
        // Le lien marchand garde son champ réservé aux adresses http(s)
        Assert.Contains("type=\"url\"",Input(page,"Form.AffiliateUrl"));

        var form=Form("Refus-"+Guid.NewGuid().ToString("N"));form["Form.ImageUrl"]="/img/../appsettings.json";
        var response=await Post(client,"/Admin/Equipment/new",form);

        Assert.Equal(HttpStatusCode.BadRequest,response.StatusCode);
        var html=WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
        Assert.Contains("aria-invalid=\"true\"",Input(html,"Form.ImageUrl"));
        Assert.Contains(localPath,Regex.Match(html,"id=\"ImageUrl-error\"[^>]*>([^<]*)<").Groups[1].Value);
        using var db=factory.NewDb();
        Assert.False(await db.Equipment.AnyAsync(e=>e.Name==form["Form.Name"]));
    }

    // #96 : versions anglaise et espagnole saisies dans le formulaire Razor, relues, validées par paire et retirées
    [Fact]
    public async Task Formulaire_razor_enregistre_relit_valide_et_retire_les_traductions()
    {
        using var client=await Login("AdminMateriel","es");
        var name="Traduit-"+Guid.NewGuid().ToString("N");var spanish="Antifaz "+name;
        var form=Form(name);form["Form.NameEs"]=spanish;form["Form.DescriptionEs"]="Descripción factual";form["Form.NameEn"]="";form["Form.DescriptionEn"]="";
        Assert.Equal(HttpStatusCode.Redirect,(await Post(client,"/Admin/Equipment/new",form)).StatusCode);
        int id;
        using(var db=factory.NewDb()) id=(await db.Equipment.SingleAsync(e=>e.Name==name)).Id;

        var page=WebUtility.HtmlDecode(await client.GetStringAsync($"/Admin/Equipment/{id}/edit"));
        Assert.Equal(spanish,Value(page,"Form.NameEs"));Assert.Equal("",Value(page,"Form.NameEn"));
        Assert.Contains("Versión en inglés (opcional)",page);
        Assert.Contains(spanish,WebUtility.HtmlDecode(await client.GetStringAsync("/Admin/Equipment?search="+Uri.EscapeDataString(name))));
        using(var visitor=factory.ClientFor(null,"es")) Assert.Contains(spanish,WebUtility.HtmlDecode(await visitor.GetStringAsync("/Equipment")));
        using(var visitor=factory.ClientFor(null,"en"))
            Assert.Contains($"lang=\"fr\">{name}</h2>",WebUtility.HtmlDecode(await visitor.GetStringAsync("/Equipment")));

        // Description espagnole vidée : refus localisé, lié au champ, saisie conservée et rien d'écrit
        form["Form.DescriptionEs"]="";
        var refused=await Post(client,$"/Admin/Equipment/{id}/edit",form);
        Assert.Equal(HttpStatusCode.BadRequest,refused.StatusCode);
        var html=WebUtility.HtmlDecode(await refused.Content.ReadAsStringAsync());
        Assert.Contains("Introduce la descripción en español, o borra el nombre en español.",Regex.Match(html,"id=\"DescriptionEs-error\"[^>]*>([^<]*)<").Groups[1].Value);
        Assert.Matches("<textarea[^>]*aria-invalid=\"true\"[^>]*name=\"Form.DescriptionEs\"|<textarea[^>]*name=\"Form.DescriptionEs\"[^>]*aria-invalid=\"true\"",html);
        Assert.Equal(spanish,Value(html,"Form.NameEs"));
        Assert.Contains("href=\"#Form_DescriptionEs\"",html);
        using(var db=factory.NewDb()) Assert.Equal("Descripción factual",(await db.EquipmentTranslations.SingleAsync(t=>t.EquipmentId==id)).Description);

        // Les deux champs vides : la version espagnole est retirée
        form["Form.NameEs"]="";
        Assert.Equal(HttpStatusCode.Redirect,(await Post(client,$"/Admin/Equipment/{id}/edit",form)).StatusCode);
        using(var db=factory.NewDb()) Assert.False(await db.EquipmentTranslations.AnyAsync(t=>t.EquipmentId==id));
    }
}
