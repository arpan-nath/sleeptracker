// Liens habitudes → score (évolution #55), calcul pur : seuil de nuits de chaque côté, moyennes, sens de l'écart,
// ordre d'affichage et seuils des habitudes. Valeurs attendues calculées à la main dans les commentaires.
using sleeptracker.DTOs.Habits;
using sleeptracker.Models;
using sleeptracker.Services.Habits;
using sleeptracker.Services.Scoring;
using static sleeptracker.Tests.Scoring.TestData;

namespace sleeptracker.Tests.Habits;

public sealed class HabitScoreLinksTests
{
    private static readonly HabitScoringOptions Options = new();

    /// <summary>Habitudes sans aucune habitude comparée (pas de caféine, d'alcool, d'écran, de sport, de stress, de sieste).</summary>
    private static HabitEntry Plain(int day) => Habit(Day.AddDays(-day), exercise: 0);

    private static HabitLinksDto Compute(params (HabitEntry Habit, int Score)[] nights) =>
        HabitScoreLinks.Compute(nights, Options, Day);

    private static HabitLinkDto Link(HabitLinksDto links, string key) => links.Habits.Single(h => h.Key == key);

    [Fact]
    public void Chaque_journee_est_associee_a_la_nuit_qui_suit()
    {
        // Nuits datées du réveil : la journée du 10 va avec la nuit du 11. La journée du 12 n'a pas de nuit le 13 :
        // ignorée, même si un score existe à sa propre date.
        var habits = new[] { Plain(3), Plain(2), Plain(1) };
        var scores = new Dictionary<DateOnly, int> { [Day.AddDays(-2)] = 70, [Day.AddDays(-1)] = 80, [Day.AddDays(-5)] = 10 };

        var pairs = HabitScoreLinks.Pair(habits, scores);

        Assert.Equal([(Day.AddDays(-3), 70), (Day.AddDays(-2), 80)], pairs.Select(p => (p.Habit.Date, p.Score)));
    }

    [Fact]
    public void Journee_a_la_derniere_date_representable_ignoree_sans_erreur()
    {
        var last = Habit(DateOnly.MaxValue, exercise: 0);

        Assert.Empty(HabitScoreLinks.Pair([last], new Dictionary<DateOnly, int> { [DateOnly.MaxValue] = 80 }));
    }

    [Fact]
    public void Fenetre_d_un_rapport_donne_le_nombre_de_nuits_de_la_plage()
    {
        var links = HabitScoreLinks.Compute([], Options, Day.AddDays(-29), Day);

        Assert.Equal((Day.AddDays(-29), Day, 30), (links.Start, links.End, links.WindowDays));
    }

    [Fact]
    public void Sous_le_minimum_de_nuits_aucune_moyenne_n_est_donnee()
    {
        // 4 nuits avec alcool (une de moins que le minimum), 10 sans
        var nights = Enumerable.Range(0, 4).Select(d => (Habit(Day.AddDays(-d), exercise: 0, alcohol: 2), 60))
            .Concat(Enumerable.Range(4, 10).Select(d => (Plain(d), 80)))
            .ToArray();

        var links = Compute(nights);
        var alcohol = Link(links, HabitScoreLinks.Alcohol);

        Assert.Equal(HabitLinkStatus.Insufficient, alcohol.Status);
        Assert.Equal((4, 10), (alcohol.NightsWith, alcohol.NightsWithout));
        Assert.Null(alcohol.AverageWith);
        Assert.Null(alcohol.AverageWithout);
        Assert.Null(alcohol.Difference);
        Assert.False(links.HasComparisons);
        Assert.Equal(14, links.PairedNights);
    }

    [Fact]
    public void Moyennes_avec_et_sans_et_ecart_arrondi_a_une_decimale()
    {
        // Avec alcool : 60, 61, 62, 63, 65 → 311 / 5 = 62,2 ; sans : 80 × 4 + 81 → 401 / 5 = 80,2 ; écart −18,0
        var with = new[] { 60, 61, 62, 63, 65 }.Select((s, d) => (Habit(Day.AddDays(-d), exercise: 0, alcohol: 1), s));
        var without = new[] { 80, 80, 80, 80, 81 }.Select((s, d) => (Plain(d + 5), s));

        var alcohol = Link(Compute(with.Concat(without).ToArray()), HabitScoreLinks.Alcohol);

        Assert.Equal(HabitLinkStatus.Lower, alcohol.Status);
        Assert.Equal(62.2m, alcohol.AverageWith);
        Assert.Equal(80.2m, alcohol.AverageWithout);
        Assert.Equal(-18.0m, alcohol.Difference);
    }

