using System.Net;
using HumanOS.Agents.EnterpriseEvolution;
using HumanOS.Data;
using HumanOS.EnterpriseEvolution.Transformation.Models;
using HumanOS.Services;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.EntityFrameworkCore;

namespace HumanOS.AzureFunctions.Api.EnterpriseEvolution;

/// <summary>POST /enterprise-evolution/initiatives/{initiativeId}/change-items/discover
/// — the "Ask Change Discovery Agent" button. Reads the initiative's current DRAFT
/// narrative version ONCE and asks <see cref="ChangeDiscoveryAgent"/> for the
/// complete, mixed-type list of discrete changes it originates (Tier 1 of the
/// 2-tier Change Discovery design). Never writes anything — the human reviews
/// each candidate and explicitly adds the ones they keep via
/// POST .../change-items (saved as DRAFT, then confirmed/rejected via
/// PUT .../change-items/{id}/status).</summary>
public sealed class DiscoverChangeItemsFunction
{
    private readonly ChangeDiscoveryAgent _agent;
    private readonly HumanOsDbContext _dbContext;
    private readonly PersonService _personService;

    public DiscoverChangeItemsFunction(
        ChangeDiscoveryAgent agent,
        HumanOsDbContext dbContext,
        PersonService personService)
    {
        _agent = agent;
        _dbContext = dbContext;
        _personService = personService;
    }

    [Function("DiscoverChangeItems")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "enterprise-evolution/initiatives/{initiativeId:guid}/change-items/discover")]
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
                "The Change Discovery agent is not configured (missing Azure OpenAI settings).", cancellationToken);
        }

        var language = request.Query["language"] ?? "es";

        var initiative = await _dbContext.Set<TransformationInitiative>()
            .AsNoTracking()
            .Where(x => x.InitiativeId == initiativeId && !x.IsDeleted)
            .Select(x => new
            {
                x.TenantId,
                x.InitiativeName,
                x.Summary,
                NarrativeVersionId = x.CurrentDraftNarrativeVersionId,
            })
            .SingleOrDefaultAsync(cancellationToken);

        if (initiative is null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.NotFound, "InitiativeNotFound", "The requested initiative was not found.", cancellationToken);
        }

        if (initiative.NarrativeVersionId is null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "NarrativeRequired",
                "Save the Narrative step before discovering changes.", cancellationToken);
        }

        var narrative = await _dbContext.Set<HumanOS.EnterpriseEvolution.ChangeNarrative.Models.ChangeNarrativeVersion>()
            .AsNoTracking()
            .Where(x => x.ChangeNarrativeVersionId == initiative.NarrativeVersionId)
            .Select(x => new
            {
                x.ChangeStatement,
                x.NotChangingStatement,
                x.WhyNow,
                x.ProblemOpportunity,
            })
            .SingleOrDefaultAsync(cancellationToken);

        if (narrative is null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.NotFound, "NarrativeNotFound", "The requested narrative was not found.", cancellationToken);
        }

        // Ground the agent in the tenant's real, already-governed inventory —
        // never let it invent/fragment a Process/Application that a real
        // catalog record (or no record at all) should instead describe.
        var processInventory = await _dbContext.Set<HumanOS.Models.Processes.ProcessDocumentRecord>()
            .AsNoTracking()
            .Where(p => p.TenantId == initiative.TenantId)
            .Select(p => new InventoryItem { Id = p.ProcessDocumentId, Title = p.Title, Kind = p.DocumentType })
            .ToListAsync(cancellationToken);

        var technologyInventory = await _dbContext.Set<HumanOS.EnterpriseEvolution.Technology.Models.TechnologyApplication>()
            .AsNoTracking()
            .Include(a => a.Modules).ThenInclude(m => m.ScopedProcesses).ThenInclude(p => p.ProcessDocument)
            .Where(a => a.TenantId == initiative.TenantId)
            .Select(a => new InventoryItem
            {
                Id = a.TechnologyApplicationId,
                Title = a.Name,
                Modules = a.Modules.Select(m => m.Name).ToList(),
                ModuleDetails = a.Modules.Select(m => new ModuleInventoryItem
                {
                    Name = m.Name,
                    Description = m.Description,
                    LinkedProcessTitles = m.ScopedProcesses.Select(sp => sp.ProcessDocument.Title).ToList(),
                }).ToList(),
            })
            .ToListAsync(cancellationToken);

        var departmentInventory = await _dbContext.Set<HumanOS.Models.OrgStructure.Department>()
            .AsNoTracking()
            .Where(d => d.TenantId == initiative.TenantId)
            .Select(d => new InventoryItem { Id = d.DepartmentId, Title = d.Name })
            .ToListAsync(cancellationToken);

        // Never re-propose a change already captured (draft or confirmed) for
        // this initiative's current narrative version — see DEDUPLICATION RULE.
        var existingChangeItems = await _dbContext.Set<HumanOS.EnterpriseEvolution.ChangeNarrative.Models.ChangeItem>()
            .AsNoTracking()
            .Where(c => c.NarrativeVersionId == initiative.NarrativeVersionId && !c.IsDeleted && c.StatusCode != "REJECTED")
            .Select(c => new ExistingChangeItem { ChangeTypeCode = c.ChangeTypeCode, Title = c.Title })
            .ToListAsync(cancellationToken);

        var context = new ChangeDiscoveryContext
        {
            InitiativeName = initiative.InitiativeName,
            Summary = initiative.Summary,
            ChangeStatement = narrative.ChangeStatement,
            NotChangingStatement = narrative.NotChangingStatement,
            WhyNow = narrative.WhyNow,
            ProblemOpportunity = narrative.ProblemOpportunity,
            ProcessInventory = processInventory,
            TechnologyInventory = technologyInventory,
            DepartmentInventory = departmentInventory,
            ExistingChangeItems = existingChangeItems,
            Language = language!,
        };

        var result = await _agent.DiscoverAsync(context, cancellationToken);
        return await FunctionResponseFactory.SuccessResponseAsync(request, result.Proposal, cancellationToken: cancellationToken);
    }
}
