using System.Text;
using System.Text.Json;
using HumanOS.Agents.Studio;
using HumanOS.Data;
using Microsoft.EntityFrameworkCore;

namespace HumanOS.Services;

/// <summary>Student question + running history for one "Ask about this image"
/// chat turn — mirrors <see cref="StructuredLearningQaChatHistoryEntry"/>,
/// kept as its own type since this chat is scoped to an illustration, not a
/// section step.</summary>
public sealed class ImageQaChatHistoryEntry
{
    /// <summary>"Student" or "Professor".</summary>
    public string Role { get; set; } = string.Empty;

    public string Text { get; set; } = string.Empty;
}

/// <summary>
/// Orchestrates one turn of the "Ask about this image" chat (2026-11-13) —
/// sits next to an attached image's thumbnail once it's been explained by AI
/// (see StructuredLearningIllustration.IsExplainedByAi), letting a student
/// ask follow-up questions about THAT image specifically. Grounds the
/// <see cref="ImageQaProfessorAgent"/> in the image's own AI explanation +
/// citations (the only source of truth about what it shows) plus the full
/// Engram text as secondary supporting context, so the agent can connect the
/// image to the lesson without inventing visual details. Stateless — the
/// caller resends the running conversation each turn, same convention as
/// <see cref="StructuredLearningQaProfessorChatService"/>.
/// </summary>
public sealed class StructuredLearningImageQaChatService
{
    private readonly HumanOsDbContext _dbContext;
    private readonly ImageQaProfessorAgent _agent;
    private readonly StructuredLearningEngramUsageService _usageService;

    public StructuredLearningImageQaChatService(
        HumanOsDbContext dbContext,
        ImageQaProfessorAgent agent,
        StructuredLearningEngramUsageService usageService)
    {
        _dbContext = dbContext;
        _agent = agent;
        _usageService = usageService;
    }

    public bool IsConfigured => _agent.IsConfigured;

    public async Task<string> AskAsync(
        Guid structuredLearningIllustrationId,
        Guid? personId,
        string message,
        IReadOnlyList<ImageQaChatHistoryEntry> history,
        CancellationToken cancellationToken,
        Guid? engramSessionId = null)
    {
        var illustration = await _dbContext.StructuredLearningIllustrations
            .AsNoTracking()
            .FirstOrDefaultAsync(i => i.StructuredLearningIllustrationId == structuredLearningIllustrationId, cancellationToken);

        if (illustration is null)
        {
            throw new KeyNotFoundException("No StructuredLearningIllustration was found with that id.");
        }

        if (!illustration.IsExplainedByAi || string.IsNullOrWhiteSpace(illustration.AiExplanationText))
        {
            throw new InvalidOperationException(
                "This image hasn't been explained by AI yet — use 'Explain with AI' first so there's grounding for questions about it.");
        }

        var section = await _dbContext.StructuredLearningDocumentSections
            .AsNoTracking()
            .Include(s => s.Document)
            .FirstOrDefaultAsync(s => s.StructuredLearningDocumentSectionId == illustration.StructuredLearningDocumentSectionId, cancellationToken);

        if (section is null)
        {
            throw new KeyNotFoundException("No StructuredLearningDocumentSection was found for this image.");
        }

        List<string> citations = [];
        if (!string.IsNullOrWhiteSpace(illustration.AiExplanationCitationsJson))
        {
            try
            {
                citations = JsonSerializer.Deserialize<List<string>>(illustration.AiExplanationCitationsJson) ?? [];
            }
            catch (JsonException)
            {
                citations = [];
            }
        }

        var prompt = BuildPrompt(illustration.AiExplanationText!, citations, section, history, message);
        var answer = await _agent.AnswerAsync(prompt, cancellationToken);

        await _usageService.RecordTextUsageAsync(
            personId,
            section.StructuredLearningDocumentId,
            section.StructuredLearningDocumentSectionId,
            engramSessionId,
            answer.ModelName,
            answer.InputTokens,
            answer.OutputTokens,
            cancellationToken,
            stepType: "ImageQa",
            questionText: message,
            responseText: answer.Text);

        return answer.Text;
    }

    private static string BuildPrompt(
        string imageExplanationText,
        IReadOnlyList<string> citations,
        Models.Capabilities.Studio.StructuredLearningDocumentSection section,
        IReadOnlyList<ImageQaChatHistoryEntry> history,
        string message)
    {
        var sb = new StringBuilder();

        sb.AppendLine($"=== IMAGE INFO ({section.ChapterTitle} -> {section.SubchapterTitle}) — your only source of truth about the image ===");
        sb.AppendLine(imageExplanationText);
        if (citations.Count > 0)
        {
            sb.AppendLine("Citations used to enrich this explanation:");
            foreach (var url in citations)
            {
                sb.AppendLine($"- {url}");
            }
        }
        sb.AppendLine();

        sb.AppendLine("=== FULL ENGRAM TEXT (secondary context only — the lesson this image belongs to) ===");
        if (!string.IsNullOrWhiteSpace(section.Document?.DocumentName))
        {
            sb.AppendLine($"Course: {section.Document!.DocumentName}");
        }
        sb.AppendLine(section.Text);
        sb.AppendLine();

        if (history.Count > 0)
        {
            sb.AppendLine("=== CONVERSATION SO FAR ===");
            foreach (var turn in history)
            {
                sb.AppendLine($"{turn.Role}: {turn.Text}");
            }
            sb.AppendLine();
        }

        sb.AppendLine("=== STUDENT'S NEW QUESTION ===");
        sb.AppendLine(message);

        return sb.ToString();
    }
}
