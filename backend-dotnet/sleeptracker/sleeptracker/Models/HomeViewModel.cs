using sleeptracker.DTOs.Credits;

namespace sleeptracker.Models;

/// <summary>
/// Page d'accueil (Views/Home/Index.cshtml, issue #59). Les règles citées par la page (crédits offerts, forfait,
/// minutes par réveil, fenêtre de la régularité) sont lues dans le code et la configuration, jamais recopiées :
/// la page ne contredit donc ni la page Crédits ni le calcul du score.
/// </summary>
public sealed record HomeViewModel(
    bool IsAuthenticated,
    int FreeCredits,
    CreditPackageDto? Package,
    int MinutesPerAwakening,
    int RoutineWindowDays);
