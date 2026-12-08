// Data/Seed/DemoEngagement.cs — quelques j’aime et commentaires de démonstration (développement seulement).
// Idempotent : n’insère rien dès qu’un j’aime ou un commentaire existe déjà dans la table concernée.
using Microsoft.EntityFrameworkCore;
using sleeptracker.Models;

namespace sleeptracker.Data.Seed;

public static class DemoEngagement
{
    public static async Task SeedAsync(ApplicationDbContext context, string demoUserId, string? friendUserId)
    {
        var articles = await context.Articles.AsNoTracking()
            .Where(a => a.PublishedAt != null)
            .ToDictionaryAsync(a => a.Slug, a => a.Id);

        if (!await context.ArticleLikes.AnyAsync() && articles.Count > 0)
        {
            var likes = new List<ArticleLike>();
            void AddArticleLike(string slug, string userId, DateTime createdAt)
            {
                if (articles.TryGetValue(slug, out var id))
                    likes.Add(new ArticleLike { ArticleId = id, UserId = userId, CreatedAt = createdAt });
            }

            AddArticleLike("heure-de-coucher-reguliere", demoUserId, new DateTime(2026, 11, 3, 14, 0, 0, DateTimeKind.Utc));
            AddArticleLike("ecrans-avant-de-dormir", demoUserId, new DateTime(2026, 10, 27, 19, 30, 0, DateTimeKind.Utc));
            if (friendUserId is not null)
            {
                AddArticleLike("heure-de-coucher-reguliere", friendUserId, new DateTime(2026, 11, 4, 9, 15, 0, DateTimeKind.Utc));
                AddArticleLike("routine-du-soir", friendUserId, new DateTime(2026, 10, 20, 21, 0, 0, DateTimeKind.Utc));
            }
            if (likes.Count > 0)
                context.ArticleLikes.AddRange(likes);
        }

        if (!await context.ArticleComments.AnyAsync() && articles.Count > 0)
        {
            var comments = new List<ArticleComment>();
            void AddComment(string slug, string userId, string content, DateTime createdAt)
            {
                if (articles.TryGetValue(slug, out var id))
                    comments.Add(new ArticleComment { ArticleId = id, UserId = userId, Content = content, CreatedAt = createdAt });
            }

            if (friendUserId is not null)
            {
                AddComment("heure-de-coucher-reguliere", friendUserId,
                    "Garder la même heure de lever le week-end a été le plus difficile au début, mais après deux semaines je m’endors beaucoup plus vite.",
                    new DateTime(2026, 11, 4, 9, 20, 0, DateTimeKind.Utc));
                AddComment("routine-du-soir", friendUserId,
                    "Poser le téléphone dans le salon à 21 h 45 m’a vraiment aidé à décrocher plus tôt.",
                    new DateTime(2026, 10, 21, 18, 45, 0, DateTimeKind.Utc));
            }
            AddComment("heure-de-coucher-reguliere", demoUserId,
                "De mon côté, reculer l’heure du coucher par tranches de 15 minutes a rendu la transition beaucoup plus douce.",
                new DateTime(2026, 11, 5, 20, 10, 0, DateTimeKind.Utc));

            if (comments.Count > 0)
                context.ArticleComments.AddRange(comments);
        }

        if (!await context.EquipmentLikes.AnyAsync())
        {
            var equipmentIds = await context.Equipment.AsNoTracking()
                .OrderBy(e => e.DisplayOrder)
                .Select(e => e.Id)
                .Take(3)
                .ToListAsync();

            var likes = new List<EquipmentLike>();
            if (equipmentIds.Count > 0)
                likes.Add(new EquipmentLike { EquipmentId = equipmentIds[0], UserId = demoUserId, CreatedAt = new DateTime(2026, 11, 1, 12, 0, 0, DateTimeKind.Utc) });
            if (equipmentIds.Count > 2)
                likes.Add(new EquipmentLike { EquipmentId = equipmentIds[2], UserId = demoUserId, CreatedAt = new DateTime(2026, 11, 2, 12, 0, 0, DateTimeKind.Utc) });
            if (friendUserId is not null && equipmentIds.Count > 0)
                likes.Add(new EquipmentLike { EquipmentId = equipmentIds[0], UserId = friendUserId, CreatedAt = new DateTime(2026, 11, 3, 12, 0, 0, DateTimeKind.Utc) });

            if (likes.Count > 0)
                context.EquipmentLikes.AddRange(likes);
        }

        await context.SaveChangesAsync();
    }
}
