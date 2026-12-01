// Controllers/Api/ExperimentsApiController.cs — expériences personnelles de l'utilisateur connecté (/api/experiments,
// évolution #56) pour le client React : mêmes données et mêmes règles que la carte du tableau de bord Razor
// (IExperimentService). Espace usager seulement : la politique de ApiControllerBase exige UserSpaceRequirement.
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using sleeptracker.DTOs.Common;
using sleeptracker.DTOs.Experiments;
using sleeptracker.Services;
using sleeptracker.Services.Experiments;
using sleeptracker.Services.Localization;

namespace sleeptracker.Controllers.Api;

[Route("api/experiments")]
public sealed class ExperimentsApiController(
    IExperimentService experiments, IUserClock userClock, IStringLocalizer<SharedResource> localizer)
    : ApiControllerBase(localizer)
{
    /// <summary>Catalogue et expérience retenue (en cours, ou la dernière), avec la comparaison avant / pendant.</summary>
    [HttpGet]
    [ProducesResponseType<ExperimentsDto>(StatusCodes.Status200OK)]
    public async Task<ExperimentsDto> Get(CancellationToken cancellationToken)
    {
        var today = await userClock.GetTodayAsync(UserId, cancellationToken);
        return await experiments.GetAsync(UserId, today, cancellationToken);
    }

    /// <summary>
    /// Lance l'expérience <c>key</c> aujourd'hui. 409 si une expérience est déjà en cours ; 422 si la clé est inconnue
    /// (code « unknown_experiment »). Renvoie l'état à jour.
    /// </summary>
    [HttpPost]
    [ProducesResponseType<ExperimentsDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Start(StartExperimentRequest request, CancellationToken cancellationToken)
    {
        var today = await userClock.GetTodayAsync(UserId, cancellationToken);
        switch (await experiments.StartAsync(UserId, request.Key, today, cancellationToken))
        {
            case ExperimentStartResult.AlreadyRunning:
                return ConflictProblem("An experiment is already in progress. Stop it before starting another one.");
            case ExperimentStartResult.UnknownExperiment:
                return UnprocessableProblem("This experiment does not exist.",
                    [new FieldError(nameof(StartExperimentRequest.Key), "unknown_experiment", "This experiment does not exist.")]);
        }

        return Ok(await experiments.GetAsync(UserId, today, cancellationToken));
    }

    /// <summary>Arrête l'expérience en cours ; 404 s'il n'y en a pas. Renvoie l'état à jour.</summary>
    [HttpPost("current/stop")]
    [ProducesResponseType<ExperimentsDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Stop(CancellationToken cancellationToken)
    {
        var today = await userClock.GetTodayAsync(UserId, cancellationToken);
        if (!await experiments.StopAsync(UserId, today, cancellationToken))
            return NotFoundProblem("No experiment is in progress.");

        return Ok(await experiments.GetAsync(UserId, today, cancellationToken));
    }
}

/// <summary>Corps de POST /api/experiments.</summary>
public sealed record StartExperimentRequest
{
    /// <summary>Clé d'une expérience du catalogue (ex. « no-screens »).</summary>
    [Required(ErrorMessage = ModelBindingMessages.RequiredValue)]
    public string? Key { get; init; }
}
