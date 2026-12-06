using HumanOS.Contracts.Studio;
using HumanOS.Agents.Studio;
using HumanOS.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace HumanOS.Services;

/// <summary>Computes the quick "engrams / chapters / facts" counts for a
/// Structured Learning Document's detail page (2026-10-01) — see
/// <see cref="StructuredLearningCourseSummaryResponse"/> doc comment.</summary>
public sealed class StructuredLearningCourseSummaryService
{
    private readonly HumanOsDbContext _dbContext;
    private readonly IConfiguration _configuration;

    public StructuredLearningCourseSummaryService(HumanOsDbContext dbContext, IConfiguration configuration)
    {
        _dbContext = dbContext;
        _configuration = configuration;
    }

    public async Task<StructuredLearningCourseSummaryResponse?> GetSummaryAsync(
        Guid documentId, CancellationToken cancellationToken)
    {
        var documentExists = await _dbContext.StructuredLearningDocuments
            .AnyAsync(d => d.StructuredLearningDocumentId == documentId, cancellationToken);
        if (!documentExists)
        {
            return null;
        }

        var sections = await _dbContext.StructuredLearningDocumentSections
            .Where(s => s.StructuredLearningDocumentId == documentId)
            .OrderBy(s => s.SortOrder)
            .Select(s => new
            {
                s.StructuredLearningDocumentSectionId,
                s.ChapterTitle,
                s.SubchapterTitle,
                s.SortOrder,
            })
            .ToListAsync(cancellationToken);
        var sectionIds = sections.Select(s => s.StructuredLearningDocumentSectionId).ToList();

        var chaptersCount = await _dbContext.StructuredLearningDocumentSections
            .Where(s => s.StructuredLearningDocumentId == documentId)
            .Select(s => s.ChapterTitle)
            .Distinct()
            .CountAsync(cancellationToken);

        var factsCount = await _dbContext.StructuredLearningKnowledgeFacts
            .CountAsync(f => sectionIds.Contains(f.EngramId), cancellationToken);

        var usageRows = await _dbContext.StructuredLearningEngramRuntimeUsages
            .AsNoTracking()
            .Where(u => u.StructuredLearningDocumentId == documentId
                || (u.StructuredLearningDocumentSectionId.HasValue
                    && sectionIds.Contains(u.StructuredLearningDocumentSectionId.Value)))
            .ToListAsync(cancellationToken);

        var engramUsage = sections.Select(section =>
        {
            var rows = usageRows
                .Where(u => u.StructuredLearningDocumentSectionId == section.StructuredLearningDocumentSectionId)
                .ToList();
            return BuildEngramUsage(
                section.StructuredLearningDocumentSectionId,
                section.ChapterTitle,
                section.SubchapterTitle,
                section.SortOrder,
                rows);
        }).ToList();
        var totals = new StructuredLearningCourseUsageTotals
        {
            SessionsCount = usageRows
                .Where(u => u.StructuredLearningEngramSessionId.HasValue)
                .Select(u => u.StructuredLearningEngramSessionId)
                .Distinct()
                .Count(),
            TextCalls = engramUsage.Sum(x => x.TextCalls),
            VoiceSessions = engramUsage.Sum(x => x.VoiceSessions),
            TextToSpeechCalls = engramUsage.Sum(x => x.TextToSpeechCalls),
            TextInputTokens = engramUsage.Sum(x => x.TextInputTokens),
            CachedTextInputTokens = engramUsage.Sum(x => x.CachedTextInputTokens),
            TextOutputTokens = engramUsage.Sum(x => x.TextOutputTokens),
            AudioInputTokens = engramUsage.Sum(x => x.AudioInputTokens),
            CachedAudioInputTokens = engramUsage.Sum(x => x.CachedAudioInputTokens),
            AudioOutputTokens = engramUsage.Sum(x => x.AudioOutputTokens),
            VoiceContextTextInputTokens = engramUsage.Sum(x => x.VoiceContextTextInputTokens),
            VoiceContextTextOutputTokens = engramUsage.Sum(x => x.VoiceContextTextOutputTokens),
            AudioCharacters = engramUsage.Sum(x => x.AudioCharacters),
            VoiceDurationSeconds = engramUsage.Sum(x => x.VoiceDurationSeconds),
            EstimatedCostUsd = engramUsage.Sum(x => x.EstimatedCostUsd),
        };

        return new StructuredLearningCourseSummaryResponse
        {
            StructuredLearningDocumentId = documentId,
            EngramsCount = sectionIds.Count,
            ChaptersCount = chaptersCount,
            FactsCount = factsCount,
            EngramUsage = engramUsage,
            UsageTotals = totals,
        };
    }

