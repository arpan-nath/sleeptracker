using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;
using sleeptracker.Data;
using sleeptracker.DTOs.Email;
using sleeptracker.Enums;
using sleeptracker.Models;
using sleeptracker.Services.Email;
using sleeptracker.Services.Identity;

namespace sleeptracker.Services.Reports;

public sealed class WeeklySummaryService(
    ApplicationDbContext db,
    IEmailSender email,
    IOptions<PasswordResetOptions> links,
    IStringLocalizer<SharedResource> localizer,
    TimeProvider time)
{
    public bool IsAvailable => email.IsEnabled && PasswordResetOptions.IsValidBaseUrl(links.Value.PublicBaseUrl);

    public async Task<bool> SetSubscriptionAsync(string userId, bool enabled, CancellationToken cancellationToken)
    {
        var users = db.Users.Where(u => u.Id == userId);
        if (!enabled)
        {
            await users.ExecuteUpdateAsync(set => set.SetProperty(u => u.WeeklySummaryEmail, (string?)null), cancellationToken);
            return true;
        }

        if (!IsAvailable) return false;
        var active = users.Where(u => u.Status == AccountStatus.Active);
        var address = await active.Select(u => u.Email).SingleOrDefaultAsync(cancellationToken);
        if (!SmtpOptions.IsMailboxAddress(address)) return false;

        return await active.Where(u => u.Email == address)
            .ExecuteUpdateAsync(set => set.SetProperty(u => u.WeeklySummaryEmail, address), cancellationToken) == 1;
    }

    public async Task SendDueAsync(CancellationToken cancellationToken)
    {
        if (!IsAvailable) return;
        var reportsUrl = links.Value.PublicBaseUrl!.TrimEnd('/') + "/Reports";
        var now = time.GetUtcNow();
        var subscribers = await Subscribers().AsNoTracking()
            .Select(u => new { u.Id, u.Email, u.Timezone, u.LastWeeklySummaryWeek,
                Language = u.UserPreference == null ? null : u.UserPreference.PreferredLanguage })
            .ToListAsync(cancellationToken);

        foreach (var user in subscribers)
        {
            var local = TimeZoneInfo.ConvertTime(now, EntryTime.Zone(user.Timezone));
            // Attendre le lundi matin local et résumer la dernière semaine complète (lundi à dimanche).
            if (local.DayOfWeek == DayOfWeek.Monday && local.Hour < 8) continue;
            var today = DateOnly.FromDateTime(local.DateTime);
            var monday = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));
            if (user.LastWeeklySummaryWeek >= monday || !SmtpOptions.IsMailboxAddress(user.Email)) continue;

            var week = monday.AddDays(-7);
            var previousWeek = week.AddDays(-7);
            var scores = await db.SleepScores.AsNoTracking()
                .Where(s => s.UserId == user.Id && s.Date >= previousWeek && s.Date < monday)
                .Select(s => new { s.Date, s.TotalScore })
                .ToListAsync(cancellationToken);
            var current = scores.Where(s => s.Date >= week).Select(s => (decimal)s.TotalScore).ToArray();
            if (current.Length == 0) continue;
            var previous = scores.Where(s => s.Date < week).Select(s => (decimal?)s.TotalScore).Average();
            var message = BuildMessage(user.Email!, user.Language, reportsUrl, week, current.Average(), previous);

            // Réserver en base avant le SMTP : deux instances ne peuvent pas envoyer le même résumé.
            var claim = await Subscribers().Where(u => u.Id == user.Id && u.Email == user.Email
                    && (u.LastWeeklySummaryWeek == null || u.LastWeeklySummaryWeek < monday))
                .ExecuteUpdateAsync(set => set.SetProperty(u => u.LastWeeklySummaryWeek, monday), cancellationToken);
            if (claim == 0) continue;

            if (await email.SendAsync(message, cancellationToken) != EmailSendStatus.Sent)
            {
                // Un échec retourné par le serveur permet une nouvelle tentative. En cas d'interruption
                // pendant l'envoi, garder la réservation : le SMTP peut déjà avoir accepté le courriel.
                await db.Users.Where(u => u.Id == user.Id && u.LastWeeklySummaryWeek == monday)
                    .ExecuteUpdateAsync(set => set.SetProperty(u => u.LastWeeklySummaryWeek, user.LastWeeklySummaryWeek), cancellationToken);
            }
        }
    }

    private IQueryable<AppUser> Subscribers() => db.Users.Where(u =>
        u.Status == AccountStatus.Active && u.Email != null && u.WeeklySummaryEmail == u.Email
        && (from membership in db.UserRoles
            join role in db.Roles on membership.RoleId equals role.Id
            where membership.UserId == u.Id && (role.Name == "User" || role.Name == "Redacteur")
            select membership).Any());

    private EmailMessage BuildMessage(string address, string? language, string reportsUrl,
        DateOnly week, decimal average, decimal? previous)
    {
        var culture = CultureInfo.GetCultureInfo(language is "en" or "es" ? language : "fr");
        var originalCulture = CultureInfo.CurrentCulture;
        var originalUiCulture = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = culture;
            var trend = previous is { } prior
                ? localizer["Change from the previous week: {0:+0.#;-0.#;0} points.", average - prior]
                : localizer["The previous week has no scores for comparison."];
            return new EmailMessage(address, localizer["Your weekly SleepTrack summary"], string.Join("\n\n",
                localizer["Average sleep score from {0:d} to {1:d}: {2:0.#}/100.", week, week.AddDays(6), average].Value,
                trend.Value,
                localizer["Open Reports or manage your weekly summary: {0}", reportsUrl].Value));
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
            CultureInfo.CurrentUICulture = originalUiCulture;
        }
    }
}
