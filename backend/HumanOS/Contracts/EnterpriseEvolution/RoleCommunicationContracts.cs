namespace HumanOS.Contracts.EnterpriseEvolution;

public sealed class RoleCommunicationSnapshot
{
    public string Title { get; set; } = string.Empty;
    public string InitiativeName { get; set; } = string.Empty;
    public string InitiativeNumber { get; set; } = string.Empty;
    public string RoleName { get; set; } = string.Empty;
    public string? SourceType { get; set; }
    public string? SourceName { get; set; }
    public Guid? SourceId { get; set; }
    public string? MilestoneName { get; set; }
    public Guid? StudioDocumentId { get; set; }
    public string? CourseVersion { get; set; }
    public string? CourseLastUpdatedBy { get; set; }
    public DateTime? CourseLastUpdatedAtUtc { get; set; }
    public string? CapabilityChangeTitle { get; set; }
    public string? ScopeSummary { get; set; }
    public string WhatIsChanging { get; set; } = string.Empty;
    public string? WhatIsNotChanging { get; set; }
    public int NewEngramCount { get; set; }
    public int ModifiedEngramCount { get; set; }
    public int LessonsImpacted { get; set; }
    public List<string> NewEngramTitles { get; set; } = [];
    public List<string> ModifiedEngramTitles { get; set; } = [];
    public string? PublishedCourseUrl { get; set; }
    public string? ManagerName { get; set; }
    public string? EffectiveTiming { get; set; }
}

public sealed class RoleCommunicationAssignmentResponse
{
    public Guid CommunicationAssignmentId { get; set; }
    public Guid InitiativeId { get; set; }
    public Guid PersonId { get; set; }
    public string PersonName { get; set; } = string.Empty;
    public Guid RoleId { get; set; }
    public string RoleName { get; set; } = string.Empty;
    public Guid RoleCardId { get; set; }
    public int RoleCardVersion { get; set; }
    public Guid? ManagerId { get; set; }
    public string? ManagerName { get; set; }
    public string Status { get; set; } = string.Empty;
    public string DeliveryChannel { get; set; } = string.Empty;
    public DateTime PreparedAtUtc { get; set; }
    public DateTime? SentAtUtc { get; set; }
    public DateTime? OpenedAtUtc { get; set; }
    public DateTime? AcknowledgedAtUtc { get; set; }
    public int CommunicationVersion { get; set; }
    public bool MotivationEligible { get; set; }
    public Guid? MotivationQuestionnaireId { get; set; }
    public string? LanguageCode { get; set; }
    public RoleCommunicationSnapshot Content { get; set; } = new();
    public string? ManagerMessage { get; set; }
    public CommunicationClarificationResponse? OpenClarification { get; set; }
    public List<RoleCommunicationEventResponse> Events { get; set; } = [];
}

public sealed class RoleCommunicationEventResponse
{
    public Guid EventId { get; set; }
    public string EventType { get; set; } = string.Empty;
    public DateTime EventAtUtc { get; set; }
    public string? ActorName { get; set; }
    public string? Metadata { get; set; }
}

public sealed class CommunicationClarificationResponse
{
    public Guid RequestId { get; set; }
    public Guid CommunicationAssignmentId { get; set; }
    public Guid PersonId { get; set; }
    public string PersonName { get; set; } = string.Empty;
    public Guid? ManagerId { get; set; }
    public string? ManagerName { get; set; }
    public string? OptionalQuestion { get; set; }
    public string Status { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? CompletedAtUtc { get; set; }
}

public sealed class RoleCommunicationWorkspaceResponse
{
    public Guid InitiativeId { get; set; }
    public string InitiativeName { get; set; } = string.Empty;
    public string InitiativeNumber { get; set; } = string.Empty;
    public string InitiativeStatus { get; set; } = string.Empty;
    public int TotalAffectedPeople { get; set; }
    public int NotPrepared { get; set; }
    public int ReadyToSend { get; set; }
    public int Sent { get; set; }
    public int Opened { get; set; }
    public int Acknowledged { get; set; }
    public int ManagerFollowUpRequired { get; set; }
    public int FailedDelivery { get; set; }
    public List<RoleCommunicationAssignmentResponse> Assignments { get; set; } = [];
}

public sealed class PrepareRoleCommunicationsResponse
{
    public int CreatedCount { get; set; }
    public int SupersededCount { get; set; }
    public RoleCommunicationWorkspaceResponse Workspace { get; set; } = new();
}

public sealed class AcknowledgeRoleCommunicationRequest
{
    public string? DeviceOrSessionInfo { get; set; }
}

public sealed class ClarifyRoleCommunicationRequest
{
    public string? OptionalQuestion { get; set; }
}

public sealed class CancelRoleCommunicationRequest
{
    public string Reason { get; set; } = string.Empty;
}

public sealed class UpdateRoleCommunicationMessageRequest
{
    public string ManagerMessage { get; set; } = string.Empty;
}
