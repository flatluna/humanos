using HumanOS.Contracts.EnterpriseEvolution;
using HumanOS.Data;
using HumanOS.EnterpriseEvolution.Audit.Models;
using HumanOS.EnterpriseEvolution.ChangeNarrative.Models;
using HumanOS.EnterpriseEvolution.ProjectPlanning.Models;
using HumanOS.EnterpriseEvolution.Transformation.Models;
using HumanOS.Models.OrgStructure;
using HumanOS.Models.People;
using HumanOS.Storage;
using Microsoft.EntityFrameworkCore;

namespace HumanOS.Services.EnterpriseEvolution;

/// <summary>CRUD for the Project Plan: the header fields on
/// <see cref="TransformationInitiative"/> (delivery approach, project owner, and the
/// existing ProposedStartDate/TargetEffectiveDate/BenefitRealizationDate dates),
/// plus <see cref="ProjectMilestone"/> and <see cref="ProjectActionItem"/> rows.
/// Deliberately does not touch <see cref="AdoptionPlan"/> — that is a separate,
/// design-time concept (what support a Target Behavior needs), while
/// ProjectActionItem is a timed, milestone-anchored execution task.</summary>
public sealed class ProjectPlanningService
{
    private readonly HumanOsDbContext _dbContext;
    private readonly CapabilityMaterialStorageService _materialStorage;
    private readonly IProcessDocumentStorageService _processDocumentStorage;
    private readonly HumanOS.Services.ProcessDocuments.IProcessDocumentExtractionService _documentExtraction;
    private readonly HumanOS.Agents.EnterpriseEvolution.GapAnalysisAgent _gapAnalysisAgent;

    public ProjectPlanningService(
        HumanOsDbContext dbContext,
        CapabilityMaterialStorageService materialStorage,
        IProcessDocumentStorageService processDocumentStorage,
        HumanOS.Services.ProcessDocuments.IProcessDocumentExtractionService documentExtraction,
        HumanOS.Agents.EnterpriseEvolution.GapAnalysisAgent gapAnalysisAgent)
    {
        _dbContext = dbContext;
        _materialStorage = materialStorage;
        _processDocumentStorage = processDocumentStorage;
        _documentExtraction = documentExtraction;
        _gapAnalysisAgent = gapAnalysisAgent;
    }

    public async Task<ProjectPlanResponse> GetAsync(Guid initiativeId, string language = "es", CancellationToken cancellationToken = default)
    {
        var initiative = await _dbContext.Set<TransformationInitiative>()
            .AsNoTracking()
            .Where(x => x.InitiativeId == initiativeId && !x.IsDeleted)
            .Select(x => new
            {
                x.InitiativeId,
                x.TenantId,
                x.DeliveryApproachCode,
                x.ProjectOwnerPersonId,
                ProjectOwnerEmail = x.ProjectOwnerPerson != null ? x.ProjectOwnerPerson.Email : null,
                ProjectStartDate = x.ProposedStartDate,
                TargetCompletionDate = x.TargetEffectiveDate,
                PrimaryGoLiveDate = x.BenefitRealizationDate,
            })
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw new InvalidOperationException($"Initiative {initiativeId} was not found.");

        var milestones = await QueryMilestonesWithLookups()
            .Where(x => x.Row.InitiativeId == initiativeId && !x.Row.IsDeleted)
            .OrderBy(x => x.Row.SequenceOrder)
            .ToListAsync(cancellationToken);

        var milestoneIds = milestones.Select(x => x.Row.ProjectMilestoneId).ToList();

        var actionItems = await QueryActionItemsWithLookups()
            .Where(x => milestoneIds.Contains(x.Row.MilestoneId) && !x.Row.IsDeleted)
            .ToListAsync(cancellationToken);

        var (scopeReferenceNames, technologyModuleImpact, catalogOwners) = await ResolveScopeReferenceNamesAsync(actionItems, cancellationToken);
        var capabilities = await ResolveCapabilityLinksAsync(actionItems, initiative.TenantId, cancellationToken);

        await EnsureCapabilityDocumentArtifactsAsync(actionItems, capabilities, language, cancellationToken);
        await EnsureProcessDocumentArtifactsAsync(actionItems, language, cancellationToken);

        var artifacts = await QueryMilestoneArtifactsWithLookups()
            .Where(x => milestoneIds.Contains(x.Row.ProjectMilestoneId) && !x.Row.IsDeleted)
            .ToListAsync(cancellationToken);

        return new ProjectPlanResponse
        {
            InitiativeId = initiative.InitiativeId,
            DeliveryApproachCode = initiative.DeliveryApproachCode,
            ProjectOwnerPersonId = initiative.ProjectOwnerPersonId,
            ProjectOwnerPersonName = initiative.ProjectOwnerEmail,
            ProjectStartDate = initiative.ProjectStartDate,
            TargetCompletionDate = initiative.TargetCompletionDate,
            PrimaryGoLiveDate = initiative.PrimaryGoLiveDate,
            Milestones = milestones.Select(m => ToMilestoneResponse(
                    m, actionItems.Where(a => a.Row.MilestoneId == m.Row.ProjectMilestoneId).ToList(),
                    artifacts.Where(a => a.Row.ProjectMilestoneId == m.Row.ProjectMilestoneId).ToList(),
                    scopeReferenceNames, technologyModuleImpact, catalogOwners, capabilities))
                .ToList(),
        };
    }

    public async Task<ProjectPlanResponse> SaveHeaderAsync(
        Guid initiativeId,
        SaveProjectPlanHeaderRequest request,
        Guid actingPersonId,
        CancellationToken cancellationToken = default)
    {
        ValidateDeliveryApproachCode(request.DeliveryApproachCode);

        var initiative = await _dbContext.Set<TransformationInitiative>()
            .SingleOrDefaultAsync(x => x.InitiativeId == initiativeId && !x.IsDeleted, cancellationToken)
            ?? throw new InvalidOperationException($"Initiative {initiativeId} was not found.");

        var beforeJson = SerializeInitiativeSnapshot(initiative);
        var now = DateTime.UtcNow;

        initiative.DeliveryApproachCode = string.IsNullOrWhiteSpace(request.DeliveryApproachCode)
            ? null
            : request.DeliveryApproachCode.Trim();
        initiative.ProjectOwnerPersonId = request.ProjectOwnerPersonId;
        initiative.ProposedStartDate = request.ProjectStartDate;
        initiative.TargetEffectiveDate = request.TargetCompletionDate;
        initiative.BenefitRealizationDate = request.PrimaryGoLiveDate;
        initiative.UpdatedAtUtc = now;
        initiative.UpdatedByPersonId = actingPersonId;

        _dbContext.Add(BuildAuditEvent(
            initiative.TenantId, initiative.CorrelationId, actingPersonId, initiative.InitiativeId,
            nameof(TransformationInitiative), AuditOperationCode.Update, beforeJson, SerializeInitiativeSnapshot(initiative), now));

        await _dbContext.SaveChangesAsync(cancellationToken);
        return await GetAsync(initiativeId, cancellationToken: cancellationToken);
    }

    public async Task<ProjectMilestoneResponse> CreateMilestoneAsync(
        Guid initiativeId,
        SaveProjectMilestoneRequest request,
        Guid actingPersonId,
        CancellationToken cancellationToken = default)
    {
        ValidateMilestoneName(request.Name);

        var initiative = await _dbContext.Set<TransformationInitiative>()
            .SingleOrDefaultAsync(x => x.InitiativeId == initiativeId && !x.IsDeleted, cancellationToken)
            ?? throw new InvalidOperationException($"Initiative {initiativeId} was not found.");

        var now = DateTime.UtcNow;
        var correlationId = Guid.NewGuid();
        var row = new ProjectMilestone
        {
            ProjectMilestoneId = Guid.NewGuid(),
            TenantId = initiative.TenantId,
            InitiativeId = initiativeId,
            Name = request.Name.Trim(),
            SequenceOrder = request.SequenceOrder,
            TargetDate = request.TargetDate,
            OwnerPersonId = request.OwnerPersonId,
            IsGoLive = request.IsGoLive,
            WhatWillBeDelivered = Trim(request.WhatWillBeDelivered),
            WhoWillBeImpacted = Trim(request.WhoWillBeImpacted),
            CreatedAtUtc = now,
            CreatedByPersonId = actingPersonId,
            UpdatedAtUtc = now,
            UpdatedByPersonId = actingPersonId,
            CorrelationId = correlationId,
            IsDeleted = false,
        };

        _dbContext.Add(row);

        _dbContext.Add(BuildAuditEvent(
            initiative.TenantId, correlationId, actingPersonId, row.ProjectMilestoneId,
            nameof(ProjectMilestone), AuditOperationCode.Create, beforeValuesJson: null, SerializeMilestoneSnapshot(row), now));

        await _dbContext.SaveChangesAsync(cancellationToken);
        return (await GetMilestoneByIdAsync(row.ProjectMilestoneId, cancellationToken))!;
    }

    public async Task<ProjectMilestoneResponse> UpdateMilestoneAsync(
        Guid projectMilestoneId,
        SaveProjectMilestoneRequest request,
        Guid actingPersonId,
        CancellationToken cancellationToken = default)
    {
        ValidateMilestoneName(request.Name);

        var row = await _dbContext.Set<ProjectMilestone>()
            .SingleOrDefaultAsync(x => x.ProjectMilestoneId == projectMilestoneId && !x.IsDeleted, cancellationToken)
            ?? throw new InvalidOperationException($"ProjectMilestone {projectMilestoneId} was not found.");

        var beforeJson = SerializeMilestoneSnapshot(row);
        var now = DateTime.UtcNow;

        row.Name = request.Name.Trim();
        row.SequenceOrder = request.SequenceOrder;
        row.TargetDate = request.TargetDate;
        row.OwnerPersonId = request.OwnerPersonId;
        row.IsGoLive = request.IsGoLive;
        row.WhatWillBeDelivered = Trim(request.WhatWillBeDelivered);
        row.WhoWillBeImpacted = Trim(request.WhoWillBeImpacted);
        row.UpdatedAtUtc = now;
        row.UpdatedByPersonId = actingPersonId;

        _dbContext.Add(BuildAuditEvent(
            row.TenantId, row.CorrelationId, actingPersonId, row.ProjectMilestoneId,
            nameof(ProjectMilestone), AuditOperationCode.Update, beforeJson, SerializeMilestoneSnapshot(row), now));

        await RecalculateLateWarningsAsync(row.InitiativeId, cancellationToken);
        await _dbContext.SaveChangesAsync(cancellationToken);
        return (await GetMilestoneByIdAsync(row.ProjectMilestoneId, cancellationToken))!;
    }

