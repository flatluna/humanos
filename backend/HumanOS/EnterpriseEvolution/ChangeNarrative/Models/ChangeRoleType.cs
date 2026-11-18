namespace HumanOS.EnterpriseEvolution.ChangeNarrative.Models;

/// <summary>
/// Reference table (schema "ref") for the BPMN swimlane role a contributor was
/// acting in when authoring a <see cref="ChangeScope"/> or <see cref="TargetBehavior"/>
/// row, or capturing an <see cref="HumanOS.EnterpriseEvolution.Evidence.Models.EvidenceItem"/>.
/// Distinguishes "who did this" (generic CreatedByPersonId audit column) from
/// "what role were they acting in" (this column) per the Nine-Layer Change
/// Framework swimlanes. Employee is intentionally not seeded: Domains 5-9
/// (Work With Each Person) are out of scope for now.
/// </summary>
public sealed class ChangeRoleType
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

    public ICollection<TargetBehavior> TargetBehaviors { get; set; } = [];

    public ICollection<HumanOS.EnterpriseEvolution.Evidence.Models.EvidenceItem> EvidenceItems { get; set; } = [];
}

/// <summary>Seeded <see cref="ChangeRoleType"/> codes, aligned to the BPMN swimlanes.</summary>
public static class ChangeRoleTypeCode
{
    public const string ExecutiveSponsor = "EXECUTIVE_SPONSOR";
    public const string TransformationLead = "TRANSFORMATION_LEAD";
    public const string ProcessOwnerSme = "PROCESS_OWNER_SME";
    public const string Manager = "MANAGER";
}
