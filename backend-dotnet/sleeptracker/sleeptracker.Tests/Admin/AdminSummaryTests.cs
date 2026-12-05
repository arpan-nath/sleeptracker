using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using sleeptracker.Data;
using sleeptracker.DTOs.Admin;
using sleeptracker.Models;
using sleeptracker.Services;
using sleeptracker.Services.Admin.Ai;
using sleeptracker.Services.Reports.Ai;
using sleeptracker.Tests.Api;
using sleeptracker.Tests.Support;

namespace sleeptracker.Tests.Admin;

public sealed class AdminSummaryTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private sealed class Writer : IAdminSummaryWriter
    {
        public AdminSummaryInput? Input;
        public Func<Task>? During;
        public async Task<string> WriteAsync(AdminSummaryInput input, CancellationToken ct)
        { Input=input; if(During is not null) await During(); return "Résumé de test."; }
    }
    [Theory]
    [InlineData("SuperAdmin",5)]
    [InlineData("AdminUtilisateur",3)]
    [InlineData("AdminArticle",1)]
    [InlineData("GestionnaireAdministrateur",2)]
    public async Task Transmet_uniquement_les_indicateurs_du_role(string role,int count)
    {
        var actor=await TestAccounts.CreateAsync(factory,role);
        using var scope=factory.Services.CreateScope();
        var writer=new Writer();
        var service=new AdminSummaryService(scope.ServiceProvider.GetRequiredService<AdminStatisticsService>(),
            scope.ServiceProvider.GetRequiredService<ApplicationDbContext>(),writer,TimeProvider.System);
        var result=await service.GenerateAsync(actor.Id,new(2026,1,1),new(2026,1,31),StatisticsPeriod.Day);
        Assert.Equal(count,writer.Input!.Metrics.Count);
        Assert.Equal(writer.Input,result.Data);
        if(role!="SuperAdmin") Assert.DoesNotContain(writer.Input.Metrics,m=>m.Label=="Credits sold");
        Assert.DoesNotContain(actor.Id,JsonSerializer.Serialize(writer.Input));
        Assert.DoesNotContain(actor.Email!,JsonSerializer.Serialize(writer.Input));
    }
    [Theory]
    [InlineData("AdminMateriel")]
    [InlineData("User")]
    [InlineData("Redacteur")]
    public async Task Aucun_appel_ia_sans_statistiques_autorisees(string role)
    {
        var actor=await TestAccounts.CreateAsync(factory,role);
        using var scope=factory.Services.CreateScope();var writer=new Writer();
        var service=new AdminSummaryService(scope.ServiceProvider.GetRequiredService<AdminStatisticsService>(),
            scope.ServiceProvider.GetRequiredService<ApplicationDbContext>(),writer,TimeProvider.System);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>service.GenerateAsync(actor.Id,new(2026,1,1),new(2026,1,31),StatisticsPeriod.Day));
        Assert.Null(writer.Input);
    }
    [Fact]
    public async Task Retrait_de_role_pendant_generation_interdit_la_reponse()
    {
        var actor=await TestAccounts.CreateAsync(factory,"SuperAdmin");
        using var scope=factory.Services.CreateScope();var writer=new Writer();
        writer.During=async()=>{
            var users=scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            Assert.True((await users.RemoveFromRoleAsync((await users.FindByIdAsync(actor.Id))!,"SuperAdmin")).Succeeded);
        };
        var service=new AdminSummaryService(scope.ServiceProvider.GetRequiredService<AdminStatisticsService>(),
            scope.ServiceProvider.GetRequiredService<ApplicationDbContext>(),writer,TimeProvider.System);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>service.GenerateAsync(actor.Id,new(2026,1,1),new(2026,1,31),StatisticsPeriod.Day));
    }
    [SkippableTheory]
    [InlineData("fr")]
    [InlineData("en")]
    [InlineData("es")]
    public async Task Ollama_local_produit_une_synthese_sur_des_agregats_fictifs(string culture)
    {
        Skip.If(Environment.GetEnvironmentVariable("SLEEPTRACK_TEST_ADMIN_OLLAMA") != "1", "Ollama local requis, essai explicite seulement.");
        using var client = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
        var writer = new LocalAdminSummaryWriter(client, Options.Create(new LocalAiOptions { Provider="Ollama" }));
        var previous = System.Globalization.CultureInfo.CurrentUICulture;
        System.Globalization.CultureInfo.CurrentUICulture = System.Globalization.CultureInfo.GetCultureInfo(culture);
        try
        {
            var summary = await writer.WriteAsync(Input, default);
            Assert.InRange(summary.Length,1,1200);
            Assert.True(LocalAdminSummaryWriter.KnownFigures(summary, Input));
        }
        finally { System.Globalization.CultureInfo.CurrentUICulture = previous; }
    }
    [Fact]
    public async Task Annulation_appelant_et_timeout_restent_distincts()
    {
        using var handler=new Handler(async(_,ct)=>{ await Task.Delay(Timeout.Infinite,ct); return new(HttpStatusCode.OK); });
        using var client=new HttpClient(handler){Timeout=Timeout.InfiniteTimeSpan};
        var writer=new LocalAdminSummaryWriter(client,Options.Create(new LocalAiOptions {Provider="Ollama",TimeoutSeconds=1}));
        await Assert.ThrowsAsync<TimeoutException>(()=>writer.WriteAsync(Input,default));
        using var cancellation=new CancellationTokenSource();cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(()=>writer.WriteAsync(Input,cancellation.Token));
    }

    private static AdminSummaryInput Input => new(new(2026,1,1),new(2026,1,31),new(2025,12,1),new(2025,12,31),
        [new("Registered accounts",12,10,true,true)]);
    private sealed class Handler(Func<HttpRequestMessage,CancellationToken,Task<HttpResponseMessage>> send) : HttpMessageHandler
    { protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken ct)=>send(request,ct); }

    [Theory]
    [InlineData("{\"summary\":\"12 comptes, une hausse de 20%.\"}",true)]
    [InlineData("{\"summary\":\"Du 2026-01-01 au 2026-01-31 : 12 comptes.\"}",true)]
    [InlineData("{\"summary\":\"Au 2030-01-01 : 12 comptes.\"}",false)]
    [InlineData("{\"summary\":\"999 comptes.\"}",false)]
    [InlineData("{\"summary\":\"<script>12</script>\"}",false)]
    [InlineData("{\"summary\":\"\"}",false)]
    [InlineData("{\"summary\":\"12 comptes\",\"extra\":true}",false)]
    [InlineData("not-json",false)]
    public async Task Contrat_ollama_et_reponses_invalides(string content,bool valid)
    {
        using var handler=new Handler(async(request,ct)=>{
            using var json=JsonDocument.Parse(await request.Content!.ReadAsStringAsync(ct));
            var root=json.RootElement;
            Assert.False(root.TryGetProperty("tools",out _));
            Assert.False(root.GetProperty("stream").GetBoolean());
            using var data=JsonDocument.Parse(root.GetProperty("messages")[1].GetProperty("content").GetString()!);
            Assert.Equal(new[]{"from","to","previousFrom","previousTo","metrics"},data.RootElement.EnumerateObject().Select(p=>p.Name));
            return new(HttpStatusCode.OK){Content=new StringContent(JsonSerializer.Serialize(new {done=true,done_reason="stop",message=new {content}}))};
        });
        using var http=new HttpClient(handler);
        var writer=new LocalAdminSummaryWriter(http,Options.Create(new LocalAiOptions {Provider="Ollama"}));
        if(valid) Assert.Contains("12",await writer.WriteAsync(Input,default));
        else await Assert.ThrowsAsync<InvalidOperationException>(()=>writer.WriteAsync(Input,default));
    }
    [Fact]
    public async Task Fournisseur_desactive_ne_contacte_pas_ollama()
    {
        using var handler=new Handler((_,_)=>throw new Exception("Aucun appel attendu"));
        using var http=new HttpClient(handler);
        var writer=new LocalAdminSummaryWriter(http,Options.Create(new LocalAiOptions {Provider="Disabled"}));
        await Assert.ThrowsAsync<InvalidOperationException>(()=>writer.WriteAsync(Input,default));
    }
}
