using HumanOS.EnterpriseEvolution.Transformation.Models;
using HumanOS.Models.People;

namespace HumanOS.EnterpriseEvolution.Capabilities.Models;

public sealed class InitiativeCapability
{
    public Guid InitiativeCapabilityId { get; set; }
    public Guid TenantId { get; set; }
    public Guid InitiativeId { get; set; }
    public string Name { get; set; } = null!;
    public string Description { get; set; } = null!;
    public string Status { get; set; } = CapabilityStatus.Draft;
    public DateTime CreatedAtUtc { get; set; }
    public Guid CreatedByPersonId { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
    public Guid UpdatedByPersonId { get; set; }
    public DateTime? ArchivedAtUtc { get; set; }
    public Guid? ArchivedByPersonId { get; set; }
    public Guid CorrelationId { get; set; }
    public byte[] RowVersion { get; set; } = null!;

    public TransformationInitiative Initiative { get; set; } = null!;
    public Person CreatedByPerson { get; set; } = null!;
    public Person UpdatedByPerson { get; set; } = null!;
    public Person? ArchivedByPerson { get; set; }
    public ICollection<CapabilityExpectedAction> ExpectedActions { get; set; } = [];
    public ICollection<CapabilityEngram> Engrams { get; set; } = [];
}
