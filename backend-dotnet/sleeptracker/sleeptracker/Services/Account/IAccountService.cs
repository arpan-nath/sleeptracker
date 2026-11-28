// Services/Account/IAccountService.cs — profil, export et suppression du compte (issue #32). Toujours pour l'utilisateur
// connecté : l'identifiant vient de la session, jamais du formulaire.
using sleeptracker.DTOs.Account;
using sleeptracker.DTOs.Common;

namespace sleeptracker.Services.Account;

public interface IAccountService
{
    Task<ProfileDto?> GetProfileAsync(string userId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Valide puis enregistre le profil et la langue préférée. Un nouvel objectif d'heures recalcule tous les scores
    /// (la durée est notée par rapport à cet objectif) ; un nouveau fuseau change « aujourd'hui » pour le suivi.
    /// </summary>
    Task<SaveResult<ProfileSaveStatus>> UpdateProfileAsync(string userId, UpdateProfileCommand command, CancellationToken cancellationToken = default);

    /// <summary>Export JSON : compte, préférences, nuits, habitudes, scores, rapports, transactions, commandes, commentaires et j'aime.</summary>
    Task<PersonalDataFileDto?> ExportAsync(string userId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Supprime le compte et ses données personnelles (cascade), ainsi que les PDF de ses rapports.
    /// Commandes et transactions de crédits sont gardées pour la comptabilité, anonymisées ; les journaux d'audit
    /// perdent le lien vers le compte. Le mot de passe est vérifié par l'appelant.
    /// </summary>
    Task<AccountDeletionStatus> DeleteAsync(string userId, CancellationToken cancellationToken = default);
}
