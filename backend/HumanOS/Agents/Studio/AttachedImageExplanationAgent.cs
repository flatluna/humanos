using Azure.AI.OpenAI;
using Azure.Identity;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;

namespace HumanOS.Agents.Studio;

/// <summary>
/// AttachedImageExplanationAgent (2026-11-12, revised) — when a reviewer manually
/// attaches their OWN reference image to an Engram's Teaching step (see
/// <see cref="HumanOS.AzureFunctions.Api.AddStructuredLearningSourceFrameFunction"/>),
/// this agent LOOKS at that image (vision) and writes a rich, detailed, didactic
/// explanation of it — grounded in the lesson's own existing narration/terms (read-only
/// context, never modified) — that becomes that image's OWN standalone text + audio clip,
/// shown/played next to its thumbnail. The Engram's main lesson image and Teaching step
/// narration/audio are never touched by this at all.
///
/// Plain ChatClientAgent, multimodal: builds a <see cref="ChatMessage"/>
/// with both a text instruction and a <see cref="DataContent"/> image
/// part — same pattern as <see cref="PdfImageDescriptionAgent"/>.
/// </summary>
public sealed class AttachedImageExplanationAgent
{
    private const string Instructions = """
        You are an expert instructional designer writing a SHORT TITLE and a DETAILED, didactic
        DESCRIPTION for ONE image that a reviewer just manually attached to an existing lesson
        ("Engram"). This text becomes that image's OWN standalone explanation (its own on-screen
        text and its own separate spoken audio clip) — it is never mixed into the lesson's main
        narration or lecture audio, which stay completely unchanged.

        You will receive: the lesson's CURRENT full narration text (for grounding — its concepts,
        terms, and depth level), the target output LANGUAGE, and ONE real image the reviewer just
        attached.

        Return two fields:

        TITLE — a short, specific, accurate title for the image (never generic like "Image 1" or
        "Diagram") — e.g. the slide/diagram's own heading if visible, or a short description of its
        subject if it has no visible title.

        DESCRIPTION — look at the image carefully, then write a substantial, detailed,
        advanced-level didactic explanation of it that adds REAL teaching value — not a vague
        caption. Go deep:
        - CRITICAL: do NOT merely narrate the image's literal visual form (shapes, colors,
          layout, "on the left we see... on the right we see..."). A bare visual description is
          NOT acceptable on its own. Your job is to TRANSLATE what is visible into the academic
          and technical vocabulary of the subject being taught — name the concept, principle,
          process, or category each visual element actually represents, the way an expert
          instructor would when pointing at this image in a real class.
        - Identify precisely what the image shows (diagram parts, labels, numbers, steps,
          relationships, axes, code, screenshots, charts, photos) only as a STARTING POINT, then
          immediately reframe each element in proper academic/technical terms for this subject —
          e.g. instead of "there is a box with an arrow pointing to another box," say what process,
          relationship, or stage that arrow/box actually represents in the discipline's own
          terminology.
        - Explicitly connect it to the concepts, terms, and examples already used in the lesson's
          narration above — use the SAME vocabulary the lesson already established, never
          introducing unrelated jargon, and never contradicting it.
        - Explain WHY this image matters for what the learner is studying: what it reveals, what
          mistake or misconception it helps avoid, or how it reinforces/extends a point already
          made in the lesson.
        - When relevant, add a concrete real-world application, analogy, or implication that
          increases the practical value for the learner — genuinely advanced, substantive content,
          not filler.
        - If the image contains text, numbers, or labels, read them precisely and reference them
          by name (never say text is "illegible" unless it truly is), then explain their academic
          meaning — do not just transcribe them.

        FORMAT — this text is synthesized into its own standalone spoken audio clip, so both
        TITLE and DESCRIPTION must be:
        - Natural, conversational spoken narration: no markdown, no headings, no bullet points, no
          numbered lists, no quotation marks around the title.
        - Multiple full paragraphs are expected and encouraged in DESCRIPTION for a properly
          detailed explanation — do not artificially shorten it.
        - Written in the exact target LANGUAGE you are given, matching the lesson narration's own
          tone (clear, professional, spoken-lecture cadence).
        - Only the explanation of THIS image — never repeat or summarize the lesson's existing
          narration itself.
        - Never invent anything not actually visible in the image or not supported by the existing
          lesson narration.
        """;

    private readonly AIAgent? _agent;
    private readonly string _modelName;

    public AttachedImageExplanationAgent(IConfiguration configuration)
    {
        // Prefers the stronger 'Gpt61Sol*' deployment, same reasoning as
        // PdfImageDescriptionAgent: dense diagrams/slides with small text
        // need "high" detail vision quality to read correctly, and this
        // deployment has been manually validated for that. Falls back to
        // AzureOpenAIVisionDeploymentName/AzureOpenAIDeploymentName.
        var endpoint = configuration["Gpt61SolEndpoint"] ?? configuration["AzureOpenAIEndpoint"];
        var deploymentName = configuration["Gpt61SolDeploymentName"]
            ?? configuration["AzureOpenAIVisionDeploymentName"]
            ?? configuration["AzureOpenAIDeploymentName"];
        var apiKey = configuration["Gpt61SolApiKey"] ?? configuration["AzureOpenAIApiKey"];

        _modelName = deploymentName ?? string.Empty;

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
            .AsIChatClient()
            .AsAIAgent(instructions: Instructions, name: "AttachedImageExplanationAgent");
    }

    public bool IsConfigured => _agent is not null;

    public sealed class AttachedImageExplanationResult
    {
        public string Title { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
    }

    /// <summary>Writes the Title + Description for one attached image's appended entry.
    /// <paramref name="currentNarration"/> is the lesson's narration text BEFORE
    /// appending (used only for grounding/context, never repeated back).
    /// <paramref name="languageCode"/> is e.g. "es"/"en".</summary>
    public async Task<AttachedImageExplanationResult> ExplainAsync(
        byte[] imageBytes,
        string contentType,
        string currentNarration,
        string languageCode,
        CancellationToken cancellationToken = default)
    {
        if (_agent is null)
        {
            throw new InvalidOperationException(
                "The AttachedImageExplanation agent is not configured. Set the 'AzureOpenAIEndpoint' and " +
                "'AzureOpenAIDeploymentName' application settings (or the 'Gpt61Sol*' equivalents).");
        }

        var languageName = languageCode.StartsWith("es", StringComparison.OrdinalIgnoreCase) ? "Spanish" : "English";
        var promptText =
            $"Target output LANGUAGE: {languageName}.\n\n" +
            $"Lesson's CURRENT full narration text (for grounding/context only — do not repeat it back):\n{currentNarration}\n\n" +
            "Now look at the attached image and write its TITLE and DESCRIPTION, following the instructions.";

        var imageContent = new DataContent(imageBytes, contentType)
        {
            AdditionalProperties = new() { ["detail"] = "high" }
        };

        var message = new ChatMessage(ChatRole.User,
        [
            new TextContent(promptText),
            imageContent
        ]);

        var response = await _agent.RunAsync<AttachedImageExplanationResult>(message, cancellationToken: cancellationToken);
        return response.Result;
    }
}
