// Services/Experiments/ExperimentService.cs — expériences personnelles (évolution #56). Une ligne UserExperiment par
// utilisateur retient l'expérience en cours ou la dernière ; la comparaison est recalculée à chaque lecture à partir
// des SleepScores et des HabitEntries (EF Core, filtré par userId). Simple comparaison de moyennes, sans conclusion.
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using sleeptracker.Data;
using sleeptracker.DTOs.Experiments;
using sleeptracker.Models;
using sleeptracker.Services.Habits;

namespace sleeptracker.Services.Experiments;

public sealed class ExperimentService(ApplicationDbContext db, TimeProvider time, ILogger<ExperimentService> logger)
    : IExperimentService
{
    /// <summary>Période de référence : les 14 jours qui se terminent le jour du lancement (inclus).</summary>
    public const int ReferenceDays = 14;

    /// <summary>Nuits notées nécessaires de chaque côté pour afficher un écart.</summary>
    public const int MinimumNights = 3;

    // Violation d'index unique (SQL Server), comme HabitService
    private static readonly int[] UniqueViolationNumbers = [2601, 2627];

    public async Task<ExperimentsDto> GetAsync(string userId, DateOnly today, CancellationToken cancellationToken = default)
    {
        var row = await db.UserExperiments.AsNoTracking()
            .SingleOrDefaultAsync(x => x.UserId == userId, cancellationToken);

        return new ExperimentsDto
        {
            Catalog = ExperimentCatalog.All.Select(e => new ExperimentDefinitionDto(e.Key, e.DurationNights)).ToList(),
            Current = row is null ? null : await DescribeAsync(userId, row, today, cancellationToken),
            MinimumNights = MinimumNights,
            ReferenceDays = ReferenceDays
        };
    }

    public async Task<ExperimentStartResult> StartAsync(
        string userId, string? key, DateOnly today, CancellationToken cancellationToken = default)
    {
        var definition = ExperimentCatalog.Find(key);
        if (definition is null)
            return ExperimentStartResult.UnknownExperiment;

        var row = await db.UserExperiments.AsNoTracking().SingleOrDefaultAsync(x => x.UserId == userId, cancellationToken);
        if (row is not null && IsRunning(row, today))
            return ExperimentStartResult.AlreadyRunning;

        var now = time.GetUtcNow().UtcDateTime;
        if (row is not null)
        {
            // La dernière expérience terminée ou arrêtée est remplacée : seule la plus récente est retenue. Mise à jour
            // conditionnelle (même ligne que celle lue) : de deux lancements simultanés, un seul l'emporte.
            var replaced = await db.UserExperiments
                .Where(x => x.Id == row.Id && x.UserId == userId && x.ExperimentKey == row.ExperimentKey
                            && x.StartDate == row.StartDate && x.StoppedOn == row.StoppedOn && x.CreatedAt == row.CreatedAt)
                .ExecuteUpdateAsync(u => u
                    .SetProperty(x => x.ExperimentKey, definition.Key)
                    .SetProperty(x => x.StartDate, today)
                    .SetProperty(x => x.StoppedOn, (DateOnly?)null)
                    .SetProperty(x => x.CreatedAt, now), cancellationToken);
            return replaced == 1 ? ExperimentStartResult.Started : ExperimentStartResult.AlreadyRunning;
        }

        db.UserExperiments.Add(new UserExperiment
        {
            UserId = userId, ExperimentKey = definition.Key, StartDate = today, CreatedAt = now
        });
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: var n } && UniqueViolationNumbers.Contains(n))
        {
            // Deux premiers lancements simultanés (double clic, deux onglets) : l'index unique sur UserId garde le premier
            logger.LogInformation("Expérience déjà créée par une autre requête pour l'utilisateur {UserId}.", userId);
            db.ChangeTracker.Clear();
            return ExperimentStartResult.AlreadyRunning;
        }

        return ExperimentStartResult.Started;
    }

    public async Task<bool> StopAsync(
        string userId, string? key, DateOnly startDate, DateOnly today, CancellationToken cancellationToken = default)
    {
        var row = await db.UserExperiments.AsNoTracking().SingleOrDefaultAsync(x => x.UserId == userId, cancellationToken);
        if (row is null || row.ExperimentKey != key || row.StartDate != startDate || !IsRunning(row, today))
            return false;

        // Un changement de fuseau vers l'ouest le jour du lancement ne doit pas enregistrer un arrêt avant StartDate
        var stoppedOn = Max(today, row.StartDate);
        // Conditionnelle : une expérience arrêtée puis remplacée entre-temps (autre onglet) n'est pas touchée
        return await db.UserExperiments
            .Where(x => x.Id == row.Id && x.UserId == userId && x.ExperimentKey == key
                        && x.StartDate == startDate && x.StoppedOn == null && x.CreatedAt == row.CreatedAt)
            .ExecuteUpdateAsync(u => u.SetProperty(x => x.StoppedOn, stoppedOn), cancellationToken) == 1;
    }

    /// <summary>En cours : ni arrêtée, ni arrivée à sa dernière nuit. Une clé retirée du catalogue ne bloque rien.</summary>
    private static bool IsRunning(UserExperiment row, DateOnly today) =>
        row.StoppedOn is null
        && ExperimentCatalog.Find(row.ExperimentKey) is { } definition
        && today < LastNight(row.StartDate, definition);

    private static DateOnly LastNight(DateOnly start, ExperimentDefinition definition) =>
        start.AddDays(definition.DurationNights);

    private async Task<CurrentExperimentDto?> DescribeAsync(
        string userId, UserExperiment row, DateOnly today, CancellationToken cancellationToken)
    {
        var definition = ExperimentCatalog.Find(row.ExperimentKey);
        if (definition is null)
        {
            logger.LogWarning("Expérience « {Key} » absente du catalogue : elle n'est plus affichée.", row.ExperimentKey);
            return null;
        }

        // Les nuits portent la date du réveil (SleepEntry.Date) : la nuit qui suit le lancement est datée du lendemain
        var firstNight = row.StartDate.AddDays(1);
        var lastNight = LastNight(row.StartDate, definition);
        var status = row.StoppedOn is not null ? ExperimentStatus.Stopped
            : today >= lastNight ? ExperimentStatus.Completed
            : ExperimentStatus.InProgress;
        var end = Min(row.StoppedOn ?? today, lastNight);
        var referenceFrom = row.StartDate.AddDays(-(ReferenceDays - 1));
        // Garde toute la période de référence même si un changement de fuseau ramène « today » avant StartDate
        var scoresTo = Max(row.StartDate, end);

        var scores = await db.SleepScores.AsNoTracking()
            .Where(s => s.UserId == userId && s.Date >= referenceFrom && s.Date <= scoresTo)
            .Select(s => new { s.Date, s.TotalScore })
            .ToListAsync(cancellationToken);

        var before = Average(referenceFrom, row.StartDate, scores.Where(s => s.Date <= row.StartDate).Select(s => s.TotalScore));
        var during = Average(firstNight, end, scores.Where(s => s.Date >= firstNight).Select(s => s.TotalScore));

        // Journées d'habitudes qui précèdent les nuits écoulées (HabitNight), jusqu'à la veille de la dernière.
        // L'expérience commence le soir du lancement : ce jour-là ne compte que pour une consigne du soir (écrans
        // avant le coucher). Pour les autres, la saisie de la journée entière (un verre au midi, du sport le matin)
        // ne dit pas si la consigne a été suivie depuis le lancement.
        var firstHabitDay = definition.CountsLaunchEvening ? row.StartDate : row.StartDate.AddDays(1);
        var lastHabitDay = HabitNight.HabitDayBefore(end);
        var habits = await db.HabitEntries.AsNoTracking()
            .Where(h => h.UserId == userId && h.Date >= firstHabitDay && h.Date <= lastHabitDay)
            .ToListAsync(cancellationToken);

        return new CurrentExperimentDto
        {
            Key = definition.Key,
            Status = status,
            StartDate = row.StartDate,
            StoppedOn = row.StoppedOn,
            DurationNights = definition.DurationNights,
            NightsElapsed = Math.Clamp(end.DayNumber - row.StartDate.DayNumber, 0, definition.DurationNights),
            FirstNight = firstNight,
            LastNight = lastNight,
            Before = before,
            During = during,
            Difference = before.Nights >= MinimumNights && during.Nights >= MinimumNights
                ? during.AverageScore - before.AverageScore
                : null,
            HabitDays = habits.Count,
            HabitDaysFollowed = habits.Count(definition.IsFollowed)
        };
    }

    private static DateOnly Min(DateOnly a, DateOnly b) => a < b ? a : b;
    private static DateOnly Max(DateOnly a, DateOnly b) => a > b ? a : b;

    // Même arrondi que la moyenne du tableau de bord (DashboardService) ; l'écart se calcule sur les moyennes affichées
    private static ScoreAverageDto Average(DateOnly from, DateOnly to, IEnumerable<int> scores)
    {
        var list = scores.ToList();
        return new ScoreAverageDto(from, to, list.Count,
            list.Count == 0 ? null : (int)Math.Round(list.Average(), MidpointRounding.AwayFromZero));
    }
}
