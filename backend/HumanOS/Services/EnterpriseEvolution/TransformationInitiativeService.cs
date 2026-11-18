using HumanOS.Contracts.EnterpriseEvolution;
using HumanOS.Data;
using HumanOS.EnterpriseEvolution.Audit.Models;
using HumanOS.EnterpriseEvolution.Transformation.Models;
using Microsoft.EntityFrameworkCore;

namespace HumanOS.Services.EnterpriseEvolution;

/// <summary>CRUD for <see cref="TransformationInitiative"/> — the tenant-scoped
/// root of an Enterprise Evolution change ("el cambio"). Implements MVP
/// Workflow Step 1 ("Create change": TransformationInitiative + AuditEvent,
/// one atomic write) and the corresponding reads/update/soft-delete.
///
/// <see cref="HumanOS.EnterpriseEvolution.Audit.Models.AuditEvent"/> rows are
/// written in the SAME <see cref="HumanOsDbContext.SaveChangesAsync"/> call as
/// the business row they describe, so both succeed or fail together.</summary>
public sealed class TransformationInitiativeService
{
    private readonly HumanOsDbContext _dbContext;

    public TransformationInitiativeService(HumanOsDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    /// <summary>Every non-deleted initiative for a tenant, newest first.</summary>
    public async Task<IReadOnlyList<TransformationInitiativeResponse>> GetByTenantAsync(
        Guid tenantId,
        CancellationToken cancellationToken = default)
    {
        var initiatives = await QueryWithLookups()
            .Where(x => x.Initiative.TenantId == tenantId && !x.Initiative.IsDeleted)
            .OrderByDescending(x => x.Initiative.CreatedAtUtc)
            .ToListAsync(cancellationToken);

        var displayNames = await ResolveDisplayNamesAsync(
            initiatives.SelectMany(x => new[] { x.Initiative.SponsorPersonId, x.Initiative.TransformationLeadPersonId }),
            cancellationToken);

        return initiatives.Select(x => ToResponse(x, displayNames)).ToList();
    }

    public async Task<TransformationInitiativeResponse?> GetByIdAsync(
        Guid initiativeId,
        CancellationToken cancellationToken = default)
    {
        var row = await QueryWithLookups()
            .SingleOrDefaultAsync(x => x.Initiative.InitiativeId == initiativeId && !x.Initiative.IsDeleted, cancellationToken);

        if (row is null) return null;

        var displayNames = await ResolveDisplayNamesAsync(
            [row.Initiative.SponsorPersonId, row.Initiative.TransformationLeadPersonId],
            cancellationToken);

        return ToResponse(row, displayNames);
    }

    /// <summary>MVP Workflow Step 1: "Create change" — inserts the initiative in
    /// DRAFT/INITIATE and an AuditEvent(CREATE) in one transaction.</summary>
    public async Task<TransformationInitiativeResponse> CreateAsync(
        Guid tenantId,
        SaveTransformationInitiativeRequest request,
        Guid actingPersonId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.InitiativeName) || request.InitiativeName.Trim().Length < 5)
        {
            throw new InvalidOperationException("InitiativeName must be at least 5 characters.");
        }

        await ValidateReferencesAsync(tenantId, request, cancellationToken);

        var initialStatus = await _dbContext.Set<TransformationStatusType>()
            .AsNoTracking()
            .SingleAsync(s => s.IsInitial, cancellationToken);

        var initialStage = await _dbContext.Set<TransformationLifecycleStageType>()
            .AsNoTracking()
            .SingleAsync(s => s.Code == TransformationLifecycleStageTypeCode.Initiate, cancellationToken);

        var sourceSystemTypeId = request.SourceSystemTypeId
            ?? (await _dbContext.Set<SourceSystemType>()
                .AsNoTracking()
                .SingleAsync(s => s.Code == SourceSystemTypeCode.EngramsIq, cancellationToken)).TypeId;

        var now = DateTime.UtcNow;
        var correlationId = Guid.NewGuid();

