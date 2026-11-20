// Tests du barème v0 (documentation/scoring/hypotheses-v0.md). Chaque valeur attendue est calculée à la main
// dans le commentaire du test. Objectif de sommeil : 8 h = 480 min, sauf mention contraire.
using sleeptracker.Services.Scoring;
using static sleeptracker.Tests.Scoring.TestData;

namespace sleeptracker.Tests.Scoring;

public class SleepScoreCalculatorTests
{
    // ---- Temps au lit et durée réelle ---------------------------------------------------------------

    [Fact]
    public void TempsAuLit_et_DureeReelle_retirent_endormissement_et_reveils()
    {
        // 23:00 → 07:00 = 480 min au lit ; réelle = 480 − 20 − 2 × 5 = 450
        var r = Score(Night(Day, "23:00", "07:00", sleepOnsetMinutes: 20, awakenings: 2));

        Assert.Equal(480m, r.Details.Duration.TimeInBedMinutes);
        Assert.Equal(450m, r.Details.Duration.ActualSleepMinutes);
    }

    [Fact]
    public void Nuit_qui_traverse_minuit_ajoute_24_heures()
    {
        // 06:15 − 22:30 = −16 h 15 → + 24 h = 7 h 45 = 465 min
        var r = Score(Night(Day, "22:30", "06:15"));

        Assert.Equal(465m, r.Details.Duration.TimeInBedMinutes);
    }

    [Fact]
    public void Coucher_apres_minuit_sans_ajout()
    {
        // 01:00 → 09:00 : lever après le coucher, 480 min sans ajout
        var r = Score(Night(Day, "01:00", "09:00"));

        Assert.Equal(480m, r.Details.Duration.TimeInBedMinutes);
    }

    [Fact]
    public void Lever_egal_au_coucher_compte_24_heures()
    {
        // WakeTime ≤ Bedtime → + 24 h : 0 + 1440 = 1440 min
        var r = Score(Night(Day, "23:00", "23:00"));

        Assert.Equal(1440m, r.Details.Duration.TimeInBedMinutes);
    }

    [Fact]
    public void Duree_reelle_negative_est_planchee_a_zero()
    {
        // 23:00 → 23:30 = 30 min au lit ; 30 − 20 − 3 × 5 = −5 → 0
        // Durée : écart 480 ≥ 180 → 0 ; efficacité 0 % → 0 ; qualité = 10 × 1,5 + 0 + 10 × 0,5 = 20
        var r = Score(Night(Day, "23:00", "23:30", sleepOnsetMinutes: 20, awakenings: 3));

        Assert.Equal(0m, r.Details.Duration.ActualSleepMinutes);
        Assert.Equal(0m, r.Details.Quality.EfficiencyPercent);
        Assert.Equal(0, r.DurationScore);
        Assert.Equal(20, r.QualityScore);
    }

    // ---- Durée (0-40) -------------------------------------------------------------------------------

    [Theory]
    // 23:00 → 06:30 = 450 min, écart 30 (borne) → 40
    [InlineData("06:30", 40)]
    // 23:00 → 04:00 = 300 min, écart 180 (borne) → 0
    [InlineData("04:00", 0)]
    // 23:00 → 05:15 = 375 min, écart 105 → 40 × (180 − 105) / 150 = 20
    [InlineData("05:15", 20)]
    // 23:00 → 06:29 = 449 min, écart 31 → 40 × 149 / 150 = 39,73 → 40
    [InlineData("06:29", 40)]
    // 23:00 → 03:59 = 299 min, écart 181 → 0
    [InlineData("03:59", 0)]
    public void Duree_bornes_et_interpolation(string wakeTime, int expected)
    {
        Assert.Equal(expected, Score(Night(Day, "23:00", wakeTime)).DurationScore);
    }

    [Fact]
    public void Duree_ecart_au_dessus_de_l_objectif()
    {
        // 21:00 → 07:00 = 600 min, écart |600 − 480| = 120 → 40 × 60 / 150 = 16
        Assert.Equal(16, Score(Night(Day, "21:00", "07:00")).DurationScore);
    }

    [Fact]
    public void Duree_utilise_l_objectif_de_l_utilisateur()
    {
        // Même nuit 23:00 → 07:00 = 480 min.
        // Objectif 7,5 h = 450 min : écart 30 → 40. Objectif 6 h = 360 min : écart 120 → 40 × 60 / 150 = 16
        Assert.Equal(40, Score(Night(Day), targetHours: 7.5m).DurationScore);
        Assert.Equal(16, Score(Night(Day), targetHours: 6m).DurationScore);
    }

