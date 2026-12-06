using System.Net;
using System.Text.Json;
using HumanOS.Contracts.EnterpriseEvolution;
using HumanOS.Services;
using HumanOS.Services.EnterpriseEvolution;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;

namespace HumanOS.AzureFunctions.Api.EnterpriseEvolution;

/// <summary>GET /enterprise-evolution/initiatives/{initiativeId}/role-cards — lists the
/// Role Cards of the current DRAFT narrative version, each with its Today/Tomorrow
/// behaviors, Engram links, and assignments.</summary>
public sealed class GetRoleCardsFunction
{
    private readonly RoleCardService _roleCardService;
    private readonly PersonService _personService;

    public GetRoleCardsFunction(RoleCardService roleCardService, PersonService personService)
    {
        _roleCardService = roleCardService;
        _personService = personService;
    }

    [Function("GetRoleCards")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "enterprise-evolution/initiatives/{initiativeId:guid}/role-cards")]
        HttpRequestData request,
        Guid initiativeId,
        CancellationToken cancellationToken)
    {
        var (_, errorResponse) = await ActingPersonResolver.ResolveAsync(request, _personService, cancellationToken);
        if (errorResponse is not null) return errorResponse;

        var rows = await _roleCardService.ListByInitiativeAsync(initiativeId, cancellationToken);
        return await FunctionResponseFactory.SuccessResponseAsync(request, rows, cancellationToken: cancellationToken);
    }
}

/// <summary>GET /enterprise-evolution/role-cards/{roleCardId} — one Role Card in full.</summary>
public sealed class GetRoleCardByIdFunction
{
    private readonly RoleCardService _roleCardService;
    private readonly PersonService _personService;

    public GetRoleCardByIdFunction(RoleCardService roleCardService, PersonService personService)
    {
        _roleCardService = roleCardService;
        _personService = personService;
    }

    [Function("GetRoleCardById")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "enterprise-evolution/role-cards/{roleCardId:guid}")]
        HttpRequestData request,
        Guid roleCardId,
        CancellationToken cancellationToken)
    {
        var (_, errorResponse) = await ActingPersonResolver.ResolveAsync(request, _personService, cancellationToken);
        if (errorResponse is not null) return errorResponse;

        var row = await _roleCardService.GetByIdAsync(roleCardId, cancellationToken);
        if (row is null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.NotFound, "RoleCardNotFound", $"Role Card {roleCardId} was not found.", cancellationToken);
        }
        return await FunctionResponseFactory.SuccessResponseAsync(request, row, cancellationToken: cancellationToken);
    }
}

/// <summary>POST /enterprise-evolution/initiatives/{initiativeId}/role-cards — creates a
/// new Role Card for an impacted role on the current DRAFT narrative version.</summary>
public sealed class CreateRoleCardFunction
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    private readonly RoleCardService _roleCardService;
    private readonly PersonService _personService;

    public CreateRoleCardFunction(RoleCardService roleCardService, PersonService personService)
    {
        _roleCardService = roleCardService;
        _personService = personService;
    }

    [Function("CreateRoleCard")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "enterprise-evolution/initiatives/{initiativeId:guid}/role-cards")]
        HttpRequestData request,
        Guid initiativeId,
        CancellationToken cancellationToken)
    {
        var (person, errorResponse) = await ActingPersonResolver.ResolveAsync(request, _personService, cancellationToken);
        if (errorResponse is not null) return errorResponse;

        SaveRoleCardRequest? body;
        try
        {
            body = await JsonSerializer.DeserializeAsync<SaveRoleCardRequest>(request.Body, JsonOptions, cancellationToken);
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
            var row = await _roleCardService.CreateAsync(initiativeId, body, person!.PersonId, cancellationToken);
            return await FunctionResponseFactory.SuccessResponseAsync(request, row, HttpStatusCode.Created, cancellationToken);
        }
        catch (InvalidOperationException ex)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidRoleCard", ex.Message, cancellationToken);
        }
    }
}

