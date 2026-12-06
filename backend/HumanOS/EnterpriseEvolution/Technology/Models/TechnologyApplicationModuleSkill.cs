using HumanOS.Models.OrgStructure;

namespace HumanOS.EnterpriseEvolution.Technology.Models;

/// <summary>Many-to-many: Skills/capabilities required to operate a specific
/// <see cref="TechnologyApplicationModule"/>.</summary>
public sealed class TechnologyApplicationModuleSkill
{
    public Guid TechnologyApplicationModuleId { get; set; }

    public Guid SkillId { get; set; }

    public TechnologyApplicationModule TechnologyApplicationModule { get; set; } = null!;

    public Skill Skill { get; set; } = null!;
}
