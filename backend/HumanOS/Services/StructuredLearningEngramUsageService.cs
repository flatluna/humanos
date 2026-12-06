using HumanOS.Agents.Studio;
using HumanOS.Contracts.Studio;
using HumanOS.Data;
using HumanOS.Models.Capabilities.Studio;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace HumanOS.Services;

/// <summary>
/// Records and rolls up the ACTUAL cost of students USING "Q&amp;A with
/// Professor" (2026-10-01) — distinct from StructuredLearningCostService,
/// which prices AUTHORING an engram (one-time generation), not every
/// student's later use of it. One row per real turn (see
/// <see cref="StructuredLearningEngramRuntimeUsage"/>), so cost can be
/// rolled up by Person/Tenant/Document(course)/Section(engram) — the admin
/// module reads <see cref="GetSummaryAsync"/> for that, this class is the
/// foundation (recording + rollup) built first per explicit request.
/// </summary>
public sealed class StructuredLearningEngramUsageService
{
    private const decimal DefaultRealtimePerMinuteUsd = 0.045m;
    private const decimal DefaultAzureSpeechNeuralPerMillionCharactersUsd = 16m;

    private readonly HumanOsDbContext _dbContext;
    private readonly IConfiguration _configuration;

    public StructuredLearningEngramUsageService(HumanOsDbContext dbContext, IConfiguration configuration)
    {
        _dbContext = dbContext;
        _configuration = configuration;
    }

