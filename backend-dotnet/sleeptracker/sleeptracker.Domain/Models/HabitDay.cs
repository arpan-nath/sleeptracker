// Models/HabitDay.cs — une journée d'habitudes lue par le service, avec le score d'habitudes de la même date.
namespace sleeptracker.Models;

/// <summary>Journée d'habitudes de l'utilisateur (lue sans suivi EF), avec son score d'habitudes.</summary>
/// <param name="Entry">La journée enregistrée.</param>
/// <param name="HabitScore">SleepScore.HabitScore de la même date (0-100, informatif) ; null tant qu'il n'est pas calculé.</param>
public sealed record HabitDay(HabitEntry Entry, int? HabitScore);
