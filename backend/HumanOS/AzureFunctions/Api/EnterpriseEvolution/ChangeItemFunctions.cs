using System.Net;
using System.Text.Json;
using HumanOS.Contracts.EnterpriseEvolution;
using HumanOS.Services;
using HumanOS.Services.EnterpriseEvolution;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;

namespace HumanOS.AzureFunctions.Api.EnterpriseEvolution;

/// <summary>GET /enterprise-evolution/initiatives/{initiativeId}/change-items —
/// lists the cm.ChangeItem rows of the current DRAFT narrative version.</summary>
public sealed class GetChangeItemsFunction
{
    private readonly ChangeItemService _changeItemService;
    private readonly PersonService _personService;

    public GetChangeItemsFunction(ChangeItemService changeItemService, PersonService personService)
    {
        _changeItemService = changeItemService;
        _personService = personService;
    }

    [Function("GetChangeItems")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "enterprise-evolution/initiatives/{initiativeId:guid}/change-items")]
        HttpRequestData request,
        Guid initiativeId,
        CancellationToken cancellationToken)
    {
        var (_, errorResponse) = await ActingPersonResolver.ResolveAsync(request, _personService, cancellationToken);
        if (errorResponse is not null) return errorResponse;

        var rows = await _changeItemService.ListByInitiativeAsync(initiativeId, cancellationToken);
        return await FunctionResponseFactory.SuccessResponseAsync(request, rows, cancellationToken: cancellationToken);
    }
}

/// <summary>POST /enterprise-evolution/initiatives/{initiativeId}/change-items —
/// creates a new cm.ChangeItem row (manual add; AI candidates come from
/// POST .../change-items/discover) on the current DRAFT narrative version.</summary>
public sealed class CreateChangeItemFunction
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    private readonly ChangeItemService _changeItemService;
    private readonly PersonService _personService;

    public CreateChangeItemFunction(ChangeItemService changeItemService, PersonService personService)
    {
        _changeItemService = changeItemService;
        _personService = personService;
    }

    [Function("CreateChangeItem")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "enterprise-evolution/initiatives/{initiativeId:guid}/change-items")]
        HttpRequestData request,
        Guid initiativeId,
        CancellationToken cancellationToken)
    {
        var (person, errorResponse) = await ActingPersonResolver.ResolveAsync(request, _personService, cancellationToken);
        if (errorResponse is not null) return errorResponse;

        SaveChangeItemRequest? body;
        try
        {
            body = await JsonSerializer.DeserializeAsync<SaveChangeItemRequest>(request.Body, JsonOptions, cancellationToken);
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
            var row = await _changeItemService.CreateAsync(initiativeId, body, person!.PersonId, cancellationToken);
            return await FunctionResponseFactory.SuccessResponseAsync(request, row, HttpStatusCode.Created, cancellationToken);
        }
        catch (InvalidOperationException ex)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidChangeItem", ex.Message, cancellationToken);
        }
    }
}

/// <summary>PUT /enterprise-evolution/change-items/{changeItemId} — updates an
/// existing cm.ChangeItem row in place.</summary>
public sealed class UpdateChangeItemFunction
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    private readonly ChangeItemService _changeItemService;
    private readonly PersonService _personService;

    public UpdateChangeItemFunction(ChangeItemService changeItemService, PersonService personService)
    {
        _changeItemService = changeItemService;
        _personService = personService;
    }

    [Function("UpdateChangeItem")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "put", Route = "enterprise-evolution/change-items/{changeItemId:guid}")]
        HttpRequestData request,
        Guid changeItemId,
        CancellationToken cancellationToken)
    {
        var (person, errorResponse) = await ActingPersonResolver.ResolveAsync(request, _personService, cancellationToken);
        if (errorResponse is not null) return errorResponse;

        SaveChangeItemRequest? body;
        try
        {
            body = await JsonSerializer.DeserializeAsync<SaveChangeItemRequest>(request.Body, JsonOptions, cancellationToken);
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
            var row = await _changeItemService.UpdateAsync(changeItemId, body, person!.PersonId, cancellationToken);
            return await FunctionResponseFactory.SuccessResponseAsync(request, row, cancellationToken: cancellationToken);
        }
        catch (InvalidOperationException ex)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidChangeItem", ex.Message, cancellationToken);
        }
    }
}

/// <summary>PUT /enterprise-evolution/change-items/{changeItemId}/status — human
/// review decision (CONFIRMED/REJECTED) on an AI-discovered change candidate.</summary>
public sealed class SetChangeItemStatusFunction
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    private readonly ChangeItemService _changeItemService;
    private readonly PersonService _personService;

    public SetChangeItemStatusFunction(ChangeItemService changeItemService, PersonService personService)
    {
        _changeItemService = changeItemService;
        _personService = personService;
    }

    [Function("SetChangeItemStatus")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "put", Route = "enterprise-evolution/change-items/{changeItemId:guid}/status")]
        HttpRequestData request,
        Guid changeItemId,
        CancellationToken cancellationToken)
    {
        var (person, errorResponse) = await ActingPersonResolver.ResolveAsync(request, _personService, cancellationToken);
        if (errorResponse is not null) return errorResponse;

        SetChangeItemStatusRequest? body;
        try
        {
            body = await JsonSerializer.DeserializeAsync<SetChangeItemStatusRequest>(request.Body, JsonOptions, cancellationToken);
        }
        catch (JsonException)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidJson", "The request body contains invalid JSON.", cancellationToken);
        }

        if (body is null || string.IsNullOrWhiteSpace(body.StatusCode))
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "BodyRequired", "StatusCode is required.", cancellationToken);
        }

        try
        {
            var row = await _changeItemService.SetStatusAsync(changeItemId, body.StatusCode, person!.PersonId, cancellationToken);
            return await FunctionResponseFactory.SuccessResponseAsync(request, row, cancellationToken: cancellationToken);
        }
        catch (InvalidOperationException ex)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidChangeItem", ex.Message, cancellationToken);
        }
    }
}

/// <summary>DELETE /enterprise-evolution/change-items/{changeItemId} — soft-deletes
/// a cm.ChangeItem row.</summary>
public sealed class DeleteChangeItemFunction
{
    private readonly ChangeItemService _changeItemService;
    private readonly PersonService _personService;

    public DeleteChangeItemFunction(ChangeItemService changeItemService, PersonService personService)
    {
        _changeItemService = changeItemService;
        _personService = personService;
    }

    [Function("DeleteChangeItem")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "delete", Route = "enterprise-evolution/change-items/{changeItemId:guid}")]
        HttpRequestData request,
        Guid changeItemId,
        CancellationToken cancellationToken)
    {
        var (person, errorResponse) = await ActingPersonResolver.ResolveAsync(request, _personService, cancellationToken);
        if (errorResponse is not null) return errorResponse;

        try
        {
            await _changeItemService.DeleteAsync(changeItemId, person!.PersonId, cancellationToken);
            return request.CreateResponse(HttpStatusCode.NoContent);
        }
        catch (InvalidOperationException ex)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidChangeItem", ex.Message, cancellationToken);
        }
    }
}
