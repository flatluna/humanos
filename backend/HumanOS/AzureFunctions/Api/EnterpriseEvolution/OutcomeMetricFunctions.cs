using System.Net;
using System.Text.Json;
using HumanOS.Contracts.EnterpriseEvolution;
using HumanOS.Services;
using HumanOS.Services.EnterpriseEvolution;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;

namespace HumanOS.AzureFunctions.Api.EnterpriseEvolution;

/// <summary>GET /enterprise-evolution/initiatives/{initiativeId}/metrics — lists the
/// cm.OutcomeMetric rows of the current DRAFT narrative version (MVP wizard Step 4,
/// "Success Metrics").</summary>
public sealed class GetOutcomeMetricsFunction
{
    private readonly OutcomeMetricService _metricService;
    private readonly PersonService _personService;

    public GetOutcomeMetricsFunction(OutcomeMetricService metricService, PersonService personService)
    {
        _metricService = metricService;
        _personService = personService;
    }

    [Function("GetOutcomeMetrics")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "enterprise-evolution/initiatives/{initiativeId:guid}/metrics")]
        HttpRequestData request,
        Guid initiativeId,
        CancellationToken cancellationToken)
    {
        var (_, errorResponse) = await ActingPersonResolver.ResolveAsync(request, _personService, cancellationToken);
        if (errorResponse is not null) return errorResponse;

        var rows = await _metricService.ListByInitiativeAsync(initiativeId, cancellationToken);
        return await FunctionResponseFactory.SuccessResponseAsync(request, rows, cancellationToken: cancellationToken);
    }
}

/// <summary>POST /enterprise-evolution/initiatives/{initiativeId}/metrics — creates a
/// new cm.OutcomeMetric row on the current DRAFT narrative version.</summary>
public sealed class CreateOutcomeMetricFunction
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    private readonly OutcomeMetricService _metricService;
    private readonly PersonService _personService;

    public CreateOutcomeMetricFunction(OutcomeMetricService metricService, PersonService personService)
    {
        _metricService = metricService;
        _personService = personService;
    }

    [Function("CreateOutcomeMetric")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "enterprise-evolution/initiatives/{initiativeId:guid}/metrics")]
        HttpRequestData request,
        Guid initiativeId,
        CancellationToken cancellationToken)
    {
        var (person, errorResponse) = await ActingPersonResolver.ResolveAsync(request, _personService, cancellationToken);
        if (errorResponse is not null) return errorResponse;

        SaveOutcomeMetricRequest? body;
        try
        {
            body = await JsonSerializer.DeserializeAsync<SaveOutcomeMetricRequest>(request.Body, JsonOptions, cancellationToken);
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
            var row = await _metricService.CreateAsync(initiativeId, body, person!.PersonId, cancellationToken);
            return await FunctionResponseFactory.SuccessResponseAsync(request, row, HttpStatusCode.Created, cancellationToken);
        }
        catch (InvalidOperationException ex)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidOutcomeMetric", ex.Message, cancellationToken);
        }
    }
}

/// <summary>PUT /enterprise-evolution/metrics/{outcomeMetricId} — updates an existing
/// cm.OutcomeMetric row (used by the "Edit" action on an already-saved metric row).</summary>
public sealed class UpdateOutcomeMetricFunction
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    private readonly OutcomeMetricService _metricService;
    private readonly PersonService _personService;

    public UpdateOutcomeMetricFunction(OutcomeMetricService metricService, PersonService personService)
    {
        _metricService = metricService;
        _personService = personService;
    }

    [Function("UpdateOutcomeMetric")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "put", Route = "enterprise-evolution/metrics/{outcomeMetricId:guid}")]
        HttpRequestData request,
        Guid outcomeMetricId,
        CancellationToken cancellationToken)
    {
        var (person, errorResponse) = await ActingPersonResolver.ResolveAsync(request, _personService, cancellationToken);
        if (errorResponse is not null) return errorResponse;

        SaveOutcomeMetricRequest? body;
        try
        {
            body = await JsonSerializer.DeserializeAsync<SaveOutcomeMetricRequest>(request.Body, JsonOptions, cancellationToken);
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
            var row = await _metricService.UpdateAsync(outcomeMetricId, body, person!.PersonId, cancellationToken);
            return await FunctionResponseFactory.SuccessResponseAsync(request, row, cancellationToken: cancellationToken);
        }
        catch (InvalidOperationException ex)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidOutcomeMetric", ex.Message, cancellationToken);
        }
    }
}

/// <summary>DELETE /enterprise-evolution/metrics/{outcomeMetricId} — soft-deletes a
/// cm.OutcomeMetric row.</summary>
public sealed class DeleteOutcomeMetricFunction
{
    private readonly OutcomeMetricService _metricService;
    private readonly PersonService _personService;

    public DeleteOutcomeMetricFunction(OutcomeMetricService metricService, PersonService personService)
    {
        _metricService = metricService;
        _personService = personService;
    }

    [Function("DeleteOutcomeMetric")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "delete", Route = "enterprise-evolution/metrics/{outcomeMetricId:guid}")]
        HttpRequestData request,
        Guid outcomeMetricId,
        CancellationToken cancellationToken)
    {
        var (person, errorResponse) = await ActingPersonResolver.ResolveAsync(request, _personService, cancellationToken);
        if (errorResponse is not null) return errorResponse;

        try
        {
            await _metricService.DeleteAsync(outcomeMetricId, person!.PersonId, cancellationToken);
            return request.CreateResponse(HttpStatusCode.NoContent);
        }
        catch (InvalidOperationException ex)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidOutcomeMetric", ex.Message, cancellationToken);
        }
    }
}
