// Controllers/HabitsController.cs — habitudes de vie (Tracking/Habits), cahier des charges 4.C.
// Ne dépend que des services : aucun calcul ni accès aux données ici. POST + antiforgery, puis redirection (PRG).
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using sleeptracker.Models.ViewModels.Habits;
using sleeptracker.Services;

namespace sleeptracker.Controllers;

[Authorize]
[Route("Tracking/Habits")]
public class HabitsController(IHabitService habits, IUserClock userClock) : Controller
{
    private const string StatusKey = "HabitsStatus";
    private const string FormPrefix = nameof(HabitsViewModel.Form);

    // Utilisateur connecté (garanti par [Authorize]). Sans identifiant, on s'arrête net plutôt que
    // de lire ou d'écrire des habitudes sans propriétaire.
    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier) is { Length: > 0 } id
        ? id
        : throw new InvalidOperationException(
            "Utilisateur connecté sans identifiant (claim NameIdentifier absent) : impossible de lire ses habitudes.");

    [HttpGet("")]
    public async Task<IActionResult> Index(int? edit)
    {
        var today = await userClock.GetTodayAsync(UserId);
        HabitEntryInputModel form;
        if (edit is not null)
        {
            var entry = await habits.GetEntryAsync(UserId, edit.Value);
            if (entry is null)
            {
                TempData[StatusKey] = "This day no longer exists.";
                return RedirectToAction(nameof(Index));
            }

            form = new HabitEntryInputModel
            {
                Id = entry.Id,
                Date = entry.Date,
                CaffeineLastTime = entry.CaffeineLastTime,
                AlcoholDrinks = entry.AlcoholDrinks,
                ScreenMinutesBeforeBed = entry.ScreenMinutesBeforeBed,
                ExerciseMinutes = entry.ExerciseMinutes,
                StressLevel = entry.StressLevel,
                NapMinutes = entry.NapMinutes,
                Notes = entry.Notes
            };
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

        return View(await BuildPageAsync(form, today));
    }

    [HttpPost("Save")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Save([Bind(Prefix = FormPrefix)] HabitEntryInputModel form)
    {
        var today = await userClock.GetTodayAsync(UserId);
        if (form.Date is { } date && date > today)
            ModelState.AddModelError($"{FormPrefix}.{nameof(form.Date)}", "The date cannot be in the future.");

        if (ModelState.IsValid)
        {
            switch (await habits.SaveAsync(UserId, form))
            {
                case HabitEntrySaveResult.Saved:
                    TempData[StatusKey] = form.Id is null ? "Day saved." : "Day updated.";
                    return RedirectToAction(nameof(Index));

                case HabitEntrySaveResult.NotFound:
                    TempData[StatusKey] = "This day no longer exists.";
                    return RedirectToAction(nameof(Index));

                case HabitEntrySaveResult.DuplicateDate:
                    ModelState.AddModelError($"{FormPrefix}.{nameof(form.Date)}",
                        "An entry already exists for this date. Edit it in the history or choose another date.");
                    break;
            }
        }

        Response.StatusCode = StatusCodes.Status400BadRequest;
        return View(nameof(Index), await BuildPageAsync(form, today));
    }

    [HttpPost("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var deleted = await habits.DeleteAsync(UserId, id);
        TempData[StatusKey] = deleted ? "Day deleted." : "This day no longer exists.";
        return RedirectToAction(nameof(Index));
    }

    private async Task<HabitsViewModel> BuildPageAsync(HabitEntryInputModel form, DateOnly today)
    {
        var entries = await habits.GetEntriesAsync(UserId);
        return new HabitsViewModel
        {
            Form = form,
            Entries = entries,
            LatestScored = entries.FirstOrDefault(e => e.HabitScore is not null),
            Today = today
        };
    }
}
