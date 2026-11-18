using HumanOS.Contracts.EnterpriseEvolution;
using HumanOS.Data;
using HumanOS.EnterpriseEvolution.Audit.Models;
using HumanOS.EnterpriseEvolution.ChangeNarrative.Models;
using HumanOS.EnterpriseEvolution.Transformation.Models;
using Microsoft.EntityFrameworkCore;

namespace HumanOS.Services.EnterpriseEvolution;

/// <summary>CRUD for cm.ChangeImpact rows (the organizational effects created by a
/// Scope element) of the current DRAFT narrative version of an initiative — MVP
/// wizard Step 3 ("Scope &amp; Behavior"), sitting between Scope Boundaries and
/// Target Behaviors.</summary>
public sealed class ChangeImpactService
{
    private readonly HumanOsDbContext _dbContext;

    public ChangeImpactService(HumanOsDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<List<ChangeImpactResponse>> ListByInitiativeAsync(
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

    public async Task<ChangeImpactResponse> CreateAsync(
        Guid initiativeId,
        SaveChangeImpactRequest request,
        Guid actingPersonId,
        CancellationToken cancellationToken = default)
    {
        ValidateRequest(request);

        var initiative = await _dbContext.Set<TransformationInitiative>()
            .SingleOrDefaultAsync(x => x.InitiativeId == initiativeId && !x.IsDeleted, cancellationToken)
            ?? throw new InvalidOperationException($"Initiative {initiativeId} was not found.");

        if (initiative.CurrentDraftNarrativeVersionId is null)
        {
            throw new InvalidOperationException("Save the Narrative step before adding Impacts.");
        }

        var narrativeVersionId = initiative.CurrentDraftNarrativeVersionId.Value;

        var scopeBelongsToVersion = await _dbContext.Set<ChangeScope>()
            .AnyAsync(x => x.ChangeScopeId == request.ChangeScopeId && x.NarrativeVersionId == narrativeVersionId && !x.IsDeleted, cancellationToken);
        if (!scopeBelongsToVersion)
        {
            throw new InvalidOperationException("ChangeScopeId must reference a Scope row of the same narrative version.");
        }

        var now = DateTime.UtcNow;
        var correlationId = Guid.NewGuid();
        var row = new ChangeImpact
        {
            ChangeImpactId = Guid.NewGuid(),
            TenantId = initiative.TenantId,
            NarrativeVersionId = narrativeVersionId,
            ChangeScopeId = request.ChangeScopeId,
            ImpactTypeId = request.ImpactTypeId,
            ImpactStatement = request.ImpactStatement.Trim(),
            SourceNarrativeElement = NullIfBlank(request.SourceNarrativeElement),
            ContributorRoleTypeId = request.ContributorRoleTypeId,
            ConfidenceLevel = NormalizeConfidence(request.ConfidenceLevel),
            ReasoningStatement = NullIfBlank(request.ReasoningStatement),
            CreatedAtUtc = now,
            CreatedByPersonId = actingPersonId,
            UpdatedAtUtc = now,
            UpdatedByPersonId = actingPersonId,
            CorrelationId = correlationId,
            IsDeleted = false,
        };

        _dbContext.Add(row);
        _dbContext.Add(BuildAuditEvent(
            initiative.TenantId, correlationId, actingPersonId, row.ChangeImpactId,
            AuditOperationCode.Create, beforeValuesJson: null, SerializeSnapshot(row), now));

        await _dbContext.SaveChangesAsync(cancellationToken);
        return (await GetByIdAsync(row.ChangeImpactId, cancellationToken))!;
    }

    public async Task<ChangeImpactResponse> UpdateAsync(
        Guid changeImpactId,
        SaveChangeImpactRequest request,
        Guid actingPersonId,
        CancellationToken cancellationToken = default)
    {
        ValidateRequest(request);

        var row = await _dbContext.Set<ChangeImpact>()
            .SingleOrDefaultAsync(x => x.ChangeImpactId == changeImpactId && !x.IsDeleted, cancellationToken)
            ?? throw new InvalidOperationException($"ChangeImpact {changeImpactId} was not found.");

        var scopeBelongsToVersion = await _dbContext.Set<ChangeScope>()
            .AnyAsync(x => x.ChangeScopeId == request.ChangeScopeId && x.NarrativeVersionId == row.NarrativeVersionId && !x.IsDeleted, cancellationToken);
        if (!scopeBelongsToVersion)
        {
            throw new InvalidOperationException("ChangeScopeId must reference a Scope row of the same narrative version.");
        }

        var beforeJson = SerializeSnapshot(row);
        var now = DateTime.UtcNow;

        row.ChangeScopeId = request.ChangeScopeId;
        row.ImpactTypeId = request.ImpactTypeId;
        row.ImpactStatement = request.ImpactStatement.Trim();
        row.SourceNarrativeElement = NullIfBlank(request.SourceNarrativeElement);
        row.ContributorRoleTypeId = request.ContributorRoleTypeId;
        row.ConfidenceLevel = NormalizeConfidence(request.ConfidenceLevel);
        row.ReasoningStatement = NullIfBlank(request.ReasoningStatement);
        row.UpdatedAtUtc = now;
        row.UpdatedByPersonId = actingPersonId;

        _dbContext.Add(BuildAuditEvent(
            row.TenantId, row.CorrelationId, actingPersonId, row.ChangeImpactId,
            AuditOperationCode.Update, beforeJson, SerializeSnapshot(row), now));

        await _dbContext.SaveChangesAsync(cancellationToken);
        return (await GetByIdAsync(row.ChangeImpactId, cancellationToken))!;
    }

    public async Task DeleteAsync(Guid changeImpactId, Guid actingPersonId, CancellationToken cancellationToken = default)
    {
        var row = await _dbContext.Set<ChangeImpact>()
            .SingleOrDefaultAsync(x => x.ChangeImpactId == changeImpactId && !x.IsDeleted, cancellationToken)
            ?? throw new InvalidOperationException($"ChangeImpact {changeImpactId} was not found.");

        var behaviorsReferenceImpact = await _dbContext.Set<TargetBehavior>()
            .AnyAsync(x => x.RelatedImpactId == changeImpactId && !x.IsDeleted, cancellationToken);
        if (behaviorsReferenceImpact)
        {
            throw new InvalidOperationException("Remove or re-link the Target Behaviors that reference this Impact before deleting it.");
        }

        var beforeJson = SerializeSnapshot(row);
        var now = DateTime.UtcNow;

        row.IsDeleted = true;
        row.DeletedAtUtc = now;
        row.DeletedByPersonId = actingPersonId;
        row.UpdatedAtUtc = now;
        row.UpdatedByPersonId = actingPersonId;

        _dbContext.Add(BuildAuditEvent(
            row.TenantId, row.CorrelationId, actingPersonId, row.ChangeImpactId,
            AuditOperationCode.Delete, beforeJson, SerializeSnapshot(row), now));

        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    /*
     * Internal helpers
     */

    private async Task<Guid?> GetDraftNarrativeVersionIdAsync(Guid initiativeId, CancellationToken cancellationToken)
    {
        return await _dbContext.Set<TransformationInitiative>()
            .Where(x => x.InitiativeId == initiativeId && !x.IsDeleted)
            .Select(x => x.CurrentDraftNarrativeVersionId)
            .SingleOrDefaultAsync(cancellationToken);
    }

    private async Task<ChangeImpactResponse?> GetByIdAsync(Guid changeImpactId, CancellationToken cancellationToken)
    {
        return await QueryWithLookups()
            .Where(x => x.Row.ChangeImpactId == changeImpactId)
            .Select(x => ToResponse(x))
            .SingleOrDefaultAsync(cancellationToken);
    }

    private IQueryable<RowWithLookups> QueryWithLookups()
    {
        return _dbContext.Set<ChangeImpact>()
            .AsNoTracking()
            .Select(r => new RowWithLookups
            {
                Row = r,
                ImpactTypeCode = r.ImpactType.Code,
                ContributorRoleTypeCode = r.ContributorRoleType != null ? r.ContributorRoleType.Code : null,
            });
    }

    private static void ValidateRequest(SaveChangeImpactRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.ImpactStatement))
        {
            throw new InvalidOperationException("ImpactStatement is required.");
        }

        if (request.ImpactStatement.Trim().Length > 1000)
        {
            throw new InvalidOperationException("ImpactStatement must be at most 1,000 characters.");
        }

        if (request.SourceNarrativeElement?.Trim().Length > 1000)
        {
            throw new InvalidOperationException("SourceNarrativeElement must be at most 1,000 characters.");
        }

        if (request.ChangeScopeId == Guid.Empty)
        {
            throw new InvalidOperationException("ChangeScopeId is required.");
        }

        if (request.ConfidenceLevel is not null
            && !NormalizedConfidenceValues.Contains(request.ConfidenceLevel.Trim().ToUpperInvariant()))
        {
            throw new InvalidOperationException("ConfidenceLevel must be HIGH, MEDIUM, or LOW when provided.");
        }
    }

    private static readonly HashSet<string> NormalizedConfidenceValues = ["HIGH", "MEDIUM", "LOW"];

    private static string? NormalizeConfidence(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim().ToUpperInvariant();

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
            EntityType = nameof(ChangeImpact),
            EntityId = entityId,
            OperationCode = operationCode,
            BeforeValuesJson = beforeValuesJson,
            AfterValuesJson = afterValuesJson,
            OccurredAtUtc = occurredAtUtc,
        };
    }

