// Controllers/Mvc/HabitsController.cs — habitudes de vie (Tracking/Habits), cahier des charges 4.C.
// Ne dépend que des services : aucun calcul ni accès aux données ici. POST + antiforgery, puis redirection (PRG).
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using sleeptracker.DTOs.Habits;
using sleeptracker.Models.ViewModels.Habits;
using sleeptracker.Services;
using sleeptracker.Services.Habits;

namespace sleeptracker.Controllers;

[Authorize(Policy = "UserSpace")]
[Route("Tracking/Habits")]
public class HabitsController(IHabitService habits, IHabitLinksService links, IUserClock userClock) : Controller
{
    private const string StatusKey = "HabitsStatus";
    private const string FormPrefix = nameof(HabitsViewModel.Form);

    // Utilisateur connecté (garanti par [Authorize(Policy = "UserSpace")]). Sans identifiant, on s'arrête net plutôt que
    // de lire ou d'écrire des habitudes sans propriétaire.
    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier) is { Length: > 0 } id
        ? id
        : throw new InvalidOperationException(
            "Utilisateur connecté sans identifiant (claim NameIdentifier absent) : impossible de lire ses habitudes.");

    [HttpGet("")]
    public async Task<IActionResult> Index(int? edit, int historyPage = 1)
    {
        var today = await userClock.GetTodayAsync(UserId, HttpContext.RequestAborted);
        HabitEntryInputModel form;
        if (edit is not null)
        {
            var entry = await habits.GetEntryAsync(UserId, edit.Value, HttpContext.RequestAborted);
            if (entry is null)
            {
                TempData[StatusKey] = "This day no longer exists.";
                return RedirectToAction(nameof(Index));
            }

            form = entry.ToInputModel();
        }
        else
        {
            // Nouvelle journée : aujourd'hui (fuseau de l'utilisateur), compteurs à 0, stress à choisir
            form = new HabitEntryInputModel
            {
                Date = today,
                AlcoholDrinks = 0,
                ScreenMinutesBeforeBed = 0,
                ExerciseMinutes = 0,
                NapMinutes = 0
            };
        }

        return View(await BuildPageAsync(form, today, historyPage));
    }

    [HttpPost("Save")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Save([Bind(Prefix = FormPrefix)] HabitEntryInputModel form, int historyPage = 1)
    {
        var today = await userClock.GetTodayAsync(UserId, HttpContext.RequestAborted);

        ModelState.Remove(nameof(historyPage));
        if (ModelState.IsValid)
        {
            var result = await habits.SaveAsync(UserId, form.ToCommand(), HttpContext.RequestAborted);
            switch (result.Status)
            {
                case HabitEntrySaveResult.InvalidInput:
                    foreach (var error in result.Errors)
                        ModelState.AddModelError($"{FormPrefix}.{error.Field}", error.MessageKey);
                    break;

                case HabitEntrySaveResult.Saved:
                    TempData[StatusKey] = form.Id is null ? "Day saved." : "Day updated.";
                    return BackToHistory(form.Id is null ? 1 : historyPage);

                case HabitEntrySaveResult.NotFound:
                    TempData[StatusKey] = "This day no longer exists.";
                    return BackToHistory(historyPage);

                case HabitEntrySaveResult.DuplicateDate:
                    ModelState.AddModelError($"{FormPrefix}.{nameof(form.Date)}",
                        "An entry already exists for this date. Edit it in the history or choose another date.");
                    break;
            }
        }

        Response.StatusCode = StatusCodes.Status400BadRequest;
        return View(nameof(Index), await BuildPageAsync(form, today, historyPage));
    }

    [HttpPost("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id, int historyPage = 1)
    {
        var deleted = await habits.DeleteAsync(UserId, id, HttpContext.RequestAborted);
        TempData[StatusKey] = deleted ? "Day deleted." : "This day no longer exists.";
        return BackToHistory(historyPage);
    }

    /// <summary>
    /// Formulation par l'IA des liens habitudes → score (évolution #55), demandée par habits.js après l'affichage :
    /// la page n'attend pas l'IA. 204 sans habitude comparable. Lecture seule, aucun crédit débité.
    /// </summary>
    [HttpGet("Links/Narrative")]
    public async Task<IActionResult> LinksNarrative()
    {
        var today = await userClock.GetTodayAsync(UserId, HttpContext.RequestAborted);
        var narrative = await links.GetNarrativeAsync(UserId, today, HttpContext.RequestAborted);
        Response.Headers.CacheControl = "no-store";
        return narrative is null ? NoContent() : Json(narrative);
    }

    private RedirectToActionResult BackToHistory(int historyPage) => historyPage > 1
        ? RedirectToAction(nameof(Index), new { historyPage })
        : RedirectToAction(nameof(Index));

    private async Task<HabitsViewModel> BuildPageAsync(HabitEntryInputModel form, DateOnly today, int historyPage)
    {
        var history = await habits.GetHistoryAsync(UserId, historyPage, HttpContext.RequestAborted);
        var editedEntry = form.Id is { } id
            ? (history.Items.FirstOrDefault(e => e.Id == id)
               ?? await habits.GetEntryAsync(UserId, id, HttpContext.RequestAborted))?.ToViewModel()
            : null;
        var habitLinks = await links.GetAsync(UserId, today, HttpContext.RequestAborted);
        return new HabitsViewModel
        {
            Form = form,
            Entries = history.Items.Select(e => e.ToViewModel()).ToList(),
            History = history.Page,
            EditedEntry = editedEntry,
            LatestScored = history.LatestScored?.ToViewModel(),
            Today = today,
            Links = habitLinks,
            LinksText = links.FallbackText(habitLinks),
            CanFormulateLinks = links.CanFormulate
        };
    }
}
