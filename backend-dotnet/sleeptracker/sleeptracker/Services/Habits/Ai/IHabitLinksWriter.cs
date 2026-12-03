// Services/Habits/Ai/IHabitLinksWriter.cs — formulation par l'IA des liens habitudes → score (évolution #55).
// Même mécanisme que les rapports (IAiReportWriter, Reports:Ai:Provider) : Ollama si configuré, texte de démonstration
// en développement et en tests, indisponible ailleurs tant que le fournisseur n'est pas choisi (#51).
// Le rédacteur reçoit seulement les chiffres agrégés de HabitScoreLinks : jamais le nom, le courriel, les notes,
// l'identifiant ni les dates de l'utilisateur. Il ne calcule rien.
using sleeptracker.DTOs.Habits;

namespace sleeptracker.Services.Habits.Ai;

public interface IHabitLinksWriter
{
    /// <summary>Faux si aucun fournisseur n'est configuré : la page garde alors le texte sans IA.</summary>
    bool IsAvailable { get; }

    /// <summary>« ai » ou « demo » (voir <see cref="HabitLinksNarrativeDto"/>).</summary>
    string Source { get; }

    /// <summary>
    /// Une à trois phrases dans la langue de <see cref="System.Globalization.CultureInfo.CurrentUICulture"/>.
    /// Appelé seulement si <see cref="HabitLinksDto.HasComparisons"/> ; une exception fait garder le texte sans IA.
    /// </summary>
    Task<string> WriteAsync(HabitLinksDto links, CancellationToken cancellationToken = default);
}
