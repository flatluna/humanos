using HumanOS.Models.OrgStructure;

namespace HumanOS.EnterpriseEvolution.Technology.Models;

/// <summary>Many-to-many: Job Roles that operate a <see cref="TechnologyApplication"/>.</summary>
public sealed class TechnologyApplicationJobRole
{
    public Guid TechnologyApplicationId { get; set; }

    public Guid JobRoleId { get; set; }

    public TechnologyApplication TechnologyApplication { get; set; } = null!;

    public JobRole JobRole { get; set; } = null!;
}
