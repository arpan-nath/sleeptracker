// Services/Habits/HabitLinksService.cs — liens habitudes → score (évolution #55) : lit les journées d'habitudes et
// le SleepScore de la nuit qui suit (HabitNight, filtrés par userId), délègue le calcul à HabitScoreLinks et la formulation à
// IHabitLinksWriter. Sans fournisseur d'IA, ou si l'IA échoue, le texte sans IA (HabitLinksText) est gardé.
// Aucun crédit n'est débité (seuls les rapports premium en consomment, cahier des charges 4.F).
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;
using sleeptracker.Data;
using sleeptracker.DTOs.Habits;
using sleeptracker.Services.Habits.Ai;
using sleeptracker.Services.Scoring;

namespace sleeptracker.Services.Habits;

public interface IHabitLinksService
{
    /// <summary>Un fournisseur d'IA (ou la démonstration) peut-il formuler les liens ?</summary>
    bool CanFormulate { get; }

    /// <summary>Comparaisons des 90 derniers jours, jusqu'à <paramref name="today"/> inclus.</summary>
    Task<HabitLinksDto> GetAsync(string userId, DateOnly today, CancellationToken cancellationToken = default);

    /// <summary>Formulation sans IA, dans la langue de l'interface ; null sans habitude comparable.</summary>
    string? FallbackText(HabitLinksDto links);

    /// <summary>
    /// Formulation par l'IA (ou la démonstration). Le rappel « association, pas une cause » est affiché à part par la page.
    /// Repli sans IA si le fournisseur est absent ou échoue ; null sans habitude comparable.
    /// </summary>
    Task<HabitLinksNarrativeDto?> GetNarrativeAsync(string userId, DateOnly today, CancellationToken cancellationToken = default);
}

public sealed class HabitLinksService(
    ApplicationDbContext db,
    IOptions<ScoringOptions> options,
    IHabitLinksWriter writer,
    IMemoryCache cache,
    HabitLinksAiGate gate,
    IStringLocalizer<SharedResource> localizer,
    ILogger<HabitLinksService> logger) : IHabitLinksService
{
    /// <summary>Une formulation réussie reste valable tant que les chiffres et la langue ne changent pas.</summary>
    internal static readonly TimeSpan SuccessLifetime = TimeSpan.FromHours(12);

    /// <summary>Après un échec, le texte sans IA est gardé un moment pour ne pas relancer l'IA à chaque visite.</summary>
    internal static readonly TimeSpan FailureLifetime = TimeSpan.FromMinutes(5);

    public bool CanFormulate => writer.IsAvailable;

    public async Task<HabitLinksDto> GetAsync(string userId, DateOnly today, CancellationToken cancellationToken = default)
    {
        var start = HabitScoreLinks.WindowStart(today);
        var nights = await LoadPairsAsync(db, userId, start, today, cancellationToken);
        return HabitScoreLinks.Compute(nights, options.Value.Habits, start, today);
    }

    /// <summary>
    /// Journées d'habitudes et Score de Sommeil de la nuit qui suit (HabitNight), pour les nuits datées de
    /// <paramref name="firstNight"/> à <paramref name="lastNight"/>. Filtré par utilisateur.
    /// </summary>
    public static async Task<List<(Models.HabitEntry Habit, int Score)>> LoadPairsAsync(
        ApplicationDbContext db, string userId, DateOnly firstNight, DateOnly lastNight, CancellationToken cancellationToken)
    {
        var scores = await db.SleepScores.AsNoTracking()
            .Where(s => s.UserId == userId && s.Date >= firstNight && s.Date <= lastNight)
            .ToDictionaryAsync(s => s.Date, s => s.TotalScore, cancellationToken);
        return HabitScoreLinks.Pair(await LoadHabitDaysAsync(db, userId, firstNight, lastNight, cancellationToken), scores);
    }

    /// <summary>
    /// Journées d'habitudes qui précèdent les nuits datées de <paramref name="firstNight"/> à <paramref name="lastNight"/>.
    /// Les rapports les associent aux scores qu'ils ont déjà lus, pour que tout le rapport repose sur les mêmes chiffres.
    /// </summary>
    public static Task<List<Models.HabitEntry>> LoadHabitDaysAsync(
        ApplicationDbContext db, string userId, DateOnly firstNight, DateOnly lastNight, CancellationToken cancellationToken)
    {
        // La toute première date représentable n'a pas de veille : la fenêtre commence alors à cette date
        var firstDay = firstNight == DateOnly.MinValue ? firstNight : HabitNight.HabitDayBefore(firstNight);
        var lastDay = lastNight == DateOnly.MinValue ? lastNight : HabitNight.HabitDayBefore(lastNight);
        return db.HabitEntries.AsNoTracking()
            .Where(h => h.UserId == userId && h.Date >= firstDay && h.Date <= lastDay)
            .ToListAsync(cancellationToken);
    }

    public string? FallbackText(HabitLinksDto links) => HabitLinksText.Fallback(localizer, links);

    public async Task<HabitLinksNarrativeDto?> GetNarrativeAsync(string userId, DateOnly today, CancellationToken cancellationToken = default)
    {
        var links = await GetAsync(userId, today, cancellationToken);
        if (FallbackText(links) is not { } fallback) return null;
        var fallbackNarrative = new HabitLinksNarrativeDto(fallback, HabitLinksNarrativeDto.Fallback);
        if (!writer.IsAvailable) return fallbackNarrative;

        var key = CacheKey(userId, links);
        if (cache.TryGetValue(key, out HabitLinksNarrativeDto? cached) && cached is not null) return cached;

        // Formulation facultative : si le modèle travaille déjà pour une autre requête, on n'attend pas (le délai
        // configuré ne couvrirait pas l'attente) et le texte sans IA est renvoyé, sans le mettre en cache.
        if (!await gate.Semaphore.WaitAsync(TimeSpan.Zero, cancellationToken)) return fallbackNarrative;
        try
        {
            // Une autre requête a pu formuler les mêmes chiffres juste avant
            if (cache.TryGetValue(key, out cached) && cached is not null) return cached;

            HabitLinksNarrativeDto result;
            TimeSpan lifetime;
            try
            {
                result = new HabitLinksNarrativeDto(await writer.WriteAsync(links, cancellationToken), writer.Source);
                lifetime = SuccessLifetime;
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                // Message neutre seulement : l'exception d'un fournisseur ne doit pas reprendre sa réponse.
                logger.LogWarning("Formulation IA des liens habitudes → score indisponible ({Error}) : texte sans IA gardé.",
                    ex.GetType().Name);
                result = fallbackNarrative;
                lifetime = FailureLifetime;
            }

            cache.Set(key, result, lifetime);
            return result;
        }
        finally
        {
            gate.Semaphore.Release();
        }
    }

    // Clé : utilisateur, langue et chiffres comparés. Un changement de saisie ou de langue donne une nouvelle formulation.
    private static string CacheKey(string userId, HabitLinksDto links)
    {
        var figures = JsonSerializer.Serialize(new
        {
            links.WindowDays, links.MinimumNightsPerSide, links.SimilarThreshold,
            Habits = links.Habits.Where(h => h.Status != HabitLinkStatus.Insufficient)
        });
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(figures)));
        return $"habit-links:{userId}:{CultureInfo.CurrentUICulture.Name}:{hash}";
    }
}

/// <summary>
/// Une formulation IA des liens à la fois pour toute l'app (singleton) : le modèle local sert aussi les rapports
/// et traite une requête à la fois.
/// </summary>
public sealed class HabitLinksAiGate
{
    public SemaphoreSlim Semaphore { get; } = new(1, 1);
}
