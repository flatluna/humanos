namespace HumanOS.EnterpriseEvolution.ChangeNarrative.Models;

/// <summary>
/// Reference table (schema "ref") for <see cref="ChangeScope.InclusionTypeId"/>.
/// Whether a scope element is in, out, or still undecided.
/// </summary>
public sealed class InclusionType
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

    public ICollection<ChangeScope> ScopeRows { get; set; } = [];
}

/// <summary>Seeded <see cref="InclusionType"/> codes.</summary>
public static class InclusionTypeCode
{
    public const string InScope = "IN_SCOPE";
    public const string OutOfScope = "OUT_OF_SCOPE";
    public const string ToBeConfirmed = "TO_BE_CONFIRMED";
}
