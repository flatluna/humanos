using System.Net;
using HumanOS.Agents.EnterpriseEvolution;
using HumanOS.Contracts.EnterpriseEvolution;
using HumanOS.Data;
using HumanOS.EnterpriseEvolution.Transformation.Models;
using HumanOS.Services;
using HumanOS.Services.EnterpriseEvolution;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.EntityFrameworkCore;

namespace HumanOS.AzureFunctions.Api.EnterpriseEvolution;

/// <summary>POST /enterprise-evolution/initiatives/{initiativeId}/analyze-metric-evidence-plan
/// — the "Ask Assessment &amp; Evidence Agent" button in the wizard's Step 5. Loads every
/// already-saved OutcomeMetric (via <see cref="MetricEvidencePlanService"/>, same rows the
/// Step 5 cards already show) and asks <see cref="MeasurementEvidencePlanAnalysisAgent"/> to
/// suggest a collection method, expected evidence, and readiness per metric. Never writes
/// anything — the human reviews each suggestion and explicitly saves the ones they keep via
/// the normal PUT .../metric-evidence-plan/metric/{outcomeMetricId} endpoint.</summary>
public sealed class AnalyzeMetricEvidencePlanFunction
{
    private readonly MeasurementEvidencePlanAnalysisAgent _agent;
    private readonly MetricEvidencePlanService _metricEvidencePlanService;
    private readonly HumanOsDbContext _dbContext;
    private readonly PersonService _personService;

    public AnalyzeMetricEvidencePlanFunction(
        MeasurementEvidencePlanAnalysisAgent agent,
        MetricEvidencePlanService metricEvidencePlanService,
        HumanOsDbContext dbContext,
        PersonService personService)
    {
        _agent = agent;
        _metricEvidencePlanService = metricEvidencePlanService;
        _dbContext = dbContext;
        _personService = personService;
    }

    [Function("AnalyzeMetricEvidencePlan")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "enterprise-evolution/initiatives/{initiativeId:guid}/analyze-metric-evidence-plan")]
        HttpRequestData request,
        Guid initiativeId,
        CancellationToken cancellationToken)
    {
        var (_, errorResponse) = await ActingPersonResolver.ResolveAsync(request, _personService, cancellationToken);
        if (errorResponse is not null) return errorResponse;

        if (!_agent.IsConfigured)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.ServiceUnavailable, "AgentNotConfigured",
                "The Assessment & Evidence Agent is not configured (missing Azure OpenAI settings).", cancellationToken);
        }

        var language = request.Query["language"] ?? "es";

        var initiative = await _dbContext.Set<TransformationInitiative>()
            .AsNoTracking()
            .Where(x => x.InitiativeId == initiativeId && !x.IsDeleted)
            .Select(x => new { x.InitiativeName, x.Summary })
            .SingleOrDefaultAsync(cancellationToken);

        if (initiative is null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.NotFound, "InitiativeNotFound", "The requested initiative was not found.", cancellationToken);
        }

        var planList = await _metricEvidencePlanService.ListByInitiativeAsync(initiativeId, cancellationToken);

        if (planList.Rows.Count == 0)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "MetricsRequired", "Save at least one Success Metric before asking the Assessment & Evidence Agent.", cancellationToken);
        }

        var metrics = planList.Rows.Select(row =>
        {
            var hasSource = !string.IsNullOrWhiteSpace(row.SourceSystemName) || !string.IsNullOrWhiteSpace(row.SourceRecordKey);
            var sourceParts = new List<string>();
            if (!string.IsNullOrWhiteSpace(row.SourceSystemName)) sourceParts.Add(row.SourceSystemName);
            if (!string.IsNullOrWhiteSpace(row.SourceRecordKey)) sourceParts.Add(row.SourceRecordKey);

            return new MeasurementEvidencePlanMetricContext
            {
                OutcomeMetricId = row.OutcomeMetricId.ToString(),
                CategoryCode = row.CategoryCode,
                IsGuardrail = row.IsGuardrail,
                MetricName = row.MetricName,
                OutcomeStatement = row.OutcomeName,
                TargetDescription = row.TargetNumericValue is not null
                    ? $"{row.TargetNumericValue} {row.UnitOfMeasure}"
                    : row.TargetTextValue,
                MeasurementTiming = row.MeasurementTiming,
                PopulationDescription = row.PopulationDescription,
                VerificationSource = sourceParts.Count > 0 ? string.Join(" | ", sourceParts) : null,
                HasVerificationSource = hasSource,
                HasOwner = row.MetricOwnerPersonId.HasValue,
            };
        }).ToList();

        var result = await _agent.DraftAsync(
            new MeasurementEvidencePlanAnalysisContext
            {
                InitiativeName = initiative.InitiativeName,
                Summary = initiative.Summary,
                Metrics = metrics,
                Language = language!,
            },
            cancellationToken);

        var response = new AnalyzeMetricEvidencePlanResponse
        {
            InitiativeId = initiativeId,
            Candidates = result.Proposal.Candidates
                .Where(c => Guid.TryParse(c.OutcomeMetricId, out _))
                .Select(c => new MetricEvidencePlanCandidate
                {
                    OutcomeMetricId = Guid.Parse(c.OutcomeMetricId),
                    CollectionMethodCode = c.CollectionMethodCode,
                    CollectionMethodNotes = c.CollectionMethodNotes,
                    ExpectedEvidence = c.ExpectedEvidence,
                    ReadinessStatusCode = c.ReadinessStatusCode,
                    ReadinessNotes = c.ReadinessNotes,
                    ReasoningStatement = c.ReasoningStatement,
                }).ToList(),
        };

        return await FunctionResponseFactory.SuccessResponseAsync(request, response, cancellationToken: cancellationToken);
    }
}
