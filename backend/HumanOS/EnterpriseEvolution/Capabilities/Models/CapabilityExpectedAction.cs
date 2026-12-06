using HumanOS.EnterpriseEvolution.ChangeNarrative.Models;
using HumanOS.Models.People;

namespace HumanOS.EnterpriseEvolution.Capabilities.Models;

public sealed class CapabilityExpectedAction
{
    public Guid CapabilityExpectedActionId { get; set; }
    public Guid InitiativeCapabilityId { get; set; }
    public Guid TargetBehaviorId { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public Guid CreatedByPersonId { get; set; }

    public InitiativeCapability Capability { get; set; } = null!;
    public TargetBehavior ExpectedAction { get; set; } = null!;
    public Person CreatedByPerson { get; set; } = null!;
}
