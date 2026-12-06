using HumanOS.EnterpriseEvolution.Transformation.Models;
using HumanOS.Models.People;

namespace HumanOS.EnterpriseEvolution.ChangeNarrative.Models;

/// <summary>Allowed <see cref="OutcomeMetric.CategoryCode"/> values. Restricted by
/// CHECK constraint (not a ref table). Distinguishes the final business benefit
/// from a leading adoption/usage signal (Target Behaviors wizard step 3).</summary>
public static class OutcomeMetricCategoryCode
{
    /// <summary>The business benefit the initiative is ultimately expected to produce.</summary>
    public const string Business = "BUSINESS";

    /// <summary>A leading indicator that the new process/behaviors are being used.</summary>
    public const string Adoption = "ADOPTION";
}

/// <summary>Allowed <see cref="OutcomeMetric.DirectionCode"/> values. Restricted by
/// CHECK constraint (not a ref table — a fixed, closed set per the design doc).</summary>
public static class OutcomeMetricDirectionCode
{
    public const string Increase = "INCREASE";
    public const string Decrease = "DECREASE";
    public const string Maintain = "MAINTAIN";
    public const string Range = "RANGE";
}

/// <summary>Allowed <see cref="OutcomeMetric.FrequencyCode"/> values. Restricted by
/// CHECK constraint (not a ref table).</summary>
public static class OutcomeMetricFrequencyCode
{
    public const string Daily = "DAILY";
    public const string Weekly = "WEEKLY";
    public const string Monthly = "MONTHLY";
    public const string Quarterly = "QUARTERLY";
    public const string Milestone = "MILESTONE";
}

/// <summary>Allowed <see cref="OutcomeMetric.AggregationCode"/> values. Restricted by
/// CHECK constraint (not a ref table).</summary>
public static class OutcomeMetricAggregationCode
{
    public const string Average = "AVG";
    public const string Median = "MEDIAN";
    public const string Sum = "SUM";
    public const string Rate = "RATE";
    public const string Percentile = "PERCENTILE";
    public const string Other = "OTHER";
}

/// <summary>Allowed <see cref="OutcomeMetric.AdoptionDimensionCode"/> values
/// (Prosci's three factors of adoption). Restricted by CHECK constraint (not a
/// ref table). Only meaningful when <see cref="OutcomeMetric.CategoryCode"/> is
/// <see cref="OutcomeMetricCategoryCode.Adoption"/>.</summary>
public static class OutcomeMetricAdoptionDimensionCode
{
    /// <summary>How quickly people start working the new way.</summary>
    public const string Speed = "SPEED";

    /// <summary>What share of the in-scope population actually adopts.</summary>
    public const string Utilization = "UTILIZATION";

    /// <summary>How well people execute the new way of working.</summary>
    public const string Proficiency = "PROFICIENCY";
}

/// <summary>Allowed <see cref="OutcomeMetric.ApprovalStatusCode"/> values.
/// Distinct from <see cref="OutcomeMetric.InformationConfidenceTypeId"/>: the
/// confidence type tracks whether the underlying *data* (baseline, formula,
/// source) has been validated, while this tracks whether the sponsor has
/// *approved the metric and its target* as the official success measure.
/// Restricted by CHECK constraint (not a ref table).</summary>
public static class OutcomeMetricApprovalStatusCode
{
    public const string Draft = "DRAFT";
    public const string Approved = "APPROVED";
}

/// <summary>
/// MVP combined table for outcome, metric definition, baseline, target,
/// source, owner, confidence, and guardrail ("cm.OutcomeMetric", Module 1
/// design doc). One row represents one measurable outcome. Combines what the
/// original design split into OutcomeDefinition, measure.MetricDefinition,
/// and measure.Baseline.
///
/// DirectionCode/FrequencyCode/AggregationCode are plain varchar codes
/// restricted by CHECK constraints per the doc's exact field types — unlike
/// other Enterprise Evolution "TypeId" columns, these are NOT ref table FKs.
/// </summary>
public sealed class OutcomeMetric
{
    public Guid OutcomeMetricId { get; set; }

    public Guid TenantId { get; set; }

    /// <summary>Parent narrative version this outcome/metric belongs to.</summary>
    public Guid NarrativeVersionId { get; set; }

    /// <summary>Unique per initiative/version. E.g. "O1".</summary>
    public string OutcomeCode { get; set; } = null!;

    /// <summary>BUSINESS/ADOPTION. See <see cref="OutcomeMetricCategoryCode"/>.</summary>
    public string CategoryCode { get; set; } = null!;

    public string OutcomeName { get; set; } = null!;

    /// <summary>Specific intended result.</summary>
    public string OutcomeStatement { get; set; } = null!;

    /// <summary>Measurement display name.</summary>
    public string MetricName { get; set; } = null!;

    /// <summary>Calculation, denominator, exclusions.</summary>
    public string Formula { get; set; } = null!;

    /// <summary>Days, percent, count, currency per unit, etc.</summary>
    public string UnitOfMeasure { get; set; } = null!;

    /// <summary>INCREASE/DECREASE/MAINTAIN/RANGE. See <see cref="OutcomeMetricDirectionCode"/>.</summary>
    public string DirectionCode { get; set; } = null!;

    /// <summary>FK to ref.BaselineStatusType.</summary>
    public short BaselineStatusTypeId { get; set; }

    public decimal? BaselineNumericValue { get; set; }

    /// <summary>Non-numeric baseline.</summary>
    public string? BaselineTextValue { get; set; }

