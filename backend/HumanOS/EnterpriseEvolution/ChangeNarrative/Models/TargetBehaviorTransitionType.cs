namespace HumanOS.EnterpriseEvolution.ChangeNarrative.Models;

/// <summary>
/// How a Tomorrow (or Both) behavior relates to what the person already does,
/// used by the Capability Tutor to bound the baseline ability score before
/// anyone has performed the new behavior (see "The baseline problem" §4,
/// docs/enterprise-evolution-capability-assessment-tutor-protocol.md).
/// Only meaningful when <see cref="TargetBehavior.Occurrence"/> is
/// <see cref="TargetBehaviorOccurrenceType.Tomorrow"/> or
/// <see cref="TargetBehaviorOccurrenceType.Both"/>.
/// </summary>
public static class TargetBehaviorTransitionType
{
    /// <summary>The person performs a version of this today. Adjacent ability is
    /// relevant evidence, capped below the required threshold until performed
    /// directly.</summary>
    public const string Evolve = "Evolve";

    /// <summary>The person performs it, but in a different context. Transferable,
    /// with the context shift as the risk; same evidence cap as Evolve.</summary>
    public const string Redeploy = "Redeploy";

    /// <summary>Nothing adjacent. Baseline ability starts at 1 — the whole journey
    /// is ahead of them.</summary>
    public const string Emerge = "Emerge";
}
