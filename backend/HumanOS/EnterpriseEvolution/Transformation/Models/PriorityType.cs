namespace HumanOS.EnterpriseEvolution.Transformation.Models;

/// <summary>
/// Reference table (schema "ref") for <see cref="TransformationInitiative.PriorityTypeId"/>.
/// Global for all tenants at launch; revisable to per-tenant extensions later
/// (section 4.1 decision) — see Enterprise Evolution data dictionary, section 3.3.
/// </summary>
public sealed class PriorityType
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

    public ICollection<TransformationInitiative> Initiatives { get; set; } = [];
}

/// <summary>Seeded <see cref="PriorityType"/> codes (section 3.3).</summary>
public static class PriorityTypeCode
{
    public const string Low = "LOW";
    public const string Medium = "MEDIUM";
    public const string High = "HIGH";
    public const string Critical = "CRITICAL";
}