    public DateOnly? BaselinePeriodStart { get; set; }

    public DateOnly? BaselinePeriodEnd { get; set; }

    /// <summary>Cohort, denominator, exclusions — e.g. "All in-scope commercial
    /// hires", optionally broken down by role/location/manager/cohort/pathway.</summary>
    public string? PopulationDescription { get; set; }

    /// <summary>When in the change/employee journey this is evaluated — distinct
    /// from <see cref="FrequencyCode"/> (how often it's recalculated). E.g. "30,
    /// 60 and 90 days after start date".</summary>
    public string? MeasurementTiming { get; set; }

    /// <summary>SPEED/UTILIZATION/PROFICIENCY (Prosci's three factors of
    /// adoption). Only set when CategoryCode is ADOPTION. See
    /// <see cref="OutcomeMetricAdoptionDimensionCode"/>.</summary>
    public string? AdoptionDimensionCode { get; set; }

    public decimal? TargetNumericValue { get; set; }

    /// <summary>Range/non-numeric target.</summary>
    public string? TargetTextValue { get; set; }

    /// <summary>Benefit observation date.</summary>
    public DateOnly? TargetDate { get; set; }

    /// <summary>DAILY/WEEKLY/MONTHLY/QUARTERLY/MILESTONE. See <see cref="OutcomeMetricFrequencyCode"/>.</summary>
    public string FrequencyCode { get; set; } = null!;

    /// <summary>AVG/MEDIAN/SUM/RATE/PERCENTILE/OTHER. See <see cref="OutcomeMetricAggregationCode"/>.</summary>
    public string AggregationCode { get; set; } = null!;

    /// <summary>FK to ref.SourceSystemType. Authoritative data source.</summary>
    public short SourceSystemTypeId { get; set; }

    /// <summary>Dataset/report/query identifier.</summary>
    public string? SourceRecordKey { get; set; }

    /// <summary>Same-tenant owner responsible for the underlying source data
    /// (distinct from <see cref="MetricOwnerPersonId"/> and
    /// <see cref="ValidationOwnerPersonId"/>).</summary>
    public Guid DataOwnerPersonId { get; set; }

    /// <summary>Accountable for the metric overall: its definition, target, and
    /// review. Distinct from the data owner (source system) and the validation
    /// owner (confirms evidence reliability). Optional — may be unassigned.</summary>
    public Guid? MetricOwnerPersonId { get; set; }

    /// <summary>Confirms that the collected evidence for this metric is
    /// reliable before it's reported as a result. Optional — may be unassigned.</summary>
    public Guid? ValidationOwnerPersonId { get; set; }

    /// <summary>1 when the outcome must not worsen (a guardrail, not a target to improve).</summary>
    public bool IsGuardrail { get; set; }

    /// <summary>Minimum acceptable value when <see cref="IsGuardrail"/> is true
    /// (e.g. "82%"). Not used for regular (non-guardrail) targets.</summary>
    public string? GuardrailMinValue { get; set; }

    /// <summary>Maximum acceptable value when <see cref="IsGuardrail"/> is true.
    /// Not used for regular (non-guardrail) targets.</summary>
    public string? GuardrailMaxValue { get; set; }

    /// <summary>FK to ref.InformationConfidenceType. Confidence in baseline and definition
    /// (data validation — "Needs validation" / "Validated").</summary>
    public short InformationConfidenceTypeId { get; set; }

    /// <summary>See <see cref="OutcomeMetricApprovalStatusCode"/>. Whether the sponsor has
    /// approved this metric and its target as the official success measure (independent of
    /// whether the underlying data has been validated). Restricted by CHECK constraint.</summary>
    public string ApprovalStatusCode { get; set; } = OutcomeMetricApprovalStatusCode.Draft;

    /// <summary>The cm.ChangeImpact this metric measures the success of —
    /// closes the Narrative -&gt; Scope -&gt; Impact -&gt; Metric traceability chain
    /// (mirrors <see cref="TargetBehavior.RelatedImpactId"/>) so a Role Card can
    /// show which organizational change a selected Success Metric is actually
    /// evidencing, not just a metric name in isolation. Null for metrics that
    /// are business-wide and not tied to one specific scope element.</summary>
    public Guid? RelatedChangeImpactId { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public Guid CreatedByPersonId { get; set; }

    public DateTime UpdatedAtUtc { get; set; }

    public Guid UpdatedByPersonId { get; set; }

    public Guid CorrelationId { get; set; }

    public bool IsDeleted { get; set; }

    public DateTime? DeletedAtUtc { get; set; }

    public Guid? DeletedByPersonId { get; set; }

    /// <summary>Optimistic concurrency token.</summary>
    public byte[] RowVersion { get; set; } = null!;

    /*
     * Navigation properties
     */

    public ChangeNarrativeVersion NarrativeVersion { get; set; } = null!;

    public ChangeImpact? RelatedChangeImpact { get; set; }

    public BaselineStatusType BaselineStatusType { get; set; } = null!;

    public SourceSystemType SourceSystemType { get; set; } = null!;

    public Person DataOwnerPerson { get; set; } = null!;

    public Person? MetricOwnerPerson { get; set; }

    public Person? ValidationOwnerPerson { get; set; }

    public InformationConfidenceType InformationConfidenceType { get; set; } = null!;

    public Person CreatedByPerson { get; set; } = null!;

    public Person UpdatedByPerson { get; set; } = null!;

    public Person? DeletedByPerson { get; set; }
}
