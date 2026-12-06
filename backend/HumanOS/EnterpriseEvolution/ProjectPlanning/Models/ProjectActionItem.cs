using HumanOS.EnterpriseEvolution.ChangeNarrative.Models;
using HumanOS.Models.People;

namespace HumanOS.EnterpriseEvolution.ProjectPlanning.Models;

/// <summary>
/// A single, owned, dated task on the Project Plan's "Adoption Actions" view
/// ("cm.ProjectActionItem"). Anchored to a <see cref="ProjectMilestone"/> and to
/// exactly one of a <see cref="TargetBehavior"/> (behavior readiness: knowledge/
/// practice/reinforcement) or a <see cref="ChangeImpact"/> (impact remediation:
/// "update the process/app/policy"). This is deliberately distinct from
/// <see cref="AdoptionPlan"/>: AdoptionPlan defines, at design time, what kind of
/// support a Target Behavior needs overall; ProjectActionItem is an execution-time
/// task tied to a date and an owner on the timeline. Neither replaces the other.
/// </summary>
public sealed class ProjectActionItem
{
    public Guid ProjectActionItemId { get; set; }

    public Guid TenantId { get; set; }

    public Guid MilestoneId { get; set; }

    /// <summary>BehaviorReadiness | ImpactRemediation. See <see cref="ProjectActionItemSourceTypeCode"/>.</summary>
    public string SourceTypeCode { get; set; } = null!;

    /// <summary>Set when SourceTypeCode = BehaviorReadiness.</summary>
    public Guid? RelatedTargetBehaviorId { get; set; }

    /// <summary>Set when SourceTypeCode = ImpactRemediation.</summary>
    public Guid? RelatedChangeImpactId { get; set; }

    public string ActionStatement { get; set; } = null!;

    public Guid? OwnerPersonId { get; set; }

    /// <summary>Reuses <see cref="HumanOS.EnterpriseEvolution.ChangeNarrative.Models.AdoptionPlanResponseOwnerRoleCode"/>
    /// values (ProcessOwner, ApplicationOwner, Manager, DepartmentLeader, ChangeLead,
    /// LearningOwner, ExecutiveSponsor, SponsorCoalition) so owner-role vocabulary stays
    /// single-sourced across Adoption and Project Planning.</summary>
    public string? OwnerRoleCode { get; set; }

    public string? ExpectedResult { get; set; }

    /// <summary>Initiate | Design | Develop | Deploy | Stabilize — where this task
    /// sits in the adoption lifecycle (discovery/assessment; defining the new
    /// process/role/policy/use case; building or writing it; rolling it out,
    /// including generating capabilities/training; and confirming it sticks in
    /// practice). See <see cref="ProjectActionItemPhaseCode"/>.</summary>
    public string PhaseCode { get; set; } = ProjectActionItemPhaseCode.Design;

    /// <summary>True when this action item is about documenting a change and
    /// publishing it as training content in EngramsIQ Studio so the affected
    /// employees' course/Engrams (capabilities) are generated or updated — set by
    /// the agent, surfaced in the UI as a "Capability" highlight.</summary>
    public bool IsCapabilityEnablement { get; set; }

    /// <summary>Draft | Open | InProgress | Completed. See <see cref="ProjectActionItemStatusCode"/>.</summary>
    public string StatusCode { get; set; } = ProjectActionItemStatusCode.Draft;

    /// <summary>Free-text description of what was actually done in the real world
    /// to execute this step (e.g. "Se diseñó el nuevo proceso X"). Set together
    /// with <see cref="ExecutedByPersonId"/>/<see cref="ExecutedAtUtc"/> when the
    /// step is recorded as executed; this is what moves StatusCode to Completed —
    /// a status change alone never implies real-world evidence was captured.</summary>
    public string? ExecutionNotes { get; set; }

    public Guid? ExecutedByPersonId { get; set; }

    public DateTime? ExecutedAtUtc { get; set; }

    /// <summary>Person who reviewed/authorized the execution evidence above
    /// (e.g. the owner's manager). Informational only — approval does not gate
    /// StatusCode, since a step can be Completed from execution alone.</summary>
    public Guid? ApprovedByPersonId { get; set; }

    public DateTime? ApprovedAtUtc { get; set; }

    public string? ApprovalNotes { get; set; }

    /// <summary>True when this is a Knowledge/Practice behavior action scheduled on
    /// or after the initiative's go-live milestone — computed by the service/agent,
    /// never user-edited directly.</summary>
    public bool IsLateWarning { get; set; }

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

    public ProjectMilestone Milestone { get; set; } = null!;

    public TargetBehavior? RelatedTargetBehavior { get; set; }

    public ChangeImpact? RelatedChangeImpact { get; set; }

    public Person? OwnerPerson { get; set; }

    public Person? ExecutedByPerson { get; set; }

    public Person? ApprovedByPerson { get; set; }

    public Person CreatedByPerson { get; set; } = null!;

    public Person UpdatedByPerson { get; set; } = null!;

    public Person? DeletedByPerson { get; set; }
}

/// <summary>Allowed values for <see cref="ProjectActionItem.SourceTypeCode"/>.</summary>
public static class ProjectActionItemSourceTypeCode
{
    /// <summary>Action prepares/reinforces a specific Target Behavior (Knowledge,
    /// Practice, or Reinforcement activity).</summary>
    public const string BehaviorReadiness = "BehaviorReadiness";

    /// <summary>Action remediates a Change Impact (e.g. "update the process",
    /// "update the application", "update the policy").</summary>
    public const string ImpactRemediation = "ImpactRemediation";
}

/// <summary>Allowed values for <see cref="ProjectActionItem.StatusCode"/>.</summary>
public static class ProjectActionItemStatusCode
{
    public const string Draft = "Draft";
    public const string Open = "Open";
    public const string InProgress = "InProgress";
    public const string Completed = "Completed";
}

/// <summary>Allowed values for <see cref="ProjectActionItem.PhaseCode"/> — the
/// adoption-lifecycle phase (Prosci-style Initiate/Design/Develop/Deploy/Stabilize)
/// this task belongs to, independent of which Milestone it rolls up to.</summary>
public static class ProjectActionItemPhaseCode
{
    /// <summary>Discovery/assessment — understanding whether and how something
    /// must change before committing to a design.</summary>
    public const string Initiate = "Initiate";

    /// <summary>Defining the new process, role, policy, or use case — the target
    /// state is decided but not yet built.</summary>
    public const string Design = "Design";

    /// <summary>Building/writing the change itself (configuring a system,
    /// drafting the updated document, implementing the new definition).</summary>
    public const string Develop = "Develop";

    /// <summary>Rolling the change out to affected people: communicating it,
    /// testing/going live, and generating or assigning the capabilities/training
    /// content people need.</summary>
    public const string Deploy = "Deploy";

    /// <summary>Confirming the change sticks in practice after go-live — testing,
    /// feedback, and reinforcement.</summary>
    public const string Stabilize = "Stabilize";
}
