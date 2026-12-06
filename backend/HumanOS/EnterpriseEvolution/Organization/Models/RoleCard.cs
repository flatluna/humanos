using HumanOS.EnterpriseEvolution.ChangeNarrative.Models;
using HumanOS.Models.OrgStructure;
using HumanOS.Models.People;

namespace HumanOS.EnterpriseEvolution.Organization.Models;

/// <summary>
/// One impacted role, one Role Card: the Today/Tomorrow behavior set a single
/// JobRole is assessed against for one change ("The change behind the role
/// card" — Behavior Adoption Platform capability model). This is what
/// Organization (matrix layer 4) hands to Capability Building (5), the
/// Motivation Questionnaire's identity flag (6), and the Capability Tutor (7):
/// without this row, those three layers have nothing to read.
///
/// Scoped per <see cref="NarrativeVersionId"/> + <see cref="JobRoleId"/>, same
/// shape as <see cref="TargetBehavior"/> (ActorRoleId/NarrativeVersionId) —
/// deliberately so a Role Card's behaviors can be traced back to the same
/// Change Impact chain documented there.
/// </summary>
public sealed class RoleCard
{
    public Guid RoleCardId { get; set; }

    public Guid TenantId { get; set; }

    /// <summary>Parent narrative version this Role Card belongs to.</summary>
    public Guid NarrativeVersionId { get; set; }

    /// <summary>Existing JobRole this card assesses. Unique per NarrativeVersionId —
    /// one card per impacted role per initiative.</summary>
    public Guid JobRoleId { get; set; }

    /// <summary>Lifecycle state: Draft, Published, Retired — see
    /// <see cref="RoleCardStatus"/>.</summary>
    public string Status { get; set; } = RoleCardStatus.Draft;

    /// <summary>Monotonic content version. Incremented whenever approved content
    /// changes, so Communication can bind delivery to an exact revision.</summary>
    public int Version { get; set; } = 1;

    /// <summary>The change told from this role's own perspective — "The change
    /// behind the role card" ("A lender puts an AI model into its small-business
    /// lending... It does not decide — the analyst still does."). Distinct from
    /// <see cref="ChangeNarrativeVersion.ChangeStatement"/>, which is initiative-wide;
    /// this is what makes the card legible to the one role it is about.</summary>
    public string? RoleChangeSummary { get; set; }

    /// <summary>Latest structured AI-authored Role Card proposal. Human-reviewed
    /// data remains stored separately in this JSON until the reviewer accepts it
    /// into the card's operational fields.</summary>
    public string? AiDraftJson { get; set; }

    public DateTime? AiDraftGeneratedAtUtc { get; set; }

    public Guid? AiDraftGeneratedByPersonId { get; set; }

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

    public JobRole JobRole { get; set; } = null!;

    public Person CreatedByPerson { get; set; } = null!;

    public Person UpdatedByPerson { get; set; } = null!;

    public Person? DeletedByPerson { get; set; }

    public Person? AiDraftGeneratedByPerson { get; set; }

    /// <summary>This card's behaviors are not owned here — they are the
    /// <see cref="TargetBehavior"/> rows of the same NarrativeVersionId whose
    /// ActorRoleId equals <see cref="JobRoleId"/>, queried by the Organization
    /// service rather than modeled as a direct FK, to avoid duplicating
    /// TargetBehavior's existing Scope &amp; Behavior wizard step/service/agent.</summary>
    public ICollection<RoleCardPersonAssignment> PersonAssignments { get; set; } = [];

    /// <summary>Which of the initiative's approved Success Metrics the reviewer
    /// has selected as what this role's change is expected to help produce — see
    /// <see cref="RoleCardOutcomeMetric"/>.</summary>
    public ICollection<RoleCardOutcomeMetric> OutcomeMetrics { get; set; } = [];
}
