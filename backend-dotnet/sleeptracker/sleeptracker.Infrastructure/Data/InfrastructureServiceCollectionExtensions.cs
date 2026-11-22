// Data/InfrastructureServiceCollectionExtensions.cs — enregistrements d'Infrastructure (DbContext et services qui
// touchent la base), appelés une fois par Program.cs. Les options du score et le calculateur (Domain) restent dans Program.cs.
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using sleeptracker.Services;
using sleeptracker.Services.Scoring;

namespace sleeptracker.Data;

public static class InfrastructureServiceCollectionExtensions
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        // Aucune chaîne de connexion dans le dépôt : chaque développeur met la sienne dans ses user-secrets,
        // lus seulement en environnement Development (voir documentation/setup-base-de-donnees.md).
        var connectionString = configuration.GetConnectionString("DefaultConnection");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "Chaîne de connexion 'DefaultConnection' introuvable. Configurer la base locale en suivant " +
                "documentation/setup-base-de-donnees.md (Docker + dotnet user-secrets).");
        }
        services.AddDbContext<ApplicationDbContext>(options =>
            options.UseSqlServer(connectionString));

        // Services métier (EF Core, filtrés par utilisateur)
        services.AddScoped<ISleepTrackingService, SleepTrackingService>();
        services.AddScoped<IHabitService, HabitService>();
        services.AddSingleton(TimeProvider.System);
        services.AddScoped<IUserClock, UserClock>();
        // TODO (#14) : service pas encore appelé par les contrôleurs (suivi du sommeil, habitudes, tableau de bord).
        services.AddScoped<ISleepScoreService, SleepScoreService>();

        return services;
    }
}
