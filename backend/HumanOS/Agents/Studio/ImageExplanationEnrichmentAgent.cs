using Azure.AI.OpenAI;
using Azure.Identity;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;

namespace HumanOS.Agents.Studio;

/// <summary>
/// ImageExplanationEnrichmentAgent (2026-11-12) — second pass of the attached-image
/// "Explain with AI" flow (see <see cref="AttachedImageExplanationAgent"/> for the first,
/// vision pass). Takes the already-correct, purely-visual Title/Description written by
/// that first pass, plus live web research findings from <see cref="HumanOS.Services.WebGroundingSearchService"/>
/// about the same subject, and REWRITES the description to weave in real external facts,
/// data, or context the image alone doesn't show — so the final explanation doesn't just
/// restate what's visible, it genuinely teaches more. Text-only (no image re-sent), so it's
/// cheap to run as a second call.
/// </summary>
public sealed class ImageExplanationEnrichmentAgent
{
    private const string Instructions = """
        You are an expert instructional designer. You will receive a FACTUAL description of an
        image — already verified correct, written from direct visual inspection — plus VERIFIED
        WEB RESEARCH FINDINGS from a live internet search about the same subject. Rewrite the
        description to weave in real, specific value from the research findings that goes BEYOND
        what's visible in the image: concrete facts, data, statistics, named examples, current
        context, or practical implications.

        Rules:
        - Never contradict or remove anything already stated about what the image literally shows.
        - Only add things that are genuinely new, concrete, and useful — no filler or vague
          restatement of the research findings.
        - Explicitly signal to the listener, in natural spoken language, when a sentence comes
          from this additional research rather than the image itself — vary the phrasing
          naturally (e.g. "additional research shows...", "según información adicional...",
          "estudios recientes indican...", "a nivel mundial, datos recientes muestran...").
        - Keep the exact same spoken-narration format as before: no markdown, no headings, no
          bullet points, no quotation marks, written in the given LANGUAGE, same professional
          lecture tone. Multiple paragraphs are fine.
        - Return the SAME TITLE unchanged, and a new, richer DESCRIPTION.
        - Never invent sources, numbers, or facts that are not present in the given research
          findings.
        """;

    private readonly AIAgent? _agent;

    public ImageExplanationEnrichmentAgent(IConfiguration configuration)
    {
        var endpoint = configuration["Gpt61SolEndpoint"] ?? configuration["AzureOpenAIEndpoint"];
        var deploymentName = configuration["Gpt61SolDeploymentName"]
            ?? configuration["AzureOpenAIVisionDeploymentName"]
            ?? configuration["AzureOpenAIDeploymentName"];
        var apiKey = configuration["Gpt61SolApiKey"] ?? configuration["AzureOpenAIApiKey"];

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
            .AsAIAgent(instructions: Instructions, name: "ImageExplanationEnrichmentAgent");
    }

    public bool IsConfigured => _agent is not null;

    public sealed class EnrichmentResult
    {
        public string Title { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
    }

    public async Task<EnrichmentResult> EnrichAsync(
        string title,
        string description,
        string languageCode,
        string webResearchFindings,
        CancellationToken cancellationToken = default)
    {
        if (_agent is null)
        {
            throw new InvalidOperationException(
                "The ImageExplanationEnrichment agent is not configured. Set the 'AzureOpenAIEndpoint' and " +
                "'AzureOpenAIDeploymentName' application settings (or the 'Gpt61Sol*' equivalents).");
        }

        var languageName = languageCode.StartsWith("es", StringComparison.OrdinalIgnoreCase) ? "Spanish" : "English";
        var prompt =
            $"Target output LANGUAGE: {languageName}.\n\n" +
            $"FACTUAL DESCRIPTION (already correct, from direct visual inspection — do not change what it says about the image):\n" +
            $"Title: {title}\nDescription: {description}\n\n" +
            $"VERIFIED WEB RESEARCH FINDINGS (live internet search about this same subject):\n{webResearchFindings}\n\n" +
            "Now rewrite the DESCRIPTION following the instructions, returning the same TITLE unchanged.";

        var response = await _agent.RunAsync<EnrichmentResult>(prompt, cancellationToken: cancellationToken);
        return response.Result;
    }
}
