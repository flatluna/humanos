using HumanOS.Models.People;

namespace HumanOS.EnterpriseEvolution.Communication.Models;

public sealed class CommunicationClarificationRequest
{
    public Guid RequestId { get; set; }
    public Guid CommunicationAssignmentId { get; set; }
    public Guid PersonId { get; set; }
    public Guid? ManagerId { get; set; }
    public string? OptionalQuestion { get; set; }
    public string Status { get; set; } = CommunicationClarificationStatus.Open;
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? CompletedAtUtc { get; set; }
    public Guid? CompletedByPersonId { get; set; }

    public RoleCommunicationAssignment Assignment { get; set; } = null!;
    public Person Person { get; set; } = null!;
    public Person? Manager { get; set; }
    public Person? CompletedByPerson { get; set; }
}

public static class CommunicationClarificationStatus
{
    public const string Open = "Open";
    public const string Completed = "Completed";
}
