using HumanOS.Models.People;

namespace HumanOS.EnterpriseEvolution.Transformation.Models;

/// <summary>
/// One row per member of the sponsorship coalition of a
/// <see cref="TransformationInitiative"/> ("cm.ChangeSponsor") — Layer 3.5
/// "Leadership &amp; Sponsorship", added to close a gap vs. Prosci ("active and
/// visible sponsorship" = #1 success factor), Kotter ("Guiding Coalition"),
/// and PCI ("Effective Change Leadership").
///
/// Complements, not replaces, <see cref="TransformationInitiative.SponsorPersonId"/>/
/// <see cref="TransformationInitiative.TransformationLeadPersonId"/>: those two
/// single-person FKs remain the accountable sponsor/lead for approval workflow;
/// this table lets a wider coalition (CIO, VP Sales, CFO, etc.) each be tracked
/// with their own engagement state.
///
/// MVP scope: a current-state snapshot (<see cref="EngagementStatusTypeId"/>,
/// scores, <see cref="LastAssessedAtUtc"/>), not an event log. A future
/// cm.SponsorEngagementEvent table may add full communications/participation
/// history; explicitly deferred.
/// </summary>
public sealed class ChangeSponsor
{
    public Guid ChangeSponsorId { get; set; }

    public Guid TenantId { get; set; }

    public Guid InitiativeId { get; set; }

    /// <summary>The coalition member. Must exist in the same tenant.</summary>
    public Guid PersonId { get; set; }

    /// <summary>FK to ref.SponsorshipRoleType (Primary Sponsor/Coalition Member/Influencer).</summary>
    public short SponsorshipRoleTypeId { get; set; }

    /// <summary>FK to ref.SponsorEngagementStatusType. Initial: Not Engaged.</summary>
    public short EngagementStatusTypeId { get; set; }

    /// <summary>1-5. How visibly this sponsor shows up (town halls, communications, etc.).</summary>
    public byte? VisibilityScore { get; set; }

    /// <summary>1-5. Overall effectiveness of this person's sponsorship behavior.</summary>
    public byte? SponsorshipScore { get; set; }

    /// <summary>When the scores/status above were last reviewed.</summary>
    public DateTime? LastAssessedAtUtc { get; set; }

    public string? Notes { get; set; }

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

    public TransformationInitiative Initiative { get; set; } = null!;

    public Person Person { get; set; } = null!;

    public SponsorshipRoleType SponsorshipRoleType { get; set; } = null!;

    public SponsorEngagementStatusType EngagementStatusType { get; set; } = null!;

    public Person CreatedByPerson { get; set; } = null!;

    public Person UpdatedByPerson { get; set; } = null!;

    public Person? DeletedByPerson { get; set; }
}
