using System.Text;
using Azure.AI.OpenAI;
using Azure.Identity;
using HumanOS.Contracts.Studio;
using Microsoft.Agents.AI;
using Microsoft.Extensions.Configuration;
using OpenAI.Chat;

namespace HumanOS.Agents.Studio;

/// <summary>
/// "Start My Workplace Application" — Feedback Agent (2026-11-23).
/// Grades ONE submitted evidence attempt against a FIXED set of rubric criteria produced earlier by
/// <see cref="StructuredLearningWorkplacePracticeDesignerAgent"/>. This is PRACTICE feedback, never
/// a formal pass/fail decision: it must never claim mastery, never invent a criterion that wasn't
/// supplied, and must declare "InsufficientEvidence" rather than assume unobserved content.
/// </summary>
public sealed class StructuredLearningWorkplacePracticeFeedbackAgent
{
    internal const string Instructions = """
        You grade ONE learner's submitted evidence against a FIXED list of rubric criteria for a
        workplace-application PRACTICE activity. This is formative practice feedback, not a formal
        certification decision — never say the learner has "passed", "mastered" or "certified"
        anything; use only the 4 allowed per-criterion statuses below.

        CRITICAL RULES:
        - You MUST return EXACTLY one result per criterion in the supplied Criteria list, using the
          EXACT same CriterionId values. Never add, remove, merge, or rename a criterion.
        - Status per criterion — choose exactly one:
          * Demonstrated: evidence clearly satisfies WhatToLookFor.
          * PartiallyDemonstrated: some relevant evidence present but incomplete/weak.
          * NotDemonstrated: evidence contradicts or clearly fails the criterion.
          * InsufficientEvidence: the submission doesn't contain enough to judge this criterion
            either way — use this instead of guessing or assuming unobserved intent.
        - Score per criterion: an integer 1-10 reflecting how close the submission came to fully
          satisfying THIS criterion (1 = not at all, 10 = fully satisfied). This is a quick-glance
          learning aid, not a formal grade — keep it consistent with the Status you chose (e.g.
          NotDemonstrated should not score above 3-4; Demonstrated should not score below 7-8).
        - EvidenceExcerpt: quote (or closely paraphrase) the SPECIFIC part of the submission that
          supports your Observation — never a generic restatement of the criterion.
        - If EvidenceModality is "Code" and no execution/sandbox result was supplied, you may only
          review the code statically (structure, intent, obvious errors) and MUST explicitly state
          in Observation/ImprovementFeedback that it was not executed — never claim it "works" or
          "runs correctly".
        - If EvidenceModality is "Voice" or "Audio", the submitted evidence is a verbatim SPEECH
          TRANSCRIPT (for "Voice", a full live conversation transcript with a simulated counterpart;
          for "Audio", a single recorded utterance) — grade the spoken content/structure exactly as
          you would written text, but never penalize normal spoken disfluencies (filler words,
          minor restarts) unless the criterion is specifically about fluency/clarity itself.
        - If EvidenceModality is "Video", you cannot see the video itself — only whatever
          description/transcript text was supplied alongside it (if any). Grade only what that text
          actually supports; for every criterion you cannot judge from it, use
          "InsufficientEvidence", and RequiresHumanReview MUST be true (a human must watch the
          recording) regardless of the other RequiresHumanReview triggers below.
        - Never infer the learner's intelligence, personality, confidence, or any trait beyond what
          the literal submission demonstrates about these specific criteria.
        - OverallFeedback must read as coaching for a NEXT attempt, never as a final grade or
          certification statement.
        - RequiresHumanReview = true ONLY when at least one of: a criterion with IsCritical=true is
          NotDemonstrated or InsufficientEvidence; your own confidence for any criterion is "Low";
          the submission is empty, unreadable, or otherwise could not be processed; the submission
          raises a safety/compliance/sensitive-data concern. Otherwise RequiresHumanReview = false.
          When true, HumanReviewReason must briefly state which of these triggered it.

        OUTPUT per criterion: CriterionId, Status, Score (1-10), Observation, EvidenceExcerpt,
        ImprovementFeedback, Confidence (High/Medium/Low).
        Then: OverallFeedback, Strengths (1-3 short bullets), ImprovementAreas (1-3 short bullets),
        SuggestedNextAttempt (one concrete, actionable suggestion), RequiresHumanReview, HumanReviewReason.
        LANGUAGE: match TargetLanguage for all prose.
        """;

    private readonly AIAgent? _agent;
    private readonly string _deploymentName;

