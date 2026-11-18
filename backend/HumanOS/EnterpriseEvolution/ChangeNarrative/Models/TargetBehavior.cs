namespace HumanOS.EnterpriseEvolution.ChangeNarrative.Models;

/// <summary>
/// Defines one observable behavior expected from an actor and the evidence
/// required to demonstrate readiness ("cm.TargetBehavior", Module 1 design doc).
///
/// Doc's "ActorRoleId / existing JobRole" maps directly to HumanOS's existing
/// <see cref="HumanOS.Models.OrgStructure.JobRole"/> table — unlike other
/// Enterprise Evolution fields, no substitution was needed here.
/// </summary>
public sealed class TargetBehavior
{
    public Guid TargetBehaviorId { get; set; }

    public Guid TenantId { get; set; }

    /// <summary>Parent narrative version this behavior belongs to.</summary>
    public Guid NarrativeVersionId { get; set; }

    /// <summary>Unique per initiative. E.g. "B4".</summary>
    public string BehaviorCode { get; set; } = null!;

    /// <summary>Existing JobRole in the same tenant. Null when the behavior applies
    /// broadly / role not yet determined.</summary>
    public Guid? ActorRoleId { get; set; }

    /// <summary>cm.ChangeImpact this behavior addresses. Closes the Narrative -&gt;
    /// Scope -&gt; Impact -&gt; Behavior traceability chain. Nullable for rows created
    /// before Impact Analysis existed; required (application layer) for new rows.</summary>
    public Guid? RelatedImpactId { get; set; }

    /// <summary>When the behavior is required.</summary>
    public string TriggerStatement { get; set; } = null!;

    /// <summary>The observable action itself.</summary>
    public string BehaviorStatement { get; set; } = null!;

    /// <summary>Inspectable result of performing the behavior.</summary>
    public string? ExpectedOutput { get; set; }

    /// <summary>Quality, safety, timing, or policy standard the behavior must meet.</summary>
    public string? StandardStatement { get; set; }

    /// <summary>What must not happen.</summary>
    public string? AntiBehaviorStatement { get; set; }

    /// <summary>Evidence proving performance of this behavior.</summary>
    public string EvidenceRule { get; set; } = null!;

    /// <summary>1-5.</summary>
    public byte? RequiredProficiencyLevel { get; set; }

    /// <summary>FK to ref.ChangeRoleType. BPMN swimlane role of the contributor who
    /// defined this behavior (e.g. Process Owner/SME, Manager). Null when not yet known.</summary>
    public short? ContributorRoleTypeId { get; set; }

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

    public HumanOS.Models.OrgStructure.JobRole? ActorRole { get; set; }

    public ChangeImpact? RelatedImpact { get; set; }

    public ChangeRoleType? ContributorRoleType { get; set; }

    public HumanOS.Models.People.Person CreatedByPerson { get; set; } = null!;

    public HumanOS.Models.People.Person UpdatedByPerson { get; set; } = null!;

    public HumanOS.Models.People.Person? DeletedByPerson { get; set; }
}