        var initiative = new TransformationInitiative
        {
            InitiativeId = Guid.NewGuid(),
            TenantId = tenantId,
            InitiativeNumber = await GenerateInitiativeNumberAsync(tenantId, now, cancellationToken),
            InitiativeName = request.InitiativeName.Trim(),
            Summary = NullIfBlank(request.Summary),
            StatusTypeId = initialStatus.TransformationStatusTypeId,
            LifecycleStageTypeId = initialStage.TypeId,
            PriorityTypeId = request.PriorityTypeId,
            SponsorPersonId = request.SponsorPersonId,
            TransformationLeadPersonId = request.TransformationLeadPersonId,
            RequestingDepartmentId = request.RequestingDepartmentId,
            ProposedStartDate = request.ProposedStartDate,
            TargetEffectiveDate = request.TargetEffectiveDate,
            BenefitRealizationDate = request.BenefitRealizationDate,
            SourceSystemTypeId = sourceSystemTypeId,
            SourceRecordKey = NullIfBlank(request.SourceRecordKey),
            CreatedAtUtc = now,
            CreatedByPersonId = actingPersonId,
            UpdatedAtUtc = now,
            UpdatedByPersonId = actingPersonId,
            CorrelationId = correlationId,
            IsDeleted = false,
        };

        _dbContext.Add(initiative);
        _dbContext.Add(BuildAuditEvent(
            tenantId, correlationId, actingPersonId, initiative.InitiativeId,
            AuditOperationCode.Create, beforeValuesJson: null, afterValuesJson: SerializeSnapshot(initiative), now));

        await _dbContext.SaveChangesAsync(cancellationToken);

