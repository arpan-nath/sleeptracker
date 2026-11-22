// Services/Scoring/SleepDataChangeHandler.cs — après un changement de nuit ou d'habitudes : recalcul des scores
// (ISleepScoreService), puis notification (IScoreNotifier). Appelé par les services de suivi, jamais par les contrôleurs.
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using sleeptracker.DTOs.Scoring;
using sleeptracker.Models;

namespace sleeptracker.Services.Scoring;

public sealed class SleepDataChangeHandler(
    ISleepScoreService scores,
    IScoreNotifier notifier,
    IOptions<ScoringOptions> options,
    TimeProvider time,
    ILogger<SleepDataChangeHandler> logger) : ISleepDataChangeHandler
{
    public async Task HandleAsync(string userId, IReadOnlyCollection<DateOnly> dates, CancellationToken cancellationToken = default)
    {
        var touched = dates.Distinct().Order().ToList();
        if (touched.Count == 0)
            return;

        IReadOnlyList<SleepScore> current;
        try
        {
            await ComputeWithOneRetryAsync(userId, touched, cancellationToken);

            // Scores que le recalcul a pu changer : chaque date touchée et les jours suivants dont la régularité en dépend
            var span = options.Value.Routine.WindowDays - 1;
            current = await scores.GetScoresAsync(userId, touched[0], touched[^1].AddDays(span), cancellationToken);
            current = current.Where(s => touched.Any(d => s.Date >= d && s.Date <= d.AddDays(span))).ToList();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // La nuit ou la journée est déjà enregistrée : l'utilisateur ne doit pas voir d'erreur pour autant.
            // Le score sera recalculé au prochain changement, ou par le recalcul complet (administration).
            logger.LogError(ex, "Recalcul du score impossible après un changement de suivi.");
            return;
        }

        var now = time.GetUtcNow();
        var messages = touched
            .Where(d => current.All(s => s.Date != d))
            .Select(d => new ScoreUpdatedMessage(d, null, null, null, null, null, now))
            .Concat(current.Select(s => new ScoreUpdatedMessage(
                s.Date, s.TotalScore, s.DurationScore, s.QualityScore, s.RoutineScore, HabitScoreOrNull(s), now)))
            .OrderBy(m => m.Date)
            .ToList();

        try
        {
            await notifier.ScoreUpdatedAsync(userId, messages, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Les scores sont enregistrés : une page ouverte les verra au prochain chargement.
            logger.LogWarning(ex, "Notification des scores recalculés impossible.");
        }
    }

    // Sans journée d'habitudes à cette date, SleepScore.HabitScore vaut 0 avec habitScoreAvailable = false dans le détail :
    // le message porte alors null, pour qu'aucune page n'affiche ce 0 comme un vrai score d'habitudes.
    private int? HabitScoreOrNull(SleepScore score)
    {
        try
        {
            var habits = JsonSerializer.Deserialize<ScoreDetails>(score.ComponentsJson, ScoreDetails.JsonOptions)?.Habits;
            return habits is { HabitScoreAvailable: false } ? null : score.HabitScore;
        }
        catch (JsonException ex)
        {
            logger.LogWarning(ex, "Détail du score illisible pour la nuit du {Date}.", score.Date);
            return score.HabitScore;
        }
    }

    // Deux requêtes simultanées (deux onglets) peuvent insérer le même score : la seconde heurte l'index unique
    // (UserId, Date). Ses changements non enregistrés sont déjà annulés par le service : un nouvel essai relit
    // la base (le score existe alors) et le met à jour avec les données les plus récentes.
    private async Task ComputeWithOneRetryAsync(string userId, IReadOnlyList<DateOnly> dates, CancellationToken cancellationToken)
    {
        try
        {
            foreach (var date in dates)
                await scores.ComputeAndSaveAsync(userId, date, cancellationToken);
        }
        catch (DbUpdateException ex)
        {
            logger.LogInformation(ex, "Enregistrement du score refusé (modification simultanée) : nouvel essai.");
            foreach (var date in dates)
                await scores.ComputeAndSaveAsync(userId, date, cancellationToken);
        }
    }
}
