using System.Net;
using System.Text.Json;
using HumanOS.Contracts.EnterpriseEvolution;
using HumanOS.Services;
using HumanOS.Services.EnterpriseEvolution;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;

namespace HumanOS.AzureFunctions.Api.EnterpriseEvolution;

public sealed class GetCapabilityBuildingWorkspaceFunction
{
    private readonly CapabilityBuildingService _service;
    private readonly PersonService _personService;

    public GetCapabilityBuildingWorkspaceFunction(CapabilityBuildingService service, PersonService personService)
    {
        _service = service;
        _personService = personService;
    }

    [Function("GetCapabilityBuildingWorkspace")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "enterprise-evolution/initiatives/{initiativeId:guid}/capability-building")]
        HttpRequestData request,
        Guid initiativeId,
        CancellationToken cancellationToken)
    {
        var (_, errorResponse) = await ActingPersonResolver.ResolveAsync(request, _personService, cancellationToken);
        if (errorResponse is not null) return errorResponse;

        try
        {
            var response = await _service.GetWorkspaceAsync(initiativeId, cancellationToken);
            return await FunctionResponseFactory.SuccessResponseAsync(request, response, cancellationToken: cancellationToken);
        }
        catch (InvalidOperationException ex)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidCapabilityWorkspace", ex.Message, cancellationToken);
        }
    }
}

public sealed class CreateInitiativeCapabilityFunction
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };
    private readonly CapabilityBuildingService _service;
    private readonly PersonService _personService;

    public CreateInitiativeCapabilityFunction(CapabilityBuildingService service, PersonService personService)
    {
        _service = service;
        _personService = personService;
    }

    [Function("CreateInitiativeCapability")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "enterprise-evolution/initiatives/{initiativeId:guid}/capabilities")]
        HttpRequestData request,
        Guid initiativeId,
        CancellationToken cancellationToken)
    {
        var (person, errorResponse) = await ActingPersonResolver.ResolveAsync(request, _personService, cancellationToken);
        if (errorResponse is not null) return errorResponse;
        var body = await ReadBodyAsync(request, cancellationToken);
        if (body.Error is not null) return body.Error;

        try
        {
            var response = await _service.CreateAsync(initiativeId, body.Value!, person!.PersonId, cancellationToken);
            return await FunctionResponseFactory.SuccessResponseAsync(request, response, HttpStatusCode.Created, cancellationToken);
        }
        catch (InvalidOperationException ex)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidCapability", ex.Message, cancellationToken);
        }
    }

    internal static async Task<(SaveInitiativeCapabilityRequest? Value, HttpResponseData? Error)> ReadBodyAsync(
        HttpRequestData request,
        CancellationToken cancellationToken)
    {
        try
        {
            var value = await JsonSerializer.DeserializeAsync<SaveInitiativeCapabilityRequest>(
                request.Body, JsonOptions, cancellationToken);
            if (value is not null) return (value, null);
        }
        catch (JsonException)
        {
            // Handled by the common BadRequest response below.
        }

        return (null, await FunctionResponseFactory.ErrorResponseAsync(
            request, HttpStatusCode.BadRequest, "InvalidJson", "A valid request body is required.", cancellationToken));
    }
}

public sealed class UpdateInitiativeCapabilityFunction
{
    private readonly CapabilityBuildingService _service;
    private readonly PersonService _personService;

    public UpdateInitiativeCapabilityFunction(CapabilityBuildingService service, PersonService personService)
    {
        _service = service;
        _personService = personService;
    }

    [Function("UpdateInitiativeCapability")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "put", Route = "enterprise-evolution/capabilities/{capabilityId:guid}")]
        HttpRequestData request,
        Guid capabilityId,
        CancellationToken cancellationToken)
    {
        var (person, errorResponse) = await ActingPersonResolver.ResolveAsync(request, _personService, cancellationToken);
        if (errorResponse is not null) return errorResponse;
        var body = await CreateInitiativeCapabilityFunction.ReadBodyAsync(request, cancellationToken);
        if (body.Error is not null) return body.Error;

        try
        {
            var response = await _service.UpdateAsync(capabilityId, body.Value!, person!.PersonId, cancellationToken);
            return await FunctionResponseFactory.SuccessResponseAsync(request, response, cancellationToken: cancellationToken);
        }
        catch (InvalidOperationException ex)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidCapability", ex.Message, cancellationToken);
        }
    }
}

public sealed class ArchiveInitiativeCapabilityFunction
{
    private readonly CapabilityBuildingService _service;
    private readonly PersonService _personService;

    public ArchiveInitiativeCapabilityFunction(CapabilityBuildingService service, PersonService personService)
    {
        _service = service;
        _personService = personService;
    }

    [Function("ArchiveInitiativeCapability")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "enterprise-evolution/capabilities/{capabilityId:guid}/archive")]
        HttpRequestData request,
        Guid capabilityId,
        CancellationToken cancellationToken)
    {
        var (person, errorResponse) = await ActingPersonResolver.ResolveAsync(request, _personService, cancellationToken);
        if (errorResponse is not null) return errorResponse;
        try
        {
            var response = await _service.ArchiveAsync(capabilityId, person!.PersonId, cancellationToken);
            return await FunctionResponseFactory.SuccessResponseAsync(request, response, cancellationToken: cancellationToken);
        }
        catch (InvalidOperationException ex)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidCapabilityArchive", ex.Message, cancellationToken);
        }
    }
}

public sealed class RestoreInitiativeCapabilityFunction
{
    private readonly CapabilityBuildingService _service;
    private readonly PersonService _personService;

    public RestoreInitiativeCapabilityFunction(CapabilityBuildingService service, PersonService personService)
    {
        _service = service;
        _personService = personService;
    }

    [Function("RestoreInitiativeCapability")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "enterprise-evolution/capabilities/{capabilityId:guid}/restore")]
        HttpRequestData request,
        Guid capabilityId,
        CancellationToken cancellationToken)
    {
        var (person, errorResponse) = await ActingPersonResolver.ResolveAsync(request, _personService, cancellationToken);
        if (errorResponse is not null) return errorResponse;
        try
        {
            var response = await _service.RestoreAsync(capabilityId, person!.PersonId, cancellationToken);
            return await FunctionResponseFactory.SuccessResponseAsync(request, response, cancellationToken: cancellationToken);
        }
        catch (InvalidOperationException ex)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidCapabilityRestore", ex.Message, cancellationToken);
        }
    }
}
