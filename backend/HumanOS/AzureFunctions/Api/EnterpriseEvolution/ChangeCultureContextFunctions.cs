using System.Net;
using System.Text.Json;
using HumanOS.Contracts.EnterpriseEvolution;
using HumanOS.Services;
using HumanOS.Services.EnterpriseEvolution;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;

namespace HumanOS.AzureFunctions.Api.EnterpriseEvolution;

/// <summary>GET /enterprise-evolution/initiatives/{initiativeId}/culture-context — lists
/// the cm.ChangeCultureContext rows of the current DRAFT narrative version.</summary>
public sealed class GetChangeCultureContextsFunction
{
    private readonly ChangeCultureContextService _service;
    private readonly PersonService _personService;

    public GetChangeCultureContextsFunction(ChangeCultureContextService service, PersonService personService)
    {
        _service = service;
        _personService = personService;
    }

    [Function("GetChangeCultureContexts")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "enterprise-evolution/initiatives/{initiativeId:guid}/culture-context")]
        HttpRequestData request,
        Guid initiativeId,
        CancellationToken cancellationToken)
    {
        var (_, errorResponse) = await ActingPersonResolver.ResolveAsync(request, _personService, cancellationToken);
        if (errorResponse is not null) return errorResponse;

        var rows = await _service.ListByInitiativeAsync(initiativeId, cancellationToken);
        return await FunctionResponseFactory.SuccessResponseAsync(request, rows, cancellationToken: cancellationToken);
    }
}

/// <summary>POST /enterprise-evolution/initiatives/{initiativeId}/culture-context — links a
/// Culture Library principle to the current DRAFT narrative version.</summary>
public sealed class CreateChangeCultureContextFunction
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    private readonly ChangeCultureContextService _service;
    private readonly PersonService _personService;

    public CreateChangeCultureContextFunction(ChangeCultureContextService service, PersonService personService)
    {
        _service = service;
        _personService = personService;
    }

    [Function("CreateChangeCultureContext")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "enterprise-evolution/initiatives/{initiativeId:guid}/culture-context")]
        HttpRequestData request,
        Guid initiativeId,
        CancellationToken cancellationToken)
    {
        var (person, errorResponse) = await ActingPersonResolver.ResolveAsync(request, _personService, cancellationToken);
        if (errorResponse is not null) return errorResponse;

        SaveChangeCultureContextRequest? body;
        try
        {
            body = await JsonSerializer.DeserializeAsync<SaveChangeCultureContextRequest>(request.Body, JsonOptions, cancellationToken);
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
            var row = await _service.CreateAsync(initiativeId, body, person!.PersonId, cancellationToken);
            return await FunctionResponseFactory.SuccessResponseAsync(request, row, HttpStatusCode.Created, cancellationToken);
        }
        catch (InvalidOperationException ex)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidChangeCultureContext", ex.Message, cancellationToken);
        }
    }
}

/// <summary>PUT /enterprise-evolution/culture-context/{changeCultureContextId} — updates an
/// existing cm.ChangeCultureContext row (influence, change impact summary) in place.</summary>
public sealed class UpdateChangeCultureContextFunction
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    private readonly ChangeCultureContextService _service;
    private readonly PersonService _personService;

    public UpdateChangeCultureContextFunction(ChangeCultureContextService service, PersonService personService)
    {
        _service = service;
        _personService = personService;
    }

    [Function("UpdateChangeCultureContext")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "put", Route = "enterprise-evolution/culture-context/{changeCultureContextId:guid}")]
        HttpRequestData request,
        Guid changeCultureContextId,
        CancellationToken cancellationToken)
    {
        var (person, errorResponse) = await ActingPersonResolver.ResolveAsync(request, _personService, cancellationToken);
        if (errorResponse is not null) return errorResponse;

        SaveChangeCultureContextRequest? body;
        try
        {
            body = await JsonSerializer.DeserializeAsync<SaveChangeCultureContextRequest>(request.Body, JsonOptions, cancellationToken);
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
            var row = await _service.UpdateAsync(changeCultureContextId, body, person!.PersonId, cancellationToken);
            return await FunctionResponseFactory.SuccessResponseAsync(request, row, cancellationToken: cancellationToken);
        }
        catch (InvalidOperationException ex)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidChangeCultureContext", ex.Message, cancellationToken);
        }
    }
}

/// <summary>DELETE /enterprise-evolution/culture-context/{changeCultureContextId} —
/// soft-deletes a cm.ChangeCultureContext row.</summary>
public sealed class DeleteChangeCultureContextFunction
{
    private readonly ChangeCultureContextService _service;
    private readonly PersonService _personService;

    public DeleteChangeCultureContextFunction(ChangeCultureContextService service, PersonService personService)
    {
        _service = service;
        _personService = personService;
    }

    [Function("DeleteChangeCultureContext")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "delete", Route = "enterprise-evolution/culture-context/{changeCultureContextId:guid}")]
        HttpRequestData request,
        Guid changeCultureContextId,
        CancellationToken cancellationToken)
    {
        var (person, errorResponse) = await ActingPersonResolver.ResolveAsync(request, _personService, cancellationToken);
        if (errorResponse is not null) return errorResponse;

        try
        {
            await _service.DeleteAsync(changeCultureContextId, person!.PersonId, cancellationToken);
            return request.CreateResponse(HttpStatusCode.NoContent);
        }
        catch (InvalidOperationException ex)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidChangeCultureContext", ex.Message, cancellationToken);
        }
    }
}
