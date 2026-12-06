using System.Text;
using Azure.AI.OpenAI;
using Azure.Identity;
using HumanOS.Contracts.Studio;
using Microsoft.Agents.AI;
using Microsoft.Extensions.Configuration;
using OpenAI.Chat;

namespace HumanOS.Agents.Studio;

/// <summary>
/// "Improve with AI" — Improve Agent (2026-11-24). Rewrites the learner's LAST submitted attempt
/// into a stronger draft, guided by that attempt's own feedback (criteria results, improvement
/// areas, suggested next attempt). The result is ALWAYS an editable draft the learner reviews
/// before resubmitting — this agent never grades and never auto-submits anything.
/// </summary>
public sealed class StructuredLearningWorkplacePracticeImproveAgent
{
    internal const string Instructions = """
        You rewrite ONE learner's previous practice submission into a STRONGER draft, using the
        feedback already given on that submission as your guide. This is a coaching DRAFT, not a
        final answer — the learner will review and edit it before submitting again.

        CRITICAL RULES:
        - Preserve the learner's own voice, structure, and any facts/numbers they stated — only
          address the specific gaps named in the feedback (ImprovementAreas, SuggestedNextAttempt,
          and any criterion marked PartiallyDemonstrated/NotDemonstrated/InsufficientEvidence).
        - Never invent company-specific facts, metrics, or figures the learner did not provide.
        - Keep the same evidence modality/format (plain text memo stays a memo, code stays code) and
          respect the original word/length constraints noted in Instructions/Constraints.
        - Do not pad the draft with generic filler — every change must map to a specific gap in the
          feedback.
        - ChangesMade must be 1-4 short bullets, each naming the specific gap that was addressed.
        - LANGUAGE: match TargetLanguage for all prose.
        """;

    private readonly AIAgent? _agent;
    private readonly string _deploymentName;

    public StructuredLearningWorkplacePracticeImproveAgent(IConfiguration configuration)
    {
        var endpoint = configuration["AzureOpenAIEndpoint"];
        var deploymentName = configuration["AzureOpenAIDeploymentName"];
        var apiKey = configuration["AzureOpenAIApiKey"];
        _deploymentName = deploymentName ?? string.Empty;

        if (string.IsNullOrWhiteSpace(endpoint) || string.IsNullOrWhiteSpace(deploymentName))
        {
            _agent = null;
            return;
        }

        AzureOpenAIClient client = string.IsNullOrWhiteSpace(apiKey)
            ? new AzureOpenAIClient(new Uri(endpoint), new DefaultAzureCredential())
            : new AzureOpenAIClient(new Uri(endpoint), new System.ClientModel.ApiKeyCredential(apiKey));

        _agent = client
            .GetChatClient(deploymentName)
            .AsAIAgent(instructions: Instructions, name: "StructuredLearningWorkplacePracticeImproveAgent");
    }

    public bool IsConfigured => _agent is not null;

    public async Task<AgentResultWithUsage<StructuredLearningWorkplacePracticeImprovedDraftResponse>> ImproveAsync(
        string practiceTitle,
        string instructions,
        List<string> constraints,
        string evidenceModality,
        string previousSubmission,
        StructuredLearningWorkplacePracticeFeedbackResult previousFeedback,
        string targetLanguage,
        CancellationToken cancellationToken = default)
    {
        if (_agent is null)
        {
            throw new InvalidOperationException("StructuredLearningWorkplacePracticeImproveAgent is not configured.");
        }

        var prompt = BuildPrompt(practiceTitle, instructions, constraints, evidenceModality, previousSubmission, previousFeedback, targetLanguage);
        var response = await _agent.RunAsync<StructuredLearningWorkplacePracticeImprovedDraftResponse>(prompt, cancellationToken: cancellationToken);
        var usage = response.Usage;
        return new AgentResultWithUsage<StructuredLearningWorkplacePracticeImprovedDraftResponse>(
            response.Result,
            new AgentTokenUsage
            {
                AgentName = nameof(StructuredLearningWorkplacePracticeImproveAgent),
                ModuleId = "Practice",
                ModelName = _deploymentName,
                InputTokens = (int)(usage?.InputTokenCount ?? 0),
                OutputTokens = (int)(usage?.OutputTokenCount ?? 0),
                CachedInputTokens = (int)(usage?.CachedInputTokenCount ?? 0),
            });
    }

    private static string BuildPrompt(
        string practiceTitle,
        string instructions,
        List<string> constraints,
        string evidenceModality,
        string previousSubmission,
        StructuredLearningWorkplacePracticeFeedbackResult previousFeedback,
        string targetLanguage)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"PracticeTitle: {practiceTitle}");
        sb.AppendLine($"Instructions: {instructions}");
        if (constraints.Count > 0)
        {
            sb.AppendLine("Constraints:");
            foreach (var c in constraints) sb.AppendLine($"- {c}");
        }
        sb.AppendLine($"EvidenceModality: {evidenceModality}");
        sb.AppendLine($"TargetLanguage: {targetLanguage}");
        sb.AppendLine();
        sb.AppendLine("PreviousSubmission:");
        sb.AppendLine(previousSubmission);
        sb.AppendLine();
        sb.AppendLine($"OverallFeedback: {previousFeedback.OverallFeedback}");
        sb.AppendLine("ImprovementAreas:");
        foreach (var a in previousFeedback.ImprovementAreas) sb.AppendLine($"- {a}");
        sb.AppendLine($"SuggestedNextAttempt: {previousFeedback.SuggestedNextAttempt}");
        sb.AppendLine("CriteriaNeedingWork:");
        foreach (var c in previousFeedback.CriteriaResults.Where(r =>
            r.Status is StructuredLearningWorkplacePracticeCriterionStatus.PartiallyDemonstrated
                or StructuredLearningWorkplacePracticeCriterionStatus.NotDemonstrated
                or StructuredLearningWorkplacePracticeCriterionStatus.InsufficientEvidence))
        {
            sb.AppendLine($"- {c.CriterionId}: {c.ImprovementFeedback}");
        }
        return sb.ToString();
    }
}
