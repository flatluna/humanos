using HumanOS.Models.OrgStructure;

namespace HumanOS.EnterpriseEvolution.Technology.Models;

/// <summary>Many-to-many: Departments that use a specific <see cref="TechnologyApplicationModule"/>.</summary>
public sealed class TechnologyApplicationModuleDepartment
{
    public Guid TechnologyApplicationModuleId { get; set; }

    public Guid DepartmentId { get; set; }

    public TechnologyApplicationModule TechnologyApplicationModule { get; set; } = null!;

    public Department Department { get; set; } = null!;
}
