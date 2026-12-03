using Microsoft.AspNetCore.DataProtection;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using sleeptracker.Data;
using sleeptracker.Enums;
using sleeptracker.Models;
using sleeptracker.Services;
using sleeptracker.Tests.Scoring;

namespace sleeptracker.Tests.Credits;

public sealed class CreditServiceTests : IDisposable
{
    private readonly SqliteConnection connection = new("DataSource=:memory:");
    private readonly ApplicationDbContext db;
    private readonly ICreditService service;
    private static readonly DateTime Now = new(2026, 11, 26, 12, 0, 0, DateTimeKind.Utc);

    public CreditServiceTests()
    {
        connection.Open();
        db = new SqliteApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(connection).Options);
        db.Database.EnsureCreated();
        foreach (var id in new[] { "alice", "bob" })
            db.Users.Add(new AppUser { Id = id, Timezone = "America/Toronto", TargetSleepHours = 8,
                Goal = "Test", DateOfBirth = new(2000, 1, 1) });
        db.SaveChanges();
        service = new CreditService(db, new ReferralService(db, new EphemeralDataProtectionProvider(), TimeProvider.System));
    }

    public void Dispose()
    {
        db.Dispose();
        connection.Dispose();
    }

    private static CreditTransaction Transaction(string? user, DateTime date, int amount, int balance,
        CreditTransactionType type = CreditTransactionType.Purchase) => new()
        { UserId = user, CreatedAt = date, Amount = amount, Balance = balance, Type = type, ReferenceId = "test" };

    [Fact]
    public async Task Sans_transaction_le_solde_est_zero_et_historique_vide()
    {
        var result = await service.GetAsync("alice");
        Assert.Equal(0, result.Balance);
        Assert.Empty(result.Transactions);
    }

    [Fact]
    public async Task Historique_isole_et_solde_departage_par_date_puis_identifiant()
    {
        // Insertion désordonnée : le plus grand Id seul ne suffit pas à déterminer le solde.
        var first = Transaction("alice", Now, 30, 40);
        var latest = Transaction("alice", Now, -1, 39, CreditTransactionType.Spend);
        var grant = Transaction("alice", Now.AddDays(-1), 10, 10, CreditTransactionType.FreeGrant);
        db.CreditTransactions.AddRange(first, latest, grant,
            Transaction("bob", Now.AddDays(1), 30, 30), Transaction(null, Now.AddDays(2), 30, 90));
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var result = await service.GetAsync("alice");

        Assert.Equal(39, result.Balance);
        Assert.Equal(new[] { latest.Id, first.Id, grant.Id }, result.Transactions.Select(t => t.Id));
        Assert.Equal(-1, result.Transactions[0].Amount);
        Assert.Equal(CreditTransactionType.Spend, result.Transactions[0].Type);
        Assert.Equal("test", result.Transactions[0].ReferenceId);
        Assert.Empty(db.ChangeTracker.Entries());
        Assert.Equal(30, (await service.GetAsync("bob")).Balance);
    }

    [Fact]
    public async Task Forfait_lu_depuis_la_base_et_masque_apres_retrait()
    {
        var package = await db.CreditPackages.SingleAsync(p => p.IsActive);
        var result = await service.GetAsync("alice");
        var dto = Assert.Single(result.Packages);
        Assert.Equal((package.Id, package.Name, package.Credits, package.PriceUsd),
            (dto.Id, dto.Name, dto.Credits, dto.PriceUsd));
        package.Name = "Forfait modifié";
        await db.SaveChangesAsync();
        Assert.Equal("Forfait modifié", Assert.Single((await service.GetAsync("alice")).Packages).Name);
        package.IsActive = false;
        await db.SaveChangesAsync();
        Assert.Empty((await service.GetAsync("alice")).Packages);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public async Task Identifiant_vide_refuse_avant_la_lecture(string? userId)
    {
        await Assert.ThrowsAnyAsync<ArgumentException>(() => service.GetAsync(userId!));
    }

    [Fact]
    public async Task Requete_annulee_ne_retourne_pas_de_resultat()
    {
        using var source = new CancellationTokenSource();
        source.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => service.GetAsync("alice", source.Token));
    }
}
