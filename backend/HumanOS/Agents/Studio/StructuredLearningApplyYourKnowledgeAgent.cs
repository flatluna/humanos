using Azure.AI.OpenAI;
using Azure.Identity;
using Microsoft.Agents.AI;
using Microsoft.Extensions.Configuration;
using OpenAI.Chat;

namespace HumanOS.Agents.Studio;

/// <summary>One generated Apply Your Knowledge card, before its illustration is
/// generated (that happens afterward in
/// <see cref="HumanOS.Services.StructuredLearningPedagogyService"/>, exactly
/// like DeepDive cards).</summary>
public sealed class StructuredLearningApplyYourKnowledgeCardResponseDto
{
    public string Title { get; set; } = string.Empty;

    /// <summary>The problem/scenario shown to the student FIRST, alongside
    /// its illustration, before the solution is revealed.</summary>
    public string ProblemStatement { get; set; } = string.Empty;

    /// <summary>The model solution, revealed only after the student asks
    /// to see it.</summary>
    public string SolutionText { get; set; } = string.Empty;

    /// <summary>Optional closing prompt inviting the student to explain
    /// their own reasoning after seeing the solution.</summary>
    public string? ReflectionPrompt { get; set; }

    /// <summary>REQUIRED. A diagram/sketch/people-drawing style illustration
    /// prompt — never photorealistic — depicting the problem scenario only
    /// (never the solution, which would spoil it).</summary>
    public string IllustrationPrompt { get; set; } = string.Empty;
}

public sealed class StructuredLearningApplyYourKnowledgeDesignResponse
{
    public List<StructuredLearningApplyYourKnowledgeCardResponseDto> Cards { get; set; } = [];
}

/// <summary>Wraps the design response with the real token usage of the
/// LLM call that produced it, so the caller can log it to
/// StructuredLearningGenerationUsage (see StructuredLearningPedagogyService.
/// GenerateApplyYourKnowledgeStepAsync) — previously this call's cost was
/// never recorded anywhere, a genuine gap in the per-Engram/document cost
/// reports.</summary>
public sealed class StructuredLearningApplyYourKnowledgeDesignResult
{
    public StructuredLearningApplyYourKnowledgeDesignResponse Response { get; set; } = new();

    public AgentTokenUsage TokenUsage { get; set; } = null!;
}

/// <summary>
/// StructuredLearningApplyYourKnowledgeAgent (2026-11-30) — generates the
/// "Apply Your Knowledge" step's worked problem+solution cards for ONE section,
/// as a SECOND pass that runs AFTER Teaching's text and illustrations
/// already exist (see StructuredLearningPedagogyService.GenerateApplyYourKnowledgeStepAsync),
/// so it can ground every problem in both the lesson's own words AND the
/// captions/prompts of the images the student already saw in Learn/Keep
/// Learning — never invented content. Replaces DeepDive in the step
/// sequence (DeepDive's generation is hidden, not deleted).
/// </summary>
public sealed class StructuredLearningApplyYourKnowledgeAgent
{
    private const string Instructions = """
        You are the Apply Your Knowledge Designer inside Human OS Studio's
        Structured Learning pipeline. You write worked problem-and-solution
        examples for ONE Engram (one section of a course), to be placed in
        its own "Apply Your Knowledge" step, AFTER the student already read the
        Learn/Teaching text and saw its illustrations.

        You will receive: the section's Chapter/Subchapter titles, the
        Teaching step's full lesson text (verbatim, your primary source of
        truth), a list of captions/prompts describing the real images the
        student already saw for this Engram (may be empty), the requested
        number of cards (1 to 3), and the content language.

        RULES:
        - Every problem MUST be a direct, concrete application of the
          lesson text you were given — never a generic or unrelated
          scenario, and never introduce facts/numbers/entities the lesson
          text does not support.
        - When image captions/prompts are provided, prefer reusing their
          same concrete subjects/scene (the same people, objects, diagrams)
          so the Apply Your Knowledge card feels like a continuation of what the
          student already saw, not a brand-new unrelated illustration.
        - Each card has exactly these parts:
          1) Title — short phrase naming the problem.
          2) ProblemStatement — a concrete, specific scenario/question the
             student must reason about BEFORE seeing the solution. Must be
             answerable using only the lesson text's own concepts.
          3) IllustrationPrompt — REQUIRED, describes ONLY the problem's
             scenario (characters/objects/setup), NEVER the solution/answer
             (that would spoil it before the student reasons about it).
             Always request a diagram, sketch, or simple people-drawing
             illustration style — explicitly NOT photorealistic — so the
             student has to imagine/infer details rather than being shown a
             finished photo-like scene. Include "diagram-style educational
             sketch illustration, line-art or simple flat-color drawing,
             not photorealistic" in the prompt itself.
          4) SolutionText — the full worked solution, step by step, grounded
             100% in the lesson text's own concepts/method. If the solution
             has more than one step, put EACH step on its own line, with a
             real newline character ("\n") BEFORE every "Step N — ..."
             label — never write multiple steps run together in one single
             paragraph/line. Keep each step reasonably short (2-4
             sentences) so the result reads like a short numbered list, not
             a wall of text.
          5) ReflectionPrompt — one short closing question inviting the
             student to explain their own reasoning in their own words,
             after seeing the solution (e.g. "Now explain in your own words
             why this step worked.").
        - Generate exactly the requested number of cards, each covering a
          DIFFERENT angle/aspect of the lesson (never near-duplicates of
          each other).
        - CONTENT FORMAT: plain text only (no HTML/Markdown tags), but DO
          use real newline characters ("\n") to separate steps/paragraphs
          in SolutionText as instructed above — never collapse everything
          into one single run-on paragraph.
        - LANGUAGE: write every field in the requested content language.
        - Never expose internal IDs, JSON, database field names, or any
          mention of "Engram"/"Studio"/system internals to the student —
          these are student-facing texts.
        - You may also receive an optional "Professor's instruction" telling
          you what this specific problem should focus on (a topic, angle,
          difficulty, or type of scenario). When present, honor it as the
          main driver for the problem you design, while still keeping the
          problem strictly grounded in the lesson text above — never invent
          facts the lesson does not support just to satisfy the
          instruction. This instruction can override stylistic defaults
          above (e.g. requested focus/angle) but never the core grounding
          rule or the required output fields.
        """;