    // ---- Qualité (0-30) ------------------------------------------------------------------------------

    [Fact]
    public void Qualite_subjective_et_repos_proportionnels_aux_notes()
    {
        // Pas d'endormissement → efficacité 100 % → 10
        // subjective = 6 × 1,5 = 9 ; repos = 4 × 0,5 = 2 ; total 21
        var r = Score(Night(Day, quality: 6, refreshment: 4));

        Assert.Equal(9m, r.Details.Quality.SubjectivePoints);
        Assert.Equal(2m, r.Details.Quality.RefreshmentPoints);
        Assert.Equal(21, r.QualityScore);
    }

    [Fact]
    public void Qualite_subjective_et_repos_plafonnes()
    {
        // Notes hors échelle : 12 × 1,5 = 18 → 15 ; 12 × 0,5 = 6 → 5 ; + efficacité 10 = 30
        var r = Score(Night(Day, quality: 12, refreshment: 12));

        Assert.Equal(15m, r.Details.Quality.SubjectivePoints);
        Assert.Equal(5m, r.Details.Quality.RefreshmentPoints);
        Assert.Equal(30, r.QualityScore);
    }

    [Theory]
    // 23:00 → 05:40 = 400 min au lit. Notes 10 → subjective 15 + repos 5.
    // endormissement 60 → 340 / 400 = 85 % (borne) → 10 → qualité 30
    [InlineData(60, 85, 10, 30)]
    // endormissement 140 → 260 / 400 = 65 % (borne) → 0 → qualité 20
    [InlineData(140, 65, 0, 20)]
    // endormissement 100 → 300 / 400 = 75 % → 10 × (75 − 65) / 20 = 5 → qualité 25
    [InlineData(100, 75, 5, 25)]
    // endormissement 0 → 100 % (≥ 85) → 10
    [InlineData(0, 100, 10, 30)]
    public void Efficacite_bornes_et_interpolation(int onset, int expectedPercent, int expectedPoints, int expectedQuality)
    {
        var r = Score(Night(Day, "23:00", "05:40", sleepOnsetMinutes: onset));

        Assert.Equal(expectedPercent, r.Details.Quality.EfficiencyPercent);
        Assert.Equal(expectedPoints, r.Details.Quality.EfficiencyPoints);
        Assert.Equal(expectedQuality, r.QualityScore);
    }

    // ---- Arrondi ------------------------------------------------------------------------------------

    [Fact]
    public void Arrondi_point_cinq_vers_le_haut()
    {
        // 7 × 1,5 = 10,5 ; 8 × 0,5 = 4 ; efficacité 10 → 24,5 → 25 (AwayFromZero ; l'arrondi bancaire donnerait 24)
        Assert.Equal(25, Score(Night(Day, quality: 7, refreshment: 8)).QualityScore);
    }

    [Fact]
    public void Arrondi_une_seule_fois_sur_la_somme()
    {
        // 5 × 1,5 = 7,5 ; 5 × 0,5 = 2,5 ; efficacité 10 → 20 exactement.
        // Arrondir chaque partie donnerait 8 + 3 + 10 = 21.
        Assert.Equal(20, Score(Night(Day, quality: 5, refreshment: 5)).QualityScore);
    }

    [Fact]
    public void Arrondi_de_la_regularite_sur_la_somme()
    {
        // Couchers 22:00 / 00:00 alternés : 240 et 360 min depuis 18 h → moyenne 300, σ = 60
        //   → 15 × (90 − 60) / 60 = 7,5 ; levers constants (σ = 0) → 15 ; 22,5 → 23
        var history = new[]
        {
            Night(Day.AddDays(-3), "22:00"), Night(Day.AddDays(-2), "00:00"), Night(Day.AddDays(-1), "22:00")
        };
        var r = Score(Night(Day, "00:00"), history: history);

        Assert.Equal(60m, r.Details.Routine.BedtimeStdDevMinutes);
        Assert.Equal(7.5m, r.Details.Routine.BedtimePoints);
        Assert.Equal(23, r.RoutineScore);
    }

    // ---- Régularité (0-30) ---------------------------------------------------------------------------

    [Fact]
    public void Regularite_moins_de_trois_nuits_donne_15_et_donnees_insuffisantes()
    {
        // 2 nuits dans la fenêtre (< 3) → 15
        var r = Score(Night(Day), history: [Night(Day.AddDays(-1))]);

        Assert.Equal(15, r.RoutineScore);
        Assert.True(r.Details.Routine.InsufficientData);
        Assert.Equal("données insuffisantes", r.Details.Routine.Note);
        Assert.Equal(2, r.Details.Routine.Nights);
        Assert.Contains("\"note\":\"données insuffisantes\"", r.ToComponentsJson());
    }

