using HumanOS.Models.People;

namespace HumanOS.EnterpriseEvolution.Technology.Models;

/// <summary>
/// A module/component within a <see cref="TechnologyApplication"/> (e.g. SAP's "FI" or "HCM"
/// module). Carries its own ownership, criticality, status, and adoption so impact analysis can
/// be scoped precisely instead of to the whole application.
/// </summary>
public sealed class TechnologyApplicationModule
{
    public Guid TechnologyApplicationModuleId { get; set; }

    public Guid TechnologyApplicationId { get; set; }

    public TechnologyApplication TechnologyApplication { get; set; } = null!;

    public string Name { get; set; } = null!;

    public string? Description { get; set; }

    /// <summary>Optional — when null, the module is considered to follow
    /// <see cref="TechnologyApplication.OwnerPersonId"/>.</summary>
    public Guid? OwnerPersonId { get; set; }

    public Person? OwnerPerson { get; set; }

    /// <summary>Suggested values in <see cref="TechnologyCriticality"/>.</summary>
    public string Criticality { get; set; } = TechnologyCriticality.Medium;

    /// <summary>Suggested values in <see cref="TechnologyStatus"/>.</summary>
    public string Status { get; set; } = TechnologyStatus.Active;

    /// <summary>Suggested values in <see cref="TechnologyModuleAdoptionStatus"/> — lets HR/IT
    /// spot licensed-but-unused modules (adoption gaps).</summary>
    public string AdoptionStatus { get; set; } = TechnologyModuleAdoptionStatus.InUse;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Guid? CreatedByPersonId { get; set; }

    public Person? CreatedByPerson { get; set; }

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    /*
     * Navigation properties
     */

    /// <summary>Departments that use this specific module (can differ from the app-level scope).</summary>
    public List<TechnologyApplicationModuleDepartment> ScopedDepartments { get; set; } = [];

    /// <summary>Job Roles that operate this specific module.</summary>
    public List<TechnologyApplicationModuleJobRole> ScopedJobRoles { get; set; } = [];

    /// <summary>Business processes/policies that depend on this specific module.</summary>
    public List<TechnologyApplicationModuleProcess> ScopedProcesses { get; set; } = [];

    /// <summary>Capability/skills required to operate this specific module.</summary>
    public List<TechnologyApplicationModuleSkill> RequiredSkills { get; set; } = [];
}
