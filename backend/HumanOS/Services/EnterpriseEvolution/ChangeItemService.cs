using HumanOS.Contracts.EnterpriseEvolution;
using HumanOS.Data;
using HumanOS.EnterpriseEvolution.Audit.Models;
using HumanOS.EnterpriseEvolution.ChangeNarrative.Models;
using HumanOS.EnterpriseEvolution.Transformation.Models;
using Microsoft.EntityFrameworkCore;

namespace HumanOS.Services.EnterpriseEvolution;

/// <summary>CRUD for cm.ChangeItem rows — the discrete changes (Process/
/// Application/Tool/Job role/Mindset/Reporting/Performance review/Compensation/
/// Location) originated by the current DRAFT narrative version of an
/// initiative. This is the traceability anchor that Scope rows (and, later,
/// Success Metrics) can optionally link back to via ChangeItemId.</summary>
public sealed class ChangeItemService
{
    private static readonly HashSet<string> ValidChangeTypeCodes =
    [
        ChangeItemTypeCode.Process,
        ChangeItemTypeCode.Application,
        ChangeItemTypeCode.Tool,
        ChangeItemTypeCode.JobRole,
        ChangeItemTypeCode.Behavior,
        ChangeItemTypeCode.Mindset,
        ChangeItemTypeCode.Reporting,
        ChangeItemTypeCode.PerformanceReview,
        ChangeItemTypeCode.Compensation,
        ChangeItemTypeCode.Location,
    ];

    private static readonly HashSet<string> ValidStatusCodes =
    [
        ChangeItemStatusCode.Draft,
        ChangeItemStatusCode.Confirmed,
        ChangeItemStatusCode.Rejected,
    ];

    private readonly HumanOsDbContext _dbContext;

