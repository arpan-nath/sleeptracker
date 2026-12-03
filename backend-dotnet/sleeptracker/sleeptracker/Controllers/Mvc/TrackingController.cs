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
    private const string FutureDateKey = "The date cannot be in the future.";

    // Utilisateur connecté (garanti par [Authorize(Policy = "UserSpace")]). Sans identifiant, on s'arrête net plutôt que
    // de lire ou d'écrire des nuits sans propriétaire.
    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier) is { Length: > 0 } id
        ? id
        : throw new InvalidOperationException(
            "Utilisateur connecté sans identifiant (claim NameIdentifier absent) : impossible de lire ses nuits.");

    /// <param name="edit">Nuit à modifier.</param>
    /// <param name="express">Saisie express : formulaire prérempli avec les valeurs de la veille, modifiables avant l'enregistrement.</param>
    /// <param name="date">Nuit visée par la saisie express (celle de la carte « Comme hier ? ») ; aujourd'hui par défaut.</param>
    /// <param name="historyPage">Page de l’historique, en commençant par les nuits les plus récentes.</param>
    [HttpGet]
    public async Task<IActionResult> Index(int? edit, bool express = false, DateOnly? date = null, int historyPage = 1)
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
            // Même nuit que la carte affichée, même si la page est restée ouverte après minuit
            var targetDate = date ?? today;
            if (targetDate > today)
            {
                TempData[StatusKey] = FutureDateKey;
                return RedirectToAction(nameof(Index));
            }

            var expressEntry = await sleepTracking.GetExpressEntryAsync(UserId, targetDate, HttpContext.RequestAborted);
            if (expressEntry.AlreadyRecorded)
            {
                // Nuit enregistrée entre-temps (autre onglet) : rien à créer, elle se modifie depuis l'historique
                TempData[StatusKey] = DuplicateDateKey;
                return RedirectToAction(nameof(Index));
            }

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

        return View(await BuildPageAsync(form, today, historyPage, prefilledFrom));
    }

    /// <param name="form">Nuit saisie ; pour la saisie express, les valeurs de la veille telles qu'affichées sur la carte.</param>
    /// <param name="prefilledFrom">Saisie express : date de la nuit reprise, pour garder le rappel si l'enregistrement est refusé.</param>
    /// <param name="express">Enregistrement en un clic depuis la carte « Comme hier ? » (message de confirmation dédié).</param>
    /// <param name="historyPage">Page de l’historique à retrouver après une modification.</param>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Save([Bind(Prefix = FormPrefix)] SleepEntryInputModel form, DateOnly? prefilledFrom = null, bool express = false, int historyPage = 1)
    {
        // Date utilisée au réaffichage ; la validation de la date appartient au service.
        var today = await userClock.GetTodayAsync(UserId, HttpContext.RequestAborted);
        // Indications d'affichage seulement : une valeur illisible est ignorée, elle ne bloque pas l'enregistrement
        ModelState.Remove(nameof(prefilledFrom));
        ModelState.Remove(nameof(express));
        if (form.Id is not null)
            (prefilledFrom, express) = (null, false);

        ModelState.Remove(nameof(historyPage));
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
                    TempData[StatusKey] = express ? "Night saved with yesterday's values."
                        : form.Id is null ? "Night saved." : "Night updated.";
                    return BackToHistory(form.Id is null ? 1 : historyPage);

                case SleepEntrySaveResult.NotFound:
                    TempData[StatusKey] = "This night no longer exists.";
                    return BackToHistory(historyPage);

                case SleepEntrySaveResult.DuplicateDate:
                    ModelState.AddModelError($"{FormPrefix}.{nameof(form.Date)}", DuplicateDateKey);
                    break;

            }
        }

        // Saisie express refusée (date déjà saisie, date future) : formulaire prérempli avec l'erreur, à corriger
        Response.StatusCode = StatusCodes.Status400BadRequest;
        return View(nameof(Index), await BuildPageAsync(form, today, historyPage, prefilledFrom));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id, int historyPage = 1)
    {
        var deleted = await sleepTracking.DeleteAsync(UserId, id, HttpContext.RequestAborted);
        TempData[StatusKey] = deleted ? "Night deleted." : "This night no longer exists.";
        return BackToHistory(historyPage);
    }

    /// <summary>Aperçu « Durée réelle » recalculé par le service pendant la saisie (fragment HTML).</summary>
    [HttpGet]
    public async Task<IActionResult> Duration(TimeOnly? bedtime, TimeOnly? wakeTime, int? sleepOnsetMinutes, int? awakenings)
    {
        // Une valeur illisible dans la query string donne simplement l'aperçu « à compléter ».
        ModelState.Clear();
        return PartialView("_Duration", await CalculateDurationAsync(bedtime, wakeTime, sleepOnsetMinutes, awakenings));
    }

    private RedirectToActionResult BackToHistory(int historyPage) => historyPage > 1
        ? RedirectToAction(nameof(Index), new { historyPage })
        : RedirectToAction(nameof(Index));

    private async Task<SleepTrackingViewModel> BuildPageAsync(SleepEntryInputModel form, DateOnly today, int historyPage, DateOnly? prefilledFrom = null)
    {
        var history = await sleepTracking.GetHistoryAsync(UserId, historyPage, HttpContext.RequestAborted);
        var editedEntry = form.Id is { } id
            ? (history.Items.FirstOrDefault(e => e.Id == id)
               ?? await sleepTracking.GetEntryAsync(UserId, id, HttpContext.RequestAborted))?.ToViewModel()
            : null;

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
            Entries = history.Items.Select(e => e.ToViewModel()).ToList(),
            History = history.Page,
            EditedEntry = editedEntry,
            LatestScored = history.LatestScored?.ToViewModel(),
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
