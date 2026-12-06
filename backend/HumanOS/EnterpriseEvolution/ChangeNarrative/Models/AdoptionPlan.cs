namespace HumanOS.EnterpriseEvolution.ChangeNarrative.Models;

/// <summary>Reference codes for <see cref="AdoptionPlan.SupportTypeCode"/> — the kind
/// of support expected to prepare people to perform a Target Behavior.</summary>
public static class AdoptionPlanSupportTypeCode
{
    public const string RoleSpecificGuidance = "role_specific_guidance";
    public const string ManagerExplanation = "manager_explanation";
    public const string PracticeOrSimulation = "practice_or_simulation";
    public const string JobAid = "job_aid";
    public const string ProcessWalkthrough = "process_walkthrough";
    public const string SystemGuidance = "system_guidance";
    public const string ManagerCheckpoint = "manager_checkpoint";
    public const string PeerOrBuddySupport = "peer_or_buddy_support";
    public const string NoAdditionalSupportRequired = "no_additional_support_required";
    public const string ToBeDetermined = "to_be_determined";
}

/// <summary>Reference codes for <see cref="AdoptionPlan.ResponseOwnerRoleCode"/> — who
/// should respond if adoption of the behavior is off track (assigned later, during
/// Monitor &amp; Reinforce).</summary>
public static class AdoptionPlanResponseOwnerRoleCode
{
    public const string Manager = "manager";
    public const string ProcessOwner = "process_owner";
    public const string ChangeLead = "change_lead";
    public const string DepartmentLeader = "department_leader";
    public const string ApplicationOwner = "application_owner";
    public const string LearningOwner = "learning_owner";
    public const string ExecutiveSponsor = "executive_sponsor";
    public const string SponsorCoalition = "sponsor_coalition";
}

/// <summary>Planning-stage readiness of an <see cref="AdoptionPlan"/> row. Deliberately
/// limited to Design-time concepts — no execution/monitoring states (e.g. Willing,
/// Able, Blocked, On track) belong here; those require real evidence collected later.</summary>
public static class AdoptionPlanReadinessStatusCode
{
    public const string Ready = "ready";
    public const string NeedsAttention = "needs_attention";
    public const string Incomplete = "incomplete";
}

/// <summary>
/// Defines how a single accepted <see cref="TargetBehavior"/> will be supported,
/// observed via a linked Adoption metric, and who should respond if adoption is off
/// track ("cm.AdoptionPlan", MVP wizard Step 5 "Adoption Plan").
///
/// Deliberately lightweight: references existing Target Behavior and Outcome Metric
/// rows instead of duplicating their data. Does not implement capability/motivation
/// scoring, M x C positioning, dashboards, or corrective actions — those belong to
/// later Deploy/Monitor/Reinforce product capabilities. <see cref="PlannedCapabilitySignal"/>,
/// <see cref="PlannedMotivationSignal"/> and <see cref="PlannedBarrierSource"/> only
/// preserve room for that future work; they are not scored here.
/// </summary>
public sealed class AdoptionPlan
{
    public Guid AdoptionPlanId { get; set; }

    public Guid TenantId { get; set; }

    /// <summary>Parent narrative version this plan belongs to.</summary>
    public Guid NarrativeVersionId { get; set; }

    /// <summary>The Target Behavior this plan supports. One plan per behavior.</summary>
    public Guid TargetBehaviorId { get; set; }

    /// <summary>Adoption-category cm.OutcomeMetric linked as this behavior's
    /// observable signal. Null until Step 4 defines/links one.</summary>
    public Guid? AdoptionMetricId { get; set; }

    /// <summary>FK to <see cref="AdoptionPlanSupportTypeCode"/>.</summary>
    public string SupportTypeCode { get; set; } = null!;

    /// <summary>Short, human-readable description of the support (e.g. "Role-specific
    /// pathway and manager checkpoint"). AI-suggested, human-editable.</summary>
    public string? SupportSummary { get; set; }

    /// <summary>Who should respond if adoption is off track. Optional — may remain
    /// unassigned ("Pending assignment") at Design time.</summary>
    public Guid? ResponseOwnerPersonId { get; set; }

    /// <summary>FK to <see cref="AdoptionPlanResponseOwnerRoleCode"/>. Optional.</summary>
    public string? ResponseOwnerRoleCode { get; set; }

    /// <summary>FK to <see cref="AdoptionPlanReadinessStatusCode"/>.</summary>
    public string ReadinessStatusCode { get; set; } = null!;

    public string? Notes { get; set; }

    /// <summary>Future extensibility only — not scored or displayed as a current fact
    /// during Change Design. Surfaced under "Advanced adoption planning".</summary>
    public string? PlannedCapabilitySignal { get; set; }

    /// <summary>Future extensibility only — see <see cref="PlannedCapabilitySignal"/>.</summary>
    public string? PlannedMotivationSignal { get; set; }

    /// <summary>Future extensibility only — see <see cref="PlannedCapabilitySignal"/>.</summary>
    public string? PlannedBarrierSource { get; set; }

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

    public TargetBehavior TargetBehavior { get; set; } = null!;

    public OutcomeMetric? AdoptionMetric { get; set; }

    public HumanOS.Models.People.Person? ResponseOwnerPerson { get; set; }

    public HumanOS.Models.People.Person CreatedByPerson { get; set; } = null!;

    public HumanOS.Models.People.Person UpdatedByPerson { get; set; } = null!;

    public HumanOS.Models.People.Person? DeletedByPerson { get; set; }
}
