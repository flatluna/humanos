using System.Net;
using System.Text.Json;
using HumanOS.Contracts.EnterpriseEvolution;
using HumanOS.Services;
using HumanOS.Services.EnterpriseEvolution;
using HumanOS.Storage;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;

namespace HumanOS.AzureFunctions.Api.EnterpriseEvolution;

/// <summary>GET /enterprise-evolution/initiatives/{initiativeId}/project-plan — the
/// header (delivery approach, project owner, dates) plus all milestones and their
/// action items.</summary>
public sealed class GetProjectPlanFunction
{
    private readonly ProjectPlanningService _service;
    private readonly PersonService _personService;

    public GetProjectPlanFunction(ProjectPlanningService service, PersonService personService)
    {
        _service = service;
        _personService = personService;
    }

    [Function("GetProjectPlan")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "enterprise-evolution/initiatives/{initiativeId:guid}/project-plan")]
        HttpRequestData request,
        Guid initiativeId,
        CancellationToken cancellationToken)
    {
        var (_, errorResponse) = await ActingPersonResolver.ResolveAsync(request, _personService, cancellationToken);
        if (errorResponse is not null) return errorResponse;

        try
        {
            var query = System.Web.HttpUtility.ParseQueryString(request.Url.Query);
            var language = query["language"] ?? "es";
            var plan = await _service.GetAsync(initiativeId, language, cancellationToken);
            return await FunctionResponseFactory.SuccessResponseAsync(request, plan, cancellationToken: cancellationToken);
        }
        catch (InvalidOperationException ex)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.NotFound, "InitiativeNotFound", ex.Message, cancellationToken);
        }
    }
}

/// <summary>PUT /enterprise-evolution/initiatives/{initiativeId}/project-plan — saves
/// the Project Plan header fields (delivery approach, project owner, dates).</summary>
public sealed class SaveProjectPlanHeaderFunction
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    private readonly ProjectPlanningService _service;
    private readonly PersonService _personService;

    public SaveProjectPlanHeaderFunction(ProjectPlanningService service, PersonService personService)
    {
        _service = service;
        _personService = personService;
    }

    [Function("SaveProjectPlanHeader")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "put", Route = "enterprise-evolution/initiatives/{initiativeId:guid}/project-plan")]
        HttpRequestData request,
        Guid initiativeId,
        CancellationToken cancellationToken)
    {
        var (person, errorResponse) = await ActingPersonResolver.ResolveAsync(request, _personService, cancellationToken);
        if (errorResponse is not null) return errorResponse;

        SaveProjectPlanHeaderRequest? body;
        try
        {
            body = await JsonSerializer.DeserializeAsync<SaveProjectPlanHeaderRequest>(request.Body, JsonOptions, cancellationToken);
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
            var plan = await _service.SaveHeaderAsync(initiativeId, body, person!.PersonId, cancellationToken);
            return await FunctionResponseFactory.SuccessResponseAsync(request, plan, cancellationToken: cancellationToken);
        }
        catch (InvalidOperationException ex)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidProjectPlan", ex.Message, cancellationToken);
        }
    }

/// <summary>POST /enterprise-evolution/initiatives/{initiativeId}/project-plan/milestones
/// — creates a milestone.</summary>
public sealed class CreateProjectMilestoneFunction
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    private readonly ProjectPlanningService _service;
    private readonly PersonService _personService;

    public CreateProjectMilestoneFunction(ProjectPlanningService service, PersonService personService)
    {
        _service = service;
        _personService = personService;
    }

    [Function("CreateProjectMilestone")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "enterprise-evolution/initiatives/{initiativeId:guid}/project-plan/milestones")]
        HttpRequestData request,
        Guid initiativeId,
        CancellationToken cancellationToken)
    {
        var (person, errorResponse) = await ActingPersonResolver.ResolveAsync(request, _personService, cancellationToken);
        if (errorResponse is not null) return errorResponse;

        SaveProjectMilestoneRequest? body;
        try
        {
            body = await JsonSerializer.DeserializeAsync<SaveProjectMilestoneRequest>(request.Body, JsonOptions, cancellationToken);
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
            var row = await _service.CreateMilestoneAsync(initiativeId, body, person!.PersonId, cancellationToken);
            return await FunctionResponseFactory.SuccessResponseAsync(request, row, HttpStatusCode.Created, cancellationToken);
        }
        catch (InvalidOperationException ex)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidProjectMilestone", ex.Message, cancellationToken);
        }
    }
}

