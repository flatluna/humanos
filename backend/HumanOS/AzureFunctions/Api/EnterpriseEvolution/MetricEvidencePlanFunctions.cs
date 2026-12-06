using System.Net;
using System.Text.Json;
using HumanOS.Contracts.EnterpriseEvolution;
using HumanOS.Services;
using HumanOS.Services.EnterpriseEvolution;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;

namespace HumanOS.AzureFunctions.Api.EnterpriseEvolution;

/// <summary>GET /enterprise-evolution/initiatives/{initiativeId}/metric-evidence-plan —
/// lists one cm.MetricEvidencePlan row per non-deleted cm.OutcomeMetric of the current
/// DRAFT narrative version (MVP wizard Step 5, "Measurement &amp; Evidence Plan"). Metrics
/// without a saved plan yet are returned as "Needs setup" placeholders so the UI can
/// render a card for every metric.</summary>
public sealed class GetMetricEvidencePlansFunction
{
    private readonly MetricEvidencePlanService _metricEvidencePlanService;
    private readonly PersonService _personService;

    public GetMetricEvidencePlansFunction(MetricEvidencePlanService metricEvidencePlanService, PersonService personService)
    {
        _metricEvidencePlanService = metricEvidencePlanService;
        _personService = personService;
    }

    [Function("GetMetricEvidencePlans")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "enterprise-evolution/initiatives/{initiativeId:guid}/metric-evidence-plan")]
        HttpRequestData request,
        Guid initiativeId,
        CancellationToken cancellationToken)
    {
        var (_, errorResponse) = await ActingPersonResolver.ResolveAsync(request, _personService, cancellationToken);
        if (errorResponse is not null) return errorResponse;

        var result = await _metricEvidencePlanService.ListByInitiativeAsync(initiativeId, cancellationToken);
        return await FunctionResponseFactory.SuccessResponseAsync(request, result, cancellationToken: cancellationToken);
    }
}

/// <summary>PUT /enterprise-evolution/initiatives/{initiativeId}/metric-evidence-plan/metric/{outcomeMetricId}
/// — creates or updates the single cm.MetricEvidencePlan row for an Outcome Metric.</summary>
public sealed class SaveMetricEvidencePlanFunction
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    private readonly MetricEvidencePlanService _metricEvidencePlanService;
    private readonly PersonService _personService;

    public SaveMetricEvidencePlanFunction(MetricEvidencePlanService metricEvidencePlanService, PersonService personService)
    {
        _metricEvidencePlanService = metricEvidencePlanService;
        _personService = personService;
    }

    [Function("SaveMetricEvidencePlan")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "put", Route = "enterprise-evolution/initiatives/{initiativeId:guid}/metric-evidence-plan/metric/{outcomeMetricId:guid}")]
        HttpRequestData request,
        Guid initiativeId,
        Guid outcomeMetricId,
        CancellationToken cancellationToken)
    {
        var (person, errorResponse) = await ActingPersonResolver.ResolveAsync(request, _personService, cancellationToken);
        if (errorResponse is not null) return errorResponse;

        SaveMetricEvidencePlanRequest? body;
        try
        {
            body = await JsonSerializer.DeserializeAsync<SaveMetricEvidencePlanRequest>(request.Body, JsonOptions, cancellationToken);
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
            var row = await _metricEvidencePlanService.SaveAsync(initiativeId, outcomeMetricId, body, person!.PersonId, cancellationToken);
            return await FunctionResponseFactory.SuccessResponseAsync(request, row, cancellationToken: cancellationToken);
        }
        catch (InvalidOperationException ex)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidMetricEvidencePlan", ex.Message, cancellationToken);
        }
    }
}
