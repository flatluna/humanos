using HumanOS.Models.Processes;

namespace HumanOS.EnterpriseEvolution.Technology.Models;

/// <summary>Many-to-many: Business processes/policies that depend on a <see cref="TechnologyApplication"/>.</summary>
public sealed class TechnologyApplicationProcess
{
    public Guid TechnologyApplicationId { get; set; }

    public Guid ProcessDocumentId { get; set; }

    public TechnologyApplication TechnologyApplication { get; set; } = null!;

    public ProcessDocumentRecord ProcessDocument { get; set; } = null!;
}
