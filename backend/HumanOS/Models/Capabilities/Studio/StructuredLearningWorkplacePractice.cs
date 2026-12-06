using HumanOS.Contracts.Studio;

namespace HumanOS.Models.Capabilities.Studio;

/// <summary>How the learner is expected to submit evidence for a practice case (2026-11-24,
/// expanded from Text/Code-only). Chosen by the Designer Agent itself from the Engram's own
/// teaching content/skill type — never hardcoded by the caller. Examples: a salesperson handling
/// an objection → Voice (live simulated call); a language learner's pronunciation → Audio
/// (recorded speech, no live counterpart); a leader presenting a proposal → Voice or Video; an
/// operator demonstrating an industrial procedure → Video; a technical skill → Code; everything
/// else (written/explained artifacts) → Text.</summary>
public enum StructuredLearningWorkplacePracticeModality
{
    Text,
    Code,
    /// <summary>Live, real-time simulated voice conversation (e.g. a roleplay counterpart raising
    /// an objection or asking questions) — the full transcript is captured and submitted as
    /// evidence. Self-contained to Structured Learning Practice; unrelated to SimulationLabs.</summary>
    Voice,
    /// <summary>Recorded spoken evidence with no live counterpart (e.g. pronunciation practice) —
    /// captured and transcribed, then submitted as evidence text.</summary>
    Audio,
    /// <summary>Recorded video evidence (e.g. demonstrating a physical/industrial procedure) —
    /// always flagged for human review since there is no automated video-understanding pipeline.</summary>
    Video
}

/// <summary>
/// "Start My Workplace Application" — PRACTICE WITH AI FEEDBACK (2026-11-23).
/// One practice activity generated ONCE for a person/section from the already-generated
/// <see cref="StructuredLearningDocumentSection"/>'s Workplace Scenario (never re-derives a new
/// scenario itself — see <see cref="Agents.Studio.StructuredLearningWorkplacePracticeDesignerAgent"/>).
/// Criteria are fixed at generation time (<see cref="CriteriaVersion"/>) and never regenerated per
/// attempt, so every <see cref="StructuredLearningWorkplacePracticeAttempt"/> under this practice is
/// graded against the exact same rubric.
///
/// Deliberately NOT linked to Capability/Evidence/CapabilityEvidence: a Structured Learning
/// Section's <see cref="StructuredLearningDocumentSection.Capability"/> is a free-text label with
/// no formal FK to the Capability domain, so this never writes Capability mastery/status and is
/// never surfaced as formal certification evidence.
/// </summary>
public sealed class StructuredLearningWorkplacePractice
{
    public Guid StructuredLearningWorkplacePracticeId { get; set; } = Guid.NewGuid();

    public Guid StructuredLearningDocumentSectionId { get; set; }

    public Guid PersonId { get; set; }

    public string PracticeTitle { get; set; } = string.Empty;

    public string Instructions { get; set; } = string.Empty;

    public string ExpectedArtifact { get; set; } = string.Empty;

    public StructuredLearningWorkplacePracticeModality EvidenceModality { get; set; } = StructuredLearningWorkplacePracticeModality.Text;

    /// <summary>Serialized <c>List&lt;StructuredLearningWorkplacePracticeCriterion&gt;</c> — see
    /// <see cref="Contracts.Studio.StructuredLearningWorkplacePracticeCriterion"/>. Fixed for the
    /// lifetime of this practice; never mutated after creation.</summary>
    public string CriteriaJson { get; set; } = string.Empty;

    /// <summary>Serialized <c>List&lt;string&gt;</c> of explicit constraints (e.g. word limits,
    /// "do not invent customer data").</summary>
    public string ConstraintsJson { get; set; } = string.Empty;

    public string CompletionGuidance { get; set; } = string.Empty;

    /// <summary>Bumped whenever the Designer Agent's output rules change materially — an older
    /// cached practice is regenerated rather than silently reused.</summary>
    public int CriteriaVersion { get; set; } = 1;

    /// <summary>Which practice design the agent chose for this case (2026-11-24): a workplace
    /// artifact grounded in the learner's own role, an AI-generated communication scenario (used
    /// when the Engram has no natural workplace deliverable, e.g. foundational/historical
    /// content), or one the learner defined themselves via "Create your own scenario". Stored as
    /// its enum name.</summary>
    public StructuredLearningWorkplacePracticeMode PracticeMode { get; set; } = StructuredLearningWorkplacePracticeMode.WorkplaceArtifact;

    /// <summary>Short caption for the LLM-decided visual aid image (diagram, mechanism, chart,
    /// labeled screenshot walkthrough, etc.) — empty when no visual aid was generated for this
    /// practice case (2026-11-24).</summary>
    public string VisualAidCaption { get; set; } = string.Empty;

    /// <summary>True once a visual aid image was successfully generated and uploaded for this
    /// practice case — the image itself lives in blob storage, not in this row.</summary>
    public bool HasVisualAidImage { get; set; }

    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;

    public StructuredLearningDocumentSection Section { get; set; } = null!;

    public ICollection<StructuredLearningWorkplacePracticeAttempt> Attempts { get; set; } = new List<StructuredLearningWorkplacePracticeAttempt>();
}
