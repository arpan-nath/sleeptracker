// Data/Seed/DemoEquipment.cs — produits affiliés de démonstration, ajoutés par DatabaseSeeder en développement
// seulement (jamais par une migration). Liens marchands fictifs (example.com) ; descriptions sans allégation de santé.
// Images locales (wwwroot/img/demo/materiel/, sources et licences dans SOURCES.md) : la démo fonctionne hors ligne.
// Idempotent : un produit déjà présent (même lien marchand) n'est pas recréé ; il ne reçoit l'image définie ici que si
// la sienne est vide (null ou blanche) : une image choisie par un admin n'est jamais écrasée.
using Microsoft.EntityFrameworkCore;
using sleeptracker.Models;

namespace sleeptracker.Data.Seed;

public static class DemoEquipment
{
    // Id des catégories créées par ReferenceData (HasData)
    private const int Accessoire = 1, Literie = 2, Aromatherapie = 3, Environnement = 4, Reveil = 5;

    // Chemin d'une image locale de wwwroot/img/demo/materiel/ (aussi utilisé par le jeu manuel)
    internal static string Image(string name) => $"/img/demo/materiel/{name}.webp";

    public static async Task SeedAsync(ApplicationDbContext context)
    {
        Equipment Make(int order, int category, string name, string description, string slug, string image) => new()
        {
            DisplayOrder = order, CategoryId = category, Name = name, Description = description,
            ImageUrl = Image(image),
            AffiliateUrl = $"https://www.example.com/sleeptrack/{slug}"
        };

        var demo = new[]
        {
            Make(10, Accessoire, "Masque de nuit en coton", "Masque doux et réglable qui bloque la lumière, pour les chambres difficiles à assombrir.", "masque-de-nuit", "masque-de-nuit"),
            Make(20, Accessoire, "Bouchons d’oreilles en mousse", "Boîte de 20 paires en mousse souple, pour atténuer les bruits de la rue ou du voisinage.", "bouchons-oreilles", "bouchons-oreilles-mousse"),
            Make(30, Literie, "Oreiller à mémoire de forme", "Oreiller ferme avec housse lavable en machine, disponible en deux hauteurs.", "oreiller-memoire", "oreiller-memoire-de-forme"),
            Make(40, Literie, "Couette légère toutes saisons", "Couette respirante en fibres recyclées, pour une chambre gardée fraîche.", "couette-legere", "couette-legere"),
            Make(50, Environnement, "Rideaux occultants", "Paire de rideaux épais qui assombrit la chambre, même en été.", "rideaux-occultants", "rideaux-occultants"),
            Make(60, Environnement, "Appareil à bruit blanc", "Petit appareil avec plusieurs sons continus et une minuterie d’arrêt.", "bruit-blanc", "appareil-bruit-blanc"),
            Make(70, Reveil, "Réveil lumineux", "Réveil qui augmente progressivement la lumière avant l’heure choisie, avec radio et alarme sonore.", "reveil-lumineux", "reveil-lumineux"),
            Make(80, Aromatherapie, "Diffuseur d’huiles essentielles", "Diffuseur silencieux à arrêt automatique, avec veilleuse à intensité réglable.", "diffuseur", "diffuseur-huiles-essentielles")
        };

        // Regroupé en mémoire : deux lignes avec le même lien (saisie manuelle) n'arrêtent pas le démarrage
        var existing = (await context.Equipment
                .Where(e => e.AffiliateUrl.StartsWith("https://www.example.com/sleeptrack/"))
                .ToListAsync())
            .GroupBy(e => e.AffiliateUrl)
            .ToDictionary(g => g.Key, g => g.First());
        foreach (var item in demo)
        {
            if (!existing.TryGetValue(item.AffiliateUrl, out var current))
                context.Equipment.Add(item);
            else if (string.IsNullOrWhiteSpace(current.ImageUrl))
                current.ImageUrl = item.ImageUrl;
        }

        await context.SaveChangesAsync();
    }
}
