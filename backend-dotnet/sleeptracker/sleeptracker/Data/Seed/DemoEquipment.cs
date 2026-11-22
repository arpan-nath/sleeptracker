// Data/Seed/DemoEquipment.cs — produits affiliés de démonstration, ajoutés par DatabaseSeeder en développement
// seulement (jamais par une migration). Liens marchands fictifs (example.com) ; descriptions sans allégation de santé.
using Microsoft.EntityFrameworkCore;
using sleeptracker.Models;

namespace sleeptracker.Data.Seed;

public static class DemoEquipment
{
    // Id des catégories créées par ReferenceData (HasData)
    private const int Accessoire = 1, Literie = 2, Aromatherapie = 3, Environnement = 4, Reveil = 5;

    public static async Task SeedAsync(ApplicationDbContext context)
    {
        if (await context.Equipment.AnyAsync())
            return;

        Equipment Make(int order, int category, string name, string description, string slug) => new()
        {
            DisplayOrder = order, CategoryId = category, Name = name, Description = description,
            AffiliateUrl = $"https://www.example.com/sleeptrack/{slug}"
        };

        context.Equipment.AddRange(
            Make(10, Accessoire, "Masque de nuit en coton", "Masque doux et réglable qui bloque la lumière, pour les chambres difficiles à assombrir.", "masque-de-nuit"),
            Make(20, Accessoire, "Bouchons d’oreilles en mousse", "Boîte de 20 paires en mousse souple, pour atténuer les bruits de la rue ou du voisinage.", "bouchons-oreilles"),
            Make(30, Literie, "Oreiller à mémoire de forme", "Oreiller ferme avec housse lavable en machine, disponible en deux hauteurs.", "oreiller-memoire"),
            Make(40, Literie, "Couette légère toutes saisons", "Couette respirante en fibres recyclées, pour une chambre gardée fraîche.", "couette-legere"),
            Make(50, Environnement, "Rideaux occultants", "Paire de rideaux épais qui assombrit la chambre, même en été.", "rideaux-occultants"),
            Make(60, Environnement, "Appareil à bruit blanc", "Petit appareil avec plusieurs sons continus et une minuterie d’arrêt.", "bruit-blanc"),
            Make(70, Reveil, "Réveil lumineux", "Réveil qui augmente progressivement la lumière avant l’heure choisie, avec radio et alarme sonore.", "reveil-lumineux"),
            Make(80, Aromatherapie, "Diffuseur d’huiles essentielles", "Diffuseur silencieux à arrêt automatique, avec veilleuse à intensité réglable.", "diffuseur"));

        await context.SaveChangesAsync();
    }
}
