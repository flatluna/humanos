namespace HumanOS.EnterpriseEvolution.Technology.Models;

/// <summary>
/// Business criticality of a <see cref="TechnologyApplication"/> or
/// <see cref="TechnologyApplicationModule"/> — drives how an impact analysis is prioritized
/// when a change/transformation initiative touches this system.
/// </summary>
public static class TechnologyCriticality
{
    public const string Low = "Low";
    public const string Medium = "Medium";
    public const string High = "High";
    public const string Critical = "Critical";
}
