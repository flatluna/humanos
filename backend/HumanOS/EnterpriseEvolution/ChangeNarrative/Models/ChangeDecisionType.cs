namespace HumanOS.EnterpriseEvolution.ChangeNarrative.Models;

/// <summary>
/// Reference table (schema "ref") for <see cref="ChangeDecision.DecisionTypeId"/>.
/// The outcome of a sponsor/reviewer decision on a narrative version.
/// </summary>
public sealed class ChangeDecisionType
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

    public ICollection<ChangeDecision> ChangeDecisions { get; set; } = [];
}

/// <summary>Seeded <see cref="ChangeDecisionType"/> codes.</summary>
public static class ChangeDecisionTypeCode
{
    public const string Approve = "APPROVE";
    public const string ConditionallyApprove = "CONDITIONALLY_APPROVE";
    public const string ReturnForChanges = "RETURN_FOR_CHANGES";
    public const string Reject = "REJECT";
    public const string PlaceOnHold = "PLACE_ON_HOLD";
}
