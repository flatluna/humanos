namespace HumanOS.Contracts.EnterpriseEvolution;

public sealed class RoleMotivationContext
{
    public string InitiativeName { get; set; } = string.Empty;
    public string RoleName { get; set; } = string.Empty;
    public string ChangeSummary { get; set; } = string.Empty;
    public string UnchangedSummary { get; set; } = string.Empty;
    public List<string> ExpectedWorkChanges { get; set; } = [];
    public List<string> ApplicableResources { get; set; } = [];
    public string PracticeContext { get; set; } = string.Empty;
    public string SuccessContext { get; set; } = string.Empty;
}

public sealed class RoleMotivationQuestion
{
    public string FactorCode { get; set; } = string.Empty;
    public string Prompt { get; set; } = string.Empty;
    public List<string> Options { get; set; } = [];
    public bool ClarityGate { get; set; }
    public string LowScoreCommentPrompt { get; set; } = string.Empty;
    public string HighScoreCommentPrompt { get; set; } = string.Empty;
    public string ActionOwner { get; set; } = string.Empty;
}

public sealed class RoleMotivationQuestionnaireResponse
{
    public Guid QuestionnaireId { get; set; }
    public Guid InitiativeId { get; set; }
    public Guid RoleCardId { get; set; }
    public string RoleName { get; set; } = string.Empty;
    public int RoleCardVersion { get; set; }
    public int TemplateVersion { get; set; }
    public string Status { get; set; } = string.Empty;
    public string LanguageCode { get; set; } = string.Empty;
    public RoleMotivationContext Context { get; set; } = new();
    public List<RoleMotivationQuestion> Questions { get; set; } = [];
    public DateTime GeneratedAtUtc { get; set; }
    public DateTime? ApprovedAtUtc { get; set; }
    public string? ApprovedByName { get; set; }
    public string? ApprovalNotes { get; set; }
}

public sealed class ApproveRoleMotivationRequest
{
    public string? Notes { get; set; }
}

public sealed class UpdateRoleMotivationQuestionnaireRequest
{
    public List<RoleMotivationQuestion> Questions { get; set; } = [];
}

public sealed class RoleMotivationAnswer
{
    public string FactorCode { get; set; } = string.Empty;
    public int Score { get; set; }
    public string? Comment { get; set; }
}

public sealed class StartRoleMotivationRequest
{
    public Guid CommunicationAssignmentId { get; set; }
    public bool OptedIn { get; set; }
}

public sealed class SubmitRoleMotivationRequest
{
    public List<RoleMotivationAnswer> Answers { get; set; } = [];
}

public sealed class RoleMotivationAction
{
    public string FactorCode { get; set; } = string.Empty;
    public string OwnerType { get; set; } = string.Empty;
    public string Summary { get; set; } = string.Empty;
}

public sealed class RoleMotivationResult
{
    public int? ClarityScore { get; set; }
    public int? MeaningfulnessScore { get; set; }
    public int? WillingnessScore { get; set; }
    public int? MotivationScore { get; set; }
    public Dictionary<string, int> FactorScores { get; set; } = [];
    public List<RoleMotivationAction> Actions { get; set; } = [];
    public List<string> DeferredFactors { get; set; } = ["E5", "E6"];
}

public sealed class RoleMotivationParticipationResponse
{
    public Guid ResponseId { get; set; }
    public Guid QuestionnaireId { get; set; }
    public Guid CommunicationAssignmentId { get; set; }
    public string Status { get; set; } = string.Empty;
    public string RoleName { get; set; } = string.Empty;
    public RoleMotivationContext Context { get; set; } = new();
    public List<RoleMotivationQuestion> VisibleQuestions { get; set; } = [];
    public List<RoleMotivationAnswer> Answers { get; set; } = [];
    public RoleMotivationResult? Result { get; set; }
    public DateTime StartedAtUtc { get; set; }
    public DateTime? CompletedAtUtc { get; set; }
}

public sealed class RoleMotivationResponseSummary
{
    public Guid ResponseId { get; set; }
    public Guid QuestionnaireId { get; set; }
    public Guid CommunicationAssignmentId { get; set; }
    public Guid PersonId { get; set; }
    public string PersonName { get; set; } = string.Empty;
    public string RoleName { get; set; } = string.Empty;
    public Guid? ManagerId { get; set; }
    public string? ManagerName { get; set; }
    public string Status { get; set; } = string.Empty;
    public List<RoleMotivationQuestion> Questions { get; set; } = [];
    public List<RoleMotivationAnswer> Answers { get; set; } = [];
    public RoleMotivationResult? Result { get; set; }
    public DateTime StartedAtUtc { get; set; }
    public DateTime? CompletedAtUtc { get; set; }
}
