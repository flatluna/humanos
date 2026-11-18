using HumanOS.Contracts.EnterpriseEvolution;
using HumanOS.Data;
using HumanOS.EnterpriseEvolution.Audit.Models;
using HumanOS.EnterpriseEvolution.ChangeNarrative.Models;
using HumanOS.EnterpriseEvolution.Transformation.Models;
using HumanOS.Models.OrgStructure;
using Microsoft.EntityFrameworkCore;

namespace HumanOS.Services.EnterpriseEvolution;

/// <summary>CRUD for cm.TargetBehavior rows (the observable Trigger -&gt; Behavior -&gt;
/// Evidence statements) of the current DRAFT narrative version of an initiative —
/// MVP wizard Step 3 ("Scope &amp; Behavior").</summary>
public sealed class TargetBehaviorService
{
    private readonly HumanOsDbContext _dbContext;

    public TargetBehaviorService(HumanOsDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<List<TargetBehaviorResponse>> ListByInitiativeAsync(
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

    public async Task<TargetBehaviorResponse> CreateAsync(
        Guid initiativeId,
        SaveTargetBehaviorRequest request,
        Guid actingPersonId,
        CancellationToken cancellationToken = default)
    {
        ValidateRequest(request);

        var initiative = await _dbContext.Set<TransformationInitiative>()
            .SingleOrDefaultAsync(x => x.InitiativeId == initiativeId && !x.IsDeleted, cancellationToken)
            ?? throw new InvalidOperationException($"Initiative {initiativeId} was not found.");

        if (initiative.CurrentDraftNarrativeVersionId is null)
        {
            throw new InvalidOperationException("Save the Narrative step before adding Target Behaviors.");
        }

        var narrativeVersionId = initiative.CurrentDraftNarrativeVersionId.Value;
        var behaviorCode = request.BehaviorCode.Trim();

        if (request.RelatedImpactId is Guid relatedImpactId)
        {
            var impactBelongsToVersion = await _dbContext.Set<ChangeImpact>()
                .AnyAsync(x => x.ChangeImpactId == relatedImpactId && x.NarrativeVersionId == narrativeVersionId && !x.IsDeleted, cancellationToken);
            if (!impactBelongsToVersion)
            {
                throw new InvalidOperationException("RelatedImpactId must reference an Impact row of the same narrative version.");
            }
        }

        var codeInUse = await _dbContext.Set<TargetBehavior>()
            .AnyAsync(x => x.NarrativeVersionId == narrativeVersionId && !x.IsDeleted && x.BehaviorCode == behaviorCode, cancellationToken);
        if (codeInUse)
        {
            throw new InvalidOperationException($"BehaviorCode '{behaviorCode}' is already used in this narrative version.");
        }

        var now = DateTime.UtcNow;
        var correlationId = Guid.NewGuid();
        var row = new TargetBehavior
        {
            TargetBehaviorId = Guid.NewGuid(),
            TenantId = initiative.TenantId,
            NarrativeVersionId = narrativeVersionId,
            BehaviorCode = behaviorCode,
            ActorRoleId = request.ActorRoleId,
            RelatedImpactId = request.RelatedImpactId,
            TriggerStatement = request.TriggerStatement.Trim(),
            BehaviorStatement = request.BehaviorStatement.Trim(),
            ExpectedOutput = NullIfBlank(request.ExpectedOutput),
            StandardStatement = NullIfBlank(request.StandardStatement),
            AntiBehaviorStatement = NullIfBlank(request.AntiBehaviorStatement),
            EvidenceRule = request.EvidenceRule.Trim(),
            RequiredProficiencyLevel = request.RequiredProficiencyLevel,
            ContributorRoleTypeId = request.ContributorRoleTypeId,
            CreatedAtUtc = now,
            CreatedByPersonId = actingPersonId,
            UpdatedAtUtc = now,
            UpdatedByPersonId = actingPersonId,
            CorrelationId = correlationId,
            IsDeleted = false,
        };

        _dbContext.Add(row);
        _dbContext.Add(BuildAuditEvent(
            initiative.TenantId, correlationId, actingPersonId, row.TargetBehaviorId,
            AuditOperationCode.Create, beforeValuesJson: null, SerializeSnapshot(row), now));

        await _dbContext.SaveChangesAsync(cancellationToken);
        return (await GetByIdAsync(row.TargetBehaviorId, cancellationToken))!;
    }

    public async Task<TargetBehaviorResponse> UpdateAsync(
        Guid targetBehaviorId,
        SaveTargetBehaviorRequest request,
        Guid actingPersonId,
        CancellationToken cancellationToken = default)
    {
        ValidateRequest(request);

        var row = await _dbContext.Set<TargetBehavior>()
            .SingleOrDefaultAsync(x => x.TargetBehaviorId == targetBehaviorId && !x.IsDeleted, cancellationToken)
            ?? throw new InvalidOperationException($"TargetBehavior {targetBehaviorId} was not found.");

        var behaviorCode = request.BehaviorCode.Trim();
        if (request.RelatedImpactId is Guid relatedImpactId)
        {
            var impactBelongsToVersion = await _dbContext.Set<ChangeImpact>()
                .AnyAsync(x => x.ChangeImpactId == relatedImpactId && x.NarrativeVersionId == row.NarrativeVersionId && !x.IsDeleted, cancellationToken);
            if (!impactBelongsToVersion)
            {
                throw new InvalidOperationException("RelatedImpactId must reference an Impact row of the same narrative version.");
            }
        }

        var codeInUse = await _dbContext.Set<TargetBehavior>()
            .AnyAsync(x => x.NarrativeVersionId == row.NarrativeVersionId && !x.IsDeleted
                && x.TargetBehaviorId != targetBehaviorId && x.BehaviorCode == behaviorCode, cancellationToken);
        if (codeInUse)
        {
            throw new InvalidOperationException($"BehaviorCode '{behaviorCode}' is already used in this narrative version.");
        }

        var beforeJson = SerializeSnapshot(row);
        var now = DateTime.UtcNow;

        row.BehaviorCode = behaviorCode;
        row.ActorRoleId = request.ActorRoleId;
        row.RelatedImpactId = request.RelatedImpactId;
        row.TriggerStatement = request.TriggerStatement.Trim();
        row.BehaviorStatement = request.BehaviorStatement.Trim();
        row.ExpectedOutput = NullIfBlank(request.ExpectedOutput);
        row.StandardStatement = NullIfBlank(request.StandardStatement);
        row.AntiBehaviorStatement = NullIfBlank(request.AntiBehaviorStatement);
        row.EvidenceRule = request.EvidenceRule.Trim();
        row.RequiredProficiencyLevel = request.RequiredProficiencyLevel;
        row.ContributorRoleTypeId = request.ContributorRoleTypeId;
        row.UpdatedAtUtc = now;
        row.UpdatedByPersonId = actingPersonId;

        _dbContext.Add(BuildAuditEvent(
            row.TenantId, row.CorrelationId, actingPersonId, row.TargetBehaviorId,
            AuditOperationCode.Update, beforeJson, SerializeSnapshot(row), now));

        await _dbContext.SaveChangesAsync(cancellationToken);
        return (await GetByIdAsync(row.TargetBehaviorId, cancellationToken))!;
    }

    public async Task DeleteAsync(Guid targetBehaviorId, Guid actingPersonId, CancellationToken cancellationToken = default)
    {
        var row = await _dbContext.Set<TargetBehavior>()
            .SingleOrDefaultAsync(x => x.TargetBehaviorId == targetBehaviorId && !x.IsDeleted, cancellationToken)
            ?? throw new InvalidOperationException($"TargetBehavior {targetBehaviorId} was not found.");

        var beforeJson = SerializeSnapshot(row);
        var now = DateTime.UtcNow;

        row.IsDeleted = true;
        row.DeletedAtUtc = now;
        row.DeletedByPersonId = actingPersonId;
        row.UpdatedAtUtc = now;
        row.UpdatedByPersonId = actingPersonId;

        _dbContext.Add(BuildAuditEvent(
            row.TenantId, row.CorrelationId, actingPersonId, row.TargetBehaviorId,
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

    private async Task<TargetBehaviorResponse?> GetByIdAsync(Guid targetBehaviorId, CancellationToken cancellationToken)
    {
        return await QueryWithLookups()
            .Where(x => x.Row.TargetBehaviorId == targetBehaviorId)
            .Select(x => ToResponse(x))
            .SingleOrDefaultAsync(cancellationToken);
    }

    private IQueryable<RowWithLookups> QueryWithLookups()
    {
        return _dbContext.Set<TargetBehavior>()
            .AsNoTracking()
            .Select(r => new RowWithLookups
            {
                Row = r,
                RelatedImpactStatement = r.RelatedImpactId != null
                    ? _dbContext.Set<ChangeImpact>().Where(i => i.ChangeImpactId == r.RelatedImpactId).Select(i => i.ImpactStatement).FirstOrDefault()
                    : null,
                ActorRoleName = r.ActorRoleId != null
                    ? _dbContext.Set<JobRole>().Where(j => j.JobRoleId == r.ActorRoleId).Select(j => j.Title).FirstOrDefault()
                    : null,
                ContributorRoleTypeCode = r.ContributorRoleType != null ? r.ContributorRoleType.Code : null,
            });
    }

    private static void ValidateRequest(SaveTargetBehaviorRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.BehaviorCode))
        {
            throw new InvalidOperationException("BehaviorCode is required.");
        }

        if (string.IsNullOrWhiteSpace(request.TriggerStatement))
        {
            throw new InvalidOperationException("TriggerStatement is required.");
        }

        if (string.IsNullOrWhiteSpace(request.BehaviorStatement))
        {
            throw new InvalidOperationException("BehaviorStatement is required.");
        }

        if (string.IsNullOrWhiteSpace(request.EvidenceRule))
        {
            throw new InvalidOperationException("EvidenceRule is required.");
        }

        if (request.RequiredProficiencyLevel is byte level && (level < 1 || level > 5))
        {
            throw new InvalidOperationException("RequiredProficiencyLevel must be between 1 and 5.");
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
            EntityType = nameof(TargetBehavior),
            EntityId = entityId,
            OperationCode = operationCode,
            BeforeValuesJson = beforeValuesJson,
            AfterValuesJson = afterValuesJson,
            OccurredAtUtc = occurredAtUtc,
        };
    }

    private static string SerializeSnapshot(TargetBehavior row)
    {
        return System.Text.Json.JsonSerializer.Serialize(new
        {
            row.BehaviorCode,
            row.ActorRoleId,
            row.RelatedImpactId,
            row.TriggerStatement,
            row.BehaviorStatement,
            row.ExpectedOutput,
            row.StandardStatement,
            row.AntiBehaviorStatement,
            row.EvidenceRule,
            row.RequiredProficiencyLevel,
            row.ContributorRoleTypeId,
            row.IsDeleted,
        });
    }

    private static string? NullIfBlank(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static TargetBehaviorResponse ToResponse(RowWithLookups x)
    {
        var r = x.Row;
        return new TargetBehaviorResponse
        {
            TargetBehaviorId = r.TargetBehaviorId,
            TenantId = r.TenantId,
            NarrativeVersionId = r.NarrativeVersionId,
            BehaviorCode = r.BehaviorCode,
            ActorRoleId = r.ActorRoleId,
            ActorRoleName = x.ActorRoleName,
            RelatedImpactId = r.RelatedImpactId,
            RelatedImpactStatement = x.RelatedImpactStatement,
            TriggerStatement = r.TriggerStatement,
            BehaviorStatement = r.BehaviorStatement,
            ExpectedOutput = r.ExpectedOutput,
            StandardStatement = r.StandardStatement,
            AntiBehaviorStatement = r.AntiBehaviorStatement,
            EvidenceRule = r.EvidenceRule,
            RequiredProficiencyLevel = r.RequiredProficiencyLevel,
            ContributorRoleTypeId = r.ContributorRoleTypeId,
            ContributorRoleTypeCode = x.ContributorRoleTypeCode,
            CreatedAtUtc = r.CreatedAtUtc,
            UpdatedAtUtc = r.UpdatedAtUtc,
        };
    }

    private sealed class RowWithLookups
    {
        public TargetBehavior Row { get; init; } = null!;
        public string? ActorRoleName { get; init; }
        public string? RelatedImpactStatement { get; init; }
        public string? ContributorRoleTypeCode { get; init; }
    }
}
