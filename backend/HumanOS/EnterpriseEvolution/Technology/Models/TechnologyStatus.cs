namespace HumanOS.EnterpriseEvolution.Technology.Models;

/// <summary>
/// Lifecycle state of a <see cref="TechnologyApplication"/> or
/// <see cref="TechnologyApplicationModule"/>.
/// </summary>
public static class TechnologyStatus
{
    public const string Active = "Active";
    public const string Deprecated = "Deprecated";
    public const string PlannedReplacement = "PlannedReplacement";
    public const string UnderEvaluation = "UnderEvaluation";
}