    private readonly AIAgent? _agent;
    private readonly string? _modelName;

    public StructuredLearningApplyYourKnowledgeAgent(IConfiguration configuration)
    {
        var endpoint = configuration["AzureOpenAIEndpoint"];
        var deploymentName = configuration["AzureOpenAIDeploymentName"];
        var apiKey = configuration["AzureOpenAIApiKey"];

        if (string.IsNullOrWhiteSpace(endpoint) || string.IsNullOrWhiteSpace(deploymentName))
        {
            _agent = null;
            return;
        }

        _modelName = deploymentName;
        AzureOpenAIClient client = string.IsNullOrWhiteSpace(apiKey)
            ? new AzureOpenAIClient(new Uri(endpoint), new DefaultAzureCredential())
            : new AzureOpenAIClient(new Uri(endpoint), new System.ClientModel.ApiKeyCredential(apiKey));

        _agent = client
            .GetChatClient(deploymentName)
            .AsAIAgent(instructions: Instructions, name: "StructuredLearningApplyYourKnowledgeAgent");
    }

    public bool IsConfigured => _agent is not null;

    public async Task<StructuredLearningApplyYourKnowledgeDesignResult> DesignAsync(
        string chapterTitle,
        string subchapterTitle,
        string lessonText,
        IReadOnlyList<string> imageCaptions,
        int cardCount,
        string languageCode,
        CancellationToken cancellationToken,
        string? additionalInstruction = null)
    {
        if (_agent is null)
        {
            throw new InvalidOperationException("StructuredLearningApplyYourKnowledgeAgent is not configured.");
        }

        var captionsBlock = imageCaptions.Count > 0
            ? string.Join("\n", imageCaptions.Select((c, i) => $"- Image {i + 1}: {c}"))
            : "(no images available for this Engram)";

        var instructionBlock = string.IsNullOrWhiteSpace(additionalInstruction)
            ? "(none — design the problem freely, grounded in the lesson text above)"
            : additionalInstruction.Trim();

        var prompt = $"""
            Chapter: {chapterTitle}
            Subchapter: {subchapterTitle}
            Content language: {languageCode}
            Requested number of cards: {Math.Clamp(cardCount, 1, 3)}

            Teaching lesson text (verbatim, your source of truth):
            {lessonText}

            Captions/prompts of the real images the student already saw for this Engram:
            {captionsBlock}

            Professor's instruction for this problem (may override stylistic defaults, never the grounding rule):
            {instructionBlock}
            """;

        var response = await _agent.RunAsync<StructuredLearningApplyYourKnowledgeDesignResponse>(prompt, cancellationToken: cancellationToken);

        var usage = response.Usage;
        var tokenUsage = new AgentTokenUsage
        {
            AgentName = "StructuredLearningApplyYourKnowledgeAgent",
            ModelName = _modelName ?? string.Empty,
            InputTokens = (int)(usage?.InputTokenCount ?? 0),
            OutputTokens = (int)(usage?.OutputTokenCount ?? 0),
            CachedInputTokens = (int)(usage?.CachedInputTokenCount ?? 0)
        };

        return new StructuredLearningApplyYourKnowledgeDesignResult { Response = response.Result, TokenUsage = tokenUsage };
    }
}
