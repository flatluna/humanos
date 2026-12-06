namespace HumanOS.Contracts.Studio;

/// <summary>Which practice design the Designer Agent chose for a case (2026-11-24). Decided by the
/// agent itself per Engram — not every Engram lends itself to a workplace deliverable (e.g. an
/// Engram about 1940s computing history has no natural report/spreadsheet artifact), so the agent
/// falls back to a realistic communication scenario instead of forcing one.</summary>
public enum StructuredLearningWorkplacePracticeMode
{
    /// <summary>The learner produces a real workplace deliverable grounded in their own role/
    /// employer (reuses the "In Your Role" Workplace Scenario when one exists).</summary>
    WorkplaceArtifact,

    /// <summary>No natural workplace deliverable fits this Engram's teaching content — the agent
    /// instead designs a realistic communication scenario (explaining/defending/applying the
    /// concept to a specific audience: a CEO, a journalist, a colleague, etc.).</summary>
    CommunicationScenario,

    /// <summary>The learner supplied their own audience/context via "Create your own scenario" —
    /// the agent builds the case directly from that instead of choosing a mode itself.</summary>
    UserDefined
}

public enum StructuredLearningWorkplacePracticeCriterionStatus
{
    Demonstrated,
    PartiallyDemonstrated,
    NotDemonstrated,
    InsufficientEvidence
}

/// <summary>One structured rubric criterion — never free-text. <see cref="SourceReference"/> keeps
/// every criterion traceable back to the Workplace Scenario it was derived from (e.g.
/// "WorkedExamples[0].Artifact"), so the Designer Agent cannot invent ungrounded criteria.
/// <see cref="Weight"/> is intentionally omitted in V1 — no weighting/scoring logic consumes it yet.</summary>
public sealed class StructuredLearningWorkplacePracticeCriterion
{
    public string CriterionId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string WhatToLookFor { get; set; } = string.Empty;
    public bool IsCritical { get; set; }
    public string SourceReference { get; set; } = string.Empty;
}

/// <summary>Input to the Designer Agent — reuses the ALREADY-generated Workplace Scenario
/// (<see cref="StructuredLearningWorkplaceApplicationResponse"/>) instead of re-deriving a new one.</summary>
public sealed class StructuredLearningWorkplacePracticeDesignContext
{
    public Guid CourseId { get; set; }
    public string CourseTitle { get; set; } = string.Empty;
    public Guid SectionId { get; set; }
    public string ChapterTitle { get; set; } = string.Empty;
    public string SubchapterTitle { get; set; } = string.Empty;
    public string Capability { get; set; } = string.Empty;
    public string TeachingContent { get; set; } = string.Empty;
    public string TargetLanguage { get; set; } = "es";

    public string RoleTitle { get; set; } = string.Empty;
    public bool IsStudent { get; set; }

    /// <summary>Fixed for V1 — only Text or Code. Voice/Video are intentionally out of scope.</summary>
    public string EvidenceModality { get; set; } = "Text";

    /// <summary>The already-generated scenario this practice can build on, when one exists — empty
    /// when this learner/section has no "In Your Role" scenario yet (2026-11-24: no longer
    /// force-generated; the Designer Agent decides whether a workplace-artifact or a
    /// communication-scenario practice fits this Engram).</summary>
    public string ScenarioTitle { get; set; } = string.Empty;
    public string ScenarioDescription { get; set; } = string.Empty;
    public List<StructuredLearningWorkedExample> WorkedExamples { get; set; } = [];
    public string SmartObjectiveConnection { get; set; } = string.Empty;

    /// <summary>Free text the learner typed via "Create your own scenario" (audience + context) —
    /// when present, the agent MUST build the practice directly from it instead of choosing a mode
    /// itself (2026-11-24).</summary>
    public string? UserScenarioContext { get; set; }
}

public sealed class StructuredLearningWorkplacePracticeDesignResult
{
    public string PracticeTitle { get; set; } = string.Empty;
    public string Instructions { get; set; } = string.Empty;
    public string ExpectedArtifact { get; set; } = string.Empty;
    public List<StructuredLearningWorkplacePracticeCriterion> Criteria { get; set; } = [];
    public List<string> Constraints { get; set; } = [];
    public string CompletionGuidance { get; set; } = string.Empty;

