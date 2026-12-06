using HumanOS.EnterpriseEvolution.Organization.Models;
using HumanOS.EnterpriseEvolution.Transformation.Models;
using HumanOS.Models.OrgStructure;
using HumanOS.Models.People;

namespace HumanOS.EnterpriseEvolution.Communication.Models;

public sealed class RoleCommunicationAssignment
{
    public Guid CommunicationAssignmentId { get; set; }
    public Guid TenantId { get; set; }
    public Guid InitiativeId { get; set; }
    public Guid PersonId { get; set; }
    public Guid RoleId { get; set; }
    public Guid RoleCardId { get; set; }
    public int RoleCardVersion { get; set; }
    public Guid? ManagerId { get; set; }
    public string Status { get; set; } = RoleCommunicationStatus.ReadyToSend;
    public string DeliveryChannel { get; set; } = RoleCommunicationChannel.InApp;
    public string SnapshotJson { get; set; } = "{}";
    public string? ManagerMessage { get; set; }
    public DateTime PreparedAtUtc { get; set; }
    public Guid PreparedByPersonId { get; set; }
    public DateTime? SentAtUtc { get; set; }
    public Guid? SentByPersonId { get; set; }
    public DateTime? OpenedAtUtc { get; set; }
    public DateTime? AcknowledgedAtUtc { get; set; }
    public int? AcknowledgedRoleCardVersion { get; set; }
    public int CommunicationVersion { get; set; } = 1;
    public DateTime? SupersededAtUtc { get; set; }
    public DateTime? CancelledAtUtc { get; set; }
    public Guid? CancelledByPersonId { get; set; }
    public string? CancellationReason { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }

    public TransformationInitiative Initiative { get; set; } = null!;
    public Person Person { get; set; } = null!;
    public JobRole Role { get; set; } = null!;
    public RoleCard RoleCard { get; set; } = null!;
    public Person? Manager { get; set; }
    public Person PreparedByPerson { get; set; } = null!;
    public Person? SentByPerson { get; set; }
    public Person? CancelledByPerson { get; set; }
    public ICollection<RoleCommunicationEvent> Events { get; set; } = [];
    public ICollection<CommunicationClarificationRequest> ClarificationRequests { get; set; } = [];
}

public static class RoleCommunicationStatus
{
    public const string NotPrepared = "NotPrepared";
    public const string ReadyToSend = "ReadyToSend";
    public const string Sent = "Sent";
    public const string Opened = "Opened";
    public const string Acknowledged = "Acknowledged";
    public const string ManagerFollowUpRequired = "ManagerFollowUpRequired";
    public const string FailedDelivery = "FailedDelivery";
    public const string Superseded = "Superseded";
    public const string Cancelled = "Cancelled";
}

public static class RoleCommunicationChannel
{
    public const string InApp = "InApp";
}
