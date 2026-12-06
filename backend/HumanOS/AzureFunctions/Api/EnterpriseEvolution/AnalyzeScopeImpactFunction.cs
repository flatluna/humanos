using System.Net;
using HumanOS.Agents.EnterpriseEvolution;
using HumanOS.Contracts.EnterpriseEvolution;
using HumanOS.Data;
using HumanOS.EnterpriseEvolution.ChangeNarrative.Models;
using HumanOS.EnterpriseEvolution.Technology.Models;
using HumanOS.Services;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.EntityFrameworkCore;

namespace HumanOS.AzureFunctions.Api.EnterpriseEvolution;

/// <summary>POST /enterprise-evolution/scope/{changeScopeId}/analyze-impact — the
/// per-scope "Analyze Impact with AI" button next to each saved Scope card. Loads
/// the one Scope row plus its Change Narrative, asks
/// <see cref="ScopeImpactAnalysisAgent"/> for candidate impacts across every
/// Impact Type, and returns them for human review. Never writes anything — the
/// human picks, edits, or discards each candidate, then saves the ones they keep
/// via the normal POST .../impact endpoint.</summary>
public sealed class AnalyzeScopeImpactFunction
{
    private readonly ScopeImpactAnalysisAgent _agent;
    private readonly HumanOsDbContext _dbContext;
    private readonly PersonService _personService;

    public AnalyzeScopeImpactFunction(
        ScopeImpactAnalysisAgent agent,
        HumanOsDbContext dbContext,
        PersonService personService)
    {
        _agent = agent;
        _dbContext = dbContext;
        _personService = personService;
    }