    /// <summary>The mode the agent chose for this practice case (2026-11-24) — surfaced to the
    /// frontend so the learner understands whether this is their own workplace case or an
    /// AI-generated communication scenario.</summary>
    public StructuredLearningWorkplacePracticeMode PracticeMode { get; set; } = StructuredLearningWorkplacePracticeMode.WorkplaceArtifact;

    /// <summary>The evidence submission format the agent chose for this case (2026-11-24) — one of
    /// "Text", "Code", "Voice", "Audio", "Video". Only honored when the caller passed
    /// EvidenceModality = "Auto" in the design context; otherwise the caller's fixed value wins
    /// and this is ignored (see <see cref="StructuredLearningWorkplacePracticeService"/>).</summary>
    public string EvidenceModality { get; set; } = "Text";

    /// <summary>Set by the LLM ONLY when a visual aid genuinely helps this specific practice case
    /// (e.g. a diagram of a mechanism/machine, a neural network/architecture diagram, a data chart
    /// such as a histogram or pie chart, a labeled screenshot-style walkthrough of a tool/portal) —
    /// never a default, never for cases fully explained by text alone. When false,
    /// <see cref="VisualAidPrompt"/> must be empty.</summary>
    public bool VisualAidNeeded { get; set; }

    /// <summary>The LLM's own detailed image-generation prompt describing exactly what the visual
    /// aid should depict — only populated when <see cref="VisualAidNeeded"/> is true.</summary>
    public string VisualAidPrompt { get; set; } = string.Empty;

    /// <summary>Short caption shown under the generated image.</summary>
    public string VisualAidCaption { get; set; } = string.Empty;
}

/// <summary>Input to the Feedback Agent — the Criteria list is FIXED (copied verbatim from the
/// saved <see cref="StructuredLearningWorkplacePractice.CriteriaJson"/>); the agent must never add,
/// remove or rename a criterion, only evaluate the submitted evidence against each one.</summary>
public sealed class StructuredLearningWorkplacePracticeFeedbackContext
{
    public string PracticeTitle { get; set; } = string.Empty;
    public string Instructions { get; set; } = string.Empty;
    public string ExpectedArtifact { get; set; } = string.Empty;
    public List<StructuredLearningWorkplacePracticeCriterion> Criteria { get; set; } = [];
    public List<string> Constraints { get; set; } = [];
    public string EvidenceModality { get; set; } = "Text";
    public string SubmittedEvidenceText { get; set; } = string.Empty;
    public string TargetLanguage { get; set; } = "es";
}

public sealed class StructuredLearningWorkplacePracticeCriterionResult
{
    public string CriterionId { get; set; } = string.Empty;
    public StructuredLearningWorkplacePracticeCriterionStatus Status { get; set; }

    /// <summary>1-10 numeric score for this specific criterion (2026-11-24) — gives the learner a
    /// quick-glance sense of how close they are, in addition to the Status/Observation text. Not
    /// averaged into any formal grade; purely a learning-feedback aid.</summary>
    public int Score { get; set; } = 1;

    public string Observation { get; set; } = string.Empty;
    public string EvidenceExcerpt { get; set; } = string.Empty;
    public string ImprovementFeedback { get; set; } = string.Empty;
    public string Confidence { get; set; } = "Medium";
}

public sealed class StructuredLearningWorkplacePracticeFeedbackResult
{
    public List<StructuredLearningWorkplacePracticeCriterionResult> CriteriaResults { get; set; } = [];
    public string OverallFeedback { get; set; } = string.Empty;
    public List<string> Strengths { get; set; } = [];
    public List<string> ImprovementAreas { get; set; } = [];
    public string SuggestedNextAttempt { get; set; } = string.Empty;

    /// <summary>true when: a critical criterion was NotDemonstrated/InsufficientEvidence, confidence
    /// is low, grounding was insufficient, the practice affects a formal decision, or evidence could
    /// not be processed correctly. NOT forced true unconditionally.</summary>
    public bool RequiresHumanReview { get; set; }

    public string? HumanReviewReason { get; set; }
}

/// <summary>API request to generate (or fetch, if already generated for this person) a practice.</summary>
public sealed class CreateStructuredLearningWorkplacePracticeRequest
{
    public Guid PersonId { get; set; }
    public string? EvidenceModality { get; set; }
    public string? UserScenarioContext { get; set; }
}

