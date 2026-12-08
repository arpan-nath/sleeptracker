namespace sleeptracker.Models;

// Nom et description d'un produit en anglais ou en espagnol (#96). Le français reste dans Equipment, comme dans le
// modèle du cahier des charges : c'est la version de référence, affichée quand la traduction manque.
public class EquipmentTranslation
{
    public int EquipmentId { get; set; }
    public Equipment Equipment { get; set; } = null!;

    // Code de langue à deux lettres : "en" ou "es" (EquipmentLanguages.Translated)
    public string Language { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
}