/// <summary>PUT /enterprise-evolution/project-plan/milestones/{projectMilestoneId} —
/// updates an existing milestone in place.</summary>
public sealed class UpdateProjectMilestoneFunction
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    private readonly ProjectPlanningService _service;
    private readonly PersonService _personService;

    public UpdateProjectMilestoneFunction(ProjectPlanningService service, PersonService personService)
    {
        _service = service;
        _personService = personService;
    }

    [Function("UpdateProjectMilestone")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "put", Route = "enterprise-evolution/project-plan/milestones/{projectMilestoneId:guid}")]
        HttpRequestData request,
        Guid projectMilestoneId,
        CancellationToken cancellationToken)
    {
        var (person, errorResponse) = await ActingPersonResolver.ResolveAsync(request, _personService, cancellationToken);
        if (errorResponse is not null) return errorResponse;

        SaveProjectMilestoneRequest? body;
        try
        {
            body = await JsonSerializer.DeserializeAsync<SaveProjectMilestoneRequest>(request.Body, JsonOptions, cancellationToken);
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
            var row = await _service.UpdateMilestoneAsync(projectMilestoneId, body, person!.PersonId, cancellationToken);
            return await FunctionResponseFactory.SuccessResponseAsync(request, row, cancellationToken: cancellationToken);
        }
        catch (InvalidOperationException ex)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidProjectMilestone", ex.Message, cancellationToken);
        }
    }
}

/// <summary>DELETE /enterprise-evolution/project-plan/milestones/{projectMilestoneId}
/// — soft-deletes a milestone.</summary>
/// <summary>POST /enterprise-evolution/project-plan/action-items — creates an action
/// item on a milestone.</summary>
public sealed class CreateProjectActionItemFunction
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    private readonly ProjectPlanningService _service;
    private readonly PersonService _personService;

    public CreateProjectActionItemFunction(ProjectPlanningService service, PersonService personService)
    {
        _service = service;
        _personService = personService;
    }

    [Function("CreateProjectActionItem")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "enterprise-evolution/project-plan/action-items")]
        HttpRequestData request,
        CancellationToken cancellationToken)
    {
        var (person, errorResponse) = await ActingPersonResolver.ResolveAsync(request, _personService, cancellationToken);
        if (errorResponse is not null) return errorResponse;

        SaveProjectActionItemRequest? body;
        try
        {
            body = await JsonSerializer.DeserializeAsync<SaveProjectActionItemRequest>(request.Body, JsonOptions, cancellationToken);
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
            var row = await _service.CreateActionItemAsync(body, person!.PersonId, cancellationToken);
            return await FunctionResponseFactory.SuccessResponseAsync(request, row, HttpStatusCode.Created, cancellationToken);
        }
        catch (InvalidOperationException ex)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidProjectActionItem", ex.Message, cancellationToken);
        }
    }
}

