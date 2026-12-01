// DTOs/Account/AccountDtos.cs — profil, export et suppression du compte (cahier des charges 4.A et 8, issue #32).
// Seulement des champs du modèle : AppUser (DateOfBirth, Timezone, TargetSleepHours, Goal) et UserPreference.
namespace sleeptracker.DTOs.Account;

/// <summary>Langues de l'interface, dans l'ordre du sélecteur du header.</summary>
public static class AccountLanguages
{
    public static IReadOnlyList<string> All { get; } = Array.AsReadOnly(new[] { "fr", "en", "es" });
}

public sealed record ProfileDto(
    string Email, DateOnly? DateOfBirth, string? Timezone, decimal? TargetSleepHours, string? Goal, string PreferredLanguage);

public sealed record UpdateProfileCommand(
    DateOnly? DateOfBirth, string? Timezone, decimal? TargetSleepHours, string? Goal, string? PreferredLanguage);

public enum ProfileSaveStatus
{
    Saved,
    InvalidInput,
    NotFound
}

public enum AccountDeletionStatus
{
    Deleted,
    /// <summary>
    /// Le compte a écrit des articles (Article.AuthorUserId, suppression restreinte) : il n'est pas supprimé.
    /// Le sort de ces articles est une décision d'équipe (issue #38 et suivantes).
    /// </summary>
    ArticleAuthor,
    NotFound,
    /// <summary>Retirer les rôles administratifs avant de supprimer le compte.</summary>
    AdministrativeAccount
}

/// <summary>Fichier JSON de toutes les données de l'utilisateur, et seulement les siennes.</summary>
public sealed record PersonalDataFileDto(byte[] Content, string FileName);
