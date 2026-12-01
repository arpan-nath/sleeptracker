// Série de saisie et défis de régularité (évolution #53) : calcul pur, sans base de données.
// Day = jeudi 15 janvier 2026 ; la fenêtre des défis va du vendredi 9 au jeudi 15 (samedi 10 et dimanche 11 inclus).
using sleeptracker.Services;
using sleeptracker.Services.Scoring;
using static sleeptracker.Tests.Scoring.TestData;
using NightTimes = sleeptracker.Services.RegularityChallenges.NightTimes;

namespace sleeptracker.Tests.Dashboard;

public sealed class RegularityChallengesTests
{
    private static readonly RoutineScoringOptions Routine = new();

    private static DateOnly[] Days(params int[] daysAgo) => daysAgo.Select(d => Day.AddDays(-d)).ToArray();

    private static NightTimes N(int daysAgo, string bedtime = "23:00", string wakeTime = "07:00") =>
        new(Day.AddDays(-daysAgo), T(bedtime), T(wakeTime));

    // ---- Série -----------------------------------------------------------------------------------------

    [Fact]
    public void Sans_nuit_aucune_serie()
    {
        var streak = RegularityChallenges.Streak([], Day);

        Assert.Equal((0, 0, false), (streak.Current, streak.Best, streak.RecordedToday));
    }

    [Fact]
    public void La_serie_compte_les_jours_consecutifs_jusqu_a_aujourd_hui()
    {
        var streak = RegularityChallenges.Streak(Days(0, 1, 2, 4), Day);

        Assert.Equal((3, 3, true), (streak.Current, streak.Best, streak.RecordedToday));
    }

    [Fact]
    public void La_serie_reste_en_cours_tant_que_la_nuit_du_jour_n_est_pas_saisie()
    {
        var streak = RegularityChallenges.Streak(Days(1, 2), Day);

        Assert.Equal((2, 2, false), (streak.Current, streak.Best, streak.RecordedToday));
    }

    [Fact]
    public void Un_jour_manquant_avant_hier_interrompt_la_serie_mais_garde_le_record()
    {
        // Dernière nuit avant-hier : série perdue ; record = 4 jours (du 10e au 7e jour avant)
        var streak = RegularityChallenges.Streak(Days(2, 3, 7, 8, 9, 10), Day);

        Assert.Equal((0, 4, false), (streak.Current, streak.Best, streak.RecordedToday));
    }

    [Fact]
    public void Les_doublons_et_les_dates_futures_sont_ignores()
    {
        var streak = RegularityChallenges.Streak([Day, Day, Day.AddDays(-1), Day.AddDays(1), Day.AddDays(2)], Day);

        Assert.Equal((2, 2, true), (streak.Current, streak.Best, streak.RecordedToday));
    }

    [Fact]
    public void La_serie_traverse_un_changement_de_mois_et_d_annee()
    {
        var today = new DateOnly(2026, 1, 1);
        var streak = RegularityChallenges.Streak([new(2025, 12, 30), new(2025, 12, 31), today], today);

        Assert.Equal((3, 3), (streak.Current, streak.Best));
    }

    // ---- Défis -----------------------------------------------------------------------------------------

    [Fact]
    public void Trop_peu_de_nuits_les_defis_attendent()
    {
        var result = RegularityChallenges.Challenges([N(0), N(1)], Day, Routine);

        Assert.False(result.Ready);
        Assert.Equal((7, 30, 3, 14), (result.WindowDays, result.ToleranceMinutes, result.MinimumNights, result.ReferenceDays));
        Assert.Equal(["bedtime", "wake", "weekend"], result.Items.Select(i => i.Key));
        Assert.All(result.Items, i => Assert.Equal((0, false, (TimeOnly?)null), (i.Progress, i.Completed, i.Reference)));
        Assert.Equal([5, 5, 2], result.Items.Select(i => i.Goal));
    }

    [Fact]
    public void Semaine_reguliere_tous_les_defis_sont_reussis()
    {
        var nights = Enumerable.Range(0, 7).Select(d => N(d)).ToList();

        var result = RegularityChallenges.Challenges(nights, Day, Routine);

        Assert.True(result.Ready);
        // Progression plafonnée à l'objectif (7 nuits dans la plage, objectif 5)
        Assert.Equal([(5, true), (5, true), (2, true)], result.Items.Select(i => (i.Progress, i.Completed)));
        Assert.Equal([T("23:00"), T("07:00"), T("07:00")], result.Items.Select(i => i.Reference!.Value));
    }

    [Fact]
    public void Heure_habituelle_traverse_minuit_et_plage_inclusive()
    {
        // Couchers depuis 18 h : 23:00 → 300, 01:00 → 420, 00:00 → 360, 00:30 → 390, 23:30 → 330.
        // Moyenne 1800 / 5 = 360 → 00:00 (et non une moyenne d'heures autour de midi).
        // Plage ± 30 min inclusive : 00:00 (0), 00:30 (30), 23:30 (30) ; 23:00 et 01:00 (60) en dehors.
        var result = RegularityChallenges.Challenges(
            [N(0, "23:00"), N(1, "01:00"), N(2, "00:00"), N(3, "00:30"), N(4, "23:30")], Day, Routine);

        var bedtime = result.Items[0];
        Assert.Equal(T("00:00"), bedtime.Reference);
        Assert.Equal((3, false), (bedtime.Progress, bedtime.Completed));
    }

