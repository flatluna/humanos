using System.Net;
using System.Text.Json;
using HumanOS.Contracts.EnterpriseEvolution;
using HumanOS.Services;
using HumanOS.Services.EnterpriseEvolution;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;

namespace HumanOS.AzureFunctions.Api.EnterpriseEvolution;

/// <summary>GET /enterprise-evolution/initiatives/{initiativeId}/behavior — lists the
/// cm.TargetBehavior rows of the current DRAFT narrative version (MVP wizard Step 3).</summary>
public sealed class GetTargetBehaviorsFunction
{
    private readonly TargetBehaviorService _behaviorService;
    private readonly PersonService _personService;

    public GetTargetBehaviorsFunction(TargetBehaviorService behaviorService, PersonService personService)
    {
        _behaviorService = behaviorService;
        _personService = personService;
    }

    [Function("GetTargetBehaviors")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "enterprise-evolution/initiatives/{initiativeId:guid}/behavior")]
        HttpRequestData request,
        Guid initiativeId,
        CancellationToken cancellationToken)
    {
        var (_, errorResponse) = await ActingPersonResolver.ResolveAsync(request, _personService, cancellationToken);
        if (errorResponse is not null) return errorResponse;

        var rows = await _behaviorService.ListByInitiativeAsync(initiativeId, cancellationToken);
        return await FunctionResponseFactory.SuccessResponseAsync(request, rows, cancellationToken: cancellationToken);
    }
}

/// <summary>POST /enterprise-evolution/initiatives/{initiativeId}/behavior — creates a
/// new cm.TargetBehavior row on the current DRAFT narrative version.</summary>
public sealed class CreateTargetBehaviorFunction
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    private readonly TargetBehaviorService _behaviorService;
    private readonly PersonService _personService;

    public CreateTargetBehaviorFunction(TargetBehaviorService behaviorService, PersonService personService)
    {
        _behaviorService = behaviorService;
        _personService = personService;
    }

    [Function("CreateTargetBehavior")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "enterprise-evolution/initiatives/{initiativeId:guid}/behavior")]
        HttpRequestData request,
        Guid initiativeId,
        CancellationToken cancellationToken)
    {
        var (person, errorResponse) = await ActingPersonResolver.ResolveAsync(request, _personService, cancellationToken);
        if (errorResponse is not null) return errorResponse;

        SaveTargetBehaviorRequest? body;
        try
        {
            body = await JsonSerializer.DeserializeAsync<SaveTargetBehaviorRequest>(request.Body, JsonOptions, cancellationToken);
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
            var row = await _behaviorService.CreateAsync(initiativeId, body, person!.PersonId, cancellationToken);
            return await FunctionResponseFactory.SuccessResponseAsync(request, row, HttpStatusCode.Created, cancellationToken);
        }
        catch (InvalidOperationException ex)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidTargetBehavior", ex.Message, cancellationToken);
        }
    }
}

/// <summary>PUT /enterprise-evolution/behavior/{targetBehaviorId} — updates an existing
/// cm.TargetBehavior row in place.</summary>
public sealed class UpdateTargetBehaviorFunction
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    private readonly TargetBehaviorService _behaviorService;
    private readonly PersonService _personService;

    public UpdateTargetBehaviorFunction(TargetBehaviorService behaviorService, PersonService personService)
    {
        _behaviorService = behaviorService;
        _personService = personService;
    }

    [Function("UpdateTargetBehavior")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "put", Route = "enterprise-evolution/behavior/{targetBehaviorId:guid}")]
        HttpRequestData request,
        Guid targetBehaviorId,
        CancellationToken cancellationToken)
    {
        var (person, errorResponse) = await ActingPersonResolver.ResolveAsync(request, _personService, cancellationToken);
        if (errorResponse is not null) return errorResponse;

        SaveTargetBehaviorRequest? body;
        try
        {
            body = await JsonSerializer.DeserializeAsync<SaveTargetBehaviorRequest>(request.Body, JsonOptions, cancellationToken);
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
            var row = await _behaviorService.UpdateAsync(targetBehaviorId, body, person!.PersonId, cancellationToken);
            return await FunctionResponseFactory.SuccessResponseAsync(request, row, cancellationToken: cancellationToken);
        }
        catch (InvalidOperationException ex)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidTargetBehavior", ex.Message, cancellationToken);
        }
    }
}

/// <summary>DELETE /enterprise-evolution/behavior/{targetBehaviorId} — soft-deletes a
/// cm.TargetBehavior row.</summary>
public sealed class DeleteTargetBehaviorFunction
{
    private readonly TargetBehaviorService _behaviorService;
    private readonly PersonService _personService;

    public DeleteTargetBehaviorFunction(TargetBehaviorService behaviorService, PersonService personService)
    {
        _behaviorService = behaviorService;
        _personService = personService;
    }

    [Function("DeleteTargetBehavior")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "delete", Route = "enterprise-evolution/behavior/{targetBehaviorId:guid}")]
        HttpRequestData request,
        Guid targetBehaviorId,
        CancellationToken cancellationToken)
    {
        var (person, errorResponse) = await ActingPersonResolver.ResolveAsync(request, _personService, cancellationToken);
        if (errorResponse is not null) return errorResponse;

        try
        {
            await _behaviorService.DeleteAsync(targetBehaviorId, person!.PersonId, cancellationToken);
            return request.CreateResponse(HttpStatusCode.NoContent);
        }
        catch (InvalidOperationException ex)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidTargetBehavior", ex.Message, cancellationToken);
        }
    }
}
