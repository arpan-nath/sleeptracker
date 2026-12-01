// Controllers/Api/NaturalEntryApiController.cs — saisie en langage naturel (#58) pour le client React.
// N'enregistre rien : la proposition préremplit le formulaire, puis l'utilisateur l'enregistre par POST /api/sleep-entries.
// Seules la phrase et la date du jour sont analysées ; aucun crédit n'est débité.
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using sleeptracker.DTOs.Sleep;
using sleeptracker.Services.Sleep.NaturalEntry;

namespace sleeptracker.Controllers.Api;

[Route("api/natural-entry")]
[Authorize(Policy = "UserSpace")]
public sealed class NaturalEntryApiController(INaturalEntryService naturalEntry, IStringLocalizer<SharedResource> localizer)
    : ApiControllerBase(localizer)
{
    [HttpGet]
    [ProducesResponseType<NaturalEntryStatusDto>(StatusCodes.Status200OK)]
    public NaturalEntryStatusDto Status() => new(naturalEntry.IsAvailable, NaturalEntryValidator.MaxSentenceLength);

    /// <summary>
    /// Proposition lue dans la phrase. 422 : phrase vide, trop longue ou sans valeur comprise ; 429 : trop de demandes ou
    /// analyse déjà en cours ; 503 : aucun fournisseur d'IA, panne ou réponse inexploitable.
    /// </summary>
    [HttpPost]
    [Consumes("application/json")]
    [ProducesResponseType<NaturalEntryDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable, "application/problem+json")]
    public async Task<ActionResult<NaturalEntryDto>> Parse(NaturalEntryRequest request, CancellationToken cancellationToken)
    {
        var result = await naturalEntry.ParseAsync(UserId, request.Sentence, cancellationToken);
        if (result is { Status: NaturalEntryStatus.Proposed, Draft: { } draft })
            return new NaturalEntryDto
            {
                Date = draft.Date, Bedtime = draft.Bedtime, WakeTime = draft.WakeTime,
                SleepOnsetMinutes = draft.SleepOnsetMinutes, Awakenings = draft.Awakenings,
                QualityRating = draft.QualityRating, RefreshmentRating = draft.RefreshmentRating,
                IsDemo = result.IsDemo
            };

        return result.Status switch
        {
            NaturalEntryStatus.Empty => SentenceProblem("empty", "Write a sentence describing your night."),
            NaturalEntryStatus.TooLong => SentenceProblem("too_long", "Your sentence cannot exceed 300 characters."),
            NaturalEntryStatus.NothingFound => SentenceProblem("nothing_found",
                "No value could be read from this sentence. Rephrase it or fill in the form directly."),
            NaturalEntryStatus.Limited => Problem(statusCode: StatusCodes.Status429TooManyRequests,
                title: Localizer["Too many requests. Wait a few minutes, then try again."]),
            NaturalEntryStatus.Unavailable => Problem(statusCode: StatusCodes.Status503ServiceUnavailable,
                title: Localizer["Sentence entry is not available at the moment. Fill in the form directly."]),
            _ => Problem(statusCode: StatusCodes.Status503ServiceUnavailable,
                title: Localizer["The sentence could not be analyzed. Try again or fill in the form directly."])
        };
    }

    private ObjectResult SentenceProblem(string code, string messageKey) =>
        UnprocessableProblem(messageKey, [new(nameof(NaturalEntryRequest.Sentence), code, messageKey)]);
}
