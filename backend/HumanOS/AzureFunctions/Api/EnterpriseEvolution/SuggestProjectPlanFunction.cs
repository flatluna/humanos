using System.Net;
using HumanOS.Agents.EnterpriseEvolution;
using HumanOS.Contracts.EnterpriseEvolution;
using HumanOS.Data;
using HumanOS.EnterpriseEvolution.ChangeNarrative.Models;
using OutcomeMetricModel = HumanOS.EnterpriseEvolution.ChangeNarrative.Models.OutcomeMetric;
using HumanOS.EnterpriseEvolution.ProjectPlanning.Models;
using HumanOS.EnterpriseEvolution.Transformation.Models;
using HumanOS.Services;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.EntityFrameworkCore;

namespace HumanOS.AzureFunctions.Api.EnterpriseEvolution;

/// <summary>POST /enterprise-evolution/initiatives/{initiativeId}/project-plan/suggestions
/// — the "Ask Project Planning Agent" action. Loads the initiative's real Change
/// Narrative, Change Impacts, Target Behaviors, linked Culture Principles, known
/// dates, and already-saved milestones, asks <see cref="ProjectPlanningAgent"/> for a
/// timeline proposal, and returns it for human review. Never writes anything — the
/// human reviews and saves each milestone/action item via the normal endpoints.</summary>
public sealed class SuggestProjectPlanFunction
{
    private readonly ProjectPlanningAgent _agent;
    private readonly HumanOsDbContext _dbContext;
    private readonly PersonService _personService;

    public SuggestProjectPlanFunction(
        ProjectPlanningAgent agent,
        HumanOsDbContext dbContext,
        PersonService personService)
    {
        _agent = agent;
        _dbContext = dbContext;
        _personService = personService;
    }

