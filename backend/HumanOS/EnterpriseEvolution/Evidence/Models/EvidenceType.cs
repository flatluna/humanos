namespace HumanOS.EnterpriseEvolution.Evidence.Models;

/// <summary>
/// Reference table (schema "ref") for <see cref="EvidenceItem.EvidenceTypeId"/>.
/// The kind of artifact being cataloged.
/// </summary>
public sealed class EvidenceType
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

    public ICollection<EvidenceItem> EvidenceItems { get; set; } = [];
}

/// <summary>Seeded <see cref="EvidenceType"/> codes.</summary>
public static class EvidenceTypeCode
{
    public const string Document = "DOCUMENT";
    public const string Metric = "METRIC";
    public const string Report = "REPORT";
    public const string Interview = "INTERVIEW";
    public const string Observation = "OBSERVATION";
    public const string Assessment = "ASSESSMENT";
    public const string SystemRecord = "SYSTEM_RECORD";
    public const string Other = "OTHER";
}
