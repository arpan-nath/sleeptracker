// Controllers/TrackingController.cs — suivi du sommeil (Tracking/Index)
// Ne dépend que de ISleepTrackingService : aucun calcul ni accès aux données ici.
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using sleeptracker.Models.ViewModels.Tracking;
using sleeptracker.Services;

namespace sleeptracker.Controllers;

// Réservé aux utilisateurs connectés : sans connexion, redirection vers /Identity/Account/Login.
[Authorize]
public class TrackingController(ISleepTrackingService sleepTracking, IUserClock userClock) : Controller
{
    private const string StatusKey = "TrackingStatus";
    private const string FormPrefix = nameof(SleepTrackingViewModel.Form);

    // Utilisateur connecté (garanti par [Authorize]). Sans identifiant, on s'arrête net plutôt que
    // de lire ou d'écrire des nuits sans propriétaire.
    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier) is { Length: > 0 } id
        ? id
        : throw new InvalidOperationException(
            "Utilisateur connecté sans identifiant (claim NameIdentifier absent) : impossible de lire ses nuits.");

    [HttpGet]
    public async Task<IActionResult> Index(int? edit)
    {
        var today = await userClock.GetTodayAsync(UserId);
        SleepEntryInputModel form;
        if (edit is not null)
        {
            var entry = await sleepTracking.GetEntryAsync(UserId, edit.Value);
            if (entry is null)
            {
                TempData[StatusKey] = "This night no longer exists.";
                return RedirectToAction(nameof(Index));
            }

            form = new SleepEntryInputModel
            {
                Id = entry.Id,
                Date = entry.Date,
                Bedtime = entry.Bedtime,
                WakeTime = entry.WakeTime,
                SleepOnsetMinutes = entry.SleepOnsetMinutes,
                Awakenings = entry.Awakenings,
                QualityRating = entry.QualityRating,
                RefreshmentRating = entry.RefreshmentRating,
                Notes = entry.Notes
            };
        }
        else
        {
            // « Aujourd'hui » dans le fuseau de l'utilisateur (date du réveil)
            form = new SleepEntryInputModel
            {
                Date = today,
                Bedtime = new TimeOnly(23, 0),
                WakeTime = new TimeOnly(7, 0)
            };
        }

        return View(await BuildPageAsync(form, today));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Save([Bind(Prefix = FormPrefix)] SleepEntryInputModel form)
    {
        // Date future : comparée à « aujourd'hui » de l'utilisateur, pas à la date du serveur
        var today = await userClock.GetTodayAsync(UserId);
        if (form.Date is { } date && date > today)
            ModelState.AddModelError($"{FormPrefix}.{nameof(form.Date)}", "The date cannot be in the future.");

        if (ModelState.IsValid)
        {
            switch (await sleepTracking.SaveAsync(UserId, form))
            {
                case SleepEntrySaveResult.Saved:
                    // TODO (#14) : ISleepScoreService.ComputeAndSaveAsync(UserId, form.Date) quand le service EF (#13)
                    // remplacera le faux service ; si la date d'une nuit modifiée change, recalculer aussi l'ancienne date.
                    TempData[StatusKey] = form.Id is null ? "Night saved." : "Night updated.";
                    return RedirectToAction(nameof(Index));

                case SleepEntrySaveResult.NotFound:
                    TempData[StatusKey] = "This night no longer exists.";
                    return RedirectToAction(nameof(Index));

                case SleepEntrySaveResult.DuplicateDate:
                    ModelState.AddModelError($"{FormPrefix}.{nameof(form.Date)}",
                        "A night is already recorded for this date. Edit it in the history or choose another date.");
                    break;

                case SleepEntrySaveResult.InvalidDuration:
                    ModelState.AddModelError($"{FormPrefix}.{nameof(form.SleepOnsetMinutes)}",
                        "These values leave no sleep time. Check your bedtime, wake-up time, time to fall asleep and awakenings.");
                    break;
            }
        }

        Response.StatusCode = StatusCodes.Status400BadRequest;
        return View(nameof(Index), await BuildPageAsync(form, today));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var deleted = await sleepTracking.DeleteAsync(UserId, id);
        // TODO (#14) : ISleepScoreService.ComputeAndSaveAsync(UserId, date de la nuit supprimée) : supprime son score
        // et recalcule la régularité des nuits suivantes.
        TempData[StatusKey] = deleted ? "Night deleted." : "This night no longer exists.";
        return RedirectToAction(nameof(Index));
    }

    /// <summary>Aperçu « Durée réelle » recalculé par le service pendant la saisie (fragment HTML).</summary>
    [HttpGet]
    public async Task<IActionResult> Duration(TimeOnly? bedtime, TimeOnly? wakeTime, int? sleepOnsetMinutes, int? awakenings)
    {
        // Une valeur illisible dans la query string donne simplement l'aperçu « à compléter ».
        ModelState.Clear();
        return PartialView("_Duration", await CalculateDurationAsync(bedtime, wakeTime, sleepOnsetMinutes, awakenings));
    }

    private async Task<SleepTrackingViewModel> BuildPageAsync(SleepEntryInputModel form, DateOnly today)
    {
        var entries = await sleepTracking.GetEntriesAsync(UserId);
        return new SleepTrackingViewModel
        {
            Form = form,
            Duration = await CalculateDurationAsync(form.Bedtime, form.WakeTime, form.SleepOnsetMinutes, form.Awakenings),
            Entries = entries,
            LatestScored = entries.FirstOrDefault(e => e.TotalScore is not null),
            Today = today
        };
    }

    private async Task<SleepDurationViewModel?> CalculateDurationAsync(
        TimeOnly? bedtime, TimeOnly? wakeTime, int? sleepOnsetMinutes, int? awakenings)
    {
        if (bedtime is null || wakeTime is null) return null;

        // Champs vides ou hors bornes pendant la saisie : l'aperçu reste dans les bornes du formulaire.
        var onset = Math.Clamp(sleepOnsetMinutes ?? 0, 0, SleepEntryInputModel.MaxSleepOnsetMinutes);
        var count = Math.Clamp(awakenings ?? 0, 0, SleepEntryInputModel.MaxAwakenings);
        var duration = await sleepTracking.CalculateDurationAsync(UserId, bedtime.Value, wakeTime.Value, onset, count);
        duration.IsEstimate = sleepOnsetMinutes is null || awakenings is null;
        return duration;
    }
}
