using System.Security.Claims;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using sleeptracker.Data;
using sleeptracker.Enums;
using sleeptracker.Models;
using sleeptracker.Services;
using sleeptracker.Tests.Scoring;

namespace sleeptracker.Tests.Admin;

public sealed class AdminOverviewTests : IDisposable
{
    private readonly SqliteConnection connection = new("DataSource=:memory:");
    private readonly ApplicationDbContext db;
    private readonly AdminOverviewService service;

    public AdminOverviewTests()
    {
        connection.Open();
        db = new SqliteApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(connection).Options);
        db.Database.EnsureCreated();
        service = new(db);
    }

    [Fact]
    public async Task Base_vide_retourne_des_zeros()
    {
        var result = await service.GetAsync();
        Assert.Equal((0L, 0L, 0L), (result.Registrations, result.GeneratedReports, result.SoldCredits));
    }

    [Fact]
    public async Task Compte_les_rapports_et_achats_y_compris_anonymises_sans_dons_ni_depenses()
    {
        db.Users.Add(new AppUser { Id = "demo", DateOfBirth = new(2000, 1, 1),
            Goal = "Test", Timezone = "America/Toronto", TargetSleepHours = 8 });
        db.Reports.Add(new Report { UserId = "demo", DateRangeStart = new(2026, 11, 1),
            DateRangeEnd = new(2026, 11, 7), ScoresJson = "{}", RecommendationsJson = "{}" });
        db.CreditTransactions.AddRange(
            new CreditTransaction { UserId = "demo", Type = CreditTransactionType.Purchase, Amount = 30, Balance = 30, ReferenceId = "achat" },
            new CreditTransaction { UserId = null, Type = CreditTransactionType.Purchase, Amount = 30, Balance = 30, ReferenceId = "anonyme" },
            new CreditTransaction { UserId = "demo", Type = CreditTransactionType.FreeGrant, Amount = 10, Balance = 40, ReferenceId = "don" },
            new CreditTransaction { UserId = "demo", Type = CreditTransactionType.Spend, Amount = -1, Balance = 39, ReferenceId = "rapport" });
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        var result = await service.GetAsync();
        Assert.Equal((1L, 1L, 60L), (result.Registrations, result.GeneratedReports, result.SoldCredits));
        Assert.Empty(db.ChangeTracker.Entries());
    }

    [Fact]
    public async Task Annulation_propagee()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => service.GetAsync(cancellation.Token));
    }

    [Theory]
    [InlineData("SuperAdmin")]
    [InlineData("GestionnaireAdministrateur")]
    [InlineData("AdminUtilisateur")]
    [InlineData("AdminMateriel")]
    [InlineData("AdminArticle")]
    public void Cinq_roles_acceptes(string role) =>
        Assert.True(AdminAccess.IsAllowed(new(new ClaimsIdentity([new(ClaimTypes.Role, role)], "test"))));

    [Fact]
    public void Utilisateur_ordinaire_et_anonyme_refuses()
    {
        Assert.False(AdminAccess.IsAllowed(new(new ClaimsIdentity([new(ClaimTypes.Role, "User")], "test"))));
        Assert.False(AdminAccess.IsAllowed(new(new ClaimsIdentity([new(ClaimTypes.Role, "SuperAdmin")]))));
    }

    public void Dispose() { db.Dispose(); connection.Dispose(); }
}
