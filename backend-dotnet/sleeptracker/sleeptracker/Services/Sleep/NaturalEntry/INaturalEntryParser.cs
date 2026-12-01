// Services/Sleep/NaturalEntry/INaturalEntryParser.cs — lecture d'une phrase décrivant une nuit (#58).
// Même schéma que les rapports (IAiReportWriter) : Ollama si Reports:Ai:Provider = Ollama, texte de démonstration en
// développement et en tests, indisponible ailleurs. Fournisseur d'IA définitif à choisir (#51).
// L'analyseur reçoit seulement la phrase et la date du jour : jamais le nom, le courriel ni les autres nuits.
namespace sleeptracker.Services.Sleep.NaturalEntry;

public interface INaturalEntryParser
{
    /// <summary>Faux si aucun fournisseur n'est configuré : la demande est refusée et la zone de saisie masquée.</summary>
    bool IsAvailable { get; }

    /// <summary>Vrai pour la lecture de démonstration, sans IA (affiché à l'utilisateur).</summary>
    bool IsDemo { get; }

    /// <summary>
    /// Valeurs brutes lues dans <paramref name="sentence"/>, toujours vérifiées ensuite par
    /// <see cref="NaturalEntryValidator.Validate"/>. Une exception = analyse échouée (rien n'est prérempli).
    /// </summary>
    Task<NaturalEntryCandidate> ParseAsync(string sentence, DateOnly today, CancellationToken cancellationToken = default);
}

public sealed class UnavailableNaturalEntryParser : INaturalEntryParser
{
    public bool IsAvailable => false;
    public bool IsDemo => false;

    public Task<NaturalEntryCandidate> ParseAsync(string sentence, DateOnly today, CancellationToken cancellationToken = default) =>
        throw new InvalidOperationException("Aucun fournisseur d'IA n'est configuré pour la saisie en langage naturel.");
}
