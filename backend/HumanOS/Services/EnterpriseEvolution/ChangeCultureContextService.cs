using HumanOS.Contracts.EnterpriseEvolution;
using HumanOS.Data;
using HumanOS.EnterpriseEvolution.Audit.Models;
using HumanOS.EnterpriseEvolution.ChangeNarrative.Models;
using HumanOS.EnterpriseEvolution.Culture.Models;
using HumanOS.EnterpriseEvolution.Transformation.Models;
using Microsoft.EntityFrameworkCore;

namespace HumanOS.Services.EnterpriseEvolution;

/// <summary>CRUD for cm.ChangeCultureContext rows: the per-initiative link between a
/// reusable Culture Library principle and the current DRAFT narrative version. The
/// underlying <see cref="CulturePrinciple"/> is never duplicated or modified by this
/// service — it is only referenced.</summary>
public sealed class ChangeCultureContextService
{
    private readonly HumanOsDbContext _dbContext;

    public ChangeCultureContextService(HumanOsDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<List<ChangeCultureContextResponse>> ListByInitiativeAsync(
        Guid initiativeId,
        CancellationToken cancellationToken = default)
    {
        var narrativeVersionId = await GetDraftNarrativeVersionIdAsync(initiativeId, cancellationToken);
        if (narrativeVersionId is null) return [];

        return await QueryWithLookups()
            .Where(x => x.Row.NarrativeVersionId == narrativeVersionId && !x.Row.IsDeleted)
            .OrderBy(x => x.Principle.NameEn)
            .Select(x => ToResponse(x))
            .ToListAsync(cancellationToken);
    }

    public async Task<ChangeCultureContextResponse> CreateAsync(
        Guid initiativeId,
        SaveChangeCultureContextRequest request,
        Guid actingPersonId,
        CancellationToken cancellationToken = default)
    {
        if (request.CulturePrincipleId is not Guid culturePrincipleId)
        {
            throw new InvalidOperationException("CulturePrincipleId is required.");
        }

        ValidateInfluence(request.Influence);
        ValidateChangeImpactSummary(request.ChangeImpactSummary);

        var initiative = await _dbContext.Set<TransformationInitiative>()
            .SingleOrDefaultAsync(x => x.InitiativeId == initiativeId && !x.IsDeleted, cancellationToken)
            ?? throw new InvalidOperationException($"Initiative {initiativeId} was not found.");

        if (initiative.CurrentDraftNarrativeVersionId is null)
        {
            throw new InvalidOperationException("Save the Narrative step before adding Culture Context.");
        }

        var narrativeVersionId = initiative.CurrentDraftNarrativeVersionId.Value;

        var principleExists = await _dbContext.Set<CulturePrinciple>()
            .AnyAsync(x => x.CulturePrincipleId == culturePrincipleId, cancellationToken);
        if (!principleExists)
        {
            throw new InvalidOperationException($"CulturePrinciple {culturePrincipleId} was not found.");
        }

        var alreadyLinked = await _dbContext.Set<ChangeCultureContext>()
            .AnyAsync(x => x.NarrativeVersionId == narrativeVersionId && x.CulturePrincipleId == culturePrincipleId && !x.IsDeleted, cancellationToken);
        if (alreadyLinked)
        {
            throw new InvalidOperationException("This Culture Principle is already linked to this narrative version.");
        }

        var now = DateTime.UtcNow;
        var correlationId = Guid.NewGuid();
        var row = new ChangeCultureContext
        {
            ChangeCultureContextId = Guid.NewGuid(),
            TenantId = initiative.TenantId,
            NarrativeVersionId = narrativeVersionId,
            CulturePrincipleId = culturePrincipleId,
            Influence = request.Influence.Trim(),
            ChangeImpactSummary = request.ChangeImpactSummary.Trim(),
            CreatedAtUtc = now,
            CreatedByPersonId = actingPersonId,
            UpdatedAtUtc = now,
            UpdatedByPersonId = actingPersonId,
            CorrelationId = correlationId,
            IsDeleted = false,
        };

        _dbContext.Add(row);

        _dbContext.Add(BuildAuditEvent(
            initiative.TenantId, correlationId, actingPersonId, row.ChangeCultureContextId,
            AuditOperationCode.Create, beforeValuesJson: null, SerializeSnapshot(row), now));

        await _dbContext.SaveChangesAsync(cancellationToken);
        return (await GetByIdAsync(row.ChangeCultureContextId, cancellationToken))!;
    }

    public async Task<ChangeCultureContextResponse> UpdateAsync(
        Guid changeCultureContextId,
        SaveChangeCultureContextRequest request,
        Guid actingPersonId,
        CancellationToken cancellationToken = default)
    {
        ValidateInfluence(request.Influence);
        ValidateChangeImpactSummary(request.ChangeImpactSummary);

        var row = await _dbContext.Set<ChangeCultureContext>()
            .SingleOrDefaultAsync(x => x.ChangeCultureContextId == changeCultureContextId && !x.IsDeleted, cancellationToken)
            ?? throw new InvalidOperationException($"ChangeCultureContext {changeCultureContextId} was not found.");

        var beforeJson = SerializeSnapshot(row);
        var now = DateTime.UtcNow;

        row.Influence = request.Influence.Trim();
        row.ChangeImpactSummary = request.ChangeImpactSummary.Trim();
        row.UpdatedAtUtc = now;
        row.UpdatedByPersonId = actingPersonId;

        _dbContext.Add(BuildAuditEvent(
            row.TenantId, row.CorrelationId, actingPersonId, row.ChangeCultureContextId,
            AuditOperationCode.Update, beforeJson, SerializeSnapshot(row), now));

        await _dbContext.SaveChangesAsync(cancellationToken);
        return (await GetByIdAsync(row.ChangeCultureContextId, cancellationToken))!;
    }

    public async Task DeleteAsync(Guid changeCultureContextId, Guid actingPersonId, CancellationToken cancellationToken = default)
    {
        var row = await _dbContext.Set<ChangeCultureContext>()
            .SingleOrDefaultAsync(x => x.ChangeCultureContextId == changeCultureContextId && !x.IsDeleted, cancellationToken)
            ?? throw new InvalidOperationException($"ChangeCultureContext {changeCultureContextId} was not found.");

        var beforeJson = SerializeSnapshot(row);
        var now = DateTime.UtcNow;

        row.IsDeleted = true;
        row.DeletedAtUtc = now;
        row.DeletedByPersonId = actingPersonId;
        row.UpdatedAtUtc = now;
        row.UpdatedByPersonId = actingPersonId;

        _dbContext.Add(BuildAuditEvent(
            row.TenantId, row.CorrelationId, actingPersonId, row.ChangeCultureContextId,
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

    private async Task<ChangeCultureContextResponse?> GetByIdAsync(Guid changeCultureContextId, CancellationToken cancellationToken)
    {
        return await QueryWithLookups()
            .Where(x => x.Row.ChangeCultureContextId == changeCultureContextId)
            .Select(x => ToResponse(x))
            .SingleOrDefaultAsync(cancellationToken);
    }

    private IQueryable<RowWithLookups> QueryWithLookups()
    {
        return _dbContext.Set<ChangeCultureContext>()
            .AsNoTracking()
            .Select(r => new RowWithLookups
            {
                Row = r,
                Principle = r.CulturePrinciple,
            });
    }

    private static void ValidateInfluence(string? influence)
    {
        if (string.IsNullOrWhiteSpace(influence)
            || (influence.Trim() != ChangeCultureContextInfluenceType.Enabler
                && influence.Trim() != ChangeCultureContextInfluenceType.Friction
                && influence.Trim() != ChangeCultureContextInfluenceType.Both))
        {
            throw new InvalidOperationException("Influence must be one of Enabler, Friction, Both.");
        }
    }

    private static void ValidateChangeImpactSummary(string? changeImpactSummary)
    {
        if (string.IsNullOrWhiteSpace(changeImpactSummary))
        {
            throw new InvalidOperationException("ChangeImpactSummary is required.");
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
            EntityType = nameof(ChangeCultureContext),
            EntityId = entityId,
            OperationCode = operationCode,
            BeforeValuesJson = beforeValuesJson,
            AfterValuesJson = afterValuesJson,
            OccurredAtUtc = occurredAtUtc,
        };
    }

    private static string SerializeSnapshot(ChangeCultureContext row)
    {
        return System.Text.Json.JsonSerializer.Serialize(new
        {
            row.CulturePrincipleId,
            row.Influence,
            row.ChangeImpactSummary,
            row.IsDeleted,
        });
    }

    private static ChangeCultureContextResponse ToResponse(RowWithLookups x)
    {
        var r = x.Row;
        return new ChangeCultureContextResponse
        {
            ChangeCultureContextId = r.ChangeCultureContextId,
            TenantId = r.TenantId,
            NarrativeVersionId = r.NarrativeVersionId,
            CulturePrincipleId = r.CulturePrincipleId,
            PrincipleCode = x.Principle.PrincipleCode,
            PrincipleNameEn = x.Principle.NameEn,
            PrincipleNameEs = x.Principle.NameEs,
            PrincipleStatus = x.Principle.Status,
            Influence = r.Influence,
            ChangeImpactSummary = r.ChangeImpactSummary,
            CreatedAtUtc = r.CreatedAtUtc,
            UpdatedAtUtc = r.UpdatedAtUtc,
        };
    }

    private sealed class RowWithLookups
    {
        public ChangeCultureContext Row { get; set; } = null!;
        public CulturePrinciple Principle { get; set; } = null!;
    }
}