        return (await GetByIdAsync(initiative.InitiativeId, cancellationToken))!;
    }

    /// <summary>Updates the mutable fields of an initiative. Status and lifecycle
    /// stage are not editable here — they move only through dedicated workflow
    /// transitions (future endpoints), consistent with the MVP Workflow doc.</summary>
    public async Task<TransformationInitiativeResponse?> UpdateAsync(
        Guid initiativeId,
        SaveTransformationInitiativeRequest request,
        Guid actingPersonId,
        CancellationToken cancellationToken = default)
    {
        var initiative = await _dbContext.Set<TransformationInitiative>()
            .SingleOrDefaultAsync(x => x.InitiativeId == initiativeId && !x.IsDeleted, cancellationToken);

        if (initiative is null) return null;

        if (string.IsNullOrWhiteSpace(request.InitiativeName) || request.InitiativeName.Trim().Length < 5)
        {
            throw new InvalidOperationException("InitiativeName must be at least 5 characters.");
        }

        await ValidateReferencesAsync(initiative.TenantId, request, cancellationToken);

        var beforeJson = SerializeSnapshot(initiative);

        initiative.InitiativeName = request.InitiativeName.Trim();
        initiative.Summary = NullIfBlank(request.Summary);
        initiative.PriorityTypeId = request.PriorityTypeId;
        initiative.SponsorPersonId = request.SponsorPersonId;
        initiative.TransformationLeadPersonId = request.TransformationLeadPersonId;
        initiative.RequestingDepartmentId = request.RequestingDepartmentId;
        initiative.ProposedStartDate = request.ProposedStartDate;
        initiative.TargetEffectiveDate = request.TargetEffectiveDate;
        initiative.BenefitRealizationDate = request.BenefitRealizationDate;
        initiative.SourceRecordKey = NullIfBlank(request.SourceRecordKey);

        var now = DateTime.UtcNow;
        initiative.UpdatedAtUtc = now;
        initiative.UpdatedByPersonId = actingPersonId;

        _dbContext.Add(BuildAuditEvent(
            initiative.TenantId, initiative.CorrelationId, actingPersonId, initiative.InitiativeId,
            AuditOperationCode.Update, beforeJson, SerializeSnapshot(initiative), now));

        await _dbContext.SaveChangesAsync(cancellationToken);

        return await GetByIdAsync(initiativeId, cancellationToken);
    }

    /// <summary>Soft-deletes the initiative (IsDeleted=1) and records an
    /// AuditEvent(DELETE) in the same transaction.</summary>
    public async Task<bool> DeactivateAsync(
        Guid initiativeId,
        Guid actingPersonId,
        CancellationToken cancellationToken = default)
    {
        var initiative = await _dbContext.Set<TransformationInitiative>()
            .SingleOrDefaultAsync(x => x.InitiativeId == initiativeId && !x.IsDeleted, cancellationToken);

        if (initiative is null) return false;

        var beforeJson = SerializeSnapshot(initiative);

        var now = DateTime.UtcNow;
        initiative.IsDeleted = true;
        initiative.DeletedAtUtc = now;
        initiative.DeletedByPersonId = actingPersonId;
        initiative.UpdatedAtUtc = now;
        initiative.UpdatedByPersonId = actingPersonId;

        _dbContext.Add(BuildAuditEvent(
            initiative.TenantId, initiative.CorrelationId, actingPersonId, initiative.InitiativeId,
            AuditOperationCode.Delete, beforeJson, SerializeSnapshot(initiative), now));

        await _dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }

    /*
     * Internal helpers
     */

    private IQueryable<InitiativeWithLookups> QueryWithLookups()
    {
        return _dbContext.Set<TransformationInitiative>()
            .AsNoTracking()
            .Select(i => new InitiativeWithLookups
            {
                Initiative = i,
                StatusCode = i.StatusType.Code,
                StatusName = i.StatusType.Name,
                LifecycleStageCode = i.LifecycleStageType.Code,
                LifecycleStageName = i.LifecycleStageType.Name,
                PriorityCode = i.PriorityType != null ? i.PriorityType.Code : null,
                RequestingDepartmentName = i.RequestingDepartment != null ? i.RequestingDepartment.Name : null,
            });
    }

    private async Task ValidateReferencesAsync(
        Guid tenantId,
        SaveTransformationInitiativeRequest request,
        CancellationToken cancellationToken)
    {
        if (request.SponsorPersonId is Guid sponsorId
            && !await _dbContext.People.AnyAsync(p => p.PersonId == sponsorId && p.TenantId == tenantId, cancellationToken))
        {
            throw new InvalidOperationException($"Sponsor person {sponsorId} does not belong to this tenant.");
        }

        if (request.TransformationLeadPersonId is Guid leadId
            && !await _dbContext.People.AnyAsync(p => p.PersonId == leadId && p.TenantId == tenantId, cancellationToken))
        {
            throw new InvalidOperationException($"Transformation lead person {leadId} does not belong to this tenant.");
        }

        if (request.RequestingDepartmentId is Guid departmentId
            && !await _dbContext.Departments.AnyAsync(d => d.DepartmentId == departmentId && d.TenantId == tenantId, cancellationToken))
        {
            throw new InvalidOperationException($"Requesting department {departmentId} does not belong to this tenant.");
        }

        if (request.ProposedStartDate is not null && request.TargetEffectiveDate is not null
            && request.ProposedStartDate > request.TargetEffectiveDate)
        {
            throw new InvalidOperationException("ProposedStartDate cannot be after TargetEffectiveDate.");
        }

        if (request.TargetEffectiveDate is not null && request.BenefitRealizationDate is not null
            && request.TargetEffectiveDate > request.BenefitRealizationDate)
        {
            throw new InvalidOperationException("TargetEffectiveDate cannot be after BenefitRealizationDate.");
        }
    }

    /// <summary>Formats TR-YYYY-NNNNN, unique per tenant, NNNNN sequential
    /// within the current UTC year.</summary>
    private async Task<string> GenerateInitiativeNumberAsync(
        Guid tenantId,
        DateTime nowUtc,
        CancellationToken cancellationToken)
    {
        var year = nowUtc.Year;
        var prefix = $"TR-{year}-";

        var countThisYear = await _dbContext.Set<TransformationInitiative>()
            .IgnoreQueryFilters()
            .CountAsync(x => x.TenantId == tenantId && x.InitiativeNumber.StartsWith(prefix), cancellationToken);

        return $"{prefix}{(countThisYear + 1):D5}";
    }

    private static AuditEvent BuildAuditEvent(
        Guid tenantId,
        Guid correlationId,
        Guid actingPersonId,
        Guid entityId,
        string operationCode,
        string? beforeValuesJson,
        string? afterValuesJson,
        DateTime occurredAtUtc)
    {
        return new AuditEvent
        {
            AuditEventId = Guid.NewGuid(),
            TenantId = tenantId,
            CorrelationId = correlationId,
            ActorType = AuditActorType.User,
            ActorTenantUserPersonId = actingPersonId,
            EntityType = nameof(TransformationInitiative),
            EntityId = entityId,
            OperationCode = operationCode,
            BeforeValuesJson = beforeValuesJson,
            AfterValuesJson = afterValuesJson,
            OccurredAtUtc = occurredAtUtc,
        };
    }

    private static string SerializeSnapshot(TransformationInitiative initiative)
    {
        return System.Text.Json.JsonSerializer.Serialize(new
        {
            initiative.InitiativeNumber,
            initiative.InitiativeName,
            initiative.Summary,
            initiative.StatusTypeId,
            initiative.LifecycleStageTypeId,
            initiative.PriorityTypeId,
            initiative.SponsorPersonId,
            initiative.TransformationLeadPersonId,
            initiative.RequestingDepartmentId,
            initiative.ProposedStartDate,
            initiative.TargetEffectiveDate,
            initiative.BenefitRealizationDate,
            initiative.SourceRecordKey,
            initiative.IsDeleted,
        });
    }

    private static string? NullIfBlank(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private async Task<Dictionary<Guid, string>> ResolveDisplayNamesAsync(
        IEnumerable<Guid?> personIds,
        CancellationToken cancellationToken)
    {
        var ids = personIds.Where(id => id.HasValue).Select(id => id!.Value).Distinct().ToList();
        if (ids.Count == 0) return [];

        return await _dbContext.PersonProfiles
            .AsNoTracking()
            .Where(pp => ids.Contains(pp.PersonId) && pp.DisplayName != null)
            .ToDictionaryAsync(pp => pp.PersonId, pp => pp.DisplayName!, cancellationToken);
    }

    private static TransformationInitiativeResponse ToResponse(
        InitiativeWithLookups row,
        Dictionary<Guid, string> displayNames)
    {
        var i = row.Initiative;
        return new TransformationInitiativeResponse
        {
            InitiativeId = i.InitiativeId,
            TenantId = i.TenantId,
            InitiativeNumber = i.InitiativeNumber,
            InitiativeName = i.InitiativeName,
            Summary = i.Summary,
            StatusTypeId = i.StatusTypeId,
            StatusCode = row.StatusCode,
            StatusName = row.StatusName,
            LifecycleStageTypeId = i.LifecycleStageTypeId,
            LifecycleStageCode = row.LifecycleStageCode,
            LifecycleStageName = row.LifecycleStageName,
            PriorityTypeId = i.PriorityTypeId,
            PriorityCode = row.PriorityCode,
            SponsorPersonId = i.SponsorPersonId,
            SponsorDisplayName = i.SponsorPersonId.HasValue && displayNames.TryGetValue(i.SponsorPersonId.Value, out var sponsorName) ? sponsorName : null,
            TransformationLeadPersonId = i.TransformationLeadPersonId,
            TransformationLeadDisplayName = i.TransformationLeadPersonId.HasValue && displayNames.TryGetValue(i.TransformationLeadPersonId.Value, out var leadName) ? leadName : null,
            RequestingDepartmentId = i.RequestingDepartmentId,
            RequestingDepartmentName = row.RequestingDepartmentName,
            ProposedStartDate = i.ProposedStartDate,
            TargetEffectiveDate = i.TargetEffectiveDate,
            BenefitRealizationDate = i.BenefitRealizationDate,
            SourceSystemTypeId = i.SourceSystemTypeId,
            SourceRecordKey = i.SourceRecordKey,
            CurrentDraftNarrativeVersionId = i.CurrentDraftNarrativeVersionId,
            CurrentApprovedNarrativeVersionId = i.CurrentApprovedNarrativeVersionId,
            CreatedAtUtc = i.CreatedAtUtc,
            UpdatedAtUtc = i.UpdatedAtUtc,
        };
    }

    private sealed class InitiativeWithLookups
    {
        public TransformationInitiative Initiative { get; set; } = null!;
        public string StatusCode { get; set; } = null!;
        public string StatusName { get; set; } = null!;
        public string LifecycleStageCode { get; set; } = null!;
        public string LifecycleStageName { get; set; } = null!;
        public string? PriorityCode { get; set; }
        public string? RequestingDepartmentName { get; set; }
    }
}
