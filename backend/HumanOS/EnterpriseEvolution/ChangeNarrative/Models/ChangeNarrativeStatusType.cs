namespace HumanOS.EnterpriseEvolution.ChangeNarrative.Models;

/// <summary>
/// Reference table (schema "ref") for <see cref="ChangeNarrativeVersion.StatusTypeId"/>.
/// Lifecycle of a single narrative version: DRAFT -&gt; IN_REVIEW -&gt;
/// CONDITIONALLY_APPROVED/APPROVED, with REJECTED (sent back to DRAFT) and
/// SUPERSEDED (replaced by a later approved version) as terminal-for-that-
/// version outcomes. Per Module 1 design doc revised section 5.2: "DRAFT,
/// IN_REVIEW, CONDITIONALLY_APPROVED, APPROVED, SUPERSEDED, REJECTED".
/// </summary>
public sealed class ChangeNarrativeStatusType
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

    public ICollection<ChangeNarrativeVersion> Versions { get; set; } = [];
}

/// <summary>Seeded <see cref="ChangeNarrativeStatusType"/> codes.</summary>
public static class ChangeNarrativeStatusTypeCode
{
    public const string Draft = "DRAFT";
    public const string InReview = "IN_REVIEW";
    public const string ConditionallyApproved = "CONDITIONALLY_APPROVED";
    public const string Approved = "APPROVED";
    public const string Rejected = "REJECTED";
    public const string Superseded = "SUPERSEDED";
}