public sealed class SyncRoleCardsFromApprovedImpactsFunction
{
    private readonly RoleCardService _roleCardService;
    private readonly PersonService _personService;

    public SyncRoleCardsFromApprovedImpactsFunction(RoleCardService roleCardService, PersonService personService)
    {
        _roleCardService = roleCardService;
        _personService = personService;
    }

    [Function("SyncRoleCardsFromApprovedImpacts")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "enterprise-evolution/initiatives/{initiativeId:guid}/role-cards/sync-from-approved-impacts")]
        HttpRequestData request,
        Guid initiativeId,
        CancellationToken cancellationToken)
    {
        var (person, errorResponse) = await ActingPersonResolver.ResolveAsync(request, _personService, cancellationToken);
        if (errorResponse is not null) return errorResponse;
        try
        {
            var result = await _roleCardService.SyncFromApprovedRoleImpactsAsync(
                initiativeId, person!.PersonId, cancellationToken);
            return await FunctionResponseFactory.SuccessResponseAsync(request, result, cancellationToken: cancellationToken);
        }
        catch (InvalidOperationException ex)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "RoleCardSyncFailed", ex.Message, cancellationToken);
        }
    }
}

public sealed class GenerateRoleCardDraftFunction
{
    private readonly RoleCardService _roleCardService;
    private readonly PersonService _personService;

    public GenerateRoleCardDraftFunction(RoleCardService roleCardService, PersonService personService)
    {
        _roleCardService = roleCardService;
        _personService = personService;
    }

    [Function("GenerateRoleCardDraft")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "enterprise-evolution/role-cards/{roleCardId:guid}/draft")]
        HttpRequestData request,
        Guid roleCardId,
        CancellationToken cancellationToken)
    {
        var (person, errorResponse) = await ActingPersonResolver.ResolveAsync(request, _personService, cancellationToken);
        if (errorResponse is not null) return errorResponse;
        var language = request.Query["language"] ?? "es";
        try
        {
            var result = await _roleCardService.GenerateAiDraftAsync(
                roleCardId, language!, person!.PersonId, cancellationToken);
            return await FunctionResponseFactory.SuccessResponseAsync(request, result, cancellationToken: cancellationToken);
        }
        catch (InvalidOperationException ex)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "RoleCardDraftFailed", ex.Message, cancellationToken);
        }
    }
}

/// <summary>PUT /enterprise-evolution/role-cards/{roleCardId} — updates an existing
/// Role Card's change summary/status in place.</summary>
public sealed class UpdateRoleCardFunction
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    private readonly RoleCardService _roleCardService;
    private readonly PersonService _personService;

    public UpdateRoleCardFunction(RoleCardService roleCardService, PersonService personService)
    {
        _roleCardService = roleCardService;
        _personService = personService;
    }

    [Function("UpdateRoleCard")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "put", Route = "enterprise-evolution/role-cards/{roleCardId:guid}")]
        HttpRequestData request,
        Guid roleCardId,
        CancellationToken cancellationToken)
    {
        var (person, errorResponse) = await ActingPersonResolver.ResolveAsync(request, _personService, cancellationToken);
        if (errorResponse is not null) return errorResponse;

        SaveRoleCardRequest? body;
        try
        {
            body = await JsonSerializer.DeserializeAsync<SaveRoleCardRequest>(request.Body, JsonOptions, cancellationToken);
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
            var row = await _roleCardService.UpdateAsync(roleCardId, body, person!.PersonId, cancellationToken);
            return await FunctionResponseFactory.SuccessResponseAsync(request, row, cancellationToken: cancellationToken);
        }
        catch (InvalidOperationException ex)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidRoleCard", ex.Message, cancellationToken);
        }
    }
}

/// <summary>DELETE /enterprise-evolution/role-cards/{roleCardId} — soft-deletes a
/// Role Card.</summary>
public sealed class DeleteRoleCardFunction
{
    private readonly RoleCardService _roleCardService;
    private readonly PersonService _personService;