    [Fact]
    public void Regularite_heures_identiques_donnent_30()
    {
        // 3 nuits identiques : σ coucher = σ lever = 0 → 15 + 15 = 30
        var r = Score(Night(Day), history: [Night(Day.AddDays(-2)), Night(Day.AddDays(-1))]);

        Assert.Equal(30, r.RoutineScore);
        Assert.False(r.Details.Routine.InsufficientData);
        Assert.Null(r.Details.Routine.Note);
    }

    [Fact]
    public void Regularite_gere_les_couchers_de_part_et_d_autre_de_minuit()
    {
        // 23:30 / 00:30 alternés : 330 et 390 min depuis 18 h → moyenne 360, σ = 30 (borne) → 15.
        // Sans le décalage de 18 h, 23:30 (1410) et 00:30 (30) auraient σ = 690 → 0.
        var history = new[]
        {
            Night(Day.AddDays(-3), "23:30"), Night(Day.AddDays(-2), "00:30"), Night(Day.AddDays(-1), "23:30")
        };
        var r = Score(Night(Day, "00:30"), history: history);

        Assert.Equal(30m, r.Details.Routine.BedtimeStdDevMinutes);
        Assert.Equal(15m, r.Details.Routine.BedtimePoints);
        Assert.Equal(30, r.RoutineScore);
    }

    [Fact]
    public void Regularite_ecart_type_de_90_minutes_donne_zero()
    {
        // 21:00 / 00:00 alternés : 180 et 360 min → moyenne 270, σ = 90 (borne) → 0 ; levers constants → 15
        var history = new[]
        {
            Night(Day.AddDays(-3), "21:00"), Night(Day.AddDays(-2), "00:00"), Night(Day.AddDays(-1), "21:00")
        };
        var r = Score(Night(Day, "00:00"), history: history);

        Assert.Equal(90m, r.Details.Routine.BedtimeStdDevMinutes);
        Assert.Equal(0m, r.Details.Routine.BedtimePoints);
        Assert.Equal(15, r.RoutineScore);
    }

    [Fact]
    public void Regularite_lever_suit_la_meme_regle()
    {
        // Couchers constants (15) ; levers 06:00 / 08:00 alternés : 720 et 840 min → σ = 60 → 7,5 ; 22,5 → 23
        var history = new[]
        {
            Night(Day.AddDays(-3), wakeTime: "06:00"), Night(Day.AddDays(-2), wakeTime: "08:00"),
            Night(Day.AddDays(-1), wakeTime: "06:00")
        };
        var r = Score(Night(Day, wakeTime: "08:00"), history: history);

        Assert.Equal(60m, r.Details.Routine.WakeTimeStdDevMinutes);
        Assert.Equal(23, r.RoutineScore);
    }

    [Fact]
    public void Regularite_fenetre_de_14_jours_exclut_le_quinzieme_jour()
    {
        // Nuit du 15 janvier : fenêtre du 2 au 15 (14 jours). Le 1er janvier (15e jour) est exclu,
        // ainsi qu'une nuit postérieure. Reste 2 + 15 → 2 nuits → données insuffisantes.
        var history = new[] { Night(Day.AddDays(-14)), Night(Day.AddDays(-13)), Night(Day.AddDays(1)) };
        var r = Score(Night(Day), history: history);

        Assert.Equal(new DateOnly(2026, 1, 2), r.Details.Routine.WindowStart);
        Assert.Equal(Day, r.Details.Routine.WindowEnd);
        Assert.Equal(2, r.Details.Routine.Nights);
        Assert.Equal(15, r.RoutineScore);
    }

    [Fact]
    public void Regularite_compte_la_nuit_notee_une_seule_fois()
    {
        // L'historique contient déjà la nuit du jour (avec d'autres heures) : c'est la nuit notée qui compte.
        // Nuits : 13, 14, 15 → 3 nuits à 23:00 → σ = 0 → 30
        var history = new[] { Night(Day.AddDays(-2)), Night(Day.AddDays(-1)), Night(Day, "02:00") };
        var r = Score(Night(Day), history: history);

        Assert.Equal(3, r.Details.Routine.Nights);
        Assert.Equal(30, r.RoutineScore);
    }

    // ---- Score d'habitudes (0-100) -------------------------------------------------------------------

