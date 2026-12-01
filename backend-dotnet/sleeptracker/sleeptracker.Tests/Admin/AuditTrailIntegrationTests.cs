using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System.Text.Json;
using sleeptracker.Data;
using sleeptracker.DTOs.Articles;
using sleeptracker.DTOs.Equipment;
using sleeptracker.Enums;
using sleeptracker.Services;
using sleeptracker.Tests.Api;
using sleeptracker.Tests.Support;

namespace sleeptracker.Tests.Admin;

public sealed class AuditTrailIntegrationTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Connexion_et_deconnexion_identifient_acteur_sans_secret()
    {
        var actor = await TestAccounts.CreateAsync(factory, "User");
        using var client = await TestAccounts.LoginAsync(factory, actor);
        var html = await client.GetStringAsync("/Identity/Account/Logout");
        await client.PostAsync("/Identity/Account/Logout", new FormUrlEncodedContent(new Dictionary<string, string>
        { ["__RequestVerificationToken"] = TestAccounts.Token(html) }));
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var entries = await db.AuditLogs.Where(a => a.PerformedByUserId == actor.Id).OrderBy(a => a.Id).ToListAsync();
        Assert.Equal(new[] { AuditAction.Login, AuditAction.Logout }, entries.Select(a => a.Action));
        Assert.All(entries, a => { Assert.Null(a.Details); Assert.Null(a.IpAddress); });
    }

    [Fact]
    public async Task Article_journalise_succes_et_ignore_validation_et_publication_repetee()
    {
        var actor = await TestAccounts.CreateAsync(factory, "AdminArticle");
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var service = scope.ServiceProvider.GetRequiredService<IAdminArticleService>();
        var slug = "audit-" + Guid.NewGuid().ToString("N");
        var command = new SaveArticleCommand(null, "Titre", slug, 1, "Résumé confidentiel", "Contenu confidentiel", null, []);
        await service.SaveAsync(actor.Id, command with { Title = "" });
        Assert.Empty(await db.AuditLogs.Where(a => a.PerformedByUserId == actor.Id).ToListAsync());
        await service.SaveAsync(actor.Id, command);
        var id = await db.Articles.Where(a => a.Slug == slug).Select(a => a.Id).SingleAsync();
        await service.SetPublishedAsync(id, true, actorId: actor.Id);
        await service.SetPublishedAsync(id, true, actorId: actor.Id);
        await service.DeleteAsync(id, actorId: actor.Id);
        var entries = await db.AuditLogs.Where(a => a.PerformedByUserId == actor.Id).OrderBy(a => a.Id).ToListAsync();
        Assert.Equal(new[] { AuditAction.CreateArticle, AuditAction.PublishArticle, AuditAction.DeleteArticle }, entries.Select(a => a.Action));
        using var details = JsonDocument.Parse(entries[0].Details!);
        Assert.Equal(id, details.RootElement.GetProperty("ArticleId").GetInt32());
        Assert.All(entries, a => Assert.DoesNotContain("confidentiel", a.Details ?? ""));
    }

    [Fact]
    public async Task Creation_de_materiel_journalise_l_identifiant_enregistre()
    {
        var actor = await TestAccounts.CreateAsync(factory, "AdminMateriel");
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var equipment = scope.ServiceProvider.GetRequiredService<IAdminEquipmentService>();
        var category = await db.EquipmentCategories.Select(c => c.Id).FirstAsync();
        var name = $"Matériel {Guid.NewGuid():N}";
        var command = new SaveEquipmentCommand(null, name, "Description", null, "https://example.com", category, 0);
        Assert.Equal(EquipmentSaveStatus.Saved, (await equipment.SaveAsync(command, actorId: actor.Id)).Status);
        var id = await db.Equipment.Where(e => e.Name == name).Select(e => e.Id).SingleAsync();
        var entry = await db.AuditLogs.SingleAsync(a => a.PerformedByUserId == actor.Id && a.Action == AuditAction.CreateEquipment);
        using var details = JsonDocument.Parse(entry.Details!);
        Assert.Equal(id, details.RootElement.GetProperty("EquipmentId").GetInt32());
    }
}
