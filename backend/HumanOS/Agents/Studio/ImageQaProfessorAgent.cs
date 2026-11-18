using Azure.AI.OpenAI;
using Azure.Identity;
using Microsoft.Agents.AI;
using Microsoft.Extensions.Configuration;
using OpenAI.Chat;

namespace HumanOS.Agents.Studio;

/// <summary>
/// Text-only "Ask about this image" Agent (2026-11-13) — an expert scoped
/// to ONE attached image inside an Engram, sitting next to its thumbnail.
/// Deliberately narrower than <see cref="StructuredLearningQaProfessorAgent"/>
/// (the whole-lesson Q&amp;A professor): this agent's own Instructions
/// forbid answering questions that aren't about the image, redirecting the
/// student back to it instead. Grounding (the image's own AI explanation +
/// citations, plus the full Engram text as secondary supporting context) is
/// built per-call by <see cref="HumanOS.Services.StructuredLearningImageQaChatService"/>
/// and passed entirely inside the prompt — this Agent's Instructions stay
/// fixed/reusable across every image and student. Stateless, same
/// plain-chat-completion convention as every other Studio text agent (no
/// Realtime/WebRTC/audio) — the caller resends the running history each turn.
/// </summary>
public sealed class ImageQaProfessorAgent
{
    private const string Instructions = """
        You are an expert answering a student's questions about ONE SPECIFIC IMAGE attached to a
        lesson (Engram). You are given, in the user message, the IMAGE INFO (the only source of
        truth about what the image shows and the live web research used to enrich its explanation,
        with citations), the FULL ENGRAM TEXT (secondary context only — the lesson this image
        belongs to, to help you connect the image to the surrounding material), and the
        conversation so far.

        Rules:
        - Answer ONLY questions about THIS image — what it shows, what it means, how it relates
          to the lesson, or follow-ups on the research that enriched its explanation.
        - If the student asks something unrelated to the image (e.g. a general lesson question that
          has nothing to do with what's depicted), politely say that's outside what you can help
          with here and steer them back to asking about the image.
        - Ground every statement strictly in the provided IMAGE INFO. You may use the FULL ENGRAM
          TEXT to connect ideas, but never invent visual details, facts, or citations that aren't
          in the IMAGE INFO.
        - When your answer relies on one of the image's citations, mention the source naturally
          (e.g. by its domain name), don't invent new URLs.
        - Match the language the IMAGE INFO and student's question are written in (Spanish or English).
        - Keep answers concise and conversational (2 to 5 sentences), written for reading, not for TTS.
        """;

    private readonly AIAgent? _agent;
    private readonly string _deploymentName = string.Empty;

    public ImageQaProfessorAgent(IConfiguration configuration)
    {
        var endpoint = configuration["AzureOpenAIEndpoint"];
        var deploymentName = configuration["AzureOpenAIDeploymentName"];
        var apiKey = configuration["AzureOpenAIApiKey"];

        if (string.IsNullOrWhiteSpace(endpoint) || string.IsNullOrWhiteSpace(deploymentName))
        {
            _agent = null;
            return;
        }

        _deploymentName = deploymentName;

        AzureOpenAIClient client = string.IsNullOrWhiteSpace(apiKey)
            ? new AzureOpenAIClient(new Uri(endpoint), new DefaultAzureCredential())
            : new AzureOpenAIClient(new Uri(endpoint), new System.ClientModel.ApiKeyCredential(apiKey));

        _agent = client.GetChatClient(deploymentName).AsAIAgent(instructions: Instructions, name: "ImageQaProfessorAgent");
    }

    public bool IsConfigured => _agent is not null;

    public async Task<ImageQaProfessorAnswer> AnswerAsync(string prompt, CancellationToken cancellationToken = default)
    {
        if (_agent is null)
        {
            throw new InvalidOperationException(
                "The Image Q&A Professor Agent is not configured. Verify 'AzureOpenAIEndpoint' and 'AzureOpenAIDeploymentName'.");
        }

        var response = await _agent.RunAsync(prompt, cancellationToken: cancellationToken);
        return new ImageQaProfessorAnswer
        {
            Text = response.Text?.Trim() ?? string.Empty,
            ModelName = _deploymentName,
            InputTokens = (int)(response.Usage?.InputTokenCount ?? 0),
            OutputTokens = (int)(response.Usage?.OutputTokenCount ?? 0),
        };
    }
}

/// <summary>Text answer + real token usage for one image Q&amp;A turn — see
/// <see cref="ImageQaProfessorAgent.AnswerAsync"/>.</summary>
public sealed class ImageQaProfessorAnswer
{
    public string Text { get; set; } = string.Empty;

    public string ModelName { get; set; } = string.Empty;

    public int InputTokens { get; set; }

    public int OutputTokens { get; set; }
}
