using System.Net;
using HumanOS.Agents.EnterpriseEvolution;
using HumanOS.Contracts.EnterpriseEvolution;
using HumanOS.Data;
using HumanOS.EnterpriseEvolution.ChangeNarrative.Models;
using HumanOS.EnterpriseEvolution.Technology.Models;
using HumanOS.EnterpriseEvolution.Transformation.Models;
using HumanOS.Services;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.EntityFrameworkCore;

namespace HumanOS.AzureFunctions.Api.EnterpriseEvolution;

/// <summary>POST /enterprise-evolution/initiatives/{initiativeId}/analyze-metrics
/// — the "Ask Insights Agent" button in the wizard's Success Metrics step.
/// Loads the initiative's narrative, its already-accepted Target Behaviors,
/// and its already-saved metrics, asks <see cref="SuccessMetricsAnalysisAgent"/>
/// for candidate Business/Adoption metrics, and returns them for human review.
/// Never writes anything — the human picks, edits, or discards each candidate,
/// then saves the ones they keep via the normal POST .../metrics endpoint.</summary>
public sealed class AnalyzeSuccessMetricsFunction
{
    private readonly SuccessMetricsAnalysisAgent _agent;
    private readonly HumanOsDbContext _dbContext;
    private readonly PersonService _personService;

    public AnalyzeSuccessMetricsFunction(
        SuccessMetricsAnalysisAgent agent,
        HumanOsDbContext dbContext,
        PersonService personService)
    {
        _agent = agent;
        _dbContext = dbContext;
        _personService = personService;
    }

