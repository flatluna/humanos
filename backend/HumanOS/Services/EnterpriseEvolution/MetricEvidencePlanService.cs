using HumanOS.Contracts.EnterpriseEvolution;
using HumanOS.Data;
using HumanOS.EnterpriseEvolution.Audit.Models;
using HumanOS.EnterpriseEvolution.ChangeNarrative.Models;
using HumanOS.EnterpriseEvolution.Transformation.Models;
using Microsoft.EntityFrameworkCore;

namespace HumanOS.Services.EnterpriseEvolution;

/// <summary>CRUD for cm.MetricEvidencePlan rows — how each Outcome Metric (Business
/// Success, Adoption, or Guardrail) will be evidenced: collection method, expected
/// evidence, and measurement readiness (MVP wizard Step 5, "Measurement &amp; Evidence
/// Plan"). Always returns one row per non-deleted metric of the current DRAFT narrative
/// version, synthesizing a placeholder "Needs setup" row for metrics that do not have a
/// saved plan yet. Does not collect actual evidence or results.</summary>
public sealed class MetricEvidencePlanService
{
    private readonly HumanOsDbContext _dbContext;

    public MetricEvidencePlanService(HumanOsDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<MetricEvidencePlanListResponse> ListByInitiativeAsync(
        Guid initiativeId,
        CancellationToken cancellationToken = default)
    {
        var narrativeVersionId = await _dbContext.Set<TransformationInitiative>()
            .Where(x => x.InitiativeId == initiativeId && !x.IsDeleted)
            .Select(x => x.CurrentDraftNarrativeVersionId)
            .SingleOrDefaultAsync(cancellationToken);

        if (narrativeVersionId is null)
        {
            return new MetricEvidencePlanListResponse();
        }

        var metrics = await _dbContext.Set<OutcomeMetric>()
            .AsNoTracking()
            .Where(x => x.NarrativeVersionId == narrativeVersionId && !x.IsDeleted)
            .OrderBy(x => x.OutcomeCode)
            .ToListAsync(cancellationToken);

        var metricIds = metrics.Select(x => x.OutcomeMetricId).ToList();

        var plans = await _dbContext.Set<MetricEvidencePlan>()
            .AsNoTracking()
            .Where(x => metricIds.Contains(x.OutcomeMetricId) && !x.IsDeleted)
            .ToListAsync(cancellationToken);
        var plansByMetric = plans.ToDictionary(x => x.OutcomeMetricId);

        var sourceSystemTypeIds = metrics.Select(x => x.SourceSystemTypeId).Distinct().ToList();
        var sourceSystemNames = sourceSystemTypeIds.Count == 0 ? new Dictionary<short, string>() : await _dbContext.Set<SourceSystemType>()
            .AsNoTracking()
            .Where(x => sourceSystemTypeIds.Contains(x.TypeId))
            .ToDictionaryAsync(x => x.TypeId, x => x.Name, cancellationToken);

        var metricOwnerIds = metrics.Where(x => x.MetricOwnerPersonId.HasValue).Select(x => x.MetricOwnerPersonId!.Value).Distinct();
        var metricOwnerNames = await ResolveDisplayNamesAsync(metricOwnerIds, cancellationToken);

        // Traceability only — surfaces behaviors already linked via a saved
        // cm.AdoptionPlan row. Never synthesized; empty when none exist yet.
        var linkedBehaviorsByMetric = await _dbContext.Set<AdoptionPlan>()
            .AsNoTracking()
            .Where(x => x.AdoptionMetricId.HasValue && metricIds.Contains(x.AdoptionMetricId.Value) && !x.IsDeleted)
            .Join(_dbContext.Set<TargetBehavior>().Where(b => !b.IsDeleted),
                plan => plan.TargetBehaviorId, behavior => behavior.TargetBehaviorId,
                (plan, behavior) => new { MetricId = plan.AdoptionMetricId!.Value, behavior.BehaviorStatement })
            .ToListAsync(cancellationToken);
        var linkedBehaviorsLookup = linkedBehaviorsByMetric
            .GroupBy(x => x.MetricId)
            .ToDictionary(g => g.Key, g => g.Select(x => x.BehaviorStatement).ToList());

        var rows = metrics.Select(metric =>
        {
            plansByMetric.TryGetValue(metric.OutcomeMetricId, out var plan);

            return new MetricEvidencePlanResponse
            {
                MetricEvidencePlanId = plan?.MetricEvidencePlanId,
                NarrativeVersionId = narrativeVersionId.Value,
                OutcomeMetricId = metric.OutcomeMetricId,
                OutcomeName = metric.OutcomeName,
                MetricName = metric.MetricName,
                CategoryCode = metric.CategoryCode,
                IsGuardrail = metric.IsGuardrail,
                UnitOfMeasure = metric.UnitOfMeasure,
                TargetNumericValue = metric.TargetNumericValue,
                TargetTextValue = metric.TargetTextValue,
                MeasurementTiming = metric.MeasurementTiming,
                PopulationDescription = metric.PopulationDescription,
                SourceSystemName = sourceSystemNames.GetValueOrDefault(metric.SourceSystemTypeId),
                SourceRecordKey = metric.SourceRecordKey,
                MetricOwnerPersonId = metric.MetricOwnerPersonId,
                MetricOwnerPersonName = metric.MetricOwnerPersonId is Guid ownerId && metricOwnerNames.TryGetValue(ownerId, out var ownerName) ? ownerName : null,
                LinkedTargetBehaviorStatements = linkedBehaviorsLookup.GetValueOrDefault(metric.OutcomeMetricId, []),
                CollectionMethodCode = plan?.CollectionMethodCode ?? MetricEvidencePlanCollectionMethodCode.ToBeDetermined,
                CollectionMethodNotes = plan?.CollectionMethodNotes,
                ExpectedEvidence = plan?.ExpectedEvidence,
                ReadinessStatusCode = plan?.ReadinessStatusCode ?? MetricEvidencePlanReadinessStatusCode.NeedsSetup,
                ReadinessNotes = plan?.ReadinessNotes,
                CreatedAtUtc = plan?.CreatedAtUtc,
                UpdatedAtUtc = plan?.UpdatedAtUtc,
            };
        }).ToList();

        return new MetricEvidencePlanListResponse
        {
            TotalCount = rows.Count,
            ReadyCount = rows.Count(x => x.ReadinessStatusCode == MetricEvidencePlanReadinessStatusCode.Ready),
            NeedsSetupOrValidationCount = rows.Count(x => x.ReadinessStatusCode is
                MetricEvidencePlanReadinessStatusCode.NeedsSetup or
                MetricEvidencePlanReadinessStatusCode.NeedsValidation or
                MetricEvidencePlanReadinessStatusCode.ManualCollectionRequired or
                MetricEvidencePlanReadinessStatusCode.NotMeasurableYet),
            WithoutSourceCount = rows.Count(x => x.ReadinessStatusCode == MetricEvidencePlanReadinessStatusCode.SourceNotIdentified),
            Rows = rows,
        };
    }

    /// <summary>Creates or updates the single plan row for an Outcome Metric.</summary>
    public async Task<MetricEvidencePlanResponse> SaveAsync(
        Guid initiativeId,
        Guid outcomeMetricId,
        SaveMetricEvidencePlanRequest request,
        Guid actingPersonId,
        CancellationToken cancellationToken = default)
    {
        ValidateRequest(request);

        var initiative = await _dbContext.Set<TransformationInitiative>()
            .SingleOrDefaultAsync(x => x.InitiativeId == initiativeId && !x.IsDeleted, cancellationToken)
            ?? throw new InvalidOperationException($"Initiative {initiativeId} was not found.");

        if (initiative.CurrentDraftNarrativeVersionId is null)
        {
            throw new InvalidOperationException("Save the Narrative step before adding a Measurement & Evidence Plan.");
        }

        var narrativeVersionId = initiative.CurrentDraftNarrativeVersionId.Value;

        var metric = await _dbContext.Set<OutcomeMetric>()
            .SingleOrDefaultAsync(x => x.OutcomeMetricId == outcomeMetricId && x.NarrativeVersionId == narrativeVersionId && !x.IsDeleted, cancellationToken)
            ?? throw new InvalidOperationException("OutcomeMetricId must reference a metric of the current narrative version.");

        var now = DateTime.UtcNow;
        var row = await _dbContext.Set<MetricEvidencePlan>()
            .SingleOrDefaultAsync(x => x.OutcomeMetricId == outcomeMetricId && !x.IsDeleted, cancellationToken);

        string? beforeJson = row is null ? null : SerializeSnapshot(row);

        if (row is null)
        {
            var correlationId = Guid.NewGuid();
            row = new MetricEvidencePlan
            {
                MetricEvidencePlanId = Guid.NewGuid(),
                TenantId = initiative.TenantId,
                NarrativeVersionId = narrativeVersionId,
                OutcomeMetricId = outcomeMetricId,
                CreatedAtUtc = now,
                CreatedByPersonId = actingPersonId,
                CorrelationId = correlationId,
                IsDeleted = false,
            };
            _dbContext.Add(row);
        }

        row.CollectionMethodCode = request.CollectionMethodCode;
        row.CollectionMethodNotes = NullIfBlank(request.CollectionMethodNotes);
        row.ExpectedEvidence = NullIfBlank(request.ExpectedEvidence);
        row.ReadinessStatusCode = request.ReadinessStatusCode;
        row.ReadinessNotes = NullIfBlank(request.ReadinessNotes);
        row.UpdatedAtUtc = now;
        row.UpdatedByPersonId = actingPersonId;

        _dbContext.Add(BuildAuditEvent(
            initiative.TenantId, row.CorrelationId, actingPersonId, row.MetricEvidencePlanId,
            beforeJson is null ? AuditOperationCode.Create : AuditOperationCode.Update,
            beforeJson, SerializeSnapshot(row), now));

        await _dbContext.SaveChangesAsync(cancellationToken);

        var result = await ListByInitiativeAsync(initiativeId, cancellationToken);
        return result.Rows.Single(x => x.OutcomeMetricId == outcomeMetricId);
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

    private static void ValidateRequest(SaveMetricEvidencePlanRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.CollectionMethodCode))
        {
            throw new InvalidOperationException("CollectionMethodCode is required.");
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
            EntityType = nameof(MetricEvidencePlan),
            EntityId = entityId,
            OperationCode = operationCode,
            BeforeValuesJson = beforeValuesJson,
            AfterValuesJson = afterValuesJson,
            OccurredAtUtc = occurredAtUtc,
        };
    }

    private static string SerializeSnapshot(MetricEvidencePlan row)
    {
        return System.Text.Json.JsonSerializer.Serialize(new
        {
            row.OutcomeMetricId,
            row.CollectionMethodCode,
            row.CollectionMethodNotes,
            row.ExpectedEvidence,
            row.ReadinessStatusCode,
            row.ReadinessNotes,
            row.IsDeleted,
        });
    }

    private static string? NullIfBlank(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
