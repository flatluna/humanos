using System.Text.Json.Serialization;

namespace HumanOS.Services;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum StructuredLearningModuleAdditionStage
{
    Running,
    Completed,
    Failed
}

/// <summary>Status snapshot for one in-progress or finished "Add AI module"
/// run (2026-11-12) — same non-blocking start/poll pattern as
/// <see cref="StructuredLearningPedagogyRunStatus"/>, but for appending a
/// brand-new chapter (one or more AI-generated Engrams, full 6-step
/// pipeline + Knowledge Graph each) to an already-existing document.</summary>
public sealed class StructuredLearningModuleAdditionRunStatus
{
    public Guid RunId { get; set; }

    public Guid DocumentId { get; set; }

    public string? ChapterTitle { get; set; }

    public StructuredLearningModuleAdditionStage Stage { get; set; }

    public string CurrentStepDescription { get; set; } = string.Empty;

    public int TotalEngrams { get; set; }

    public int CompletedEngrams { get; set; }

    public string? CurrentEngramTitle { get; set; }

    public string? ErrorMessage { get; set; }

    public List<Guid> CreatedSectionIds { get; set; } = [];

    public static StructuredLearningModuleAdditionRunStatus Running(
        Guid runId, Guid documentId, string chapterTitle, string step, int totalEngrams, int completedEngrams, string? currentEngramTitle, List<Guid> createdSectionIds) => new()
    {
        RunId = runId,
        DocumentId = documentId,
        ChapterTitle = chapterTitle,
        Stage = StructuredLearningModuleAdditionStage.Running,
        CurrentStepDescription = step,
        TotalEngrams = totalEngrams,
        CompletedEngrams = completedEngrams,
        CurrentEngramTitle = currentEngramTitle,
        CreatedSectionIds = createdSectionIds
    };

    public static StructuredLearningModuleAdditionRunStatus Failed(
        Guid runId, Guid documentId, string chapterTitle, string error, int totalEngrams, int completedEngrams, List<Guid> createdSectionIds) => new()
    {
        RunId = runId,
        DocumentId = documentId,
        ChapterTitle = chapterTitle,
        Stage = StructuredLearningModuleAdditionStage.Failed,
        ErrorMessage = error,
        TotalEngrams = totalEngrams,
        CompletedEngrams = completedEngrams,
        CreatedSectionIds = createdSectionIds
    };

    public static StructuredLearningModuleAdditionRunStatus Completed(
        Guid runId, Guid documentId, string chapterTitle, int totalEngrams, List<Guid> createdSectionIds) => new()
    {
        RunId = runId,
        DocumentId = documentId,
        ChapterTitle = chapterTitle,
        Stage = StructuredLearningModuleAdditionStage.Completed,
        CurrentStepDescription = "Completed",
        TotalEngrams = totalEngrams,
        CompletedEngrams = totalEngrams,
        CreatedSectionIds = createdSectionIds
    };
}
