namespace HumanOS.EnterpriseEvolution.ChangeNarrative.Models;

/// <summary>
/// Reference table (schema "ref") for <see cref="OutcomeMetric.BaselineStatusTypeId"/>.
/// Whether a reliable baseline value already exists for the metric.
/// </summary>
public sealed class BaselineStatusType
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

    public ICollection<OutcomeMetric> OutcomeMetrics { get; set; } = [];
}

/// <summary>Seeded <see cref="BaselineStatusType"/> codes.</summary>
public static class BaselineStatusTypeCode
{
    public const string Available = "AVAILABLE";
    public const string NeedsValidation = "NEEDS_VALIDATION";
    public const string DoesNotExist = "DOES_NOT_EXIST";
    public const string EstablishDuringDiscovery = "ESTABLISH_DURING_DISCOVERY";
}
