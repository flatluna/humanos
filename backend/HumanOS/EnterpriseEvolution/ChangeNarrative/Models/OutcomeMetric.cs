using HumanOS.EnterpriseEvolution.Transformation.Models;
using HumanOS.Models.People;

namespace HumanOS.EnterpriseEvolution.ChangeNarrative.Models;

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

    /// <summary>Cohort, denominator, exclusions.</summary>
    public string? PopulationDescription { get; set; }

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

    /// <summary>Same-tenant owner responsible for the data.</summary>
    public Guid DataOwnerPersonId { get; set; }

    /// <summary>1 when the outcome must not worsen (a guardrail, not a target to improve).</summary>
    public bool IsGuardrail { get; set; }

    /// <summary>FK to ref.InformationConfidenceType. Confidence in baseline and definition.</summary>
    public short InformationConfidenceTypeId { get; set; }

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

    public BaselineStatusType BaselineStatusType { get; set; } = null!;

    public SourceSystemType SourceSystemType { get; set; } = null!;

    public Person DataOwnerPerson { get; set; } = null!;

    public InformationConfidenceType InformationConfidenceType { get; set; } = null!;

    public Person CreatedByPerson { get; set; } = null!;

    public Person UpdatedByPerson { get; set; } = null!;

    public Person? DeletedByPerson { get; set; }
}
