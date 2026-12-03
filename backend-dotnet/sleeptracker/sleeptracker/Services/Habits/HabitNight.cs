// Services/Habits/HabitNight.cs — convention journée d'habitudes ↔ nuit, pour les liens habitudes → score (#55)
// et les expériences personnelles (#56). Une nuit porte la date du réveil (documentation/decisions.md) : les
// habitudes de la journée D (caféine de l'après-midi, écrans du soir…) précèdent la nuit qui commence le soir de D
// et se termine le matin de D + 1, datée D + 1. C'est cette nuit-là qu'on leur associe.
// Le score d'habitudes, lui, ne dépend que des habitudes et reste rangé avec le SleepScore de même date.
namespace sleeptracker.Services.Habits;

public static class HabitNight
{
    /// <summary>Nuit associée à la journée d'habitudes <paramref name="habitDay"/> : celle qui suit, datée du lendemain.</summary>
    public static DateOnly NightAfter(DateOnly habitDay) => habitDay.AddDays(1);

    /// <summary>Journée d'habitudes associée à la nuit datée <paramref name="night"/> : la veille.</summary>
    public static DateOnly HabitDayBefore(DateOnly night) => night.AddDays(-1);
}