    public DeleteRoleCardFunction(RoleCardService roleCardService, PersonService personService)
    {
        _roleCardService = roleCardService;
        _personService = personService;
    }

    [Function("DeleteRoleCard")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "delete", Route = "enterprise-evolution/role-cards/{roleCardId:guid}")]
        HttpRequestData request,
        Guid roleCardId,
        CancellationToken cancellationToken)
    {
        var (person, errorResponse) = await ActingPersonResolver.ResolveAsync(request, _personService, cancellationToken);
        if (errorResponse is not null) return errorResponse;

        try
        {
            await _roleCardService.DeleteAsync(roleCardId, person!.PersonId, cancellationToken);
            return request.CreateResponse(HttpStatusCode.NoContent);
        }
        catch (InvalidOperationException ex)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidRoleCard", ex.Message, cancellationToken);
        }
    }
}

/// <summary>POST /enterprise-evolution/role-cards/{roleCardId}/assignments — assigns a
/// Person to the role this card represents.</summary>
public sealed class AssignPersonToRoleCardFunction
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    private readonly RoleCardService _roleCardService;
    private readonly PersonService _personService;

    public AssignPersonToRoleCardFunction(RoleCardService roleCardService, PersonService personService)
    {
        _roleCardService = roleCardService;
        _personService = personService;
    }

    [Function("AssignPersonToRoleCard")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "enterprise-evolution/role-cards/{roleCardId:guid}/assignments")]
        HttpRequestData request,
        Guid roleCardId,
        CancellationToken cancellationToken)
    {
        var (person, errorResponse) = await ActingPersonResolver.ResolveAsync(request, _personService, cancellationToken);
        if (errorResponse is not null) return errorResponse;

        AssignPersonToRoleCardRequest? body;
        try
        {
            body = await JsonSerializer.DeserializeAsync<AssignPersonToRoleCardRequest>(request.Body, JsonOptions, cancellationToken);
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
            var row = await _roleCardService.AssignPersonAsync(roleCardId, body, person!.PersonId, cancellationToken);
            return await FunctionResponseFactory.SuccessResponseAsync(request, row, HttpStatusCode.Created, cancellationToken);
        }
        catch (InvalidOperationException ex)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidRoleCardAssignment", ex.Message, cancellationToken);
        }
    }
}

/// <summary>DELETE /enterprise-evolution/role-cards/assignments/{assignmentId} — ends an
/// active Role Card assignment (person reassigned or left the role).</summary>
public sealed class UnassignPersonFromRoleCardFunction
{
    private readonly RoleCardService _roleCardService;
    private readonly PersonService _personService;

    public UnassignPersonFromRoleCardFunction(RoleCardService roleCardService, PersonService personService)
    {
        _roleCardService = roleCardService;
        _personService = personService;
    }

    [Function("UnassignPersonFromRoleCard")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "delete", Route = "enterprise-evolution/role-cards/assignments/{assignmentId:guid}")]
        HttpRequestData request,
        Guid assignmentId,
        CancellationToken cancellationToken)
    {
        var (_, errorResponse) = await ActingPersonResolver.ResolveAsync(request, _personService, cancellationToken);
        if (errorResponse is not null) return errorResponse;

        try
        {
            await _roleCardService.UnassignPersonAsync(assignmentId, cancellationToken);
            return request.CreateResponse(HttpStatusCode.NoContent);
        }
        catch (InvalidOperationException ex)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidRoleCardAssignment", ex.Message, cancellationToken);
        }
    }
}

