// Data/Seed/DemoArticles.cs — articles de démonstration, ajoutés par DatabaseSeeder en développement seulement
// (jamais par une migration). Auteur : le compte de démonstration. Contenu en français : information générale,
// jamais un avis médical. Un brouillon (PublishedAt null) permet de vérifier qu'il reste invisible.
using Microsoft.EntityFrameworkCore;
using sleeptracker.Models;

namespace sleeptracker.Data.Seed;

public static class DemoArticles
{
    // Id des types créés par ReferenceData (HasData)
    private const int Conseil = 1, Temoignage = 2, Science = 3;

    // Couvertures locales (wwwroot/img/demo/articles/, sources et licences dans SOURCES.md) : une par article, brouillon
    // compris, au nom du slug. L'ordre sert aussi à la rotation des couvertures du jeu manuel (ManualTestData).
    private static readonly string[] CoverSlugs =
    [
        "heure-de-coucher-reguliere", "ecrans-avant-de-dormir", "routine-du-soir",
        "cafeine-et-sommeil", "chambre-propice-au-sommeil", "brouillon-sieste"
    ];
    private static readonly Dictionary<string, string> Covers = CoverSlugs.ToDictionary(slug => slug, slug => $"/img/demo/articles/{slug}.webp");
    internal static IReadOnlyList<string> CoverUrls { get; } = CoverSlugs.Select(slug => Covers[slug]).ToArray();

