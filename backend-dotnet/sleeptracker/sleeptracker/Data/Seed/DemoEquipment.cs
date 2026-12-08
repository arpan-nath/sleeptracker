// Data/Seed/DemoEquipment.cs — produits affiliés de démonstration, ajoutés par DatabaseSeeder en développement
// seulement (jamais par une migration). Liens marchands fictifs (example.com) ; descriptions sans allégation de santé.
// Images locales (wwwroot/img/demo/materiel/, sources et licences dans SOURCES.md) : la démo fonctionne hors ligne.
// Idempotent : un produit déjà présent (même lien marchand) n'est pas recréé ; il ne reçoit l'image définie ici que si
// la sienne est vide (null ou blanche) : une image choisie par un admin n'est jamais écrasée. De même, il reçoit les
// versions anglaise et espagnole qui lui manquent (#96), sans remplacer une traduction déjà saisie, et seulement si son
// nom et sa description français sont encore ceux d'origine (sinon la traduction ne correspondrait plus à la fiche).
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
        Equipment Make(int order, int category, string name, string description, string slug, string image,
            (string Name, string Description) en, (string Name, string Description) es) => new()
        {
            DisplayOrder = order, CategoryId = category, Name = name, Description = description,
            ImageUrl = Image(image),
            AffiliateUrl = $"https://www.example.com/sleeptrack/{slug}",
            Translations =
            [
                new() { Language = "en", Name = en.Name, Description = en.Description },
                new() { Language = "es", Name = es.Name, Description = es.Description }
            ]
        };

        var demo = new[]
        {
            Make(10, Accessoire, "Masque de nuit en coton", "Masque doux et réglable qui bloque la lumière, pour les chambres difficiles à assombrir.", "masque-de-nuit", "masque-de-nuit",
                ("Cotton sleep mask", "Soft, adjustable mask that blocks light, for bedrooms that are hard to darken."),
                ("Antifaz de algodón", "Antifaz suave y ajustable que bloquea la luz, para dormitorios difíciles de oscurecer.")),
            Make(20, Accessoire, "Bouchons d’oreilles en mousse", "Boîte de 20 paires en mousse souple, pour atténuer les bruits de la rue ou du voisinage.", "bouchons-oreilles", "bouchons-oreilles-mousse",
                ("Foam earplugs", "Box of 20 pairs in soft foam, to muffle noise from the street or the neighbors."),
                ("Tapones de espuma para los oídos", "Caja de 20 pares de espuma suave, para atenuar el ruido de la calle o de los vecinos.")),
            Make(30, Literie, "Oreiller à mémoire de forme", "Oreiller ferme avec housse lavable en machine, disponible en deux hauteurs.", "oreiller-memoire", "oreiller-memoire-de-forme",
                ("Memory foam pillow", "Firm pillow with a machine-washable cover, available in two heights."),
                ("Almohada viscoelástica", "Almohada firme con funda lavable a máquina, disponible en dos alturas.")),
            Make(40, Literie, "Couette légère toutes saisons", "Couette respirante en fibres recyclées, pour une chambre gardée fraîche.", "couette-legere", "couette-legere",
                ("Lightweight all-season comforter", "Breathable comforter made from recycled fibers, for a bedroom kept cool."),
                ("Edredón ligero para todo el año", "Edredón transpirable de fibras recicladas, para un dormitorio fresco.")),
            Make(50, Environnement, "Rideaux occultants", "Paire de rideaux épais qui assombrit la chambre, même en été.", "rideaux-occultants", "rideaux-occultants",
                ("Blackout curtains", "Pair of thick curtains that darken the bedroom, even in summer."),
                ("Cortinas opacas", "Par de cortinas gruesas que oscurecen el dormitorio, incluso en verano.")),
            Make(60, Environnement, "Appareil à bruit blanc", "Petit appareil avec plusieurs sons continus et une minuterie d’arrêt.", "bruit-blanc", "appareil-bruit-blanc",
                ("White noise machine", "Small device with several continuous sounds and a shut-off timer."),
                ("Aparato de ruido blanco", "Pequeño aparato con varios sonidos continuos y un temporizador de apagado.")),
            Make(70, Reveil, "Réveil lumineux", "Réveil qui augmente progressivement la lumière avant l’heure choisie, avec radio et alarme sonore.", "reveil-lumineux", "reveil-lumineux",
                ("Sunrise alarm clock", "Alarm clock that gradually brightens before the chosen time, with a radio and a sound alarm."),
                ("Despertador luminoso", "Despertador que aumenta la luz poco a poco antes de la hora elegida, con radio y alarma sonora.")),
            Make(80, Aromatherapie, "Diffuseur d’huiles essentielles", "Diffuseur silencieux à arrêt automatique, avec veilleuse à intensité réglable.", "diffuseur", "diffuseur-huiles-essentielles",
                ("Essential oil diffuser", "Quiet diffuser with automatic shut-off and a dimmable night light."),
                ("Difusor de aceites esenciales", "Difusor silencioso con apagado automático y luz nocturna de intensidad regulable."))
        };

        // Regroupé en mémoire : deux lignes avec le même lien (saisie manuelle) n'arrêtent pas le démarrage
        var existing = (await context.Equipment
                .Include(e => e.Translations)
                .Where(e => e.AffiliateUrl.StartsWith("https://www.example.com/sleeptrack/"))
                .ToListAsync())
            .GroupBy(e => e.AffiliateUrl)
            .ToDictionary(g => g.Key, g => g.First());
        foreach (var item in demo)
        {
            if (!existing.TryGetValue(item.AffiliateUrl, out var current))
                context.Equipment.Add(item);
            else
            {
                if (string.IsNullOrWhiteSpace(current.ImageUrl))
                    current.ImageUrl = item.ImageUrl;
                if (current.Name == item.Name && current.Description == item.Description)
                    foreach (var translation in item.Translations.Where(t => current.Translations.All(c => c.Language != t.Language)))
                        current.Translations.Add(translation);
            }
        }

        await context.SaveChangesAsync();
    }
}
