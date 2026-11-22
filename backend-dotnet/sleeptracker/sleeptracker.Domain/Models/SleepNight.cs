// Models/SleepNight.cs — une nuit lue par le suivi du sommeil, avec les valeurs calculées que l'entité n'a pas.
namespace sleeptracker.Models;

/// <summary>Nuit de l'utilisateur (lue sans suivi EF), avec sa durée réelle et le score de la nuit.</summary>
/// <param name="Entry">La nuit enregistrée.</param>
/// <param name="ActualSleepMinutes">Durée réelle de sommeil, calculée par le service.</param>
/// <param name="TotalScore">SleepScore.TotalScore de la même date (0-100) ; null tant qu'il n'est pas calculé.</param>
public sealed record SleepNight(SleepEntry Entry, int ActualSleepMinutes, int? TotalScore);