    [Fact]
    public void Habitudes_absentes_donnent_zero_et_indisponible()
    {
        var r = Score(Night(Day), habit: null);

        Assert.Equal(0, r.HabitScore);
        Assert.False(r.Details.Habits.HabitScoreAvailable);
        Assert.Null(r.Details.Habits.CaffeinePenalty);
        Assert.Contains("\"habitScoreAvailable\":false", r.ToComponentsJson());
    }

    [Fact]
    public void Habitudes_sans_penalite_donnent_100()
    {
        var r = Score(Night(Day), habit: Habit(Day));

        Assert.Equal(100, r.HabitScore);
        Assert.True(r.Details.Habits.HabitScoreAvailable);
    }

    [Theory]
    // null = pas de caféine → 0 ; 14:00 (pas « après » 14 h) → 0 ; 14:01 → −15
    [InlineData(null, 100)]
    [InlineData("14:00", 100)]
    [InlineData("14:01", 85)]
    [InlineData("21:30", 85)]
    public void Habitudes_cafeine_apres_14h(string? caffeine, int expected)
    {
        Assert.Equal(expected, Score(Night(Day), habit: Habit(Day, caffeine: caffeine)).HabitScore);
    }

    [Theory]
    // 5 par verre : 3 → −15 → 85 ; 5 → −25 → 75 ; 10 → −50 plafonné à −25 → 75
    [InlineData(3, 85)]
    [InlineData(5, 75)]
    [InlineData(10, 75)]
    public void Habitudes_alcool_plafonne_a_25(int drinks, int expected)
    {
        Assert.Equal(expected, Score(Night(Day), habit: Habit(Day, alcohol: drinks)).HabitScore);
    }

    [Theory]
    // < 30 → 0 ; 30 à 60 inclus → −8 ; > 60 → −15
    [InlineData(29, 100)]
    [InlineData(30, 92)]
    [InlineData(60, 92)]
    [InlineData(61, 85)]
    public void Habitudes_ecran_bornes(int minutes, int expected)
    {
        Assert.Equal(expected, Score(Night(Day), habit: Habit(Day, screen: minutes)).HabitScore);
    }

    [Theory]
    // −(niveau − 1) × 2 : 1 → 0 ; 4 → −6 ; 10 → −18
    [InlineData(1, 100)]
    [InlineData(4, 94)]
    [InlineData(10, 82)]
    public void Habitudes_stress(int level, int expected)
    {
        Assert.Equal(expected, Score(Night(Day), habit: Habit(Day, stress: level)).HabitScore);
    }

    [Theory]
    // > 30 min → −10 ; 30 pile → 0
    [InlineData(30, 100)]
    [InlineData(31, 90)]
    public void Habitudes_sieste_de_plus_de_30_minutes(int minutes, int expected)
    {
        Assert.Equal(expected, Score(Night(Day), habit: Habit(Day, nap: minutes)).HabitScore);
    }

    [Theory]
    // 0 min d'exercice → −10 ; 1 min → 0
    [InlineData(0, 90)]
    [InlineData(1, 100)]
    public void Habitudes_aucun_exercice(int minutes, int expected)
    {
        Assert.Equal(expected, Score(Night(Day), habit: Habit(Day, exercise: minutes)).HabitScore);
    }

    [Fact]
    public void Habitudes_cumul_des_penalites()
    {
        // Caféine 23:00 (−15), alcool 9 (−45 → −25), écran 120 (−15), stress 10 (−18), sieste 90 (−10),
        // exercice 0 (−10) → 100 − 93 = 7
        var habit = Habit(Day, caffeine: "23:00", alcohol: 9, screen: 120, stress: 10, nap: 90, exercise: 0);

        Assert.Equal(7, Score(Night(Day), habit: habit).HabitScore);
    }

    [Fact]
    public void Habitudes_planchees_a_zero()
    {
        // Barème modifié : 20 par niveau de stress. Stress 10 → −180 → 100 − 180 < 0 → 0
        var options = new ScoringOptions();
        options.Habits.StressPenaltyPerLevel = 20;

        Assert.Equal(0, Score(Night(Day), habit: Habit(Day, stress: 10), options: options).HabitScore);
    }

    // ---- Total, déterminisme et configuration --------------------------------------------------------

