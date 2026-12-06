using HumanOS.Models.OrgStructure;

namespace HumanOS.EnterpriseEvolution.Technology.Models;

/// <summary>Many-to-many: Departments that use a <see cref="TechnologyApplication"/>.</summary>
public sealed class TechnologyApplicationDepartment
{
    public Guid TechnologyApplicationId { get; set; }

    public Guid DepartmentId { get; set; }

    public TechnologyApplication TechnologyApplication { get; set; } = null!;

    public Department Department { get; set; } = null!;
}
