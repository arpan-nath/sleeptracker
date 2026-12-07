// Pose CurrentCulture et CurrentUICulture le temps d'un bloc, puis restaure les précédentes.
// À utiliser dans le corps du test (méthode synchrone ou async) : la culture posée ici suit les appels awaités qui
// suivent, comme celle d'une requête HTTP. Toujours dans un using : la culture d'un test ne doit pas déborder.
using System.Globalization;

namespace sleeptracker.Tests.Support;

internal sealed class CultureScope : IDisposable
{
    private readonly CultureInfo _culture = CultureInfo.CurrentCulture;
    private readonly CultureInfo _uiCulture = CultureInfo.CurrentUICulture;

    private CultureScope(string culture) =>
        CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(culture);

    public static CultureScope Use(string culture) => new(culture);

    public void Dispose()
    {
        CultureInfo.CurrentCulture = _culture;
        CultureInfo.CurrentUICulture = _uiCulture;
    }
}
