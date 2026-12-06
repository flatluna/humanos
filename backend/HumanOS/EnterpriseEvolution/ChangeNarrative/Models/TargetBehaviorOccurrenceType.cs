namespace HumanOS.EnterpriseEvolution.ChangeNarrative.Models;

/// <summary>
/// Which side(s) of the Role Card a <see cref="TargetBehavior"/> appears on
/// ("Today -&gt; Tomorrow, and what is left behind" — Behavior Adoption Platform
/// capability model, documented in
/// docs/enterprise-evolution-capability-assessment-tutor-protocol.md).
/// </summary>
public static class TargetBehaviorOccurrenceType
{
    /// <summary>Behavior the person performs now. If not also <see cref="Both"/>,
    /// use <see cref="TargetBehavior.IsLeftBehind"/> to record whether it survives
    /// the change.</summary>
    public const string Today = "Today";

    /// <summary>Behavior the new way of working requires. Not performed today.</summary>
    public const string Tomorrow = "Tomorrow";

    /// <summary>Retained: performed today and still required tomorrow.</summary>
    public const string Both = "Both";
}
