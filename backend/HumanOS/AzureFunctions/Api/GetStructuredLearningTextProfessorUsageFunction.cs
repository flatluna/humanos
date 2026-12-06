using System.Net;
using HumanOS.Agents.Studio;
using HumanOS.Data;
using HumanOS.Models.Capabilities.Studio;
using HumanOS.Services;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace HumanOS.AzureFunctions.Api;

public sealed class StructuredLearningTextProfessorUsageResponse
{
    public Guid StructuredLearningDocumentSectionId { get; set; }

    public int SessionCount { get; set; }

    public int TurnCount { get; set; }

    public int TeachingTurnCount { get; set; }

    public int DeepDiveTurnCount { get; set; }

    public List<string> ModelsUsed { get; set; } = [];

    public long InputTokens { get; set; }

    public long CachedInputTokens { get; set; }

    public long BillableInputTokens { get; set; }

    public long OutputTokens { get; set; }
    public long VisibleOutputTokens { get; set; }
    public long InternalOutputTokens { get; set; }

    public decimal InputCostUsd { get; set; }

    public decimal CachedInputCostUsd { get; set; }

    public decimal OutputCostUsd { get; set; }

    public decimal TotalCostUsd { get; set; }

    public int VoiceSessionCount { get; set; }

    public int TeachingVoiceSessionCount { get; set; }

    public int DeepDiveVoiceSessionCount { get; set; }

    public int VoiceSessionsWithDetailedTokens { get; set; }

    public int VoiceDurationSeconds { get; set; }

    public string VoiceModel { get; set; } = string.Empty;

    public string TranscriptionModel { get; set; } = string.Empty;

    public long AudioInputTokens { get; set; }

    public long CachedAudioInputTokens { get; set; }

    public long AudioOutputTokens { get; set; }

    public long TextInputTokens { get; set; }

    public long CachedTextInputTokens { get; set; }

    public long TextOutputTokens { get; set; }

    public decimal RealtimeModelCostUsd { get; set; }

    public decimal WhisperCostUsd { get; set; }

    public decimal TotalVoiceCostUsd { get; set; }

    public List<StructuredLearningModuleUsageSummary> ModuleUsage { get; set; } = [];
    public List<StructuredLearningPracticePhaseUsage> PracticePhases { get; set; } = [];

    public int PracticeCaseCount { get; set; }
    public int PracticeAttemptCount { get; set; }
    public int PracticeImageCount { get; set; }

    public decimal GrandTotalCostUsd { get; set; }
}

public sealed class StructuredLearningModuleUsageSummary
{
    public string StepType { get; set; } = string.Empty;
    public int TextCalls { get; set; }
    public int VoiceSessions { get; set; }
    public int TextToSpeechCalls { get; set; }
    public int ImagesGenerated { get; set; }
    public int PracticeCases { get; set; }
    public int PracticeAttempts { get; set; }
    public long InputTokens { get; set; }
    public long CachedInputTokens { get; set; }
    public long OutputTokens { get; set; }
    public long VisibleOutputTokens { get; set; }
    public long InternalOutputTokens { get; set; }
    public long AudioCharacters { get; set; }
    public int DurationSeconds { get; set; }
    public decimal EstimatedCostUsd { get; set; }
    public List<StructuredLearningModuleUsageCall> Calls { get; set; } = [];
}

public sealed class StructuredLearningModuleUsageCall
{
    public DateTime CreatedDate { get; set; }
    public Guid? SessionId { get; set; }
    public string Channel { get; set; } = string.Empty;
    public string ModelName { get; set; } = string.Empty;
    public int InputTokens { get; set; }
    public int CachedInputTokens { get; set; }
    public int OutputTokens { get; set; }
    public int VisibleOutputTokens { get; set; }
    public int InternalOutputTokens { get; set; }
    public int DurationSeconds { get; set; }
    public decimal EstimatedCostUsd { get; set; }
    public string? QuestionText { get; set; }
    public string? ResponseText { get; set; }
}

public sealed class StructuredLearningPracticePhaseUsage
{
    public string Phase { get; set; } = string.Empty;
    public int Count { get; set; }
    public long InputTokens { get; set; }
    public long CachedInputTokens { get; set; }
    public long OutputTokens { get; set; }
    public int VoiceDurationSeconds { get; set; }
    public int ImagesGenerated { get; set; }
    public decimal EstimatedCostUsd { get; set; }
}

