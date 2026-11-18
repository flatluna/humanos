namespace HumanOS.EnterpriseEvolution.Transformation.Models;

/// <summary>
/// Global reference table (schema "ref") for <see cref="TransformationInitiative.SourceSystemTypeId"/>.
/// System that originated the initiative record — see Enterprise Evolution
/// data dictionary, section 3.4.
/// </summary>
public sealed class SourceSystemType
{
    public short TypeId { get; set; }

    public string Code { get; set; } = null!;

    public string Name { get; set; } = null!;

    public string? Description { get; set; }

    /// <summary>
    /// Whether this source is external to EngramsIQ. When true,
    /// <see cref="TransformationInitiative.SourceRecordKey"/> is required
    /// (enforced by the application layer; not expressible as a single-table
    /// SQL CHECK constraint).
    /// </summary>
    public bool IsExternal { get; set; }

    public short SortOrder { get; set; }

    public bool IsActive { get; set; } = true;

    public bool IsSystem { get; set; } = true;

    public DateTime CreatedAtUtc { get; set; }

    /*
     * Navigation properties
     */

    public ICollection<TransformationInitiative> Initiatives { get; set; } = [];
}

/// <summary>Seeded <see cref="SourceSystemType"/> codes (section 3.4).</summary>
public static class SourceSystemTypeCode
{
    public const string EngramsIq = "ENGRAMSIQ";
    public const string AzureDevOps = "AZURE_DEVOPS";
    public const string Jira = "JIRA";
    public const string ServiceNow = "SERVICENOW";
    public const string Imported = "IMPORTED";
    public const string Other = "OTHER";
}
