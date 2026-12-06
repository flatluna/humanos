using HumanOS.Contracts.EnterpriseEvolution;
using HumanOS.Data;
using HumanOS.EnterpriseEvolution.Audit.Models;
using HumanOS.EnterpriseEvolution.ChangeNarrative.Models;
using HumanOS.EnterpriseEvolution.Transformation.Models;
using HumanOS.Models.OrgStructure;
using Microsoft.EntityFrameworkCore;

namespace HumanOS.Services.EnterpriseEvolution;

/// <summary>CRUD for cm.AdoptionPlan rows — how each accepted cm.TargetBehavior will be
/// supported, observed via a linked Adoption metric, and who should respond if adoption
/// is off track (MVP wizard Step 5, "Adoption Plan"). Always returns one row per accepted
/// behavior of the current DRAFT narrative version, synthesizing a placeholder "Incomplete"
/// row for behaviors that do not have a saved plan yet.</summary>
public sealed class AdoptionPlanService
{
    private readonly HumanOsDbContext _dbContext;

    public AdoptionPlanService(HumanOsDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<AdoptionPlanListResponse> ListByInitiativeAsync(
        Guid initiativeId,
        CancellationToken cancellationToken = default)
    {
        var narrativeVersionId = await _dbContext.Set<TransformationInitiative>()
            .Where(x => x.InitiativeId == initiativeId && !x.IsDeleted)
            .Select(x => x.CurrentDraftNarrativeVersionId)
            .SingleOrDefaultAsync(cancellationToken);

        if (narrativeVersionId is null)
        {
            return new AdoptionPlanListResponse();
        }

        var behaviors = await _dbContext.Set<TargetBehavior>()
            .AsNoTracking()
            .Where(x => x.NarrativeVersionId == narrativeVersionId && !x.IsDeleted)
            .Select(x => new
            {
                x.TargetBehaviorId,
                x.BehaviorStatement,
                x.ActorRoleId,
                x.RelatedImpactId,
                x.CreatedAtUtc,
            })
            .OrderBy(x => x.CreatedAtUtc)
            .ToListAsync(cancellationToken);

        var behaviorIds = behaviors.Select(x => x.TargetBehaviorId).ToList();

        var plans = await _dbContext.Set<AdoptionPlan>()
            .AsNoTracking()
            .Where(x => behaviorIds.Contains(x.TargetBehaviorId) && !x.IsDeleted)
            .ToListAsync(cancellationToken);
        var plansByBehavior = plans.ToDictionary(x => x.TargetBehaviorId);

        var actorRoleIds = behaviors.Where(x => x.ActorRoleId.HasValue).Select(x => x.ActorRoleId!.Value).Distinct().ToList();
        var actorRoleNames = actorRoleIds.Count == 0 ? new Dictionary<Guid, string>() : await _dbContext.Set<JobRole>()
            .AsNoTracking()
            .Where(x => actorRoleIds.Contains(x.JobRoleId))
            .ToDictionaryAsync(x => x.JobRoleId, x => x.Title, cancellationToken);

        var relatedImpactIds = behaviors.Where(x => x.RelatedImpactId.HasValue).Select(x => x.RelatedImpactId!.Value).Distinct().ToList();
        var relatedImpactStatements = relatedImpactIds.Count == 0 ? new Dictionary<Guid, string>() : await _dbContext.Set<ChangeImpact>()
            .AsNoTracking()
            .Where(x => relatedImpactIds.Contains(x.ChangeImpactId))
            .ToDictionaryAsync(x => x.ChangeImpactId, x => x.ImpactStatement, cancellationToken);

        var adoptionMetricIds = plans.Where(x => x.AdoptionMetricId.HasValue).Select(x => x.AdoptionMetricId!.Value).Distinct().ToList();
        var adoptionMetrics = adoptionMetricIds.Count == 0 ? new Dictionary<Guid, OutcomeMetric>() : await _dbContext.Set<OutcomeMetric>()
            .AsNoTracking()
            .Where(x => adoptionMetricIds.Contains(x.OutcomeMetricId))
            .ToDictionaryAsync(x => x.OutcomeMetricId, cancellationToken);

        var responseOwnerIds = plans.Where(x => x.ResponseOwnerPersonId.HasValue).Select(x => x.ResponseOwnerPersonId!.Value).Distinct();
        var responseOwnerNames = await ResolveDisplayNamesAsync(responseOwnerIds, cancellationToken);

        var rows = behaviors.Select(behavior =>
        {
            plansByBehavior.TryGetValue(behavior.TargetBehaviorId, out var plan);
            OutcomeMetric? adoptionMetric = plan?.AdoptionMetricId is Guid metricId && adoptionMetrics.TryGetValue(metricId, out var m) ? m : null;

            return new AdoptionPlanResponse
            {
                AdoptionPlanId = plan?.AdoptionPlanId,
                NarrativeVersionId = narrativeVersionId.Value,
                TargetBehaviorId = behavior.TargetBehaviorId,
                TargetBehaviorStatement = behavior.BehaviorStatement,
                TargetBehaviorActorRoleName = behavior.ActorRoleId.HasValue && actorRoleNames.TryGetValue(behavior.ActorRoleId.Value, out var roleName) ? roleName : null,
                TargetBehaviorRelatedImpactStatement = behavior.RelatedImpactId.HasValue && relatedImpactStatements.TryGetValue(behavior.RelatedImpactId.Value, out var impactStatement) ? impactStatement : null,
                AdoptionMetricId = plan?.AdoptionMetricId,
                AdoptionMetricName = adoptionMetric?.MetricName,
                AdoptionMetricSourceRecordKey = adoptionMetric?.SourceRecordKey,
                SupportTypeCode = plan?.SupportTypeCode ?? AdoptionPlanSupportTypeCode.ToBeDetermined,
                SupportSummary = plan?.SupportSummary,
                ResponseOwnerPersonId = plan?.ResponseOwnerPersonId,
                ResponseOwnerPersonName = plan?.ResponseOwnerPersonId is Guid ownerId && responseOwnerNames.TryGetValue(ownerId, out var ownerName) ? ownerName : null,
                ResponseOwnerRoleCode = plan?.ResponseOwnerRoleCode,
                ReadinessStatusCode = plan?.ReadinessStatusCode ?? AdoptionPlanReadinessStatusCode.Incomplete,
                Notes = plan?.Notes,
                PlannedCapabilitySignal = plan?.PlannedCapabilitySignal,
                PlannedMotivationSignal = plan?.PlannedMotivationSignal,
                PlannedBarrierSource = plan?.PlannedBarrierSource,
                CreatedAtUtc = plan?.CreatedAtUtc,
                UpdatedAtUtc = plan?.UpdatedAtUtc,
            };
        }).ToList();

        return new AdoptionPlanListResponse
        {
            TotalCount = rows.Count,
            ReadyCount = rows.Count(x => x.ReadinessStatusCode == AdoptionPlanReadinessStatusCode.Ready),
            NeedsAttentionCount = rows.Count(x => x.ReadinessStatusCode == AdoptionPlanReadinessStatusCode.NeedsAttention),
            IncompleteCount = rows.Count(x => x.ReadinessStatusCode == AdoptionPlanReadinessStatusCode.Incomplete),
            Rows = rows,
        };
    }

    /// <summary>Creates or updates the single plan row for a Target Behavior.</summary>
    public async Task<AdoptionPlanResponse> SaveAsync(
        Guid initiativeId,
        Guid targetBehaviorId,
        SaveAdoptionPlanRequest request,
        Guid actingPersonId,
        CancellationToken cancellationToken = default)
    {
        ValidateRequest(request);

        var initiative = await _dbContext.Set<TransformationInitiative>()
            .SingleOrDefaultAsync(x => x.InitiativeId == initiativeId && !x.IsDeleted, cancellationToken)
            ?? throw new InvalidOperationException($"Initiative {initiativeId} was not found.");

        if (initiative.CurrentDraftNarrativeVersionId is null)
        {
            throw new InvalidOperationException("Save the Narrative step before adding an Adoption Plan.");
        }

        var narrativeVersionId = initiative.CurrentDraftNarrativeVersionId.Value;

        var behavior = await _dbContext.Set<TargetBehavior>()
            .SingleOrDefaultAsync(x => x.TargetBehaviorId == targetBehaviorId && x.NarrativeVersionId == narrativeVersionId && !x.IsDeleted, cancellationToken)
            ?? throw new InvalidOperationException("TargetBehaviorId must reference an accepted behavior of the current narrative version.");

        if (request.AdoptionMetricId is Guid adoptionMetricId)
        {
            var metricBelongsToVersion = await _dbContext.Set<OutcomeMetric>()
                .AnyAsync(x => x.OutcomeMetricId == adoptionMetricId && x.NarrativeVersionId == narrativeVersionId
                    && x.CategoryCode == OutcomeMetricCategoryCode.Adoption && !x.IsDeleted, cancellationToken);
            if (!metricBelongsToVersion)
            {
                throw new InvalidOperationException("AdoptionMetricId must reference an Adoption metric of the same narrative version.");
            }
        }

        var now = DateTime.UtcNow;
        var row = await _dbContext.Set<AdoptionPlan>()
            .SingleOrDefaultAsync(x => x.TargetBehaviorId == targetBehaviorId && !x.IsDeleted, cancellationToken);

        string? beforeJson = row is null ? null : SerializeSnapshot(row);

        if (row is null)
        {
            var correlationId = Guid.NewGuid();
            row = new AdoptionPlan
            {
                AdoptionPlanId = Guid.NewGuid(),
                TenantId = initiative.TenantId,
                NarrativeVersionId = narrativeVersionId,
                TargetBehaviorId = targetBehaviorId,
                CreatedAtUtc = now,
                CreatedByPersonId = actingPersonId,
                CorrelationId = correlationId,
                IsDeleted = false,
            };
            _dbContext.Add(row);
        }

        row.AdoptionMetricId = request.AdoptionMetricId;
        row.SupportTypeCode = request.SupportTypeCode;
        row.SupportSummary = NullIfBlank(request.SupportSummary);
        row.ResponseOwnerPersonId = request.ResponseOwnerPersonId;
        row.ResponseOwnerRoleCode = NullIfBlank(request.ResponseOwnerRoleCode);
        row.ReadinessStatusCode = request.ReadinessStatusCode;
        row.Notes = NullIfBlank(request.Notes);
        row.PlannedCapabilitySignal = NullIfBlank(request.PlannedCapabilitySignal);
        row.PlannedMotivationSignal = NullIfBlank(request.PlannedMotivationSignal);
        row.PlannedBarrierSource = NullIfBlank(request.PlannedBarrierSource);
        row.UpdatedAtUtc = now;
        row.UpdatedByPersonId = actingPersonId;

        _dbContext.Add(BuildAuditEvent(
            initiative.TenantId, row.CorrelationId, actingPersonId, row.AdoptionPlanId,
            beforeJson is null ? AuditOperationCode.Create : AuditOperationCode.Update,
            beforeJson, SerializeSnapshot(row), now));

        await _dbContext.SaveChangesAsync(cancellationToken);

        var result = await ListByInitiativeAsync(initiativeId, cancellationToken);
        return result.Rows.Single(x => x.TargetBehaviorId == targetBehaviorId);
    }

    /*
     * Internal helpers
     */

    private async Task<Dictionary<Guid, string>> ResolveDisplayNamesAsync(IEnumerable<Guid> personIds, CancellationToken cancellationToken)
    {
        var ids = personIds.Distinct().ToList();
        if (ids.Count == 0) return [];

        return await _dbContext.PersonProfiles
            .AsNoTracking()
            .Where(pp => ids.Contains(pp.PersonId) && pp.DisplayName != null)
            .ToDictionaryAsync(pp => pp.PersonId, pp => pp.DisplayName!, cancellationToken);
    }

    private static void ValidateRequest(SaveAdoptionPlanRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.SupportTypeCode))
        {
            throw new InvalidOperationException("SupportTypeCode is required.");
        }

        if (string.IsNullOrWhiteSpace(request.ReadinessStatusCode))
        {
            throw new InvalidOperationException("ReadinessStatusCode is required.");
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
            EntityType = nameof(AdoptionPlan),
            EntityId = entityId,
            OperationCode = operationCode,
            BeforeValuesJson = beforeValuesJson,
            AfterValuesJson = afterValuesJson,
            OccurredAtUtc = occurredAtUtc,
        };
    }

    private static string SerializeSnapshot(AdoptionPlan row)
    {
        return System.Text.Json.JsonSerializer.Serialize(new
        {
            row.TargetBehaviorId,
            row.AdoptionMetricId,
            row.SupportTypeCode,
            row.SupportSummary,
            row.ResponseOwnerPersonId,
            row.ResponseOwnerRoleCode,
            row.ReadinessStatusCode,
            row.Notes,
            row.PlannedCapabilitySignal,
            row.PlannedMotivationSignal,
            row.PlannedBarrierSource,
            row.IsDeleted,
        });
    }

    private static string? NullIfBlank(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
