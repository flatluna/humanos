using HumanOS.Models.OrgStructure;

namespace HumanOS.EnterpriseEvolution.Technology.Models;

/// <summary>Many-to-many: Job Roles that operate a specific <see cref="TechnologyApplicationModule"/>.</summary>
public sealed class TechnologyApplicationModuleJobRole
{
    public Guid TechnologyApplicationModuleId { get; set; }

    public Guid JobRoleId { get; set; }

    public TechnologyApplicationModule TechnologyApplicationModule { get; set; } = null!;

    public JobRole JobRole { get; set; } = null!;
}
