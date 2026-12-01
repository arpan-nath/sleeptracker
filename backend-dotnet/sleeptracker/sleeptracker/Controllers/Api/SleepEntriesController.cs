// Controllers/Api/SleepEntriesController.cs — nuits de l'utilisateur connecté (/api/sleep-entries).
// Mêmes règles que /Tracking : ISleepTrackingService valide, enregistre et déclenche le recalcul du score.
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using sleeptracker.DTOs.Common;
using sleeptracker.DTOs.Sleep;
using sleeptracker.Services;
using sleeptracker.Services.Validation;

namespace sleeptracker.Controllers.Api;

[Route("api/sleep-entries")]
public sealed class SleepEntriesController(ISleepTrackingService sleepTracking, IStringLocalizer<SharedResource> localizer)
    : ApiControllerBase(localizer)
{
    private const string NotFoundKey = "This night no longer exists.";
    private const string DuplicateKey = "A night is already recorded for this date. Edit it in the history or choose another date.";
    private const string InvalidKey = "The night was not saved. Check the fields marked below.";
    private const string InvalidValuesKey = "The values entered are not valid.";
    private const string NoPreviousNightKey =
        "No night is recorded for yesterday, so there are no values to reuse. Fill in the form below.";

    /// <summary>Nuits de l'utilisateur, de la plus récente à la plus ancienne.</summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<SleepEntryDto>>(StatusCodes.Status200OK)]
    public async Task<IReadOnlyList<SleepEntryDto>> GetAll(CancellationToken cancellationToken) =>
        await sleepTracking.GetEntriesAsync(UserId, cancellationToken);

    [HttpGet("{id:int}")]
    [ProducesResponseType<SleepEntryDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<SleepEntryDto>> Get(int id, CancellationToken cancellationToken) =>
        await sleepTracking.GetEntryAsync(UserId, id, cancellationToken) is { } entry
            ? entry
            : NotFoundProblem(NotFoundKey);

    /// <summary>Enregistre une nuit. Une seule nuit par date (date du réveil).</summary>
    [HttpPost]
    [Consumes("application/json")]
    [ProducesResponseType<SleepEntryDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    public async Task<ActionResult<SleepEntryDto>> Create(SleepEntryRequest request, CancellationToken cancellationToken)
    {
        var command = request.ToCommand(id: null);
        var result = await sleepTracking.SaveAsync(UserId, command, cancellationToken);
        if (result.Status != SleepEntrySaveResult.Saved)
            return SaveFailed(result);

        // Une seule nuit par date : on la relit pour renvoyer son identifiant et ses valeurs calculées.
        var entries = await sleepTracking.GetEntriesAsync(UserId, cancellationToken);
        var created = entries.Single(e => e.Date == command.Date);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    /// <summary>
    /// Saisie express (« comme hier ») : enregistre la nuit de <c>date</c> avec les valeurs de la veille, sans les notes.
    /// 404 s'il n'y a pas de nuit la veille ; 409 si la date est déjà saisie ; 422 si elle est refusée (date future).
    /// </summary>
    [HttpPost("like-yesterday")]
    [Consumes("application/json")]
    [ProducesResponseType<SleepEntryDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    public async Task<ActionResult<SleepEntryDto>> CreateLikeYesterday(ExpressEntryRequest request, CancellationToken cancellationToken)
    {
        var date = request.Date!.Value;
        var result = await sleepTracking.SaveLikePreviousNightAsync(UserId, date, cancellationToken);
        if (result.Status != SleepEntrySaveResult.Saved)
            return SaveFailed(result);

        // Comme Create : une seule nuit par date, relue pour renvoyer son identifiant et ses valeurs calculées
        var created = (await sleepTracking.GetEntriesAsync(UserId, cancellationToken)).Single(e => e.Date == date);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    [HttpPut("{id:int}")]
    [Consumes("application/json")]
    [ProducesResponseType<SleepEntryDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    public async Task<ActionResult<SleepEntryDto>> Update(int id, SleepEntryRequest request, CancellationToken cancellationToken)
    {
        var result = await sleepTracking.SaveAsync(UserId, request.ToCommand(id), cancellationToken);
        if (result.Status != SleepEntrySaveResult.Saved)
            return SaveFailed(result);

        return await sleepTracking.GetEntryAsync(UserId, id, cancellationToken) is { } entry
            ? entry
            : NotFoundProblem(NotFoundKey);
    }

    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken) =>
        await sleepTracking.DeleteAsync(UserId, id, cancellationToken)
            ? NoContent()
            : NotFoundProblem(NotFoundKey);

    /// <summary>
    /// Aperçu de la durée réelle avant l'enregistrement : (lever − coucher) − endormissement − réveils × minutes par réveil,
    /// et écart à l'objectif de l'utilisateur. N'enregistre rien.
    /// </summary>
    [HttpGet("duration")]
    [ProducesResponseType<SleepDurationDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    public async Task<ActionResult<SleepDurationDto>> Duration(
        [FromQuery] TimeOnly bedtime, [FromQuery] TimeOnly wakeTime,
        [FromQuery] int sleepOnsetMinutes = 0, [FromQuery] int awakenings = 0,
        CancellationToken cancellationToken = default)
    {
        // Mêmes bornes et messages que l'enregistrement d'une nuit
        var errors = new List<FieldError>();
        EntryValidation.Range(errors, nameof(sleepOnsetMinutes), sleepOnsetMinutes, 0, EntryLimits.MaxSleepOnsetMinutes,
            "Enter how long it took you to fall asleep, between 0 and 300 minutes.");
        EntryValidation.Range(errors, nameof(awakenings), awakenings, 0, EntryLimits.MaxAwakenings,
            "Enter the number of awakenings, between 0 and 20.");
        if (errors.Count > 0)
            return UnprocessableProblem(InvalidValuesKey, errors);

        return await sleepTracking.CalculateDurationAsync(UserId, bedtime, wakeTime, sleepOnsetMinutes, awakenings, cancellationToken);
    }

    private ObjectResult SaveFailed(SaveResult<SleepEntrySaveResult> result) => result.Status switch
    {
        SleepEntrySaveResult.DuplicateDate => ConflictProblem(DuplicateKey),
        SleepEntrySaveResult.NotFound => NotFoundProblem(NotFoundKey),
        SleepEntrySaveResult.NoPreviousNight => NotFoundProblem(NoPreviousNightKey),
        SleepEntrySaveResult.InvalidInput or SleepEntrySaveResult.InvalidDuration => UnprocessableProblem(InvalidKey, result.Errors),
        _ => throw new InvalidOperationException($"Statut d'enregistrement inattendu : {result.Status}.")
    };
}
