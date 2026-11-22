// Contexte EF des tests sur SQLite en mémoire : même modèle que l'app, sauf TargetSleepHours stocké en REAL.
// SQLite range les decimal en texte, et le CHECK « TargetSleepHours <= 24 » comparerait alors du texte à un nombre.
using Microsoft.EntityFrameworkCore;
using sleeptracker.Data;
using sleeptracker.Models;

namespace sleeptracker.Tests.Scoring;

internal sealed class SqliteApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
    : ApplicationDbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.Entity<AppUser>().Property(u => u.TargetSleepHours).HasConversion<double>();
    }
}
