// Data/Seed/DemoSleepData.cs — nuits, habitudes, scores et expérience personnelle de démonstration pour
// demo@sleeptracker.local (développement seulement, appelé par DatabaseSeeder).
// Conçu pour alimenter immédiatement toutes les vues tout en laissant la journée d'aujourd'hui libre pour la
// démonstration de saisie en direct : 6 nuits déjà présentes sur les 7 derniers jours (hier à J-6), une tendance
// sur 30 jours, une série en cours de 10 jours distincte du record (14 jours), des défis de régularité avec des
// irrégularités réalistes, les 6 liens habitudes → score (≥ 5 nuits de chaque côté) et une expérience en cours.
// Idempotent et non destructif : les dates déjà saisies sur le compte sont conservées telles quelles.
using Microsoft.EntityFrameworkCore;
using sleeptracker.Models;
using sleeptracker.Services;
using sleeptracker.Services.Scoring;

namespace sleeptracker.Data.Seed;

public static class DemoSleepData
{
    private const string DefaultTimeZone = "America/Toronto";

    // Deux courtes coupures créent une série en cours de 10 jours jusqu'à hier (1..10) et un record de 14 jours (13..26).
    private static readonly HashSet<int> MissingSleepOffsets = [11, 12, 27];
    private static readonly HashSet<int> MissingHabitOffsets = [12];

    private enum DayProfile
    {
        ActiveGood,
        CalmModerate,
        StressLateCaffeine,
        SocialAlcoholLate
    }

    private sealed record NightSpec(
        TimeOnly Bedtime, TimeOnly WakeTime, int OnsetMinutes, int Awakenings,
        int Quality, int Refreshment, string Note);

    private sealed record HabitSpec(
        TimeOnly? CaffeineLastTime, int AlcoholDrinks, int ScreenMinutes,
        int ExerciseMinutes, int StressLevel, int NapMinutes, string Note);

