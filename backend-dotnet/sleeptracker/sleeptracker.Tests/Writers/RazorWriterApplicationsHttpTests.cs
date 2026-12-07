using System.Net;
using System.Net.Http.Headers;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using sleeptracker.Models;
using sleeptracker.Tests.Api;
namespace sleeptracker.Tests.Writers;
public sealed class RazorWriterApplicationsHttpTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static string Token(string html)=>Regex.Match(html,"name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value;
    private async Task<HttpClient> Login(string role, string culture = "fr")
    {
        _ = factory.Server;
        var email = $"{Guid.NewGuid():N}@writers.test";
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

    [Theory]
    [InlineData("SuperAdmin",true)] [InlineData("AdminUtilisateur",true)]
    [InlineData("AdminArticle",false)] [InlineData("AdminMateriel",false)] [InlineData("GestionnaireAdministrateur",false)] [InlineData("User",false)]
    public async Task Acces_admin_et_cv_limites_aux_deux_roles(string role,bool allowed)
    {
        using var client=await Login(role);
        Assert.Equal(allowed?HttpStatusCode.OK:HttpStatusCode.Redirect,(await client.GetAsync("/Admin/WriterApplications")).StatusCode);
        Assert.Equal(allowed?HttpStatusCode.NotFound:HttpStatusCode.Redirect,(await client.GetAsync("/Admin/WriterApplications/999999/cv")).StatusCode);
        Assert.Equal(allowed?HttpStatusCode.BadRequest:HttpStatusCode.Redirect,(await client.PostAsync("/Admin/WriterApplications/999999/decision",new FormUrlEncodedContent(new Dictionary<string,string>{{"accepted","true"}}))).StatusCode);
    }
    [Fact]
    public async Task Parcours_candidat_refus_prive_et_requete_sans_antiforgery()
    {
        using var client=await Login("User");using var admin=await Login("AdminUtilisateur");
        var page=await client.GetStringAsync("/WriterApplications");
        using var upload=new MultipartFormDataContent();upload.Add(new StringContent("Motivation HTTP"),"motivation");
        var file=new ByteArrayContent(WriterApplicationServiceTests.Pdf());file.Headers.ContentType=new MediaTypeHeaderValue("application/pdf");upload.Add(file,"cv","cv.pdf");
        upload.Add(new StringContent(Token(page)),"__RequestVerificationToken");
        Assert.Equal(HttpStatusCode.Redirect,(await client.PostAsync("/WriterApplications",upload)).StatusCode);
        int id;using(var db=factory.NewDb())id=await db.WriterApplications.Where(a=>a.Motivation=="Motivation HTTP").Select(a=>a.Id).SingleAsync();
        Assert.Equal(HttpStatusCode.Redirect,(await client.GetAsync($"/Admin/WriterApplications/{id}/cv")).StatusCode);
        var pdf=await admin.GetAsync($"/Admin/WriterApplications/{id}/cv");Assert.Equal(HttpStatusCode.OK,pdf.StatusCode);
        Assert.Equal("attachment",pdf.Content.Headers.ContentDisposition!.DispositionType);Assert.True(pdf.Headers.CacheControl!.NoStore);
        page=await admin.GetStringAsync($"/Admin/WriterApplications/{id}");
        var invalid=await admin.PostAsync($"/Admin/WriterApplications/{id}/decision",new FormUrlEncodedContent(new Dictionary<string,string>{{"accepted","false"},{"reason",""},{"__RequestVerificationToken",Token(page)}}));
        Assert.Equal(HttpStatusCode.BadRequest,invalid.StatusCode);
        var done=await admin.PostAsync($"/Admin/WriterApplications/{id}/decision",new FormUrlEncodedContent(new Dictionary<string,string>{{"accepted","false"},{"reason","Motif HTTP"},{"__RequestVerificationToken",Token(page)}}));
        Assert.Equal(HttpStatusCode.Redirect,done.StatusCode);Assert.Equal(HttpStatusCode.NotFound,(await admin.GetAsync($"/Admin/WriterApplications/{id}/cv")).StatusCode);
        Assert.Contains("Motif HTTP",await client.GetStringAsync("/WriterApplications"));
        Assert.Equal(HttpStatusCode.BadRequest,(await client.PostAsync("/WriterApplications",new MultipartFormDataContent())).StatusCode);
    }
    [Theory]
    [InlineData("/WriterApplications")]
    [InlineData("/WriterApplications/")]
    [InlineData("/writerapplications/")]
    public async Task Limite_requete_et_configuration_affichee(string path)
    {
        using var client=await Login("User");var html=await client.GetStringAsync("/WriterApplications");Assert.Contains("5 Mo",WebUtility.HtmlDecode(html));
        using var upload=new MultipartFormDataContent();upload.Add(new ByteArrayContent(new byte[6*1024*1024]),"cv","cv.pdf");
        var response=await client.PostAsync(path,upload);
        Assert.Equal(HttpStatusCode.SeeOther,response.StatusCode);
        var errorPage=await client.GetAsync(response.Headers.Location);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge,errorPage.StatusCode);
        var errorHtml=WebUtility.HtmlDecode(await errorPage.Content.ReadAsStringAsync());
        Assert.Contains("aria-invalid=\"true\"",errorHtml);
        Assert.Contains("5 Mo",errorHtml);
        Assert.Contains("enctype=\"multipart/form-data\"",errorHtml);
    }

    [Fact]
    public async Task Pagination_des_candidatures_mene_a_la_page_suivante_et_precedente()
    {
        using var admin=await Login("AdminUtilisateur");
        using (var scope = factory.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            var ids = new List<string>();
            for (var i = 0; i < 21; i++)
            {
                var email = $"{Guid.NewGuid():N}@pagination.test";
                var user = new AppUser { UserName=email, Email=email, DateOfBirth=new(2000,1,1), Timezone="UTC",TargetSleepHours=8,Goal="Test" };
                Assert.True((await users.CreateAsync(user,"MotDePasse123!")).Succeeded);
                ids.Add(user.Id);
            }
            using var db = factory.NewDb();
            db.WriterApplications.AddRange(ids.Select(id => new WriterApplication { UserId=id, Motivation="Pagination", Status=sleeptracker.Enums.WriterApplicationStatus.Pending, SubmittedAt=DateTime.UtcNow }));
            await db.SaveChangesAsync();
        }
        static string[] Links(string html) => Regex.Matches(html,"href=\"([^\"]*page=[^\"]*)\"").Select(m=>System.Net.WebUtility.HtmlDecode(m.Groups[1].Value)).ToArray();
        // #75 : le lien menait à /AdminWriterApplications?page=2, en 404.
        var next=Assert.Single(Links(await admin.GetStringAsync("/Admin/WriterApplications")));
        Assert.Equal("/Admin/WriterApplications?page=2",next);
        var page2=await admin.GetAsync(next);
        Assert.Equal(HttpStatusCode.OK,page2.StatusCode);
        Assert.Contains("/Admin/WriterApplications?page=1",Links(await page2.Content.ReadAsStringAsync()));
    }
}
