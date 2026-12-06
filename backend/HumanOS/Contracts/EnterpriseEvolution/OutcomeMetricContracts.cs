namespace HumanOS.Contracts.EnterpriseEvolution;

/// <summary>One AI-suggested candidate Success Metric returned by the "Ask
/// Insights Agent" button. Never auto-saved — the human reviews, edits, and
/// explicitly adds the ones they keep via POST .../metrics.</summary>
public sealed class OutcomeMetricCandidate
{
    public string CategoryCode { get; set; } = string.Empty;

    public string OutcomeStatement { get; set; } = string.Empty;

    public string MetricName { get; set; } = string.Empty;

    public string Formula { get; set; } = string.Empty;

    public string UnitOfMeasure { get; set; } = string.Empty;

    public string DirectionCode { get; set; } = "INCREASE";

    public string FrequencyCode { get; set; } = "MONTHLY";

    public string? MeasurementTiming { get; set; }

    public string? PopulationDescription { get; set; }

    /// <summary>AI-suggested answer to "where will the result come from?" —
    /// a proposal the human confirms, changes, or defers, not a mandatory
    /// technical configuration.</summary>
    public string? SuggestedDataSource { get; set; }

    public string? AdoptionDimensionCode { get; set; }

    public bool IsGuardrail { get; set; }

    public string ReasoningStatement { get; set; } = string.Empty;

    /// <summary>The ChangeImpact this candidate measures the success of —
    /// copied verbatim from one of the Ids given to the agent in the
    /// "ACCEPTED SCOPE &amp; IMPACT" context, or null when the candidate is a
    /// business-wide metric not tied to one specific impact.</summary>
    public Guid? SourceChangeImpactId { get; set; }
}

/// <summary>Response for POST .../analyze-metrics.</summary>
public sealed class AnalyzeSuccessMetricsResponse
{
    public Guid InitiativeId { get; set; }

    public List<OutcomeMetricCandidate> Candidates { get; set; } = [];
}

/// <summary>Response row for a cm.OutcomeMetric (MVP wizard Step 4, "Success Metrics").</summary>
public sealed class OutcomeMetricResponse
{
    public Guid OutcomeMetricId { get; set; }

    public Guid NarrativeVersionId { get; set; }

    public string OutcomeCode { get; set; } = null!;

    /// <summary>BUSINESS/ADOPTION.</summary>
    public string CategoryCode { get; set; } = null!;

    public string OutcomeStatement { get; set; } = null!;

    public string MetricName { get; set; } = null!;

    public string Formula { get; set; } = null!;

    public string UnitOfMeasure { get; set; } = null!;

    /// <summary>INCREASE/DECREASE/MAINTAIN/RANGE.</summary>
    public string DirectionCode { get; set; } = null!;

    public short BaselineStatusTypeId { get; set; }

    public string BaselineStatusTypeCode { get; set; } = null!;

    public decimal? BaselineNumericValue { get; set; }

    public string? BaselineTextValue { get; set; }

    public string? TargetTextValue { get; set; }

    public decimal? TargetNumericValue { get; set; }

    /// <summary>DAILY/WEEKLY/MONTHLY/QUARTERLY/MILESTONE.</summary>
    public string FrequencyCode { get; set; } = null!;

    /// <summary>When in the change/employee journey this is evaluated, e.g.
    /// "30, 60 and 90 days after start date". Distinct from FrequencyCode.</summary>
    public string? MeasurementTiming { get; set; }

    /// <summary>Cohort/segment this metric applies to.</summary>
    public string? PopulationDescription { get; set; }

    /// <summary>SPEED/UTILIZATION/PROFICIENCY (Prosci's three factors of
    /// adoption). Only meaningful when CategoryCode is ADOPTION.</summary>
    public string? AdoptionDimensionCode { get; set; }

    public short SourceSystemTypeId { get; set; }

    public string? SourceRecordKey { get; set; }

    public Guid DataOwnerPersonId { get; set; }

    public Guid? MetricOwnerPersonId { get; set; }

    public Guid? ValidationOwnerPersonId { get; set; }