    private static string SerializeSnapshot(ChangeImpact row)
    {
        return System.Text.Json.JsonSerializer.Serialize(new
        {
            row.ChangeScopeId,
            row.ImpactTypeId,
            row.ImpactStatement,
            row.SourceNarrativeElement,
            row.ContributorRoleTypeId,
            row.ConfidenceLevel,
            row.ReasoningStatement,
            row.IsDeleted,
        });
    }

    private static string? NullIfBlank(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static ChangeImpactResponse ToResponse(RowWithLookups x)
    {
        var r = x.Row;
        return new ChangeImpactResponse
        {
            ChangeImpactId = r.ChangeImpactId,
            TenantId = r.TenantId,
            NarrativeVersionId = r.NarrativeVersionId,
            ChangeScopeId = r.ChangeScopeId,
            ImpactTypeId = r.ImpactTypeId,
            ImpactTypeCode = x.ImpactTypeCode,
            ImpactStatement = r.ImpactStatement,
            SourceNarrativeElement = r.SourceNarrativeElement,
            ContributorRoleTypeId = r.ContributorRoleTypeId,
            ContributorRoleTypeCode = x.ContributorRoleTypeCode,
            ConfidenceLevel = r.ConfidenceLevel,
            ReasoningStatement = r.ReasoningStatement,
            CreatedAtUtc = r.CreatedAtUtc,
            UpdatedAtUtc = r.UpdatedAtUtc,
        };
    }

    private sealed class RowWithLookups
    {
        public ChangeImpact Row { get; init; } = null!;
        public string ImpactTypeCode { get; init; } = null!;
        public string? ContributorRoleTypeCode { get; init; }
    }
}
