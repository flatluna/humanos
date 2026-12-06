using HumanOS.Contracts.EnterpriseEvolution;
using HumanOS.Data;
using HumanOS.EnterpriseEvolution.Audit.Models;
using HumanOS.EnterpriseEvolution.ChangeNarrative.Models;
using HumanOS.EnterpriseEvolution.Transformation.Models;
using Microsoft.EntityFrameworkCore;

namespace HumanOS.Services.EnterpriseEvolution;

/// <summary>CRUD for cm.ChangeScope rows (in/out/to-be-confirmed boundary elements)
/// of the current DRAFT narrative version of an initiative — MVP wizard Step 3
/// ("Scope &amp; Behavior").</summary>
public sealed class ChangeScopeService
{
    private readonly HumanOsDbContext _dbContext;

    public ChangeScopeService(HumanOsDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<List<ChangeScopeResponse>> ListByInitiativeAsync(
        Guid initiativeId,
        CancellationToken cancellationToken = default)
    {
        var narrativeVersionId = await GetDraftNarrativeVersionIdAsync(initiativeId, cancellationToken);
        if (narrativeVersionId is null) return [];

        return await QueryWithLookups()
            .Where(x => x.Row.NarrativeVersionId == narrativeVersionId && !x.Row.IsDeleted)
            .OrderBy(x => x.Row.CreatedAtUtc)
            .Select(x => ToResponse(x))
            .ToListAsync(cancellationToken);
    }

    public async Task<ChangeScopeResponse> CreateAsync(
        Guid initiativeId,
        SaveChangeScopeRequest request,
        Guid actingPersonId,
        CancellationToken cancellationToken = default)
    {
        ValidateRequest(request);
        await ValidateCurrentStateAsync(request, cancellationToken);

        var initiative = await _dbContext.Set<TransformationInitiative>()
            .SingleOrDefaultAsync(x => x.InitiativeId == initiativeId && !x.IsDeleted, cancellationToken)
            ?? throw new InvalidOperationException($"Initiative {initiativeId} was not found.");

        if (initiative.CurrentDraftNarrativeVersionId is null)
        {
            throw new InvalidOperationException("Save the Narrative step before adding Scope elements.");
        }

        var now = DateTime.UtcNow;
        var inclusionTypeId = request.InclusionTypeId
            ?? (await _dbContext.Set<InclusionType>().AsNoTracking()
                .SingleAsync(t => t.Code == InclusionTypeCode.ToBeConfirmed, cancellationToken)).TypeId;
        var confidenceTypeId = request.InformationConfidenceTypeId
            ?? (await _dbContext.Set<InformationConfidenceType>().AsNoTracking()
                .SingleAsync(t => t.Code == InformationConfidenceTypeCode.Preliminary, cancellationToken)).TypeId;

        var correlationId = Guid.NewGuid();
        var row = new ChangeScope
        {
            ChangeScopeId = Guid.NewGuid(),
            TenantId = initiative.TenantId,
            NarrativeVersionId = initiative.CurrentDraftNarrativeVersionId.Value,
            ScopeTypeId = request.ScopeTypeId,
            ReferenceId = request.ReferenceId,
            InclusionTypeId = inclusionTypeId,
            ChangeTypeId = request.ChangeTypeId,
            ScopeStatement = request.ScopeStatement.Trim(),
            CurrentStateStatement = NullIfBlank(request.CurrentStateStatement),
            InformationConfidenceTypeId = confidenceTypeId,
            ContributorRoleTypeId = request.ContributorRoleTypeId,
            ChangeItemId = request.ChangeItemId,
            CreatedAtUtc = now,
            CreatedByPersonId = actingPersonId,
            UpdatedAtUtc = now,
            UpdatedByPersonId = actingPersonId,
            CorrelationId = correlationId,
            IsDeleted = false,
        };

        _dbContext.Add(row);
        _dbContext.Add(BuildAuditEvent(
            initiative.TenantId, correlationId, actingPersonId, row.ChangeScopeId,
            AuditOperationCode.Create, beforeValuesJson: null, SerializeSnapshot(row), now));

        await _dbContext.SaveChangesAsync(cancellationToken);
        return (await GetByIdAsync(row.ChangeScopeId, cancellationToken))!;
    }

    public async Task<ChangeScopeResponse> UpdateAsync(
        Guid changeScopeId,
        SaveChangeScopeRequest request,
        Guid actingPersonId,
        CancellationToken cancellationToken = default)
    {
        ValidateRequest(request);
        await ValidateCurrentStateAsync(request, cancellationToken);

        var row = await _dbContext.Set<ChangeScope>()
            .SingleOrDefaultAsync(x => x.ChangeScopeId == changeScopeId && !x.IsDeleted, cancellationToken)
            ?? throw new InvalidOperationException($"ChangeScope {changeScopeId} was not found.");

        var beforeJson = SerializeSnapshot(row);
        var now = DateTime.UtcNow;

        row.ScopeTypeId = request.ScopeTypeId;
        row.ReferenceId = request.ReferenceId;
        row.InclusionTypeId = request.InclusionTypeId ?? row.InclusionTypeId;
        row.ChangeTypeId = request.ChangeTypeId;
        row.ScopeStatement = request.ScopeStatement.Trim();
        row.CurrentStateStatement = NullIfBlank(request.CurrentStateStatement);
        row.InformationConfidenceTypeId = request.InformationConfidenceTypeId ?? row.InformationConfidenceTypeId;
        row.ContributorRoleTypeId = request.ContributorRoleTypeId;
        row.ChangeItemId = request.ChangeItemId;
        row.UpdatedAtUtc = now;
        row.UpdatedByPersonId = actingPersonId;

        _dbContext.Add(BuildAuditEvent(
            row.TenantId, row.CorrelationId, actingPersonId, row.ChangeScopeId,
            AuditOperationCode.Update, beforeJson, SerializeSnapshot(row), now));

        await _dbContext.SaveChangesAsync(cancellationToken);
        return (await GetByIdAsync(row.ChangeScopeId, cancellationToken))!;
    }

    public async Task DeleteAsync(Guid changeScopeId, Guid actingPersonId, CancellationToken cancellationToken = default)
    {
        var row = await _dbContext.Set<ChangeScope>()
            .SingleOrDefaultAsync(x => x.ChangeScopeId == changeScopeId && !x.IsDeleted, cancellationToken)
            ?? throw new InvalidOperationException($"ChangeScope {changeScopeId} was not found.");

        var beforeJson = SerializeSnapshot(row);
        var now = DateTime.UtcNow;

        row.IsDeleted = true;
        row.DeletedAtUtc = now;
        row.DeletedByPersonId = actingPersonId;
        row.UpdatedAtUtc = now;
        row.UpdatedByPersonId = actingPersonId;

        _dbContext.Add(BuildAuditEvent(
            row.TenantId, row.CorrelationId, actingPersonId, row.ChangeScopeId,
            AuditOperationCode.Delete, beforeJson, SerializeSnapshot(row), now));

        await _dbContext.SaveChangesAsync(cancellationToken);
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

    private async Task<ChangeScopeResponse?> GetByIdAsync(Guid changeScopeId, CancellationToken cancellationToken)
    {
        return await QueryWithLookups()
            .Where(x => x.Row.ChangeScopeId == changeScopeId)
            .Select(x => ToResponse(x))
            .SingleOrDefaultAsync(cancellationToken);
    }

    private IQueryable<RowWithLookups> QueryWithLookups()
    {
        return _dbContext.Set<ChangeScope>()
            .AsNoTracking()
            .Select(r => new RowWithLookups
            {
                Row = r,
                ScopeTypeCode = r.ScopeType.Code,
                InclusionTypeCode = r.InclusionType.Code,
                ChangeTypeCode = r.ChangeType != null ? r.ChangeType.Code : null,
                InformationConfidenceCode = r.InformationConfidenceType.Code,
                ContributorRoleTypeCode = r.ContributorRoleType != null ? r.ContributorRoleType.Code : null,
            });
    }

    private static void ValidateRequest(SaveChangeScopeRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.ScopeStatement))
        {
            throw new InvalidOperationException("ScopeStatement is required.");
        }

        if (request.ScopeStatement.Trim().Length > 1000)
        {
            throw new InvalidOperationException("ScopeStatement must be at most 1,000 characters.");
        }

        if (request.CurrentStateStatement?.Trim().Length > 2000)
        {
            throw new InvalidOperationException("CurrentStateStatement must be at most 2,000 characters.");
        }
    }

