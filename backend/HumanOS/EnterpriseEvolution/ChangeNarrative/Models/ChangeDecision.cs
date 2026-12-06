namespace HumanOS.EnterpriseEvolution.ChangeNarrative.Models;

/// <summary>
/// Records each sponsor/reviewer decision against the exact narrative version
/// reviewed ("cm.ChangeDecision", Module 1 design doc).
///
/// Doc's "DecisionMakerTenantUserId" (the system actor) and
/// "DecisionMakerPersonId" (the business identity) both map to HumanOS's
/// <see cref="HumanOS.Models.People.Person"/> — kept as two separate FKs since
/// they can differ (e.g. an admin recording a decision on behalf of a sponsor).
/// </summary>
public sealed class ChangeDecision
{
    public Guid ChangeDecisionId { get; set; }

    public Guid TenantId { get; set; }

    /// <summary>Exact narrative version that was reviewed.</summary>
    public Guid NarrativeVersionId { get; set; }

    public short? DecisionTypeId { get; set; }

    /// <summary>Same-tenant human actor who recorded the decision in the system.</summary>
    public Guid DecisionMakerTenantUserPersonId { get; set; }

    /// <summary>Business person identity behind the decision, when different from
    /// the recording actor (e.g. sponsor whose decision was logged by an admin).</summary>
    public Guid? DecisionMakerPersonId { get; set; }

    public DateTime DecisionAtUtc { get; set; }

    /// <summary>Required explanation for the decision.</summary>
    public string? DecisionReason { get; set; }

    /// <summary>Required when <see cref="DecisionTypeId"/> is CONDITIONALLY_APPROVE.</summary>
    public string? Conditions { get; set; }

    public DateOnly? ConditionsDueDate { get; set; }

    public string? ReadinessStatusAtDecisionCode { get; set; }

    public bool? ResubmissionAllowed { get; set; }

    public bool IsDraft { get; set; }

    /// <summary>Prior decision this one replaces.</summary>
    public Guid? SupersedesDecisionId { get; set; }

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

    public ChangeDecisionType? DecisionType { get; set; }

    public HumanOS.Models.People.Person DecisionMakerTenantUserPerson { get; set; } = null!;

    public HumanOS.Models.People.Person? DecisionMakerPerson { get; set; }

    public ChangeDecision? SupersedesDecision { get; set; }

    public HumanOS.Models.People.Person CreatedByPerson { get; set; } = null!;

    public HumanOS.Models.People.Person UpdatedByPerson { get; set; } = null!;

    public HumanOS.Models.People.Person? DeletedByPerson { get; set; }

    public ICollection<ChangeDecisionItem> Items { get; set; } = [];
}