    public bool IsGuardrail { get; set; }

    public string? GuardrailMinValue { get; set; }

    public string? GuardrailMaxValue { get; set; }

    /// <summary>PRELIMINARY/VALIDATED — whether the underlying data (baseline,
    /// formula, source) has been validated. Independent of ApprovalStatusCode.</summary>
    public short InformationConfidenceTypeId { get; set; }

    public string InformationConfidenceTypeCode { get; set; } = null!;

    /// <summary>DRAFT/APPROVED — whether the sponsor has approved this metric
    /// and its target as the official success measure.</summary>
    public string ApprovalStatusCode { get; set; } = null!;

    /// <summary>The cm.ChangeImpact this metric measures the success of — see
    /// <see cref="HumanOS.EnterpriseEvolution.ChangeNarrative.Models.OutcomeMetric.RelatedChangeImpactId"/>.
    /// Null for business-wide metrics not tied to one specific scope element.</summary>
    public Guid? RelatedChangeImpactId { get; set; }

    /// <summary>The accepted scope element behind <see cref="RelatedChangeImpactId"/>.</summary>
    public Guid? RelatedChangeScopeId { get; set; }

    /// <summary>Resolved live from <see cref="RelatedChangeImpactId"/> — the
    /// organizational effect this metric evidences (e.g. "Onboarding becomes
    /// role-based with defined milestones"). Null when not linked.</summary>
    public string? RelatedImpactStatement { get; set; }

    /// <summary>Resolved live from the linked impact's parent cm.ChangeScope —
    /// the process/policy/technology/etc. that changed, so the Role Card can
    /// show the full "what changed -&gt; metric" chain. Null when not linked.</summary>
    public string? RelatedScopeStatement { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public DateTime UpdatedAtUtc { get; set; }
}

/// <summary>Body for POST (create, OutcomeMetricId omitted) and PUT (update, from
/// route) .../metrics. One row at a time; the wizard list manages add/edit/remove.</summary>
public sealed class SaveOutcomeMetricRequest
{
    /// <summary>BUSINESS/ADOPTION. See <see cref="HumanOS.EnterpriseEvolution.ChangeNarrative.Models.OutcomeMetricCategoryCode"/>.</summary>
    public string CategoryCode { get; set; } = null!;

    public string OutcomeStatement { get; set; } = null!;

    public string MetricName { get; set; } = null!;

    public string Formula { get; set; } = null!;

    public string UnitOfMeasure { get; set; } = null!;

    public string DirectionCode { get; set; } = null!;

    public short BaselineStatusTypeId { get; set; }

    public decimal? BaselineNumericValue { get; set; }

    public string? BaselineTextValue { get; set; }

    public string? TargetTextValue { get; set; }

    public decimal? TargetNumericValue { get; set; }

    public string FrequencyCode { get; set; } = null!;

    public string? MeasurementTiming { get; set; }

    public string? PopulationDescription { get; set; }

    public string? AdoptionDimensionCode { get; set; }

    public short? SourceSystemTypeId { get; set; }

    public string? SourceRecordKey { get; set; }

    public Guid DataOwnerPersonId { get; set; }

    public Guid? MetricOwnerPersonId { get; set; }

    public Guid? ValidationOwnerPersonId { get; set; }

    public bool IsGuardrail { get; set; }

    public string? GuardrailMinValue { get; set; }

    public string? GuardrailMaxValue { get; set; }

    public short? InformationConfidenceTypeId { get; set; }

    /// <summary>DRAFT/APPROVED. See <see cref="HumanOS.EnterpriseEvolution.ChangeNarrative.Models.OutcomeMetricApprovalStatusCode"/>.
    /// Defaults to DRAFT when omitted.</summary>
    public string? ApprovalStatusCode { get; set; }

    /// <summary>The cm.ChangeImpact this metric measures the success of. Must
    /// belong to the same initiative's draft narrative version when set. Null
    /// for business-wide metrics not tied to one specific scope element.</summary>
    public Guid? RelatedChangeImpactId { get; set; }
}
