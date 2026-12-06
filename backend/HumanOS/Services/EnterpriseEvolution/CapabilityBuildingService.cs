using System.Text.Json;
using HumanOS.Contracts.EnterpriseEvolution;
using HumanOS.Data;
using HumanOS.EnterpriseEvolution.Audit.Models;
using HumanOS.EnterpriseEvolution.Capabilities.Models;
using HumanOS.EnterpriseEvolution.ChangeNarrative.Models;
using HumanOS.EnterpriseEvolution.Organization.Models;
using HumanOS.EnterpriseEvolution.Transformation.Models;
using HumanOS.Models.Capabilities.Studio;
using HumanOS.Models.OrgStructure;
using Microsoft.EntityFrameworkCore;

namespace HumanOS.Services.EnterpriseEvolution;

public sealed class CapabilityBuildingService
{
    private readonly HumanOsDbContext _dbContext;

    public CapabilityBuildingService(HumanOsDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<CapabilityBuildingWorkspaceResponse> GetWorkspaceAsync(
        Guid initiativeId,
        CancellationToken cancellationToken = default)
    {
        var initiative = await GetInitiativeAsync(initiativeId, cancellationToken);
        var narrativeVersionId = await GetActiveNarrativeVersionIdAsync(initiative, cancellationToken);

        var expectedActions = narrativeVersionId is null
            ? []
            : await _dbContext.Set<TargetBehavior>()
                .AsNoTracking()
                .Where(x => x.NarrativeVersionId == narrativeVersionId
                    && x.ActorRoleId != null
                    && !x.IsDeleted
                    && (x.Occurrence == TargetBehaviorOccurrenceType.Tomorrow
                        || x.Occurrence == TargetBehaviorOccurrenceType.Both)
                    && _dbContext.Set<RoleCard>().Any(card =>
                        card.NarrativeVersionId == narrativeVersionId
                        && card.JobRoleId == x.ActorRoleId
                        && !card.IsDeleted))
                .Join(
                    _dbContext.Set<JobRole>().AsNoTracking(),
                    x => x.ActorRoleId,
                    r => (Guid?)r.JobRoleId,
                    (x, role) => new
                    {
                        x.TargetBehaviorId,
                        x.BehaviorCode,
                        x.BehaviorStatement,
                        JobRoleId = role.JobRoleId,
                        JobRoleTitle = role.Title,
                    })
                .OrderBy(x => x.JobRoleTitle)
                .ThenBy(x => x.BehaviorCode)
                .ToListAsync(cancellationToken);

        var capabilities = await ListCapabilitiesInternalAsync(initiativeId, cancellationToken);
        var activeCapabilities = capabilities.Where(x => x.Status == CapabilityStatus.Active).ToList();
        var activeCoverageCounts = activeCapabilities
            .SelectMany(x => x.ExpectedActions.Where(e => e.IsAvailable))
            .GroupBy(x => x.TargetBehaviorId)
            .ToDictionary(x => x.Key, x => x.Count());

        var roles = expectedActions
            .GroupBy(x => new { x.JobRoleId, x.JobRoleTitle })
            .Select(g =>
            {
                var covered = g.Count(x => activeCoverageCounts.ContainsKey(x.TargetBehaviorId));
                return new
                {
                    g.Key.JobRoleId,
                    ExpectedActionCount = g.Count(),
                    CoveredCount = covered,
                };
            })
            .ToList();

        var coveredExpectedActionCount = expectedActions.Count(x => activeCoverageCounts.ContainsKey(x.TargetBehaviorId));
        var capabilityCount = activeCapabilities.Count;
        var capabilitiesWithEngram = activeCapabilities.Count(x => x.Engrams.Any(e => e.IsAvailable));

        return new CapabilityBuildingWorkspaceResponse
        {
            InitiativeId = initiativeId,
            Metrics = new CapabilityBuildingMetrics
            {
                ExpectedActionCount = expectedActions.Count,
                CoveredExpectedActionCount = coveredExpectedActionCount,
                UncoveredExpectedActionCount = expectedActions.Count - coveredExpectedActionCount,
                ConfiguredCoveragePercentage = expectedActions.Count == 0
                    ? null
                    : Math.Round((decimal)coveredExpectedActionCount / expectedActions.Count * 100m, 2),
                CapabilityCount = capabilityCount,
                CapabilitiesWithEngram = capabilitiesWithEngram,
                CapabilitiesWithoutEngram = capabilityCount - capabilitiesWithEngram,
                RoleCount = roles.Count,
                FullyCoveredRoleCount = roles.Count(x => x.CoveredCount == x.ExpectedActionCount),
                PartiallyCoveredRoleCount = roles.Count(x => x.CoveredCount > 0 && x.CoveredCount < x.ExpectedActionCount),
                UncoveredRoleCount = roles.Count(x => x.CoveredCount == 0),
            },
            ExpectedActions = expectedActions.Select(x => new CapabilityExpectedActionOption
            {
                TargetBehaviorId = x.TargetBehaviorId,
                BehaviorCode = x.BehaviorCode,
                BehaviorStatement = x.BehaviorStatement,
                JobRoleId = x.JobRoleId,
                JobRoleTitle = x.JobRoleTitle,
                IsCovered = activeCoverageCounts.ContainsKey(x.TargetBehaviorId),
                ActiveCapabilityCount = activeCoverageCounts.GetValueOrDefault(x.TargetBehaviorId),
            }).ToList(),
            Engrams = await ListEngramOptionsAsync(initiative.TenantId, cancellationToken),
            Capabilities = capabilities,
        };
    }

    public async Task<InitiativeCapabilityResponse> CreateAsync(
        Guid initiativeId,
        SaveInitiativeCapabilityRequest request,
        Guid actingPersonId,
        CancellationToken cancellationToken = default)
    {
        var initiative = await GetInitiativeAsync(initiativeId, cancellationToken);
        var now = DateTime.UtcNow;
        var status = await ValidateSaveAsync(initiative, request, actingPersonId, null, cancellationToken);
        var capability = new InitiativeCapability
        {
            InitiativeCapabilityId = Guid.NewGuid(),
            TenantId = initiative.TenantId,
            InitiativeId = initiativeId,
            Name = request.Name.Trim(),
            Description = request.Description.Trim(),
            Status = status,
            CreatedAtUtc = now,
            CreatedByPersonId = actingPersonId,
            UpdatedAtUtc = now,
            UpdatedByPersonId = actingPersonId,
            ArchivedAtUtc = status == CapabilityStatus.Archived ? now : null,
            ArchivedByPersonId = status == CapabilityStatus.Archived ? actingPersonId : null,
            CorrelationId = Guid.NewGuid(),
        };

        AddRelationships(capability, request, actingPersonId, now);
        _dbContext.Add(capability);
        _dbContext.Add(BuildAuditEvent(
            capability, actingPersonId, AuditOperationCode.Create, null, SerializeSnapshot(capability), now));
        await _dbContext.SaveChangesAsync(cancellationToken);
        return await GetCapabilityAsync(capability.InitiativeCapabilityId, cancellationToken)
            ?? throw new InvalidOperationException("The capability could not be reloaded after creation.");
    }

    public async Task<InitiativeCapabilityResponse> UpdateAsync(
        Guid capabilityId,
        SaveInitiativeCapabilityRequest request,
        Guid actingPersonId,
        CancellationToken cancellationToken = default)
    {
        var capability = await _dbContext.Set<InitiativeCapability>()
            .Include(x => x.Initiative)
            .Include(x => x.ExpectedActions)
                .ThenInclude(x => x.ExpectedAction)
            .Include(x => x.Engrams)
                .ThenInclude(x => x.Engram)
                .ThenInclude(x => x.Document)
            .SingleOrDefaultAsync(x => x.InitiativeCapabilityId == capabilityId, cancellationToken)
            ?? throw new InvalidOperationException($"Capability {capabilityId} was not found.");
        if (capability.Status == CapabilityStatus.Archived)
        {
            throw new InvalidOperationException("Restore an archived capability before editing it.");
        }

        var before = SerializeSnapshot(capability);
        var status = await ValidateSaveAsync(capability.Initiative, request, actingPersonId, capabilityId, cancellationToken);
        var now = DateTime.UtcNow;
        capability.Name = request.Name.Trim();
        capability.Description = request.Description.Trim();
        capability.Status = status;
        capability.UpdatedAtUtc = now;
        capability.UpdatedByPersonId = actingPersonId;
        capability.ArchivedAtUtc = status == CapabilityStatus.Archived ? now : null;
        capability.ArchivedByPersonId = status == CapabilityStatus.Archived ? actingPersonId : null;

        var expectedActionIds = capability.ExpectedActions
            .Where(x => x.ExpectedAction.IsDeleted
                || x.ExpectedAction.ActorRoleId is null
                || (x.ExpectedAction.Occurrence != TargetBehaviorOccurrenceType.Tomorrow
                    && x.ExpectedAction.Occurrence != TargetBehaviorOccurrenceType.Both))
            .Select(x => x.TargetBehaviorId)
            .ToList();
        var unavailableEngrams = capability.Engrams
            .Where(x => !x.Engram.Document.IsGlobal && x.Engram.Document.TenantId != capability.TenantId)
            .Select(x => new SaveCapabilityEngramLinkRequest
            {
                EngramId = x.StructuredLearningDocumentSectionId,
                RelationshipPurpose = x.RelationshipPurpose,
            })
            .ToList();

        capability.ExpectedActions.Clear();
        capability.Engrams.Clear();
        var mergedRequest = new SaveInitiativeCapabilityRequest
        {
            Name = request.Name,
            Description = request.Description,
            Status = request.Status,
            ExpectedActionIds = request.ExpectedActionIds
                .Concat(expectedActionIds)
                .Distinct()
                .ToList(),
            Engrams = request.Engrams
                .Concat(unavailableEngrams)
                .GroupBy(x => x.EngramId)
                .Select(x => x.First())
                .ToList(),
        };
        AddRelationships(capability, mergedRequest, actingPersonId, now);
        _dbContext.Add(BuildAuditEvent(
            capability, actingPersonId, AuditOperationCode.Update, before, SerializeSnapshot(capability), now));
        await _dbContext.SaveChangesAsync(cancellationToken);
        return await GetCapabilityAsync(capability.InitiativeCapabilityId, cancellationToken)
            ?? throw new InvalidOperationException("The capability could not be reloaded after update.");
    }

    public async Task<InitiativeCapabilityResponse> ArchiveAsync(
        Guid capabilityId,
        Guid actingPersonId,
        CancellationToken cancellationToken = default)
    {
        var capability = await _dbContext.Set<InitiativeCapability>()
            .SingleOrDefaultAsync(x => x.InitiativeCapabilityId == capabilityId, cancellationToken)
            ?? throw new InvalidOperationException($"Capability {capabilityId} was not found.");
        if (capability.Status == CapabilityStatus.Archived)
        {
            return await GetCapabilityAsync(capabilityId, cancellationToken)
                ?? throw new InvalidOperationException("The capability could not be loaded.");
        }

        var before = SerializeSnapshot(capability);
        var now = DateTime.UtcNow;
        capability.Status = CapabilityStatus.Archived;
        capability.ArchivedAtUtc = now;
        capability.ArchivedByPersonId = actingPersonId;
        capability.UpdatedAtUtc = now;
        capability.UpdatedByPersonId = actingPersonId;
        _dbContext.Add(BuildAuditEvent(
            capability, actingPersonId, AuditOperationCode.Update, before, SerializeSnapshot(capability), now));
        await _dbContext.SaveChangesAsync(cancellationToken);
        return (await GetCapabilityAsync(capabilityId, cancellationToken))!;
    }

    public async Task<InitiativeCapabilityResponse> RestoreAsync(
        Guid capabilityId,
        Guid actingPersonId,
        CancellationToken cancellationToken = default)
    {
        var capability = await _dbContext.Set<InitiativeCapability>()
            .Include(x => x.Initiative)
            .SingleOrDefaultAsync(x => x.InitiativeCapabilityId == capabilityId, cancellationToken)
            ?? throw new InvalidOperationException($"Capability {capabilityId} was not found.");
        if (capability.Status != CapabilityStatus.Archived)
        {
            throw new InvalidOperationException("Only archived capabilities can be restored.");
        }

        await ValidateRestoreAsync(capability, cancellationToken);
        var before = SerializeSnapshot(capability);
        var now = DateTime.UtcNow;
        capability.Status = CapabilityStatus.Active;
        capability.ArchivedAtUtc = null;
        capability.ArchivedByPersonId = null;
        capability.UpdatedAtUtc = now;
        capability.UpdatedByPersonId = actingPersonId;
        _dbContext.Add(BuildAuditEvent(
            capability, actingPersonId, AuditOperationCode.Update, before, SerializeSnapshot(capability), now));
        await _dbContext.SaveChangesAsync(cancellationToken);
        return (await GetCapabilityAsync(capabilityId, cancellationToken))!;
    }

    private async Task<List<InitiativeCapabilityResponse>> ListCapabilitiesInternalAsync(
        Guid initiativeId,
        CancellationToken cancellationToken)
    {
        var ids = await _dbContext.Set<InitiativeCapability>()
            .AsNoTracking()
            .Where(x => x.InitiativeId == initiativeId)
            .OrderBy(x => x.Status == CapabilityStatus.Archived)
            .ThenBy(x => x.Name)
            .Select(x => x.InitiativeCapabilityId)
            .ToListAsync(cancellationToken);

        var result = new List<InitiativeCapabilityResponse>(ids.Count);
        foreach (var id in ids)
        {
            var capability = await GetCapabilityAsync(id, cancellationToken);
            if (capability is not null) result.Add(capability);
        }
        return result;
    }

    private async Task<InitiativeCapabilityResponse?> GetCapabilityAsync(
        Guid capabilityId,
        CancellationToken cancellationToken)
    {
        var capability = await _dbContext.Set<InitiativeCapability>()
            .AsNoTracking()
            .SingleOrDefaultAsync(x => x.InitiativeCapabilityId == capabilityId, cancellationToken);
        if (capability is null) return null;

        var expectedActions = await _dbContext.Set<CapabilityExpectedAction>()
            .AsNoTracking()
            .Where(x => x.InitiativeCapabilityId == capabilityId)
            .Select(x => new
            {
                x.CapabilityExpectedActionId,
                x.TargetBehaviorId,
                Action = x.ExpectedAction,
                Role = x.ExpectedAction.ActorRole,
            })
            .ToListAsync(cancellationToken);

        var engrams = await _dbContext.Set<CapabilityEngram>()
            .AsNoTracking()
            .Where(x => x.InitiativeCapabilityId == capabilityId)
            .Select(x => new
            {
                x.CapabilityEngramId,
                x.StructuredLearningDocumentSectionId,
                x.RelationshipPurpose,
                x.Engram.SubchapterTitle,
                x.Engram.StructuredLearningDocumentId,
                SourceCourseTitle = x.Engram.Document.DocumentName,
                x.Engram.Document.TenantId,
                x.Engram.Document.IsGlobal,
                SupportsPractice = x.Engram.Document.IncludeWorkplaceApplicationStep && !x.Engram.IsInformationalOnly,
                StepTypes = x.Engram.Steps.Select(s => s.StepType).ToList(),
            })
            .ToListAsync(cancellationToken);

        var actionSummaries = expectedActions.Select(x => new CapabilityExpectedActionSummary
        {
            CapabilityExpectedActionId = x.CapabilityExpectedActionId,
            TargetBehaviorId = x.TargetBehaviorId,
            BehaviorCode = x.Action.BehaviorCode,
            BehaviorStatement = x.Action.BehaviorStatement,
            JobRoleId = x.Action.ActorRoleId ?? Guid.Empty,
            JobRoleTitle = x.Role?.Title ?? "Unknown role",
            IsAvailable = !x.Action.IsDeleted
                && x.Action.ActorRoleId != null
                && (x.Action.Occurrence == TargetBehaviorOccurrenceType.Tomorrow
                    || x.Action.Occurrence == TargetBehaviorOccurrenceType.Both),
        }).ToList();

        return new InitiativeCapabilityResponse
        {
            InitiativeCapabilityId = capability.InitiativeCapabilityId,
            InitiativeId = capability.InitiativeId,
            Name = capability.Name,
            Description = capability.Description,
            Status = capability.Status,
            Roles = actionSummaries
                .Where(x => x.IsAvailable)
                .GroupBy(x => new { x.JobRoleId, x.JobRoleTitle })
                .Select(g => new CapabilityRoleSummary { JobRoleId = g.Key.JobRoleId, Title = g.Key.JobRoleTitle })
                .OrderBy(x => x.Title)
                .ToList(),
            ExpectedActions = actionSummaries,
            Engrams = engrams.Select(x => new CapabilityEngramSummary
            {
                CapabilityEngramId = x.CapabilityEngramId,
                EngramId = x.StructuredLearningDocumentSectionId,
                Title = x.SubchapterTitle,
                SourceCourseId = x.StructuredLearningDocumentId,
                SourceCourseTitle = x.SourceCourseTitle,
                AvailableLearningExperiences = x.StepTypes.Select(FormatStepType)
                    .Concat(x.SupportsPractice ? ["Practice"] : [])
                    .Distinct()
                    .ToList(),
                RelationshipPurpose = x.RelationshipPurpose,
                IsAvailable = x.IsGlobal || x.TenantId == capability.TenantId,
            }).ToList(),
            CreatedAtUtc = capability.CreatedAtUtc,
            CreatedByPersonId = capability.CreatedByPersonId,
            UpdatedAtUtc = capability.UpdatedAtUtc,
            UpdatedByPersonId = capability.UpdatedByPersonId,
            ArchivedAtUtc = capability.ArchivedAtUtc,
            ArchivedByPersonId = capability.ArchivedByPersonId,
        };
    }

    private async Task<List<CapabilityEngramOption>> ListEngramOptionsAsync(
        Guid tenantId,
        CancellationToken cancellationToken)
    {
        var rows = await _dbContext.Set<StructuredLearningDocumentSection>()
            .AsNoTracking()
            .Where(x => x.Document.IsGlobal || x.Document.TenantId == tenantId)
            .Select(x => new
            {
                EngramId = x.StructuredLearningDocumentSectionId,
                Title = x.SubchapterTitle,
                x.StructuredLearningDocumentId,
                SourceCourseTitle = x.Document.DocumentName,
                SupportsPractice = x.Document.IncludeWorkplaceApplicationStep && !x.IsInformationalOnly,
                StepTypes = x.Steps.Select(s => s.StepType).ToList(),
            })
            .OrderBy(x => x.SourceCourseTitle)
            .ThenBy(x => x.Title)
            .ToListAsync(cancellationToken);

        return rows.Select(x => new CapabilityEngramOption
        {
            EngramId = x.EngramId,
            Title = x.Title,
            SourceCourseId = x.StructuredLearningDocumentId,
            SourceCourseTitle = x.SourceCourseTitle,
            AvailableLearningExperiences = x.StepTypes.Select(FormatStepType)
                .Concat(x.SupportsPractice ? ["Practice"] : [])
                .Distinct()
                .ToList(),
            IsAvailable = true,
        }).ToList();
    }

    private async Task<string> ValidateSaveAsync(
        TransformationInitiative initiative,
        SaveInitiativeCapabilityRequest request,
        Guid actingPersonId,
        Guid? capabilityId,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Name) || request.Name.Trim().Length > 200)
            throw new InvalidOperationException("Capability name is required and must be at most 200 characters.");
        if (string.IsNullOrWhiteSpace(request.Description) || request.Description.Trim().Length > 4000)
            throw new InvalidOperationException("Capability description is required and must be at most 4000 characters.");
        if (request.Status is not (CapabilityStatus.Draft or CapabilityStatus.Active))
            throw new InvalidOperationException("Status must be Draft or Active.");