/// <summary>PUT /enterprise-evolution/project-plan/action-items/{projectActionItemId}
/// — updates an existing action item in place.</summary>
public sealed class UpdateProjectActionItemFunction
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    private readonly ProjectPlanningService _service;
    private readonly PersonService _personService;

    public UpdateProjectActionItemFunction(ProjectPlanningService service, PersonService personService)
    {
        _service = service;
        _personService = personService;
    }

    [Function("UpdateProjectActionItem")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "put", Route = "enterprise-evolution/project-plan/action-items/{projectActionItemId:guid}")]
        HttpRequestData request,
        Guid projectActionItemId,
        CancellationToken cancellationToken)
    {
        var (person, errorResponse) = await ActingPersonResolver.ResolveAsync(request, _personService, cancellationToken);
        if (errorResponse is not null) return errorResponse;

        SaveProjectActionItemRequest? body;
        try
        {
            body = await JsonSerializer.DeserializeAsync<SaveProjectActionItemRequest>(request.Body, JsonOptions, cancellationToken);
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
            var row = await _service.UpdateActionItemAsync(projectActionItemId, body, person!.PersonId, cancellationToken);
            return await FunctionResponseFactory.SuccessResponseAsync(request, row, cancellationToken: cancellationToken);
        }
        catch (InvalidOperationException ex)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidProjectActionItem", ex.Message, cancellationToken);
        }
    }
}

/// <summary>DELETE
/// /enterprise-evolution/project-plan/action-items/{projectActionItemId} —
/// soft-deletes an action item.</summary>
public sealed class DeleteProjectActionItemFunction
{
    private readonly ProjectPlanningService _service;
    private readonly PersonService _personService;

    public DeleteProjectActionItemFunction(ProjectPlanningService service, PersonService personService)
    {
        _service = service;
        _personService = personService;
    }

    [Function("DeleteProjectActionItem")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "delete", Route = "enterprise-evolution/project-plan/action-items/{projectActionItemId:guid}")]
        HttpRequestData request,
        Guid projectActionItemId,
        CancellationToken cancellationToken)
    {
        var (person, errorResponse) = await ActingPersonResolver.ResolveAsync(request, _personService, cancellationToken);
        if (errorResponse is not null) return errorResponse;

        try
        {
            await _service.DeleteActionItemAsync(projectActionItemId, person!.PersonId, cancellationToken);
            return request.CreateResponse(HttpStatusCode.NoContent);
        }
        catch (InvalidOperationException ex)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidProjectActionItem", ex.Message, cancellationToken);
        }
    }
}

/// <summary>PUT
/// /enterprise-evolution/project-plan/action-items/{projectActionItemId}/execution
/// — records the real-world evidence of what was done to execute this step
/// (free-text notes). This is what moves StatusCode to Completed.</summary>
public sealed class RecordProjectActionItemExecutionFunction
{
    private readonly ProjectPlanningService _service;
    private readonly PersonService _personService;
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    public RecordProjectActionItemExecutionFunction(ProjectPlanningService service, PersonService personService)
    {
        _service = service;
        _personService = personService;
    }

    [Function("RecordProjectActionItemExecution")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "put", Route = "enterprise-evolution/project-plan/action-items/{projectActionItemId:guid}/execution")]
        HttpRequestData request,
        Guid projectActionItemId,
        CancellationToken cancellationToken)
    {
        var (person, errorResponse) = await ActingPersonResolver.ResolveAsync(request, _personService, cancellationToken);
        if (errorResponse is not null) return errorResponse;

        RecordProjectActionItemExecutionRequest? body;
        try
        {
            body = await JsonSerializer.DeserializeAsync<RecordProjectActionItemExecutionRequest>(request.Body, JsonOptions, cancellationToken);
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
            var row = await _service.RecordActionItemExecutionAsync(projectActionItemId, body, person!.PersonId, cancellationToken);
            return await FunctionResponseFactory.SuccessResponseAsync(request, row, cancellationToken: cancellationToken);
        }
        catch (InvalidOperationException ex)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidProjectActionItem", ex.Message, cancellationToken);
        }
    }
}

/// <summary>PUT
/// /enterprise-evolution/project-plan/action-items/{projectActionItemId}/approval
/// — records who reviewed/authorized the execution evidence already captured on
/// this step. Informational only; does not gate StatusCode.</summary>
public sealed class ApproveProjectActionItemFunction
{
    private readonly ProjectPlanningService _service;
    private readonly PersonService _personService;
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    public ApproveProjectActionItemFunction(ProjectPlanningService service, PersonService personService)
    {
        _service = service;
        _personService = personService;
    }

