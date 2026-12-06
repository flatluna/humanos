using System.Net;
using System.Text.Json;
using HumanOS.Contracts.EnterpriseEvolution;
using HumanOS.Services;
using HumanOS.Services.EnterpriseEvolution;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;

namespace HumanOS.AzureFunctions.Api.EnterpriseEvolution;

/// <summary>GET /enterprise-evolution/initiatives/{initiativeId}/adoption-plan — lists one
/// cm.AdoptionPlan row per accepted cm.TargetBehavior of the current DRAFT narrative
/// version (MVP wizard Step 5, "Adoption Plan"). Behaviors without a saved plan yet are
/// returned as Incomplete placeholders so the UI can render a card for every behavior.</summary>
public sealed class GetAdoptionPlansFunction
{
    private readonly AdoptionPlanService _adoptionPlanService;
    private readonly PersonService _personService;

    public GetAdoptionPlansFunction(AdoptionPlanService adoptionPlanService, PersonService personService)
    {
        _adoptionPlanService = adoptionPlanService;
        _personService = personService;
    }

    [Function("GetAdoptionPlans")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "enterprise-evolution/initiatives/{initiativeId:guid}/adoption-plan")]
        HttpRequestData request,
        Guid initiativeId,
        CancellationToken cancellationToken)
    {
        var (_, errorResponse) = await ActingPersonResolver.ResolveAsync(request, _personService, cancellationToken);
        if (errorResponse is not null) return errorResponse;

        var result = await _adoptionPlanService.ListByInitiativeAsync(initiativeId, cancellationToken);
        return await FunctionResponseFactory.SuccessResponseAsync(request, result, cancellationToken: cancellationToken);
    }
}

/// <summary>PUT /enterprise-evolution/initiatives/{initiativeId}/adoption-plan/behavior/{targetBehaviorId}
/// — creates or updates the single cm.AdoptionPlan row for a Target Behavior.</summary>
public sealed class SaveAdoptionPlanFunction
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    private readonly AdoptionPlanService _adoptionPlanService;
    private readonly PersonService _personService;

    public SaveAdoptionPlanFunction(AdoptionPlanService adoptionPlanService, PersonService personService)
    {
        _adoptionPlanService = adoptionPlanService;
        _personService = personService;
    }

    [Function("SaveAdoptionPlan")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "put", Route = "enterprise-evolution/initiatives/{initiativeId:guid}/adoption-plan/behavior/{targetBehaviorId:guid}")]
        HttpRequestData request,
        Guid initiativeId,
        Guid targetBehaviorId,
        CancellationToken cancellationToken)
    {
        var (person, errorResponse) = await ActingPersonResolver.ResolveAsync(request, _personService, cancellationToken);
        if (errorResponse is not null) return errorResponse;

        SaveAdoptionPlanRequest? body;
        try
        {
            body = await JsonSerializer.DeserializeAsync<SaveAdoptionPlanRequest>(request.Body, JsonOptions, cancellationToken);
        }
        catch (JsonException)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidJson", "The request body contains invalid JSON.", cancellationToken);
        }

        if (body is null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "BodyRequired", "Request body is required.", cancellationToken);
        }

        try
        {
            var row = await _adoptionPlanService.SaveAsync(initiativeId, targetBehaviorId, body, person!.PersonId, cancellationToken);
            return await FunctionResponseFactory.SuccessResponseAsync(request, row, cancellationToken: cancellationToken);
        }
        catch (InvalidOperationException ex)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidAdoptionPlan", ex.Message, cancellationToken);
        }
    }
}
