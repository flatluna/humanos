using HumanOS.Models.People;

namespace HumanOS.EnterpriseEvolution.ChangeNarrative.Models;

/// <summary>
/// One organizational effect created by a scope element ("cm.ChangeImpact"). Sits
/// between Scope Boundaries and Target Behaviors in the Scope &amp; Behavior design
/// (MVP wizard Step 3): every impact traces back to the <see cref="ChangeScope"/>
/// row that caused it (and, through it, to the Change Narrative), and every
/// <see cref="TargetBehavior"/> traces back to the impact it addresses
/// (<see cref="TargetBehavior.RelatedImpactId"/>). This closes the traceability
/// chain Narrative -&gt; Scope -&gt; Impact -&gt; Behavior so behaviors never "appear
/// out of nowhere".
/// </summary>
public sealed class ChangeImpact
{
    public Guid ChangeImpactId { get; set; }

    public Guid TenantId { get; set; }

    /// <summary>Parent narrative version this impact row belongs to.</summary>
    public Guid NarrativeVersionId { get; set; }

    /// <summary>Scope element that creates this impact.</summary>
    public Guid ChangeScopeId { get; set; }

    /// <summary>FK to ref.ImpactType (Process/Role/Capability/Technology/Policy/
    /// Department/Metric/Communication/Culture).</summary>
    public short ImpactTypeId { get; set; }

    /// <summary>The organizational effect, in business terms. 1-1,000 characters.</summary>
    public string ImpactStatement { get; set; } = null!;

    /// <summary>Which narrative statement this impact traces back to (free text
    /// quote/paraphrase of the Change Narrative — the narrative is prose, not a
    /// row-addressable table, so this is not a database foreign key).</summary>
    public string? SourceNarrativeElement { get; set; }

    /// <summary>FK to ref.ChangeRoleType. BPMN swimlane role of the contributor who
    /// authored this impact row (e.g. Process Owner/SME). Null when not yet known.</summary>
    public short? ContributorRoleTypeId { get; set; }

    /// <summary>HIGH | MEDIUM | LOW. Set only when this row originated from the
    /// per-scope "Analyze Impact with AI" assistant; null for manually authored
    /// rows. Never auto-approved — the human always reviews before saving.</summary>
    public string? ConfidenceLevel { get; set; }

    /// <summary>Short explanation of why the AI suggested this impact (e.g. "Narrative
    /// explicitly references manager handoffs"). Null for manually authored rows.</summary>
    public string? ReasoningStatement { get; set; }

    /// <summary>Proposed, Accepted, or Rejected — see <see cref="ChangeImpactReviewStatus"/>.
    /// Only Accepted impacts enrich a Role Card's Tomorrow narrative. Defaults to
    /// Accepted so existing/legacy rows (authored before this field existed) keep
    /// behaving exactly as before.</summary>
    public string ReviewStatus { get; set; } = ChangeImpactReviewStatus.Accepted;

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

    public ChangeScope ChangeScope { get; set; } = null!;

    public ImpactType ImpactType { get; set; } = null!;

    public ChangeRoleType? ContributorRoleType { get; set; }

    public Person CreatedByPerson { get; set; } = null!;

    public Person UpdatedByPerson { get; set; } = null!;

    public Person? DeletedByPerson { get; set; }

    public ICollection<TargetBehavior> TargetBehaviors { get; set; } = [];
}
