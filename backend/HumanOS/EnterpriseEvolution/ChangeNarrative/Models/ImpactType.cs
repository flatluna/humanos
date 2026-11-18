namespace HumanOS.EnterpriseEvolution.ChangeNarrative.Models;

/// <summary>
/// Reference table (schema "ref") for <see cref="ChangeImpact.ImpactTypeId"/>.
/// The kind of organizational effect a scope element creates.
/// </summary>
public sealed class ImpactType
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

    public ICollection<ChangeImpact> Impacts { get; set; } = [];
}

/// <summary>Seeded <see cref="ImpactType"/> codes.</summary>
public static class ImpactTypeCode
{
    public const string Process = "PROCESS";
    public const string Role = "ROLE";
    public const string Capability = "CAPABILITY";
    public const string Technology = "TECHNOLOGY";
    public const string Policy = "POLICY";
    public const string Department = "DEPARTMENT";
    public const string Metric = "METRIC";
    public const string Communication = "COMMUNICATION";
    public const string Culture = "CULTURE";
}