    [Theory]
    [InlineData(83, HabitLinkStatus.Higher)]   // +3 : seuil atteint
    [InlineData(82, HabitLinkStatus.Similar)]  // +2 : sous le seuil
    [InlineData(77, HabitLinkStatus.Lower)]    // −3
    [InlineData(78, HabitLinkStatus.Similar)]  // −2
    public void Sens_de_l_ecart_selon_le_seuil_de_3_points(int scoreWith, string expected)
    {
        var nights = Enumerable.Range(0, 5).Select(d => (Habit(Day.AddDays(-d), exercise: 45), scoreWith))
            .Concat(Enumerable.Range(5, 5).Select(d => (Plain(d), 80)))
            .ToArray();

        Assert.Equal(expected, Link(Compute(nights), HabitScoreLinks.Exercise).Status);
    }

    [Fact]
    public void Les_habitudes_comparables_viennent_d_abord_par_ecart_decroissant()
    {
        // Sport (−5) sur toutes les nuits paires, stress élevé (+10) sur les 5 premières : le stress passe devant.
        var nights = Enumerable.Range(0, 12).Select(d =>
        {
            var habit = Habit(Day.AddDays(-d), exercise: d % 2 == 0 ? 30 : 0, stress: d < 5 ? 8 : 1);
            var score = 70 + (d < 5 ? 10 : 0) - (d % 2 == 0 ? 5 : 0);
            return (habit, score);
        }).ToArray();

        var keys = Compute(nights).Habits.Select(h => h.Key).ToList();

        Assert.Equal(HabitScoreLinks.HighStress, keys[0]);
        Assert.Equal(HabitScoreLinks.Exercise, keys[1]);
        // Les autres (jamais présentes : 0 nuit avec) suivent, dans l'ordre de définition
        Assert.Equal(new[] { HabitScoreLinks.LateCaffeine, HabitScoreLinks.Alcohol, HabitScoreLinks.Screens, HabitScoreLinks.LongNap },
            keys.Skip(2));
    }

    [Fact]
    public void Seuils_des_habitudes_identiques_au_score_d_habitudes()
    {
        Assert.Equal("14:00", Def(HabitScoreLinks.LateCaffeine).Threshold);
        // Caféine à 14:00 pile : pas de pénalité dans le score d'habitudes, donc pas « après 14:00 »
        Assert.False(Def(HabitScoreLinks.LateCaffeine).IsPresent(Habit(Day, caffeine: "14:00")));
        Assert.True(Def(HabitScoreLinks.LateCaffeine).IsPresent(Habit(Day, caffeine: "14:01")));
        Assert.False(Def(HabitScoreLinks.LateCaffeine).IsPresent(Habit(Day)));
        Assert.True(Def(HabitScoreLinks.Screens).IsPresent(Habit(Day, screen: 30)));
        Assert.False(Def(HabitScoreLinks.Screens).IsPresent(Habit(Day, screen: 29)));
        Assert.False(Def(HabitScoreLinks.LongNap).IsPresent(Habit(Day, nap: 30)));
        Assert.True(Def(HabitScoreLinks.LongNap).IsPresent(Habit(Day, nap: 31)));
        Assert.True(Def(HabitScoreLinks.HighStress).IsPresent(Habit(Day, stress: 6)));
        Assert.False(Def(HabitScoreLinks.HighStress).IsPresent(Habit(Day, stress: 5)));
        Assert.True(Def(HabitScoreLinks.Exercise).IsPresent(Habit(Day, exercise: 30)));
        Assert.False(Def(HabitScoreLinks.Exercise).IsPresent(Habit(Day, exercise: 29)));

        static HabitLinkDefinition Def(string key) => HabitScoreLinks.Definitions(Options).Single(d => d.Key == key);
    }

    [Fact]
    public void Fenetre_de_90_jours_aujourd_hui_compris()
    {
        var links = Compute();
        Assert.Equal(Day.AddDays(-89), links.Start);
        Assert.Equal(Day, links.End);
        Assert.Equal(6, links.Habits.Count);
        Assert.All(links.Habits, h => Assert.Equal(HabitLinkStatus.Insufficient, h.Status));
    }
}