        var narrativeVersionId = await GetActiveNarrativeVersionIdAsync(initiative, cancellationToken);
        var distinctActionIds = request.ExpectedActionIds.Distinct().ToList();
        var validActionCount = narrativeVersionId is null
            ? 0
            : await _dbContext.Set<TargetBehavior>()
                .CountAsync(x => distinctActionIds.Contains(x.TargetBehaviorId)
                    && x.NarrativeVersionId == narrativeVersionId
                    && x.ActorRoleId != null
                    && !x.IsDeleted
                    && (x.Occurrence == TargetBehaviorOccurrenceType.Tomorrow
                        || x.Occurrence == TargetBehaviorOccurrenceType.Both)
                    && _dbContext.Set<RoleCard>().Any(card =>
                        card.NarrativeVersionId == narrativeVersionId
                        && card.JobRoleId == x.ActorRoleId
                        && !card.IsDeleted), cancellationToken);
        if (validActionCount != distinctActionIds.Count)
            throw new InvalidOperationException("Every linked Expected Action must be active and belong to this initiative.");
        if (request.Status == CapabilityStatus.Active && distinctActionIds.Count == 0)
            throw new InvalidOperationException("An Active capability requires at least one Expected Action.");

        var requestedEngramIds = request.Engrams.Select(x => x.EngramId).Distinct().ToList();
        if (requestedEngramIds.Count != request.Engrams.Count)
            throw new InvalidOperationException("Each Engram can only be linked once.");
        if (request.Engrams.Any(x => !CapabilityEngramRelationshipPurpose.Allowed.Contains(x.RelationshipPurpose)))
            throw new InvalidOperationException("A valid relationship purpose is required for every linked Engram.");

