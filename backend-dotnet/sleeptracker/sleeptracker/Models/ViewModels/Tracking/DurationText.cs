// Models/ViewModels/Tracking/DurationText.cs — mise en forme localisée d'une durée (« 7 h 25 », « 45 min »)
// Affichage seulement : les durées elles-mêmes viennent du service.
using Microsoft.Extensions.Localization;

namespace sleeptracker.Models.ViewModels.Tracking;

public static class DurationText
{
    /// <summary>« 7 h 25 » ; sous une heure, « 45 min ».</summary>
    public static string Format(IStringLocalizer localizer, int minutes)
    {
        minutes = Math.Abs(minutes);
        return minutes < 60
            ? localizer["{0} min", minutes]
            : localizer["{0} h {1:00}", minutes / 60, minutes % 60];
    }
}