    /// <summary>CurrentStateStatement only applies to Process/Policy scope
    /// elements (see <see cref="ChangeScope.CurrentStateStatement"/> remarks);
    /// other scope types don't have a current/future state of their own.</summary>
    private async Task ValidateCurrentStateAsync(SaveChangeScopeRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.CurrentStateStatement))
        {
            return;
        }

        var scopeTypeCode = await _dbContext.Set<ScopeType>()
            .Where(x => x.TypeId == request.ScopeTypeId)
            .Select(x => x.Code)
            .SingleOrDefaultAsync(cancellationToken);

        if (scopeTypeCode != ScopeTypeCode.Process && scopeTypeCode != ScopeTypeCode.Policy)
        {
            throw new InvalidOperationException(
                "CurrentStateStatement only applies when ScopeTypeId is Process or Policy.");
        }
    }

    private static string? NullIfBlank(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static AuditEvent BuildAuditEvent(
        Guid tenantId, Guid correlationId, Guid actingPersonId, Guid entityId,
        string operationCode, string? beforeValuesJson, string? afterValuesJson, DateTime occurredAtUtc)
    {
        return new AuditEvent
        {
            AuditEventId = Guid.NewGuid(),
            TenantId = tenantId,
            CorrelationId = correlationId,
            ActorType = AuditActorType.User,
            ActorTenantUserPersonId = actingPersonId,
            EntityType = nameof(ChangeScope),
            EntityId = entityId,
            OperationCode = operationCode,
            BeforeValuesJson = beforeValuesJson,
            AfterValuesJson = afterValuesJson,
            OccurredAtUtc = occurredAtUtc,
        };
    }

    private static string SerializeSnapshot(ChangeScope row)
    {
        return System.Text.Json.JsonSerializer.Serialize(new
        {
            row.ScopeTypeId,
            row.ReferenceId,
            row.InclusionTypeId,
            row.ChangeTypeId,
            row.ScopeStatement,
            row.CurrentStateStatement,
            row.InformationConfidenceTypeId,
            row.ContributorRoleTypeId,
            row.ChangeItemId,
            row.IsDeleted,
        });
    }

    private static ChangeScopeResponse ToResponse(RowWithLookups x)
    {
        var r = x.Row;
        return new ChangeScopeResponse
        {
            ChangeScopeId = r.ChangeScopeId,
            TenantId = r.TenantId,
            NarrativeVersionId = r.NarrativeVersionId,
            ScopeTypeId = r.ScopeTypeId,
            ScopeTypeCode = x.ScopeTypeCode,
            ReferenceId = r.ReferenceId,
            InclusionTypeId = r.InclusionTypeId,
            InclusionTypeCode = x.InclusionTypeCode,
            ChangeTypeId = r.ChangeTypeId,
            ChangeTypeCode = x.ChangeTypeCode,
            ScopeStatement = r.ScopeStatement,
            CurrentStateStatement = r.CurrentStateStatement,
            InformationConfidenceTypeId = r.InformationConfidenceTypeId,
            InformationConfidenceCode = x.InformationConfidenceCode,
            ContributorRoleTypeId = r.ContributorRoleTypeId,
            ContributorRoleTypeCode = x.ContributorRoleTypeCode,
            ChangeItemId = r.ChangeItemId,
            CreatedAtUtc = r.CreatedAtUtc,
            UpdatedAtUtc = r.UpdatedAtUtc,
        };
    }

    private sealed class RowWithLookups
    {
        public ChangeScope Row { get; init; } = null!;
        public string ScopeTypeCode { get; init; } = null!;
        public string InclusionTypeCode { get; init; } = null!;
        public string? ChangeTypeCode { get; init; }
        public string InformationConfidenceCode { get; init; } = null!;
        public string? ContributorRoleTypeCode { get; init; }
    }
}
