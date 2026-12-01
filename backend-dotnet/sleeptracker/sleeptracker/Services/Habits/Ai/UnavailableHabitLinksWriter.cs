// Services/Habits/Ai/UnavailableHabitLinksWriter.cs — aucun fournisseur d'IA configuré (hors développement et tests) :
// la page garde le texte sans IA, sans appel externe.
using sleeptracker.DTOs.Habits;

namespace sleeptracker.Services.Habits.Ai;

public sealed class UnavailableHabitLinksWriter : IHabitLinksWriter
{
    public bool IsAvailable => false;
    public string Source => HabitLinksNarrativeDto.Fallback;

    public Task<string> WriteAsync(HabitLinksDto links, CancellationToken cancellationToken = default) =>
        throw new InvalidOperationException("Aucun fournisseur d'IA n'est configuré (voir documentation/rapports.md).");
}