    public ChangeItemService(HumanOsDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<List<ChangeItemResponse>> ListByInitiativeAsync(
        Guid initiativeId,
        CancellationToken cancellationToken = default)
    {
        var narrativeVersionId = await _dbContext.Set<TransformationInitiative>()
            .Where(x => x.InitiativeId == initiativeId && !x.IsDeleted)
            .Select(x => x.CurrentDraftNarrativeVersionId)
            .SingleOrDefaultAsync(cancellationToken);

        if (narrativeVersionId is null) return [];

        return await _dbContext.Set<ChangeItem>()
            .AsNoTracking()
            .Where(x => x.NarrativeVersionId == narrativeVersionId && !x.IsDeleted)
            .OrderBy(x => x.CreatedAtUtc)
            .Select(x => ToResponse(x))
            .ToListAsync(cancellationToken);
    }

    public async Task<ChangeItemResponse> CreateAsync(
        Guid initiativeId,
        SaveChangeItemRequest request,
        Guid actingPersonId,
        CancellationToken cancellationToken = default)
    {
        ValidateRequest(request);

        var initiative = await _dbContext.Set<TransformationInitiative>()
            .SingleOrDefaultAsync(x => x.InitiativeId == initiativeId && !x.IsDeleted, cancellationToken)
            ?? throw new InvalidOperationException($"Initiative {initiativeId} was not found.");

        if (initiative.CurrentDraftNarrativeVersionId is null)
        {
            throw new InvalidOperationException("Save the Narrative step before adding Changes.");
        }

        var now = DateTime.UtcNow;
        var correlationId = Guid.NewGuid();
        var row = new ChangeItem
        {
            ChangeItemId = Guid.NewGuid(),
            TenantId = initiative.TenantId,
            NarrativeVersionId = initiative.CurrentDraftNarrativeVersionId.Value,
            ChangeTypeCode = request.ChangeTypeCode,
            Title = request.Title.Trim(),
            ReasonStatement = request.ReasonStatement.Trim(),
            StatusCode = request.StatusCode ?? ChangeItemStatusCode.Draft,
            CreatedAtUtc = now,
            CreatedByPersonId = actingPersonId,
            UpdatedAtUtc = now,
            UpdatedByPersonId = actingPersonId,
            CorrelationId = correlationId,
            IsDeleted = false,
        };

        _dbContext.Add(row);
        _dbContext.Add(BuildAuditEvent(
            initiative.TenantId, correlationId, actingPersonId, row.ChangeItemId,
            AuditOperationCode.Create, beforeValuesJson: null, SerializeSnapshot(row), now));

        await _dbContext.SaveChangesAsync(cancellationToken);
        return ToResponse(row);
    }

    public async Task<ChangeItemResponse> UpdateAsync(
        Guid changeItemId,
        SaveChangeItemRequest request,
        Guid actingPersonId,
        CancellationToken cancellationToken = default)
    {
        ValidateRequest(request);

        var row = await _dbContext.Set<ChangeItem>()
            .SingleOrDefaultAsync(x => x.ChangeItemId == changeItemId && !x.IsDeleted, cancellationToken)
            ?? throw new InvalidOperationException($"ChangeItem {changeItemId} was not found.");

        var beforeJson = SerializeSnapshot(row);
        var now = DateTime.UtcNow;

        row.ChangeTypeCode = request.ChangeTypeCode;
        row.Title = request.Title.Trim();
        row.ReasonStatement = request.ReasonStatement.Trim();
        row.StatusCode = request.StatusCode ?? row.StatusCode;
        row.UpdatedAtUtc = now;
        row.UpdatedByPersonId = actingPersonId;

        _dbContext.Add(BuildAuditEvent(
            row.TenantId, row.CorrelationId, actingPersonId, row.ChangeItemId,
            AuditOperationCode.Update, beforeJson, SerializeSnapshot(row), now));

        await _dbContext.SaveChangesAsync(cancellationToken);
        return ToResponse(row);
    }

    /// <summary>Human review decision on an AI-discovered change candidate
    /// (DRAFT -&gt; CONFIRMED or REJECTED). Never auto-applied by the agent.</summary>
    public async Task<ChangeItemResponse> SetStatusAsync(
        Guid changeItemId,
        string statusCode,
        Guid actingPersonId,
        CancellationToken cancellationToken = default)
    {
        if (!ValidStatusCodes.Contains(statusCode))
        {
            throw new InvalidOperationException($"'{statusCode}' is not a valid ChangeItem status.");
        }

        var row = await _dbContext.Set<ChangeItem>()
            .SingleOrDefaultAsync(x => x.ChangeItemId == changeItemId && !x.IsDeleted, cancellationToken)
            ?? throw new InvalidOperationException($"ChangeItem {changeItemId} was not found.");

        var beforeJson = SerializeSnapshot(row);
        var now = DateTime.UtcNow;

        row.StatusCode = statusCode;
        row.UpdatedAtUtc = now;
        row.UpdatedByPersonId = actingPersonId;

        _dbContext.Add(BuildAuditEvent(
            row.TenantId, row.CorrelationId, actingPersonId, row.ChangeItemId,
            AuditOperationCode.Update, beforeJson, SerializeSnapshot(row), now));

        await _dbContext.SaveChangesAsync(cancellationToken);
        return ToResponse(row);
    }

    public async Task DeleteAsync(Guid changeItemId, Guid actingPersonId, CancellationToken cancellationToken = default)
    {
        var row = await _dbContext.Set<ChangeItem>()
            .SingleOrDefaultAsync(x => x.ChangeItemId == changeItemId && !x.IsDeleted, cancellationToken)
            ?? throw new InvalidOperationException($"ChangeItem {changeItemId} was not found.");

        var beforeJson = SerializeSnapshot(row);
        var now = DateTime.UtcNow;

        row.IsDeleted = true;
        row.DeletedAtUtc = now;
        row.DeletedByPersonId = actingPersonId;
        row.UpdatedAtUtc = now;
        row.UpdatedByPersonId = actingPersonId;

        _dbContext.Add(BuildAuditEvent(
            row.TenantId, row.CorrelationId, actingPersonId, row.ChangeItemId,
            AuditOperationCode.Delete, beforeJson, SerializeSnapshot(row), now));

        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    /*
     * Internal helpers
     */

    private static void ValidateRequest(SaveChangeItemRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.ChangeTypeCode) || !ValidChangeTypeCodes.Contains(request.ChangeTypeCode))
        {
            throw new InvalidOperationException($"ChangeTypeCode must be one of: {string.Join(", ", ValidChangeTypeCodes)}.");
        }

        if (string.IsNullOrWhiteSpace(request.Title))
        {
            throw new InvalidOperationException("Title is required.");
        }

        if (request.Title.Trim().Length > 200)
        {
            throw new InvalidOperationException("Title must be at most 200 characters.");
        }

        if (string.IsNullOrWhiteSpace(request.ReasonStatement))
        {
            throw new InvalidOperationException("ReasonStatement is required.");
        }

        if (request.ReasonStatement.Trim().Length > 2000)
        {
            throw new InvalidOperationException("ReasonStatement must be at most 2,000 characters.");
        }

        if (request.StatusCode is not null && !ValidStatusCodes.Contains(request.StatusCode))
        {
            throw new InvalidOperationException($"StatusCode must be one of: {string.Join(", ", ValidStatusCodes)}.");
        }
    }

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
            EntityType = nameof(ChangeItem),
            EntityId = entityId,
            OperationCode = operationCode,
            BeforeValuesJson = beforeValuesJson,
            AfterValuesJson = afterValuesJson,
            OccurredAtUtc = occurredAtUtc,
        };
    }

    private static string SerializeSnapshot(ChangeItem row)
    {
        return System.Text.Json.JsonSerializer.Serialize(new
        {
            row.ChangeTypeCode,
            row.Title,
            row.ReasonStatement,
            row.StatusCode,
            row.IsDeleted,
        });
    }

    private static ChangeItemResponse ToResponse(ChangeItem r)
    {
        return new ChangeItemResponse
        {
            ChangeItemId = r.ChangeItemId,
            TenantId = r.TenantId,
            NarrativeVersionId = r.NarrativeVersionId,
            ChangeTypeCode = r.ChangeTypeCode,
            Title = r.Title,
            ReasonStatement = r.ReasonStatement,
            StatusCode = r.StatusCode,
            CreatedAtUtc = r.CreatedAtUtc,
            UpdatedAtUtc = r.UpdatedAtUtc,
        };
    }
}
