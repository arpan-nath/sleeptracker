// Data/DesignTimeDbContextFactory.cs — contexte EF utilisé par les outils (dotnet ef migrations add / bundle),
// sans démarrer l'app : Program.cs exige une vraie chaîne de connexion, absente dans la CI.
// Chaîne lue dans les variables d'environnement (ConnectionStrings__DefaultConnection) puis les user-secrets ;
// sinon une valeur fictive : créer une migration ou un bundle ne se connecte jamais à la base.
// Le bundle reçoit la vraie chaîne au moment de l'exécution (--connection), voir documentation/deploiement.md.
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace sleeptracker.Data;

public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<ApplicationDbContext>
{
    public const string PlaceholderConnection = "Server=design-time;Database=SleepTracker;Trusted_Connection=False;";

    public ApplicationDbContext CreateDbContext(string[] args)
    {
        var configuration = new ConfigurationBuilder()
            .AddUserSecrets<DesignTimeDbContextFactory>(optional: true)
            .AddEnvironmentVariables()
            .Build();
        var connectionString = configuration.GetConnectionString("DefaultConnection");

        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer(string.IsNullOrWhiteSpace(connectionString) ? PlaceholderConnection : connectionString)
            .Options;
        return new ApplicationDbContext(options);
    }
}
