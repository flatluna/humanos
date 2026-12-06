using HumanOS.Contracts.EnterpriseEvolution;
using HumanOS.Data;
using HumanOS.EnterpriseEvolution.Audit.Models;
using HumanOS.EnterpriseEvolution.Capabilities.Models;
using HumanOS.EnterpriseEvolution.ChangeNarrative.Models;
using HumanOS.EnterpriseEvolution.Organization.Models;
using HumanOS.EnterpriseEvolution.ProjectPlanning.Models;
using HumanOS.Agents.EnterpriseEvolution;
using HumanOS.EnterpriseEvolution.Technology.Models;
using HumanOS.EnterpriseEvolution.Transformation.Models;
using HumanOS.Models.OrgStructure;
using HumanOS.Models.People;
using HumanOS.Models.Processes;
using Microsoft.EntityFrameworkCore;

namespace HumanOS.Services.EnterpriseEvolution;

/// <summary>CRUD for Role Cards (Organization module, matrix layer 4) — one
/// impacted role's Today/Tomorrow behavior set for one initiative narrative
/// version, who is assigned to it, and their per-behavior progress. Behaviors
/// are never owned here: they are read live from <see cref="TargetBehavior"/>
/// rows of the same NarrativeVersionId whose ActorRoleId equals the card's
/// JobRoleId, so the Scope &amp; Behavior wizard step remains the single place
/// behaviors are authored.</summary>
public sealed class RoleCardService
{
    private readonly HumanOsDbContext _dbContext;
    private readonly RoleCardDraftAgent _roleCardDraftAgent;

    public RoleCardService(HumanOsDbContext dbContext, RoleCardDraftAgent roleCardDraftAgent)
    {
        _dbContext = dbContext;
        _roleCardDraftAgent = roleCardDraftAgent;
    }

    public async Task<List<RoleCardResponse>> ListByInitiativeAsync(
        Guid initiativeId,
        CancellationToken cancellationToken = default)
    {
        var narrativeVersionId = await GetDraftNarrativeVersionIdAsync(initiativeId, cancellationToken);
        if (narrativeVersionId is null) return [];

        var cardIds = await _dbContext.Set<RoleCard>()
            .Where(x => x.NarrativeVersionId == narrativeVersionId && !x.IsDeleted)
            .OrderBy(x => x.CreatedAtUtc)
            .Select(x => x.RoleCardId)
            .ToListAsync(cancellationToken);

        var result = new List<RoleCardResponse>(cardIds.Count);
        foreach (var cardId in cardIds)
        {
            var response = await GetByIdAsync(cardId, cancellationToken);
            if (response is not null) result.Add(response);
        }
        return result;
    }

