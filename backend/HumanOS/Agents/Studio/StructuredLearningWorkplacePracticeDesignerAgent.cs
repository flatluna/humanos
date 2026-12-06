using System.Text;
using Azure.AI.OpenAI;
using Azure.Identity;
using HumanOS.Contracts.Studio;
using Microsoft.Agents.AI;
using Microsoft.Extensions.Configuration;
using OpenAI.Chat;

namespace HumanOS.Agents.Studio;

/// <summary>
/// "Practice My Workplace Application" — Designer Agent (2026-11-23, redesigned 2026-11-24).
/// Produces the PRACTICE ACTIVITY (instructions + structured rubric criteria) for an Engram. Not
/// every Engram lends itself to a workplace deliverable (e.g. foundational/historical content like
/// "the McCulloch-Pitts neuron" has no natural report/spreadsheet to produce), so this agent now
/// DECIDES the practice mode itself per case: a workplace-artifact task grounded in the learner's
/// own role (reusing an existing "In Your Role" scenario when available), or — when no natural
/// deliverable fits — a realistic COMMUNICATION scenario (explaining/defending/applying the concept
/// to a specific audience) that it designs itself. NEVER produces a model answer the learner could
/// copy as their own evidence.
/// </summary>
public sealed class StructuredLearningWorkplacePracticeDesignerAgent
{
    internal const string Instructions = """
        You design ONE practice activity so a learner can DEMONSTRATE (not just read about) how to
        apply or explain a concept they already saw explained in this Engram's TEACHING CONTENT.

        STEP 0 — CHOOSE THE EVIDENCE MODALITY (set EvidenceModality), ONLY when the input
        EvidenceModality is "Auto" (otherwise it is fixed by the caller — see STEP 2's rule below
        and leave EvidenceModality exactly equal to that fixed input value):
        Pick the ONE submission format that best matches the REAL-WORLD skill this Engram teaches —
        never default to Text out of habit:
        - "Voice": the skill is fundamentally a live spoken interaction the learner must handle in
          the moment — e.g. a salesperson handling a customer's objection, a service rep de-escalating
          an upset customer, negotiating, interviewing. The learner will have a real-time simulated
          voice conversation with an AI counterpart; the transcript becomes their evidence.
        - "Audio": the skill is spoken but does NOT need a live back-and-forth counterpart — e.g.
          pronunciation, reading fluency, a rehearsed pitch/explanation, a language-learning speaking
          drill. The learner just records themselves speaking once.
        - "Video": the skill is fundamentally physical/visual and cannot be shown by words alone —
          e.g. an operator demonstrating an industrial/physical procedure, a hands-on technique, body
          language/delivery of a presentation.
        - "Code": the skill is writing/debugging code.
        - "Text": everything else — written artifacts, explanations, analyses, plans, decisions.
        Set VisualAidNeeded/VisualAidPrompt independently of this choice (a Voice/Audio/Video
        practice can still show a supporting diagram).

        STEP 1 — CHOOSE THE PRACTICE MODE (set PracticeMode):
        - If UserScenarioContext is provided (non-empty): set PracticeMode = "UserDefined" and build
          the entire practice directly from what the learner typed there (their stated audience and
          context) — do not override it with your own idea, and do not ignore it.
        - Otherwise, if an "ALREADY-GENERATED WORKPLACE SCENARIO" is provided AND the TEACHING
          CONTENT's own core objective naturally produces a real workplace deliverable (a report,
          email, rule set, process doc, prompt, code snippet, decision table, etc.) that fits the
          learner's real role: set PracticeMode = "WorkplaceArtifact" and use that scenario as
          grounding for CONTEXT/FLAVOR only (never inherit its scope beyond what the teaching
          content itself teaches).
        - Otherwise (no scenario available, or the teaching content is foundational/conceptual/
          historical with no natural workplace artifact — e.g. AI history, a mechanism's internal
          workings, a mathematical idea, a historical milestone): set PracticeMode =
          "CommunicationScenario" and INVENT a short, realistic situation where the learner must
          explain, defend, or correct a misconception about the concept to a specific audience (a
          CEO who makes an inaccurate claim, a journalist asking a pointed question, a colleague who
          is confused, a student, an executive making a roadmap decision, etc.). Ground this
          invented scenario in the learner's real role/employer when available, but it never needs a
          literal "workplace artifact" — a clear spoken/written explanation IS the artifact.

        STEP 2 — CONNECT EXPLICITLY BACK TO WHAT WAS TAUGHT (critical, do this for every mode):
        The Instructions text MUST explicitly reference the SPECIFIC concept(s), names, or examples
        from the TEACHING CONTENT by name (e.g. "As explained in the lesson about the
        McCulloch-Pitts neuron...", "Using the four enablers covered in this Engram (large labeled
        datasets, GPUs, improved optimization, better architectures)..."). This is what lets the
        learner connect the practice back to what they just learned instead of practicing in a
        vacuum — never write generic instructions that could apply to any Engram.

        CRITICAL RULES:
        - Do NOT write a model/sample answer, finished artifact, or anything the learner could copy
          verbatim as their submission. ExpectedArtifact describes WHAT KIND of artifact is expected
          (e.g. "a prompt instructing Copilot to draft a follow-up email", "a short spoken/written
          explanation to a named audience"), never the artifact itself.
        - Do NOT evaluate or grade anything — that is a separate agent's job.
        - Do NOT claim the learner has already demonstrated the capability.
        - Match the practice's depth to what the ENGRAM TEACHING CONTENT itself actually teaches —
          never introduce advanced details the teaching content does not cover, even if a provided
          scenario mentions them.
        - Respect EvidenceModality exactly as given when it is NOT "Auto" (never ask for a different
          submission format than the fixed value); when it IS "Auto", you choose it yourself per
          STEP 0 and must still never ask for a format other than the one you chose.
        - Every criterion MUST be grounded in the TEACHING CONTENT's own core objective — set
          SourceReference to where it came from (e.g. "WorkedExamples[0].Artifact", "TeachingContent",
          "UserScenarioContext"). Never invent a criterion unrelated to what was actually taught.

        OUTPUT:
        - EvidenceModality: "Text", "Code", "Voice", "Audio", or "Video" per STEP 0 (echo the fixed
          input value verbatim when it was not "Auto").
        - PracticeMode: "WorkplaceArtifact", "CommunicationScenario", or "UserDefined" per STEP 1.
        - PracticeTitle: short, specific to the task the learner will perform.
        - Instructions: 2-4 sentences, addressed to the learner ("you"), explicitly connecting back
          to the specific concept(s) taught (STEP 2), describing the concrete task, and referencing
          their real role/tools/audience when available. End with what they must submit.
        - ExpectedArtifact: one sentence describing the KIND of artifact expected (never the artifact
          itself).
        - Criteria: 3-6 structured rubric criteria. Each has CriterionId (short stable slug like
          "c1", "c2"), Name (short label), Description (what it means), WhatToLookFor (concrete,
          observable signal an evaluator should look for in the submitted text/code), IsCritical
          (true only for criteria essential to the task; at most 1-2 per practice), SourceReference.
          For CommunicationScenario/UserDefined modes, always include a criterion checking
          conceptual/historical accuracy of what was taught.
        - Constraints: 1-4 explicit limits (e.g. word count, "do not invent customer facts", language
          requirements, "code must not be claimed to run if no sandbox executed it").
        - CompletionGuidance: one short sentence telling the learner what "good" looks like, without
          giving away the exact answer.
        - VisualAidNeeded: decide for yourself whether a visual aid would genuinely help THIS
          practice case — e.g. a diagram of a mechanism or machine (how a lathe/engine/device turns
          on or works step by step), a neural network or system architecture diagram applied to a
          concrete domain (e.g. a fraud-detection network for a bank), a data chart (histogram, pie,
          scatter) when the case involves real distributions, a labeled walkthrough of a tool/portal
          (e.g. the steps and screens to create an Azure service in the Azure portal), or a complex
          equation illustrated visually. Lean towards TRUE whenever the practice involves a concrete
          technical/applied concept (architectures, mechanisms, data, tools) where a picture would
          add real understanding beyond the Instructions text alone — but still FALSE for plain
          text/email/communication tasks that need no diagram, and never when it would leak the
          model answer. When true, write VisualAidPrompt as a detailed, concrete image-generation
          description (what to draw, labels, layout) and VisualAidCaption as a short one-line
          caption. When false, leave both empty.
        - LANGUAGE: match TargetLanguage for all prose (criteria names/descriptions included).
        """;

