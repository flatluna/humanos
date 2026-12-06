using System.Net;
using HumanOS.Agents.EnterpriseEvolution;
using HumanOS.Contracts.EnterpriseEvolution;
using HumanOS.Data;
using HumanOS.EnterpriseEvolution.ChangeNarrative.Models;
using HumanOS.EnterpriseEvolution.Culture.Models;
using HumanOS.EnterpriseEvolution.Transformation.Models;
using HumanOS.Services;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.EntityFrameworkCore;

namespace HumanOS.AzureFunctions.Api.EnterpriseEvolution;

/// <summary>POST /enterprise-evolution/initiatives/{initiativeId}/culture-context/suggestions
/// — the "Ask Culture Agent" action on Step 2 (Culture). Loads the initiative's Change
/// Narrative plus the Approved Culture Principles not yet linked to it, asks
/// <see cref="CultureAgent"/> for at most 3 candidate principles, and returns them for
/// human review. Never writes anything — the human accepts ("Add to change"), edits, or
/// discards ("Not relevant") each suggestion via the normal POST .../culture-context
/// endpoint.</summary>
public sealed class SuggestChangeCultureContextsFunction
{
    private readonly CultureAgent _agent;
    private readonly HumanOsDbContext _dbContext;
    private readonly PersonService _personService;

    public SuggestChangeCultureContextsFunction(
        CultureAgent agent,
        HumanOsDbContext dbContext,
        PersonService personService)
    {
        _agent = agent;
        _dbContext = dbContext;
        _personService = personService;
    }

    [Function("SuggestChangeCultureContexts")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "enterprise-evolution/initiatives/{initiativeId:guid}/culture-context/suggestions")]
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
                "The Culture agent is not configured (missing Azure OpenAI settings).", cancellationToken);
        }

        var language = request.Query["language"] ?? "es";

        var initiative = await _dbContext.Set<TransformationInitiative>()
            .AsNoTracking()
            .Where(x => x.InitiativeId == initiativeId && !x.IsDeleted)
            .Select(x => new
            {
                x.InitiativeName,
                x.Summary,
                x.TenantId,
                x.CurrentDraftNarrativeVersionId,
            })
            .SingleOrDefaultAsync(cancellationToken);

        if (initiative is null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.NotFound, "InitiativeNotFound", "The requested initiative was not found.", cancellationToken);
        }

        if (initiative.CurrentDraftNarrativeVersionId is null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "NarrativeNotSaved",
                "Save the Change Narrative step before asking the Culture Agent.", cancellationToken);
        }

        var narrativeVersionId = initiative.CurrentDraftNarrativeVersionId.Value;

        var narrative = await _dbContext.Set<ChangeNarrativeVersion>()
            .AsNoTracking()
            .Where(x => x.ChangeNarrativeVersionId == narrativeVersionId)
            .Select(x => new
            {
                x.ChangeStatement,
                x.NotChangingStatement,
                x.WhyNow,
                x.ProblemOpportunity,
            })
            .SingleOrDefaultAsync(cancellationToken);

        var alreadyLinkedPrincipleIds = await _dbContext.Set<ChangeCultureContext>()
            .AsNoTracking()
            .Where(x => x.NarrativeVersionId == narrativeVersionId && !x.IsDeleted)
            .Select(x => x.CulturePrincipleId)
            .ToListAsync(cancellationToken);

        var availablePrinciples = await _dbContext.Set<CulturePrinciple>()
            .AsNoTracking()
            .Where(x => x.Status == "Approved"
                && (x.TenantId == null || x.TenantId == initiative.TenantId)
                && !alreadyLinkedPrincipleIds.Contains(x.CulturePrincipleId))
            .Select(x => new CultureAgentPrincipleOption
            {
                CulturePrincipleId = x.CulturePrincipleId,
                PrincipleCode = x.PrincipleCode,
                NameEn = x.NameEn,
                NameEs = x.NameEs,
                DescriptionEn = x.DescriptionEn,
            })
            .ToListAsync(cancellationToken);

        var result = await _agent.SuggestAsync(
            new CultureAgentContext
            {
                InitiativeName = initiative.InitiativeName,
                Summary = initiative.Summary,
                ChangeStatement = narrative?.ChangeStatement,
                NotChangingStatement = narrative?.NotChangingStatement,
                WhyNow = narrative?.WhyNow,
                ProblemOpportunity = narrative?.ProblemOpportunity,
                AvailablePrinciples = availablePrinciples,
                Language = language!,
            },
            cancellationToken);

        var principlesById = availablePrinciples.ToDictionary(p => p.CulturePrincipleId);

        var response = new CultureAgentSuggestionsResponse
        {
            Suggestions = result.Proposal.Suggestions
                .Where(s => principlesById.ContainsKey(s.CulturePrincipleId))
                .Select(s =>
                {
                    var principle = principlesById[s.CulturePrincipleId];
                    return new CultureAgentSuggestionResponse
                    {
                        CulturePrincipleId = s.CulturePrincipleId,
                        PrincipleCode = principle.PrincipleCode,
                        PrincipleNameEn = principle.NameEn,
                        PrincipleNameEs = principle.NameEs,
                        WhyItMatters = s.WhyItMatters,
                        SuggestedInfluence = s.SuggestedInfluence,
                        SuggestedChangeImpactSummary = s.SuggestedChangeImpactSummary,
                    };
                })
                .ToList(),
        };

        return await FunctionResponseFactory.SuccessResponseAsync(request, response, cancellationToken: cancellationToken);
    }
}
