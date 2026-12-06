using HumanOS.EnterpriseEvolution.Culture.Models;
using HumanOS.Models.People;

namespace HumanOS.EnterpriseEvolution.ChangeNarrative.Models;

/// <summary>
/// Links one reusable, organization-wide <see cref="CulturePrinciple"/> to a specific
/// <see cref="ChangeNarrativeVersion"/>, contextualizing it for that change instead of
/// duplicating it. Surfaced to the Narrative Architect, Process &amp; Role Impact,
/// Insights, and Assessment &amp; Evidence agents so they can adapt language, anticipate
/// adoption friction, and recommend culturally aligned behaviors without ever modifying
/// the underlying Culture Library principle.
/// </summary>
public sealed class ChangeCultureContext
{
    public Guid ChangeCultureContextId { get; set; }

    public Guid TenantId { get; set; }

    /// <summary>Parent narrative version this context row belongs to.</summary>
    public Guid NarrativeVersionId { get; set; }

    /// <summary>Organizational Culture Library principle being contextualized.
    /// The principle itself is never duplicated or modified here.</summary>
    public Guid CulturePrincipleId { get; set; }

    /// <summary>Enabler | Friction | Both — see
    /// <see cref="ChangeCultureContextInfluenceType"/>.</summary>
    public string Influence { get; set; } = null!;

    /// <summary>Short, initiative-specific explanation of how this principle helps or
    /// hinders adoption of this particular change.</summary>
    public string ChangeImpactSummary { get; set; } = null!;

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

    public CulturePrinciple CulturePrinciple { get; set; } = null!;

    public Person CreatedByPerson { get; set; } = null!;

    public Person UpdatedByPerson { get; set; } = null!;

    public Person? DeletedByPerson { get; set; }
}
