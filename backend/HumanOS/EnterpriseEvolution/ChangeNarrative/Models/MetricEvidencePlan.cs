namespace HumanOS.EnterpriseEvolution.ChangeNarrative.Models;

/// <summary>Reference codes for <see cref="MetricEvidencePlan.CollectionMethodCode"/> —
/// how the evidence for a metric will actually be gathered.</summary>
public static class MetricEvidencePlanCollectionMethodCode
{
    public const string SystemReport = "system_report";
    public const string DashboardExport = "dashboard_export";
    public const string ManualSurvey = "manual_survey";
    public const string ManagerObservation = "manager_observation";
    public const string Interview = "interview";
    public const string Other = "other";
    public const string ToBeDetermined = "to_be_determined";
}

/// <summary>Planning-stage readiness of a <see cref="MetricEvidencePlan"/> row. Reflects
/// how prepared the organization is to evidence this metric once the change goes live —
/// not an actual measured result (no "On track"/"At risk" execution states here).</summary>
public static class MetricEvidencePlanReadinessStatusCode
{
    public const string Ready = "ready";
    public const string NeedsSetup = "needs_setup";
    public const string NeedsValidation = "needs_validation";
    public const string ManualCollectionRequired = "manual_collection_required";
    public const string SourceNotIdentified = "source_not_identified";
    public const string NotMeasurableYet = "not_measurable_yet";
}

/// <summary>
/// Defines how a single <see cref="OutcomeMetric"/> (Business Success, Adoption, or
/// Guardrail) will be evidenced: collection method, expected evidence, and measurement
/// readiness ("cm.MetricEvidencePlan", wizard Step 5 "Measurement &amp; Evidence Plan").
///
/// Deliberately lightweight: reuses the metric's own verification source, target,
/// timing, population, and owner (<see cref="OutcomeMetric.MetricOwnerPersonId"/>)
/// instead of duplicating them. Does not collect actual evidence or results — this is
/// a Design-time plan, not a Monitor-time record.
/// </summary>
public sealed class MetricEvidencePlan
{
    public Guid MetricEvidencePlanId { get; set; }

    public Guid TenantId { get; set; }

    /// <summary>Parent narrative version this plan belongs to.</summary>
    public Guid NarrativeVersionId { get; set; }

    /// <summary>The Outcome Metric this plan evidences. One plan per metric.</summary>
    public Guid OutcomeMetricId { get; set; }

    /// <summary>FK to <see cref="MetricEvidencePlanCollectionMethodCode"/>.</summary>
    public string CollectionMethodCode { get; set; } = null!;

    /// <summary>Free-text detail on the collection method (e.g. "Monthly export from
    /// PowerBI dashboard XYZ"). AI-suggested, human-editable.</summary>
    public string? CollectionMethodNotes { get; set; }

    /// <summary>What evidence is expected to demonstrate this metric's result (e.g.
    /// "Completion timestamps per learner from the LMS").</summary>
    public string? ExpectedEvidence { get; set; }

    /// <summary>FK to <see cref="MetricEvidencePlanReadinessStatusCode"/>.</summary>
    public string ReadinessStatusCode { get; set; } = null!;

    public string? ReadinessNotes { get; set; }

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

    public OutcomeMetric OutcomeMetric { get; set; } = null!;

    public HumanOS.Models.People.Person CreatedByPerson { get; set; } = null!;

    public HumanOS.Models.People.Person UpdatedByPerson { get; set; } = null!;

    public HumanOS.Models.People.Person? DeletedByPerson { get; set; }
}
