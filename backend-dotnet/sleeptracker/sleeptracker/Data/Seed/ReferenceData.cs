using Microsoft.EntityFrameworkCore;
using sleeptracker.Models;

namespace sleeptracker.Data.Seed;

// Données de référence créées par la migration (HasData), donc présentes dans tous les environnements,
// contrairement à DatabaseSeeder qui ne tourne qu'en développement.
// Valeurs reprises des templates (blog, shop) et du cahier des charges (F : 30 crédits pour 10 $ US).
// Ne pas changer les Id : ils sont référencés par les données existantes.
public static class ReferenceData
{
    public static void Seed(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ArticleType>().HasData(
            new ArticleType { Id = 1, Name = "Conseil" },
            new ArticleType { Id = 2, Name = "Témoignage" },
            new ArticleType { Id = 3, Name = "Science" });

        modelBuilder.Entity<EquipmentCategory>().HasData(
            new EquipmentCategory { Id = 1, Name = "Accessoire" },
            new EquipmentCategory { Id = 2, Name = "Literie" },
            new EquipmentCategory { Id = 3, Name = "Aromathérapie" },
            new EquipmentCategory { Id = 4, Name = "Environnement" },
            new EquipmentCategory { Id = 5, Name = "Réveil" },
            new EquipmentCategory { Id = 6, Name = "Complément" });

        modelBuilder.Entity<CreditPackage>().HasData(
            new CreditPackage { Id = 1, Name = "30 crédits", Credits = 30, PriceUsd = 10.00m, IsActive = true });
    }
}
