using HumanOS.Models.People;

namespace HumanOS.EnterpriseEvolution.ChangeNarrative.Models;

/// <summary>
/// One row per included, excluded, or unresolved scope element of a change
/// narrative version ("cm.ChangeScope", Module 1 design doc). Lets the
/// platform query impact across changes (e.g. "which initiatives touch
/// Department X?").
///
/// <see cref="ReferenceId"/> is a polymorphic pointer: depending on
/// <see cref="ScopeTypeId"/> it may point at an existing governed row
/// (e.g. HumanOS Department for DEPARTMENT, JobRole for ROLE, ProcessDocument
/// for PROCESS/POLICY, TechnologyApplication for TECHNOLOGY) or be null when
/// the element is a genuinely new item not yet registered in HumanOS, or for
/// types with no dedicated inventory (ORGANIZATION, LOCATION, POPULATION).
/// Because the target table varies by type, this is NOT a database
/// foreign key; it is validated at the application layer against the table
/// implied by ScopeTypeId.
/// </summary>
public sealed class ChangeScope
{
    public Guid ChangeScopeId { get; set; }

    public Guid TenantId { get; set; }

    /// <summary>Parent narrative version this scope row belongs to.</summary>
    public Guid NarrativeVersionId { get; set; }

    /// <summary>FK to ref.ScopeType (Process/Policy/Technology/Organization/Department/Role/Location/Population).</summary>
    public short ScopeTypeId { get; set; }

    /// <summary>Polymorphic pointer to an existing governed row of the type implied
    /// by ScopeTypeId. Null when the element is proposed or not yet modeled
    /// in HumanOS. Not a database foreign key — see type remarks.</summary>
    public Guid? ReferenceId { get; set; }

    /// <summary>FK to ref.InclusionType (In scope/Out of scope/To be confirmed).</summary>
    public short InclusionTypeId { get; set; }

    /// <summary>FK to ref.ScopeChangeType. Optional: may not be known yet.</summary>
    public short? ChangeTypeId { get; set; }

    /// <summary>Readable boundary statement — doubles as the "future state" (how
    /// this will work after the change) for Process/Policy scope elements; for
    /// other scope types it is simply the boundary description. Human-authored,
    /// may also be AI-suggested. 1-1,000 characters.</summary>
    public string ScopeStatement { get; set; } = null!;

    /// <summary>How this process/policy works today, before the change. Only
    /// meaningful when ScopeTypeId is Process or Policy. Always human-authored —
    /// the AI has no way to know the organization's actual as-is practice, so this
    /// is never suggested/pre-filled. Null for other scope types (Technology,
    /// Organization, Department, Role, Location, Population), which don't have a
    /// current/future state of their own.</summary>
    public string? CurrentStateStatement { get; set; }

    /// <summary>FK to ref.InformationConfidenceType. Confidence in this scope statement.</summary>
    public short InformationConfidenceTypeId { get; set; }

    /// <summary>FK to ref.ChangeRoleType. BPMN swimlane role of the contributor who
    /// authored this scope row (e.g. Process Owner/SME). Null when not yet known.</summary>
    public short? ContributorRoleTypeId { get; set; }

    /// <summary>Optional traceability link to the specific <see cref="ChangeItem"/>
    /// (Process/Application/Tool/Job role/etc.) this scope row was originated by or
    /// added in support of. Null for legacy rows or rows not yet attributed to a
    /// specific change — this never blocks adding/editing a scope row.</summary>
    public Guid? ChangeItemId { get; set; }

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

    public ScopeType ScopeType { get; set; } = null!;

    public InclusionType InclusionType { get; set; } = null!;

    public ScopeChangeType? ChangeType { get; set; }

    public InformationConfidenceType InformationConfidenceType { get; set; } = null!;

    public ChangeRoleType? ContributorRoleType { get; set; }

    public ChangeItem? ChangeItem { get; set; }

    public ICollection<ChangeImpact> Impacts { get; set; } = [];

    public Person CreatedByPerson { get; set; } = null!;

    public Person UpdatedByPerson { get; set; } = null!;

    public Person? DeletedByPerson { get; set; }
}
