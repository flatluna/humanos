namespace HumanOS.Models.Capabilities.Studio;

/// <summary>
/// Metadata for one real generated illustration for a Structured Learning
/// Document's DeepDive example card — the actual image binary lives in
/// Azure Data Lake (same "capability-graphs" container/service as every
/// other pipeline's illustrations, see CapabilityGraphIllustrationStorageService,
/// reused as-is since it only needs opaque GUIDs to build the blob path).
/// This table only stores the pointer/metadata, same convention as
/// <see cref="HumanOS.Models.Capabilities.Traditional.CapabilityTraditionalIllustration"/>.
///
/// DeepDive cards themselves are never their own DB rows (they live inside
/// StructuredLearningSectionStep.StepDataJson as a JSON blob) — each card
/// just embeds this row's Id as a plain <c>IllustrationId</c> value in that
/// JSON, with no enforced FK from the card side.
/// </summary>
public sealed class StructuredLearningIllustration
{
    public Guid StructuredLearningIllustrationId { get; set; } = Guid.NewGuid();

    /// <summary>FK: the section this illustration was generated for.</summary>
    public Guid StructuredLearningDocumentSectionId { get; set; }

    public string StoragePath { get; set; } = string.Empty;

    public string Prompt { get; set; } = string.Empty;

    /// <summary>Prompt/contract version that produced this illustration.</summary>
    public string? PromptVersion { get; set; }

    /// <summary>Process version used for the illustration-generation workflow.</summary>
    public string? ProcessVersion { get; set; }

    /// <summary>Hash or snapshot of the prompt/config for this illustration.</summary>
    public string? PromptHash { get; set; }

    /// <summary>JSON snapshot of the generation config used for this illustration.</summary>
    public string? ConfigSnapshotJson { get; set; }

    public string? Caption { get; set; }

    public StructuredLearningIllustrationPurpose Purpose { get; set; }

    public string ImageModel { get; set; } = string.Empty;

    public int Width { get; set; }

    public int Height { get; set; }

    /// <summary>"Image" (default) or "Video" (2026-08-21 — Google Veo
    /// video generation for physical/gestural Learn content). Video rows
    /// reuse StoragePath (points to an .mp4 blob instead of .png) and
    /// ImageModel (holds the Veo model name, e.g.
    /// "veo-3.1-fast-generate-preview") — no separate video-only columns,
    /// to avoid a wider migration for what is otherwise the exact same
    /// "one generated media file for one section" shape.</summary>
    public string MediaType { get; set; } = "Image";

    /// <summary>Whether students see this video in real-mode (2026-08-26) —
    /// edit mode always shows every video regardless of this flag; only the
    /// learner-facing runtime filters by it. Lets a reviewer keep an unused
    /// clip around (not deleted) without exposing it to students. Only
    /// meaningful for MediaType="Video"; images are unaffected.</summary>
    public bool IsPublished { get; set; } = true;

    /// <summary>User-excluded from future pedagogy generation (2026-11-06) —
    /// lets a designer thin out a video-sourced section's raw extracted
    /// frames (Purpose=SourceDocument) in edit mode before re-running
    /// "Restart engrams", so fewer frames go through the per-frame LLM
    /// narration/enhancement pipeline and the run finishes faster. Soft
    /// delete only: the row/blob is kept (never physically deleted), it is
    /// just filtered out of both the raw-frames gallery and
    /// VideoStructuredLearningPedagogyOrchestrator's SourceFrames query.</summary>
    public bool IsExcludedFromGeneration { get; set; }

    /// <summary>For video-sourced frames (Purpose=SourceDocument) only
    /// (2026-11-07): the exact timestamp, in seconds, where this frame was
    /// extracted from the ORIGINAL source video — lets the UI show students
    /// and editors which moment of the video this image/caption came from.
    /// Null for any non-video-frame illustration.</summary>
    public double? VideoTimestampSeconds { get; set; }

    /// <summary>True once a reviewer explicitly triggered the opt-in "Explain
    /// with AI" action for this attached image — <see cref="AiExplanationText"/>
    /// and <see cref="AiExplanationAudioStoragePath"/> are populated. The
    /// Engram's main Teaching step narration/audio is NEVER touched by this
    /// (2026-11-12, revised) — each attached image gets its own standalone
    /// text + audio instead. Used both to hide the trigger for this image
    /// afterwards and to cap at most 3 explained images per Engram (see
    /// ExplainStructuredLearningSourceFrameFunction). Only meaningful for
    /// manually-attached images (Purpose=SourceDocument, ImageModel="manual-upload").</summary>
    public bool IsExplainedByAi { get; set; }

    /// <summary>The LLM vision explanation's own spoken-style text (2026-11-12,
    /// revised) — set together with <see cref="IsExplainedByAi"/>. Completely
    /// SEPARATE from the Engram's main Teaching step narration/audio, which is
    /// never touched by this feature: the main lesson image + lecture stay
    /// exactly as they were, and this is the attached image's OWN standalone
    /// text, shown next to its thumbnail. Null until explained.</summary>
    public string? AiExplanationText { get; set; }

    /// <summary>Blob path for this attached image's OWN short synthesized audio
    /// clip of <see cref="AiExplanationText"/> (2026-11-12) — a separate file
    /// from the Teaching step's lecture.mp3, served by
    /// GetStructuredLearningIllustrationExplanationAudioFunction. Null until
    /// explained, or if speech synthesis wasn't configured/failed (text-only).</summary>
    public string? AiExplanationAudioStoragePath { get; set; }

    /// <summary>JSON-serialized list of source URLs (e.g. <c>["https://...", ...]</c>) used to
    /// enrich <see cref="AiExplanationText"/> with live web research findings beyond what's
    /// literally visible in the image (2026-11-12), via WebGroundingSearchService +
    /// ImageExplanationEnrichmentAgent. Null/empty if web search wasn't configured or found
    /// nothing — the explanation is then purely visual, as before.</summary>
    public string? AiExplanationCitationsJson { get; set; }

    /// <summary>Email of the reviewer who requested this illustration's
    /// generation via an edit-mode image instruction (2026-11-19 — unified
    /// audit trail). Null for illustrations generated by the original full
    /// Engram build, or for rows created before this field existed.</summary>
    public string? EditedByEmail { get; set; }

    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;
}
