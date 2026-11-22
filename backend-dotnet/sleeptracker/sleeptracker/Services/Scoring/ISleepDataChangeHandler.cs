// Services/Scoring/ISleepDataChangeHandler.cs — point unique appelé après chaque création, modification ou
// suppression d'une nuit (SleepEntry) ou d'une journée d'habitudes (HabitEntry).
namespace sleeptracker.Services.Scoring;

public interface ISleepDataChangeHandler
{
    /// <summary>
    /// Recalcule et enregistre le score de chaque date touchée (avec la cascade de régularité des jours suivants),
    /// puis prévient l'utilisateur. Pour une entrée dont la date a changé, passer l'ancienne et la nouvelle date.
    /// </summary>
    Task HandleAsync(string userId, IReadOnlyCollection<DateOnly> dates, CancellationToken cancellationToken = default);
}
