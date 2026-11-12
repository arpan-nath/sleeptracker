// Services/FakeSleepTrackingService.cs — données d'exemple en mémoire (celles du template sleept-tracker/)
// TODO (#13) : remplacer par un service EF (ApplicationDbContext.SleepEntries, filtré par UserId).
// TODO (#14) : le score de la nuit viendra du service de calcul du Score de Sommeil.
using sleeptracker.Models.ViewModels.Tracking;

namespace sleeptracker.Services;

public class FakeSleepTrackingService : ISleepTrackingService
{
    private const int MinutesPerAwakening = 5;
    private const int MinutesPerDay = 24 * 60;
    // TODO (#13) : lire AppUser.TargetSleepHours de l'utilisateur connecté.
    private const decimal TargetSleepHours = 8m;

    private sealed record Night(
        int Id, DateOnly Date, TimeOnly Bedtime, TimeOnly WakeTime, int SleepOnsetMinutes, int Awakenings,
        int QualityRating, int RefreshmentRating, string? Notes, int? TotalScore);

    private readonly Lock _lock = new();
    private int _nextId = 5;
    private readonly List<Night> _nights =
    [
        new(4, new DateOnly(2026, 10, 26), new TimeOnly(22, 45), new TimeOnly(6, 30), 15, 1, 8, 7, "Bonne nuit, rêve agréable.", 82),
        new(3, new DateOnly(2026, 10, 25), new TimeOnly(23, 15), new TimeOnly(7, 0), 35, 2, 6, 5, "Un peu difficile à m’endormir.", 64),
        new(2, new DateOnly(2026, 10, 24), new TimeOnly(22, 0), new TimeOnly(6, 0), 10, 0, 10, 9, "Parfait ! Réveil naturel.", 93),
        new(1, new DateOnly(2026, 10, 23), new TimeOnly(0, 0), new TimeOnly(7, 30), 25, 1, 6, 4, "Couché trop tard, écran avant de dormir.", 61)
    ];

    public Task<IReadOnlyList<SleepEntryViewModel>> GetEntriesAsync(string userId)
    {
        lock (_lock)
        {
            IReadOnlyList<SleepEntryViewModel> entries =
                _nights.OrderByDescending(n => n.Date).Select(ToViewModel).ToList();
            return Task.FromResult(entries);
        }
    }

    public Task<SleepEntryViewModel?> GetEntryAsync(string userId, int id)
    {
        lock (_lock)
        {
            var night = _nights.FirstOrDefault(n => n.Id == id);
            return Task.FromResult(night is null ? null : ToViewModel(night));
        }
    }

    public Task<SleepEntrySaveResult> SaveAsync(string userId, SleepEntryInputModel input)
    {
        var date = input.Date!.Value;
        var bedtime = input.Bedtime!.Value;
        var wakeTime = input.WakeTime!.Value;
        var onset = input.SleepOnsetMinutes!.Value;
        var awakenings = input.Awakenings!.Value;

        if (ActualSleepMinutes(bedtime, wakeTime, onset, awakenings) <= 0)
            return Task.FromResult(SleepEntrySaveResult.InvalidDuration);

        lock (_lock)
        {
            if (_nights.Any(n => n.Date == date && n.Id != input.Id))
                return Task.FromResult(SleepEntrySaveResult.DuplicateDate);

            var index = input.Id is null ? -1 : _nights.FindIndex(n => n.Id == input.Id);
            if (input.Id is not null && index < 0)
                return Task.FromResult(SleepEntrySaveResult.NotFound);

            // Le score est remis à « pas encore calculé » : le faux service ne calcule aucun score.
            var night = new Night(input.Id ?? _nextId++, date, bedtime, wakeTime, onset, awakenings,
                input.QualityRating!.Value, input.RefreshmentRating!.Value,
                string.IsNullOrWhiteSpace(input.Notes) ? null : input.Notes.Trim(), TotalScore: null);

            if (index < 0) _nights.Add(night);
            else _nights[index] = night;
            return Task.FromResult(SleepEntrySaveResult.Saved);
        }
    }

    public Task<bool> DeleteAsync(string userId, int id)
    {
        lock (_lock)
        {
            return Task.FromResult(_nights.RemoveAll(n => n.Id == id) > 0);
        }
    }

    public Task<SleepDurationViewModel> CalculateDurationAsync(
        string userId, TimeOnly bedtime, TimeOnly wakeTime, int sleepOnsetMinutes, int awakenings)
    {
        var actual = ActualSleepMinutes(bedtime, wakeTime, sleepOnsetMinutes, awakenings);
        var target = (int)Math.Round(TargetSleepHours * 60);
        return Task.FromResult(new SleepDurationViewModel
        {
            TimeInBedMinutes = TimeInBedMinutes(bedtime, wakeTime),
            SleepOnsetMinutes = sleepOnsetMinutes,
            Awakenings = awakenings,
            MinutesPerAwakening = MinutesPerAwakening,
            ActualSleepMinutes = actual,
            TargetMinutes = target,
            GapMinutes = actual - target
        });
    }

    // Un lever plus tôt que le coucher (ou égal) veut dire « le lendemain ».
    private static int TimeInBedMinutes(TimeOnly bedtime, TimeOnly wakeTime)
    {
        var minutes = (int)(wakeTime - bedtime).TotalMinutes;
        return minutes <= 0 ? minutes + MinutesPerDay : minutes;
    }

    private static int ActualSleepMinutes(TimeOnly bedtime, TimeOnly wakeTime, int onset, int awakenings) =>
        TimeInBedMinutes(bedtime, wakeTime) - onset - awakenings * MinutesPerAwakening;

    private static SleepEntryViewModel ToViewModel(Night n) => new()
    {
        Id = n.Id,
        Date = n.Date,
        Bedtime = n.Bedtime,
        WakeTime = n.WakeTime,
        SleepOnsetMinutes = n.SleepOnsetMinutes,
        Awakenings = n.Awakenings,
        QualityRating = n.QualityRating,
        RefreshmentRating = n.RefreshmentRating,
        Notes = n.Notes,
        ActualSleepMinutes = ActualSleepMinutes(n.Bedtime, n.WakeTime, n.SleepOnsetMinutes, n.Awakenings),
        TotalScore = n.TotalScore
    };
}
