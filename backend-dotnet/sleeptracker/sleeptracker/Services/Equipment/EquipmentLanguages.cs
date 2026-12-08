// Services/Equipment/EquipmentLanguages.cs — langues du nom et de la description des produits (#96).
// Le français est dans Equipment (version de référence) ; l'anglais et l'espagnol dans EquipmentTranslation.
using System.Globalization;

namespace sleeptracker.Services;

public static class EquipmentLanguages
{
    public static readonly IReadOnlyList<string> Translated = ["en", "es"];

    /// <summary>
    /// Traduction à afficher pour la langue d'interface courante : "en" ou "es", sinon null (français ou langue non
    /// prise en charge). Une traduction absente laisse le nom et la description en français.
    /// </summary>
    public static string? Current()
    {
        var language = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        return Translated.Contains(language, StringComparer.Ordinal) ? language : null;
    }
}
