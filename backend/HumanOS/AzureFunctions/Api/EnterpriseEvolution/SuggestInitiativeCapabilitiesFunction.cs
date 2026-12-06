using System.Net;
using HumanOS.Agents.EnterpriseEvolution;
using HumanOS.Contracts.EnterpriseEvolution;
using HumanOS.Data;
using HumanOS.EnterpriseEvolution.ChangeNarrative.Models;
using HumanOS.EnterpriseEvolution.Transformation.Models;
using HumanOS.Services;
using HumanOS.Services.EnterpriseEvolution;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.EntityFrameworkCore;

namespace HumanOS.AzureFunctions.Api.EnterpriseEvolution;

/// <summary>POST /enterprise-evolution/initiatives/{initiativeId}/capabilities/suggestions
/// — "Suggest Capabilities with AI". Loads the initiative's full recorded change
/// history (Change Statement, Why Now, every Expected Action/Target Behavior from
/// the Roles step, and already-saved Capabilities) the same way the Capability
/// Building workspace loads it, asks <see cref="CapabilityMapperAgent"/> to group
/// Expected Actions into proposed Capabilities, and returns them for human review.
/// Never writes anything — the human picks which proposals to keep and saves each
/// one through the normal POST .../capabilities endpoint.</summary>
public sealed class SuggestInitiativeCapabilitiesFunction
{
    private readonly CapabilityMapperAgent _agent;
    private readonly CapabilityBuildingService _workspaceService;
    private readonly HumanOsDbContext _dbContext;
    private readonly PersonService _personService;

    public SuggestInitiativeCapabilitiesFunction(
        CapabilityMapperAgent agent,
        CapabilityBuildingService workspaceService,
        HumanOsDbContext dbContext,
        PersonService personService)
    {
        _agent = agent;
        _workspaceService = workspaceService;
        _dbContext = dbContext;
        _personService = personService;
    }

    [Function("SuggestInitiativeCapabilities")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "enterprise-evolution/initiatives/{initiativeId:guid}/capabilities/suggestions")]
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
                "The Capability Mapper agent is not configured (missing Azure OpenAI settings).", cancellationToken);
        }

        var language = request.Query["language"] ?? "es";

        var initiative = await _dbContext.Set<TransformationInitiative>()
            .AsNoTracking()
            .Where(x => x.InitiativeId == initiativeId && !x.IsDeleted)
            .Select(x => new
            {
                x.InitiativeName,
                x.Summary,
                x.CurrentDraftNarrativeVersionId,
                x.CurrentApprovedNarrativeVersionId,
            })
            .SingleOrDefaultAsync(cancellationToken);

        if (initiative is null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.NotFound, "InitiativeNotFound", "The requested initiative was not found.", cancellationToken);
        }

        var narrativeVersionId = initiative.CurrentDraftNarrativeVersionId ?? initiative.CurrentApprovedNarrativeVersionId;
        narrativeVersionId ??= await _dbContext.Set<ChangeNarrativeVersion>()
            .AsNoTracking()
            .Where(x => x.InitiativeId == initiativeId && !x.IsDeleted)
            .OrderByDescending(x => x.VersionNumber)
            .Select(x => (Guid?)x.ChangeNarrativeVersionId)
            .FirstOrDefaultAsync(cancellationToken);

        string? changeStatement = null;
        string? whyNow = null;
        if (narrativeVersionId is not null)
        {
            var narrative = await _dbContext.Set<ChangeNarrativeVersion>()
                .AsNoTracking()
                .Where(x => x.ChangeNarrativeVersionId == narrativeVersionId.Value)
                .Select(x => new { x.ChangeStatement, x.WhyNow })
                .SingleOrDefaultAsync(cancellationToken);
            changeStatement = narrative?.ChangeStatement;
            whyNow = narrative?.WhyNow;
        }

        CapabilityBuildingWorkspaceResponse workspace;
        try
        {
            workspace = await _workspaceService.GetWorkspaceAsync(initiativeId, cancellationToken);
        }
        catch (InvalidOperationException ex)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidCapabilityWorkspace", ex.Message, cancellationToken);
        }

        if (workspace.ExpectedActions.Count == 0)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "NoExpectedActions",
                "Complete the Roles step (Expected Actions) before asking the Capability Mapper Agent.", cancellationToken);
        }

        var context = new CapabilityMapperAgentContext
        {
            InitiativeName = initiative.InitiativeName,
            Summary = initiative.Summary,
            ChangeStatement = changeStatement,
            WhyNow = whyNow,
            Language = language,
            Behaviors = workspace.ExpectedActions.Select(a => new CapabilityMapperBehaviorOption
            {
                TargetBehaviorId = a.TargetBehaviorId,
                BehaviorCode = a.BehaviorCode,
                BehaviorStatement = a.BehaviorStatement,
                JobRoleId = a.JobRoleId,
                JobRoleTitle = a.JobRoleTitle,
                IsCovered = a.IsCovered,
            }).ToList(),
            ExistingCapabilities = workspace.Capabilities.Select(c => new CapabilityMapperExistingCapabilityOption
            {
                Name = c.Name,
                Description = c.Description,
                CoveredTargetBehaviorIds = c.ExpectedActions.Select(e => e.TargetBehaviorId).ToList(),
            }).ToList(),
        };

        var result = await _agent.SuggestAsync(context, cancellationToken);

        var actionsById = workspace.ExpectedActions.ToDictionary(a => a.TargetBehaviorId);
        var response = new SuggestInitiativeCapabilitiesResponse
        {
            Capabilities = result.Proposal.Capabilities.Select(c => new ProposedCapabilityDto
            {
                Name = c.Name,
                Description = c.Description,
                Rationale = c.Rationale,
                ExpectedActions = c.TargetBehaviorIds
                    .Where(actionsById.ContainsKey)
                    .Select(id => actionsById[id])
                    .ToList(),
            }).ToList(),
        };

        return await FunctionResponseFactory.SuccessResponseAsync(request, response, cancellationToken: cancellationToken);
    }
}
