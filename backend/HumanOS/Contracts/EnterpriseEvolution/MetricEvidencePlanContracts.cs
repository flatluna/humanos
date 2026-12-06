namespace HumanOS.Contracts.EnterpriseEvolution;

/// <summary>Response row for a cm.MetricEvidencePlan, always one per non-deleted
/// cm.OutcomeMetric (Business Success, Adoption, or Guardrail) of the initiative's
/// current DRAFT narrative version (MVP wizard Step 5, "Measurement &amp; Evidence
/// Plan"). When no plan has been saved yet for a metric, <see cref="MetricEvidencePlanId"/>
/// is null and placeholder/default values are returned so the UI can still render a card.
/// Reuses the metric's own target, timing, population, source, and owner — these are not
/// duplicated here.</summary>
public sealed class MetricEvidencePlanResponse
{
    public Guid? MetricEvidencePlanId { get; set; }

    public Guid NarrativeVersionId { get; set; }

    /// <summary>Always set — the metric is inherited from Step 4, never re-entered.</summary>
    public Guid OutcomeMetricId { get; set; }

    public string OutcomeName { get; set; } = null!;

    public string MetricName { get; set; } = null!;

    /// <summary>BUSINESS/ADOPTION. See <see cref="HumanOS.EnterpriseEvolution.ChangeNarrative.Models.OutcomeMetricCategoryCode"/>.</summary>
    public string CategoryCode { get; set; } = null!;

    public bool IsGuardrail { get; set; }

    public string UnitOfMeasure { get; set; } = null!;

    public decimal? TargetNumericValue { get; set; }

    public string? TargetTextValue { get; set; }

    public string? MeasurementTiming { get; set; }

    public string? PopulationDescription { get; set; }

    /// <summary>Verification source already chosen on the metric in Step 4 — not
    /// re-captured here.</summary>
    public string? SourceSystemName { get; set; }

    public string? SourceRecordKey { get; set; }

    /// <summary>Reused from <see cref="HumanOS.EnterpriseEvolution.ChangeNarrative.Models.OutcomeMetric.MetricOwnerPersonId"/> — accountable for the metric overall.</summary>
    public Guid? MetricOwnerPersonId { get; set; }

    public string? MetricOwnerPersonName { get; set; }

    /// <summary>Target Behaviors (Step 3) already linked to this metric via a saved
    /// cm.AdoptionPlan row, shown only as traceability. Empty when none exist yet —
    /// never synthesized.</summary>
    public List<string> LinkedTargetBehaviorStatements { get; set; } = [];

    /// <summary>FK to <see cref="HumanOS.EnterpriseEvolution.ChangeNarrative.Models.MetricEvidencePlanCollectionMethodCode"/>.</summary>
    public string CollectionMethodCode { get; set; } = null!;

    public string? CollectionMethodNotes { get; set; }

    public string? ExpectedEvidence { get; set; }

    /// <summary>FK to <see cref="HumanOS.EnterpriseEvolution.ChangeNarrative.Models.MetricEvidencePlanReadinessStatusCode"/>.</summary>
    public string ReadinessStatusCode { get; set; } = null!;

    public string? ReadinessNotes { get; set; }

    public DateTime? CreatedAtUtc { get; set; }

    public DateTime? UpdatedAtUtc { get; set; }
}

/// <summary>Response for GET .../metric-evidence-plan.</summary>
public sealed class MetricEvidencePlanListResponse
{
    public int TotalCount { get; set; }

    public int ReadyCount { get; set; }

    public int NeedsSetupOrValidationCount { get; set; }

    public int WithoutSourceCount { get; set; }

    public List<MetricEvidencePlanResponse> Rows { get; set; } = [];
}

/// <summary>Body for PUT .../metric-evidence-plan/metric/{outcomeMetricId} — upserts the
/// plan for one Outcome Metric (creates it on first save, updates it afterwards).</summary>
public sealed class SaveMetricEvidencePlanRequest
{
    public string CollectionMethodCode { get; set; } = null!;

    public string? CollectionMethodNotes { get; set; }

    public string? ExpectedEvidence { get; set; }

    public string ReadinessStatusCode { get; set; } = null!;

    public string? ReadinessNotes { get; set; }
}

// ── "Ask Assessment & Evidence Agent" (candidate evidence plans, not persisted) ───

/// <summary>One AI-suggested evidence plan for an already-existing OutcomeMetric.
/// Never persisted by the analysis endpoint itself — the human reviews, edits, and
/// explicitly saves it via PUT .../metric-evidence-plan/metric/{outcomeMetricId}.</summary>
public sealed class MetricEvidencePlanCandidate
{
    public Guid OutcomeMetricId { get; set; }

    public string CollectionMethodCode { get; set; } = null!;

    public string? CollectionMethodNotes { get; set; }

    public string? ExpectedEvidence { get; set; }

    public string ReadinessStatusCode { get; set; } = null!;

    public string? ReadinessNotes { get; set; }

    public string ReasoningStatement { get; set; } = null!;
}

/// <summary>Response for POST .../analyze-metric-evidence-plan.</summary>
public sealed class AnalyzeMetricEvidencePlanResponse
{
    public Guid InitiativeId { get; set; }

    public List<MetricEvidencePlanCandidate> Candidates { get; set; } = [];
}
