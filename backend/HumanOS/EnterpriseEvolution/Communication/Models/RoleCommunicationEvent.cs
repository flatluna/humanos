using HumanOS.Models.People;

namespace HumanOS.EnterpriseEvolution.Communication.Models;

public sealed class RoleCommunicationEvent
{
    public Guid EventId { get; set; }
    public Guid CommunicationAssignmentId { get; set; }
    public string EventType { get; set; } = null!;
    public DateTime EventAtUtc { get; set; }
    public Guid? ActorId { get; set; }
    public string? Metadata { get; set; }

    public RoleCommunicationAssignment Assignment { get; set; } = null!;
    public Person? Actor { get; set; }
}

public static class RoleCommunicationEventType
{
    public const string Prepared = "Prepared";
    public const string Sent = "Sent";
    public const string Opened = "Opened";
    public const string Acknowledged = "Acknowledged";
    public const string ClarificationRequested = "ClarificationRequested";
    public const string ClarificationCompleted = "ClarificationCompleted";
    public const string Superseded = "Superseded";
    public const string Cancelled = "Cancelled";
    public const string Failed = "Failed";
}
