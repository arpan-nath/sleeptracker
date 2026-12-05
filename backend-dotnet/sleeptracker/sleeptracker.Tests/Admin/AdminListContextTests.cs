using System.Net;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using sleeptracker.Data;
using sleeptracker.Enums;
using sleeptracker.Filters;
using sleeptracker.Models;
using sleeptracker.Tests.Api;
using sleeptracker.Tests.Support;

namespace sleeptracker.Tests.Admin;

public sealed class AdminListContextTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Theory]
    [InlineData("https://example.com/Admin/Articles")]
    [InlineData("//example.com/Admin/Articles")]
    [InlineData("/Admin/Articles/../Users")]
    [InlineData("/Admin/Articles%3fsearch=test")]
    [InlineData("/Admin/Equipment?search=test")]
    [InlineData("/Admin/Articles#test")]
    [InlineData("/Admin/Articles\\example.com")]
    public void Retour_limite_a_la_liste_concernee(string candidate) =>
        Assert.Equal("/Admin/Articles", AdminListContextAttribute.Normalize(candidate, "/Admin/Articles", "search", "page"));

    [Fact]
    public void Parametres_etrangers_et_doublons_exclus_valeurs_encodees()
    {
        Assert.Equal("/Admin/Articles?search=a%26b&page=2", AdminListContextAttribute.Normalize(
            "/Admin/Articles?search=a%26b&page=2&returnUrl=https://example.com&unknown=x", "/Admin/Articles", "search", "page"));
        Assert.Equal("/Admin/Articles", AdminListContextAttribute.Normalize(
            "/Admin/Articles?page=2&page=3", "/Admin/Articles", "page"));
    }

    [Fact]
    public async Task Articles_conservent_contexte_erreur_annulation_publication_et_suppression()
    {
        var actor = await TestAccounts.CreateAsync(factory, "AdminArticle");
        using var client = await TestAccounts.LoginAsync(factory, actor);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var prefix = "retour-" + Guid.NewGuid().ToString("N");
        for (var i=0;i<21;i++) db.Articles.Add(new Article { AuthorUserId=actor.Id, TypeId=1, Title=prefix, Slug=prefix+i, Body="test", Summary="test", Status=ArticleStatus.Draft });
        await db.SaveChangesAsync();
        var id = await db.Articles.Where(a=>a.Title==prefix).OrderBy(a=>a.Id).Select(a=>a.Id).LastAsync();
        var list = "/Admin/Articles?search="+prefix+"&state=Draft&typeId=1&page=2";
        var html = await client.GetStringAsync(list);
        var edit = Link(html, $"/Admin/Articles/{id}/edit");
        var editor = await client.GetStringAsync(edit);
        Assert.Contains(WebUtility.HtmlEncode(list), editor);
        var post = Form(editor, $"/Admin/Articles/{id}/edit");
        var invalid = await client.PostAsync(post, Fields(editor));
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.Contains(WebUtility.HtmlEncode(list), await invalid.Content.ReadAsStringAsync());
        var publish = Form(html, $"/Admin/Articles/{id}/publish");
        var published = await client.PostAsync(publish, Fields(html));
        Assert.Equal(list, published.Headers.Location?.OriginalString);
        // Le dernier résultat de la page 2 disparaît du filtre Draft : la liste revient à la page valide.
        var after = await client.GetStringAsync(list);
        Assert.DoesNotContain($"/Admin/Articles/{id}/edit", after);
        Assert.DoesNotContain("data-st-live-page", after);
        var deletion = await client.GetStringAsync($"/Admin/Articles/{id}/delete?returnUrl="+Uri.EscapeDataString(list));
        var deleted = await client.PostAsync(Form(deletion,$"/Admin/Articles/{id}/delete"), Fields(deletion));
        Assert.Equal(list, deleted.Headers.Location?.OriginalString);
        var unsafePage = await client.GetStringAsync("/Admin/Articles/new?returnUrl=https%3A%2F%2Fexample.com");
        Assert.Contains("href=\"/Admin/Articles\"",unsafePage);
        Assert.Equal("/Admin/Articles/new?returnUrl=%2FAdmin%2FArticles", Form(unsafePage,"/Admin/Articles/new"));
    }

    [Fact]
    public async Task Materiel_conserve_contexte_creation_erreur_modification_et_suppression()
    {
        var actor = await TestAccounts.CreateAsync(factory, "AdminMateriel");
        using var client = await TestAccounts.LoginAsync(factory, actor);
        var name = "retour-"+Guid.NewGuid().ToString("N");
        var list = "/Admin/Equipment?search="+name+"&categoryId=1&page=2";
        var html = await client.GetStringAsync(list);
        var editor = await client.GetStringAsync(Link(html,"/Admin/Equipment/new"));
        var action = Form(editor,"/Admin/Equipment/new");
        var invalid = await client.PostAsync(action,Fields(editor));
        Assert.Equal(HttpStatusCode.BadRequest,invalid.StatusCode);
        Assert.Contains(WebUtility.HtmlEncode(list),await invalid.Content.ReadAsStringAsync());
        var saved = await client.PostAsync(action,Fields(editor,("Form.Name",name),("Form.Description","Description"),
            ("Form.AffiliateUrl","https://example.com"),("Form.CategoryId","1"),("Form.DisplayOrder","0")));
        Assert.Equal(list,saved.Headers.Location?.OriginalString);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var id = await db.Equipment.Where(e=>e.Name==name).Select(e=>e.Id).SingleAsync();
        var result = await client.GetStringAsync(list);
        var edit = await client.GetStringAsync(Link(result,$"/Admin/Equipment/{id}/edit"));
        var updated = await client.PostAsync(Form(edit,$"/Admin/Equipment/{id}/edit"),Fields(edit,("Form.Name",name),
            ("Form.Description","Modification"),("Form.AffiliateUrl","https://example.com"),("Form.CategoryId","1"),("Form.DisplayOrder","0")));
        Assert.Equal(list,updated.Headers.Location?.OriginalString);
        var deletion = await client.GetStringAsync(Link(result,$"/Admin/Equipment/{id}/delete"));
        Assert.Contains(WebUtility.HtmlEncode(list),deletion);
        var deleted = await client.PostAsync(Form(deletion,$"/Admin/Equipment/{id}/delete"),Fields(deletion));
        Assert.Equal(list,deleted.Headers.Location?.OriginalString);
        Assert.False(await db.Equipment.AnyAsync(e=>e.Id==id));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Candidatures_conservent_contexte_confirmation_et_decision(bool accepted)
    {
        var actor = await TestAccounts.CreateAsync(factory, "AdminUtilisateur");
        var applicant = await TestAccounts.CreateAsync(factory, "User");
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var application = new WriterApplication { UserId=applicant.Id, Motivation="Motivation de test", SubmittedAt=DateTime.UtcNow,
            Status=WriterApplicationStatus.Pending, CvContent=[1,2,3] };
        db.WriterApplications.Add(application);
        await db.SaveChangesAsync();
        using var client = await TestAccounts.LoginAsync(factory,actor);
        var list = "/Admin/WriterApplications?search="+applicant.Email!.Split('@')[0]+"&status=Pending&page=2";
        var html = await client.GetStringAsync(list);
        var details = await client.GetStringAsync(Link(html,$"/Admin/WriterApplications/{application.Id}"));
        Assert.Contains(WebUtility.HtmlEncode(list),details);
        var invalid = await client.PostAsync(Form(details,$"/Admin/WriterApplications/{application.Id}/decision"),Fields(details,("accepted","false")));
        Assert.Equal(HttpStatusCode.BadRequest,invalid.StatusCode);
        Assert.Contains(WebUtility.HtmlEncode(list),await invalid.Content.ReadAsStringAsync());
        if (accepted)
        {
            details = await client.GetStringAsync(Link(details,$"/Admin/WriterApplications/{application.Id}/accept"));
            Assert.Contains(Uri.EscapeDataString(list),Link(details,$"/Admin/WriterApplications/{application.Id}"));
        }
        var decision = await client.PostAsync(Form(details,$"/Admin/WriterApplications/{application.Id}/decision"),
            Fields(details,("accepted",accepted.ToString()),("reason","Une raison valide")));
        Assert.Equal(HttpStatusCode.Redirect,decision.StatusCode);
        Assert.Contains(Uri.EscapeDataString(list),decision.Headers.Location!.OriginalString);
        var after = await client.GetStringAsync(decision.Headers.Location);
        Assert.Contains(WebUtility.HtmlEncode(list),after);
        Assert.Equal(accepted?WriterApplicationStatus.Accepted:WriterApplicationStatus.Rejected,
            await db.WriterApplications.Where(a=>a.Id==application.Id).Select(a=>a.Status).SingleAsync());
    }

    internal static string Link(string html, string path) => Attribute(html, "href", path);
    internal static string Form(string html, string path) => Attribute(html, "action", path);
    private static string Attribute(string html, string attribute, string path)
    {
        var matches=Regex.Matches(html, attribute+"=\"([^\"]+)\"");
        return matches.Select(m=>WebUtility.HtmlDecode(m.Groups[1].Value)).First(value=>value.StartsWith(path+"?",StringComparison.Ordinal));
    }
    internal static FormUrlEncodedContent Fields(string html, params (string Key,string Value)[] fields) =>
        new(fields.Append(("__RequestVerificationToken",TestAccounts.Token(html))).Select(f=>new KeyValuePair<string,string>(f.Item1,f.Item2)));
}
