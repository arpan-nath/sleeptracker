// Controllers/Api/HabitEntriesController.cs — journées d'habitudes de l'utilisateur connecté (/api/habit-entries).
// Mêmes règles que /Habits : IHabitService valide, enregistre et déclenche le recalcul du score.
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using sleeptracker.DTOs.Common;
using sleeptracker.DTOs.Habits;
using sleeptracker.Services;

namespace sleeptracker.Controllers.Api;

[Route("api/habit-entries")]
public sealed class HabitEntriesController(IHabitService habits, IStringLocalizer<SharedResource> localizer)
    : ApiControllerBase(localizer)
{
    private const string NotFoundKey = "This day no longer exists.";
    private const string DuplicateKey = "An entry already exists for this date. Edit it in the history or choose another date.";
    private const string InvalidKey = "The day was not saved. Check the fields marked below.";

    /// <summary>Journées de l'utilisateur, de la plus récente à la plus ancienne.</summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<HabitEntryDto>>(StatusCodes.Status200OK)]
    public async Task<IReadOnlyList<HabitEntryDto>> GetAll(CancellationToken cancellationToken) =>
        await habits.GetEntriesAsync(UserId, cancellationToken);

    [HttpGet("{id:int}")]
    [ProducesResponseType<HabitEntryDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<HabitEntryDto>> Get(int id, CancellationToken cancellationToken) =>
        await habits.GetEntryAsync(UserId, id, cancellationToken) is { } entry
            ? entry
            : NotFoundProblem(NotFoundKey);

    /// <summary>Enregistre une journée d'habitudes. Une seule journée par date.</summary>
    [HttpPost]
    [Consumes("application/json")]
    [ProducesResponseType<HabitEntryDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    public async Task<ActionResult<HabitEntryDto>> Create(HabitEntryRequest request, CancellationToken cancellationToken)
    {
        var command = request.ToCommand(id: null);
        var result = await habits.SaveAsync(UserId, command, cancellationToken);
        if (result.Status != HabitEntrySaveResult.Saved)
            return SaveFailed(result);

        // Une seule journée par date : on la relit pour renvoyer son identifiant.
        var entries = await habits.GetEntriesAsync(UserId, cancellationToken);
        var created = entries.Single(e => e.Date == command.Date);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    [HttpPut("{id:int}")]
    [Consumes("application/json")]
    [ProducesResponseType<HabitEntryDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    public async Task<ActionResult<HabitEntryDto>> Update(int id, HabitEntryRequest request, CancellationToken cancellationToken)
    {
        var result = await habits.SaveAsync(UserId, request.ToCommand(id), cancellationToken);
        if (result.Status != HabitEntrySaveResult.Saved)
            return SaveFailed(result);

        return await habits.GetEntryAsync(UserId, id, cancellationToken) is { } entry
            ? entry
            : NotFoundProblem(NotFoundKey);
    }

    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken) =>
        await habits.DeleteAsync(UserId, id, cancellationToken)
            ? NoContent()
            : NotFoundProblem(NotFoundKey);

    private ObjectResult SaveFailed(SaveResult<HabitEntrySaveResult> result) => result.Status switch
    {
        HabitEntrySaveResult.DuplicateDate => ConflictProblem(DuplicateKey),
        HabitEntrySaveResult.NotFound => NotFoundProblem(NotFoundKey),
        HabitEntrySaveResult.InvalidInput => UnprocessableProblem(InvalidKey, result.Errors),
        _ => throw new InvalidOperationException($"Statut d'enregistrement inattendu : {result.Status}.")
    };
}