/// <summary>POST /enterprise-evolution/role-cards/{roleCardId}/outcome-metrics —
/// selects one of the initiative's approved Success Metrics as what this
/// role's change is expected to help produce ("What the business expects to
/// get"). Stores a pointer (OutcomeMetricId) only.</summary>
public sealed class SelectRoleCardOutcomeMetricFunction
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    private readonly RoleCardService _roleCardService;
    private readonly PersonService _personService;

    public SelectRoleCardOutcomeMetricFunction(RoleCardService roleCardService, PersonService personService)
    {
        _roleCardService = roleCardService;
        _personService = personService;
    }

    [Function("SelectRoleCardOutcomeMetric")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "enterprise-evolution/role-cards/{roleCardId:guid}/outcome-metrics")]
        HttpRequestData request,
        Guid roleCardId,
        CancellationToken cancellationToken)
    {
        var (person, errorResponse) = await ActingPersonResolver.ResolveAsync(request, _personService, cancellationToken);
        if (errorResponse is not null) return errorResponse;

        SelectRoleCardOutcomeMetricRequest? body;
        try
        {
            body = await JsonSerializer.DeserializeAsync<SelectRoleCardOutcomeMetricRequest>(request.Body, JsonOptions, cancellationToken);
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
            var row = await _roleCardService.SelectOutcomeMetricAsync(roleCardId, body, person!.PersonId, cancellationToken);
            return await FunctionResponseFactory.SuccessResponseAsync(request, row, HttpStatusCode.Created, cancellationToken);
        }
        catch (InvalidOperationException ex)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidRoleCardOutcomeMetric", ex.Message, cancellationToken);
        }
    }
}

/// <summary>DELETE /enterprise-evolution/role-cards/outcome-metrics/{roleCardOutcomeMetricId}
/// — removes a Success Metric selection from a Role Card (the metric itself is
/// untouched).</summary>
public sealed class UnselectRoleCardOutcomeMetricFunction
{
    private readonly RoleCardService _roleCardService;
    private readonly PersonService _personService;

    public UnselectRoleCardOutcomeMetricFunction(RoleCardService roleCardService, PersonService personService)
    {
        _roleCardService = roleCardService;
        _personService = personService;
    }

    [Function("UnselectRoleCardOutcomeMetric")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "delete", Route = "enterprise-evolution/role-cards/outcome-metrics/{roleCardOutcomeMetricId:guid}")]
        HttpRequestData request,
        Guid roleCardOutcomeMetricId,
        CancellationToken cancellationToken)
    {
        var (_, errorResponse) = await ActingPersonResolver.ResolveAsync(request, _personService, cancellationToken);
        if (errorResponse is not null) return errorResponse;

        try
        {
            await _roleCardService.UnselectOutcomeMetricAsync(roleCardOutcomeMetricId, cancellationToken);
            return request.CreateResponse(HttpStatusCode.NoContent);
        }
        catch (InvalidOperationException ex)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidRoleCardOutcomeMetric", ex.Message, cancellationToken);
        }
    }
}

/// <summary>PUT /enterprise-evolution/role-cards/assignments/{assignmentId}/progress —
/// upserts one assigned person's completion status for one behavior/Engram on
/// their Role Card.</summary>
public sealed class UpdateRoleCardPersonProgressFunction
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    private readonly RoleCardService _roleCardService;
    private readonly PersonService _personService;

    public UpdateRoleCardPersonProgressFunction(RoleCardService roleCardService, PersonService personService)
    {
        _roleCardService = roleCardService;
        _personService = personService;
    }

    [Function("UpdateRoleCardPersonProgress")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "put", Route = "enterprise-evolution/role-cards/assignments/{assignmentId:guid}/progress")]
        HttpRequestData request,
        Guid assignmentId,
        CancellationToken cancellationToken)
    {
        var (_, errorResponse) = await ActingPersonResolver.ResolveAsync(request, _personService, cancellationToken);
        if (errorResponse is not null) return errorResponse;

        UpdateRoleCardPersonProgressRequest? body;
        try
        {
            body = await JsonSerializer.DeserializeAsync<UpdateRoleCardPersonProgressRequest>(request.Body, JsonOptions, cancellationToken);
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
            var row = await _roleCardService.UpdateProgressAsync(assignmentId, body, cancellationToken);
            return await FunctionResponseFactory.SuccessResponseAsync(request, row, cancellationToken: cancellationToken);
        }
        catch (InvalidOperationException ex)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidRoleCardProgress", ex.Message, cancellationToken);
        }
    }
}
