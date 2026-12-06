using HumanOS.Models.Capabilities.Studio;
using HumanOS.Models.People;

namespace HumanOS.EnterpriseEvolution.Capabilities.Models;

public sealed class CapabilityEngram
{
    public Guid CapabilityEngramId { get; set; }
    public Guid InitiativeCapabilityId { get; set; }
    public Guid StructuredLearningDocumentSectionId { get; set; }
    public string RelationshipPurpose { get; set; } = null!;
    public DateTime CreatedAtUtc { get; set; }
    public Guid CreatedByPersonId { get; set; }

    public InitiativeCapability Capability { get; set; } = null!;
    public StructuredLearningDocumentSection Engram { get; set; } = null!;
    public Person CreatedByPerson { get; set; } = null!;
}
