namespace HumanOS.Models.Capabilities.Studio;

/// <summary>
/// One generated Workplace Application ("In your role") case — never overwritten. Each
/// generation (first visit or any "Regenerate with these instructions") adds a new row with an
/// incrementing <see cref="AttemptNumber"/>, so a person's full case history is preserved and can
/// be reviewed later, instead of only ever seeing the most recently generated case (2026-11-24).
/// </summary>
public sealed class StructuredLearningWorkplaceApplicationHistory
{
    public Guid StructuredLearningWorkplaceApplicationHistoryId { get; set; } = Guid.NewGuid();

    public Guid StructuredLearningDocumentSectionId { get; set; }

    public Guid PersonId { get; set; }

    public int AttemptNumber { get; set; }

    public string UserInstructions { get; set; } = string.Empty;

    public string ScenarioTitle { get; set; } = string.Empty;

    /// <summary>Full serialized <c>StructuredLearningWorkplaceApplicationResponse</c> for this
    /// specific case, including its OWN audio/visual-aid URLs (each attempt gets its own storage
    /// paths so regenerating never overwrites a previous case's audio or images).</summary>
    public string ResponseJson { get; set; } = string.Empty;

    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;
}