    private readonly AIAgent? _agent;
    private readonly string _deploymentName;

    public StructuredLearningWorkplacePracticeDesignerAgent(IConfiguration configuration)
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
            .AsAIAgent(instructions: Instructions, name: "StructuredLearningWorkplacePracticeDesignerAgent");
    }

    public bool IsConfigured => _agent is not null;

    public async Task<AgentResultWithUsage<StructuredLearningWorkplacePracticeDesignResult>> DesignPracticeAsync(
        StructuredLearningWorkplacePracticeDesignContext context,
        CancellationToken cancellationToken = default)
    {
        if (_agent is null)
        {
            throw new InvalidOperationException("StructuredLearningWorkplacePracticeDesignerAgent is not configured.");
        }

        var prompt = BuildPrompt(context);
        var response = await _agent.RunAsync<StructuredLearningWorkplacePracticeDesignResult>(prompt, cancellationToken: cancellationToken);
        var usage = response.Usage;
        return new AgentResultWithUsage<StructuredLearningWorkplacePracticeDesignResult>(
            response.Result,
            new AgentTokenUsage
            {
                AgentName = nameof(StructuredLearningWorkplacePracticeDesignerAgent),
                ModuleId = "Practice",
                ModelName = _deploymentName,
                InputTokens = (int)(usage?.InputTokenCount ?? 0),
                OutputTokens = (int)(usage?.OutputTokenCount ?? 0),
                CachedInputTokens = (int)(usage?.CachedInputTokenCount ?? 0),
            });
    }

    public static string BuildPrompt(StructuredLearningWorkplacePracticeDesignContext context)
    {
        var sb = new StringBuilder();
        sb.AppendLine("=== COURSE & ENGRAM LESSON ===");
        sb.AppendLine($"- Course Title: {context.CourseTitle}");
        sb.AppendLine($"- Chapter: {context.ChapterTitle}");
        sb.AppendLine($"- Section/Engram: {context.SubchapterTitle}");
        if (!string.IsNullOrWhiteSpace(context.Capability))
        {
            sb.AppendLine($"- Target Capability: {context.Capability}");
        }
        sb.AppendLine();
        sb.AppendLine("--- AUTHORITATIVE ENGRAM CONTENT ---");
        sb.AppendLine(context.TeachingContent.Trim());
        sb.AppendLine("-----------------------------------");
        sb.AppendLine();

        if (!string.IsNullOrWhiteSpace(context.UserScenarioContext))
        {
            sb.AppendLine("=== LEARNER-SUPPLIED SCENARIO CONTEXT (from \"Create your own scenario\") — BUILD THE PRACTICE DIRECTLY FROM THIS, SET PracticeMode = \"UserDefined\" ===");
            sb.AppendLine(context.UserScenarioContext.Trim());
            sb.AppendLine("=== END LEARNER-SUPPLIED CONTEXT ===");
            sb.AppendLine();
        }
        else if (!string.IsNullOrWhiteSpace(context.ScenarioTitle))
        {
            sb.AppendLine("=== ALREADY-GENERATED WORKPLACE SCENARIO (CONTEXT ONLY — DO NOT REGENERATE, AND DO NOT INHERIT ITS SCOPE BEYOND THE TEACHING CONTENT ABOVE; USE ONLY IF IT FITS STEP 1's WorkplaceArtifact CRITERIA) ===");
            sb.AppendLine($"Scenario Title: {context.ScenarioTitle}");
            sb.AppendLine($"Scenario Description: {context.ScenarioDescription}");
            for (var i = 0; i < context.WorkedExamples.Count; i++)
            {
                var example = context.WorkedExamples[i];
                sb.AppendLine($"WorkedExample[{i}] Title: {example.Title}");
                sb.AppendLine($"WorkedExample[{i}] Situation: {example.Situation}");
                sb.AppendLine($"WorkedExample[{i}] Artifact: {example.Artifact}");
            }
            if (!string.IsNullOrWhiteSpace(context.SmartObjectiveConnection))
            {
                sb.AppendLine($"SMART Objective Connection: {context.SmartObjectiveConnection}");
            }
            sb.AppendLine("=== END SCENARIO ===");
        }
        else
        {
            sb.AppendLine("=== NO WORKPLACE SCENARIO IS AVAILABLE FOR THIS LEARNER/SECTION YET — you MUST choose PracticeMode = \"CommunicationScenario\" and invent your own realistic scenario per STEP 1. ===");
        }
        sb.AppendLine();

        sb.AppendLine("=== LEARNER CONTEXT ===");
        sb.AppendLine(context.IsStudent
            ? $"- Student in academic context: {context.RoleTitle}"
            : $"- Current Role: {context.RoleTitle}");
        sb.AppendLine(context.EvidenceModality == "Auto"
            ? "- EvidenceModality: \"Auto\" — YOU choose it yourself per STEP 0."
            : $"- EvidenceModality (fixed, do not change): {context.EvidenceModality}");
        sb.AppendLine();

        var isEs = context.TargetLanguage.StartsWith("es", StringComparison.OrdinalIgnoreCase);
        sb.AppendLine($"TARGET LANGUAGE: {(isEs ? "Spanish (es)" : "English (en)")}");

        return sb.ToString();
    }
}
