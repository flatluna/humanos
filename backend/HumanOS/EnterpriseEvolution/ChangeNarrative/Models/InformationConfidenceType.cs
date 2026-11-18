namespace HumanOS.EnterpriseEvolution.ChangeNarrative.Models;

/// <summary>
/// Reference table (schema "ref") for <see cref="ChangeNarrativeVersion.InformationConfidenceTypeId"/>.
/// How confident the narrative author is in the facts/baseline behind the
/// version at the time it was written. Per Module 1 design doc revised
/// section 5.2: "VERIFIED/PRELIMINARY/HYPOTHESIS/TO_BE_DISCOVERED"; default PRELIMINARY.
/// </summary>
public sealed class InformationConfidenceType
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

    public ICollection<ChangeNarrativeVersion> Versions { get; set; } = [];
}

/// <summary>Seeded <see cref="InformationConfidenceType"/> codes.</summary>
public static class InformationConfidenceTypeCode
{
    public const string Verified = "VERIFIED";
    public const string Preliminary = "PRELIMINARY";
    public const string Hypothesis = "HYPOTHESIS";
    public const string ToBeDiscovered = "TO_BE_DISCOVERED";
}