public sealed class StructuredLearningWorkplacePracticeResponse
{
    public Guid PracticeId { get; set; }
    public Guid SectionId { get; set; }
    public Guid PersonId { get; set; }
    public string PracticeTitle { get; set; } = string.Empty;
    public string Instructions { get; set; } = string.Empty;
    public string ExpectedArtifact { get; set; } = string.Empty;
    public string EvidenceModality { get; set; } = "Text";
    public List<StructuredLearningWorkplacePracticeCriterion> Criteria { get; set; } = [];
    public List<string> Constraints { get; set; } = [];
    public string CompletionGuidance { get; set; } = string.Empty;
    public int CriteriaVersion { get; set; }

    /// <summary>Which practice design the agent chose — surfaced to the frontend as a badge so the
    /// learner knows whether this is their own workplace case, an AI-generated communication
    /// scenario, or one they defined themselves (2026-11-24).</summary>
    public StructuredLearningWorkplacePracticeMode PracticeMode { get; set; } = StructuredLearningWorkplacePracticeMode.WorkplaceArtifact;

    /// <summary>Short caption for the generated visual aid image — empty when none was generated
    /// for this practice case.</summary>
    public string VisualAidCaption { get; set; } = string.Empty;

    /// <summary>URL the frontend fetches to display the visual aid image. Empty when no visual
    /// aid was generated for this practice case.</summary>
    public string VisualAidImageUrl { get; set; } = string.Empty;

    public DateTime CreatedDate { get; set; }
}

/// <summary>One past practice case ever generated for a section/student — none are ever deleted,
/// so the student can browse the full reviewable practice history (2026-11-24).</summary>
public sealed class StructuredLearningWorkplacePracticeHistorySummary
{
    public Guid PracticeId { get; set; }
    public string PracticeTitle { get; set; } = string.Empty;
    public DateTime CreatedDate { get; set; }
    public int AttemptCount { get; set; }
    public StructuredLearningWorkplacePracticeMode PracticeMode { get; set; } = StructuredLearningWorkplacePracticeMode.WorkplaceArtifact;
}

public sealed class SubmitStructuredLearningWorkplacePracticeAttemptRequest
{
    public Guid PersonId { get; set; }
    public string EvidenceText { get; set; } = string.Empty;
}

/// <summary>Request for "Improve with AI" (2026-11-24) — asks the agent to rewrite the learner's
/// LAST submitted attempt into a stronger draft, using that attempt's own feedback as guidance. The
/// learner reviews/edits the draft before submitting it as a NEW attempt; nothing is auto-submitted.</summary>
public sealed class ImproveStructuredLearningWorkplacePracticeAttemptRequest
{
    public Guid PersonId { get; set; }
}

/// <summary>Result of "Improve with AI" — an editable improved draft, never auto-submitted.</summary>
public sealed class StructuredLearningWorkplacePracticeImprovedDraftResponse
{
    public string ImprovedDraftText { get; set; } = string.Empty;

    /// <summary>Short bullets describing what changed vs. the previous submission, so the learner
    /// understands the suggestion instead of blindly accepting it.</summary>
    public List<string> ChangesMade { get; set; } = [];
}

public sealed class StructuredLearningWorkplacePracticeAttemptResponse
{
    public Guid AttemptId { get; set; }
    public Guid PracticeId { get; set; }
    public int AttemptNumber { get; set; }

    /// <summary>What the learner actually submitted for this attempt — was saved to the DB but
    /// never surfaced to the frontend, so the student could not review their own past answer next
    /// to the feedback (2026-11-24 fix).</summary>
    public string SubmittedEvidenceText { get; set; } = string.Empty;

    public List<StructuredLearningWorkplacePracticeCriterionResult> CriteriaResults { get; set; } = [];
    public string OverallFeedback { get; set; } = string.Empty;
    public List<string> Strengths { get; set; } = [];
    public List<string> ImprovementAreas { get; set; } = [];
    public string SuggestedNextAttempt { get; set; } = string.Empty;
    public bool RequiresHumanReview { get; set; }
    public string? HumanReviewReason { get; set; }
    public DateTime SubmittedAt { get; set; }
}
