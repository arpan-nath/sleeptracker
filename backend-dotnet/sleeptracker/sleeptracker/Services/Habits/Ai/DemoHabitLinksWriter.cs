// Services/Habits/Ai/DemoHabitLinksWriter.cs — texte de démonstration, sans IA, en développement et dans les tests
// seulement (fournisseur d'IA à décider, issue #51). Reprend la formulation sans IA ; la page l'indique.
using Microsoft.Extensions.Localization;
using sleeptracker.DTOs.Habits;

namespace sleeptracker.Services.Habits.Ai;

public sealed class DemoHabitLinksWriter(IStringLocalizer<SharedResource> localizer) : IHabitLinksWriter
{
    public bool IsAvailable => true;
    public string Source => HabitLinksNarrativeDto.Demo;

    public Task<string> WriteAsync(HabitLinksDto links, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(HabitLinksText.Fallback(localizer, links)
            ?? throw new InvalidOperationException("Aucune habitude comparable : rien à formuler."));
    }
}
