namespace HumanOS.EnterpriseEvolution.Transformation.Models;

/// <summary>
/// Global reference table (schema "ref") for <see cref="TransformationInitiative.LifecycleStageTypeId"/>.
/// Stage of the transformation lifecycle — see Enterprise Evolution data
/// dictionary, section 3.2.
/// </summary>
public sealed class TransformationLifecycleStageType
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

/// <summary>Seeded <see cref="TransformationLifecycleStageType"/> codes (section 3.2).</summary>
public static class TransformationLifecycleStageTypeCode
{
    public const string Initiate = "INITIATE";
    public const string Design = "DESIGN";
    public const string Develop = "DEVELOP";
    public const string Deploy = "DEPLOY";
    public const string GoLive = "GO_LIVE";
    public const string Stabilize = "STABILIZE";
    public const string BenefitRealized = "BENEFIT_REALIZED";
}
