namespace HumanOS.EnterpriseEvolution.ChangeNarrative.Models;

/// <summary>
/// Review state of a <see cref="ChangeImpact"/> row. Formalizes the Prosci-aligned
/// rule that only reviewed/approved impacts should enrich a Role Card's Tomorrow
/// narrative — before this field existed, every impact row was implicitly treated
/// as already reviewed, which is why <see cref="ChangeImpact.ReviewStatus"/>
/// defaults to <see cref="Accepted"/>.
/// </summary>
public static class ChangeImpactReviewStatus
{
    /// <summary>Authored (often AI-suggested) but not yet reviewed by a human.
    /// Excluded from Role Card Tomorrow narratives until accepted.</summary>
    public const string Proposed = "Proposed";

    /// <summary>Reviewed and confirmed. Enriches the Role Card's Tomorrow narrative.</summary>
    public const string Accepted = "Accepted";

    /// <summary>Reviewed and declined. Never shown on a Role Card.</summary>
    public const string Rejected = "Rejected";
}