    public static async Task SeedAsync(IServiceProvider services, AppUser demo, CancellationToken cancellationToken = default)
    {
        var context = services.GetRequiredService<ApplicationDbContext>();
        var userClock = services.GetRequiredService<IUserClock>();
        var scores = services.GetRequiredService<ISleepScoreService>();
        var time = services.GetRequiredService<TimeProvider>();

        var today = await userClock.GetTodayAsync(demo.Id, cancellationToken);
        var now = time.GetUtcNow().UtcDateTime;
        var zone = string.IsNullOrWhiteSpace(demo.Timezone) ? DefaultTimeZone : demo.Timezone;

        // Dernier samedi (0..6). Aujourd'hui (offset 0) reste libre pour la démo de saisie :
        // si samedi est dans 1..6, l'irrégularité de semaine passe à J-7 ; si aujourd'hui est samedi, l'irrégularité
        // de la semaine est à J-3 et la soirée tardive au samedi précédent (J-7).
        var saturday = today.AddDays(-(((int)today.DayOfWeek - (int)DayOfWeek.Saturday + 7) % 7));
        var satOffset = today.DayNumber - saturday.DayNumber;
        var socialOffset = satOffset >= 1 ? satOffset : 7;
        var stressOffset = satOffset >= 1 ? 7 : 3;

        // Profil de chaque nuit de 1 (hier) à 36 jours en arrière : détermine à la fois la nuit D
        // et les habitudes de la veille D - 1 (HabitNight) pour que les liens habitudes → score soient cohérents.
        var nightProfiles = new Dictionary<int, DayProfile>();
        for (var offset = 1; offset <= 36; offset++)
        {
            if (MissingSleepOffsets.Contains(offset))
                continue;

            nightProfiles[offset] = ProfileForNight(offset, socialOffset, stressOffset);
        }

        var existingSleepDates = (await context.SleepEntries.AsNoTracking()
            .Where(e => e.UserId == demo.Id)
            .Select(e => e.Date)
            .ToListAsync(cancellationToken)).ToHashSet();

        var existingHabitDates = (await context.HabitEntries.AsNoTracking()
            .Where(h => h.UserId == demo.Id)
            .Select(h => h.Date)
            .ToListAsync(cancellationToken)).ToHashSet();

        var addedAny = false;

        foreach (var (offset, profile) in nightProfiles.OrderByDescending(pair => pair.Key))
        {
            var date = today.AddDays(-offset);
            if (existingSleepDates.Contains(date))
                continue;

            var spec = BuildNight(offset, profile);
            var recordedAt = date.ToDateTime(spec.WakeTime, DateTimeKind.Utc).AddMinutes(20);
            context.SleepEntries.Add(new SleepEntry
            {
                UserId = demo.Id,
                Date = date,
                RecordedTimeZoneId = zone,
                Bedtime = spec.Bedtime,
                WakeTime = spec.WakeTime,
                SleepOnsetMinutes = spec.OnsetMinutes,
                Awakenings = spec.Awakenings,
                QualityRating = spec.Quality,
                RefreshmentRating = spec.Refreshment,
                Notes = spec.Note,
                CreatedAt = recordedAt < now ? recordedAt : now
            });
            addedAny = true;
        }

        // Journées d'habitudes : 1..37 (sans le trou 12). Aujourd'hui (0) reste libre pour la démonstration de saisie,
        // tandis que la veille de chaque nuit (dont hier) est déjà renseignée.
        for (var habitOffset = 37; habitOffset >= 1; habitOffset--)
        {
            if (MissingHabitOffsets.Contains(habitOffset))
                continue;

            var date = today.AddDays(-habitOffset);
            if (existingHabitDates.Contains(date))
                continue;

            // Une journée d'habitudes D précède la nuit D + 1 (offset habitOffset - 1).
            var nextNightOffset = habitOffset - 1;
            var profile = nextNightOffset >= 1 && nightProfiles.TryGetValue(nextNightOffset, out var p)
                ? p
                : (habitOffset == 1 ? DayProfile.ActiveGood : DayProfile.CalmModerate);

            // Pour l'expérience « no-screens » lancée il y a 5 jours (soirs 5..2), les soirs normaux sont sans écran.
            var inNoScreensExperiment = habitOffset is >= 2 and <= 5;
            var spec = BuildHabit(habitOffset, profile, inNoScreensExperiment);

            context.HabitEntries.Add(new HabitEntry
            {
                UserId = demo.Id,
                Date = date,
                RecordedTimeZoneId = zone,
                CaffeineLastTime = spec.CaffeineLastTime,
                AlcoholDrinks = spec.AlcoholDrinks,
                ScreenMinutesBeforeBed = spec.ScreenMinutes,
                ExerciseMinutes = spec.ExerciseMinutes,
                StressLevel = spec.StressLevel,
                NapMinutes = spec.NapMinutes,
                Notes = spec.Note
            });
            addedAny = true;
        }

        // Expérience personnelle en cours (5 nuits écoulées sur 7, dont 4 déjà saisies) pour illustrer avant / pendant.
        if (!await context.UserExperiments.AnyAsync(x => x.UserId == demo.Id, cancellationToken))
        {
            context.UserExperiments.Add(new UserExperiment
            {
                UserId = demo.Id,
                ExperimentKey = "no-screens",
                StartDate = today.AddDays(-5),
                StoppedOn = null,
                CreatedAt = now.AddDays(-5)
            });
            addedAny = true;
        }

        if (addedAny)
            await context.SaveChangesAsync(cancellationToken);

        // Recalcule tous les scores si de nouvelles données ont été ajoutées ou s'il manque un score.
        var totalNights = await context.SleepEntries.CountAsync(e => e.UserId == demo.Id, cancellationToken);
        var totalScores = await context.SleepScores.CountAsync(s => s.UserId == demo.Id, cancellationToken);
        if (addedAny || totalScores < totalNights)
            await scores.RecalculateAllAsync(demo.Id, cancellationToken);
    }

    private static DayProfile ProfileForNight(int offset, int socialOffset, int stressOffset)
    {
        if (offset == socialOffset)
            return DayProfile.SocialAlcoholLate;
        if (offset == stressOffset)
            return DayProfile.StressLateCaffeine;

        // Dans les 14 derniers jours (1..13), les autres nuits restent régulières pour ancrer la plage habituelle.
        if (offset <= 13)
            return offset % 4 == 2 ? DayProfile.CalmModerate : DayProfile.ActiveGood;

        // Historique antérieur (14..36) : alternance réaliste de semaines stables et de quelques irrégularités.
        return offset switch
        {
            15 or 20 or 25 or 30 or 34 => DayProfile.StressLateCaffeine,
            14 or 19 or 23 or 29 or 33 => DayProfile.SocialAlcoholLate,
            17 or 22 or 28 or 32 => DayProfile.CalmModerate,
            _ => DayProfile.ActiveGood
        };
    }