    public async Task<RoleCardResponse?> GetByIdAsync(Guid roleCardId, CancellationToken cancellationToken = default)
    {
        var row = await _dbContext.Set<RoleCard>()
            .AsNoTracking()
            .SingleOrDefaultAsync(x => x.RoleCardId == roleCardId && !x.IsDeleted, cancellationToken);
        if (row is null) return null;

        var jobRoleTitle = await _dbContext.Set<JobRole>()
            .Where(x => x.JobRoleId == row.JobRoleId)
            .Select(x => x.Title)
            .SingleOrDefaultAsync(cancellationToken);
        var aiDraft = string.IsNullOrWhiteSpace(row.AiDraftJson)
            ? null
            : System.Text.Json.JsonSerializer.Deserialize<RoleCardAiDraft>(row.AiDraftJson);
        if (aiDraft is not null)
        {
            aiDraft.GeneratedAtUtc = row.AiDraftGeneratedAtUtc;
            aiDraft.GeneratedByPersonId = row.AiDraftGeneratedByPersonId;
            aiDraft.GeneratedByPersonName = row.AiDraftGeneratedByPersonId is Guid generatedBy
                ? await _dbContext.Set<Person>().AsNoTracking()
                    .Where(p => p.PersonId == generatedBy).Select(p => p.Email).SingleOrDefaultAsync(cancellationToken)
                : null;
            await EnrichAiDraftLearningSourcesAsync(row, aiDraft, cancellationToken);
        }

        var initiativeId = await _dbContext.Set<ChangeNarrativeVersion>()
            .AsNoTracking()
            .Where(x => x.ChangeNarrativeVersionId == row.NarrativeVersionId)
            .Select(x => x.InitiativeId)
            .SingleAsync(cancellationToken);
        var approvedImpactSources = await _dbContext.Set<ProjectRoleImpact>()
            .AsNoTracking()
            .Where(x => x.JobRoleId == row.JobRoleId
                && x.StatusCode == ProjectRoleImpactStatusCode.Approved
                && !x.GapAnalysis.IsDeleted
                && x.GapAnalysis.ProjectActionItem.Milestone.InitiativeId == initiativeId)
            .Select(x => new
            {
                x.ProjectRoleImpactId,
                MilestoneId = x.GapAnalysis.ProjectActionItem.MilestoneId,
                MilestoneName = x.GapAnalysis.ProjectActionItem.Milestone.Name,
                SourceType = x.GapAnalysis.ProjectActionItem.RelatedChangeImpact != null
                    ? x.GapAnalysis.ProjectActionItem.RelatedChangeImpact.ChangeScope.ScopeType.Code
                    : "ROLE",
                ScopeReferenceId = x.GapAnalysis.ProjectActionItem.RelatedChangeImpact != null
                    ? x.GapAnalysis.ProjectActionItem.RelatedChangeImpact.ChangeScope.ReferenceId
                    : null,
            })
            .ToListAsync(cancellationToken);
        var sourceProcessNames = await _dbContext.Set<ProcessDocumentRecord>()
            .AsNoTracking()
            .Where(x => approvedImpactSources.Select(s => s.ScopeReferenceId)
                .Where(id => id != null).Select(id => id!.Value).Contains(x.ProcessDocumentId))
            .ToDictionaryAsync(x => x.ProcessDocumentId, x => x.Title, cancellationToken);
        var resolvedImpactSources = approvedImpactSources.Select(x => new RoleCardApprovedImpactSource
        {
            ProjectRoleImpactId = x.ProjectRoleImpactId,
            MilestoneId = x.MilestoneId,
            MilestoneName = x.MilestoneName,
            SourceType = x.SourceType,
            SourceName = x.ScopeReferenceId is Guid id && sourceProcessNames.TryGetValue(id, out var name)
                ? name
                : string.Empty,
        }).ToList();

        var behaviors = await _dbContext.Set<TargetBehavior>()
            .AsNoTracking()
            .Where(x => x.NarrativeVersionId == row.NarrativeVersionId && x.ActorRoleId == row.JobRoleId && !x.IsDeleted)
            .Select(x => new RoleCardBehaviorSummary
            {
                TargetBehaviorId = x.TargetBehaviorId,
                BehaviorCode = x.BehaviorCode,
                BehaviorStatement = x.BehaviorStatement,
                CurrentStateStatement = x.CurrentStateStatement,
                Occurrence = x.Occurrence,
                TransitionType = x.TransitionType,
                IsLeftBehind = x.IsLeftBehind,
            })
            .ToListAsync(cancellationToken);

        var behaviorIds = behaviors.Select(x => x.TargetBehaviorId).ToList();
        var activeCapabilityCounts = await _dbContext.Set<CapabilityExpectedAction>()
            .AsNoTracking()
            .Where(x => behaviorIds.Contains(x.TargetBehaviorId)
                && x.Capability.Status == CapabilityStatus.Active)
            .GroupBy(x => x.TargetBehaviorId)
            .Select(x => new { TargetBehaviorId = x.Key, Count = x.Count() })
            .ToDictionaryAsync(x => x.TargetBehaviorId, x => x.Count, cancellationToken);
        foreach (var behavior in behaviors)
        {
            behavior.ActiveCapabilityCount = activeCapabilityCounts.GetValueOrDefault(behavior.TargetBehaviorId);
        }

        var tomorrowImpactIds = behaviors
            .Where(b => b.Occurrence == TargetBehaviorOccurrenceType.Tomorrow || b.Occurrence == TargetBehaviorOccurrenceType.Both)
            .Select(b => b.TargetBehaviorId)
            .ToList();

        // "What changed" overview: every distinct scope element (Process, Policy,
        // Technology, Organization, Department, Role, Location, Population) tied
        // to ANY of this role's behaviors (Today or Tomorrow) — a live pointer
        // (ChangeScopeId / ReferenceId) into the Scope &amp; Behavior data, never a
        // copied snapshot, so if the Scope is edited later the Role Card reflects
        // it automatically on next read.
        var allImpactScopes = await _dbContext.Set<TargetBehavior>()
            .AsNoTracking()
            .Where(x => x.NarrativeVersionId == row.NarrativeVersionId && x.ActorRoleId == row.JobRoleId
                && !x.IsDeleted && x.RelatedImpactId != null)
            .Select(x => x.RelatedImpact!.ChangeScope)
            .Where(s => !s.IsDeleted)
            .Select(s => new
            {
                s.ChangeScopeId,
                ScopeTypeCode = s.ScopeType.Code,
                ScopeTypeName = s.ScopeType.Name,
                s.ReferenceId,
                s.ScopeStatement,
                s.CurrentStateStatement,
            })
            .Distinct()
            .ToListAsync(cancellationToken);

        var processReferenceIds = allImpactScopes.Where(s => s.ScopeTypeCode is ScopeTypeCode.Process or ScopeTypeCode.Policy && s.ReferenceId != null).Select(s => s.ReferenceId!.Value).ToList();
        var processNames = await _dbContext.Set<ProcessDocumentRecord>()
            .AsNoTracking().Where(p => processReferenceIds.Contains(p.ProcessDocumentId))
            .ToDictionaryAsync(p => p.ProcessDocumentId, p => p.Title, cancellationToken);

        var technologyReferenceIds = allImpactScopes.Where(s => s.ScopeTypeCode == ScopeTypeCode.Technology && s.ReferenceId != null).Select(s => s.ReferenceId!.Value).ToList();
        var technologyNames = await _dbContext.Set<TechnologyApplication>()
            .AsNoTracking().Where(t => technologyReferenceIds.Contains(t.TechnologyApplicationId))
            .ToDictionaryAsync(t => t.TechnologyApplicationId, t => t.Name, cancellationToken);

        var departmentReferenceIds = allImpactScopes.Where(s => s.ScopeTypeCode == ScopeTypeCode.Department && s.ReferenceId != null).Select(s => s.ReferenceId!.Value).ToList();
        var departmentNames = await _dbContext.Set<Department>()
            .AsNoTracking().Where(d => departmentReferenceIds.Contains(d.DepartmentId))
            .ToDictionaryAsync(d => d.DepartmentId, d => d.Name, cancellationToken);

        var roleReferenceIds = allImpactScopes.Where(s => s.ScopeTypeCode == ScopeTypeCode.Role && s.ReferenceId != null).Select(s => s.ReferenceId!.Value).ToList();
        var roleNames = await _dbContext.Set<JobRole>()
            .AsNoTracking().Where(r => roleReferenceIds.Contains(r.JobRoleId))
            .ToDictionaryAsync(r => r.JobRoleId, r => r.Title, cancellationToken);

        string? ResolveReferenceName(string scopeTypeCode, Guid? referenceId) => scopeTypeCode switch
        {
            ScopeTypeCode.Process or ScopeTypeCode.Policy => referenceId != null && processNames.TryGetValue(referenceId.Value, out var pName) ? pName : null,
            ScopeTypeCode.Technology => referenceId != null && technologyNames.TryGetValue(referenceId.Value, out var tName) ? tName : null,
            ScopeTypeCode.Department => referenceId != null && departmentNames.TryGetValue(referenceId.Value, out var dName) ? dName : null,
            ScopeTypeCode.Role => referenceId != null && roleNames.TryGetValue(referenceId.Value, out var rName) ? rName : null,
            _ => null,
        };

        // Today/Tomorrow narrative: Process/Policy scope elements behind this
        // role's Tomorrow behaviors specifically, each exposed by ChangeScopeId
        // (the pointer) plus the resolved document name — read live, not copied.
        var tomorrowScopeIds = await _dbContext.Set<TargetBehavior>()
            .AsNoTracking()
            .Where(x => tomorrowImpactIds.Contains(x.TargetBehaviorId) && x.RelatedImpactId != null)
            .Select(x => x.RelatedImpact!.ChangeScopeId)
            .Distinct()
            .ToListAsync(cancellationToken);
        var relatedScopes = allImpactScopes
            .Where(s => tomorrowScopeIds.Contains(s.ChangeScopeId) && (s.ScopeTypeCode == ScopeTypeCode.Process || s.ScopeTypeCode == ScopeTypeCode.Policy))
            .Select(s => new RoleCardScopeSummary
            {
                ChangeScopeId = s.ChangeScopeId,
                ScopeTypeCode = s.ScopeTypeCode,
                ScopeTypeName = s.ScopeTypeName,
                CurrentStateStatement = s.CurrentStateStatement,
                FutureStateStatement = s.ScopeStatement,
                ProcessName = ResolveReferenceName(s.ScopeTypeCode, s.ReferenceId),
            })
            .ToList();

        var whatChanged = allImpactScopes
            .Select(s => new RoleCardWhatChangedItem
            {
                ScopeTypeCode = s.ScopeTypeCode,
                ScopeTypeName = s.ScopeTypeName,
                ReferenceName = ResolveReferenceName(s.ScopeTypeCode, s.ReferenceId),
            })
            .GroupBy(x => (x.ScopeTypeCode, x.ReferenceName))
            .Select(g => g.First())
            .ToList();

        // Tomorrow narrative enrichment: only Accepted impacts behind this role's
        // Tomorrow behaviors, regardless of whether their scope is Process/Policy
        // (an impact can also come from a Role/Technology/etc. scope element).
        var acceptedImpactStatements = await _dbContext.Set<TargetBehavior>()
            .AsNoTracking()
            .Where(x => tomorrowImpactIds.Contains(x.TargetBehaviorId) && x.RelatedImpactId != null)
            .Select(x => x.RelatedImpact!)
            .Where(i => !i.IsDeleted && i.ReviewStatus == ChangeImpactReviewStatus.Accepted)
            .Select(i => i.ImpactStatement)
            .Distinct()
            .ToListAsync(cancellationToken);

        var peopleAffectedCount = await _dbContext.Set<Person>()
            .AsNoTracking()
            .CountAsync(p => p.JobRoleId == row.JobRoleId, cancellationToken);

        // "What the business expects to get": a live pointer selection, not a
        // blanket copy of every approved metric — the reviewer picks which of
        // the initiative's approved Success Metrics apply to this specific role
        // from the combo (see RoleCardOutcomeMetric), and we re-read the metric's
        // current wording/target here on every request.
        var availableOutcomeMetrics = await _dbContext.Set<OutcomeMetric>()
            .AsNoTracking()
            .Where(m => m.NarrativeVersionId == row.NarrativeVersionId
                && !m.IsDeleted)
            .OrderBy(m => m.OutcomeCode)
            .Select(m => new RoleCardOutcomeMetricOption
            {
                OutcomeMetricId = m.OutcomeMetricId,
                OutcomeCode = m.OutcomeCode,
                MetricName = m.MetricName,
                OutcomeStatement = m.OutcomeStatement,
            })
            .ToListAsync(cancellationToken);

        var selectedSuccessMetrics = await _dbContext.Set<RoleCardOutcomeMetric>()
            .AsNoTracking()
            .Where(x => x.RoleCardId == roleCardId)
            .Select(x => new
            {
                x.RoleCardOutcomeMetricId,
                x.OutcomeMetricId,
                x.OutcomeMetric.OutcomeCode,
                x.OutcomeMetric.MetricName,
                x.OutcomeMetric.OutcomeStatement,
                RelatedImpactStatement = x.OutcomeMetric.RelatedChangeImpact != null
                    ? x.OutcomeMetric.RelatedChangeImpact.ImpactStatement
                    : null,
                RelatedScopeStatement = x.OutcomeMetric.RelatedChangeImpact != null
                    ? (x.OutcomeMetric.RelatedChangeImpact.ChangeScope.CurrentStateStatement != null
                        ? x.OutcomeMetric.RelatedChangeImpact.ChangeScope.CurrentStateStatement + " -> " + x.OutcomeMetric.RelatedChangeImpact.ChangeScope.ScopeStatement
                        : x.OutcomeMetric.RelatedChangeImpact.ChangeScope.ScopeStatement)
                    : null,
            })
            .OrderBy(x => x.OutcomeCode)
            .ToListAsync(cancellationToken);
        var selectedMetricIds = selectedSuccessMetrics.Select(x => x.OutcomeMetricId).ToHashSet();

        var automaticSuccessMetrics = await _dbContext.Set<OutcomeMetric>()
            .AsNoTracking()
            .Where(m => m.NarrativeVersionId == row.NarrativeVersionId &&
                        !m.IsDeleted &&
                        m.RelatedChangeImpact != null &&
                        m.RelatedChangeImpact.ChangeScope.ScopeType.Code == ScopeTypeCode.Role &&
                        m.RelatedChangeImpact.ChangeScope.ReferenceId == row.JobRoleId)
            .Select(m => new
            {
                m.OutcomeMetricId,
                m.OutcomeCode,
                m.MetricName,
                m.OutcomeStatement,
                RelatedImpactStatement = m.RelatedChangeImpact!.ImpactStatement,
                RelatedScopeStatement = m.RelatedChangeImpact.ChangeScope.CurrentStateStatement != null
                    ? m.RelatedChangeImpact.ChangeScope.CurrentStateStatement + " -> " + m.RelatedChangeImpact.ChangeScope.ScopeStatement
                    : m.RelatedChangeImpact.ChangeScope.ScopeStatement,
            })
            .ToListAsync(cancellationToken);
        var successMetrics = automaticSuccessMetrics
            .Where(x => !selectedMetricIds.Contains(x.OutcomeMetricId))
            .Select(x => new RoleCardOutcomeMetricSummary
            {
                RoleCardOutcomeMetricId = Guid.Empty,
                OutcomeMetricId = x.OutcomeMetricId,
                OutcomeCode = x.OutcomeCode,
                MetricName = x.MetricName,
                OutcomeStatement = x.OutcomeStatement,
                RelatedImpactStatement = x.RelatedImpactStatement,
                RelatedScopeStatement = x.RelatedScopeStatement,
            })
            .Concat(selectedSuccessMetrics.Select(x => new RoleCardOutcomeMetricSummary
            {
                RoleCardOutcomeMetricId = x.RoleCardOutcomeMetricId,
                OutcomeMetricId = x.OutcomeMetricId,
                OutcomeCode = x.OutcomeCode,
                MetricName = x.MetricName,
                OutcomeStatement = x.OutcomeStatement,
                RelatedImpactStatement = x.RelatedImpactStatement,
                RelatedScopeStatement = x.RelatedScopeStatement,
            }))
            .OrderBy(x => x.OutcomeCode)
            .ToList();

        var assignments = await _dbContext.Set<RoleCardPersonAssignment>()
            .AsNoTracking()
            .Where(x => x.RoleCardId == roleCardId)
            .OrderByDescending(x => x.IsActive)
            .ThenBy(x => x.TenureStartUtc)
            .Select(x => new
            {
                x.RoleCardPersonAssignmentId,
                x.PersonId,
                x.TenureStartUtc,
                x.EndedAtUtc,
                x.IsActive,
                DisplayName = _dbContext.Set<PersonProfile>()
                    .Where(p => p.PersonId == x.PersonId)
                    .Select(p => p.DisplayName)
                    .FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);

        var assignmentIds = assignments.Select(a => a.RoleCardPersonAssignmentId).ToList();
        var progressRows = await _dbContext.Set<RoleCardPersonProgress>()
            .AsNoTracking()
            .Where(x => assignmentIds.Contains(x.RoleCardPersonAssignmentId))
            .ToListAsync(cancellationToken);

        return new RoleCardResponse
        {
            RoleCardId = row.RoleCardId,
            TenantId = row.TenantId,
            NarrativeVersionId = row.NarrativeVersionId,
            JobRoleId = row.JobRoleId,
            JobRoleTitle = jobRoleTitle,
            Status = row.Status,
            Version = row.Version,
            RoleChangeSummary = row.RoleChangeSummary,
            AiDraft = aiDraft,
            HasApprovedRoleImpacts = resolvedImpactSources.Count > 0,
            ApprovedImpactSources = resolvedImpactSources,
            TodayBehaviors = behaviors.Where(b => b.Occurrence == TargetBehaviorOccurrenceType.Today || b.Occurrence == TargetBehaviorOccurrenceType.Both).ToList(),
            TomorrowBehaviors = behaviors.Where(b => b.Occurrence == TargetBehaviorOccurrenceType.Tomorrow || b.Occurrence == TargetBehaviorOccurrenceType.Both).ToList(),
            RelatedScopes = relatedScopes,
            WhatChanged = whatChanged,
            AcceptedImpactStatements = acceptedImpactStatements,
            ExpectedActions = behaviors.Where(b => b.Occurrence == TargetBehaviorOccurrenceType.Tomorrow || b.Occurrence == TargetBehaviorOccurrenceType.Both).ToList(),
            LeftBehindBehaviors = behaviors.Where(b => b.Occurrence == TargetBehaviorOccurrenceType.Today && b.IsLeftBehind).ToList(),
            PeopleAffectedCount = peopleAffectedCount,
            AvailableOutcomeMetrics = availableOutcomeMetrics,
            SuccessMetrics = successMetrics,
            Assignments = assignments.Select(a => new RoleCardAssignmentResponse
            {
                RoleCardPersonAssignmentId = a.RoleCardPersonAssignmentId,
                PersonId = a.PersonId,
                PersonDisplayName = a.DisplayName,
                TenureStartUtc = a.TenureStartUtc,
                EndedAtUtc = a.EndedAtUtc,
                IsActive = a.IsActive,
                Progress = progressRows
                    .Where(p => p.RoleCardPersonAssignmentId == a.RoleCardPersonAssignmentId)
                    .Select(p => new RoleCardPersonProgressResponse
                    {
                        RoleCardPersonProgressId = p.RoleCardPersonProgressId,
                        TargetBehaviorId = p.TargetBehaviorId,
                        Status = p.Status,
                        CompletedAtUtc = p.CompletedAtUtc,
                    })
                    .ToList(),
            }).ToList(),
            CreatedAtUtc = row.CreatedAtUtc,
            UpdatedAtUtc = row.UpdatedAtUtc,
        };
    }

    public async Task<RoleCardResponse> CreateAsync(
        Guid initiativeId,
        SaveRoleCardRequest request,
        Guid actingPersonId,
        CancellationToken cancellationToken = default)
    {
        var initiative = await _dbContext.Set<TransformationInitiative>()
            .SingleOrDefaultAsync(x => x.InitiativeId == initiativeId && !x.IsDeleted, cancellationToken)
            ?? throw new InvalidOperationException($"Initiative {initiativeId} was not found.");

        var activeNarrativeVersionId =
            initiative.CurrentDraftNarrativeVersionId ??
            initiative.CurrentApprovedNarrativeVersionId;
        if (activeNarrativeVersionId is null)
        {
            activeNarrativeVersionId = await _dbContext.Set<ChangeNarrativeVersion>()
                .Where(x => x.InitiativeId == initiativeId && !x.IsDeleted)
                .OrderByDescending(x => x.VersionNumber)
                .Select(x => (Guid?)x.ChangeNarrativeVersionId)
                .FirstOrDefaultAsync(cancellationToken);
        }
        if (activeNarrativeVersionId is null)
        {
            throw new InvalidOperationException("Save the Narrative step before adding Role Cards.");
        }

        var narrativeVersionId = activeNarrativeVersionId.Value;

        var jobRoleExists = await _dbContext.Set<JobRole>().AnyAsync(x => x.JobRoleId == request.JobRoleId, cancellationToken);
        if (!jobRoleExists)
        {
            throw new InvalidOperationException($"JobRole {request.JobRoleId} was not found.");
        }

        var cardInUse = await _dbContext.Set<RoleCard>()
            .AnyAsync(x => x.NarrativeVersionId == narrativeVersionId && x.JobRoleId == request.JobRoleId && !x.IsDeleted, cancellationToken);
        if (cardInUse)
        {
            throw new InvalidOperationException("A Role Card already exists for this role in this narrative version.");
        }

        ValidateStatus(request.Status);

        var now = DateTime.UtcNow;
        var correlationId = Guid.NewGuid();
        var row = new RoleCard
        {
            RoleCardId = Guid.NewGuid(),
            TenantId = initiative.TenantId,
            NarrativeVersionId = narrativeVersionId,
            JobRoleId = request.JobRoleId,
            Status = string.IsNullOrWhiteSpace(request.Status) ? RoleCardStatus.Draft : request.Status,
            Version = 1,
            RoleChangeSummary = NullIfBlank(request.RoleChangeSummary),
            CreatedAtUtc = now,
            CreatedByPersonId = actingPersonId,
            UpdatedAtUtc = now,
            UpdatedByPersonId = actingPersonId,
            CorrelationId = correlationId,
            IsDeleted = false,
        };

        _dbContext.Add(row);
        _dbContext.Add(BuildAuditEvent(
            initiative.TenantId, correlationId, actingPersonId, row.RoleCardId,
            AuditOperationCode.Create, beforeValuesJson: null, SerializeSnapshot(row), now));

        await _dbContext.SaveChangesAsync(cancellationToken);
        return (await GetByIdAsync(row.RoleCardId, cancellationToken))!;
    }

    /// <summary>Creates or refreshes one Draft Role Card per Job Role from
    /// approved execution-time role impacts. Publish cards are never overwritten.
    /// No Today/Tomorrow or expected actions are invented by this operation.</summary>
    public async Task<SyncRoleCardsFromImpactsResponse> SyncFromApprovedRoleImpactsAsync(
        Guid initiativeId,
        Guid actingPersonId,
        CancellationToken cancellationToken = default)
    {
        var initiative = await _dbContext.Set<TransformationInitiative>()
            .SingleOrDefaultAsync(x => x.InitiativeId == initiativeId && !x.IsDeleted, cancellationToken)
            ?? throw new InvalidOperationException($"Initiative {initiativeId} was not found.");
        var narrativeVersionId = initiative.CurrentDraftNarrativeVersionId ?? initiative.CurrentApprovedNarrativeVersionId;
        if (narrativeVersionId is null)
        {
            throw new InvalidOperationException("A narrative version is required before creating Role Cards.");
        }

        var approved = await _dbContext.Set<ProjectRoleImpact>()
            .AsNoTracking()
            .Where(x => x.StatusCode == ProjectRoleImpactStatusCode.Approved
                && x.JobRoleId != null
                && !x.GapAnalysis.IsDeleted
                && x.GapAnalysis.ProjectActionItem.Milestone.InitiativeId == initiativeId
                && !x.GapAnalysis.ProjectActionItem.IsDeleted
                && !x.GapAnalysis.ProjectActionItem.Milestone.IsDeleted)
            .Select(x => new
            {
                JobRoleId = x.JobRoleId!.Value,
                x.RoleName,
                x.ImpactSummary,
                x.WhyItMatters,
            })
            .ToListAsync(cancellationToken);

        if (approved.Count == 0)
        {
            throw new InvalidOperationException("Approve at least one impacted role before creating Role Cards.");
        }

        var roles = approved.GroupBy(x => x.JobRoleId);
        var roleIds = roles.Select(x => x.Key).ToList();
        var existing = await _dbContext.Set<RoleCard>()
            .Where(x => x.NarrativeVersionId == narrativeVersionId && roleIds.Contains(x.JobRoleId) && !x.IsDeleted)
            .ToListAsync(cancellationToken);
        var existingByRole = existing.ToDictionary(x => x.JobRoleId);
        var now = DateTime.UtcNow;
        var created = 0;
        var updated = 0;

        foreach (var group in roles)
        {
            var summary = string.Join(Environment.NewLine + Environment.NewLine, group.Select(x =>
                $"{x.ImpactSummary.Trim()}{Environment.NewLine}Why it matters: {x.WhyItMatters.Trim()}"));
            if (existingByRole.TryGetValue(group.Key, out var card))
            {
                if (card.Status == RoleCardStatus.Draft && card.RoleChangeSummary != summary)
                {
                    card.RoleChangeSummary = summary;
                    card.Version++;
                    card.UpdatedAtUtc = now;
                    card.UpdatedByPersonId = actingPersonId;
                    updated++;
                }
                continue;
            }

            _dbContext.Add(new RoleCard
            {
                RoleCardId = Guid.NewGuid(),
                TenantId = initiative.TenantId,
                NarrativeVersionId = narrativeVersionId.Value,
                JobRoleId = group.Key,
                Status = RoleCardStatus.Draft,
                RoleChangeSummary = summary,
                CreatedAtUtc = now,
                CreatedByPersonId = actingPersonId,
                UpdatedAtUtc = now,
                UpdatedByPersonId = actingPersonId,
                CorrelationId = Guid.NewGuid(),
                IsDeleted = false,
            });
            created++;
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        var cards = (await ListByInitiativeAsync(initiativeId, cancellationToken))
            .Where(x => roleIds.Contains(x.JobRoleId))
            .ToList();
        return new SyncRoleCardsFromImpactsResponse
        {
            CreatedCount = created,
            UpdatedCount = updated,
            RoleCards = cards,
        };
    }

    public async Task<RoleCardResponse> UpdateAsync(
        Guid roleCardId,
        SaveRoleCardRequest request,
        Guid actingPersonId,
        CancellationToken cancellationToken = default)
    {
        ValidateStatus(request.Status);

        var row = await _dbContext.Set<RoleCard>()
            .SingleOrDefaultAsync(x => x.RoleCardId == roleCardId && !x.IsDeleted, cancellationToken)
            ?? throw new InvalidOperationException($"RoleCard {roleCardId} was not found.");

        var beforeJson = SerializeSnapshot(row);
        var now = DateTime.UtcNow;

        var normalizedSummary = NullIfBlank(request.RoleChangeSummary);
        var contentChanged = row.RoleChangeSummary != normalizedSummary;
        row.RoleChangeSummary = normalizedSummary;
        if (!string.IsNullOrWhiteSpace(request.Status)) row.Status = request.Status;
        if (contentChanged || !string.IsNullOrWhiteSpace(request.Status))
            row.Version++;
        row.UpdatedAtUtc = now;
        row.UpdatedByPersonId = actingPersonId;

        _dbContext.Add(BuildAuditEvent(
            row.TenantId, row.CorrelationId, actingPersonId, row.RoleCardId,
            AuditOperationCode.Update, beforeJson, SerializeSnapshot(row), now));

        await _dbContext.SaveChangesAsync(cancellationToken);
        return (await GetByIdAsync(row.RoleCardId, cancellationToken))!;
    }

    public async Task<RoleCardResponse> GenerateAiDraftAsync(
        Guid roleCardId, string language, Guid actingPersonId, CancellationToken cancellationToken = default)
    {
        var row = await _dbContext.Set<RoleCard>()
            .SingleOrDefaultAsync(x => x.RoleCardId == roleCardId && !x.IsDeleted, cancellationToken)
            ?? throw new InvalidOperationException($"RoleCard {roleCardId} was not found.");
        if (row.Status != RoleCardStatus.Draft)
            throw new InvalidOperationException("AI drafts can only be generated for Draft Role Cards.");

        var initiativeId = await _dbContext.Set<RoleCard>()
            .Where(x => x.RoleCardId == roleCardId)
            .Select(x => x.NarrativeVersion.InitiativeId)
            .SingleAsync(cancellationToken);
        var hasApprovedImpacts = await _dbContext.Set<ProjectRoleImpact>()
            .AnyAsync(x => x.JobRoleId == row.JobRoleId
                && x.StatusCode == ProjectRoleImpactStatusCode.Approved
                && !x.GapAnalysis.IsDeleted
                && x.GapAnalysis.ProjectActionItem.Milestone.InitiativeId == initiativeId,
                cancellationToken);
        if (!hasApprovedImpacts)
            throw new InvalidOperationException("Approve at least one role impact before generating the Role Card draft.");

        if (!_roleCardDraftAgent.IsConfigured)
            throw new InvalidOperationException("The Role Card Draft agent is not configured.");

        var proposal = await _roleCardDraftAgent.DraftAsync(initiativeId, row.JobRoleId, language, cancellationToken);
        var validTopics = await _dbContext.Set<ProjectRoleImpact>()
            .AsNoTracking()
            .Where(x => x.JobRoleId == row.JobRoleId
                && x.StatusCode == ProjectRoleImpactStatusCode.Approved
                && x.GapAnalysis.ProjectActionItem.Milestone.InitiativeId == initiativeId)
            .Select(x => x.RelatedChangeTopicsJson)
            .ToListAsync(cancellationToken);
        var topicSet = validTopics
            .SelectMany(json => System.Text.Json.JsonSerializer.Deserialize<List<string>>(json) ?? [])
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var action in proposal.ExpectedActions)
        {
            action.RelatedChangeTopics = action.RelatedChangeTopics
                .Where(topicSet.Contains).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (action.CoverageStatus is not ("Covered" or "Partial" or "Missing"))
                action.CoverageStatus = "Missing";
            if (action.LearningUpdates.Count > 0 && action.SuggestedCapabilityIds.Count == 0)
                action.CoverageStatus = "Partial";
        }

        row.AiDraftJson = System.Text.Json.JsonSerializer.Serialize(new RoleCardAiDraft
        {
            ChangeSummary = proposal.ChangeSummary,
            LearningUpdates = proposal.LearningUpdates.Select(u => new RoleCardLearningUpdate
            {
                MilestoneId = u.MilestoneId,
                MilestoneName = u.MilestoneName,
                SourceType = u.SourceType,
                SourceName = u.SourceName,
                StudioDocumentId = u.StudioDocumentId,
                Action = u.Action,
                Title = u.Title,
                RelatedChangeTopics = u.RelatedChangeTopics,
            }).ToList(),
            NewLearningCount = proposal.LearningUpdates.Count(x => x.Action == "New"),
            ModifiedLearningCount = proposal.LearningUpdates.Count(x => x.Action == "Modified"),
            RemovedLearningCount = proposal.LearningUpdates.Count(x => x.Action == "Removed"),
            Today = proposal.Today,
            Tomorrow = proposal.Tomorrow,
            ExpectedActions = proposal.ExpectedActions.Select(x => new RoleCardAiDraftAction
            {
                ActionStatement = x.ActionStatement,
                ExpectedEvidence = x.ExpectedEvidence,
                RelatedChangeTopics = x.RelatedChangeTopics,
                SuggestedCapabilityIds = x.SuggestedCapabilityIds,
                SuggestedEngramTitles = x.SuggestedEngramTitles,
                LearningUpdates = x.LearningUpdates.Select(u => new RoleCardLearningUpdate
                {
                    MilestoneId = u.MilestoneId,
                    MilestoneName = u.MilestoneName,
                    SourceType = u.SourceType,
                    SourceName = u.SourceName,
                    StudioDocumentId = u.StudioDocumentId,
                    Action = u.Action,
                    Title = u.Title,
                    RelatedChangeTopics = u.RelatedChangeTopics,
                }).ToList(),
                CoverageStatus = x.CoverageStatus,
            }).ToList(),
            MissingInformation = proposal.MissingInformation,
        });
        row.Version++;
        row.AiDraftGeneratedAtUtc = DateTime.UtcNow;
        row.AiDraftGeneratedByPersonId = actingPersonId;
        row.UpdatedAtUtc = DateTime.UtcNow;
        row.UpdatedByPersonId = actingPersonId;
        await _dbContext.SaveChangesAsync(cancellationToken);
        return (await GetByIdAsync(roleCardId, cancellationToken))!;
    }

    private async Task EnrichAiDraftLearningSourcesAsync(
        RoleCard card,
        RoleCardAiDraft draft,
        CancellationToken cancellationToken)
    {
        if (draft.LearningUpdates.All(x =>
                !string.IsNullOrWhiteSpace(x.MilestoneName) && !string.IsNullOrWhiteSpace(x.SourceName)))
            return;

        var initiativeId = await _dbContext.Set<ChangeNarrativeVersion>()
            .AsNoTracking()
            .Where(x => x.ChangeNarrativeVersionId == card.NarrativeVersionId)
            .Select(x => x.InitiativeId)
            .SingleAsync(cancellationToken);
        var sources = await _dbContext.Set<ProjectRoleImpact>()
            .AsNoTracking()
            .Where(x => x.JobRoleId == card.JobRoleId
                && x.StatusCode == ProjectRoleImpactStatusCode.Approved
                && !x.GapAnalysis.IsDeleted
                && x.GapAnalysis.ProjectActionItem.Milestone.InitiativeId == initiativeId
                && x.GapAnalysis.ProjectActionItem.RelatedChangeImpact != null
                && x.GapAnalysis.ProjectActionItem.RelatedChangeImpact.ChangeScope.ReferenceId != null)
            .Select(x => new
            {
                MilestoneId = x.GapAnalysis.ProjectActionItem.MilestoneId,
                MilestoneName = x.GapAnalysis.ProjectActionItem.Milestone.Name,
                ProcessId = x.GapAnalysis.ProjectActionItem.RelatedChangeImpact!.ChangeScope.ReferenceId!.Value,
                SourceType = x.GapAnalysis.ProjectActionItem.RelatedChangeImpact.ChangeScope.ScopeType.Code,
            })
            .Distinct()
            .ToListAsync(cancellationToken);
        var processIds = sources.Select(x => x.ProcessId).Distinct().ToList();
        var processes = await _dbContext.Set<ProcessDocumentRecord>()
            .AsNoTracking()
            .Where(x => processIds.Contains(x.ProcessDocumentId))
            .Select(x => new { x.ProcessDocumentId, x.Title, x.GapRestructureProposalJson, x.StudioDocumentId })
            .ToListAsync(cancellationToken);

        foreach (var update in draft.LearningUpdates)
        {
            if (!string.IsNullOrWhiteSpace(update.SourceName) && !string.IsNullOrWhiteSpace(update.MilestoneName))
                continue;
            var source = sources.FirstOrDefault(candidate =>
            {
                var process = processes.FirstOrDefault(p => p.ProcessDocumentId == candidate.ProcessId);
                if (process?.GapRestructureProposalJson is null) return false;
                var proposal = System.Text.Json.JsonSerializer.Deserialize<
                    HumanOS.Agents.Studio.EngramGapRestructureResponse>(process.GapRestructureProposalJson);
                return proposal?.Items.Any(item =>
                    item.Action == update.Action && item.Title == update.Title) == true;
            }) ?? sources.FirstOrDefault();
            if (source is null) continue;
            update.MilestoneId = source.MilestoneId;
            update.MilestoneName = source.MilestoneName;
            update.SourceType = source.SourceType;
            update.SourceName = processes.FirstOrDefault(x => x.ProcessDocumentId == source.ProcessId)?.Title ?? source.SourceType;
            update.StudioDocumentId = processes.FirstOrDefault(x => x.ProcessDocumentId == source.ProcessId)?.StudioDocumentId;
        }
    }

    public async Task DeleteAsync(Guid roleCardId, Guid actingPersonId, CancellationToken cancellationToken = default)
    {
        var row = await _dbContext.Set<RoleCard>()
            .SingleOrDefaultAsync(x => x.RoleCardId == roleCardId && !x.IsDeleted, cancellationToken)
            ?? throw new InvalidOperationException($"RoleCard {roleCardId} was not found.");

        var beforeJson = SerializeSnapshot(row);
        var now = DateTime.UtcNow;

        row.IsDeleted = true;
        row.DeletedAtUtc = now;
        row.DeletedByPersonId = actingPersonId;
        row.UpdatedAtUtc = now;
        row.UpdatedByPersonId = actingPersonId;

        _dbContext.Add(BuildAuditEvent(
            row.TenantId, row.CorrelationId, actingPersonId, row.RoleCardId,
            AuditOperationCode.Delete, beforeJson, SerializeSnapshot(row), now));

        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<RoleCardAssignmentResponse> AssignPersonAsync(
        Guid roleCardId,
        AssignPersonToRoleCardRequest request,
        Guid actingPersonId,
        CancellationToken cancellationToken = default)
    {
        var card = await _dbContext.Set<RoleCard>()
            .SingleOrDefaultAsync(x => x.RoleCardId == roleCardId && !x.IsDeleted, cancellationToken)
            ?? throw new InvalidOperationException($"RoleCard {roleCardId} was not found.");

        var personExists = await _dbContext.Set<Person>().AnyAsync(x => x.PersonId == request.PersonId, cancellationToken);
        if (!personExists)
        {
            throw new InvalidOperationException($"Person {request.PersonId} was not found.");
        }

        var alreadyActive = await _dbContext.Set<RoleCardPersonAssignment>()
            .AnyAsync(x => x.RoleCardId == roleCardId && x.PersonId == request.PersonId && x.IsActive, cancellationToken);
        if (alreadyActive)
        {
            throw new InvalidOperationException("This person is already actively assigned to this Role Card.");
        }

        var now = DateTime.UtcNow;
        var assignment = new RoleCardPersonAssignment
        {
            RoleCardPersonAssignmentId = Guid.NewGuid(),
            RoleCardId = roleCardId,
            PersonId = request.PersonId,
            TenureStartUtc = request.TenureStartUtc ?? now,
            IsActive = true,
            CreatedAt = now,
            CreatedByPersonId = actingPersonId,
            UpdatedAt = now,
        };

        _dbContext.Add(assignment);
        await _dbContext.SaveChangesAsync(cancellationToken);

        var displayName = await _dbContext.Set<PersonProfile>()
            .Where(p => p.PersonId == request.PersonId)
            .Select(p => p.DisplayName)
            .SingleOrDefaultAsync(cancellationToken);

        return new RoleCardAssignmentResponse
        {
            RoleCardPersonAssignmentId = assignment.RoleCardPersonAssignmentId,
            PersonId = assignment.PersonId,
            PersonDisplayName = displayName,
            TenureStartUtc = assignment.TenureStartUtc,
            EndedAtUtc = assignment.EndedAtUtc,
            IsActive = assignment.IsActive,
        };
    }

    public async Task UnassignPersonAsync(Guid assignmentId, CancellationToken cancellationToken = default)
    {
        var assignment = await _dbContext.Set<RoleCardPersonAssignment>()
            .SingleOrDefaultAsync(x => x.RoleCardPersonAssignmentId == assignmentId, cancellationToken)
            ?? throw new InvalidOperationException($"Role Card assignment {assignmentId} was not found.");

        var now = DateTime.UtcNow;
        assignment.IsActive = false;
        assignment.EndedAtUtc = now;
        assignment.UpdatedAt = now;

        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Selects one approved Success Metric for this Role Card's "What
    /// the business expects to get" — stores only a pointer (OutcomeMetricId),
    /// never a copy of the metric's text.</summary>
    public async Task<RoleCardOutcomeMetricSummary> SelectOutcomeMetricAsync(
        Guid roleCardId,
        SelectRoleCardOutcomeMetricRequest request,
        Guid actingPersonId,
        CancellationToken cancellationToken = default)
    {
        var card = await _dbContext.Set<RoleCard>()
            .SingleOrDefaultAsync(x => x.RoleCardId == roleCardId && !x.IsDeleted, cancellationToken)
            ?? throw new InvalidOperationException($"RoleCard {roleCardId} was not found.");

        var metric = await _dbContext.Set<OutcomeMetric>()
            .SingleOrDefaultAsync(x => x.OutcomeMetricId == request.OutcomeMetricId && !x.IsDeleted, cancellationToken)
            ?? throw new InvalidOperationException($"Outcome metric {request.OutcomeMetricId} was not found.");

        if (metric.NarrativeVersionId != card.NarrativeVersionId)
        {
            throw new InvalidOperationException("This metric does not belong to the same narrative version as the Role Card.");
        }

        var alreadySelected = await _dbContext.Set<RoleCardOutcomeMetric>()
            .AnyAsync(x => x.RoleCardId == roleCardId && x.OutcomeMetricId == request.OutcomeMetricId, cancellationToken);
        if (alreadySelected)
        {
            throw new InvalidOperationException("This metric is already selected for this Role Card.");
        }

        var row = new RoleCardOutcomeMetric
        {
            RoleCardOutcomeMetricId = Guid.NewGuid(),
            RoleCardId = roleCardId,
            OutcomeMetricId = request.OutcomeMetricId,
            CreatedAt = DateTime.UtcNow,
            CreatedByPersonId = actingPersonId,
        };

        _dbContext.Add(row);
        await _dbContext.SaveChangesAsync(cancellationToken);

        var impactInfo = metric.RelatedChangeImpactId is null
            ? null
            : await _dbContext.Set<HumanOS.EnterpriseEvolution.ChangeNarrative.Models.ChangeImpact>()
                .AsNoTracking()
                .Where(i => i.ChangeImpactId == metric.RelatedChangeImpactId)
                .Select(i => new
                {
                    i.ImpactStatement,
                    i.ChangeScope.ScopeStatement,
                    i.ChangeScope.CurrentStateStatement,
                })
                .SingleOrDefaultAsync(cancellationToken);

        return new RoleCardOutcomeMetricSummary
        {
            RoleCardOutcomeMetricId = row.RoleCardOutcomeMetricId,
            OutcomeMetricId = metric.OutcomeMetricId,
            OutcomeCode = metric.OutcomeCode,
            MetricName = metric.MetricName,
            OutcomeStatement = metric.OutcomeStatement,
            RelatedImpactStatement = impactInfo?.ImpactStatement,
            RelatedScopeStatement = impactInfo is null
                ? null
                : (impactInfo.CurrentStateStatement != null
                    ? impactInfo.CurrentStateStatement + " -> " + impactInfo.ScopeStatement
                    : impactInfo.ScopeStatement),
        };
    }

    /// <summary>Removes a Success Metric selection from a Role Card (does not
    /// delete the underlying OutcomeMetric — only the pointer/selection).</summary>
    public async Task UnselectOutcomeMetricAsync(Guid roleCardOutcomeMetricId, CancellationToken cancellationToken = default)
    {
        var row = await _dbContext.Set<RoleCardOutcomeMetric>()
            .SingleOrDefaultAsync(x => x.RoleCardOutcomeMetricId == roleCardOutcomeMetricId, cancellationToken)
            ?? throw new InvalidOperationException($"Role Card outcome metric selection {roleCardOutcomeMetricId} was not found.");

        _dbContext.Remove(row);
        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<RoleCardPersonProgressResponse> UpdateProgressAsync(
        Guid assignmentId,
        UpdateRoleCardPersonProgressRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.Status is not (RoleCardPersonProgressStatus.NotStarted or RoleCardPersonProgressStatus.InProgress or RoleCardPersonProgressStatus.Completed))
        {
            throw new InvalidOperationException("Status must be NotStarted, InProgress, or Completed.");
        }

        var assignment = await _dbContext.Set<RoleCardPersonAssignment>()
            .SingleOrDefaultAsync(x => x.RoleCardPersonAssignmentId == assignmentId, cancellationToken)
            ?? throw new InvalidOperationException($"Role Card assignment {assignmentId} was not found.");

        var behaviorBelongsToCard = await _dbContext.Set<TargetBehavior>()
            .Join(_dbContext.Set<RoleCard>(), b => b.ActorRoleId, c => c.JobRoleId, (b, c) => new { b, c })
            .AnyAsync(x => x.b.TargetBehaviorId == request.TargetBehaviorId
                && x.c.RoleCardId == assignment.RoleCardId
                && x.b.NarrativeVersionId == x.c.NarrativeVersionId
                && !x.b.IsDeleted, cancellationToken);
        if (!behaviorBelongsToCard)
        {
            throw new InvalidOperationException("TargetBehaviorId does not belong to this person's Role Card.");
        }

        var row = await _dbContext.Set<RoleCardPersonProgress>()
            .SingleOrDefaultAsync(x => x.RoleCardPersonAssignmentId == assignmentId && x.TargetBehaviorId == request.TargetBehaviorId, cancellationToken);

        var now = DateTime.UtcNow;
        if (row is null)
        {
            row = new RoleCardPersonProgress
            {
                RoleCardPersonProgressId = Guid.NewGuid(),
                RoleCardPersonAssignmentId = assignmentId,
                TargetBehaviorId = request.TargetBehaviorId,
                CreatedAt = now,
                UpdatedAt = now,
            };
            _dbContext.Add(row);
        }

        row.Status = request.Status;
        row.CompletedAtUtc = request.Status == RoleCardPersonProgressStatus.Completed ? now : null;
        row.UpdatedAt = now;

        await _dbContext.SaveChangesAsync(cancellationToken);

        return new RoleCardPersonProgressResponse
        {
            RoleCardPersonProgressId = row.RoleCardPersonProgressId,
            TargetBehaviorId = row.TargetBehaviorId,
            Status = row.Status,
            CompletedAtUtc = row.CompletedAtUtc,
        };
    }

    /*
     * Internal helpers
     */

    private async Task<Guid?> GetDraftNarrativeVersionIdAsync(Guid initiativeId, CancellationToken cancellationToken)
    {
        var initiative = await _dbContext.Set<TransformationInitiative>()
            .Where(x => x.InitiativeId == initiativeId && !x.IsDeleted)
            .Select(x => new
            {
                x.CurrentDraftNarrativeVersionId,
                x.CurrentApprovedNarrativeVersionId,
            })
            .SingleOrDefaultAsync(cancellationToken);
        if (initiative is null) return null;
        if (initiative.CurrentDraftNarrativeVersionId is Guid draftId) return draftId;
        if (initiative.CurrentApprovedNarrativeVersionId is Guid approvedId) return approvedId;
        return await _dbContext.Set<ChangeNarrativeVersion>()
            .Where(x => x.InitiativeId == initiativeId && !x.IsDeleted)
            .OrderByDescending(x => x.VersionNumber)
            .Select(x => (Guid?)x.ChangeNarrativeVersionId)
            .FirstOrDefaultAsync(cancellationToken);
    }

    private static void ValidateStatus(string? status)
    {
        if (status is null) return;
        if (status is not (RoleCardStatus.Draft or RoleCardStatus.Published or RoleCardStatus.Retired))
        {
            throw new InvalidOperationException("Status must be Draft, Published, or Retired.");
        }
    }

    private static string? NullIfBlank(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static AuditEvent BuildAuditEvent(
        Guid tenantId, Guid correlationId, Guid actingPersonId, Guid entityId,
        string operationCode, string? beforeValuesJson, string afterValuesJson, DateTime occurredAtUtc)
    {
        return new AuditEvent
        {
            AuditEventId = Guid.NewGuid(),
            TenantId = tenantId,
            CorrelationId = correlationId,
            ActorType = AuditActorType.User,
            ActorTenantUserPersonId = actingPersonId,
            EntityType = nameof(RoleCard),
            EntityId = entityId,
            OperationCode = operationCode,
            BeforeValuesJson = beforeValuesJson,
            AfterValuesJson = afterValuesJson,
            OccurredAtUtc = occurredAtUtc,
        };
    }

    private static string SerializeSnapshot(RoleCard row)
    {
        return System.Text.Json.JsonSerializer.Serialize(new
        {
            row.JobRoleId,
            row.Status,
            row.RoleChangeSummary,
            row.IsDeleted,
        });
    }
}