        var availableEngramCount = requestedEngramIds.Count == 0
            ? 0
            : await _dbContext.Set<StructuredLearningDocumentSection>()
                .CountAsync(x => requestedEngramIds.Contains(x.StructuredLearningDocumentSectionId)
                    && (x.Document.IsGlobal || x.Document.TenantId == initiative.TenantId), cancellationToken);
        if (availableEngramCount != requestedEngramIds.Count)
            throw new InvalidOperationException("Every linked Engram must belong to the existing EngramsIQ catalog.");

        var duplicateName = await _dbContext.Set<InitiativeCapability>()
            .AnyAsync(x => x.InitiativeId == initiative.InitiativeId
                && x.Status != CapabilityStatus.Archived
                && x.InitiativeCapabilityId != capabilityId
                && x.Name == request.Name.Trim(), cancellationToken);
        if (duplicateName)
            throw new InvalidOperationException("An active or draft capability with this name already exists.");

        return request.Status;
    }

    private async Task ValidateRestoreAsync(
        InitiativeCapability capability,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(capability.Name) || string.IsNullOrWhiteSpace(capability.Description))
            throw new InvalidOperationException("The capability must have a valid name and description before restoration.");

        var initiative = capability.Initiative;
        var narrativeVersionId = await GetActiveNarrativeVersionIdAsync(initiative, cancellationToken);
        var hasAvailableAction = narrativeVersionId is not null && await _dbContext.Set<CapabilityExpectedAction>()
            .AnyAsync(x => x.InitiativeCapabilityId == capability.InitiativeCapabilityId
                && x.ExpectedAction.NarrativeVersionId == narrativeVersionId
                && x.ExpectedAction.ActorRoleId != null
                && !x.ExpectedAction.IsDeleted
                && (x.ExpectedAction.Occurrence == TargetBehaviorOccurrenceType.Tomorrow
                    || x.ExpectedAction.Occurrence == TargetBehaviorOccurrenceType.Both), cancellationToken);
        if (!hasAvailableAction)
            throw new InvalidOperationException("Restore requires at least one active Expected Action relationship.");
    }

    private static void AddRelationships(
        InitiativeCapability capability,
        SaveInitiativeCapabilityRequest request,
        Guid actingPersonId,
        DateTime createdAtUtc)
    {
        foreach (var actionId in request.ExpectedActionIds.Distinct())
        {
            capability.ExpectedActions.Add(new CapabilityExpectedAction
            {
                CapabilityExpectedActionId = Guid.NewGuid(),
                TargetBehaviorId = actionId,
                CreatedAtUtc = createdAtUtc,
                CreatedByPersonId = actingPersonId,
            });
        }

        foreach (var engram in request.Engrams)
        {
            capability.Engrams.Add(new CapabilityEngram
            {
                CapabilityEngramId = Guid.NewGuid(),
                StructuredLearningDocumentSectionId = engram.EngramId,
                RelationshipPurpose = engram.RelationshipPurpose,
                CreatedAtUtc = createdAtUtc,
                CreatedByPersonId = actingPersonId,
            });
        }
    }

    private async Task<TransformationInitiative> GetInitiativeAsync(
        Guid initiativeId,
        CancellationToken cancellationToken)
    {
        return await _dbContext.Set<TransformationInitiative>()
            .SingleOrDefaultAsync(x => x.InitiativeId == initiativeId && !x.IsDeleted, cancellationToken)
            ?? throw new InvalidOperationException($"Initiative {initiativeId} was not found.");
    }

    private async Task<Guid?> GetActiveNarrativeVersionIdAsync(
        TransformationInitiative initiative,
        CancellationToken cancellationToken)
    {
        if (initiative.CurrentDraftNarrativeVersionId is not null)
            return initiative.CurrentDraftNarrativeVersionId;
        if (initiative.CurrentApprovedNarrativeVersionId is not null)
            return initiative.CurrentApprovedNarrativeVersionId;

        return await _dbContext.Set<ChangeNarrativeVersion>()
            .Where(x => x.InitiativeId == initiative.InitiativeId && !x.IsDeleted)
            .OrderByDescending(x => x.VersionNumber)
            .Select(x => (Guid?)x.ChangeNarrativeVersionId)
            .FirstOrDefaultAsync(cancellationToken);
    }

    private static string FormatStepType(StructuredLearningStepType stepType) =>
        stepType switch
        {
            StructuredLearningStepType.Hypothesis => "Before You Start",
            StructuredLearningStepType.Teaching => "Learn",
            StructuredLearningStepType.ApplyYourKnowledge => "Guided Problem Solving",
            StructuredLearningStepType.DeepDive => "Guided Problem Solving",
            StructuredLearningStepType.Recall => "Recall",
            StructuredLearningStepType.Production => "In Your Role",
            StructuredLearningStepType.Assessment => "Assessment",
            _ => stepType.ToString(),
        };

    private static AuditEvent BuildAuditEvent(
        InitiativeCapability capability,
        Guid actingPersonId,
        string operationCode,
        string? beforeValuesJson,
        string afterValuesJson,
        DateTime occurredAtUtc)
    {
        return new AuditEvent
        {
            AuditEventId = Guid.NewGuid(),
            TenantId = capability.TenantId,
            CorrelationId = capability.CorrelationId,
            ActorType = AuditActorType.User,
            ActorTenantUserPersonId = actingPersonId,
            EntityType = nameof(InitiativeCapability),
            EntityId = capability.InitiativeCapabilityId,
            OperationCode = operationCode,
            BeforeValuesJson = beforeValuesJson,
            AfterValuesJson = afterValuesJson,
            OccurredAtUtc = occurredAtUtc,
        };
    }

    private static string SerializeSnapshot(InitiativeCapability capability) =>
        JsonSerializer.Serialize(new
        {
            capability.Name,
            capability.Description,
            capability.Status,
            ExpectedActionIds = capability.ExpectedActions.Select(x => x.TargetBehaviorId),
            Engrams = capability.Engrams.Select(x => new { x.StructuredLearningDocumentSectionId, x.RelationshipPurpose }),
            capability.ArchivedAtUtc,
            capability.ArchivedByPersonId,
        });
}