    public async Task DeleteMilestoneAsync(Guid projectMilestoneId, Guid actingPersonId, CancellationToken cancellationToken = default)
    {
        var row = await _dbContext.Set<ProjectMilestone>()
            .SingleOrDefaultAsync(x => x.ProjectMilestoneId == projectMilestoneId && !x.IsDeleted, cancellationToken)
            ?? throw new InvalidOperationException($"ProjectMilestone {projectMilestoneId} was not found.");

        var beforeJson = SerializeMilestoneSnapshot(row);
        var now = DateTime.UtcNow;

        var actionItems = await _dbContext.Set<ProjectActionItem>()
            .Where(x => x.MilestoneId == row.ProjectMilestoneId && !x.IsDeleted)
            .ToListAsync(cancellationToken);
        var actionItemIds = actionItems.Select(x => x.ProjectActionItemId).ToList();
        var hasExecution = actionItems.Any(x =>
            x.StatusCode != ProjectActionItemStatusCode.Draft
            || x.ExecutionNotes != null
            || x.ExecutedAtUtc != null
            || x.ApprovedAtUtc != null);
        var hasArtifacts = await _dbContext.Set<ProjectMilestoneArtifact>()
            .AnyAsync(x => x.ProjectMilestoneId == row.ProjectMilestoneId && !x.IsDeleted, cancellationToken);
        var hasGapAnalysis = await _dbContext.Set<ProjectActionItemGapAnalysis>()
            .AnyAsync(x => actionItemIds.Contains(x.ProjectActionItemId) && !x.IsDeleted, cancellationToken);
        var hasCapabilityStep = actionItems.Any(x => x.IsCapabilityEnablement);
        if (hasExecution || hasArtifacts || hasGapAnalysis || hasCapabilityStep && actionItems.Any(x => x.RelatedTargetBehaviorId != null))
        {
            throw new InvalidOperationException(
                "This milestone contains execution evidence, artifacts, analysis, or published learning history and cannot be deleted. Archive it or create a correction version instead.");
        }

        row.IsDeleted = true;
        row.DeletedAtUtc = now;
        row.DeletedByPersonId = actingPersonId;
        row.UpdatedAtUtc = now;
        row.UpdatedByPersonId = actingPersonId;

        foreach (var actionItem in actionItems)
        {
            var actionBeforeJson = SerializeActionItemSnapshot(actionItem);
            actionItem.IsDeleted = true;
            actionItem.DeletedAtUtc = now;
            actionItem.DeletedByPersonId = actingPersonId;
            actionItem.UpdatedAtUtc = now;
            actionItem.UpdatedByPersonId = actingPersonId;
            _dbContext.Add(BuildAuditEvent(
                actionItem.TenantId, actionItem.CorrelationId, actingPersonId, actionItem.ProjectActionItemId,
                nameof(ProjectActionItem), AuditOperationCode.Delete, actionBeforeJson,
                SerializeActionItemSnapshot(actionItem), now));
        }

        _dbContext.Add(BuildAuditEvent(
            row.TenantId, row.CorrelationId, actingPersonId, row.ProjectMilestoneId,
            nameof(ProjectMilestone), AuditOperationCode.Delete, beforeJson, SerializeMilestoneSnapshot(row), now));

        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Adds a new evidence file ("artifact") to the milestone — can be
    /// called from any unlocked step of the milestone; the result is visible from
    /// every step and accumulates into the evidence basis used to create the
    /// Capability at the end. Never replaces an existing artifact in place.</summary>
    public async Task<ProjectMilestoneResponse> AddMilestoneArtifactAsync(
        Guid projectMilestoneId,
        AddProjectMilestoneArtifactRequest request,
        Guid actingPersonId,
        CancellationToken cancellationToken = default)
    {
        if (!_materialStorage.IsConfigured)
        {
            throw new InvalidOperationException(
                "Document storage is not configured (missing 'DataLakeStorage' connection string).");
        }

        var milestone = await _dbContext.Set<ProjectMilestone>()
            .SingleOrDefaultAsync(x => x.ProjectMilestoneId == projectMilestoneId && !x.IsDeleted, cancellationToken)
            ?? throw new InvalidOperationException($"ProjectMilestone {projectMilestoneId} was not found.");

        if (string.IsNullOrWhiteSpace(request.Label))
        {
            throw new InvalidOperationException("Label is required so the artifact is identifiable without opening the file.");
        }

        if (string.IsNullOrWhiteSpace(request.ArtifactTypeCode)
            || !ProjectMilestoneArtifactTypeCode.All.Contains(request.ArtifactTypeCode, StringComparer.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                $"ArtifactTypeCode must be one of: {string.Join(", ", ProjectMilestoneArtifactTypeCode.All)}.");
        }

        if (string.IsNullOrWhiteSpace(request.Description))
        {
            throw new InvalidOperationException(
                "Description is required so reviewers understand what the artifact contains without opening the file.");
        }

        byte[] fileBytes;
        try
        {
            fileBytes = Convert.FromBase64String(request.ContentBase64);
        }
        catch (FormatException)
        {
            throw new InvalidOperationException("The file content is not valid base64.");
        }

        var now = DateTime.UtcNow;

        using var contentStream = new MemoryStream(fileBytes);
        var storagePath = await _materialStorage.UploadAsync(
            milestone.TenantId, request.FileName, contentStream, request.ContentType, cancellationToken);

        var artifact = new ProjectMilestoneArtifact
        {
            ProjectMilestoneArtifactId = Guid.NewGuid(),
            TenantId = milestone.TenantId,
            ProjectMilestoneId = projectMilestoneId,
            Label = request.Label.Trim(),
            ArtifactTypeCode = request.ArtifactTypeCode.Trim(),
            Description = request.Description.Trim(),
            FileName = request.FileName,
            ContentType = request.ContentType,
            StoragePath = storagePath,
            UploadedByPersonId = actingPersonId,
            UploadedAtUtc = now,
            IsDeleted = false,
        };

        _dbContext.Add(artifact);

        _dbContext.Add(BuildAuditEvent(
            milestone.TenantId, milestone.CorrelationId, actingPersonId, artifact.ProjectMilestoneArtifactId,
            nameof(ProjectMilestoneArtifact), AuditOperationCode.Create, beforeValuesJson: null,
            System.Text.Json.JsonSerializer.Serialize(new { artifact.Label, artifact.FileName, artifact.ProjectMilestoneId }), now));

        await _dbContext.SaveChangesAsync(cancellationToken);
        return (await GetMilestoneByIdAsync(projectMilestoneId, cancellationToken))!;
    }

    /// <summary>Soft-deletes a milestone artifact (e.g. uploaded by mistake or a
    /// duplicate) — the blob itself is left in place; only the row is marked
    /// deleted so it no longer shows up in the evidence list.</summary>
    public async Task<ProjectMilestoneResponse> DeleteMilestoneArtifactAsync(
        Guid projectMilestoneArtifactId, Guid actingPersonId, CancellationToken cancellationToken = default)
    {
        var artifact = await _dbContext.Set<ProjectMilestoneArtifact>()
            .SingleOrDefaultAsync(x => x.ProjectMilestoneArtifactId == projectMilestoneArtifactId && !x.IsDeleted, cancellationToken)
            ?? throw new InvalidOperationException($"ProjectMilestoneArtifact {projectMilestoneArtifactId} was not found.");

        var now = DateTime.UtcNow;
        artifact.IsDeleted = true;
        artifact.DeletedAtUtc = now;
        artifact.DeletedByPersonId = actingPersonId;

        _dbContext.Add(BuildAuditEvent(
            artifact.TenantId, Guid.NewGuid(), actingPersonId, artifact.ProjectMilestoneArtifactId,
            nameof(ProjectMilestoneArtifact), AuditOperationCode.Delete, beforeValuesJson: null,
            System.Text.Json.JsonSerializer.Serialize(new { artifact.Label, artifact.FileName }), now));

        await _dbContext.SaveChangesAsync(cancellationToken);
        return (await GetMilestoneByIdAsync(artifact.ProjectMilestoneId, cancellationToken))!;
    }

    /// <summary>Returns the artifact's tenant id + stored file location, used by
    /// the download endpoint to stream the blob back.</summary>
    public async Task<(Guid TenantId, string FileName, string ContentType, string StoragePath)?> GetMilestoneArtifactLocationAsync(
        Guid projectMilestoneArtifactId, CancellationToken cancellationToken = default)
    {
        var row = await _dbContext.Set<ProjectMilestoneArtifact>()
            .AsNoTracking()
            .Where(x => x.ProjectMilestoneArtifactId == projectMilestoneArtifactId && !x.IsDeleted)
            .Select(x => new { x.TenantId, x.FileName, x.ContentType, x.StoragePath })
            .SingleOrDefaultAsync(cancellationToken);

        return row is null ? null : (row.TenantId, row.FileName, row.ContentType, row.StoragePath);
    }

    /// <summary>Generic "before vs. after" Gap Analysis: compares two already-
    /// uploaded milestone artifacts (e.g. the original process document vs. the
    /// newly drafted one) via <see cref="HumanOS.Agents.EnterpriseEvolution.GapAnalysisAgent"/>
    /// and persists the result against the Project Action Item. Works for any
    /// phase/step and any artifact type — never specific to process documents.
    /// Regenerating soft-deletes the previous analysis for the same action item.</summary>
    public async Task<GapAnalysisResponse> GenerateGapAnalysisAsync(
        Guid projectActionItemId,
        GenerateGapAnalysisRequest request,
        Guid actingPersonId,
        string language = "es",
        CancellationToken cancellationToken = default)
    {
        if (!_materialStorage.IsConfigured)
        {
            throw new InvalidOperationException(
                "Document storage is not configured (missing 'DataLakeStorage' connection string).");
        }

        var actionItem = await _dbContext.Set<ProjectActionItem>()
            .SingleOrDefaultAsync(x => x.ProjectActionItemId == projectActionItemId && !x.IsDeleted, cancellationToken)
            ?? throw new InvalidOperationException($"ProjectActionItem {projectActionItemId} was not found.");

        if (request.BeforeArtifactId == request.AfterArtifactId)
        {
            throw new InvalidOperationException("The Before and After artifacts must be different files.");
        }

        var artifactIds = new[] { request.BeforeArtifactId, request.AfterArtifactId };
        var artifacts = await _dbContext.Set<ProjectMilestoneArtifact>()
            .AsNoTracking()
            .Where(x => artifactIds.Contains(x.ProjectMilestoneArtifactId) && !x.IsDeleted)
            .ToListAsync(cancellationToken);

        var beforeArtifact = artifacts.SingleOrDefault(x => x.ProjectMilestoneArtifactId == request.BeforeArtifactId)
            ?? throw new InvalidOperationException($"ProjectMilestoneArtifact {request.BeforeArtifactId} was not found.");
        var afterArtifact = artifacts.SingleOrDefault(x => x.ProjectMilestoneArtifactId == request.AfterArtifactId)
            ?? throw new InvalidOperationException($"ProjectMilestoneArtifact {request.AfterArtifactId} was not found.");

        if (beforeArtifact.ProjectMilestoneId != actionItem.MilestoneId || afterArtifact.ProjectMilestoneId != actionItem.MilestoneId)
        {
            throw new InvalidOperationException("Both artifacts must belong to this action item's milestone.");
        }

        var beforeBytes = await DownloadArtifactBytesAsync(beforeArtifact, cancellationToken);
        var afterBytes = await DownloadArtifactBytesAsync(afterArtifact, cancellationToken);

        var beforeText = _documentExtraction.ExtractFullDocumentText(beforeBytes, beforeArtifact.ProjectMilestoneArtifactId.ToString());
        var afterText = _documentExtraction.ExtractFullDocumentText(afterBytes, afterArtifact.ProjectMilestoneArtifactId.ToString());

        var roleInventory = await _dbContext.Set<JobRole>()
            .AsNoTracking()
            .Where(r => r.TenantId == actionItem.TenantId)
            .Select(r => new HumanOS.Agents.EnterpriseEvolution.InventoryItem { Id = r.JobRoleId, Title = r.Title })
            .ToListAsync(cancellationToken);

        if (!_gapAnalysisAgent.IsConfigured)
        {
            throw new InvalidOperationException(
                "The Gap Analysis agent is not configured. Set AzureOpenAIEndpoint and AzureOpenAIDeploymentName.");
        }

        var result = await _gapAnalysisAgent.CompareAsync(
            new HumanOS.Agents.EnterpriseEvolution.GapAnalysisContext
            {
                BeforeText = beforeText,
                AfterText = afterText,
                BeforeLabel = beforeArtifact.Label,
                AfterLabel = afterArtifact.Label,
                RoleInventory = roleInventory,
                Language = language,
            },
            cancellationToken);

        var changes = result.Proposal.Changes
            .Select(c => new GapAnalysisChange
            {
                StatusCode = GapAnalysisChangeStatusCode.All.Contains(c.StatusCode, StringComparer.OrdinalIgnoreCase)
                    ? c.StatusCode
                    : GapAnalysisChangeStatusCode.Modified,
                Topic = c.Topic,
                ChangeSummary = c.ChangeSummary,
            })
            .ToList();

        var roleByTitle = roleInventory.ToDictionary(r => r.Title, StringComparer.OrdinalIgnoreCase);
        var impactedRoles = result.Proposal.ImpactedRoles
            .Where(r => !string.IsNullOrWhiteSpace(r.RoleName))
            .Select(r =>
            {
                var relatedTopics = (r.RelatedChangeTopics ?? []).Where(t => !string.IsNullOrWhiteSpace(t)).ToList();
                var (newCount, modifiedCount) = ComputeStepCounts(changes, relatedTopics);
                return new GapAnalysisImpactedRole
                {
                    RoleId = roleByTitle.TryGetValue(r.RoleName, out var inventoryRole) ? inventoryRole.Id : null,
                    RoleName = r.RoleName,
                    ImpactSummary = r.ImpactSummary,
                    RelatedChangeTopics = relatedTopics,
                    WhyItMatters = r.WhyItMatters,
                    NewStepsCount = newCount,
                    ModifiedStepsCount = modifiedCount,
                };
            })
            .ToList();

        var now = DateTime.UtcNow;

        // Only one "active" analysis per action item — regenerating replaces it,
        // keeping older ones soft-deleted for traceability.
        var previous = await _dbContext.Set<ProjectActionItemGapAnalysis>()
            .Where(x => x.ProjectActionItemId == projectActionItemId && !x.IsDeleted)
            .ToListAsync(cancellationToken);
        foreach (var old in previous)
        {
            old.IsDeleted = true;
            old.DeletedAtUtc = now;
            old.DeletedByPersonId = actingPersonId;
        }

        var row = new ProjectActionItemGapAnalysis
        {
            ProjectActionItemGapAnalysisId = Guid.NewGuid(),
            TenantId = actionItem.TenantId,
            ProjectActionItemId = projectActionItemId,
            BeforeArtifactId = request.BeforeArtifactId,
            AfterArtifactId = request.AfterArtifactId,
            SummaryText = result.Proposal.SummaryText,
            ChangesJson = System.Text.Json.JsonSerializer.Serialize(changes),
            ImpactedRolesJson = System.Text.Json.JsonSerializer.Serialize(impactedRoles),
            GeneratedAtUtc = now,
            GeneratedByPersonId = actingPersonId,
            IsDeleted = false,
        };

        _dbContext.Add(row);
        await SyncProjectRoleImpactsAsync(row, impactedRoles, actingPersonId, consolidated: false, cancellationToken);

        _dbContext.Add(BuildAuditEvent(
            actionItem.TenantId, actionItem.CorrelationId, actingPersonId, row.ProjectActionItemGapAnalysisId,
            nameof(ProjectActionItemGapAnalysis), AuditOperationCode.Create, beforeValuesJson: null,
            System.Text.Json.JsonSerializer.Serialize(new { BeforeLabel = beforeArtifact.Label, AfterLabel = afterArtifact.Label, changes.Count }), now));

        await _dbContext.SaveChangesAsync(cancellationToken);

        return await MapGapAnalysisResponseAsync(row, beforeArtifact.Label, afterArtifact.Label, cancellationToken);
    }

    /// <summary>Returns the latest active Gap Analysis for this action item, or
    /// null if none has been generated yet.</summary>
    public async Task<GapAnalysisResponse?> GetGapAnalysisAsync(
        Guid projectActionItemId, CancellationToken cancellationToken = default)
    {
        var row = await _dbContext.Set<ProjectActionItemGapAnalysis>()
            .AsNoTracking()
            .Where(x => x.ProjectActionItemId == projectActionItemId && !x.IsDeleted)
            .OrderByDescending(x => x.GeneratedAtUtc)
            .FirstOrDefaultAsync(cancellationToken);

        if (row is null)
        {
            return null;
        }

        var labels = await _dbContext.Set<ProjectMilestoneArtifact>()
            .AsNoTracking()
            .Where(x => x.ProjectMilestoneArtifactId == row.BeforeArtifactId || x.ProjectMilestoneArtifactId == row.AfterArtifactId)
            .ToDictionaryAsync(x => x.ProjectMilestoneArtifactId, x => x.Label, cancellationToken);

        return await MapGapAnalysisResponseAsync(
            row,
            labels.GetValueOrDefault(row.BeforeArtifactId, "(deleted)"),
            labels.GetValueOrDefault(row.AfterArtifactId, "(deleted)"),
            cancellationToken);
    }

    /// <summary>Consolidates the human review of impacted roles. The detected
    /// Added/Removed/Modified changes remain immutable evidence; edits are
    /// persisted only as ProjectRoleImpact rows.</summary>
    public async Task<GapAnalysisResponse> UpdateGapAnalysisImpactedRolesAsync(
        Guid projectActionItemGapAnalysisId,
        UpdateGapAnalysisImpactedRolesRequest request,
        Guid actingPersonId,
        CancellationToken cancellationToken = default)
    {
        var row = await _dbContext.Set<ProjectActionItemGapAnalysis>()
            .SingleOrDefaultAsync(x => x.ProjectActionItemGapAnalysisId == projectActionItemGapAnalysisId && !x.IsDeleted, cancellationToken)
            ?? throw new InvalidOperationException($"ProjectActionItemGapAnalysis {projectActionItemGapAnalysisId} was not found.");

        var reviewContext = await GetRoleImpactReviewContextAsync(projectActionItemGapAnalysisId, cancellationToken);
        if (reviewContext.TransformationLeadPersonId != actingPersonId)
        {
            throw new InvalidOperationException("Only the initiative Change Lead can consolidate impacted roles.");
        }

        var impactedRoles = request.ImpactedRoles ?? [];
        var changes = System.Text.Json.JsonSerializer.Deserialize<List<GapAnalysisChange>>(row.ChangesJson) ?? [];
        var detectedRoles = System.Text.Json.JsonSerializer.Deserialize<List<GapAnalysisImpactedRole>>(row.ImpactedRolesJson) ?? [];
        var validTopics = changes.Select(x => x.Topic).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var roleKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var detectedRoleKeys = detectedRoles
            .ToDictionary(
                x => x.RoleId?.ToString() ?? $"name:{x.RoleName.Trim()}",
                x => x.RelatedChangeTopics,
                StringComparer.OrdinalIgnoreCase);
        foreach (var role in impactedRoles)
        {
            var roleKey = role.RoleId?.ToString() ?? $"name:{role.RoleName.Trim()}";
            if (!roleKeys.Add(roleKey))
            {
                throw new InvalidOperationException($"Role '{role.RoleName}' is duplicated in this review.");
            }
            if (!detectedRoleKeys.TryGetValue(roleKey, out var detectedTopics))
            {
                throw new InvalidOperationException(
                    $"Role '{role.RoleName}' was not identified by the Gap Analysis. Update the source documents and regenerate instead.");
            }
            if (!detectedTopics.OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
                .SequenceEqual(role.RelatedChangeTopics.OrderBy(x => x, StringComparer.OrdinalIgnoreCase), StringComparer.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    $"The related changes for '{role.RoleName}' are fixed evidence from the Gap Analysis and cannot be edited here.");
            }
            if (string.IsNullOrWhiteSpace(role.ImpactSummary) || string.IsNullOrWhiteSpace(role.WhyItMatters))
            {
                throw new InvalidOperationException($"Role '{role.RoleName}' requires an impact summary and an explanation of why it matters.");
            }
            var unknownTopics = role.RelatedChangeTopics.Where(topic => !validTopics.Contains(topic)).ToList();
            if (unknownTopics.Count > 0)
            {
                throw new InvalidOperationException(
                    $"Role impact '{role.RoleName}' references changes that were not detected in this Gap Analysis: {string.Join(", ", unknownTopics)}.");
            }
            var (newCount, modifiedCount) = ComputeStepCounts(changes, role.RelatedChangeTopics);
            role.NewStepsCount = newCount;
            role.ModifiedStepsCount = modifiedCount;
        }
        if (!detectedRoleKeys.Keys.ToHashSet(StringComparer.OrdinalIgnoreCase)
            .SetEquals(roleKeys))
        {
            throw new InvalidOperationException(
                "The Gap Analysis role set is fixed evidence. Regenerate the analysis to add or remove an impacted role.");
        }
        await SyncProjectRoleImpactsAsync(row, impactedRoles, actingPersonId, consolidated: true, cancellationToken);

        await _dbContext.SaveChangesAsync(cancellationToken);

        var labels = await _dbContext.Set<ProjectMilestoneArtifact>()
            .AsNoTracking()
            .Where(x => x.ProjectMilestoneArtifactId == row.BeforeArtifactId || x.ProjectMilestoneArtifactId == row.AfterArtifactId)
            .ToDictionaryAsync(x => x.ProjectMilestoneArtifactId, x => x.Label, cancellationToken);

        return await MapGapAnalysisResponseAsync(
            row,
            labels.GetValueOrDefault(row.BeforeArtifactId, "(deleted)"),
            labels.GetValueOrDefault(row.AfterArtifactId, "(deleted)"),
            cancellationToken);
    }

    public async Task<ProjectRoleImpactResponse> ValidateProjectRoleImpactAsync(
        Guid projectRoleImpactId,
        ReviewProjectRoleImpactRequest request,
        Guid actingPersonId,
        CancellationToken cancellationToken = default)
    {
        var context = await GetRoleImpactReviewContextAsync(projectRoleImpactId, cancellationToken);
        if (context.MilestoneOwnerPersonId != actingPersonId)
        {
            throw new InvalidOperationException("Only the milestone owner can validate this role impact.");
        }

        var impact = await _dbContext.Set<ProjectRoleImpact>()
            .SingleAsync(x => x.ProjectRoleImpactId == projectRoleImpactId, cancellationToken);
        if (impact.StatusCode is ProjectRoleImpactStatusCode.Validated or ProjectRoleImpactStatusCode.Approved)
        {
            return await MapProjectRoleImpactResponseAsync(impact, cancellationToken);
        }
        if (impact.StatusCode is not (ProjectRoleImpactStatusCode.UnderReview or ProjectRoleImpactStatusCode.Rejected))
        {
            throw new InvalidOperationException("Only an impact under review can be validated.");
        }

        impact.StatusCode = ProjectRoleImpactStatusCode.Validated;
        impact.ValidatedByPersonId = actingPersonId;
        impact.ValidatedAtUtc = DateTime.UtcNow;
        impact.ValidationNotes = Trim(request.Notes);
        impact.UpdatedByPersonId = actingPersonId;
        impact.UpdatedAtUtc = DateTime.UtcNow;
        await _dbContext.SaveChangesAsync(cancellationToken);
        return (await MapProjectRoleImpactResponseAsync(impact, cancellationToken))!;
    }

    public async Task<ProjectRoleImpactResponse> ApproveProjectRoleImpactAsync(
        Guid projectRoleImpactId,
        ReviewProjectRoleImpactRequest request,
        Guid actingPersonId,
        CancellationToken cancellationToken = default)
    {
        var context = await GetRoleImpactReviewContextAsync(projectRoleImpactId, cancellationToken);
        if (context.TransformationLeadPersonId != actingPersonId)
        {
            throw new InvalidOperationException("Only the initiative Change Lead can approve this role impact.");
        }

        var impact = await _dbContext.Set<ProjectRoleImpact>()
            .SingleAsync(x => x.ProjectRoleImpactId == projectRoleImpactId, cancellationToken);
        if (impact.StatusCode == ProjectRoleImpactStatusCode.Approved)
        {
            return await MapProjectRoleImpactResponseAsync(impact, cancellationToken);
        }
        if (impact.StatusCode != ProjectRoleImpactStatusCode.Validated)
        {
            throw new InvalidOperationException("The milestone owner must validate this impact before final approval.");
        }

        impact.StatusCode = ProjectRoleImpactStatusCode.Approved;
        impact.ApprovedByPersonId = actingPersonId;
        impact.ApprovedAtUtc = DateTime.UtcNow;
        impact.ApprovalNotes = Trim(request.Notes);
        impact.UpdatedByPersonId = actingPersonId;
        impact.UpdatedAtUtc = DateTime.UtcNow;
        await _dbContext.SaveChangesAsync(cancellationToken);
        return (await MapProjectRoleImpactResponseAsync(impact, cancellationToken))!;
    }

    public async Task<ProjectRoleImpactResponse> RejectProjectRoleImpactAsync(
        Guid projectRoleImpactId,
        ReviewProjectRoleImpactRequest request,
        Guid actingPersonId,
        CancellationToken cancellationToken = default)
    {
        var context = await GetRoleImpactReviewContextAsync(projectRoleImpactId, cancellationToken);
        if (context.TransformationLeadPersonId != actingPersonId && context.MilestoneOwnerPersonId != actingPersonId)
        {
            throw new InvalidOperationException("Only the initiative Change Lead or milestone owner can reject this role impact.");
        }

        var impact = await _dbContext.Set<ProjectRoleImpact>()
            .SingleAsync(x => x.ProjectRoleImpactId == projectRoleImpactId, cancellationToken);
        var hasActiveImpactedRoleScope = impact.JobRoleId is Guid jobRoleId
            && await _dbContext.Set<ChangeScope>()
                .AnyAsync(scope =>
                    !scope.IsDeleted
                    && scope.ScopeType.Code == ScopeTypeCode.Role
                    && scope.ReferenceId == jobRoleId
                    && !scope.ScopeStatement.Contains("[Role: Implementation]"),
                    cancellationToken);
        if (impact.StatusCode is ProjectRoleImpactStatusCode.Approved && hasActiveImpactedRoleScope)
        {
            throw new InvalidOperationException("Approved impacts still linked to an active impacted-role Scope must be corrected by regenerating the Gap Analysis.");
        }

        impact.StatusCode = ProjectRoleImpactStatusCode.Rejected;
        impact.ValidationNotes = Trim(request.Notes);
        impact.UpdatedByPersonId = actingPersonId;
        impact.UpdatedAtUtc = DateTime.UtcNow;
        await _dbContext.SaveChangesAsync(cancellationToken);
        return (await MapProjectRoleImpactResponseAsync(impact, cancellationToken))!;
    }

    private async Task<byte[]> DownloadArtifactBytesAsync(ProjectMilestoneArtifact artifact, CancellationToken cancellationToken)
    {
        await using var blobStream = await _materialStorage.DownloadAsync(artifact.TenantId, artifact.StoragePath, cancellationToken);
        using var memory = new MemoryStream();
        await blobStream.CopyToAsync(memory, cancellationToken);
        return memory.ToArray();
    }

    private async Task<GapAnalysisResponse> MapGapAnalysisResponseAsync(
        ProjectActionItemGapAnalysis row, string beforeLabel, string afterLabel, CancellationToken cancellationToken)
    {
        var generatedByEmail = await _dbContext.Set<Person>()
            .AsNoTracking()
            .Where(p => p.PersonId == row.GeneratedByPersonId)
            .Select(p => p.Email)
            .SingleOrDefaultAsync(cancellationToken);

        var changes = System.Text.Json.JsonSerializer.Deserialize<List<GapAnalysisChange>>(row.ChangesJson) ?? [];
        var impactedRoles = System.Text.Json.JsonSerializer.Deserialize<List<GapAnalysisImpactedRole>>(row.ImpactedRolesJson) ?? [];

        // Recompute counts from the current Changes/RelatedChangeTopics rather
        // than trusting whatever was persisted, so a reviewer edit to either
        // list (e.g. via UpdateGapAnalysisImpactedRolesAsync) stays consistent.
        foreach (var role in impactedRoles)
        {
            var (newCount, modifiedCount) = ComputeStepCounts(changes, role.RelatedChangeTopics);
            role.NewStepsCount = newCount;
            role.ModifiedStepsCount = modifiedCount;
        }

        var roleImpacts = await _dbContext.Set<ProjectRoleImpact>()
            .AsNoTracking()
            .Where(x => x.ProjectActionItemGapAnalysisId == row.ProjectActionItemGapAnalysisId)
            .OrderBy(x => x.RoleName)
            .ToListAsync(cancellationToken);
        var roleImpactResponses = new List<ProjectRoleImpactResponse>(roleImpacts.Count);
        foreach (var roleImpact in roleImpacts)
        {
            roleImpactResponses.Add(await MapProjectRoleImpactResponseAsync(roleImpact, cancellationToken));
        }

        return new GapAnalysisResponse
        {
            ProjectActionItemGapAnalysisId = row.ProjectActionItemGapAnalysisId,
            ProjectActionItemId = row.ProjectActionItemId,
            BeforeArtifactId = row.BeforeArtifactId,
            BeforeArtifactLabel = beforeLabel,
            AfterArtifactId = row.AfterArtifactId,
            AfterArtifactLabel = afterLabel,
            SummaryText = row.SummaryText,
            Changes = changes,
            ImpactedRoles = impactedRoles,
            RoleImpacts = roleImpactResponses,
            GeneratedAtUtc = row.GeneratedAtUtc,
            GeneratedByPersonId = row.GeneratedByPersonId,
            GeneratedByName = generatedByEmail,
        };
    }

    private async Task SyncProjectRoleImpactsAsync(
        ProjectActionItemGapAnalysis gapAnalysis,
        List<GapAnalysisImpactedRole> impactedRoles,
        Guid actingPersonId,
        bool consolidated,
        CancellationToken cancellationToken)
    {
        var existing = await _dbContext.Set<ProjectRoleImpact>()
            .Where(x => x.ProjectActionItemGapAnalysisId == gapAnalysis.ProjectActionItemGapAnalysisId)
            .ToListAsync(cancellationToken);
        var existingByKey = existing.ToDictionary(
            x => x.JobRoleId?.ToString() ?? $"name:{x.RoleName}",
            StringComparer.OrdinalIgnoreCase);
        var includedKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var now = DateTime.UtcNow;

        foreach (var role in impactedRoles.Where(x => !string.IsNullOrWhiteSpace(x.RoleName)))
        {
            var key = role.RoleId?.ToString() ?? $"name:{role.RoleName}";
            includedKeys.Add(key);
            if (existingByKey.TryGetValue(key, out var row))
            {
                var roleTopicsJson = System.Text.Json.JsonSerializer.Serialize(role.RelatedChangeTopics);
                var unchanged = row.JobRoleId == role.RoleId
                    && row.RoleName == role.RoleName.Trim()
                    && row.ImpactSummary == role.ImpactSummary.Trim()
                    && row.RelatedChangeTopicsJson == roleTopicsJson
                    && row.WhyItMatters == role.WhyItMatters.Trim();
                if (consolidated && row.StatusCode is ProjectRoleImpactStatusCode.Validated or ProjectRoleImpactStatusCode.Approved)
                {
                    if (!unchanged)
                    {
                        throw new InvalidOperationException(
                            $"Role impact '{row.RoleName}' has already been validated or approved. Regenerate the Gap Analysis before replacing its evidence.");
                    }
                    continue;
                }

                row.RoleName = role.RoleName.Trim();
                row.ImpactSummary = role.ImpactSummary.Trim();
                row.RelatedChangeTopicsJson = roleTopicsJson;
                row.WhyItMatters = role.WhyItMatters.Trim();
                row.NewStepsCount = role.NewStepsCount;
                row.ModifiedStepsCount = role.ModifiedStepsCount;
                row.StatusCode = consolidated ? ProjectRoleImpactStatusCode.UnderReview : ProjectRoleImpactStatusCode.Proposed;
                row.ConsolidatedByPersonId = consolidated ? actingPersonId : null;
                row.ConsolidatedAtUtc = consolidated ? now : null;
                row.ValidatedByPersonId = null;
                row.ValidatedAtUtc = null;
                row.ValidationNotes = null;
                row.ApprovedByPersonId = null;
                row.ApprovedAtUtc = null;
                row.ApprovalNotes = null;
                row.UpdatedAtUtc = now;
                row.UpdatedByPersonId = actingPersonId;
                continue;
            }

            _dbContext.Add(new ProjectRoleImpact
            {
                ProjectRoleImpactId = Guid.NewGuid(),
                TenantId = gapAnalysis.TenantId,
                ProjectActionItemGapAnalysisId = gapAnalysis.ProjectActionItemGapAnalysisId,
                JobRoleId = role.RoleId,
                RoleName = role.RoleName.Trim(),
                ImpactSummary = role.ImpactSummary.Trim(),
                RelatedChangeTopicsJson = System.Text.Json.JsonSerializer.Serialize(role.RelatedChangeTopics),
                WhyItMatters = role.WhyItMatters.Trim(),
                NewStepsCount = role.NewStepsCount,
                ModifiedStepsCount = role.ModifiedStepsCount,
                StatusCode = consolidated ? ProjectRoleImpactStatusCode.UnderReview : ProjectRoleImpactStatusCode.Proposed,
                ConsolidatedByPersonId = consolidated ? actingPersonId : null,
                ConsolidatedAtUtc = consolidated ? now : null,
                CreatedAtUtc = now,
                CreatedByPersonId = actingPersonId,
                UpdatedAtUtc = now,
                UpdatedByPersonId = actingPersonId,
            });
        }

        foreach (var removed in existing.Where(x => !includedKeys.Contains(
                     x.JobRoleId?.ToString() ?? $"name:{x.RoleName}", StringComparer.OrdinalIgnoreCase)))
        {
            if (removed.StatusCode is ProjectRoleImpactStatusCode.Validated or ProjectRoleImpactStatusCode.Approved)
            {
                throw new InvalidOperationException(
                    $"Role impact '{removed.RoleName}' has already been validated or approved and cannot be removed. Regenerate the Gap Analysis to create a replacement evidence version.");
            }
            removed.StatusCode = ProjectRoleImpactStatusCode.Rejected;
            removed.ValidationNotes = "Removed during Change Lead consolidation.";
            removed.UpdatedAtUtc = now;
            removed.UpdatedByPersonId = actingPersonId;
        }
    }

    private async Task<(Guid? TransformationLeadPersonId, Guid? MilestoneOwnerPersonId)> GetRoleImpactReviewContextAsync(
        Guid id, CancellationToken cancellationToken)
    {
        var roleImpact = await _dbContext.Set<ProjectRoleImpact>()
            .AsNoTracking()
            .Where(x => x.ProjectRoleImpactId == id)
            .Select(x => new
            {
                x.GapAnalysis.ProjectActionItem.Milestone.OwnerPersonId,
                x.GapAnalysis.ProjectActionItem.Milestone.Initiative.TransformationLeadPersonId,
            })
            .SingleOrDefaultAsync(cancellationToken);
        if (roleImpact is not null)
        {
            return (roleImpact.TransformationLeadPersonId, roleImpact.OwnerPersonId);
        }

        var gapAnalysis = await _dbContext.Set<ProjectActionItemGapAnalysis>()
            .AsNoTracking()
            .Where(x => x.ProjectActionItemGapAnalysisId == id && !x.IsDeleted)
            .Select(x => new
            {
                x.ProjectActionItem.Milestone.OwnerPersonId,
                x.ProjectActionItem.Milestone.Initiative.TransformationLeadPersonId,
            })
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw new InvalidOperationException("Gap Analysis or role impact was not found.");
        return (gapAnalysis.TransformationLeadPersonId, gapAnalysis.OwnerPersonId);
    }

    private async Task<ProjectRoleImpactResponse> MapProjectRoleImpactResponseAsync(
        ProjectRoleImpact impact, CancellationToken cancellationToken)
    {
        var personNames = await _dbContext.Set<Person>()
            .AsNoTracking()
            .Where(p => p.PersonId == impact.ConsolidatedByPersonId
                || p.PersonId == impact.ValidatedByPersonId
                || p.PersonId == impact.ApprovedByPersonId)
            .ToDictionaryAsync(p => p.PersonId, p => p.Email, cancellationToken);
        return new ProjectRoleImpactResponse
        {
            ProjectRoleImpactId = impact.ProjectRoleImpactId,
            ProjectActionItemGapAnalysisId = impact.ProjectActionItemGapAnalysisId,
            JobRoleId = impact.JobRoleId,
            RoleName = impact.RoleName,
            ImpactSummary = impact.ImpactSummary,
            RelatedChangeTopics = System.Text.Json.JsonSerializer.Deserialize<List<string>>(impact.RelatedChangeTopicsJson) ?? [],
            WhyItMatters = impact.WhyItMatters,
            NewStepsCount = impact.NewStepsCount,
            ModifiedStepsCount = impact.ModifiedStepsCount,
            StatusCode = impact.StatusCode,
            ConsolidatedByPersonId = impact.ConsolidatedByPersonId,
            ConsolidatedByPersonName = impact.ConsolidatedByPersonId is Guid id && personNames.TryGetValue(id, out var consolidated) ? consolidated : null,
            ConsolidatedAtUtc = impact.ConsolidatedAtUtc,
            ValidatedByPersonId = impact.ValidatedByPersonId,
            ValidatedByPersonName = impact.ValidatedByPersonId is Guid validatedId && personNames.TryGetValue(validatedId, out var validated) ? validated : null,
            ValidatedAtUtc = impact.ValidatedAtUtc,
            ValidationNotes = impact.ValidationNotes,
            ApprovedByPersonId = impact.ApprovedByPersonId,
            ApprovedByPersonName = impact.ApprovedByPersonId is Guid approvedId && personNames.TryGetValue(approvedId, out var approved) ? approved : null,
            ApprovedAtUtc = impact.ApprovedAtUtc,
            ApprovalNotes = impact.ApprovalNotes,
        };
    }

    /// <summary>Counts, among a role's <see cref="GapAnalysisImpactedRole.RelatedChangeTopics"/>,
    /// how many match an "Added" change (new steps to learn) vs. a "Modified"
    /// change (existing steps to re-learn), by case-insensitive exact Topic match.</summary>
    private static (int NewStepsCount, int ModifiedStepsCount) ComputeStepCounts(
        List<GapAnalysisChange> changes, List<string>? relatedChangeTopics)
    {
        if (relatedChangeTopics is null || relatedChangeTopics.Count == 0)
        {
            return (0, 0);
        }

        var statusByTopic = changes
            .GroupBy(c => c.Topic, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First().StatusCode, StringComparer.OrdinalIgnoreCase);

        var newCount = 0;
        var modifiedCount = 0;

        foreach (var topic in relatedChangeTopics)
        {
            if (!statusByTopic.TryGetValue(topic, out var statusCode))
            {
                continue;
            }

            if (string.Equals(statusCode, GapAnalysisChangeStatusCode.Added, StringComparison.OrdinalIgnoreCase))
            {
                newCount++;
            }
            else if (string.Equals(statusCode, GapAnalysisChangeStatusCode.Modified, StringComparison.OrdinalIgnoreCase))
            {
                modifiedCount++;
            }
        }

        return (newCount, modifiedCount);
    }

    public async Task<ProjectActionItemResponse> CreateActionItemAsync(
        SaveProjectActionItemRequest request,
        Guid actingPersonId,
        CancellationToken cancellationToken = default)
    {
        ValidateActionItemRequest(request);

        var milestone = await _dbContext.Set<ProjectMilestone>()
            .SingleOrDefaultAsync(x => x.ProjectMilestoneId == request.MilestoneId && !x.IsDeleted, cancellationToken)
            ?? throw new InvalidOperationException($"ProjectMilestone {request.MilestoneId} was not found.");

        var now = DateTime.UtcNow;
        var correlationId = Guid.NewGuid();
        var row = new ProjectActionItem
        {
            ProjectActionItemId = Guid.NewGuid(),
            TenantId = milestone.TenantId,
            MilestoneId = request.MilestoneId,
            SourceTypeCode = request.SourceTypeCode,
            RelatedTargetBehaviorId = request.RelatedTargetBehaviorId,
            RelatedChangeImpactId = request.RelatedChangeImpactId,
            ActionStatement = request.ActionStatement.Trim(),
            OwnerPersonId = request.OwnerPersonId,
            OwnerRoleCode = Trim(request.OwnerRoleCode),
            ExpectedResult = Trim(request.ExpectedResult),
            IsCapabilityEnablement = request.IsCapabilityEnablement,
            PhaseCode = string.IsNullOrWhiteSpace(request.PhaseCode) ? ProjectActionItemPhaseCode.Design : request.PhaseCode.Trim(),
            StatusCode = string.IsNullOrWhiteSpace(request.StatusCode) ? ProjectActionItemStatusCode.Draft : request.StatusCode.Trim(),
            CreatedAtUtc = now,
            CreatedByPersonId = actingPersonId,
            UpdatedAtUtc = now,
            UpdatedByPersonId = actingPersonId,
            CorrelationId = correlationId,
            IsDeleted = false,
        };

        _dbContext.Add(row);

        _dbContext.Add(BuildAuditEvent(
            milestone.TenantId, correlationId, actingPersonId, row.ProjectActionItemId,
            nameof(ProjectActionItem), AuditOperationCode.Create, beforeValuesJson: null, SerializeActionItemSnapshot(row), now));

        await RecalculateLateWarningsAsync(milestone.InitiativeId, cancellationToken);
        await _dbContext.SaveChangesAsync(cancellationToken);
        return (await GetActionItemByIdAsync(row.ProjectActionItemId, cancellationToken))!;
    }

    public async Task<ProjectActionItemResponse> UpdateActionItemAsync(
        Guid projectActionItemId,
        SaveProjectActionItemRequest request,
        Guid actingPersonId,
        CancellationToken cancellationToken = default)
    {
        ValidateActionItemRequest(request);

        var row = await _dbContext.Set<ProjectActionItem>()
            .SingleOrDefaultAsync(x => x.ProjectActionItemId == projectActionItemId && !x.IsDeleted, cancellationToken)
            ?? throw new InvalidOperationException($"ProjectActionItem {projectActionItemId} was not found.");

        var milestone = await _dbContext.Set<ProjectMilestone>()
            .AsNoTracking()
            .SingleAsync(x => x.ProjectMilestoneId == row.MilestoneId, cancellationToken);

        var beforeJson = SerializeActionItemSnapshot(row);
        var now = DateTime.UtcNow;

        row.MilestoneId = request.MilestoneId;
        row.SourceTypeCode = request.SourceTypeCode;
        row.RelatedTargetBehaviorId = request.RelatedTargetBehaviorId;
        row.RelatedChangeImpactId = request.RelatedChangeImpactId;
        row.ActionStatement = request.ActionStatement.Trim();
        row.OwnerPersonId = request.OwnerPersonId;
        row.OwnerRoleCode = Trim(request.OwnerRoleCode);
        row.ExpectedResult = Trim(request.ExpectedResult);
        row.IsCapabilityEnablement = request.IsCapabilityEnablement;
        if (!string.IsNullOrWhiteSpace(request.PhaseCode)) row.PhaseCode = request.PhaseCode.Trim();
        if (!string.IsNullOrWhiteSpace(request.StatusCode)) row.StatusCode = request.StatusCode.Trim();
        row.UpdatedAtUtc = now;
        row.UpdatedByPersonId = actingPersonId;

        _dbContext.Add(BuildAuditEvent(
            row.TenantId, row.CorrelationId, actingPersonId, row.ProjectActionItemId,
            nameof(ProjectActionItem), AuditOperationCode.Update, beforeJson, SerializeActionItemSnapshot(row), now));

        await RecalculateLateWarningsAsync(milestone.InitiativeId, cancellationToken);
        await _dbContext.SaveChangesAsync(cancellationToken);
        return (await GetActionItemByIdAsync(row.ProjectActionItemId, cancellationToken))!;
    }

    /// <summary>Records the real-world evidence of what was done to execute this
    /// step — this is what moves StatusCode to Completed. Approval (see
    /// <see cref="ApproveActionItemAsync"/>) is independent and does not gate this.</summary>
    public async Task<ProjectActionItemResponse> RecordActionItemExecutionAsync(
        Guid projectActionItemId,
        RecordProjectActionItemExecutionRequest request,
        Guid actingPersonId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.ExecutionNotes))
        {
            throw new InvalidOperationException("ExecutionNotes is required to record execution.");
        }