    [Function("AnalyzeSuccessMetrics")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "enterprise-evolution/initiatives/{initiativeId:guid}/analyze-metrics")]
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
                "The Insights Agent is not configured (missing Azure OpenAI settings).", cancellationToken);
        }

        var language = request.Query["language"] ?? "es";
        Guid? targetChangeScopeId = Guid.TryParse(request.Query["changeScopeId"], out var parsedScopeId)
            ? parsedScopeId
            : null;
        if (targetChangeScopeId is null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "LinkedChangeRequired",
                "Select a Linked change before asking the Insights Agent.", cancellationToken);
        }

        var initiative = await _dbContext.Set<TransformationInitiative>()
            .AsNoTracking()
            .Where(x => x.InitiativeId == initiativeId && !x.IsDeleted)
            .Select(x => new { x.InitiativeName, x.Summary, x.CurrentDraftNarrativeVersionId, x.CurrentApprovedNarrativeVersionId, x.TenantId })
            .SingleOrDefaultAsync(cancellationToken);

        // Once a decision is recorded (Approve/Conditionally Approve/Reject), the
        // wizard clears CurrentDraftNarrativeVersionId and points
        // CurrentApprovedNarrativeVersionId at the decided version instead — fall
        // back to it so the Insights Agent keeps working after Review & Decision,
        // mirroring SuggestProjectPlanFunction/SuggestInitiativeCapabilitiesFunction.
        var effectiveNarrativeVersionId = initiative?.CurrentDraftNarrativeVersionId ?? initiative?.CurrentApprovedNarrativeVersionId;

        var narrativeDetail = effectiveNarrativeVersionId is null
            ? null
            : await _dbContext.Set<ChangeNarrativeVersion>()
                .AsNoTracking()
                .Where(x => x.ChangeNarrativeVersionId == effectiveNarrativeVersionId && !x.IsDeleted)
                .Select(x => new { x.ChangeStatement, x.NotChangingStatement, x.WhyNow, x.ProblemOpportunity })
                .SingleOrDefaultAsync(cancellationToken);

        if (initiative is null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.NotFound, "InitiativeNotFound", "The requested initiative was not found.", cancellationToken);
        }

        if (effectiveNarrativeVersionId is null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "NarrativeRequired", "Save the Narrative step before asking the Insights Agent.", cancellationToken);
        }

        var narrativeVersionId = effectiveNarrativeVersionId.Value;

        var targetBehaviors = await _dbContext.Set<TargetBehavior>()
            .AsNoTracking()
            .Where(x => x.NarrativeVersionId == narrativeVersionId && !x.IsDeleted)
            .OrderBy(x => x.CreatedAtUtc)
            .Select(x => new SuccessMetricsTargetBehavior
            {
                ActorRoleId = x.ActorRoleId,
                ActorRoleName = x.ActorRole != null ? x.ActorRole.Title : string.Empty,
                BehaviorStatement = x.BehaviorStatement,
            })
            .ToListAsync(cancellationToken);

        var existingMetrics = await _dbContext.Set<OutcomeMetric>()
            .AsNoTracking()
            .Where(x => x.NarrativeVersionId == narrativeVersionId && !x.IsDeleted)
            .OrderBy(x => x.CreatedAtUtc)
            .Select(x => new SuccessMetricsExistingMetric
            {
                CategoryCode = x.CategoryCode,
                MetricName = x.MetricName,
            })
            .ToListAsync(cancellationToken);

        ChangeScope? targetChangeScope = null;
        List<SuccessMetricsImpact> impacts;
        if (targetChangeScopeId is Guid scopeId)
        {
            targetChangeScope = await _dbContext.Set<ChangeScope>()
                .AsNoTracking()
                .Include(x => x.ScopeType)
                .SingleOrDefaultAsync(
                    x => x.ChangeScopeId == scopeId &&
                         x.NarrativeVersionId == narrativeVersionId &&
                         !x.IsDeleted,
                    cancellationToken);

            if (targetChangeScope is null)
            {
                return await FunctionResponseFactory.ErrorResponseAsync(
                    request, HttpStatusCode.NotFound, "ChangeScopeNotFound",
                    "The selected change does not belong to this initiative.", cancellationToken);
            }

            impacts =
            [
                new SuccessMetricsImpact
                {
                    ChangeImpactId = targetChangeScope.ChangeScopeId,
                    ImpactStatement = targetChangeScope.ScopeStatement,
                },
            ];

            // Target Behaviors are role-specific Adoption statements, not
            // generic initiative context. Showing a Role's behaviors to the
            // agent while it is forced to tag every candidate with THIS
            // scope element's id (TARGETED ANALYSIS MODE, below) produced a
            // real bug: metrics whose text was clearly about a different
            // Role (e.g. "Sales Executive Day 30 checkpoint...") but were
            // saved/labeled under an unrelated scope element (e.g. "System /
            // tool — SAP S/4HANA") because that was the one being targeted.
            // Keep only the behaviors that genuinely belong to the targeted
            // Role (ReferenceId == JobRoleId for ROLE scope rows); drop them
            // entirely for every other scope type so the agent has nothing
            // off-topic to draw on.
            targetBehaviors = targetChangeScope.ScopeType.Code == "ROLE" && targetChangeScope.ReferenceId is Guid roleId
                ? targetBehaviors.Where(b => b.ActorRoleId == roleId).ToList()
                : [];
        }
        else
        {
            impacts = await _dbContext.Set<ChangeImpact>()
                .AsNoTracking()
                .Where(x => x.NarrativeVersionId == narrativeVersionId && !x.IsDeleted)
                .OrderBy(x => x.CreatedAtUtc)
                .Select(x => new SuccessMetricsImpact { ChangeImpactId = x.ChangeImpactId, ImpactStatement = x.ImpactStatement })
                .ToListAsync(cancellationToken);
        }

        var registeredDataSources = await _dbContext.Set<TechnologyApplication>()
            .AsNoTracking()
            .Where(x => x.TenantId == initiative.TenantId)
            .OrderBy(x => x.Name)
            .Select(x => x.Name)
            .ToListAsync(cancellationToken);

        var result = await _agent.DraftAsync(
            new SuccessMetricsAnalysisContext
            {
                InitiativeName = initiative.InitiativeName,
                Summary = initiative.Summary,
                ChangeStatement = narrativeDetail?.ChangeStatement,
                NotChangingStatement = narrativeDetail?.NotChangingStatement,
                WhyNow = narrativeDetail?.WhyNow,
                ProblemOpportunity = narrativeDetail?.ProblemOpportunity,
                TargetChangeScopeId = targetChangeScope?.ChangeScopeId,
                TargetChangeScopeLabel = targetChangeScope is null
                    ? null
                    : targetChangeScope.ScopeStatement,
                Impacts = impacts,
                TargetBehaviors = targetBehaviors,
                ExistingMetrics = existingMetrics,
                RegisteredDataSources = registeredDataSources,
                Language = language!,
            },
            cancellationToken);

        var response = new AnalyzeSuccessMetricsResponse
        {
            InitiativeId = initiativeId,
            Candidates = result.Proposal.Candidates.Select(c => new OutcomeMetricCandidate
            {
                CategoryCode = c.CategoryCode,
                OutcomeStatement = c.OutcomeStatement,
                MetricName = c.MetricName,
                Formula = c.Formula,
                UnitOfMeasure = c.UnitOfMeasure,
                DirectionCode = c.DirectionCode,
                FrequencyCode = c.FrequencyCode,
                MeasurementTiming = c.MeasurementTiming,
                PopulationDescription = c.PopulationDescription,
                SuggestedDataSource = c.SuggestedDataSource,
                AdoptionDimensionCode = c.AdoptionDimensionCode,
                IsGuardrail = c.IsGuardrail,
                ReasoningStatement = c.ReasoningStatement,
                SourceChangeImpactId = c.SourceChangeImpactId,
            }).ToList(),
        };

        return await FunctionResponseFactory.SuccessResponseAsync(request, response, cancellationToken: cancellationToken);
    }
}