    [Fact]
    public void Le_week_end_ne_compte_que_le_samedi_et_le_dimanche()
    {
        // Lever habituel 07:00 sur la semaine ; samedi 10 (5 jours avant) à 09:00, dimanche 11 (4 jours avant) à 07:20
        var nights = new[] { N(0), N(1), N(2), N(3), N(4, wakeTime: "07:20"), N(5, wakeTime: "09:00"), N(6) };

        var result = RegularityChallenges.Challenges(nights, Day, Routine);

        Assert.Equal(DayOfWeek.Saturday, Day.AddDays(-5).DayOfWeek);
        var weekend = result.Items.Single(i => i.Key == "weekend");
        Assert.Equal((1, false), (weekend.Progress, weekend.Completed));
    }

    [Fact]
    public void Un_samedi_le_dimanche_precedent_ne_compte_pas()
    {
        // Samedi 17 janvier : la fenêtre (11 au 17) contient le dimanche 11, d'un autre week-end.
        var saturday = new DateOnly(2026, 1, 17);
        var nights = Enumerable.Range(0, 7).Select(d => new NightTimes(saturday.AddDays(-d), T("23:00"), T("07:00"))).ToList();

        var weekend = RegularityChallenges.Challenges(nights, saturday, Routine).Items.Single(i => i.Key == "weekend");

        // Seul le samedi du jour compte ; le dimanche de ce week-end est à venir
        Assert.Equal((1, false), (weekend.Progress, weekend.Completed));
    }

    [Fact]
    public void Le_dimanche_complete_le_week_end_en_cours()
    {
        var sunday = new DateOnly(2026, 1, 18);
        var nights = Enumerable.Range(0, 7).Select(d => new NightTimes(sunday.AddDays(-d), T("23:00"), T("07:00"))).ToList();

        var weekend = RegularityChallenges.Challenges(nights, sunday, Routine).Items.Single(i => i.Key == "weekend");

        Assert.Equal((2, true), (weekend.Progress, weekend.Completed));
    }

    [Fact]
    public void L_heure_habituelle_vient_des_14_jours_et_les_defis_des_7_derniers()
    {
        // Trois nuits anciennes (8 à 13 jours) à 23:00 et aucune nuit cette semaine : défis prêts, mais 0 réussite.
        // Une nuit à 15 jours est hors de la fenêtre de référence et ne change pas la moyenne.
        var result = RegularityChallenges.Challenges([N(8), N(10), N(13), N(15, "20:00")], Day, Routine);

        Assert.True(result.Ready);
        Assert.Equal(T("23:00"), result.Items[0].Reference);
        Assert.All(result.Items, i => Assert.Equal(0, i.Progress));
    }

    [Fact]
    public void Les_reglages_de_regularite_du_score_sont_repris()
    {
        var routine = new RoutineScoringOptions { WindowDays = 7, MinimumNights = 2, FullPointsMaxStdDevMinutes = 45 };

        var result = RegularityChallenges.Challenges([N(0, "23:00"), N(1, "23:40")], Day, routine);

        Assert.True(result.Ready);
        Assert.Equal((45, 2, 7), (result.ToleranceMinutes, result.MinimumNights, result.ReferenceDays));
        // Moyenne 23:20 ; écarts de 20 min ≤ 45 → les deux couchers comptent
        Assert.Equal((T("23:20"), 2), (result.Items[0].Reference!.Value, result.Items[0].Progress));
    }

    [Fact]
    public void Les_defis_ignorent_les_doublons_et_les_dates_futures()
    {
        // Deux nuits valides seulement : un doublon et des dates futures ne suffisent pas à atteindre MinimumNights (3)
        var notReady = RegularityChallenges.Challenges(
            [N(0), N(0, "02:00", "10:00"), N(1), N(-1), N(-2)], Day, Routine);
        Assert.False(notReady.Ready);

        // Trois nuits valides à 23:00 → 07:00 : doublon et nuit future ne faussent ni la moyenne ni la progression
        var ready = RegularityChallenges.Challenges(
            [N(0), N(0, "02:00", "10:00"), N(1), N(2), N(-1, "02:00", "10:00")], Day, Routine);
        Assert.True(ready.Ready);
        Assert.Equal((T("23:00"), 3, false), (ready.Items[0].Reference!.Value, ready.Items[0].Progress, ready.Items[0].Completed));
        Assert.Equal((T("07:00"), 3, false), (ready.Items[1].Reference!.Value, ready.Items[1].Progress, ready.Items[1].Completed));
    }
}
