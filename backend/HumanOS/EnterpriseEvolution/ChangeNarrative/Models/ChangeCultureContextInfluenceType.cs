namespace HumanOS.EnterpriseEvolution.ChangeNarrative.Models;

/// <summary>
/// How an organizational <see cref="Culture.Models.CulturePrinciple"/> is expected to
/// influence adoption of a specific change initiative.
/// </summary>
public static class ChangeCultureContextInfluenceType
{
    /// <summary>The principle, as currently lived, helps adoption of the change.</summary>
    public const string Enabler = "Enabler";

    /// <summary>The principle, as currently lived, works against adoption of the change.</summary>
    public const string Friction = "Friction";

    /// <summary>The principle both helps and hinders adoption depending on context.</summary>
    public const string Both = "Both";
}
