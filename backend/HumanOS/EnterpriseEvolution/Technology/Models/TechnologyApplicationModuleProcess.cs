using HumanOS.Models.Processes;

namespace HumanOS.EnterpriseEvolution.Technology.Models;

/// <summary>Many-to-many: Business processes/policies that depend on a specific
/// <see cref="TechnologyApplicationModule"/>.</summary>
public sealed class TechnologyApplicationModuleProcess
{
    public Guid TechnologyApplicationModuleId { get; set; }

    public Guid ProcessDocumentId { get; set; }

    public TechnologyApplicationModule TechnologyApplicationModule { get; set; } = null!;

    public ProcessDocumentRecord ProcessDocument { get; set; } = null!;
}
