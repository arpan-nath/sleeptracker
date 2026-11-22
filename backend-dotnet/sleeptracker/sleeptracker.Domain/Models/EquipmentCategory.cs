namespace sleeptracker.Models;

// Table de référence : remplace l'ancien texte libre Equipment.Category.
// Ajouter une catégorie = ajouter une ligne, sans migration.
public class EquipmentCategory
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public ICollection<Equipment> Equipment { get; set; } = new List<Equipment>();
}
