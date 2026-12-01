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
    private const string NoPreviousNightKey =
        "No night is recorded for yesterday, so there are no values to reuse. Fill in the form below.";
    private const string DuplicateDateKey =
        "A night is already recorded for this date. Edit it in the history or choose another date.";

    // Utilisateur connecté (garanti par [Authorize(Policy = "UserSpace")]). Sans identifiant, on s'arrête net plutôt que
    // de lire ou d'écrire des nuits sans propriétaire.
    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier) is { Length: > 0 } id
        ? id
        : throw new InvalidOperationException(
            "Utilisateur connecté sans identifiant (claim NameIdentifier absent) : impossible de lire ses nuits.");

    /// <param name="edit">Nuit à modifier.</param>
    /// <param name="express">Saisie express : formulaire prérempli avec les valeurs de la veille, modifiables avant l'enregistrement.</param>
    [HttpGet]
    public async Task<IActionResult> Index(int? edit, bool express = false)
    {
        var today = await userClock.GetTodayAsync(UserId, HttpContext.RequestAborted);
        SleepEntryInputModel form;
        DateOnly? prefilledFrom = null;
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
        else if (express)
        {
            var expressEntry = await sleepTracking.GetExpressEntryAsync(UserId, today, HttpContext.RequestAborted);
            if (expressEntry.PreviousNight is null)
            {
                TempData[StatusKey] = NoPreviousNightKey;
                return RedirectToAction(nameof(Index));
            }

            form = expressEntry.ToInputModel();
            prefilledFrom = expressEntry.PreviousNight.Date;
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

        return View(await BuildPageAsync(form, today, prefilledFrom));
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
                    ModelState.AddModelError($"{FormPrefix}.{nameof(form.Date)}", DuplicateDateKey);
                    break;

            }
        }

        Response.StatusCode = StatusCodes.Status400BadRequest;
        return View(nameof(Index), await BuildPageAsync(form, today));
    }

    /// <summary>
    /// Saisie express en un clic : enregistre la nuit de <paramref name="date"/> (aujourd'hui par défaut) avec les valeurs
    /// de la veille. Refusée (date déjà saisie, date future), elle rouvre le formulaire prérempli avec l'erreur.
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveLikeYesterday(DateOnly? date)
    {
        // Date illisible (champ caché modifié) : refusée, jamais remplacée par aujourd'hui
        if (!ModelState.IsValid)
            return BadRequest();

        var today = await userClock.GetTodayAsync(UserId, HttpContext.RequestAborted);
        var target = date ?? today;
        var result = await sleepTracking.SaveLikePreviousNightAsync(UserId, target, HttpContext.RequestAborted);
        switch (result.Status)
        {
            case SleepEntrySaveResult.Saved:
                TempData[StatusKey] = "Night saved with yesterday's values.";
                return RedirectToAction(nameof(Index));

            case SleepEntrySaveResult.NoPreviousNight:
                TempData[StatusKey] = NoPreviousNightKey;
                return RedirectToAction(nameof(Index));
        }

        var express = await sleepTracking.GetExpressEntryAsync(UserId, target, HttpContext.RequestAborted);
        if (express.PreviousNight is null)
        {
            // Pas de formulaire à préremplir (veille supprimée entre-temps) : la raison du refus est affichée en tête
            TempData[StatusKey] = result.Status == SleepEntrySaveResult.DuplicateDate
                ? DuplicateDateKey
                : result.Errors.FirstOrDefault()?.MessageKey ?? NoPreviousNightKey;
            return RedirectToAction(nameof(Index));
        }

        if (result.Status == SleepEntrySaveResult.DuplicateDate)
            ModelState.AddModelError($"{FormPrefix}.{nameof(SleepEntryInputModel.Date)}", DuplicateDateKey);
        foreach (var error in result.Errors)
            ModelState.AddModelError($"{FormPrefix}.{error.Field}", error.MessageKey);

        Response.StatusCode = StatusCodes.Status400BadRequest;
        return View(nameof(Index), await BuildPageAsync(express.ToInputModel(), today, express.PreviousNight.Date));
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

    private async Task<SleepTrackingViewModel> BuildPageAsync(SleepEntryInputModel form, DateOnly today, DateOnly? prefilledFrom = null)
    {
        var entries = (await sleepTracking.GetEntriesAsync(UserId, HttpContext.RequestAborted)).Select(e => e.ToViewModel()).ToList();

        // Saisie express proposée pour une nouvelle nuit, tant que la nuit du jour n'est pas enregistrée
        ExpressEntryViewModel? express = null;
        if (form.Id is null && prefilledFrom is null)
        {
            var expressEntry = await sleepTracking.GetExpressEntryAsync(UserId, today, HttpContext.RequestAborted);
            if (!expressEntry.AlreadyRecorded)
                express = expressEntry.ToViewModel();
        }

        return new SleepTrackingViewModel
        {
            Express = express,
            PrefilledFrom = prefilledFrom,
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
