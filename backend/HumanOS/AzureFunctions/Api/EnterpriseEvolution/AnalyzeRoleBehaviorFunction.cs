using System.Net;
using HumanOS.Agents.EnterpriseEvolution;
using HumanOS.Contracts.EnterpriseEvolution;
using HumanOS.Data;
using HumanOS.EnterpriseEvolution.ChangeNarrative.Models;
using HumanOS.Services;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.EntityFrameworkCore;

namespace HumanOS.AzureFunctions.Api.EnterpriseEvolution;

/// <summary>POST /enterprise-evolution/scope/{changeScopeId}/analyze-behavior —
/// the "Ask Behavior Agent" button next to a saved Role scope card in the
/// Target Behaviors tab. Loads the one Role scope element plus its own
/// already-accepted Impacts, asks <see cref="RoleBehaviorAnalysisAgent"/> for
/// candidate Target Behaviors, and returns them for human review. Never writes
/// anything — the human picks, edits, or discards each candidate, then saves
/// the ones they keep via the normal POST .../behavior endpoint.</summary>
public sealed class AnalyzeRoleBehaviorFunction
{
    private readonly RoleBehaviorAnalysisAgent _agent;
    private readonly HumanOsDbContext _dbContext;
    private readonly PersonService _personService;

    public AnalyzeRoleBehaviorFunction(
        RoleBehaviorAnalysisAgent agent,
        HumanOsDbContext dbContext,
        PersonService personService)
    {
        _agent = agent;
        _dbContext = dbContext;
        _personService = personService;
    }

    [Function("AnalyzeRoleBehavior")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "enterprise-evolution/scope/{changeScopeId:guid}/analyze-behavior")]
        HttpRequestData request,
        Guid changeScopeId,
        CancellationToken cancellationToken)
    {
        var (_, errorResponse) = await ActingPersonResolver.ResolveAsync(request, _personService, cancellationToken);
        if (errorResponse is not null) return errorResponse;

        if (!_agent.IsConfigured)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.ServiceUnavailable, "AgentNotConfigured",
                "The Role Behavior Analysis agent is not configured (missing Azure OpenAI settings).", cancellationToken);
        }

        var language = request.Query["language"] ?? "es";

        var scope = await _dbContext.Set<ChangeScope>()
            .AsNoTracking()
            .Where(x => x.ChangeScopeId == changeScopeId && !x.IsDeleted)
            .Select(x => new
            {
                x.ScopeStatement,
                ScopeTypeCode = x.ScopeType.Code,
                x.NarrativeVersionId,
                InitiativeName = x.NarrativeVersion.Initiative.InitiativeName,
                Summary = x.NarrativeVersion.Initiative.Summary,
            })
            .SingleOrDefaultAsync(cancellationToken);

        if (scope is null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.NotFound, "ChangeScopeNotFound", "The requested Scope element was not found.", cancellationToken);
        }

        if (scope.ScopeTypeCode != "ROLE")
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "NotARoleScope", "Target Behaviors can only be analyzed for a Role scope element.", cancellationToken);
        }

        var acceptedImpacts = await _dbContext.Set<ChangeImpact>()
            .AsNoTracking()
            .Where(x => x.ChangeScopeId == changeScopeId && !x.IsDeleted)
            .OrderBy(x => x.CreatedAtUtc)
            .Select(x => new { x.ChangeImpactId, x.ImpactStatement })
            .ToListAsync(cancellationToken);

        var keyedImpacts = acceptedImpacts
            .Select((x, i) => new RoleBehaviorAcceptedImpact { Key = $"I{i + 1}", ImpactStatement = x.ImpactStatement })
            .ToList();

        var result = await _agent.DraftAsync(
            new RoleBehaviorAnalysisContext
            {
                InitiativeName = scope.InitiativeName,
                Summary = scope.Summary,
                RoleScopeStatement = scope.ScopeStatement,
                AcceptedImpacts = keyedImpacts,
                Language = language!,
            },
            cancellationToken);

        var impactsByKey = acceptedImpacts
            .Select((x, i) => (Key: $"I{i + 1}", x.ChangeImpactId, x.ImpactStatement))
            .ToDictionary(x => x.Key, x => (x.ChangeImpactId, x.ImpactStatement), StringComparer.OrdinalIgnoreCase);

        var response = new AnalyzeRoleBehaviorResponse
        {
            ChangeScopeId = changeScopeId,
            Candidates = result.Proposal.Candidates.Select(c =>
            {
                Guid? relatedImpactId = null;
                string? relatedImpactStatement = null;
                if (!string.IsNullOrWhiteSpace(c.RelatedImpactKey) && impactsByKey.TryGetValue(c.RelatedImpactKey, out var match))
                {
                    relatedImpactId = match.ChangeImpactId;
                    relatedImpactStatement = match.ImpactStatement;
                }

                return new TargetBehaviorCandidate
                {
                    BehaviorStatement = c.BehaviorStatement,
                    RelatedImpactId = relatedImpactId,
                    RelatedImpactStatement = relatedImpactStatement,
                    ReasoningStatement = c.ReasoningStatement,
                };
            }).ToList(),
        };

        return await FunctionResponseFactory.SuccessResponseAsync(request, response, cancellationToken: cancellationToken);
    }
}
