namespace HumanOS.EnterpriseEvolution.Motivation.Models;

public sealed class RoleMotivationResponse
{
    public Guid ResponseId { get; set; }
    public Guid TenantId { get; set; }
    public Guid QuestionnaireId { get; set; }
    public Guid CommunicationAssignmentId { get; set; }
    public Guid PersonId { get; set; }
    public string Status { get; set; } = RoleMotivationResponseStatus.InProgress;
    public bool OptedIn { get; set; }
    public string AnswersJson { get; set; } = "[]";
    public string? ResultJson { get; set; }
    public DateTime StartedAtUtc { get; set; }
    public DateTime? CompletedAtUtc { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}

public static class RoleMotivationResponseStatus
{
    public const string InProgress = "InProgress";
    public const string ClarityRequired = "ClarityRequired";
    public const string Completed = "Completed";
}
