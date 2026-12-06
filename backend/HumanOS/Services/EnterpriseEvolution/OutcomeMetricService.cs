using HumanOS.Contracts.EnterpriseEvolution;
using HumanOS.Data;
using HumanOS.EnterpriseEvolution.Audit.Models;
using HumanOS.EnterpriseEvolution.ChangeNarrative.Models;
using HumanOS.EnterpriseEvolution.Transformation.Models;
using Microsoft.EntityFrameworkCore;

namespace HumanOS.Services.EnterpriseEvolution;

/// <summary>CRUD for cm.OutcomeMetric rows (Outcome + Metric + Baseline + Target +
/// Frequency + Source + Owner + Guardrail + Confidence) of the current DRAFT
/// narrative version of an initiative — MVP wizard Step 4 ("Success Metrics").</summary>
public sealed class OutcomeMetricService
{
    private readonly HumanOsDbContext _dbContext;

    public OutcomeMetricService(HumanOsDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<List<OutcomeMetricResponse>> ListByInitiativeAsync(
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

    public async Task<OutcomeMetricResponse> CreateAsync(
        Guid initiativeId,
        SaveOutcomeMetricRequest request,
        Guid actingPersonId,
        CancellationToken cancellationToken = default)
    {
        ValidateRequest(request);

        var initiative = await _dbContext.Set<TransformationInitiative>()
            .SingleOrDefaultAsync(x => x.InitiativeId == initiativeId && !x.IsDeleted, cancellationToken)
            ?? throw new InvalidOperationException($"Initiative {initiativeId} was not found.");

        if (initiative.CurrentDraftNarrativeVersionId is null && initiative.CurrentApprovedNarrativeVersionId is null)
        {
            throw new InvalidOperationException("Save the Narrative step before adding Success Metrics.");
        }

        var narrativeVersionId = initiative.CurrentDraftNarrativeVersionId ?? initiative.CurrentApprovedNarrativeVersionId!.Value;

        if (request.RelatedChangeImpactId is { } impactId)
        {
            request.RelatedChangeImpactId = await ResolveRelatedChangeImpactAsync(
                impactId, narrativeVersionId, initiative.TenantId, actingPersonId, cancellationToken);
        }

        // OutcomeCode is a purely internal identifier (never shown in the UI) —
        // a random suffix avoids collisions with soft-deleted rows that still
        // occupy the NarrativeVersionId+OutcomeCode unique index.
        var outcomeCode = $"O-{Guid.NewGuid():N}"[..10];

        var now = DateTime.UtcNow;
        var correlationId = Guid.NewGuid();
        var row = new OutcomeMetric
        {
            OutcomeMetricId = Guid.NewGuid(),
            TenantId = initiative.TenantId,
            NarrativeVersionId = narrativeVersionId,
            OutcomeCode = outcomeCode,
            CategoryCode = request.CategoryCode.Trim(),
            OutcomeName = request.MetricName.Trim(),
            OutcomeStatement = request.OutcomeStatement.Trim(),
            MetricName = request.MetricName.Trim(),
            Formula = request.Formula.Trim(),
            UnitOfMeasure = request.UnitOfMeasure.Trim(),
            DirectionCode = request.DirectionCode.Trim(),
            BaselineStatusTypeId = request.BaselineStatusTypeId,
            BaselineNumericValue = request.BaselineNumericValue,
            BaselineTextValue = NullIfBlank(request.BaselineTextValue),
            TargetTextValue = NullIfBlank(request.TargetTextValue),
            TargetNumericValue = request.TargetNumericValue,
            FrequencyCode = request.FrequencyCode.Trim(),
            MeasurementTiming = NullIfBlank(request.MeasurementTiming),
            PopulationDescription = NullIfBlank(request.PopulationDescription),
            AdoptionDimensionCode = NullIfBlank(request.AdoptionDimensionCode)?.ToUpperInvariant(),
            AggregationCode = OutcomeMetricAggregationCode.Other,
            SourceSystemTypeId = request.SourceSystemTypeId ?? 6, // OTHER
            SourceRecordKey = NullIfBlank(request.SourceRecordKey),
            DataOwnerPersonId = request.DataOwnerPersonId,
            MetricOwnerPersonId = request.MetricOwnerPersonId,
            ValidationOwnerPersonId = request.ValidationOwnerPersonId,
            IsGuardrail = request.IsGuardrail,
            GuardrailMinValue = request.IsGuardrail ? NullIfBlank(request.GuardrailMinValue) : null,
            GuardrailMaxValue = request.IsGuardrail ? NullIfBlank(request.GuardrailMaxValue) : null,
            InformationConfidenceTypeId = request.InformationConfidenceTypeId ?? 1, // PRELIMINARY
            ApprovalStatusCode = NullIfBlank(request.ApprovalStatusCode)?.ToUpperInvariant() ?? OutcomeMetricApprovalStatusCode.Draft,
            RelatedChangeImpactId = request.RelatedChangeImpactId,
            CreatedAtUtc = now,
            CreatedByPersonId = actingPersonId,
            UpdatedAtUtc = now,
            UpdatedByPersonId = actingPersonId,
            CorrelationId = correlationId,
            IsDeleted = false,
        };

        _dbContext.Add(row);
        _dbContext.Add(BuildAuditEvent(
            initiative.TenantId, correlationId, actingPersonId, row.OutcomeMetricId,
            AuditOperationCode.Create, beforeValuesJson: null, SerializeSnapshot(row), now));

        await _dbContext.SaveChangesAsync(cancellationToken);
        return (await GetByIdAsync(row.OutcomeMetricId, cancellationToken))!;
    }

    public async Task<OutcomeMetricResponse> UpdateAsync(
        Guid outcomeMetricId,
        SaveOutcomeMetricRequest request,
        Guid actingPersonId,
        CancellationToken cancellationToken = default)
    {
        ValidateRequest(request);

        var row = await _dbContext.Set<OutcomeMetric>()
            .SingleOrDefaultAsync(x => x.OutcomeMetricId == outcomeMetricId && !x.IsDeleted, cancellationToken)
            ?? throw new InvalidOperationException($"OutcomeMetric {outcomeMetricId} was not found.");

        if (request.RelatedChangeImpactId is { } impactId)
        {
            request.RelatedChangeImpactId = await ResolveRelatedChangeImpactAsync(
                impactId, row.NarrativeVersionId, row.TenantId, actingPersonId, cancellationToken);
        }

        var beforeJson = SerializeSnapshot(row);
        var now = DateTime.UtcNow;

        row.CategoryCode = request.CategoryCode.Trim();
        row.OutcomeName = request.MetricName.Trim();
        row.OutcomeStatement = request.OutcomeStatement.Trim();
        row.MetricName = request.MetricName.Trim();
        row.Formula = request.Formula.Trim();
        row.UnitOfMeasure = request.UnitOfMeasure.Trim();
        row.DirectionCode = request.DirectionCode.Trim();
        row.BaselineStatusTypeId = request.BaselineStatusTypeId;
        row.BaselineNumericValue = request.BaselineNumericValue;
        row.BaselineTextValue = NullIfBlank(request.BaselineTextValue);
        row.TargetTextValue = NullIfBlank(request.TargetTextValue);
        row.TargetNumericValue = request.TargetNumericValue;
        row.FrequencyCode = request.FrequencyCode.Trim();
        row.MeasurementTiming = NullIfBlank(request.MeasurementTiming);
        row.PopulationDescription = NullIfBlank(request.PopulationDescription);
        row.AdoptionDimensionCode = NullIfBlank(request.AdoptionDimensionCode)?.ToUpperInvariant();
        row.SourceSystemTypeId = request.SourceSystemTypeId ?? row.SourceSystemTypeId;
        row.SourceRecordKey = NullIfBlank(request.SourceRecordKey);
        row.DataOwnerPersonId = request.DataOwnerPersonId;
        row.MetricOwnerPersonId = request.MetricOwnerPersonId;
        row.ValidationOwnerPersonId = request.ValidationOwnerPersonId;
        row.IsGuardrail = request.IsGuardrail;
        row.GuardrailMinValue = request.IsGuardrail ? NullIfBlank(request.GuardrailMinValue) : null;
        row.GuardrailMaxValue = request.IsGuardrail ? NullIfBlank(request.GuardrailMaxValue) : null;
        row.InformationConfidenceTypeId = request.InformationConfidenceTypeId ?? row.InformationConfidenceTypeId;
        row.ApprovalStatusCode = NullIfBlank(request.ApprovalStatusCode)?.ToUpperInvariant() ?? row.ApprovalStatusCode;
        row.RelatedChangeImpactId = request.RelatedChangeImpactId;
        row.UpdatedAtUtc = now;
        row.UpdatedByPersonId = actingPersonId;

        _dbContext.Add(BuildAuditEvent(
            row.TenantId, row.CorrelationId, actingPersonId, row.OutcomeMetricId,
            AuditOperationCode.Update, beforeJson, SerializeSnapshot(row), now));

        await _dbContext.SaveChangesAsync(cancellationToken);
        return (await GetByIdAsync(row.OutcomeMetricId, cancellationToken))!;
    }

    public async Task DeleteAsync(Guid outcomeMetricId, Guid actingPersonId, CancellationToken cancellationToken = default)
    {
        var row = await _dbContext.Set<OutcomeMetric>()
            .SingleOrDefaultAsync(x => x.OutcomeMetricId == outcomeMetricId && !x.IsDeleted, cancellationToken)
            ?? throw new InvalidOperationException($"OutcomeMetric {outcomeMetricId} was not found.");

        var beforeJson = SerializeSnapshot(row);
        var now = DateTime.UtcNow;

        row.IsDeleted = true;
        row.DeletedAtUtc = now;
        row.DeletedByPersonId = actingPersonId;
        row.UpdatedAtUtc = now;
        row.UpdatedByPersonId = actingPersonId;

        _dbContext.Add(BuildAuditEvent(
            row.TenantId, row.CorrelationId, actingPersonId, row.OutcomeMetricId,
            AuditOperationCode.Delete, beforeJson, SerializeSnapshot(row), now));

        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    /*
     * Internal helpers
     */

    private async Task<Guid?> GetDraftNarrativeVersionIdAsync(Guid initiativeId, CancellationToken cancellationToken)
    {
        // Once a Review & Decision is finalized (non-draft decision recorded),
        // ChangeDecisionReviewService nulls CurrentDraftNarrativeVersionId and
        // moves the pointer to CurrentApprovedNarrativeVersionId instead — fall
        // back to it so Success Metrics stay usable after approval, matching
        // AnalyzeSuccessMetricsFunction/SuggestProjectPlanFunction.
        var initiative = await _dbContext.Set<TransformationInitiative>()
            .Where(x => x.InitiativeId == initiativeId && !x.IsDeleted)
            .Select(x => new { x.CurrentDraftNarrativeVersionId, x.CurrentApprovedNarrativeVersionId })
            .SingleOrDefaultAsync(cancellationToken);
        return initiative?.CurrentDraftNarrativeVersionId ?? initiative?.CurrentApprovedNarrativeVersionId;
    }

    private async Task<Guid> ResolveRelatedChangeImpactAsync(
        Guid linkedId,
        Guid narrativeVersionId,
        Guid tenantId,
        Guid actingPersonId,
        CancellationToken cancellationToken)
    {
        var existingImpactId = await _dbContext.Set<ChangeImpact>()
            .Where(x => x.ChangeImpactId == linkedId && x.NarrativeVersionId == narrativeVersionId && !x.IsDeleted)
            .Select(x => (Guid?)x.ChangeImpactId)
            .SingleOrDefaultAsync(cancellationToken);
        if (existingImpactId is Guid impactId)
        {
            return impactId;
        }

        var scope = await _dbContext.Set<ChangeScope>()
            .Include(x => x.ScopeType)
            .SingleOrDefaultAsync(
                x => x.ChangeScopeId == linkedId && x.NarrativeVersionId == narrativeVersionId && !x.IsDeleted,
                cancellationToken);
        if (scope is null)
        {
            throw new InvalidOperationException("The linked change must belong to this initiative's accepted scope.");
        }

        var scopeImpactId = await _dbContext.Set<ChangeImpact>()
            .Where(x => x.ChangeScopeId == scope.ChangeScopeId &&
                        x.NarrativeVersionId == narrativeVersionId &&
                        !x.IsDeleted &&
                        x.ReviewStatus == ChangeImpactReviewStatus.Accepted)
            .Select(x => (Guid?)x.ChangeImpactId)
            .FirstOrDefaultAsync(cancellationToken);
        if (scopeImpactId is Guid)
        {
            return scopeImpactId.Value;
        }

        var now = DateTime.UtcNow;
        var impact = new ChangeImpact
        {
            ChangeImpactId = Guid.NewGuid(),
            TenantId = tenantId,
            NarrativeVersionId = narrativeVersionId,
            ChangeScopeId = scope.ChangeScopeId,
            ImpactTypeId = scope.ScopeType.Code switch
            {
                ScopeTypeCode.Policy => 5,
                ScopeTypeCode.Technology => 4,
                ScopeTypeCode.Department => 6,
                ScopeTypeCode.Role => 2,
                _ => 1,
            },
            ImpactStatement = scope.ScopeStatement,
            SourceNarrativeElement = "Linked from an accepted scope element by Success Metrics.",
            ReviewStatus = ChangeImpactReviewStatus.Accepted,
            CreatedAtUtc = now,
            CreatedByPersonId = actingPersonId,
            UpdatedAtUtc = now,
            UpdatedByPersonId = actingPersonId,
            CorrelationId = Guid.NewGuid(),
            IsDeleted = false,
        };
        _dbContext.Add(impact);
        return impact.ChangeImpactId;
    }

    private async Task<OutcomeMetricResponse?> GetByIdAsync(Guid outcomeMetricId, CancellationToken cancellationToken)
    {
        return await QueryWithLookups()
            .Where(x => x.Row.OutcomeMetricId == outcomeMetricId)
            .Select(x => ToResponse(x))
            .SingleOrDefaultAsync(cancellationToken);
    }

    private IQueryable<RowWithLookups> QueryWithLookups()
    {
        return _dbContext.Set<OutcomeMetric>()
            .AsNoTracking()
            .Select(r => new RowWithLookups
            {
                Row = r,
                BaselineStatusTypeCode = r.BaselineStatusType.Code,
                InformationConfidenceTypeCode = r.InformationConfidenceType.Code,
                RelatedImpactStatement = r.RelatedChangeImpact != null ? r.RelatedChangeImpact.ImpactStatement : null,
                RelatedChangeScopeId = r.RelatedChangeImpact != null ? r.RelatedChangeImpact.ChangeScopeId : null,
                RelatedScopeStatement = r.RelatedChangeImpact != null
                    ? (r.RelatedChangeImpact.ChangeScope.CurrentStateStatement != null
                        ? r.RelatedChangeImpact.ChangeScope.CurrentStateStatement + " -> " + r.RelatedChangeImpact.ChangeScope.ScopeStatement
                        : r.RelatedChangeImpact.ChangeScope.ScopeStatement)
                    : null,
            });
    }

    private static void ValidateRequest(SaveOutcomeMetricRequest request)
    {
        if (request.CategoryCode != OutcomeMetricCategoryCode.Business && request.CategoryCode != OutcomeMetricCategoryCode.Adoption)
        {
            throw new InvalidOperationException("CategoryCode must be BUSINESS or ADOPTION.");
        }

        if (string.IsNullOrWhiteSpace(request.OutcomeStatement))
        {
            throw new InvalidOperationException("OutcomeStatement is required.");
        }

        if (string.IsNullOrWhiteSpace(request.MetricName))
        {
            throw new InvalidOperationException("MetricName is required.");
        }

        if (string.IsNullOrWhiteSpace(request.Formula))
        {
            throw new InvalidOperationException("Formula is required.");
        }

        if (string.IsNullOrWhiteSpace(request.UnitOfMeasure))
        {
            throw new InvalidOperationException("UnitOfMeasure is required.");
        }

        if (string.IsNullOrWhiteSpace(request.DirectionCode))
        {
            throw new InvalidOperationException("DirectionCode is required.");
        }

        if (string.IsNullOrWhiteSpace(request.FrequencyCode))
        {
            throw new InvalidOperationException("FrequencyCode is required.");
        }

        if (request.BaselineStatusTypeId <= 0)
        {
            throw new InvalidOperationException("BaselineStatusTypeId is required.");
        }

        if (request.DataOwnerPersonId == Guid.Empty)
        {
            throw new InvalidOperationException("DataOwnerPersonId is required.");
        }

        if (request.AdoptionDimensionCode is { } dim &&
            dim != OutcomeMetricAdoptionDimensionCode.Speed &&
            dim != OutcomeMetricAdoptionDimensionCode.Utilization &&
            dim != OutcomeMetricAdoptionDimensionCode.Proficiency)
        {
            throw new InvalidOperationException("AdoptionDimensionCode must be SPEED, UTILIZATION, or PROFICIENCY.");
        }

        if (request.ApprovalStatusCode is { } approval &&
            !string.IsNullOrWhiteSpace(approval) &&
            approval != OutcomeMetricApprovalStatusCode.Draft &&
            approval != OutcomeMetricApprovalStatusCode.Approved)
        {
            throw new InvalidOperationException("ApprovalStatusCode must be DRAFT or APPROVED.");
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
            EntityType = nameof(OutcomeMetric),
            EntityId = entityId,
            OperationCode = operationCode,
            BeforeValuesJson = beforeValuesJson,
            AfterValuesJson = afterValuesJson,
            OccurredAtUtc = occurredAtUtc,
        };
    }

    private static string SerializeSnapshot(OutcomeMetric row)
    {
        return System.Text.Json.JsonSerializer.Serialize(new
        {
            row.CategoryCode,
            row.OutcomeStatement,
            row.MetricName,
            row.Formula,
            row.UnitOfMeasure,
            row.DirectionCode,
            row.BaselineStatusTypeId,
            row.BaselineNumericValue,
            row.BaselineTextValue,
            row.TargetTextValue,
            row.TargetNumericValue,
            row.FrequencyCode,
            row.MeasurementTiming,
            row.PopulationDescription,
            row.AdoptionDimensionCode,
            row.SourceSystemTypeId,
            row.SourceRecordKey,
            row.DataOwnerPersonId,
            row.MetricOwnerPersonId,
            row.ValidationOwnerPersonId,
            row.IsGuardrail,
            row.GuardrailMinValue,
            row.GuardrailMaxValue,
            row.InformationConfidenceTypeId,
            row.ApprovalStatusCode,
            row.RelatedChangeImpactId,
            row.IsDeleted,
        });
    }

    private static string? NullIfBlank(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static OutcomeMetricResponse ToResponse(RowWithLookups x)
    {
        var r = x.Row;
        return new OutcomeMetricResponse
        {
            OutcomeMetricId = r.OutcomeMetricId,
            NarrativeVersionId = r.NarrativeVersionId,
            OutcomeCode = r.OutcomeCode,
            CategoryCode = r.CategoryCode,
            OutcomeStatement = r.OutcomeStatement,
            MetricName = r.MetricName,
            Formula = r.Formula,
            UnitOfMeasure = r.UnitOfMeasure,
            DirectionCode = r.DirectionCode,
            BaselineStatusTypeId = r.BaselineStatusTypeId,
            BaselineStatusTypeCode = x.BaselineStatusTypeCode,
            BaselineNumericValue = r.BaselineNumericValue,
            BaselineTextValue = r.BaselineTextValue,
            TargetTextValue = r.TargetTextValue,
            TargetNumericValue = r.TargetNumericValue,
            FrequencyCode = r.FrequencyCode,
            MeasurementTiming = r.MeasurementTiming,
            PopulationDescription = r.PopulationDescription,
            AdoptionDimensionCode = r.AdoptionDimensionCode,
            SourceSystemTypeId = r.SourceSystemTypeId,
            SourceRecordKey = r.SourceRecordKey,
            DataOwnerPersonId = r.DataOwnerPersonId,
            MetricOwnerPersonId = r.MetricOwnerPersonId,
            ValidationOwnerPersonId = r.ValidationOwnerPersonId,
            IsGuardrail = r.IsGuardrail,
            GuardrailMinValue = r.GuardrailMinValue,
            GuardrailMaxValue = r.GuardrailMaxValue,
            InformationConfidenceTypeId = r.InformationConfidenceTypeId,
            InformationConfidenceTypeCode = x.InformationConfidenceTypeCode,
            ApprovalStatusCode = r.ApprovalStatusCode,
            RelatedChangeImpactId = r.RelatedChangeImpactId,
            RelatedChangeScopeId = x.RelatedChangeScopeId,
            RelatedImpactStatement = x.RelatedImpactStatement,
            RelatedScopeStatement = x.RelatedScopeStatement,
            CreatedAtUtc = r.CreatedAtUtc,
            UpdatedAtUtc = r.UpdatedAtUtc,
        };
    }

    private sealed class RowWithLookups
    {
        public OutcomeMetric Row { get; init; } = null!;
        public string BaselineStatusTypeCode { get; init; } = null!;
        public string InformationConfidenceTypeCode { get; init; } = null!;
        public string? RelatedImpactStatement { get; init; }
        public string? RelatedScopeStatement { get; init; }
        public Guid? RelatedChangeScopeId { get; init; }
    }
}