        var row = await _dbContext.Set<ProjectActionItem>()
            .SingleOrDefaultAsync(x => x.ProjectActionItemId == projectActionItemId && !x.IsDeleted, cancellationToken)
            ?? throw new InvalidOperationException($"ProjectActionItem {projectActionItemId} was not found.");

        var milestone = await _dbContext.Set<ProjectMilestone>()
            .AsNoTracking()
            .SingleAsync(x => x.ProjectMilestoneId == row.MilestoneId, cancellationToken);

        var beforeJson = SerializeActionItemSnapshot(row);
        var now = DateTime.UtcNow;

        row.ExecutionNotes = request.ExecutionNotes.Trim();
        row.ExecutedByPersonId = actingPersonId;
        row.ExecutedAtUtc = now;
        row.StatusCode = ProjectActionItemStatusCode.Completed;
        row.UpdatedAtUtc = now;
        row.UpdatedByPersonId = actingPersonId;

        _dbContext.Add(BuildAuditEvent(
            row.TenantId, row.CorrelationId, actingPersonId, row.ProjectActionItemId,
            nameof(ProjectActionItem), AuditOperationCode.Update, beforeJson, SerializeActionItemSnapshot(row), now));

        await RecalculateLateWarningsAsync(milestone.InitiativeId, cancellationToken);
        await _dbContext.SaveChangesAsync(cancellationToken);
        return (await GetActionItemByIdAsync(row.ProjectActionItemId, cancellationToken))!;
    }

    /// <summary>Records who reviewed/authorized the execution evidence already
    /// captured on this step. Informational only — never gates StatusCode, since a
    /// step is already Completed once its execution is recorded.</summary>
    public async Task<ProjectActionItemResponse> ApproveActionItemAsync(
        Guid projectActionItemId,
        ApproveProjectActionItemRequest request,
        Guid actingPersonId,
        CancellationToken cancellationToken = default)
    {
        var row = await _dbContext.Set<ProjectActionItem>()
            .SingleOrDefaultAsync(x => x.ProjectActionItemId == projectActionItemId && !x.IsDeleted, cancellationToken)
            ?? throw new InvalidOperationException($"ProjectActionItem {projectActionItemId} was not found.");

        if (string.IsNullOrWhiteSpace(row.ExecutionNotes))
        {
            throw new InvalidOperationException("This step must record its execution evidence before it can be approved.");
        }

        var beforeJson = SerializeActionItemSnapshot(row);
        var now = DateTime.UtcNow;

        row.ApprovedByPersonId = request.ApprovedByPersonId;
        row.ApprovedAtUtc = now;
        row.ApprovalNotes = Trim(request.ApprovalNotes);
        row.UpdatedAtUtc = now;
        row.UpdatedByPersonId = actingPersonId;

        _dbContext.Add(BuildAuditEvent(
            row.TenantId, row.CorrelationId, actingPersonId, row.ProjectActionItemId,
            nameof(ProjectActionItem), AuditOperationCode.Update, beforeJson, SerializeActionItemSnapshot(row), now));

        await _dbContext.SaveChangesAsync(cancellationToken);
        return (await GetActionItemByIdAsync(row.ProjectActionItemId, cancellationToken))!;
    }

    public async Task DeleteActionItemAsync(Guid projectActionItemId, Guid actingPersonId, CancellationToken cancellationToken = default)
    {
        var row = await _dbContext.Set<ProjectActionItem>()
            .SingleOrDefaultAsync(x => x.ProjectActionItemId == projectActionItemId && !x.IsDeleted, cancellationToken)
            ?? throw new InvalidOperationException($"ProjectActionItem {projectActionItemId} was not found.");

        var beforeJson = SerializeActionItemSnapshot(row);
        var now = DateTime.UtcNow;

        row.IsDeleted = true;
        row.DeletedAtUtc = now;
        row.DeletedByPersonId = actingPersonId;
        row.UpdatedAtUtc = now;
        row.UpdatedByPersonId = actingPersonId;

        _dbContext.Add(BuildAuditEvent(
            row.TenantId, row.CorrelationId, actingPersonId, row.ProjectActionItemId,
            nameof(ProjectActionItem), AuditOperationCode.Delete, beforeJson, SerializeActionItemSnapshot(row), now));

        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    /*
     * Internal helpers
     */

    /// <summary>Recomputes IsLateWarning for every BehaviorReadiness action item of the
    /// initiative: true when its milestone's TargetDate falls on/after the go-live
    /// milestone's TargetDate (both must be known — never guessed).</summary>
    private async Task RecalculateLateWarningsAsync(Guid initiativeId, CancellationToken cancellationToken)
    {
        var milestones = await _dbContext.Set<ProjectMilestone>()
            .Where(x => x.InitiativeId == initiativeId && !x.IsDeleted)
            .ToListAsync(cancellationToken);

        var goLiveDate = milestones.Where(x => x.IsGoLive).Select(x => x.TargetDate).FirstOrDefault(d => d is not null);
        if (goLiveDate is null) return;

        var milestoneIds = milestones.Select(x => x.ProjectMilestoneId).ToList();
        var actionItems = await _dbContext.Set<ProjectActionItem>()
            .Where(x => milestoneIds.Contains(x.MilestoneId) && !x.IsDeleted && x.SourceTypeCode == ProjectActionItemSourceTypeCode.BehaviorReadiness)
            .ToListAsync(cancellationToken);

        var milestoneDates = milestones.ToDictionary(m => m.ProjectMilestoneId, m => m.TargetDate);
        foreach (var action in actionItems)
        {
            var actionDate = milestoneDates.GetValueOrDefault(action.MilestoneId);
            action.IsLateWarning = actionDate is not null && actionDate >= goLiveDate;
        }
    }

    private IQueryable<MilestoneRowWithLookups> QueryMilestonesWithLookups()
    {
        return _dbContext.Set<ProjectMilestone>()
            .AsNoTracking()
            .Select(r => new MilestoneRowWithLookups
            {
                Row = r,
                OwnerEmail = r.OwnerPerson != null ? r.OwnerPerson.Email : null,
            });
    }

    private IQueryable<ArtifactRowWithLookups> QueryMilestoneArtifactsWithLookups()
    {
        return _dbContext.Set<ProjectMilestoneArtifact>()
            .AsNoTracking()
            .Select(r => new ArtifactRowWithLookups
            {
                Row = r,
                UploadedByEmail = r.UploadedByPerson != null ? r.UploadedByPerson.Email : null,
            });
    }

    private IQueryable<ActionItemRowWithLookups> QueryActionItemsWithLookups()
    {
        return _dbContext.Set<ProjectActionItem>()
            .AsNoTracking()
            .Select(r => new ActionItemRowWithLookups
            {
                Row = r,
                OwnerEmail = r.OwnerPerson != null ? r.OwnerPerson.Email : null,
                ExecutedByEmail = r.ExecutedByPerson != null ? r.ExecutedByPerson.Email : null,
                ApprovedByEmail = r.ApprovedByPerson != null ? r.ApprovedByPerson.Email : null,
                ScopeTypeCode = r.RelatedChangeImpact != null ? r.RelatedChangeImpact.ChangeScope.ScopeType.Code : null,
                ScopeReferenceId = r.RelatedChangeImpact != null ? r.RelatedChangeImpact.ChangeScope.ReferenceId : null,
                RelatedTargetBehaviorStatement = r.RelatedTargetBehavior != null ? r.RelatedTargetBehavior.BehaviorStatement : null,
                RelatedChangeImpactStatement = r.RelatedChangeImpact != null ? r.RelatedChangeImpact.ImpactStatement : null,
            });
    }

    private async Task<ProjectMilestoneResponse?> GetMilestoneByIdAsync(Guid projectMilestoneId, CancellationToken cancellationToken, string language = "es")
    {
        var milestone = await QueryMilestonesWithLookups()
            .SingleOrDefaultAsync(x => x.Row.ProjectMilestoneId == projectMilestoneId, cancellationToken);
        if (milestone is null) return null;

        var actionItems = await QueryActionItemsWithLookups()
            .Where(x => x.Row.MilestoneId == projectMilestoneId && !x.Row.IsDeleted)
            .ToListAsync(cancellationToken);

        var (scopeReferenceNames, technologyModuleImpact, catalogOwners) = await ResolveScopeReferenceNamesAsync(actionItems, cancellationToken);
        var capabilities = await ResolveCapabilityLinksAsync(actionItems, actionItems.FirstOrDefault()?.Row.TenantId ?? milestone.Row.TenantId, cancellationToken);

        await EnsureCapabilityDocumentArtifactsAsync(actionItems, capabilities, language, cancellationToken);
        await EnsureProcessDocumentArtifactsAsync(actionItems, language, cancellationToken);

        var artifacts = await QueryMilestoneArtifactsWithLookups()
            .Where(x => x.Row.ProjectMilestoneId == projectMilestoneId && !x.Row.IsDeleted)
            .ToListAsync(cancellationToken);

        return ToMilestoneResponse(milestone, actionItems, artifacts, scopeReferenceNames, technologyModuleImpact, catalogOwners, capabilities);
    }

    private async Task<ProjectActionItemResponse?> GetActionItemByIdAsync(Guid projectActionItemId, CancellationToken cancellationToken)
    {
        var actionItem = await QueryActionItemsWithLookups()
            .Where(x => x.Row.ProjectActionItemId == projectActionItemId)
            .SingleOrDefaultAsync(cancellationToken);
        if (actionItem is null) return null;

        var (scopeReferenceNames, technologyModuleImpact, catalogOwners) = await ResolveScopeReferenceNamesAsync([actionItem], cancellationToken);
        var capabilities = await ResolveCapabilityLinksAsync([actionItem], actionItem.Row.TenantId, cancellationToken);
        return ToActionItemResponse(actionItem, scopeReferenceNames, technologyModuleImpact, catalogOwners, capabilities);
    }

    /// <summary>Batch-resolves ROLE, DEPARTMENT, PROCESS/POLICY, and TECHNOLOGY scope
    /// references into their real, already-registered catalog names (JobRole.Title /
    /// Department.Name / ProcessDocumentRecord.Title / TechnologyApplication.Name) —
    /// never a fabricated name. Keyed by ChangeScope.ReferenceId. Also returns, keyed
    /// by TechnologyApplicationId, the real Job Role/Department names scoped to any
    /// of that technology's registered modules — so a TECHNOLOGY-scoped action item
    /// can still surface WHO is impacted instead of showing no identified role.</summary>
    private async Task<(Dictionary<Guid, string> Names, Dictionary<Guid, (List<string> RoleNames, List<string> DepartmentNames)> TechnologyModuleImpact, Dictionary<Guid, (Guid? OwnerPersonId, string? OwnerName)> CatalogOwners)> ResolveScopeReferenceNamesAsync(
        IEnumerable<ActionItemRowWithLookups> actionItems, CancellationToken cancellationToken)
    {
        var roleIds = actionItems
            .Where(a => a.ScopeTypeCode == ScopeTypeCode.Role && a.ScopeReferenceId is not null)
            .Select(a => a.ScopeReferenceId!.Value)
            .Distinct()
            .ToList();
        var departmentIds = actionItems
            .Where(a => a.ScopeTypeCode == ScopeTypeCode.Department && a.ScopeReferenceId is not null)
            .Select(a => a.ScopeReferenceId!.Value)
            .Distinct()
            .ToList();
        var processIds = actionItems
            .Where(a => (a.ScopeTypeCode == ScopeTypeCode.Process || a.ScopeTypeCode == ScopeTypeCode.Policy) && a.ScopeReferenceId is not null)
            .Select(a => a.ScopeReferenceId!.Value)
            .Distinct()
            .ToList();
        var technologyIds = actionItems
            .Where(a => a.ScopeTypeCode == ScopeTypeCode.Technology && a.ScopeReferenceId is not null)
            .Select(a => a.ScopeReferenceId!.Value)
            .Distinct()
            .ToList();

        var result = new Dictionary<Guid, string>();

        if (roleIds.Count > 0)
        {
            var roles = await _dbContext.Set<HumanOS.Models.OrgStructure.JobRole>()
                .AsNoTracking()
                .Where(x => roleIds.Contains(x.JobRoleId))
                .Select(x => new { x.JobRoleId, x.Title })
                .ToListAsync(cancellationToken);
            foreach (var role in roles) result[role.JobRoleId] = role.Title;
        }

        if (departmentIds.Count > 0)
        {
            var departments = await _dbContext.Set<HumanOS.Models.OrgStructure.Department>()
                .AsNoTracking()
                .Where(x => departmentIds.Contains(x.DepartmentId))
                .Select(x => new { x.DepartmentId, x.Name })
                .ToListAsync(cancellationToken);
            foreach (var department in departments) result[department.DepartmentId] = department.Name;
        }

        var catalogOwnerIds = new Dictionary<Guid, Guid?>();
        if (processIds.Count > 0)
        {
            var processes = await _dbContext.Set<HumanOS.Models.Processes.ProcessDocumentRecord>()
                .AsNoTracking()
                .Where(x => processIds.Contains(x.ProcessDocumentId))
                .Select(x => new { x.ProcessDocumentId, x.Title, x.OwnerPersonId })
                .ToListAsync(cancellationToken);
            foreach (var process in processes)
            {
                result[process.ProcessDocumentId] = process.Title;
                catalogOwnerIds[process.ProcessDocumentId] = process.OwnerPersonId;
            }
        }

        if (technologyIds.Count > 0)
        {
            var technologies = await _dbContext.Set<HumanOS.EnterpriseEvolution.Technology.Models.TechnologyApplication>()
                .AsNoTracking()
                .Where(x => technologyIds.Contains(x.TechnologyApplicationId))
                .Select(x => new { x.TechnologyApplicationId, x.Name, x.OwnerPersonId })
                .ToListAsync(cancellationToken);
            foreach (var technology in technologies)
            {
                result[technology.TechnologyApplicationId] = technology.Name;
                catalogOwnerIds[technology.TechnologyApplicationId] = technology.OwnerPersonId;
            }
        }

        var technologyModuleImpact = new Dictionary<Guid, (List<string> RoleNames, List<string> DepartmentNames)>();
        if (technologyIds.Count > 0)
        {
            var moduleRows = await _dbContext.Set<HumanOS.EnterpriseEvolution.Technology.Models.TechnologyApplicationModule>()
                .AsNoTracking()
                .Include(x => x.ScopedJobRoles)
                .Include(x => x.ScopedDepartments)
                .Where(x => technologyIds.Contains(x.TechnologyApplicationId))
                .ToListAsync(cancellationToken);

            var moduleRoleIds = moduleRows.SelectMany(m => m.ScopedJobRoles.Select(r => r.JobRoleId)).Distinct().ToList();
            var moduleRoleNames = moduleRoleIds.Count == 0
                ? new Dictionary<Guid, string>()
                : await _dbContext.Set<HumanOS.Models.OrgStructure.JobRole>()
                    .AsNoTracking()
                    .Where(x => moduleRoleIds.Contains(x.JobRoleId))
                    .Select(x => new { x.JobRoleId, x.Title })
                    .ToDictionaryAsync(x => x.JobRoleId, x => x.Title, cancellationToken);

            var moduleDepartmentIds = moduleRows.SelectMany(m => m.ScopedDepartments.Select(d => d.DepartmentId)).Distinct().ToList();
            var moduleDepartmentNames = moduleDepartmentIds.Count == 0
                ? new Dictionary<Guid, string>()
                : await _dbContext.Set<HumanOS.Models.OrgStructure.Department>()
                    .AsNoTracking()
                    .Where(x => moduleDepartmentIds.Contains(x.DepartmentId))
                    .Select(x => new { x.DepartmentId, x.Name })
                    .ToDictionaryAsync(x => x.DepartmentId, x => x.Name, cancellationToken);

            foreach (var group in moduleRows.GroupBy(m => m.TechnologyApplicationId))
            {
                var roleNames = group.SelectMany(m => m.ScopedJobRoles.Select(r => r.JobRoleId))
                    .Distinct()
                    .Select(id => moduleRoleNames.TryGetValue(id, out var n) ? n : null)
                    .Where(n => n is not null)
                    .Select(n => n!)
                    .ToList();
                var departmentNames = group.SelectMany(m => m.ScopedDepartments.Select(d => d.DepartmentId))
                    .Distinct()
                    .Select(id => moduleDepartmentNames.TryGetValue(id, out var n) ? n : null)
                    .Where(n => n is not null)
                    .Select(n => n!)
                    .ToList();
                technologyModuleImpact[group.Key] = (roleNames, departmentNames);

                // A module's owner is more specific than the application-wide owner — use
                // it instead when exactly one distinct module owner is registered for this
                // technology, since picking among several conflicting module owners would be
                // a guess rather than a grounded fact.
                var distinctModuleOwnerIds = group.Select(m => m.OwnerPersonId).Where(id => id is not null).Distinct().ToList();
                if (distinctModuleOwnerIds.Count == 1)
                {
                    catalogOwnerIds[group.Key] = distinctModuleOwnerIds[0];
                }
            }
        }

        var catalogOwners = new Dictionary<Guid, (Guid? OwnerPersonId, string? OwnerName)>();
        var ownerPersonIds = catalogOwnerIds.Values.Where(id => id is not null).Select(id => id!.Value).Distinct().ToList();
        if (ownerPersonIds.Count > 0)
        {
            var ownerNames = await _dbContext.Set<Person>()
                .AsNoTracking()
                .Where(x => ownerPersonIds.Contains(x.PersonId))
                .Select(x => new { x.PersonId, x.Email })
                .ToDictionaryAsync(x => x.PersonId, x => x.Email, cancellationToken);
            foreach (var (referenceId, ownerPersonId) in catalogOwnerIds)
            {
                if (ownerPersonId is null) continue;
                catalogOwners[referenceId] = (ownerPersonId, ownerNames.TryGetValue(ownerPersonId.Value, out var email) ? email : null);
            }
        }

        return (result, technologyModuleImpact, catalogOwners);
    }

    private async Task<Dictionary<Guid, (Guid CapabilityId, string Name)>> ResolveCapabilityLinksAsync(
        IReadOnlyList<ActionItemRowWithLookups> actionItems,
        Guid tenantId,
        CancellationToken cancellationToken)
    {
        var trainingItems = actionItems.Where(x => x.Row.IsCapabilityEnablement).ToList();
        if (trainingItems.Count == 0)
        {
            return [];
        }

        var catalog = await _dbContext.Set<HumanOS.Models.Capabilities.Capability>()
            .AsNoTracking()
            .Where(x => x.IsActive && (x.OwnerTenantId == tenantId || x.OwnerTenantId == null))
            .Select(x => new { x.CapabilityId, x.Name })
            .ToListAsync(cancellationToken);

        var result = new Dictionary<Guid, (Guid CapabilityId, string Name)>();
        foreach (var item in trainingItems)
        {
            var match = catalog
                .Where(x => item.Row.ActionStatement.Contains(x.Name, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(x => x.Name.Length)
                .FirstOrDefault();
            if (match is not null)
            {
                result[item.Row.ProjectActionItemId] = (match.CapabilityId, match.Name);
            }
        }
        return result;
    }

    /// <summary>Auto-attaches the original source document of an already-existing,
    /// linked Capability (Studio course) as a milestone artifact, with no user
    /// upload required. A Capability generated from Studio's Structured Learning
    /// flow always shares its <see cref="HumanOS.Models.Capabilities.Capability.CapabilityId"/>
    /// with the originating <see cref="HumanOS.Models.Capabilities.Studio.StructuredLearningDocument.StructuredLearningDocumentId"/>
    /// (same convention used elsewhere, e.g. ProgramService.cs/PersonCareerPlanService.cs),
    /// so that id is used directly to look up the document's
    /// <see cref="HumanOS.Models.Capabilities.Studio.StructuredLearningDocument.SourceDocumentStoragePath"/>
    /// and reuse it by reference (no byte copy) in a new <see cref="ProjectMilestoneArtifact"/>
    /// row. Deliberately simple per product guidance: runs on every plan/milestone
    /// read, is idempotent (dedupes by StoragePath already present on the
    /// milestone), and silently skips when the action item has no uploader to
    /// attribute the artifact to.</summary>
    private async Task EnsureCapabilityDocumentArtifactsAsync(
        List<ActionItemRowWithLookups> actionItems,
        Dictionary<Guid, (Guid CapabilityId, string Name)> capabilityLinks,
        string language,
        CancellationToken cancellationToken)
    {
        var isEnglish = language.StartsWith("en", StringComparison.OrdinalIgnoreCase);
        if (capabilityLinks.Count == 0) return;

        foreach (var group in actionItems
            .Where(a => capabilityLinks.ContainsKey(a.Row.ProjectActionItemId))
            .GroupBy(a => a.Row.MilestoneId))
        {
            var milestoneId = group.Key;
            var capabilityIds = group.Select(a => capabilityLinks[a.Row.ProjectActionItemId].CapabilityId).Distinct().ToList();

            var documents = await _dbContext.Set<HumanOS.Models.Capabilities.Studio.StructuredLearningDocument>()
                .AsNoTracking()
                .Where(d => capabilityIds.Contains(d.StructuredLearningDocumentId) && d.SourceDocumentStoragePath != null)
                .Select(d => new { d.StructuredLearningDocumentId, d.DocumentName, d.SourceDocumentFileName, d.SourceDocumentStoragePath })
                .ToListAsync(cancellationToken);
            if (documents.Count == 0) continue;

            var existingPaths = await _dbContext.Set<ProjectMilestoneArtifact>()
                .Where(a => a.ProjectMilestoneId == milestoneId && !a.IsDeleted)
                .Select(a => a.StoragePath)
                .ToListAsync(cancellationToken);

            var added = false;
            foreach (var doc in documents)
            {
                if (doc.SourceDocumentStoragePath is null || existingPaths.Contains(doc.SourceDocumentStoragePath)) continue;

                var owner = group.FirstOrDefault(a => capabilityLinks[a.Row.ProjectActionItemId].CapabilityId == doc.StructuredLearningDocumentId);
                if (owner is null) continue;
                var uploadedByPersonId = owner.Row.OwnerPersonId ?? owner.Row.CreatedByPersonId;

                _dbContext.Add(new ProjectMilestoneArtifact
                {
                    ProjectMilestoneArtifactId = Guid.NewGuid(),
                    TenantId = owner.Row.TenantId,
                    ProjectMilestoneId = milestoneId,
                    Label = isEnglish ? $"Original document: {doc.DocumentName}" : $"Documento original: {doc.DocumentName}",
                    ArtifactTypeCode = ProjectMilestoneArtifactTypeCode.ProcessDocument,
                    Description = isEnglish
                        ? $"Source document for the Capability \"{doc.DocumentName}\", already generated in EngramsIQ Studio — attached automatically because this action is already linked to that Capability; there is no need to re-upload it."
                        : $"Documento fuente del Capability \"{doc.DocumentName}\", ya generado en EngramsIQ Studio — adjuntado automáticamente porque esta acción ya está vinculada a ese Capability; no es necesario volver a subirlo.",
                    FileName = doc.SourceDocumentFileName ?? "documento.pdf",
                    ContentType = "application/pdf",
                    StoragePath = doc.SourceDocumentStoragePath!,
                    UploadedByPersonId = uploadedByPersonId,
                    UploadedAtUtc = DateTime.UtcNow,
                    IsDeleted = false,
                });
                added = true;
            }
            if (added)
            {
                await _dbContext.SaveChangesAsync(cancellationToken);
            }
        }
    }

    /// <summary>Auto-attaches the original source PDF of an action item's already-existing
    /// linked business process (see <see cref="HumanOS.Models.Processes.ProcessDocumentRecord"/>,
    /// identified via <see cref="ActionItemRowWithLookups.ScopeTypeCode"/> PROCESS/POLICY +
    /// <see cref="ActionItemRowWithLookups.ScopeReferenceId"/>) as a milestone artifact — this is
    /// the common case: the business process document was created BEFORE this Project Plan existed
    /// (e.g. in Foundations &gt; Business Processes), so there is no reason to ask the user to
    /// re-upload it at execution time. Unlike <see cref="EnsureCapabilityDocumentArtifactsAsync"/>
    /// (which reuses a Studio blob path directly because Capability/StructuredLearningDocument share
    /// the same storage), the process's original PDF lives in a different storage service/schema
    /// (<see cref="IProcessDocumentStorageService"/>), so the bytes are actually copied once into the
    /// milestone's own artifact storage. Dedupes by Label (stable across re-uploads, unlike StoragePath
    /// which changes every copy) and silently skips when storage isn't configured, the process has no
    /// source PDF yet, or there's no valid uploader to attribute the artifact to.</summary>
    private async Task EnsureProcessDocumentArtifactsAsync(
        List<ActionItemRowWithLookups> actionItems,
        string language,
        CancellationToken cancellationToken)
    {
        var isEnglish = language.StartsWith("en", StringComparison.OrdinalIgnoreCase);
        if (!_materialStorage.IsConfigured || !_processDocumentStorage.IsConfigured) return;

        var linkedItems = actionItems
            .Where(a => (a.ScopeTypeCode == ScopeTypeCode.Process || a.ScopeTypeCode == ScopeTypeCode.Policy) && a.ScopeReferenceId is not null)
            .ToList();
        if (linkedItems.Count == 0) return;

        foreach (var group in linkedItems.GroupBy(a => a.Row.MilestoneId))
        {
            var milestoneId = group.Key;
            var processIds = group.Select(a => a.ScopeReferenceId!.Value).Distinct().ToList();

            var processes = await _dbContext.Set<HumanOS.Models.Processes.ProcessDocumentRecord>()
                .AsNoTracking()
                .Where(p => processIds.Contains(p.ProcessDocumentId))
                .Select(p => new { p.ProcessDocumentId, p.Title, p.StorageContainer, p.TenantId })
                .ToListAsync(cancellationToken);
            if (processes.Count == 0) continue;

            var existingLabels = await _dbContext.Set<ProjectMilestoneArtifact>()
                .Where(a => a.ProjectMilestoneId == milestoneId && !a.IsDeleted)
                .Select(a => a.Label)
                .ToListAsync(cancellationToken);

            var added = false;
            foreach (var process in processes)
            {
                // Dedupe against either language's label so toggling the UI language never
                // creates a second copy of the same auto-attached process document.
                var labelEs = $"Documento original: {process.Title}";
                var labelEn = $"Original document: {process.Title}";
                if (existingLabels.Contains(labelEs) || existingLabels.Contains(labelEn)) continue;
                var label = isEnglish ? labelEn : labelEs;

                var owner = group.FirstOrDefault(a => a.ScopeReferenceId == process.ProcessDocumentId);
                if (owner is null) continue;
                var uploadedByPersonId = owner.Row.OwnerPersonId ?? owner.Row.CreatedByPersonId;

                string fileName;
                byte[] fileBytes;
                try
                {
                    var organizationId = process.TenantId.ToString();
                    var documentId = process.ProcessDocumentId.ToString();
                    var structuredResult = await _processDocumentStorage.GetStructuredResultAsync(organizationId, documentId, cancellationToken);
                    if (structuredResult is null || string.IsNullOrWhiteSpace(structuredResult.SourceFile?.StoragePath)) continue;

                    await using var sourceStream = await _processDocumentStorage.DownloadSourcePdfAsync(
                        process.StorageContainer, structuredResult.SourceFile.StoragePath, cancellationToken);
                    using var buffer = new MemoryStream();
                    await sourceStream.CopyToAsync(buffer, cancellationToken);
                    fileBytes = buffer.ToArray();
                    fileName = string.IsNullOrWhiteSpace(structuredResult.SourceFile.FileName) ? "documento.pdf" : structuredResult.SourceFile.FileName;
                }
                catch (Exception)
                {
                    // Original PDF not retrievable (not yet uploaded, storage hiccup, etc.) — skip
                    // this process silently rather than failing the whole plan/milestone read.
                    continue;
                }

                using var uploadStream = new MemoryStream(fileBytes);
                var storagePath = await _materialStorage.UploadAsync(process.TenantId, fileName, uploadStream, "application/pdf", cancellationToken);

                _dbContext.Add(new ProjectMilestoneArtifact
                {
                    ProjectMilestoneArtifactId = Guid.NewGuid(),
                    TenantId = process.TenantId,
                    ProjectMilestoneId = milestoneId,
                    Label = label,
                    ArtifactTypeCode = ProjectMilestoneArtifactTypeCode.ProcessDocument,
                    Description = isEnglish
                        ? $"Original document of the process \"{process.Title}\" (Foundations > Business Processes) — attached automatically because this action is already linked to that process; there is no need to re-upload it."
                        : $"Documento original del proceso \"{process.Title}\" (Foundations > Business Processes) — adjuntado automáticamente porque esta acción ya está vinculada a ese proceso; no es necesario volver a subirlo.",
                    FileName = fileName,
                    ContentType = "application/pdf",
                    StoragePath = storagePath,
                    UploadedByPersonId = uploadedByPersonId,
                    UploadedAtUtc = DateTime.UtcNow,
                    IsDeleted = false,
                });
                added = true;
            }
            if (added)
            {
                try
                {
                    await _dbContext.SaveChangesAsync(cancellationToken);
                }
                catch (DbUpdateException)
                {
                    // Another concurrent request likely already inserted the same auto-attached
                    // artifact (race on the ensure-exists check above) — detach the pending rows
                    // and move on; the UX is identical either way since the artifact now exists.
                    foreach (var entry in _dbContext.ChangeTracker.Entries<ProjectMilestoneArtifact>().Where(e => e.State == EntityState.Added).ToList())
                    {
                        entry.State = EntityState.Detached;
                    }
                }
            }
        }
    }

    private static ProjectMilestoneResponse ToMilestoneResponse(
        MilestoneRowWithLookups m, List<ActionItemRowWithLookups> actionItems, List<ArtifactRowWithLookups> artifacts, Dictionary<Guid, string> scopeReferenceNames,
        Dictionary<Guid, (List<string> RoleNames, List<string> DepartmentNames)> technologyModuleImpact,
        Dictionary<Guid, (Guid? OwnerPersonId, string? OwnerName)> catalogOwners,
        Dictionary<Guid, (Guid CapabilityId, string Name)> capabilityLinks)
    {
        var r = m.Row;
        var mappedActionItems = actionItems.Select(a => ToActionItemResponse(a, scopeReferenceNames, technologyModuleImpact, catalogOwners, capabilityLinks)).ToList();

        // Fall back to the first action item's real catalog owner/artifact when the
        // milestone itself was saved without an explicit owner (e.g. created from an
        // older agent suggestion that didn't carry OwnerPersonId yet) — keeps
        // existing milestones showing the grounded facts without requiring a resave.
        var fallbackOwnerItem = r.OwnerPersonId is null
            ? mappedActionItems.FirstOrDefault(a => a.OwnerPersonId is not null)
            : null;
        var artifactItem = mappedActionItems.FirstOrDefault(a => a.RelatedScopeReferenceName is not null);

        return new ProjectMilestoneResponse
        {
            ProjectMilestoneId = r.ProjectMilestoneId,
            InitiativeId = r.InitiativeId,
            Name = r.Name,
            SequenceOrder = r.SequenceOrder,
            TargetDate = r.TargetDate,
            OwnerPersonId = r.OwnerPersonId ?? fallbackOwnerItem?.OwnerPersonId,
            OwnerPersonName = m.OwnerEmail ?? fallbackOwnerItem?.OwnerPersonName,
            IsGoLive = r.IsGoLive,
            WhatWillBeDelivered = r.WhatWillBeDelivered,
            WhoWillBeImpacted = r.WhoWillBeImpacted,
            ArtifactName = artifactItem?.RelatedScopeReferenceName,
            ArtifactTypeCode = artifactItem?.RelatedScopeTypeCode,
            Artifacts = artifacts
                .OrderBy(a => a.Row.UploadedAtUtc)
                .Select(a => new ProjectMilestoneArtifactResponse
                {
                    ProjectMilestoneArtifactId = a.Row.ProjectMilestoneArtifactId,
                    Label = a.Row.Label,
                    ArtifactTypeCode = a.Row.ArtifactTypeCode,
                    Description = a.Row.Description,
                    FileName = a.Row.FileName,
                    ContentType = a.Row.ContentType,
                    UploadedByPersonId = a.Row.UploadedByPersonId,
                    UploadedByName = a.UploadedByEmail,
                    UploadedAtUtc = a.Row.UploadedAtUtc,
                })
                .ToList(),
            ActionItems = mappedActionItems,
        };
    }

    private static ProjectActionItemResponse ToActionItemResponse(ActionItemRowWithLookups a, Dictionary<Guid, string> scopeReferenceNames,
        Dictionary<Guid, (List<string> RoleNames, List<string> DepartmentNames)> technologyModuleImpact,
        Dictionary<Guid, (Guid? OwnerPersonId, string? OwnerName)> catalogOwners,
        Dictionary<Guid, (Guid CapabilityId, string Name)> capabilityLinks)
    {
        var r = a.Row;
        var technologyModuleInfo = a.ScopeTypeCode == ScopeTypeCode.Technology && a.ScopeReferenceId is Guid techId
            && technologyModuleImpact.TryGetValue(techId, out var moduleImpact)
                ? moduleImpact
                : ((List<string> RoleNames, List<string> DepartmentNames)?)null;
        // When the action item itself was saved without an explicit owner, fall back to
        // the real catalog owner (Process owner, or Technology application/module owner)
        // so the UI never shows "Not assigned" when the data already exists elsewhere.
        var catalogOwner = r.OwnerPersonId is null && a.ScopeReferenceId is Guid ownerRefId
            && catalogOwners.TryGetValue(ownerRefId, out var owner)
                ? owner
                : ((Guid? OwnerPersonId, string? OwnerName)?)null;
        return new ProjectActionItemResponse
        {
            ProjectActionItemId = r.ProjectActionItemId,
            MilestoneId = r.MilestoneId,
            SourceTypeCode = r.SourceTypeCode,
            RelatedTargetBehaviorId = r.RelatedTargetBehaviorId,
            RelatedTargetBehaviorStatement = a.RelatedTargetBehaviorStatement,
            RelatedChangeImpactId = r.RelatedChangeImpactId,
            RelatedChangeImpactStatement = a.RelatedChangeImpactStatement,
            RelatedScopeTypeCode = a.ScopeTypeCode,
            RelatedScopeReferenceName = a.ScopeReferenceId is Guid refId && scopeReferenceNames.TryGetValue(refId, out var name)
                ? name
                : null,
            RelatedScopeReferenceId = a.ScopeReferenceId,
            ImpactedRoleNames = technologyModuleInfo?.RoleNames is { Count: > 0 } rn ? rn : null,
            ImpactedDepartmentNames = technologyModuleInfo?.DepartmentNames is { Count: > 0 } dn ? dn : null,
            ActionStatement = r.ActionStatement,
            OwnerPersonId = r.OwnerPersonId ?? catalogOwner?.OwnerPersonId,
            OwnerPersonName = a.OwnerEmail ?? catalogOwner?.OwnerName,
            OwnerRoleCode = r.OwnerRoleCode,
            ExpectedResult = r.ExpectedResult,
            IsCapabilityEnablement = r.IsCapabilityEnablement,
            LinkedCapabilityId = capabilityLinks.TryGetValue(r.ProjectActionItemId, out var capability) ? capability.CapabilityId : null,
            LinkedCapabilityName = capabilityLinks.TryGetValue(r.ProjectActionItemId, out capability) ? capability.Name : null,
            PhaseCode = r.PhaseCode,
            StatusCode = r.StatusCode,
            IsLateWarning = r.IsLateWarning,
            ExecutionNotes = r.ExecutionNotes,
            ExecutedByPersonId = r.ExecutedByPersonId,
            ExecutedByPersonName = a.ExecutedByEmail,
            ExecutedAtUtc = r.ExecutedAtUtc,
            ApprovedByPersonId = r.ApprovedByPersonId,
            ApprovedByPersonName = a.ApprovedByEmail,
            ApprovedAtUtc = r.ApprovedAtUtc,
            ApprovalNotes = r.ApprovalNotes,
        };
    }

    private static void ValidateDeliveryApproachCode(string? code)
    {
        if (string.IsNullOrWhiteSpace(code)) return;
        if (code.Trim() is not (ProjectDeliveryApproachCode.Sequential or ProjectDeliveryApproachCode.Iterative or ProjectDeliveryApproachCode.Hybrid))
        {
            throw new InvalidOperationException("DeliveryApproachCode must be one of Sequential, Iterative, Hybrid.");
        }
    }

    private static void ValidateMilestoneName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new InvalidOperationException("Milestone name is required.");
        }
    }

    private static void ValidateActionItemRequest(SaveProjectActionItemRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.ActionStatement))
        {
            throw new InvalidOperationException("ActionStatement is required.");
        }

        if (request.SourceTypeCode == ProjectActionItemSourceTypeCode.BehaviorReadiness)
        {
            if (request.RelatedTargetBehaviorId is null || request.RelatedChangeImpactId is not null)
            {
                throw new InvalidOperationException(
                    "BehaviorReadiness actions must set RelatedTargetBehaviorId and must not set RelatedChangeImpactId.");
            }
        }
        else if (request.SourceTypeCode == ProjectActionItemSourceTypeCode.ImpactRemediation)
        {
            if (request.RelatedChangeImpactId is null || request.RelatedTargetBehaviorId is not null)
            {
                throw new InvalidOperationException(
                    "ImpactRemediation actions must set RelatedChangeImpactId and must not set RelatedTargetBehaviorId.");
            }
        }
        else
        {
            throw new InvalidOperationException("SourceTypeCode must be BehaviorReadiness or ImpactRemediation.");
        }
    }

    private static string? Trim(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static AuditEvent BuildAuditEvent(
        Guid tenantId, Guid correlationId, Guid actingPersonId, Guid entityId, string entityType,
        string operationCode, string? beforeValuesJson, string? afterValuesJson, DateTime occurredAtUtc)
    {
        return new AuditEvent
        {
            AuditEventId = Guid.NewGuid(),
            TenantId = tenantId,
            CorrelationId = correlationId,
            ActorType = AuditActorType.User,
            ActorTenantUserPersonId = actingPersonId,
            EntityType = entityType,
            EntityId = entityId,
            OperationCode = operationCode,
            BeforeValuesJson = beforeValuesJson,
            AfterValuesJson = afterValuesJson,
            OccurredAtUtc = occurredAtUtc,
        };
    }

    private static string SerializeInitiativeSnapshot(TransformationInitiative row)
    {
        return System.Text.Json.JsonSerializer.Serialize(new
        {
            row.DeliveryApproachCode,
            row.ProjectOwnerPersonId,
            row.ProposedStartDate,
            row.TargetEffectiveDate,
            row.BenefitRealizationDate,
        });
    }

    private static string SerializeMilestoneSnapshot(ProjectMilestone row)
    {
        return System.Text.Json.JsonSerializer.Serialize(new
        {
            row.Name,
            row.SequenceOrder,
            row.TargetDate,
            row.OwnerPersonId,
            row.IsGoLive,
            row.IsDeleted,
        });
    }

    private static string SerializeActionItemSnapshot(ProjectActionItem row)
    {
        return System.Text.Json.JsonSerializer.Serialize(new
        {
            row.MilestoneId,
            row.SourceTypeCode,
            row.ActionStatement,
            row.OwnerPersonId,
            row.OwnerRoleCode,
            row.StatusCode,
            row.ExecutionNotes,
            row.ExecutedByPersonId,
            row.ExecutedAtUtc,
            row.ApprovedByPersonId,
            row.ApprovedAtUtc,
            row.ApprovalNotes,
            row.IsDeleted,
        });
    }

    private sealed class MilestoneRowWithLookups
    {
        public ProjectMilestone Row { get; set; } = null!;
        public string? OwnerEmail { get; set; }
    }

    private sealed class ArtifactRowWithLookups
    {
        public ProjectMilestoneArtifact Row { get; set; } = null!;
        public string? UploadedByEmail { get; set; }
    }

    private sealed class ActionItemRowWithLookups
    {
        public ProjectActionItem Row { get; set; } = null!;
        public string? OwnerEmail { get; set; }
        public string? ExecutedByEmail { get; set; }
        public string? ApprovedByEmail { get; set; }
        public string? ScopeTypeCode { get; set; }
        public Guid? ScopeReferenceId { get; set; }
        public string? RelatedTargetBehaviorStatement { get; set; }
        public string? RelatedChangeImpactStatement { get; set; }
    }
}