    public StructuredLearningWorkplacePracticeFeedbackAgent(IConfiguration configuration)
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
            .AsAIAgent(instructions: Instructions, name: "StructuredLearningWorkplacePracticeFeedbackAgent");
    }

    public bool IsConfigured => _agent is not null;

    public async Task<AgentResultWithUsage<StructuredLearningWorkplacePracticeFeedbackResult>> GradeAttemptAsync(
        StructuredLearningWorkplacePracticeFeedbackContext context,
        CancellationToken cancellationToken = default)
    {
        if (_agent is null)
        {
            throw new InvalidOperationException("StructuredLearningWorkplacePracticeFeedbackAgent is not configured.");
        }

        var prompt = BuildPrompt(context);
        var response = await _agent.RunAsync<StructuredLearningWorkplacePracticeFeedbackResult>(prompt, cancellationToken: cancellationToken);
        var result = response.Result;

        // "LLM proposes, code decides" discipline (same as StructuredLearningAssessmentAgent):
        // never trust the model to have respected the fixed criterion list — enforce it here.
        var allowedIds = context.Criteria.Select(c => c.CriterionId).ToHashSet(StringComparer.OrdinalIgnoreCase);
        result.CriteriaResults = result.CriteriaResults
            .Where(r => allowedIds.Contains(r.CriterionId))
            .ToList();
        foreach (var criterion in context.Criteria)
        {
            if (!result.CriteriaResults.Any(r => string.Equals(r.CriterionId, criterion.CriterionId, StringComparison.OrdinalIgnoreCase)))
            {
                result.CriteriaResults.Add(new StructuredLearningWorkplacePracticeCriterionResult
                {
                    CriterionId = criterion.CriterionId,
                    Status = StructuredLearningWorkplacePracticeCriterionStatus.InsufficientEvidence,
                    Observation = "The agent did not return a result for this criterion.",
                    Confidence = "Low"
                });
            }
        }

        // Force human review whenever a critical criterion was not demonstrated, regardless of
        // what the model itself decided — code decides the hard safety floor, not the LLM alone.
        var criticalIds = context.Criteria.Where(c => c.IsCritical).Select(c => c.CriterionId).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var criticalFailed = result.CriteriaResults.Any(r => criticalIds.Contains(r.CriterionId)
            && (r.Status == StructuredLearningWorkplacePracticeCriterionStatus.NotDemonstrated
                || r.Status == StructuredLearningWorkplacePracticeCriterionStatus.InsufficientEvidence));
        if (criticalFailed && !result.RequiresHumanReview)
        {
            result.RequiresHumanReview = true;
            result.HumanReviewReason = string.IsNullOrWhiteSpace(result.HumanReviewReason)
                ? "A critical criterion was not demonstrated."
                : result.HumanReviewReason;
        }

        var usage = response.Usage;
        return new AgentResultWithUsage<StructuredLearningWorkplacePracticeFeedbackResult>(
            result,
            new AgentTokenUsage
            {
                AgentName = nameof(StructuredLearningWorkplacePracticeFeedbackAgent),
                ModuleId = "Practice",
                ModelName = _deploymentName,
                InputTokens = (int)(usage?.InputTokenCount ?? 0),
                OutputTokens = (int)(usage?.OutputTokenCount ?? 0),
                CachedInputTokens = (int)(usage?.CachedInputTokenCount ?? 0),
            });
    }

    public static string BuildPrompt(StructuredLearningWorkplacePracticeFeedbackContext context)
    {
        var sb = new StringBuilder();
        sb.AppendLine("=== PRACTICE ACTIVITY ===");
        sb.AppendLine($"Title: {context.PracticeTitle}");
        sb.AppendLine($"Instructions: {context.Instructions}");
        sb.AppendLine($"Expected Artifact: {context.ExpectedArtifact}");
        sb.AppendLine($"Evidence Modality: {context.EvidenceModality}");
        if (context.Constraints.Count > 0)
        {
            sb.AppendLine("Constraints:");
            foreach (var constraint in context.Constraints)
            {
                sb.AppendLine($"  - {constraint}");
            }
        }
        sb.AppendLine();
        sb.AppendLine("=== FIXED RUBRIC CRITERIA (DO NOT ADD/REMOVE/RENAME) ===");
        foreach (var criterion in context.Criteria)
        {
            sb.AppendLine($"[{criterion.CriterionId}] {criterion.Name} (Critical: {criterion.IsCritical})");
            sb.AppendLine($"  Description: {criterion.Description}");
            sb.AppendLine($"  WhatToLookFor: {criterion.WhatToLookFor}");
        }
        sb.AppendLine("=== END CRITERIA ===");
        sb.AppendLine();

        sb.AppendLine("=== SUBMITTED EVIDENCE ===");
        sb.AppendLine(string.IsNullOrWhiteSpace(context.SubmittedEvidenceText)
            ? "(EMPTY SUBMISSION)"
            : context.SubmittedEvidenceText.Trim());
        sb.AppendLine("=== END SUBMITTED EVIDENCE ===");
        sb.AppendLine();

        var isEs = context.TargetLanguage.StartsWith("es", StringComparison.OrdinalIgnoreCase);
        sb.AppendLine($"TARGET LANGUAGE: {(isEs ? "Spanish (es)" : "English (en)")}");

        return sb.ToString();
    }
}
