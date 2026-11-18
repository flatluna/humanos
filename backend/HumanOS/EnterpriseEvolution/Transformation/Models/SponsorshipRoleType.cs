namespace HumanOS.EnterpriseEvolution.Transformation.Models;

/// <summary>
/// Reference table (schema "ref") for the part a person plays in the
/// sponsorship coalition of a <see cref="TransformationInitiative"/>
/// (Layer 3.5 "Leadership &amp; Sponsorship", added per Prosci/Kotter/PCI
/// best-practice gap analysis). Distinct from
/// <see cref="HumanOS.EnterpriseEvolution.ChangeNarrative.Models.ChangeRoleType"/>,
/// which tracks the BPMN authoring role on individual rows (Scope/Behavior/
/// Evidence), not coalition membership.
/// </summary>
public sealed class SponsorshipRoleType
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

/// <summary>Seeded <see cref="SponsorshipRoleType"/> codes.</summary>
public static class SponsorshipRoleTypeCode
{
    public const string PrimarySponsor = "PRIMARY_SPONSOR";
    public const string CoalitionMember = "COALITION_MEMBER";
    public const string Influencer = "INFLUENCER";
}