    [Function("ApproveProjectActionItem")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "put", Route = "enterprise-evolution/project-plan/action-items/{projectActionItemId:guid}/approval")]
        HttpRequestData request,
        Guid projectActionItemId,
        CancellationToken cancellationToken)
    {
        var (person, errorResponse) = await ActingPersonResolver.ResolveAsync(request, _personService, cancellationToken);
        if (errorResponse is not null) return errorResponse;

        ApproveProjectActionItemRequest? body;
        try
        {
            body = await JsonSerializer.DeserializeAsync<ApproveProjectActionItemRequest>(request.Body, JsonOptions, cancellationToken);
        }
        catch (JsonException)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidJson", "The request body contains invalid JSON.", cancellationToken);
        }

        if (body is null || body.ApprovedByPersonId == Guid.Empty)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "BodyRequired", "ApprovedByPersonId is required.", cancellationToken);
        }

        try
        {
            var row = await _service.ApproveActionItemAsync(projectActionItemId, body, person!.PersonId, cancellationToken);
            return await FunctionResponseFactory.SuccessResponseAsync(request, row, cancellationToken: cancellationToken);
        }
        catch (InvalidOperationException ex)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidProjectActionItem", ex.Message, cancellationToken);
        }
    }
}

/// <summary>POST
/// /enterprise-evolution/project-plan/milestones/{projectMilestoneId}/artifacts —
/// adds a new evidence file ("artifact") to the milestone's accumulating
/// evidence list. Can be called from any unlocked step of the milestone — the
/// result is visible/usable from every step and is part of the evidence basis
/// used to create the Capability at the end.</summary>
public sealed class AddProjectMilestoneArtifactFunction
{
    private static readonly string[] AllowedContentTypes =
    {
        "application/pdf",
        "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
        "image/png",
        "image/jpeg",
    };

    private readonly ProjectPlanningService _service;
    private readonly PersonService _personService;
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    public AddProjectMilestoneArtifactFunction(ProjectPlanningService service, PersonService personService)
    {
        _service = service;
        _personService = personService;
    }

    [Function("AddProjectMilestoneArtifact")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "enterprise-evolution/project-plan/milestones/{projectMilestoneId:guid}/artifacts")]
        HttpRequestData request,
        Guid projectMilestoneId,
        CancellationToken cancellationToken)
    {
        var (person, errorResponse) = await ActingPersonResolver.ResolveAsync(request, _personService, cancellationToken);
        if (errorResponse is not null) return errorResponse;

        AddProjectMilestoneArtifactRequest? body;
        try
        {
            body = await JsonSerializer.DeserializeAsync<AddProjectMilestoneArtifactRequest>(request.Body, JsonOptions, cancellationToken);
        }
        catch (JsonException)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidJson", "The request body contains invalid JSON.", cancellationToken);
        }

        if (body is null || string.IsNullOrWhiteSpace(body.FileName) || string.IsNullOrWhiteSpace(body.ContentBase64))
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "BodyRequired", "FileName and ContentBase64 are required.", cancellationToken);
        }

        if (!AllowedContentTypes.Contains(body.ContentType))
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "UnsupportedFileType", "Only PDF, DOCX, PNG and JPEG files are supported.", cancellationToken);
        }

        try
        {
            var row = await _service.AddMilestoneArtifactAsync(projectMilestoneId, body, person!.PersonId, cancellationToken);
            return await FunctionResponseFactory.SuccessResponseAsync(request, row, cancellationToken: cancellationToken);
        }
        catch (InvalidOperationException ex)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidProjectMilestoneArtifact", ex.Message, cancellationToken);
        }
    }
}

