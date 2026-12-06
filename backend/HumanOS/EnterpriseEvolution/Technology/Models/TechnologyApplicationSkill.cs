using HumanOS.Models.OrgStructure;

namespace HumanOS.EnterpriseEvolution.Technology.Models;

/// <summary>Many-to-many: Skills/capabilities required to operate a <see cref="TechnologyApplication"/>.</summary>
public sealed class TechnologyApplicationSkill
{
    public Guid TechnologyApplicationId { get; set; }

    public Guid SkillId { get; set; }

    public TechnologyApplication TechnologyApplication { get; set; } = null!;

    public Skill Skill { get; set; } = null!;
}
