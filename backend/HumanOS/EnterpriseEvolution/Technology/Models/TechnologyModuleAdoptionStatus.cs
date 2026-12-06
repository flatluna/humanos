namespace HumanOS.EnterpriseEvolution.Technology.Models;

/// <summary>
/// Adoption state of a <see cref="TechnologyApplicationModule"/> — lets HR/IT spot a licensed
/// module that nobody actually uses (an adoption gap) versus one that is actively used.
/// </summary>
public static class TechnologyModuleAdoptionStatus
{
    /// <summary>Licensed/available but not confirmed as actively used by any department.</summary>
    public const string LicensedNotUsed = "LicensedNotUsed";

    /// <summary>Licensed and actively used day-to-day.</summary>
    public const string InUse = "InUse";

    /// <summary>Contracted/budgeted but not yet rolled out.</summary>
    public const string Planned = "Planned";
}
