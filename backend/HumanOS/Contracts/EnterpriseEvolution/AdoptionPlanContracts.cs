namespace HumanOS.Contracts.EnterpriseEvolution;

/// <summary>Response row for a cm.AdoptionPlan, always one per accepted cm.TargetBehavior
/// of the initiative's current DRAFT narrative version (MVP wizard Step 5, "Adoption
/// Plan"). When no plan has been saved yet for a behavior, <see cref="AdoptionPlanId"/>
/// is null and placeholder/default values are returned so the UI can still render a card.</summary>
public sealed class AdoptionPlanResponse
{
    public Guid? AdoptionPlanId { get; set; }

    public Guid NarrativeVersionId { get; set; }

    /// <summary>Always set — the plan is inherited from Step 3, never re-entered.</summary>
    public Guid TargetBehaviorId { get; set; }

    public string TargetBehaviorStatement { get; set; } = null!;

    public string? TargetBehaviorActorRoleName { get; set; }

    public string? TargetBehaviorRelatedImpactStatement { get; set; }

    /// <summary>Adoption-category cm.OutcomeMetric linked as this behavior's observable
    /// signal, reused from Step 4. Null when no Adoption metric exists for this behavior yet.</summary>
    public Guid? AdoptionMetricId { get; set; }

    public string? AdoptionMetricName { get; set; }

    /// <summary>Suggested verification source already chosen on the linked metric in
    /// Step 4 — not re-captured here.</summary>
    public string? AdoptionMetricSourceRecordKey { get; set; }

    /// <summary>FK to <see cref="HumanOS.EnterpriseEvolution.ChangeNarrative.Models.AdoptionPlanSupportTypeCode"/>.</summary>
    public string SupportTypeCode { get; set; } = null!;

    public string? SupportSummary { get; set; }

    public Guid? ResponseOwnerPersonId { get; set; }

    public string? ResponseOwnerPersonName { get; set; }

    /// <summary>FK to <see cref="HumanOS.EnterpriseEvolution.ChangeNarrative.Models.AdoptionPlanResponseOwnerRoleCode"/>.</summary>
    public string? ResponseOwnerRoleCode { get; set; }

    /// <summary>FK to <see cref="HumanOS.EnterpriseEvolution.ChangeNarrative.Models.AdoptionPlanReadinessStatusCode"/>.
    /// Ready/NeedsAttention/Incomplete only — no execution/monitoring states.</summary>
    public string ReadinessStatusCode { get; set; } = null!;

    public string? Notes { get; set; }

    public string? PlannedCapabilitySignal { get; set; }

    public string? PlannedMotivationSignal { get; set; }

    public string? PlannedBarrierSource { get; set; }

    public DateTime? CreatedAtUtc { get; set; }

    public DateTime? UpdatedAtUtc { get; set; }
}

/// <summary>Response for GET .../adoption-plan.</summary>
public sealed class AdoptionPlanListResponse
{
    public int TotalCount { get; set; }

    public int ReadyCount { get; set; }

    public int NeedsAttentionCount { get; set; }

    public int IncompleteCount { get; set; }

    public List<AdoptionPlanResponse> Rows { get; set; } = [];
}

/// <summary>Body for PUT .../adoption-plan/behavior/{targetBehaviorId} — upserts the
/// plan for one Target Behavior (creates it on first save, updates it afterwards).</summary>
public sealed class SaveAdoptionPlanRequest
{
    public Guid? AdoptionMetricId { get; set; }

    public string SupportTypeCode { get; set; } = null!;

    public string? SupportSummary { get; set; }

    public Guid? ResponseOwnerPersonId { get; set; }

    public string? ResponseOwnerRoleCode { get; set; }

    public string ReadinessStatusCode { get; set; } = null!;

    public string? Notes { get; set; }

    public string? PlannedCapabilitySignal { get; set; }

    public string? PlannedMotivationSignal { get; set; }

    public string? PlannedBarrierSource { get; set; }
}
