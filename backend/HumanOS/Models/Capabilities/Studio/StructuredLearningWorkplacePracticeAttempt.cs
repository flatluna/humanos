namespace HumanOS.Models.Capabilities.Studio;

/// <summary>
/// One submitted evidence attempt against a fixed <see cref="StructuredLearningWorkplacePractice"/>.
/// Never overwritten — each submission adds a new row with an incrementing
/// <see cref="AttemptNumber"/>, so a person's full practice history is preserved (2026-11-23).
/// </summary>
public sealed class StructuredLearningWorkplacePracticeAttempt
{
    public Guid StructuredLearningWorkplacePracticeAttemptId { get; set; } = Guid.NewGuid();

    public Guid StructuredLearningWorkplacePracticeId { get; set; }

    public int AttemptNumber { get; set; }

    public StructuredLearningWorkplacePracticeModality EvidenceModality { get; set; } = StructuredLearningWorkplacePracticeModality.Text;

    public string SubmittedEvidenceText { get; set; } = string.Empty;

    /// <summary>Serialized <c>List&lt;StructuredLearningWorkplacePracticeCriterionResult&gt;</c> —
    /// one result per criterion from <see cref="StructuredLearningWorkplacePractice.CriteriaJson"/>.
    /// The Feedback Agent never introduces a CriterionId not present in that fixed list.</summary>
    public string CriteriaResultsJson { get; set; } = string.Empty;

    public string OverallFeedback { get; set; } = string.Empty;

    /// <summary>Serialized <c>List&lt;string&gt;</c>.</summary>
    public string StrengthsJson { get; set; } = string.Empty;

    /// <summary>Serialized <c>List&lt;string&gt;</c>.</summary>
    public string ImprovementAreasJson { get; set; } = string.Empty;

    public string SuggestedNextAttempt { get; set; } = string.Empty;

    /// <summary>This is PRACTICE feedback, never a formal pass/fail decision — never set from this
    /// alone to grant mastery, alter a Capability's status, or affect an employment decision.</summary>
    public bool RequiresHumanReview { get; set; }

    public string? HumanReviewReason { get; set; }

    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;

    public DateTime SubmittedAt { get; set; } = DateTime.UtcNow;

    public StructuredLearningWorkplacePractice Practice { get; set; } = null!;
}
