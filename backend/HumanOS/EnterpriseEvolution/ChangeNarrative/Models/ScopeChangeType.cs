namespace HumanOS.EnterpriseEvolution.ChangeNarrative.Models;

/// <summary>
/// Reference table (schema "ref") for <see cref="ChangeScope.ChangeTypeId"/>.
/// What kind of change is happening to the referenced scope element.
/// </summary>
public sealed class ScopeChangeType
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

/// <summary>Seeded <see cref="ScopeChangeType"/> codes.</summary>
public static class ScopeChangeTypeCode
{
    public const string Introduce = "INTRODUCE";
    public const string Modify = "MODIFY";
    public const string Replace = "REPLACE";
    public const string Integrate = "INTEGRATE";
    public const string Retire = "RETIRE";
    public const string NotDetermined = "NOT_DETERMINED";
}