    private static NightSpec BuildNight(int offset, DayProfile profile) => profile switch
    {
        DayProfile.ActiveGood => (offset % 3) switch
        {
            0 => new(new(22, 50), new(6, 55), 10, 0, 9, 9, "Coucher régulier après lecture, réveil reposé."),
            1 => new(new(22, 55), new(7, 0), 12, 1, 8, 8, "Bonne nuit complète et rythme stable."),
            _ => new(new(23, 5), new(7, 5), 15, 0, 9, 8, "Endormissement rapide, sommeil profond.")
        },
        DayProfile.CalmModerate => (offset % 2) switch
        {
            0 => new(new(23, 0), new(7, 0), 15, 1, 8, 7, "Nuit correcte avec un court réveil."),
            _ => new(new(22, 45), new(6, 50), 18, 1, 7, 7, "Rythme respecté malgré un peu de fatigue en soirée.")
        },
        DayProfile.StressLateCaffeine => (offset % 2) switch
        {
            0 => new(new(23, 55), new(6, 10), 35, 3, 5, 4, "Journée stressante, endormissement difficile et plusieurs réveils."),
            _ => new(new(0, 10), new(6, 20), 40, 2, 5, 5, "Coucher tardif après du café en fin d’après-midi, nuit trop courte.")
        },
        _ => (offset % 2) switch
        {
            0 => new(new(0, 35), new(8, 5), 35, 3, 5, 5, "Soirée entre amis, coucher tardif et sommeil fragmenté."),
            _ => new(new(0, 25), new(7, 55), 35, 3, 6, 5, "Horaire irrégulier de fin de semaine, réveil décalé et peu reposant.")
        }
    };

    private static HabitSpec BuildHabit(int habitOffset, DayProfile nextNightProfile, bool inNoScreensExperiment) =>
        nextNightProfile switch
        {
            DayProfile.ActiveGood => new(
                CaffeineLastTime: habitOffset % 4 == 0 ? null : new(10 + habitOffset % 3, 30),
                AlcoholDrinks: 0,
                ScreenMinutes: inNoScreensExperiment ? 0 : (habitOffset % 2 == 0 ? 0 : 15),
                ExerciseMinutes: 35 + (habitOffset % 3) * 10,
                StressLevel: 2 + habitOffset % 2,
                NapMinutes: 0,
                Note: inNoScreensExperiment
                    ? "Soirée sans écran et bonne séance d’activité physique."
                    : "Journée active, peu d’écrans avant le coucher."),

            DayProfile.CalmModerate => new(
                CaffeineLastTime: new(13, 0),
                AlcoholDrinks: 0,
                ScreenMinutes: inNoScreensExperiment ? 0 : 20,
                ExerciseMinutes: 15,
                StressLevel: 4,
                NapMinutes: habitOffset % 2 == 0 ? 20 : 0,
                Note: "Journée calme, marche légère et dernier café à midi."),

            DayProfile.StressLateCaffeine => new(
                CaffeineLastTime: new(16, habitOffset % 2 == 0 ? 30 : 0),
                AlcoholDrinks: 0,
                ScreenMinutes: 65 + (habitOffset % 2) * 10,
                ExerciseMinutes: 0,
                StressLevel: 7 + habitOffset % 2,
                NapMinutes: habitOffset % 2 == 0 ? 45 : 0,
                Note: "Charge de travail élevée, café tardif et écrans jusqu’au coucher."),

            _ => new(
                CaffeineLastTime: habitOffset % 2 == 0 ? new(15, 15) : new(13, 30),
                AlcoholDrinks: 1 + habitOffset % 2,
                ScreenMinutes: 50 + (habitOffset % 2) * 10,
                ExerciseMinutes: habitOffset % 2 == 0 ? 0 : 20,
                StressLevel: habitOffset % 3 == 0 ? 6 : 4,
                NapMinutes: habitOffset % 3 == 0 ? 0 : 40,
                Note: "Sortie en soirée avec verre d’alcool et routine décalée.")
        };
}
