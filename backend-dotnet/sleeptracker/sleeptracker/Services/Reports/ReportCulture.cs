// Services/Reports/ReportCulture.cs — langues du texte des rapports (fr, en, es, comme Program.cs) et changement
// temporaire de culture (CurrentCulture et CurrentUICulture), toujours restaurée à la fin du bloc using.
using System.Globalization;

namespace sleeptracker.Services.Reports;

public static class ReportCulture
{
    /// <summary>Langues de l'interface, dans l'ordre de Program.cs (fr par défaut).</summary>
    public static readonly IReadOnlyList<string> Languages = ["fr", "en", "es"];

    /// <summary>Langue courante (« fr » pour fr-CA).</summary>
    public static string Current => Language(CultureInfo.CurrentUICulture);

    public static string Language(CultureInfo culture) => culture.TwoLetterISOLanguageName;

    /// <summary>Pose la culture le temps d'un bloc using, puis restaure la précédente.</summary>
    public static IDisposable Use(string culture) => new Scope(CultureInfo.GetCultureInfo(culture));

    private sealed class Scope : IDisposable
    {
        private readonly CultureInfo _culture = CultureInfo.CurrentCulture;
        private readonly CultureInfo _uiCulture = CultureInfo.CurrentUICulture;

        public Scope(CultureInfo culture) => CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = culture;

        public void Dispose()
        {
            CultureInfo.CurrentCulture = _culture;
            CultureInfo.CurrentUICulture = _uiCulture;
        }
    }
}
