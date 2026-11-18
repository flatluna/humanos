namespace HumanOS.EnterpriseEvolution.ChangeNarrative.Models;

/// <summary>
/// Reference table (schema "ref") for <see cref="ChangeScope.ScopeTypeId"/>.
/// The kind of organizational element a scope row describes.
/// </summary>
public sealed class ScopeType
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

/// <summary>Seeded <see cref="ScopeType"/> codes.</summary>
public static class ScopeTypeCode
{
    public const string Process = "PROCESS";
    public const string Policy = "POLICY";
    public const string Technology = "TECHNOLOGY";
    public const string Organization = "ORGANIZATION";
    public const string Department = "DEPARTMENT";
    public const string Role = "ROLE";
    public const string Location = "LOCATION";
    public const string Population = "POPULATION";
    public const string Other = "OTHER";
}