/// <summary>On-demand audit summary for the text Professor on one Engram.
/// Reads every matching runtime-usage row across all sessions and applies
/// fixed model pricing requested for this report.</summary>
public sealed class GetStructuredLearningTextProfessorUsageFunction
{
    private const decimal InputRatePerMillion = 0.25m;
    private const decimal CachedInputRatePerMillion = 0.025m;
    private const decimal OutputRatePerMillion = 2.00m;

    private readonly HumanOsDbContext _dbContext;
    private readonly IConfiguration _configuration;

    public GetStructuredLearningTextProfessorUsageFunction(HumanOsDbContext dbContext, IConfiguration configuration)
    {
        _dbContext = dbContext;
        _configuration = configuration;
    }

    [Function("GetStructuredLearningTextProfessorUsage")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "structured-learning/sections/{sectionId:guid}/text-professor-usage")]
        HttpRequestData request,
        Guid sectionId,
        CancellationToken cancellationToken)
    {
        var sectionExists = await _dbContext.StructuredLearningDocumentSections
            .AsNoTracking()
            .AnyAsync(s => s.StructuredLearningDocumentSectionId == sectionId, cancellationToken);
        if (!sectionExists)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request,
                HttpStatusCode.NotFound,
                "SectionNotFound",
                $"No Structured Learning section exists with id '{sectionId}'.",
                cancellationToken);
        }

        var rows = await _dbContext.StructuredLearningEngramRuntimeUsages
            .AsNoTracking()
            .Where(u => u.StructuredLearningDocumentSectionId == sectionId
                && u.Channel == "Text"
                && (u.StepType == "Teaching" || u.StepType == "DeepDive"))
            .Select(u => new
            {
                u.StructuredLearningEngramSessionId,
                u.StepType,
                u.InputTokens,
                u.CachedInputTokens,
                u.OutputTokens,
            })
            .ToListAsync(cancellationToken);

        var inputTokens = rows.Sum(r => (long)r.InputTokens);
        var cachedInputTokens = rows.Sum(r => (long)Math.Min(r.CachedInputTokens, r.InputTokens));
        var billableInputTokens = inputTokens - cachedInputTokens;
        var outputTokens = rows.Sum(r => (long)r.OutputTokens);
        var sessionCount = rows
            .Where(r => r.StructuredLearningEngramSessionId.HasValue)
            .Select(r => r.StructuredLearningEngramSessionId!.Value)
            .Distinct()
            .Count();

        var result = new StructuredLearningTextProfessorUsageResponse
        {
            StructuredLearningDocumentSectionId = sectionId,
            SessionCount = sessionCount,
            TurnCount = rows.Count,
            TeachingTurnCount = rows.Count(r => r.StepType == "Teaching"),
            DeepDiveTurnCount = rows.Count(r => r.StepType == "DeepDive"),
            ModelsUsed = await _dbContext.StructuredLearningEngramRuntimeUsages
                .AsNoTracking()
                .Where(u => u.StructuredLearningDocumentSectionId == sectionId
                    && u.Channel == "Text"
                    && (u.StepType == "Teaching" || u.StepType == "DeepDive")
                    && !string.IsNullOrWhiteSpace(u.ModelName))
                .Select(u => u.ModelName!)
                .Distinct()
                .OrderBy(m => m)
                .ToListAsync(cancellationToken),
            InputTokens = inputTokens,
            CachedInputTokens = cachedInputTokens,
            BillableInputTokens = billableInputTokens,
            OutputTokens = outputTokens,
            InputCostUsd = billableInputTokens / 1_000_000m * InputRatePerMillion,
            CachedInputCostUsd = cachedInputTokens / 1_000_000m * CachedInputRatePerMillion,
            OutputCostUsd = outputTokens / 1_000_000m * OutputRatePerMillion,
        };
        result.TotalCostUsd = result.InputCostUsd + result.CachedInputCostUsd + result.OutputCostUsd;

        var voiceRows = await _dbContext.StructuredLearningEngramRuntimeUsages
            .AsNoTracking()
            .Where(u => u.StructuredLearningDocumentSectionId == sectionId
                && u.Channel == "Voice"
                && (u.StepType == "Teaching" || u.StepType == "DeepDive"))
            .ToListAsync(cancellationToken);

        var realtimeModel = voiceRows.Select(r => r.ModelName).FirstOrDefault(m => !string.IsNullOrWhiteSpace(m))
            ?? "gpt-realtime-mini";
        var transcriptionModel = voiceRows.Select(r => r.TranscriptionModel).FirstOrDefault(m => !string.IsNullOrWhiteSpace(m))
            ?? "whisper-1";
        result.VoiceSessionCount = voiceRows.Count;
        result.TeachingVoiceSessionCount = voiceRows.Count(r => r.StepType == "Teaching");
        result.DeepDiveVoiceSessionCount = voiceRows.Count(r => r.StepType == "DeepDive");
        result.VoiceSessionsWithDetailedTokens = voiceRows.Count(r =>
            r.AudioInputTokens > 0 || r.AudioOutputTokens > 0 || r.TextInputTokens > 0 || r.TextOutputTokens > 0);
        result.VoiceDurationSeconds = voiceRows.Sum(r => r.DurationSeconds);
        result.VoiceModel = realtimeModel;
        result.TranscriptionModel = transcriptionModel;
        result.AudioInputTokens = voiceRows.Sum(r => (long)r.AudioInputTokens);
        result.CachedAudioInputTokens = voiceRows.Sum(r => (long)r.CachedAudioInputTokens);
        result.AudioOutputTokens = voiceRows.Sum(r => (long)r.AudioOutputTokens);
        result.TextInputTokens = voiceRows.Sum(r => (long)r.TextInputTokens);
        result.CachedTextInputTokens = voiceRows.Sum(r => (long)r.CachedTextInputTokens);
        result.TextOutputTokens = voiceRows.Sum(r => (long)r.TextOutputTokens);

        var modelPrefix = $"AgentPricing:Models:{realtimeModel}";
        var realtimeCost =
            (result.AudioInputTokens - result.CachedAudioInputTokens) / 1_000_000m * ReadRate($"{modelPrefix}:AudioInputPerMillionTokens", 10.00m)
            + result.CachedAudioInputTokens / 1_000_000m * ReadRate($"{modelPrefix}:CachedAudioInputPerMillionTokens", 0.30m)
            + result.AudioOutputTokens / 1_000_000m * ReadRate($"{modelPrefix}:AudioOutputPerMillionTokens", 20.00m)
            + (result.TextInputTokens - result.CachedTextInputTokens) / 1_000_000m * ReadRate($"{modelPrefix}:TextInputPerMillionTokens", 0.60m)
            + result.CachedTextInputTokens / 1_000_000m * ReadRate($"{modelPrefix}:CachedTextInputPerMillionTokens", 0.06m)
            + result.TextOutputTokens / 1_000_000m * ReadRate($"{modelPrefix}:TextOutputPerMillionTokens", 2.40m);
        var whisperCost = result.VoiceDurationSeconds / 60m
            * ReadRate("AgentPricing:Whisper1PerMinuteUsd", 0.006m);
        result.RealtimeModelCostUsd = realtimeCost;
        result.WhisperCostUsd = whisperCost;
        result.TotalVoiceCostUsd = realtimeCost + whisperCost;

        var allRows = await _dbContext.StructuredLearningEngramRuntimeUsages
            .AsNoTracking()
            .Where(u => u.StructuredLearningDocumentSectionId == sectionId)
            .ToListAsync(cancellationToken);
        result.PracticeCaseCount = await _dbContext.StructuredLearningWorkplacePractices
            .AsNoTracking()
            .CountAsync(p => p.StructuredLearningDocumentSectionId == sectionId, cancellationToken);
        result.PracticeAttemptCount = await _dbContext.StructuredLearningWorkplacePracticeAttempts
            .AsNoTracking()
            .CountAsync(a => a.Practice.StructuredLearningDocumentSectionId == sectionId, cancellationToken);
        var persistedPracticeImageCount = await _dbContext.StructuredLearningWorkplacePractices
            .AsNoTracking()
            .CountAsync(p => p.StructuredLearningDocumentSectionId == sectionId && p.HasVisualAidImage, cancellationToken);
        result.PracticeImageCount = Math.Max(
            persistedPracticeImageCount,
            allRows.Where(r => r.StepType == "Practice" && r.Channel == "Image")
                .Sum(r => Math.Max(1, r.CharacterCount)));
        var canonicalSteps = new[]
        {
            "Hypothesis", "Teaching", "DeepDive", "Production",
            "Recall", "Assessment", "Practice", "ImageQa", "AiAgentChat",
        };
        result.ModuleUsage = canonicalSteps
            .Select(stepType =>
            {
                var matching = allRows.Where(r => r.StepType == stepType).ToList();
                var textRows = matching.Where(r =>
                    r.Channel is "Text" or "PracticeCreate" or "PracticeGrade" or "PracticeImprove").ToList();
                var voiceRows = matching.Where(r => r.Channel == "Voice").ToList();
                var speechRows = matching.Where(r => r.Channel == "TextToSpeech").ToList();
                var imageRows = matching.Where(r => r.Channel == "Image").ToList();
                var tokenEstimate = TokenCostEstimator.Estimate(
                    textRows.Select(r => new AgentTokenUsage
                    {
                        AgentName = "StructuredLearningRuntime",
                        ModelName = r.ModelName ?? string.Empty,
                        InputTokens = r.InputTokens,
                        CachedInputTokens = r.CachedInputTokens,
                        OutputTokens = r.OutputTokens,
                    }).ToList(),
                    illustrationsGeneratedCount: 0,
                    _configuration).TotalCostUsd;
                var ttsCost = speechRows.Sum(r => r.CharacterCount) / 1_000_000m
                    * ReadRate("AgentPricing:AzureSpeechNeuralPerMillionCharactersUsd", 16.00m);
                var voiceCost = voiceRows.Sum(r =>
                {
                    var prefix = $"AgentPricing:Models:{r.ModelName ?? "gpt-realtime-mini"}";
                    var modelCost =
                        (r.AudioInputTokens - r.CachedAudioInputTokens) / 1_000_000m * ReadRate($"{prefix}:AudioInputPerMillionTokens", 10.00m)
                        + r.CachedAudioInputTokens / 1_000_000m * ReadRate($"{prefix}:CachedAudioInputPerMillionTokens", 0.30m)
                        + r.AudioOutputTokens / 1_000_000m * ReadRate($"{prefix}:AudioOutputPerMillionTokens", 20.00m)
                        + (r.TextInputTokens - r.CachedTextInputTokens) / 1_000_000m * ReadRate($"{prefix}:TextInputPerMillionTokens", 0.60m)
                        + r.CachedTextInputTokens / 1_000_000m * ReadRate($"{prefix}:CachedTextInputPerMillionTokens", 0.06m)
                        + r.TextOutputTokens / 1_000_000m * ReadRate($"{prefix}:TextOutputPerMillionTokens", 2.40m);
                    return modelCost + r.DurationSeconds / 60m
                        * ReadRate("AgentPricing:Whisper1PerMinuteUsd", 0.006m);
                });
                var imageCount = stepType == "Practice"
                    ? Math.Max(result.PracticeImageCount, imageRows.Sum(r => Math.Max(1, r.CharacterCount)))
                    : imageRows.Sum(r => Math.Max(1, r.CharacterCount));
                var imageCost = imageCount / 1m
                    * ReadRate("AgentPricing:PerImage", 0.04m);

                return new StructuredLearningModuleUsageSummary
                {
                    StepType = stepType,
                    TextCalls = textRows.Count,
                    VoiceSessions = voiceRows.Count,
                    TextToSpeechCalls = speechRows.Count,
                    ImagesGenerated = imageCount,
                    PracticeCases = stepType == "Practice" ? result.PracticeCaseCount : 0,
                    PracticeAttempts = stepType == "Practice" ? result.PracticeAttemptCount : 0,
                    InputTokens = matching.Sum(r => (long)r.InputTokens),
                    CachedInputTokens = matching.Sum(r => (long)r.CachedInputTokens),
                    OutputTokens = matching.Sum(r => (long)r.OutputTokens),
                    VisibleOutputTokens = matching.Sum(r => (long)(r.ResponseTextTokens ?? 0)),
                    InternalOutputTokens = matching.Sum(r => (long)(r.ReasoningOutputTokens ?? 0)),
                    AudioCharacters = speechRows.Sum(r => (long)r.CharacterCount),
                    DurationSeconds = voiceRows.Sum(r => r.DurationSeconds),
                    EstimatedCostUsd = tokenEstimate + ttsCost + voiceCost + imageCost,
                    Calls = matching
                        .OrderByDescending(r => r.CreatedDate)
                        .Select(r => new StructuredLearningModuleUsageCall
                        {
                            CreatedDate = r.CreatedDate,
                            SessionId = r.StructuredLearningEngramSessionId,
                            Channel = r.Channel,
                            ModelName = r.ModelName ?? string.Empty,
                            InputTokens = r.InputTokens,
                            CachedInputTokens = r.CachedInputTokens,
                            OutputTokens = r.OutputTokens,
                            VisibleOutputTokens = r.ResponseTextTokens ?? 0,
                            InternalOutputTokens = r.ReasoningOutputTokens ?? 0,
                            DurationSeconds = r.DurationSeconds,
                            EstimatedCostUsd = EstimateRuntimeRowCost(r),
                            QuestionText = r.QuestionText,
                            ResponseText = r.ResponseText,
                        })
                        .ToList(),
                };
            })
            .ToList();
        var phaseDefinitions = new[]
        {
            (Phase: "CreatePractice", Channels: new HashSet<string>(["PracticeCreate", "Image"])),
            (Phase: "RealtimeVoice", Channels: new HashSet<string>(["Voice"])),
            (Phase: "SubmitEvidence", Channels: new HashSet<string>(["Evidence"])),
            (Phase: "GlobalFeedback", Channels: new HashSet<string>(["PracticeGrade"])),
            (Phase: "ImproveDraft", Channels: new HashSet<string>(["PracticeImprove"])),
        };
        var practiceRows = allRows.Where(r => r.StepType == "Practice").ToList();
        result.PracticePhases = phaseDefinitions.Select(definition =>
        {
            var matching = practiceRows.Where(r => definition.Channels.Contains(r.Channel)).ToList();
            return new StructuredLearningPracticePhaseUsage
            {
                Phase = definition.Phase,
                Count = matching.Count,
                InputTokens = matching.Sum(r => (long)r.InputTokens),
                CachedInputTokens = matching.Sum(r => (long)r.CachedInputTokens),
                OutputTokens = matching.Sum(r => (long)r.OutputTokens),
                VoiceDurationSeconds = matching.Sum(r => r.DurationSeconds),
                ImagesGenerated = matching.Where(r => r.Channel == "Image")
                    .Sum(r => Math.Max(1, r.CharacterCount)),
                EstimatedCostUsd = matching.Sum(EstimateRuntimeRowCost),
            };
        }).ToList();
        result.GrandTotalCostUsd = result.ModuleUsage.Sum(m => m.EstimatedCostUsd);

        return await FunctionResponseFactory.SuccessResponseAsync(request, result, cancellationToken: cancellationToken);
    }

    private decimal ReadRate(string key, decimal fallback) =>
        decimal.TryParse(_configuration[key], System.Globalization.NumberStyles.Number,
            System.Globalization.CultureInfo.InvariantCulture, out var value) ? value             : fallback;

    private decimal EstimateRuntimeRowCost(StructuredLearningEngramRuntimeUsage row)
    {
        if (row.Channel == "Image")
        {
            return Math.Max(1, row.CharacterCount) * ReadRate("AgentPricing:PerImage", 0.04m);
        }
        if (row.Channel == "Evidence") return 0m;
        if (row.Channel == "TextToSpeech")
        {
            return row.CharacterCount / 1_000_000m
                * ReadRate("AgentPricing:AzureSpeechNeuralPerMillionCharactersUsd", 16m);
        }
        if (row.Channel == "Voice")
        {
            var prefix = $"AgentPricing:Models:{row.ModelName ?? "gpt-realtime-mini"}";
            return (row.AudioInputTokens - row.CachedAudioInputTokens) / 1_000_000m
                    * ReadRate($"{prefix}:AudioInputPerMillionTokens", 10m)
                + row.CachedAudioInputTokens / 1_000_000m
                    * ReadRate($"{prefix}:CachedAudioInputPerMillionTokens", 0.30m)
                + row.AudioOutputTokens / 1_000_000m
                    * ReadRate($"{prefix}:AudioOutputPerMillionTokens", 20m)
                + (row.TextInputTokens - row.CachedTextInputTokens) / 1_000_000m
                    * ReadRate($"{prefix}:TextInputPerMillionTokens", 0.60m)
                + row.CachedTextInputTokens / 1_000_000m
                    * ReadRate($"{prefix}:CachedTextInputPerMillionTokens", 0.06m)
                + row.TextOutputTokens / 1_000_000m
                    * ReadRate($"{prefix}:TextOutputPerMillionTokens", 2.40m)
                + row.DurationSeconds / 60m * ReadRate("AgentPricing:Whisper1PerMinuteUsd", 0.006m);
        }

        return TokenCostEstimator.Estimate(
        [
            new AgentTokenUsage
            {
                AgentName = "StructuredLearningPractice",
                ModelName = row.ModelName ?? string.Empty,
                InputTokens = row.InputTokens,
                CachedInputTokens = row.CachedInputTokens,
                OutputTokens = row.OutputTokens,
            }
        ], 0, _configuration).TotalCostUsd;
    }
}