    [Function("SuggestProjectPlan")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "enterprise-evolution/initiatives/{initiativeId:guid}/project-plan/suggestions")]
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
                "The Project Planning agent is not configured (missing Azure OpenAI settings).", cancellationToken);
        }

        var language = request.Query["language"] ?? "es";

        var initiative = await _dbContext.Set<TransformationInitiative>()
            .AsNoTracking()
            .Where(x => x.InitiativeId == initiativeId && !x.IsDeleted)
            .Select(x => new
            {
                x.InitiativeName,
                x.TenantId,
                x.Summary,
                x.CurrentDraftNarrativeVersionId,
                x.CurrentApprovedNarrativeVersionId,
                x.DeliveryApproachCode,
                ProjectStartDate = x.ProposedStartDate,
                TargetCompletionDate = x.TargetEffectiveDate,
                PrimaryGoLiveDate = x.BenefitRealizationDate,
            })
            .SingleOrDefaultAsync(cancellationToken);

        if (initiative is null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.NotFound, "InitiativeNotFound", "The requested initiative was not found.", cancellationToken);
        }

        var narrativeVersionId = initiative.CurrentDraftNarrativeVersionId ??
                                 initiative.CurrentApprovedNarrativeVersionId;
        if (narrativeVersionId is null)
        {
            narrativeVersionId = await _dbContext.Set<ChangeNarrativeVersion>()
                .AsNoTracking()
                .Where(x => x.InitiativeId == initiativeId && !x.IsDeleted)
                .OrderByDescending(x => x.VersionNumber)
                .Select(x => (Guid?)x.ChangeNarrativeVersionId)
                .FirstOrDefaultAsync(cancellationToken);
        }

        if (narrativeVersionId is null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "NarrativeNotSaved",
                "Save the Change Narrative step before asking the Project Planning Agent.", cancellationToken);
        }

        var narrative = await _dbContext.Set<ChangeNarrativeVersion>()
            .AsNoTracking()
            .Where(x => x.ChangeNarrativeVersionId == narrativeVersionId.Value)
            .Select(x => new { x.ChangeStatement, x.WhyNow })
            .SingleOrDefaultAsync(cancellationToken);

        var impactRows = await _dbContext.Set<ChangeImpact>()
            .AsNoTracking()
            .Where(x => x.NarrativeVersionId == narrativeVersionId.Value && !x.IsDeleted)
            .Select(x => new
            {
                x.ChangeImpactId,
                x.ChangeScopeId,
                x.ImpactStatement,
                ImpactTypeCode = x.ImpactType.Code,
            })
            .ToListAsync(cancellationToken);

        // Resolve each impact's Change Scope back to the real catalog item
        // (Process/Policy document or Technology Application) and its real owner,
        // so the agent/UI name the actual affected item and owner instead of a
        // generic role label.
        var scopeIds = impactRows.Select(x => x.ChangeScopeId).Distinct().ToList();
        var scopeRows = await _dbContext.Set<ChangeScope>()
            .AsNoTracking()
            .Where(x => scopeIds.Contains(x.ChangeScopeId))
            .Select(x => new { x.ChangeScopeId, ScopeTypeCode = x.ScopeType.Code, x.ReferenceId, x.ScopeStatement })
            .ToListAsync(cancellationToken);

        var planningScopeIds = scopeRows
            .Where(x => x.ScopeTypeCode is ScopeTypeCode.Process or ScopeTypeCode.Policy
                || x.ScopeTypeCode == ScopeTypeCode.Technology
                    && !x.ScopeStatement.Contains("[Review required]", StringComparison.OrdinalIgnoreCase))
            .Select(x => x.ChangeScopeId)
            .ToHashSet();

        var processReferenceIds = scopeRows
            .Where(x => x.ReferenceId is not null
                && (x.ScopeTypeCode == ScopeTypeCode.Process || x.ScopeTypeCode == ScopeTypeCode.Policy))
            .Select(x => x.ReferenceId!.Value)
            .Distinct()
            .ToList();
        var technologyReferenceIds = scopeRows
            .Where(x => x.ReferenceId is not null && x.ScopeTypeCode == ScopeTypeCode.Technology)
            .Select(x => x.ReferenceId!.Value)
            .Distinct()
            .ToList();
        var roleReferenceIds = scopeRows
            .Where(x => x.ReferenceId is not null && x.ScopeTypeCode == ScopeTypeCode.Role)
            .Select(x => x.ReferenceId!.Value)
            .Distinct()
            .ToList();
        var departmentReferenceIds = scopeRows
            .Where(x => x.ReferenceId is not null && x.ScopeTypeCode == ScopeTypeCode.Department)
            .Select(x => x.ReferenceId!.Value)
            .Distinct()
            .ToList();

        var processCatalog = processReferenceIds.Count == 0
            ? []
            : await _dbContext.Set<HumanOS.Models.Processes.ProcessDocumentRecord>()
                .AsNoTracking()
                .Where(x => processReferenceIds.Contains(x.ProcessDocumentId))
                .Select(x => new { x.ProcessDocumentId, Name = x.Title, x.OwnerPersonId })
                .ToDictionaryAsync(x => x.ProcessDocumentId, cancellationToken);

        var technologyCatalog = technologyReferenceIds.Count == 0
            ? []
            : await _dbContext.Set<HumanOS.EnterpriseEvolution.Technology.Models.TechnologyApplication>()
                .AsNoTracking()
                .Where(x => technologyReferenceIds.Contains(x.TechnologyApplicationId))
                .Select(x => new { ReferenceId = x.TechnologyApplicationId, x.Name, x.OwnerPersonId })
                .ToDictionaryAsync(x => x.ReferenceId, cancellationToken);

        var roleCatalog = roleReferenceIds.Count == 0
            ? []
            : await _dbContext.Set<HumanOS.Models.OrgStructure.JobRole>()
                .AsNoTracking()
                .Where(x => roleReferenceIds.Contains(x.JobRoleId))
                .Select(x => new { x.JobRoleId, Name = x.Title, x.DepartmentId })
                .ToDictionaryAsync(x => x.JobRoleId, cancellationToken);

        // Departments referenced directly by a DEPARTMENT scope AND departments a
        // ROLE scope belongs to (the latter may not have its own scope row) — both
        // need their real name resolved so the agent can see "Role X belongs to
        // Department Y" even when only one of the two was explicitly scoped.
        var allDepartmentReferenceIds = departmentReferenceIds
            .Concat(roleCatalog.Values.Where(x => x.DepartmentId.HasValue).Select(x => x.DepartmentId!.Value))
            .Distinct()
            .ToList();

        var departmentCatalog = allDepartmentReferenceIds.Count == 0
            ? []
            : await _dbContext.Set<HumanOS.Models.OrgStructure.Department>()
                .AsNoTracking()
                .Where(x => allDepartmentReferenceIds.Contains(x.DepartmentId))
                .Select(x => new { x.DepartmentId, x.Name })
                .ToDictionaryAsync(x => x.DepartmentId, x => x.Name, cancellationToken);

        // Real, already-registered Capability Catalog items that target one of the
        // Roles in scope (Capability.TargetJobRoleId) — lets the agent reuse/update
        // an existing capability instead of inventing a new one for the training
        // action item.
        var roleCapabilityNames = roleReferenceIds.Count == 0
            ? new Dictionary<Guid, List<string>>()
            : await _dbContext.Set<HumanOS.Models.Capabilities.Capability>()
                .AsNoTracking()
                .Where(x => x.IsActive && x.TargetJobRoleId.HasValue && roleReferenceIds.Contains(x.TargetJobRoleId.Value))
                .Select(x => new { JobRoleId = x.TargetJobRoleId!.Value, x.Name })
                .GroupBy(x => x.JobRoleId)
                .ToDictionaryAsync(g => g.Key, g => g.Select(x => x.Name).ToList(), cancellationToken);

        var capabilityCatalog = await _dbContext.Set<HumanOS.Models.Capabilities.Capability>()
            .AsNoTracking()
            .Where(x => x.IsActive && (x.OwnerTenantId == initiative.TenantId || x.OwnerTenantId == null))
            .Select(x => new ProjectPlanningCapabilityCatalogOption
            {
                Name = x.Name,
                TargetSkill = x.TargetSkill,
                Category = x.Category,
                TargetJobRoleName = x.TargetJobRoleId.HasValue && roleCatalog.ContainsKey(x.TargetJobRoleId.Value)
                    ? roleCatalog[x.TargetJobRoleId.Value].Name
                    : null,
            })
            .OrderBy(x => x.Name)
            .ToListAsync(cancellationToken);

        // Technology Application modules (and their own scoped Job Roles/
        // Departments) for technologies in scope — lets the agent recommend the
        // real affected module(s)/role(s) instead of assuming the whole
        // application/company is impacted.
        var technologyModuleRows = technologyReferenceIds.Count == 0
            ? []
            : await _dbContext.Set<HumanOS.EnterpriseEvolution.Technology.Models.TechnologyApplicationModule>()
                .AsNoTracking()
                .Include(x => x.ScopedJobRoles)
                .Include(x => x.ScopedDepartments)
                .Where(x => technologyReferenceIds.Contains(x.TechnologyApplicationId))
                .ToListAsync(cancellationToken);

        var moduleJobRoleIds = technologyModuleRows
            .SelectMany(x => x.ScopedJobRoles.Select(r => r.JobRoleId))
            .Distinct()
            .ToList();
        var moduleJobRoleNames = moduleJobRoleIds.Count == 0
            ? new Dictionary<Guid, string>()
            : await _dbContext.Set<HumanOS.Models.OrgStructure.JobRole>()
                .AsNoTracking()
                .Where(x => moduleJobRoleIds.Contains(x.JobRoleId))
                .Select(x => new { x.JobRoleId, Name = x.Title })
                .ToDictionaryAsync(x => x.JobRoleId, x => x.Name, cancellationToken);

        var moduleDepartmentIds = technologyModuleRows
            .SelectMany(x => x.ScopedDepartments.Select(d => d.DepartmentId))
            .Distinct()
            .ToList();
        var moduleDepartmentNames = moduleDepartmentIds.Count == 0
            ? new Dictionary<Guid, string>()
            : await _dbContext.Set<HumanOS.Models.OrgStructure.Department>()
                .AsNoTracking()
                .Where(x => moduleDepartmentIds.Contains(x.DepartmentId))
                .Select(x => new { x.DepartmentId, x.Name })
                .ToDictionaryAsync(x => x.DepartmentId, x => x.Name, cancellationToken);

        var technologyModulesByApplication = technologyModuleRows
            .GroupBy(x => x.TechnologyApplicationId)
            .ToDictionary(
                g => g.Key,
                g => g.Select(m => new ProjectPlanningTechnologyModuleOption
                {
                    ModuleName = m.Name,
                    JobRoleNames = m.ScopedJobRoles
                        .Select(r => moduleJobRoleNames.TryGetValue(r.JobRoleId, out var rn) ? rn : null)
                        .Where(n => n != null)
                        .Select(n => n!)
                        .ToList(),
                    DepartmentNames = m.ScopedDepartments
                        .Select(d => moduleDepartmentNames.TryGetValue(d.DepartmentId, out var dn) ? dn : null)
                        .Where(n => n != null)
                        .Select(n => n!)
                        .ToList(),
                }).ToList());

        var catalogOwnerIds = processCatalog.Values.Select(x => x.OwnerPersonId)
            .Concat(technologyCatalog.Values.Select(x => x.OwnerPersonId))
            .Where(id => id.HasValue)
            .Select(id => id!.Value)
            .Distinct()
            .ToList();
        var catalogOwnerNames = catalogOwnerIds.Count == 0
            ? []
            : await _dbContext.Set<HumanOS.Models.People.PersonProfile>()
                .AsNoTracking()
                .Where(x => catalogOwnerIds.Contains(x.PersonId) && x.DisplayName != null)
                .ToDictionaryAsync(x => x.PersonId, x => x.DisplayName!, cancellationToken);

        // ChangeScopeId -> (catalog name, owner person id, owner display name, parent
        // department name — set only for ROLE scopes, used to detect Role/Department
        // overlap).
        var scopeCatalogInfo = new Dictionary<Guid, (string? Name, Guid? OwnerPersonId, string? OwnerName, string? ParentDepartmentName, List<string>? ExistingCapabilityNames, List<ProjectPlanningTechnologyModuleOption>? Modules)>();
        foreach (var scope in scopeRows)
        {
            if (scope.ReferenceId is null) continue;

            if ((scope.ScopeTypeCode == ScopeTypeCode.Process || scope.ScopeTypeCode == ScopeTypeCode.Policy)
                && processCatalog.TryGetValue(scope.ReferenceId.Value, out var processEntry))
            {
                var ownerName = processEntry.OwnerPersonId.HasValue
                    && catalogOwnerNames.TryGetValue(processEntry.OwnerPersonId.Value, out var pn) ? pn : null;
                scopeCatalogInfo[scope.ChangeScopeId] = (processEntry.Name, processEntry.OwnerPersonId, ownerName, null, null, null);
            }
            else if (scope.ScopeTypeCode == ScopeTypeCode.Technology
                && technologyCatalog.TryGetValue(scope.ReferenceId.Value, out var techEntry))
            {
                var ownerName = techEntry.OwnerPersonId.HasValue
                    && catalogOwnerNames.TryGetValue(techEntry.OwnerPersonId.Value, out var tn) ? tn : null;
                var modules = technologyModulesByApplication.TryGetValue(scope.ReferenceId.Value, out var mods) ? mods : null;
                scopeCatalogInfo[scope.ChangeScopeId] = (techEntry.Name, techEntry.OwnerPersonId, ownerName, null, null, modules);
            }
            else if (scope.ScopeTypeCode == ScopeTypeCode.Role
                && roleCatalog.TryGetValue(scope.ReferenceId.Value, out var roleEntry))
            {
                var parentDepartmentName = roleEntry.DepartmentId.HasValue
                    && departmentCatalog.TryGetValue(roleEntry.DepartmentId.Value, out var rdn) ? rdn : null;
                var existingCapabilityNames = roleCapabilityNames.TryGetValue(scope.ReferenceId.Value, out var caps) ? caps : null;
                scopeCatalogInfo[scope.ChangeScopeId] = (roleEntry.Name, null, null, parentDepartmentName, existingCapabilityNames, null);
            }
            else if (scope.ScopeTypeCode == ScopeTypeCode.Department
                && departmentCatalog.TryGetValue(scope.ReferenceId.Value, out var departmentName))
            {
                scopeCatalogInfo[scope.ChangeScopeId] = (departmentName, null, null, null, null, null);
            }
        }

        var impacts = impactRows
            .Where(x => planningScopeIds.Contains(x.ChangeScopeId))
            .Select(x =>
        {
            scopeCatalogInfo.TryGetValue(x.ChangeScopeId, out var catalogInfo);
            return new ProjectPlanningImpactOption
            {
                ChangeImpactId = x.ChangeImpactId,
                ImpactStatement = x.ImpactStatement,
                ImpactTypeCode = x.ImpactTypeCode,
                ScopeReferenceName = catalogInfo.Name,
                ScopeOwnerPersonName = catalogInfo.OwnerName,
                ScopeParentDepartmentName = catalogInfo.ParentDepartmentName,
                ScopeExistingCapabilityNames = catalogInfo.ExistingCapabilityNames,
                ScopeTechnologyModules = catalogInfo.Modules,
            };
        }).ToList();

        // ChangeImpactId -> (catalog name, owner person id, owner display name), used
        // below to override the agent's action items with the real catalog owner.
        var impactCatalogInfo = impactRows.Where(x => planningScopeIds.Contains(x.ChangeScopeId)).ToDictionary(
            x => x.ChangeImpactId,
            x => scopeCatalogInfo.TryGetValue(x.ChangeScopeId, out var info) ? info : default);

        // Affected roles and Target Behaviors describe adoption populations, not
        // project deliverables. Project milestones are created only from confirmed
        // Process/Policy/Technology changes; the Role Card and Capability workflow
        // consume learning/readiness separately.
        var behaviors = new List<ProjectPlanningBehaviorOption>();

        var culturePrinciples = await _dbContext.Set<ChangeCultureContext>()
            .AsNoTracking()
            .Where(x => x.NarrativeVersionId == narrativeVersionId.Value && !x.IsDeleted)
            .Select(x => new ProjectPlanningCulturePrincipleOption
            {
                CulturePrincipleId = x.CulturePrincipleId,
                NameEn = x.CulturePrinciple.NameEn,
                Influence = x.Influence,
                ChangeImpactSummary = x.ChangeImpactSummary,
            })
            .ToListAsync(cancellationToken);

        var existingMilestones = await _dbContext.Set<ProjectMilestone>()
            .AsNoTracking()
            .Where(x => x.InitiativeId == initiativeId && !x.IsDeleted)
            .Select(x => new ProjectPlanningExistingMilestoneOption
            {
                ProjectMilestoneId = x.ProjectMilestoneId,
                Name = x.Name,
                TargetDate = x.TargetDate,
                IsGoLive = x.IsGoLive,
            })
            .ToListAsync(cancellationToken);

        var successMetrics = await _dbContext.Set<OutcomeMetricModel>()
            .AsNoTracking()
            .Where(x => x.NarrativeVersionId == narrativeVersionId.Value && !x.IsDeleted)
            .Select(x => new ProjectPlanningSuccessMetricOption
            {
                OutcomeMetricId = x.OutcomeMetricId,
                MetricName = x.MetricName,
                OutcomeStatement = x.OutcomeStatement,
                Formula = x.Formula,
                DirectionCode = x.DirectionCode,
                TargetTextValue = x.TargetTextValue,
                TargetNumericValue = x.TargetNumericValue,
                MeasurementTiming = x.MeasurementTiming,
            })
            .ToListAsync(cancellationToken);

        var result = await _agent.SuggestAsync(
            new ProjectPlanningAgentContext
            {
                InitiativeName = initiative.InitiativeName,
                Summary = initiative.Summary,
                ChangeStatement = narrative?.ChangeStatement,
                WhyNow = narrative?.WhyNow,
                DeliveryApproachCode = initiative.DeliveryApproachCode,
                ProjectStartDate = initiative.ProjectStartDate,
                TargetCompletionDate = initiative.TargetCompletionDate,
                PrimaryGoLiveDate = initiative.PrimaryGoLiveDate,
                Impacts = impacts,
                Behaviors = behaviors,
                CulturePrinciples = culturePrinciples,
                ExistingMilestones = existingMilestones,
                SuccessMetrics = successMetrics,
                CapabilityCatalog = capabilityCatalog,
                Language = language!,
            },
            cancellationToken);

        var impactsById = impacts.ToDictionary(i => i.ChangeImpactId);
        var behaviorsById = behaviors.ToDictionary(b => b.TargetBehaviorId);

        var response = new ProjectPlanningAgentSuggestionsResponse
        {
            SuggestedDeliveryApproachCode = result.Proposal.SuggestedDeliveryApproachCode,
            Milestones = result.Proposal.Milestones.Select(m =>
            {
                var actionItems = m.ActionItems.Select(a => new ProposedProjectActionItemResponse
                {
                    SourceTypeCode = a.SourceTypeCode,
                    RelatedTargetBehaviorId = a.RelatedTargetBehaviorId,
                    RelatedTargetBehaviorStatement = a.RelatedTargetBehaviorId is Guid tbId && behaviorsById.TryGetValue(tbId, out var tb)
                        ? tb.BehaviorStatement
                        : null,
                    RelatedChangeImpactId = a.RelatedChangeImpactId,
                    RelatedChangeImpactStatement = a.RelatedChangeImpactId is Guid ciId && impactsById.TryGetValue(ciId, out var ci)
                        ? ci.ImpactStatement
                        : null,
                    RelatedScopeReferenceName = a.RelatedChangeImpactId is Guid ciId2
                        && impactCatalogInfo.TryGetValue(ciId2, out var catalog1) ? catalog1.Name : null,
                    RelatedScopeTypeCode = a.RelatedChangeImpactId is Guid ciId0
                        && impactsById.TryGetValue(ciId0, out var scopeTypeImpact) ? scopeTypeImpact.ImpactTypeCode : null,
                    ActionStatement = a.ActionStatement,
                    // The real catalog owner (when known) always wins over the
                    // agent's generic OwnerRoleCode guess — never hallucinated.
                    OwnerPersonId = a.RelatedChangeImpactId is Guid ciId3
                        && impactCatalogInfo.TryGetValue(ciId3, out var catalog2) ? catalog2.OwnerPersonId : null,
                    OwnerPersonName = a.RelatedChangeImpactId is Guid ciId4
                        && impactCatalogInfo.TryGetValue(ciId4, out var catalog3) ? catalog3.OwnerName : null,
                    OwnerRoleCode = a.OwnerRoleCode,
                    ExpectedResult = a.ExpectedResult,
                    PhaseCode = a.PhaseCode,
                    IsCapabilityEnablement = a.IsCapabilityEnablement,
                    IsLateWarning = a.SourceTypeCode == "BehaviorReadiness"
                        && a.RelatedTargetBehaviorId is Guid bId && behaviorsById.ContainsKey(bId)
                        && m.TargetDate is not null && initiative.PrimaryGoLiveDate is not null
                        && m.TargetDate >= initiative.PrimaryGoLiveDate,
                })
                .Where(a => (a.SourceTypeCode == "BehaviorReadiness" && a.RelatedTargetBehaviorId is Guid b && behaviorsById.ContainsKey(b))
                    || (a.SourceTypeCode == "ImpactRemediation" && a.RelatedChangeImpactId is Guid i && impactsById.ContainsKey(i)))
                .ToList();

                // Derive the milestone-level owner/artifact from its action items —
                // the first action item that resolves to a real catalog owner/name,
                // so the Milestone details panel shows the same grounded facts as
                // the action items instead of staying blank.
                var ownerItem = actionItems.FirstOrDefault(a => a.OwnerPersonId is not null);
                var artifactItem = actionItems.FirstOrDefault(a => a.RelatedScopeReferenceName is not null);

                return new ProposedProjectMilestoneResponse
                {
                    Name = m.Name,
                    SequenceOrder = m.SequenceOrder,
                    TargetDate = m.TargetDate,
                    IsGoLive = m.IsGoLive,
                    WhatWillBeDelivered = m.WhatWillBeDelivered,
                    WhoWillBeImpacted = m.WhoWillBeImpacted,
                    OwnerPersonId = ownerItem?.OwnerPersonId,
                    OwnerPersonName = ownerItem?.OwnerPersonName,
                    ArtifactName = artifactItem?.RelatedScopeReferenceName,
                    ArtifactTypeCode = artifactItem?.RelatedScopeTypeCode,
                    ActionItems = actionItems,
                };
            }).ToList(),
        };

        return await FunctionResponseFactory.SuccessResponseAsync(request, response, cancellationToken: cancellationToken);
    }
}