    public static async Task SeedAsync(ApplicationDbContext context, string authorUserId)
    {
        if (await context.Articles.AnyAsync())
        {
            // Déjà semé : rien n'est recréé ni dupliqué ; un article de démonstration sans couverture (null ou blanche)
            // reçoit la sienne, une couverture choisie par un admin est gardée. Slug ET compte de démonstration : un
            // article écrit par quelqu'un d'autre sous le même slug n'est pas touché. Couverture vide testée en mémoire.
            foreach (var existing in await context.Articles
                         .Where(a => a.AuthorUserId == authorUserId && CoverSlugs.Contains(a.Slug)).ToListAsync())
                if (string.IsNullOrWhiteSpace(existing.CoverImageUrl))
                    existing.CoverImageUrl = Covers[existing.Slug];
            await context.SaveChangesAsync();
            return;
        }

        // Réutilise un tag déjà présent, quelle que soit sa casse (« Routine » = « routine »), plutôt que d'en créer
        // un doublon refusé par l'index unique sur Name. La comparaison se fait en mémoire, indépendamment de la collation.
        var existingTags = (await context.Tags.ToListAsync())
            .GroupBy(t => t.Name, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
        var tags = new[] { "routine", "écrans", "lumière", "caféine", "régularité", "chambre" }
            .ToDictionary(name => name, name => existingTags.GetValueOrDefault(name) ?? new Tag { Name = name });

        Article Make(string slug, string title, int type, string summary, string body,
            DateTime? publishedAt, params string[] tagNames)
        {
            var article = new Article
            {
                AuthorUserId = authorUserId, Slug = slug, Title = title, TypeId = type, Summary = summary,
                Body = body, CoverImageUrl = Covers.GetValueOrDefault(slug), PublishedAt = publishedAt,
                Status = publishedAt is null ? sleeptracker.Enums.ArticleStatus.Draft : sleeptracker.Enums.ArticleStatus.Published
            };
            foreach (var name in tagNames)
                article.ArticleTags.Add(new ArticleTag { Tag = tags[name] });
            return article;
        }

        context.Articles.AddRange(
            Make("heure-de-coucher-reguliere", "Pourquoi une heure de coucher régulière aide à mieux dormir", Conseil,
                "Se coucher et se lever à heure fixe, même le week-end, est l’habitude la plus simple pour stabiliser ses nuits.",
                """
                L’horloge interne aime la régularité. Quand l’heure du coucher varie d’une heure ou plus d’un soir à l’autre, le corps a plus de mal à savoir quand préparer le sommeil.

                ## Par où commencer
                - Choisir une heure de lever réaliste, la même tous les jours.
                - Reculer l’heure du coucher par paliers de 15 minutes.
                - Garder un rituel court et identique chaque soir.

                ## Ce que montre SleepTrack
                La composante « Régularité » de votre Score de sommeil mesure l’écart-type de vos heures de coucher et de lever sur 14 jours. Plus il est petit, plus vos horaires sont stables.
                """,
                new DateTime(2026, 11, 2, 12, 0, 0, DateTimeKind.Utc), "routine", "régularité"),
            Make("ecrans-avant-de-dormir", "Écrans le soir : ce que l’on sait de la lumière", Science,
                "La lumière vive en soirée peut retarder la sensation de sommeil. Quelques repères pour limiter son effet.",
                """
                Les écrans émettent une lumière riche en bleu, la couleur à laquelle notre horloge interne est la plus sensible. Le soir, cette lumière peut retarder le moment où l’on se sent prêt à dormir.

                ## Des gestes simples
                - Baisser la luminosité et activer le mode nuit après le souper.
                - Poser le téléphone hors de la chambre.
                - Remplacer les 30 dernières minutes d’écran par la lecture d’un livre.

                Les effets varient d’une personne à l’autre : votre suivi des habitudes vous aide à voir ce qui change pour vous.
                """,
                new DateTime(2026, 10, 26, 12, 0, 0, DateTimeKind.Utc), "écrans", "lumière"),
            Make("routine-du-soir", "Ma routine du soir en 45 minutes", Temoignage,
                "Après des mois d’essais, une routine du soir courte et toujours la même a rendu mes nuits plus calmes.",
                """
                Je me couchais à des heures très différentes selon les soirs. J’ai essayé une routine simple, toujours dans le même ordre.

                ## Mon déroulé
                - 21 h 45 : lumières tamisées et téléphone en charge dans le salon.
                - 22 h : douche tiède, puis lecture.
                - 22 h 30 : au lit, chambre fraîche et sombre.

                Au bout de trois semaines, mon heure d’endormissement était beaucoup plus stable. Ce qui a marché pour moi ne marche pas forcément pour tout le monde.
                """,
                new DateTime(2026, 10, 19, 12, 0, 0, DateTimeKind.Utc), "routine"),
            Make("cafeine-et-sommeil", "Caféine : à quelle heure s’arrêter ?", Conseil,
                "La caféine reste active plusieurs heures. La placer plus tôt dans la journée est un réglage facile à essayer.",
                """
                La caféine bloque temporairement la sensation de fatigue, et son effet dure plusieurs heures. Un café pris en fin d’après-midi peut donc encore agir au moment du coucher.

                ## À essayer
                - Prendre sa dernière boisson caféinée avant 14 h.
                - Penser au thé, aux colas et au chocolat, qui en contiennent aussi.

                Dans SleepTrack, l’heure de votre dernière caféine fait partie de votre score d’habitudes, qui reste informatif.
                """,
                new DateTime(2026, 10, 12, 12, 0, 0, DateTimeKind.Utc), "caféine", "routine"),
            Make("chambre-propice-au-sommeil", "Une chambre fraîche, sombre et calme", Conseil,
                "Température, obscurité et bruit : trois réglages de la chambre qui comptent pour beaucoup de dormeurs.",
                """
                Beaucoup de personnes dorment mieux dans une pièce un peu fraîche, sombre et silencieuse.

                ## Trois réglages
                - Température : une chambre fraîche plutôt que chaude.
                - Obscurité : rideaux occultants ou masque de sommeil.
                - Bruit : bouchons d’oreilles ou bruit blanc régulier.
                """,
                new DateTime(2026, 10, 5, 12, 0, 0, DateTimeKind.Utc), "chambre", "lumière"),
            Make("brouillon-sieste", "La sieste : courte ou pas du tout ?", Science,
                "Brouillon : non publié, il ne doit apparaître nulle part.",
                "Brouillon en cours d’écriture.",
                null, "routine"));

        await context.SaveChangesAsync();
    }
}