    private StructuredLearningCourseEngramCostSummary BuildEngramUsage(
        Guid sectionId, string chapterTitle, string subchapterTitle, int sortOrder,
        List<HumanOS.Models.Capabilities.Studio.StructuredLearningEngramRuntimeUsage> rows)
    {
        var textRows = rows.Where(r => r.Channel == "Text").ToList();
        var voiceRows = rows.Where(r => r.Channel == "Voice").ToList();
        var speechRows = rows.Where(r => r.Channel == "TextToSpeech").ToList();
        var textCost = TokenCostEstimator.Estimate(
            textRows.Select(r => new AgentTokenUsage
            {
                AgentName = "StructuredLearningRuntime",
                ModelName = r.ModelName ?? string.Empty,
                InputTokens = r.InputTokens,
                CachedInputTokens = r.CachedInputTokens,
                OutputTokens = r.OutputTokens,
            }).ToList(),
            0,
            _configuration).TotalCostUsd;
        var ttsCost = speechRows.Sum(r => r.CharacterCount) / 1_000_000m
            * ReadRate("AgentPricing:AzureSpeechNeuralPerMillionCharactersUsd", 16.00m);
        var realtimeCost = voiceRows.Sum(r =>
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

        return new StructuredLearningCourseEngramCostSummary
        {
            StructuredLearningDocumentSectionId = sectionId,
            ChapterTitle = chapterTitle,
            SubchapterTitle = subchapterTitle,
            SortOrder = sortOrder,
            SessionsCount = rows.Where(r => r.StructuredLearningEngramSessionId.HasValue)
                .Select(r => r.StructuredLearningEngramSessionId).Distinct().Count(),
            TextCalls = textRows.Count,
            VoiceSessions = voiceRows.Count,
            TextToSpeechCalls = speechRows.Count,
            TextInputTokens = textRows.Sum(r => (long)r.InputTokens),
            CachedTextInputTokens = textRows.Sum(r => (long)r.CachedInputTokens),
            TextOutputTokens = textRows.Sum(r => (long)r.OutputTokens),
            AudioInputTokens = voiceRows.Sum(r => (long)r.AudioInputTokens),
            CachedAudioInputTokens = voiceRows.Sum(r => (long)r.CachedAudioInputTokens),
            AudioOutputTokens = voiceRows.Sum(r => (long)r.AudioOutputTokens),
            VoiceContextTextInputTokens = voiceRows.Sum(r => (long)r.TextInputTokens),
            VoiceContextTextOutputTokens = voiceRows.Sum(r => (long)r.TextOutputTokens),
            AudioCharacters = speechRows.Sum(r => (long)r.CharacterCount),
            VoiceDurationSeconds = voiceRows.Sum(r => r.DurationSeconds),
            EstimatedCostUsd = textCost + realtimeCost + ttsCost,
        };
    }

    private decimal ReadRate(string key, decimal fallback) =>
        decimal.TryParse(_configuration[key], System.Globalization.NumberStyles.Number,
            System.Globalization.CultureInfo.InvariantCulture, out var value) ? value : fallback;
}
