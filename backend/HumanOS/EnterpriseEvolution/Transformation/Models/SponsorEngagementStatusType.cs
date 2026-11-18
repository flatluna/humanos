namespace HumanOS.EnterpriseEvolution.Transformation.Models;

/// <summary>
/// Reference table (schema "ref") for how actively a sponsor is currently
/// backing a <see cref="TransformationInitiative"/> (Layer 3.5 "Leadership
/// &amp; Sponsorship"). A current-state snapshot, not an event log — see
/// <see cref="ChangeSponsor.LastAssessedAtUtc"/>. A future
/// cm.SponsorEngagementEvent table may add a full history; out of MVP scope.
/// </summary>
public sealed class SponsorEngagementStatusType
{
    public short TypeId { get; set; }

    public string Code { get; set; } = null!;

    public string Name { get; set; } = null!;

    public string? Description { get; set; }

    public short SortOrder { get; set; }

    public bool IsActive { get; set; } = true;

    public bool IsSystem { get; set; } = true;

    public DateTime CreatedAtUtc { get; set; }

    /*
     * Navigation properties
     */

    public ICollection<ChangeSponsor> ChangeSponsors { get; set; } = [];
}

/// <summary>Seeded <see cref="SponsorEngagementStatusType"/> codes.</summary>
public static class SponsorEngagementStatusTypeCode
{
    public const string Active = "ACTIVE";
    public const string Passive = "PASSIVE";
    public const string NotEngaged = "NOT_ENGAGED";
    public const string Resistant = "RESISTANT";
}
