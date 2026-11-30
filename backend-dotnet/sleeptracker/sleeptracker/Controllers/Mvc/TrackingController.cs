using sleeptracker.DTOs.Sleep;
// Controllers/Mvc/TrackingController.cs — suivi du sommeil (Tracking/Index)
// Ne dépend que de ISleepTrackingService : aucun calcul ni accès aux données ici.
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using sleeptracker.Models.ViewModels.Tracking;
using sleeptracker.Services;

namespace sleeptracker.Controllers;

// Réservé aux utilisateurs connectés : sans connexion, redirection vers /Identity/Account/Login.
[Authorize(Policy = "UserSpace")]
public class TrackingController(ISleepTrackingService sleepTracking, IUserClock userClock) : Controller
{
    private const string StatusKey = "TrackingStatus";
    private const string FormPrefix = nameof(SleepTrackingViewModel.Form);

    // Utilisateur connecté (garanti par [Authorize(Policy = "UserSpace")]). Sans identifiant, on s'arrête net plutôt que
    // de lire ou d'écrire des nuits sans propriétaire.
    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier) is { Length: > 0 } id
        ? id
        : throw new InvalidOperationException(
            "Utilisateur connecté sans identifiant (claim NameIdentifier absent) : impossible de lire ses nuits.");

    [HttpGet]
    public async Task<IActionResult> Index(int? edit)
    {
        var today = await userClock.GetTodayAsync(UserId, HttpContext.RequestAborted);
        SleepEntryInputModel form;
        if (edit is not null)
        {
            var entry = await sleepTracking.GetEntryAsync(UserId, edit.Value, HttpContext.RequestAborted);
            if (entry is null)
            {
                TempData[StatusKey] = "This night no longer exists.";
                return RedirectToAction(nameof(Index));
            }

            form = entry.ToInputModel();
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
        // Date utilisée au réaffichage ; la validation de la date appartient au service.
        var today = await userClock.GetTodayAsync(UserId, HttpContext.RequestAborted);

        if (ModelState.IsValid)
        {
            var result = await sleepTracking.SaveAsync(UserId, form.ToCommand(), HttpContext.RequestAborted);
            switch (result.Status)
            {
                case SleepEntrySaveResult.InvalidDuration:
                case SleepEntrySaveResult.InvalidInput:
                    foreach (var error in result.Errors)
                        ModelState.AddModelError($"{FormPrefix}.{error.Field}", error.MessageKey);
                    break;

                case SleepEntrySaveResult.Saved:
                    TempData[StatusKey] = form.Id is null ? "Night saved." : "Night updated.";
                    return RedirectToAction(nameof(Index));

                case SleepEntrySaveResult.NotFound:
                    TempData[StatusKey] = "This night no longer exists.";
                    return RedirectToAction(nameof(Index));

                case SleepEntrySaveResult.DuplicateDate:
                    ModelState.AddModelError($"{FormPrefix}.{nameof(form.Date)}",
                        "A night is already recorded for this date. Edit it in the history or choose another date.");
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
        var deleted = await sleepTracking.DeleteAsync(UserId, id, HttpContext.RequestAborted);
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
        var entries = (await sleepTracking.GetEntriesAsync(UserId, HttpContext.RequestAborted)).Select(e => e.ToViewModel()).ToList();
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
        var duration = await sleepTracking.CalculateDurationAsync(UserId, bedtime.Value, wakeTime.Value, onset, count, HttpContext.RequestAborted);
        return duration.ToViewModel(isEstimate: sleepOnsetMinutes is null || awakenings is null);
    }
}
