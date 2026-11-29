using sleeptracker.DTOs.Credits;

namespace sleeptracker.Services;

public interface ICreditService
{
    /// <summary>
    /// Solde et historique de l'utilisateur, du plus récent au plus ancien, avec les forfaits actifs.
    /// Sans transaction : solde nul et historique vide. L'appelant fournit l'identifiant authentifié.
    /// </summary>
    Task<CreditOverviewDto> GetAsync(string userId, CancellationToken cancellationToken = default);

    /// <summary>Forfaits actifs, dans l'ordre d'affichage. Sans utilisateur : sert aussi à la page d'accueil (issue #59).</summary>
    Task<IReadOnlyList<CreditPackageDto>> GetActivePackagesAsync(CancellationToken cancellationToken = default);
}