    [Function("AnalyzeScopeImpact")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "enterprise-evolution/scope/{changeScopeId:guid}/analyze-impact")]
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
                "The Scope Impact Analysis agent is not configured (missing Azure OpenAI settings).", cancellationToken);
        }

        var language = request.Query["language"] ?? "es";

        var scope = await _dbContext.Set<ChangeScope>()
            .AsNoTracking()
            .Where(x => x.ChangeScopeId == changeScopeId && !x.IsDeleted)
            .Select(x => new
            {
                x.ScopeStatement,
                ScopeTypeCode = x.ScopeType.Code,
                InclusionTypeCode = x.InclusionType.Code,
                x.NarrativeVersionId,
                x.ReferenceId,
                x.NarrativeVersion.ChangeStatement,
                x.NarrativeVersion.NotChangingStatement,
                x.NarrativeVersion.WhyNow,
                x.NarrativeVersion.ProblemOpportunity,
                InitiativeName = x.NarrativeVersion.Initiative.InitiativeName,
                Summary = x.NarrativeVersion.Initiative.Summary,
                RequestingDepartmentName = x.NarrativeVersion.Initiative.RequestingDepartment != null
                    ? x.NarrativeVersion.Initiative.RequestingDepartment.Name
                    : null,
            })
            .SingleOrDefaultAsync(cancellationToken);

        if (scope is null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.NotFound, "ChangeScopeNotFound", "The requested Scope element was not found.", cancellationToken);
        }

        // For a Technology scope element, resolve the registered modules of the
        // referenced TechnologyApplication so the agent can name a specific
        // module instead of the whole application (never guessed — only what's
        // actually registered in HumanOS). If the scope element itself was
        // already narrowed to one module (encoded as a "[Module: X]" tag in its
        // ScopeStatement — see ScopeBehaviorStep's Applications sub-tab), lock
        // the agent to that single module instead of the application's full list.
        var availableTechnologyModuleNames = new List<string>();
        if (scope.ScopeTypeCode == "TECHNOLOGY")
        {
            var taggedModuleName = ExtractTaggedModuleName(scope.ScopeStatement);
            if (taggedModuleName is not null)
            {
                availableTechnologyModuleNames = [taggedModuleName];
            }
            else if (scope.ReferenceId.HasValue)
            {
                availableTechnologyModuleNames = await _dbContext.Set<TechnologyApplicationModule>()
                    .AsNoTracking()
                    .Where(m => m.TechnologyApplicationId == scope.ReferenceId.Value)
                    .Select(m => m.Name)
                    .ToListAsync(cancellationToken);
            }
        }

        // Cascade: Process/Policy (root) -> Applications -> Departments -> Roles.
        // Each category's impact candidates should build on what the human already
        // confirmed upstream, so we hand the agent the already-accepted impact
        // statements for every "earlier" category relative to this scope element.
        var upstreamImpactTypeCodes = scope.ScopeTypeCode switch
        {
            "TECHNOLOGY" => new[] { "PROCESS", "POLICY" },
            "DEPARTMENT" => new[] { "PROCESS", "POLICY", "TECHNOLOGY", "CAPABILITY" },
            "ROLE" => new[] { "PROCESS", "POLICY", "TECHNOLOGY", "CAPABILITY", "DEPARTMENT" },
            _ => [],
        };

        var acceptedUpstreamImpacts = new List<string>();
        if (upstreamImpactTypeCodes.Length > 0)
        {
            acceptedUpstreamImpacts = await _dbContext.Set<ChangeImpact>()
                .AsNoTracking()
                .Where(x => x.NarrativeVersionId == scope.NarrativeVersionId
                    && !x.IsDeleted
                    && upstreamImpactTypeCodes.Contains(x.ImpactType.Code))
                .Select(x => $"[{x.ImpactType.Code}] {x.ChangeScope.ScopeStatement} — {x.ImpactStatement}")
                .ToListAsync(cancellationToken);
        }

        var result = await _agent.DraftAsync(
            new ScopeImpactAnalysisContext
            {
                InitiativeName = scope.InitiativeName,
                Summary = scope.Summary,
                RequestingDepartmentName = scope.RequestingDepartmentName,
                ChangeStatement = scope.ChangeStatement,
                NotChangingStatement = scope.NotChangingStatement,
                WhyNow = scope.WhyNow,
                ProblemOpportunity = scope.ProblemOpportunity,
                ScopeTypeCode = scope.ScopeTypeCode,
                InclusionTypeCode = scope.InclusionTypeCode,
                ScopeStatement = scope.ScopeStatement,
                AcceptedUpstreamImpacts = acceptedUpstreamImpacts,
                AvailableTechnologyModuleNames = availableTechnologyModuleNames,
                Language = language!,
            },
            cancellationToken);

        var response = new AnalyzeScopeImpactResponse
        {
            ChangeScopeId = changeScopeId,
            Candidates = result.Proposal.Candidates.Select(c => new ScopeImpactCandidate
            {
                ImpactTypeCode = c.ImpactTypeCode,
                ImpactStatement = c.ImpactStatement,
                ConfidenceLevel = c.ConfidenceLevel,
                ReasoningStatement = c.ReasoningStatement,
                ValidationStatus = c.ValidationStatus,
                ValidationQuestion = c.ValidationQuestion,
                SourceNarrativeElement = c.SourceNarrativeElement,
            }).ToList(),
        };

        return await FunctionResponseFactory.SuccessResponseAsync(request, response, cancellationToken: cancellationToken);
    }

    /// <summary>Extracts the module name from a ScopeStatement carrying a
    /// "[Module: X]" tag (the Applications sub-tab encodes the human/agent's
    /// chosen module this way — see ScopeBehaviorStep.tsx). Returns null when
    /// no such tag is present, meaning the scope element is the whole
    /// application rather than one specific module.</summary>
    private static string? ExtractTaggedModuleName(string scopeStatement)
    {
        const string tagPrefix = "[Module: ";
        var start = scopeStatement.IndexOf(tagPrefix, StringComparison.Ordinal);
        if (start < 0) return null;

        var contentStart = start + tagPrefix.Length;
        var end = scopeStatement.IndexOf(']', contentStart);
        if (end < 0) return null;

        var moduleName = scopeStatement[contentStart..end].Trim();
        return moduleName.Length > 0 ? moduleName : null;
    }
}