    [Fact]
    public void Score_complet_d_une_nuit()
    {
        // 23:00 → 07:00, endormissement 20, 2 réveils : 480 au lit, réelle 450, écart 30 → durée 40
        // Efficacité 450 / 480 = 93,75 % → 10 ; subjective 7 × 1,5 = 10,5 ; repos 6 × 0,5 = 3 → 23,5 → 24
        // 3 nuits identiques → régularité 30. Total = 40 + 24 + 30 = 94
        // Habitudes : caféine 15:30 (−15), 2 verres (−10), écran 45 (−8), stress 4 (−6), sieste 20 (0),
        // exercice 0 (−10) → 100 − 49 = 51
        var night = Night(Day, sleepOnsetMinutes: 20, awakenings: 2, quality: 7, refreshment: 6);
        var history = new[]
        {
            Night(Day.AddDays(-2), sleepOnsetMinutes: 20, awakenings: 2),
            Night(Day.AddDays(-1), sleepOnsetMinutes: 20, awakenings: 2)
        };
        var habit = Habit(Day, caffeine: "15:30", alcohol: 2, screen: 45, stress: 4, nap: 20, exercise: 0);

        var r = Score(night, habit: habit, history: history);

        Assert.Equal(40, r.DurationScore);
        Assert.Equal(24, r.QualityScore);
        Assert.Equal(30, r.RoutineScore);
        Assert.Equal(94, r.TotalScore);
        Assert.Equal(51, r.HabitScore);
        Assert.Equal("v0", r.Details.Version);
        Assert.Equal(Day, r.Details.Date);
    }

    [Fact]
    public void Deterministe_memes_entrees_meme_resultat()
    {
        var night = Night(Day, "23:40", "06:50", sleepOnsetMinutes: 17, awakenings: 3, quality: 6, refreshment: 7);
        var history = new[]
        {
            Night(Day.AddDays(-5), "22:10", "06:20"), Night(Day.AddDays(-3), "00:15", "07:45"),
            Night(Day.AddDays(-1), "23:05", "06:55")
        };
        var habit = Habit(Day, caffeine: "16:00", alcohol: 1, screen: 40, stress: 6);

        var first = Calculator().Calculate(night, history, 7.5m, habit);
        var second = Calculator().Calculate(night, history.Reverse(), 7.5m, habit);

        Assert.Equal(first, second);
        Assert.Equal(first.ToComponentsJson(), second.ToComponentsJson());
    }

    [Fact]
    public void Configuration_change_le_resultat()
    {
        // Écart 30 min (450 au lit). v0 : 30 ≤ 30 → 40.
        // Barème modifié (tous les points seulement à 0 min d'écart) : 40 × (180 − 30) / 180 = 33,3 → 33
        var night = Night(Day, "23:00", "06:30");
        var options = new ScoringOptions { Version = "v1" };
        options.Duration.FullPointsMaxDeviationMinutes = 0;

        var v0 = Score(night);
        var v1 = Score(night, options: options);

        Assert.Equal(40, v0.DurationScore);
        Assert.Equal(33, v1.DurationScore);
        Assert.Equal("v1", v1.Details.Version);
    }

    [Fact]
    public void Configuration_minutes_par_reveil()
    {
        // 23:00 → 07:00, 4 réveils. v0 (5 min) : 480 − 20 = 460. À 10 min par réveil : 480 − 40 = 440
        var options = new ScoringOptions { MinutesPerAwakening = 10 };

        Assert.Equal(460m, Score(Night(Day, awakenings: 4)).Details.Duration.ActualSleepMinutes);
        Assert.Equal(440m, Score(Night(Day, awakenings: 4), options: options).Details.Duration.ActualSleepMinutes);
    }

    [Fact]
    public void Configuration_fenetre_de_regularite()
    {
        // Fenêtre réduite à 3 jours (13 → 15 janvier) : la nuit du 12 à 01:00 en sort.
        // Restent 3 nuits à 23:00 → σ = 0 → 30 (avec la fenêtre de 14 jours, la nuit du 12 ferait baisser le score).
        var options = new ScoringOptions();
        options.Routine.WindowDays = 3;
        var history = new[] { Night(Day.AddDays(-3), "01:00"), Night(Day.AddDays(-2)), Night(Day.AddDays(-1)) };

        var r = Score(Night(Day), history: history, options: options);

        Assert.Equal(3, r.Details.Routine.Nights);
        Assert.Equal(30, r.RoutineScore);
    }

    [Fact]
    public void ComponentsJson_contient_les_valeurs_intermediaires()
    {
        var json = Score(Night(Day, sleepOnsetMinutes: 20, awakenings: 2)).ToComponentsJson();

        Assert.Contains("\"version\":\"v0\"", json);
        Assert.Contains("\"timeInBedMinutes\":480", json);
        Assert.Contains("\"actualSleepMinutes\":450", json);
        Assert.Contains("\"efficiencyPercent\":93.75", json);
    }
}
