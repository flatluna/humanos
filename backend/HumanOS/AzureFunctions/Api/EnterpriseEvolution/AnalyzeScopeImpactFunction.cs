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
                SourceNarrativeElement = c.SourceNarrativeElement,
            }).ToList(),
        };

        return await FunctionResponseFactory.SuccessResponseAsync(request, response, cancellationToken: cancellationToken);
    }
}
