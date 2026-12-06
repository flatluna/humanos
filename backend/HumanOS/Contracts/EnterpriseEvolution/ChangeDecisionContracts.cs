namespace HumanOS.Contracts.EnterpriseEvolution;

public sealed class ReviewDecisionSummary
{
    public Guid InitiativeId { get; set; }
    public Guid? NarrativeVersionId { get; set; }
    public int NarrativeVersionNumber { get; set; }
    public string InitiativeName { get; set; } = null!;
    public string ReadinessCode { get; set; } = null!;
    public string ReadinessExplanation { get; set; } = null!;
    public ReviewStepSummary Change { get; set; } = new();
    public ReviewStepSummary Narrative { get; set; } = new();
    public ReviewStepSummary ScopeAndBehavior { get; set; } = new();
    public ReviewStepSummary SuccessMetrics { get; set; } = new();
    public ReviewStepSummary MeasurementPlan { get; set; } = new();
    public ReviewReadinessCounts Metrics { get; set; } = new();
    public List<ReviewDecisionGap> Gaps { get; set; } = [];
    public List<ReviewDecisionReviewer> AuthorizedReviewers { get; set; } = [];
    public List<ChangeDecisionResponse> Decisions { get; set; } = [];
    public ChangeDecisionResponse? Draft { get; set; }
    public bool ApprovedVersionChanged { get; set; }
}

public sealed class ReviewStepSummary
{
    public string StatusCode { get; set; } = "MISSING";
    public List<string> Details { get; set; } = [];
}

public sealed class ReviewReadinessCounts
{
    public int Total { get; set; }
    public int Business { get; set; }
    public int Adoption { get; set; }
    public int Guardrail { get; set; }
    public int Ready { get; set; }
    public int NeedsValidation { get; set; }
    public int NeedsSetup { get; set; }
    public int MissingPlans { get; set; }
}

public sealed class ReviewDecisionGap
{
    public string Severity { get; set; } = null!;
    public string Title { get; set; } = null!;
    public string Explanation { get; set; } = null!;
    public string SourceStepCode { get; set; } = null!;
    public string SuggestedResolution { get; set; } = null!;
    public string? VerificationSource { get; set; }
    public string? CollectionMethod { get; set; }
}

public sealed class ReviewDecisionReviewer
{
    public Guid PersonId { get; set; }
    public string DisplayName { get; set; } = null!;
    public string Role { get; set; } = null!;
}

public sealed class ChangeDecisionItemRequest
{
    public string Description { get; set; } = null!;
    public string? SourceStepCode { get; set; }
    public Guid? AssignedOwnerPersonId { get; set; }
    public DateTime? DueAtUtc { get; set; }
    public string? ResolutionRequirementCode { get; set; }
}

public sealed class SaveChangeDecisionRequest
{
    public string? DecisionTypeCode { get; set; }
    public Guid? DecisionOwnerPersonId { get; set; }
    public string? Notes { get; set; }
    public bool? ResubmissionAllowed { get; set; }
    public List<ChangeDecisionItemRequest> Items { get; set; } = [];
    public bool IsDraft { get; set; }
}

public sealed class ChangeDecisionItemResponse
{
    public Guid ChangeDecisionItemId { get; set; }
    public string ItemTypeCode { get; set; } = null!;
    public string Description { get; set; } = null!;
    public string? SourceStepCode { get; set; }
    public Guid? AssignedOwnerPersonId { get; set; }
    public string? AssignedOwnerDisplayName { get; set; }
    public DateTime? DueAtUtc { get; set; }
    public string? ResolutionRequirementCode { get; set; }
    public string StatusCode { get; set; } = null!;
}

public sealed class ChangeDecisionResponse
{
    public Guid ChangeDecisionId { get; set; }
    public Guid NarrativeVersionId { get; set; }
    public int NarrativeVersionNumber { get; set; }
    public string DecisionTypeCode { get; set; } = null!;
    public string DecisionTypeName { get; set; } = null!;
    public string? ReadinessStatusAtDecisionCode { get; set; }
    public Guid? DecisionOwnerPersonId { get; set; }
    public string DecisionOwnerDisplayName { get; set; } = null!;
    public DateTime DecisionAtUtc { get; set; }
    public string DecisionReason { get; set; } = null!;
    public bool? ResubmissionAllowed { get; set; }
    public bool IsDraft { get; set; }
    public List<ChangeDecisionItemResponse> Items { get; set; } = [];
}
