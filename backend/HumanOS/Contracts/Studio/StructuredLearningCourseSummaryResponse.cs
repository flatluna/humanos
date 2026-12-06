namespace HumanOS.Contracts.Studio;

/// <summary>Quick counts shown on a Structured Learning course's detail
/// page (2026-10-01) — "engrams" = <c>StructuredLearningDocumentSection</c>
/// rows (see that entity's doc comment), "chapters" = distinct
/// <c>ChapterTitle</c> values across those sections, "facts" =
/// <c>StructuredLearningKnowledgeFact</c> rows linked to this document's
/// engrams.</summary>
public sealed class StructuredLearningCourseSummaryResponse
{
    public Guid StructuredLearningDocumentId { get; set; }

    public int EngramsCount { get; set; }

    public int ChaptersCount { get; set; }

    public int FactsCount { get; set; }

    public List<StructuredLearningCourseEngramCostSummary> EngramUsage { get; set; } = [];

    public StructuredLearningCourseUsageTotals UsageTotals { get; set; } = new();
}

public sealed class StructuredLearningCourseEngramCostSummary
{
    public Guid StructuredLearningDocumentSectionId { get; set; }
    public string ChapterTitle { get; set; } = string.Empty;
    public string SubchapterTitle { get; set; } = string.Empty;
    public int SortOrder { get; set; }
    public int SessionsCount { get; set; }
    public int TextCalls { get; set; }
    public int VoiceSessions { get; set; }
    public int TextToSpeechCalls { get; set; }
    public long TextInputTokens { get; set; }
    public long CachedTextInputTokens { get; set; }
    public long TextOutputTokens { get; set; }
    public long AudioInputTokens { get; set; }
    public long CachedAudioInputTokens { get; set; }
    public long AudioOutputTokens { get; set; }
    public long VoiceContextTextInputTokens { get; set; }
    public long VoiceContextTextOutputTokens { get; set; }
    public long AudioCharacters { get; set; }
    public int VoiceDurationSeconds { get; set; }
    public decimal EstimatedCostUsd { get; set; }
}

public sealed class StructuredLearningCourseUsageTotals
{
    public int SessionsCount { get; set; }
    public int TextCalls { get; set; }
    public int VoiceSessions { get; set; }
    public int TextToSpeechCalls { get; set; }
    public long TextInputTokens { get; set; }
    public long CachedTextInputTokens { get; set; }
    public long TextOutputTokens { get; set; }
    public long AudioInputTokens { get; set; }
    public long CachedAudioInputTokens { get; set; }
    public long AudioOutputTokens { get; set; }
    public long VoiceContextTextInputTokens { get; set; }
    public long VoiceContextTextOutputTokens { get; set; }
    public long AudioCharacters { get; set; }
    public int VoiceDurationSeconds { get; set; }
    public decimal EstimatedCostUsd { get; set; }
}