/// <summary>DELETE
/// /enterprise-evolution/project-plan/milestones/artifacts/{projectMilestoneArtifactId} —
/// soft-deletes one evidence file (e.g. uploaded by mistake or a duplicate).
/// The blob is left in place; only the row is marked deleted.</summary>
public sealed class DeleteProjectMilestoneArtifactFunction
{
    private readonly ProjectPlanningService _service;
    private readonly PersonService _personService;

    public DeleteProjectMilestoneArtifactFunction(ProjectPlanningService service, PersonService personService)
    {
        _service = service;
        _personService = personService;
    }

    [Function("DeleteProjectMilestoneArtifact")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "delete", Route = "enterprise-evolution/project-plan/milestones/artifacts/{projectMilestoneArtifactId:guid}")]
        HttpRequestData request,
        Guid projectMilestoneArtifactId,
        CancellationToken cancellationToken)
    {
        var (person, errorResponse) = await ActingPersonResolver.ResolveAsync(request, _personService, cancellationToken);
        if (errorResponse is not null) return errorResponse;

        try
        {
            var row = await _service.DeleteMilestoneArtifactAsync(projectMilestoneArtifactId, person!.PersonId, cancellationToken);
            return await FunctionResponseFactory.SuccessResponseAsync(request, row, cancellationToken: cancellationToken);
        }
        catch (InvalidOperationException ex)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidProjectMilestoneArtifact", ex.Message, cancellationToken);
        }
    }
}

/// <summary>GET
/// /enterprise-evolution/project-plan/milestones/artifacts/{projectMilestoneArtifactId}/content —
/// streams one evidence file's bytes back.</summary>
public sealed class GetProjectMilestoneArtifactFunction
{
    private readonly ProjectPlanningService _service;
    private readonly CapabilityMaterialStorageService _materialStorage;

    public GetProjectMilestoneArtifactFunction(ProjectPlanningService service, CapabilityMaterialStorageService materialStorage)
    {
        _service = service;
        _materialStorage = materialStorage;
    }

    [Function("GetProjectMilestoneArtifact")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "enterprise-evolution/project-plan/milestones/artifacts/{projectMilestoneArtifactId:guid}/content")]
        HttpRequestData request,
        Guid projectMilestoneArtifactId,
        CancellationToken cancellationToken)
    {
        var location = await _service.GetMilestoneArtifactLocationAsync(projectMilestoneArtifactId, cancellationToken);
        if (location is null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.NotFound, "ProjectMilestoneArtifactNotFound",
                $"No ProjectMilestoneArtifact found with id {projectMilestoneArtifactId}.", cancellationToken);
        }

        var (tenantId, fileName, contentType, storagePath) = location.Value;

        if (!_materialStorage.IsConfigured)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.ServiceUnavailable, "StorageNotConfigured",
                "CapabilityMaterialStorageService is not configured (missing 'DataLakeStorage' connection string).", cancellationToken);
        }

        try
        {
            await using var blobStream = await _materialStorage.DownloadAsync(tenantId, storagePath, cancellationToken);
            using var memory = new MemoryStream();
            await blobStream.CopyToAsync(memory, cancellationToken);
            var bytes = memory.ToArray();

            var response = request.CreateResponse(HttpStatusCode.OK);
            response.Headers.Add("Content-Type", contentType ?? "application/octet-stream");
            response.Headers.Add("Access-Control-Allow-Origin", "*");
            response.Headers.Add("Content-Disposition", $"inline; filename=\"{fileName ?? "artifact"}\"");
            response.Headers.Add("Content-Length", bytes.Length.ToString());
            await response.Body.WriteAsync(bytes, cancellationToken);
            return response;
        }
        catch (Azure.RequestFailedException ex) when (ex.Status == (int)HttpStatusCode.NotFound)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.NotFound, "ArtifactBlobNotFound",
                $"StoragePath '{storagePath}' has no corresponding blob in Data Lake.", cancellationToken);
        }
    }
    }
}
