using System.Net;
using System.Text.Json;
using HumanOS.Contracts.EnterpriseEvolution;
using HumanOS.Services;
using HumanOS.Services.EnterpriseEvolution;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;

namespace HumanOS.AzureFunctions.Api.EnterpriseEvolution;

/// <summary>GET /enterprise-evolution/initiatives/{initiativeId}/impact — lists the
/// cm.ChangeImpact rows of the current DRAFT narrative version (MVP wizard Step 3).</summary>
public sealed class GetChangeImpactsFunction
{
    private readonly ChangeImpactService _impactService;
    private readonly PersonService _personService;

    public GetChangeImpactsFunction(ChangeImpactService impactService, PersonService personService)
    {
        _impactService = impactService;
        _personService = personService;
    }

    [Function("GetChangeImpacts")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "enterprise-evolution/initiatives/{initiativeId:guid}/impact")]
        HttpRequestData request,
        Guid initiativeId,
        CancellationToken cancellationToken)
    {
        var (_, errorResponse) = await ActingPersonResolver.ResolveAsync(request, _personService, cancellationToken);
        if (errorResponse is not null) return errorResponse;

        var rows = await _impactService.ListByInitiativeAsync(initiativeId, cancellationToken);
        return await FunctionResponseFactory.SuccessResponseAsync(request, rows, cancellationToken: cancellationToken);
    }
}

/// <summary>POST /enterprise-evolution/initiatives/{initiativeId}/impact — creates a
/// new cm.ChangeImpact row on the current DRAFT narrative version.</summary>
public sealed class CreateChangeImpactFunction
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    private readonly ChangeImpactService _impactService;
    private readonly PersonService _personService;

    public CreateChangeImpactFunction(ChangeImpactService impactService, PersonService personService)
    {
        _impactService = impactService;
        _personService = personService;
    }

    [Function("CreateChangeImpact")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "enterprise-evolution/initiatives/{initiativeId:guid}/impact")]
        HttpRequestData request,
        Guid initiativeId,
        CancellationToken cancellationToken)
    {
        var (person, errorResponse) = await ActingPersonResolver.ResolveAsync(request, _personService, cancellationToken);
        if (errorResponse is not null) return errorResponse;

        SaveChangeImpactRequest? body;
        try
        {
            body = await JsonSerializer.DeserializeAsync<SaveChangeImpactRequest>(request.Body, JsonOptions, cancellationToken);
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
            var row = await _impactService.CreateAsync(initiativeId, body, person!.PersonId, cancellationToken);
            return await FunctionResponseFactory.SuccessResponseAsync(request, row, HttpStatusCode.Created, cancellationToken);
        }
        catch (InvalidOperationException ex)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidChangeImpact", ex.Message, cancellationToken);
        }
    }
}

/// <summary>PUT /enterprise-evolution/impact/{changeImpactId} — updates an existing
/// cm.ChangeImpact row in place.</summary>
public sealed class UpdateChangeImpactFunction
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    private readonly ChangeImpactService _impactService;
    private readonly PersonService _personService;

    public UpdateChangeImpactFunction(ChangeImpactService impactService, PersonService personService)
    {
        _impactService = impactService;
        _personService = personService;
    }

    [Function("UpdateChangeImpact")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "put", Route = "enterprise-evolution/impact/{changeImpactId:guid}")]
        HttpRequestData request,
        Guid changeImpactId,
        CancellationToken cancellationToken)
    {
        var (person, errorResponse) = await ActingPersonResolver.ResolveAsync(request, _personService, cancellationToken);
        if (errorResponse is not null) return errorResponse;

        SaveChangeImpactRequest? body;
        try
        {
            body = await JsonSerializer.DeserializeAsync<SaveChangeImpactRequest>(request.Body, JsonOptions, cancellationToken);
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
            var row = await _impactService.UpdateAsync(changeImpactId, body, person!.PersonId, cancellationToken);
            return await FunctionResponseFactory.SuccessResponseAsync(request, row, cancellationToken: cancellationToken);
        }
        catch (InvalidOperationException ex)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidChangeImpact", ex.Message, cancellationToken);
        }
    }
}

/// <summary>DELETE /enterprise-evolution/impact/{changeImpactId} — soft-deletes a
/// cm.ChangeImpact row.</summary>
public sealed class DeleteChangeImpactFunction
{
    private readonly ChangeImpactService _impactService;
    private readonly PersonService _personService;

    public DeleteChangeImpactFunction(ChangeImpactService impactService, PersonService personService)
    {
        _impactService = impactService;
        _personService = personService;
    }

    [Function("DeleteChangeImpact")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "delete", Route = "enterprise-evolution/impact/{changeImpactId:guid}")]
        HttpRequestData request,
        Guid changeImpactId,
        CancellationToken cancellationToken)
    {
        var (person, errorResponse) = await ActingPersonResolver.ResolveAsync(request, _personService, cancellationToken);
        if (errorResponse is not null) return errorResponse;

        try
        {
            await _impactService.DeleteAsync(changeImpactId, person!.PersonId, cancellationToken);
            return request.CreateResponse(HttpStatusCode.NoContent);
        }
        catch (InvalidOperationException ex)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidChangeImpact", ex.Message, cancellationToken);
        }
    }
}