    /// <summary>Logs one voice "Q&A with Professor" call — duration measured
    /// client-side (the backend never sees the live WebRTC audio stream),
    /// same pattern as BuddySessionUsage.</summary>
    public async Task RecordVoiceUsageAsync(
        Guid? personId,
        Guid? documentId,
        Guid? sectionId,
        Guid? sessionId,
        string? modelName,
        int durationSeconds,
        int inputTokens,
        int outputTokens,
        CancellationToken cancellationToken,
        string? stepType = null,
        string? voiceCallId = null,
        int audioInputTokens = 0,
        int cachedAudioInputTokens = 0,
        int audioOutputTokens = 0,
        int textInputTokens = 0,
        int cachedTextInputTokens = 0,
        int textOutputTokens = 0,
        string? transcriptionModel = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(durationSeconds);
        ArgumentOutOfRangeException.ThrowIfNegative(inputTokens);
        ArgumentOutOfRangeException.ThrowIfNegative(outputTokens);
        if (durationSeconds <= 0 && inputTokens <= 0 && outputTokens <= 0) return;

        if (!string.IsNullOrWhiteSpace(voiceCallId))
        {
            var existing = await _dbContext.StructuredLearningEngramRuntimeUsages
                .FirstOrDefaultAsync(u => u.Channel == "Voice" && u.VoiceCallId == voiceCallId);
            if (existing is not null)
            {
                existing.PersonId ??= personId;
                existing.StructuredLearningDocumentId ??= documentId;
                existing.StructuredLearningDocumentSectionId ??= sectionId;
                existing.StructuredLearningEngramSessionId ??= sessionId;
                existing.StepType ??= stepType;
                existing.ModelName ??= modelName;
                existing.TranscriptionModel ??= transcriptionModel;
                existing.DurationSeconds = Math.Max(existing.DurationSeconds, durationSeconds);
                existing.InputTokens = Math.Max(existing.InputTokens, inputTokens);
                existing.OutputTokens = Math.Max(existing.OutputTokens, outputTokens);
                existing.AudioInputTokens = Math.Max(existing.AudioInputTokens, audioInputTokens);
                existing.CachedAudioInputTokens = Math.Max(existing.CachedAudioInputTokens, cachedAudioInputTokens);
                existing.AudioOutputTokens = Math.Max(existing.AudioOutputTokens, audioOutputTokens);
                existing.TextInputTokens = Math.Max(existing.TextInputTokens, textInputTokens);
                existing.CachedTextInputTokens = Math.Max(existing.CachedTextInputTokens, cachedTextInputTokens);
                existing.TextOutputTokens = Math.Max(existing.TextOutputTokens, textOutputTokens);
                existing.CachedInputTokens = Math.Max(
                    existing.CachedInputTokens, cachedAudioInputTokens + cachedTextInputTokens);
                await _dbContext.SaveChangesAsync(cancellationToken);
                return;
            }
        }

        AddUsage(personId, documentId, sectionId, sessionId, "Voice", modelName, stepType,
            inputTokens, outputTokens, durationSeconds,
            voiceCallId: voiceCallId,
            audioInputTokens: audioInputTokens,
            cachedAudioInputTokens: cachedAudioInputTokens,
            audioOutputTokens: audioOutputTokens,
            textInputTokens: textInputTokens,
            cachedTextInputTokens: cachedTextInputTokens,
            textOutputTokens: textOutputTokens,
            transcriptionModel: transcriptionModel);

        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Logs one text "Q&A with Professor" turn — real token counts
    /// read straight from the Agent's own response.Usage.</summary>
    public async Task RecordTextUsageAsync(
        Guid? personId,
        Guid? documentId,
        Guid? sectionId,
        Guid? sessionId,
        string? modelName,
        int inputTokens,
        int outputTokens,
        CancellationToken cancellationToken,
        string? stepType = null,
        string? questionText = null,
        string? responseText = null,
        int? questionTextTokens = null,
        int? responseTextTokens = null,
        int? reasoningOutputTokens = null,
        int cachedInputTokens = 0,
        string channel = "Text")
    {
        AddUsage(personId, documentId, sectionId, sessionId, channel, modelName, stepType,
            inputTokens, outputTokens, 0, questionText: questionText, responseText: responseText,
            questionTextTokens: questionTextTokens, responseTextTokens: responseTextTokens,
            reasoningOutputTokens: reasoningOutputTokens, cachedInputTokens: cachedInputTokens);

        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task RecordPracticeEvidenceSubmittedAsync(
        Guid personId,
        Guid documentId,
        Guid sectionId,
        Guid practiceId,
        string evidenceText,
        CancellationToken cancellationToken)
    {
        AddUsage(
            personId, documentId, sectionId, null, "Evidence", "transport",
            "Practice", 0, 0, 0, questionText: evidenceText,
            reasoningOutputTokens: 0);
        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task RecordTextToSpeechUsageAsync(
        Guid? personId,
        Guid? documentId,
        Guid? sectionId,
        Guid? sessionId,
        string? voiceName,
        int characterCount,
        CancellationToken cancellationToken,
        string? stepType = "Production")
    {
        ArgumentOutOfRangeException.ThrowIfNegative(characterCount);
        if (characterCount == 0) return;

        AddUsage(personId, documentId, sectionId, sessionId, "TextToSpeech", voiceName, stepType,
            0, 0, 0, characterCount);

        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task RecordImageUsageAsync(
        Guid personId,
        Guid documentId,
        Guid sectionId,
        string? modelName,
        CancellationToken cancellationToken)
    {
        AddUsage(personId, documentId, sectionId, null, "Image", modelName, "Practice",
            0, 0, 0, characterCount: 1);
        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Append-only ledger: simultaneous calls cannot overwrite an
    /// accumulated total, and each event retains its own engram and step.</summary>
    private void AddUsage(
        Guid? personId,
        Guid? documentId,
        Guid? sectionId,
        Guid? sessionId,
        string channel,
        string? modelName,
        string? stepType, int inputTokens, int outputTokens, int durationSeconds, int characterCount = 0,
        string? questionText = null, string? responseText = null, int? questionTextTokens = null,
        int? responseTextTokens = null, int? reasoningOutputTokens = null, int cachedInputTokens = 0,
        string? voiceCallId = null, int audioInputTokens = 0, int audioOutputTokens = 0,
        int cachedAudioInputTokens = 0, int textInputTokens = 0, int textOutputTokens = 0,
        int cachedTextInputTokens = 0, string? transcriptionModel = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(inputTokens);
        ArgumentOutOfRangeException.ThrowIfNegative(outputTokens);
        ArgumentOutOfRangeException.ThrowIfNegative(durationSeconds);
        ArgumentOutOfRangeException.ThrowIfNegative(cachedInputTokens);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(cachedInputTokens, inputTokens);
        var usage = new StructuredLearningEngramRuntimeUsage
        {
            PersonId = personId,
            StructuredLearningDocumentId = documentId,
            StructuredLearningDocumentSectionId = sectionId,
            StructuredLearningEngramSessionId = sessionId,
            VoiceCallId = voiceCallId,
            Channel = channel,
            ModelName = modelName,
            StepType = stepType,
            QuestionText = questionText,
            ResponseText = responseText,
            QuestionTextTokens = questionTextTokens,
            ResponseTextTokens = responseTextTokens,
            ReasoningOutputTokens = reasoningOutputTokens,
            InputTokens = inputTokens,
            OutputTokens = outputTokens,
            AudioInputTokens = audioInputTokens,
            CachedAudioInputTokens = cachedAudioInputTokens,
            AudioOutputTokens = audioOutputTokens,
            TextInputTokens = textInputTokens,
            CachedTextInputTokens = cachedTextInputTokens,
            TextOutputTokens = textOutputTokens,
            CachedInputTokens = cachedInputTokens + cachedAudioInputTokens + cachedTextInputTokens,
            TranscriptionModel = transcriptionModel,
            CharacterCount = characterCount,
            DurationSeconds = durationSeconds,
            CreatedDate = DateTime.UtcNow,
        };
        _dbContext.StructuredLearningEngramRuntimeUsages.Add(usage);
    }

    /// <summary>Rolls up estimated cost for any combination of scope
    /// filters — pass only the ones you want to narrow by (e.g. just
    /// sectionId for one engram, just tenantId for a whole tenant).
    /// tenantId is resolved via a join to Person (same approach as
    /// TenantBuddyUsageService — TenantId is never duplicated onto the
    /// usage row itself).</summary>
    public async Task<StructuredLearningEngramUsageSummaryResponse> GetSummaryAsync(
        Guid? tenantId = null,
        Guid? personId = null,
        Guid? documentId = null,
        Guid? sectionId = null,
        CancellationToken cancellationToken = default)
    {
        var query = _dbContext.StructuredLearningEngramRuntimeUsages.AsNoTracking().AsQueryable();

        if (tenantId.HasValue)
        {
            query = query.Where(u => _dbContext.People.Any(p => p.PersonId == u.PersonId && p.TenantId == tenantId.Value));
        }
        if (personId.HasValue) query = query.Where(u => u.PersonId == personId.Value);
        if (documentId.HasValue) query = query.Where(u => u.StructuredLearningDocumentId == documentId.Value);
        if (sectionId.HasValue) query = query.Where(u => u.StructuredLearningDocumentSectionId == sectionId.Value);

        var rows = await query.ToListAsync(cancellationToken);

        var voiceRows = rows.Where(r => r.Channel == "Voice").ToList();
        var textRows = rows.Where(r => r.Channel == "Text").ToList();
        var speechRows = rows.Where(r => r.Channel == "TextToSpeech").ToList();
        var imageRows = rows.Where(r => r.Channel == "Image").ToList();

        var perMinuteRate = ReadDecimal("AgentPricing:RealtimePerMinuteUsd", DefaultRealtimePerMinuteUsd);
        var voiceTotalSeconds = voiceRows.Sum(r => r.DurationSeconds);
        var voiceCost = Math.Round(voiceRows.Sum(row =>
        {
            var hasDetailedTokens = row.AudioInputTokens > 0 || row.AudioOutputTokens > 0
                || row.TextInputTokens > 0 || row.TextOutputTokens > 0;
            if (!hasDetailedTokens)
            {
                return row.DurationSeconds / 60m * perMinuteRate;
            }

            var model = string.IsNullOrWhiteSpace(row.ModelName) ? "gpt-realtime-mini" : row.ModelName;
            var prefix = $"AgentPricing:Models:{model}";
            return (row.AudioInputTokens - row.CachedAudioInputTokens) / 1_000_000m
                    * ReadDecimal($"{prefix}:AudioInputPerMillionTokens", 10.00m)
                + row.CachedAudioInputTokens / 1_000_000m
                    * ReadDecimal($"{prefix}:CachedAudioInputPerMillionTokens", 0.30m)
                + row.AudioOutputTokens / 1_000_000m
                    * ReadDecimal($"{prefix}:AudioOutputPerMillionTokens", 20.00m)
                + (row.TextInputTokens - row.CachedTextInputTokens) / 1_000_000m
                    * ReadDecimal($"{prefix}:TextInputPerMillionTokens", 0.60m)
                + row.CachedTextInputTokens / 1_000_000m
                    * ReadDecimal($"{prefix}:CachedTextInputPerMillionTokens", 0.06m)
                + row.TextOutputTokens / 1_000_000m
                    * ReadDecimal($"{prefix}:TextOutputPerMillionTokens", 2.40m)
                + row.DurationSeconds / 60m
                    * ReadDecimal("AgentPricing:Whisper1PerMinuteUsd", 0.006m);
        }), 4);

        var textUsage = textRows
            .Select(r => new AgentTokenUsage
            {
                AgentName = "StructuredLearningQaProfessorAgent",
                ModelName = r.ModelName ?? string.Empty,
                InputTokens = r.InputTokens,
                OutputTokens = r.OutputTokens,
            })
            .ToList();
        var textEstimate = TokenCostEstimator.Estimate(textUsage, illustrationsGeneratedCount: 0, _configuration);
        var speechRate = ReadDecimal("AgentPricing:AzureSpeechNeuralPerMillionCharactersUsd", DefaultAzureSpeechNeuralPerMillionCharactersUsd);
        var speechCost = Math.Round(speechRows.Sum(r => (decimal)r.CharacterCount) / 1_000_000m * speechRate, 4);
        var imageCost = Math.Round(
            imageRows.Sum(r => Math.Max(1, r.CharacterCount))
            * ReadDecimal("AgentPricing:PerImage", 0.04m), 4);

        var practiceQuery = _dbContext.StructuredLearningWorkplacePractices.AsNoTracking().AsQueryable();
        if (tenantId.HasValue)
        {
            practiceQuery = practiceQuery.Where(p =>
                _dbContext.People.Any(person => person.PersonId == p.PersonId && person.TenantId == tenantId.Value));
        }
        if (personId.HasValue) practiceQuery = practiceQuery.Where(p => p.PersonId == personId.Value);
        if (documentId.HasValue) practiceQuery = practiceQuery.Where(p => p.Section.StructuredLearningDocumentId == documentId.Value);
        if (sectionId.HasValue) practiceQuery = practiceQuery.Where(p => p.StructuredLearningDocumentSectionId == sectionId.Value);
        var practiceCases = await practiceQuery
            .Select(p => new
            {
                p.StructuredLearningWorkplacePracticeId,
                p.HasVisualAidImage,
                AttemptCount = p.Attempts.Count
            })
            .ToListAsync(cancellationToken);
        var imageCount = Math.Max(
            practiceCases.Count(p => p.HasVisualAidImage),
            imageRows.Sum(r => Math.Max(1, r.CharacterCount)));
        imageCost = Math.Round(imageCount * ReadDecimal("AgentPricing:PerImage", 0.04m), 4);

        return new StructuredLearningEngramUsageSummaryResponse
        {
            VoiceSessionCount = voiceRows.Count(r => r.DurationSeconds > 0),
            VoiceTotalDurationSeconds = voiceTotalSeconds,
            VoiceEstimatedCostUsd = voiceCost,
            TextTurnCount = textRows.Count,
            TextInputTokens = textRows.Sum(r => (long)r.InputTokens),
            TextOutputTokens = textRows.Sum(r => (long)r.OutputTokens),
            TextEstimatedCostUsd = textEstimate.TotalCostUsd,
            TextToSpeechCharacterCount = speechRows.Sum(r => (long)r.CharacterCount),
            TextToSpeechEstimatedCostUsd = speechCost,
            ImageCount = imageCount,
            ImageEstimatedCostUsd = imageCost,
            PracticeCaseCount = practiceCases.Count,
            PracticeAttemptCount = practiceCases.Sum(p => p.AttemptCount),
            TotalEstimatedCostUsd = Math.Round(voiceCost + textEstimate.TotalCostUsd + speechCost + imageCost, 4),
        };
    }

    private decimal ReadDecimal(string key, decimal fallback)
    {
        var raw = _configuration[key];
        return decimal.TryParse(raw, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var value)
            ? value
            : fallback;
    }
}
