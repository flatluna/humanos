using System.Net;
using System.Text.Json;
using HumanOS.Contracts.EnterpriseEvolution;
using HumanOS.Services;
using HumanOS.Services.EnterpriseEvolution;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;

namespace HumanOS.AzureFunctions.Api.EnterpriseEvolution;

/// <summary>GET /enterprise-evolution/initiatives/{initiativeId}/scope — lists the
/// cm.ChangeScope rows of the current DRAFT narrative version (MVP wizard Step 3).</summary>
public sealed class GetChangeScopesFunction
{
    private readonly ChangeScopeService _scopeService;
    private readonly PersonService _personService;

    public GetChangeScopesFunction(ChangeScopeService scopeService, PersonService personService)
    {
        _scopeService = scopeService;
        _personService = personService;
    }

    [Function("GetChangeScopes")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "enterprise-evolution/initiatives/{initiativeId:guid}/scope")]
        HttpRequestData request,
        Guid initiativeId,
        CancellationToken cancellationToken)
    {
        var (_, errorResponse) = await ActingPersonResolver.ResolveAsync(request, _personService, cancellationToken);
        if (errorResponse is not null) return errorResponse;

        var rows = await _scopeService.ListByInitiativeAsync(initiativeId, cancellationToken);
        return await FunctionResponseFactory.SuccessResponseAsync(request, rows, cancellationToken: cancellationToken);
    }
}

/// <summary>POST /enterprise-evolution/initiatives/{initiativeId}/scope — creates a
/// new cm.ChangeScope row on the current DRAFT narrative version.</summary>
public sealed class CreateChangeScopeFunction
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    private readonly ChangeScopeService _scopeService;
    private readonly PersonService _personService;

    public CreateChangeScopeFunction(ChangeScopeService scopeService, PersonService personService)
    {
        _scopeService = scopeService;
        _personService = personService;
    }

    [Function("CreateChangeScope")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "enterprise-evolution/initiatives/{initiativeId:guid}/scope")]
        HttpRequestData request,
        Guid initiativeId,
        CancellationToken cancellationToken)
    {
        var (person, errorResponse) = await ActingPersonResolver.ResolveAsync(request, _personService, cancellationToken);
        if (errorResponse is not null) return errorResponse;

        SaveChangeScopeRequest? body;
        try
        {
            body = await JsonSerializer.DeserializeAsync<SaveChangeScopeRequest>(request.Body, JsonOptions, cancellationToken);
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
            var row = await _scopeService.CreateAsync(initiativeId, body, person!.PersonId, cancellationToken);
            return await FunctionResponseFactory.SuccessResponseAsync(request, row, HttpStatusCode.Created, cancellationToken);
        }
        catch (InvalidOperationException ex)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidChangeScope", ex.Message, cancellationToken);
        }
    }
}

/// <summary>PUT /enterprise-evolution/scope/{changeScopeId} — updates an existing
/// cm.ChangeScope row in place.</summary>
public sealed class UpdateChangeScopeFunction
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    private readonly ChangeScopeService _scopeService;
    private readonly PersonService _personService;

    public UpdateChangeScopeFunction(ChangeScopeService scopeService, PersonService personService)
    {
        _scopeService = scopeService;
        _personService = personService;
    }

    [Function("UpdateChangeScope")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "put", Route = "enterprise-evolution/scope/{changeScopeId:guid}")]
        HttpRequestData request,
        Guid changeScopeId,
        CancellationToken cancellationToken)
    {
        var (person, errorResponse) = await ActingPersonResolver.ResolveAsync(request, _personService, cancellationToken);
        if (errorResponse is not null) return errorResponse;

        SaveChangeScopeRequest? body;
        try
        {
            body = await JsonSerializer.DeserializeAsync<SaveChangeScopeRequest>(request.Body, JsonOptions, cancellationToken);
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
            var row = await _scopeService.UpdateAsync(changeScopeId, body, person!.PersonId, cancellationToken);
            return await FunctionResponseFactory.SuccessResponseAsync(request, row, cancellationToken: cancellationToken);
        }
        catch (InvalidOperationException ex)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidChangeScope", ex.Message, cancellationToken);
        }
    }
}

/// <summary>DELETE /enterprise-evolution/scope/{changeScopeId} — soft-deletes a
/// cm.ChangeScope row.</summary>
public sealed class DeleteChangeScopeFunction
{
    private readonly ChangeScopeService _scopeService;
    private readonly PersonService _personService;

    public DeleteChangeScopeFunction(ChangeScopeService scopeService, PersonService personService)
    {
        _scopeService = scopeService;
        _personService = personService;
    }

    [Function("DeleteChangeScope")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "delete", Route = "enterprise-evolution/scope/{changeScopeId:guid}")]
        HttpRequestData request,
        Guid changeScopeId,
        CancellationToken cancellationToken)
    {
        var (person, errorResponse) = await ActingPersonResolver.ResolveAsync(request, _personService, cancellationToken);
        if (errorResponse is not null) return errorResponse;

        try
        {
            await _scopeService.DeleteAsync(changeScopeId, person!.PersonId, cancellationToken);
            return request.CreateResponse(HttpStatusCode.NoContent);
        }
        catch (InvalidOperationException ex)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidChangeScope", ex.Message, cancellationToken);
        }
    }
}
