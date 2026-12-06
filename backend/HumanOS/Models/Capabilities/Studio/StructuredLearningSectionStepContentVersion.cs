namespace HumanOS.Models.Capabilities.Studio;

/// <summary>
/// One historical snapshot of a <see cref="StructuredLearningSectionStep.Content"/>
/// (2026-11-18) — the audit trail for the "edit the AI-generated text
/// directly" escape hatch (see
/// <see cref="HumanOS.Services.StructuredLearningReviewService.SetStepContentManuallyAsync"/>).
/// A direct edit of Content can drift away from the section's canonical
/// source text (<see cref="StructuredLearningDocumentSection.Text"/>), so
/// every change here is tracked: who made it, when, and what the text was
/// before. VersionNumber 0 is always the AI-generated text as it stood the
/// first time a reviewer hand-edited it, captured lazily (never created
/// otherwise). Scoped to the Teaching ("Learn") step for now — see product
/// decision to start there before extending to other step types.
/// </summary>
public sealed class StructuredLearningSectionStepContentVersion
{
    public Guid StructuredLearningSectionStepContentVersionId { get; set; } = Guid.NewGuid();

    /// <summary>FK: the step this Content version belongs to.</summary>
    public Guid StructuredLearningSectionStepId { get; set; }

    /// <summary>0 = the AI-generated text as of the first hand-edit.
    /// 1, 2, 3... = each subsequent hand-edit, in order.</summary>
    public int VersionNumber { get; set; }

    /// <summary>Full verbatim Content as of this version.</summary>
    public string Content { get; set; } = string.Empty;

    /// <summary>Email of the reviewer who made this edit (from the Studio
    /// launch session — see <c>StudioUser.email</c> on the frontend). Null
    /// for VersionNumber 0 (nobody "edited" it — it's the AI's own output).</summary>
    public string? EditedByEmail { get; set; }

    /// <summary>The reviewer's free-text "AI instructions for this Engram"
    /// narration-only prompt that produced this version from the previous
    /// one (2026-11-19 — unified audit trail; also used by the
    /// narration-only AI reword path, not just the manual hand-edit path
    /// this entity was originally built for). Null for VersionNumber 0 and
    /// for any hand-edit made without a free-text instruction.</summary>
    public string? Instruction { get; set; }

    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;
}
