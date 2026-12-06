using System.ComponentModel;
using Azure.AI.OpenAI;
using Azure.Identity;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using OpenAI.Chat;

namespace HumanOS.Agents.Studio;

public sealed class EngramImprovementChapterEngram
{
    public int Index { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public bool IsDidacticContent { get; set; } = true;
    public string? NonDidacticReason { get; set; }
}

public sealed class EngramImprovementRequest
{
    public string CourseName { get; set; } = string.Empty;
    public string CourseSummary { get; set; } = string.Empty;
    public string ChapterTitle { get; set; } = string.Empty;
    public string? ChapterDescription { get; set; }
    public List<EngramImprovementChapterEngram> ChapterEngrams { get; set; } = [];
    public int SelectedEngramIndex { get; set; }
    public string UserInstruction { get; set; } = string.Empty;
    public string LanguageCode { get; set; } = "es";
    public bool UseBingSearch { get; set; }
    public bool GenerateImages { get; set; }
    public int ImageCount { get; set; } = 1;
}

public sealed class EngramImprovementCitation
{
    public string Title { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;
}

public sealed class EngramImprovementSuggestedImage
{
    public string Caption { get; set; } = string.Empty;
    public string Prompt { get; set; } = string.Empty;
    public string ImageDataUrl { get; set; } = string.Empty;
    public string? ImageModel { get; set; }
}

public sealed class EngramImprovementProposal
{
    public bool IsRejected { get; set; }
    public string? RejectionReason { get; set; }
    public string ProposedContent { get; set; } = string.Empty;
    public List<string> ChangeSummary { get; set; } = [];
    public List<EngramImprovementCitation> Citations { get; set; } = [];
    public List<EngramImprovementSuggestedImage> SuggestedImages { get; set; } = [];
}

public sealed class EngramImprovementResult
{
    public EngramImprovementProposal Proposal { get; set; } = new();
    public AgentTokenUsage TokenUsage { get; set; } = new() { AgentName = "EngramImprovement" };
}

/// <summary>
/// Creates a reviewable proposal for ONE outline Engram. It receives every
/// Engram in the chapter for context but may only change the selected one.
/// Bing and image generation are real Agent Framework tools and are present
/// only when explicitly enabled by the designer.
/// </summary>
public sealed class EngramImprovementAgent
{
    private const string Instructions = """
        You are the EngramsIQ Engram Improvement Agent. The designer is
        reviewing one Engram before course generation and asks you for a
        proposal. You are NOT saving anything. Return a structured proposal
        that the designer can accept or reject.

        CONTEXT DISCIPLINE:
        - The request includes the full chapter and every Engram in source
          order. Read ALL of them to preserve narrative continuity, avoid
          duplication, and understand prerequisites/neighboring concepts.
        - Improve ONLY the selected Engram. Never rewrite or silently
          incorporate another Engram's content into the proposal.
        - Follow the user's instruction precisely. Improve clarity, examples,
          pedagogy, recall value, and actionability without changing the
          intended meaning unless the instruction explicitly asks for it.
        - Keep the selected language consistently throughout generated text.
        - The original source text remains visible separately. The proposal
          may replace or revise this outline content only after user approval.

        TOOL DISCIPLINE:
        - Use search_web only when it is available and external, current
          information is genuinely useful.
        - Synthesize web findings in your own words. Never copy articles or
          long protected passages. Include every actual source in Citations.
        - Never invent a citation, URL, statistic, author, or quotation.
        - When image generation is enabled, use generate_image for the
          requested number of genuinely useful examples. Do not call it for
          decoration alone. Give each image a concise educational caption.

        IP AND SAFETY GUARDRAILS:
        - Reject requests for hateful, demeaning, discriminatory, violent,
          sexual, abusive, harassing, or unnecessary profane content.
        - Reject requests to reproduce copyrighted or third-party IP text,
          articles, books, course materials, proprietary content, lyrics,
          code, or visual styles in a way that substitutes for the original.
        - Do not help evade access controls or expose confidential material.
        - You may paraphrase public ideas, provide short attributed excerpts
          where legally allowed, and create original educational explanations.
        - If rejected, set IsRejected=true, give a short respectful reason,
          and leave ProposedContent and SuggestedImages empty.

        OUTPUT:
        - ProposedContent is the complete replacement text for ONLY the
          selected Engram.
        - ChangeSummary is a short list of concrete changes.
        - Citations contains only sources actually used.
        - SuggestedImages contains captions/prompts plus generated images
          supplied by the tool. Do not claim an image exists if the tool
          was not called successfully.
        """;

    private readonly AzureOpenAIClient? _client;
    private readonly string? _deploymentName;
    private readonly string _modelName;
    private readonly WebGroundingService _webGroundingService;
    private readonly GraphIllustrationImageService _imageService;

    public EngramImprovementAgent(
        IConfiguration configuration,
        WebGroundingService webGroundingService,
        GraphIllustrationImageService imageService)
    {
        _webGroundingService = webGroundingService;
        _imageService = imageService;

        var endpoint = configuration["AzureOpenAIEndpoint"];
        var apiKey = configuration["AzureOpenAIApiKey"];
        _deploymentName = configuration["AzureOpenAIDeploymentName"];
        _modelName = _deploymentName ?? string.Empty;

        if (!string.IsNullOrWhiteSpace(endpoint) && !string.IsNullOrWhiteSpace(_deploymentName))
        {
            _client = string.IsNullOrWhiteSpace(apiKey)
                ? new AzureOpenAIClient(new Uri(endpoint), new DefaultAzureCredential())
                : new AzureOpenAIClient(new Uri(endpoint), new System.ClientModel.ApiKeyCredential(apiKey));
        }
    }

    public bool IsConfigured => _client is not null;
    public bool CanSearchWeb => _webGroundingService.IsConfigured;
    public bool CanGenerateImages => _imageService.IsConfigured;

    public async Task<EngramImprovementResult> ImproveAsync(
        EngramImprovementRequest request,
        CancellationToken cancellationToken = default)
    {
        if (_client is null || _deploymentName is null)
        {
            throw new InvalidOperationException(
                "EngramImprovementAgent is not configured. Set AzureOpenAIEndpoint and AzureOpenAIDeploymentName.");
        }

        if (request.SelectedEngramIndex < 0 || request.SelectedEngramIndex >= request.ChapterEngrams.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(request.SelectedEngramIndex));
        }

        var generatedImages = new List<EngramImprovementSuggestedImage>();
        var citations = new Dictionary<string, EngramImprovementCitation>(StringComparer.OrdinalIgnoreCase);
        var tools = new List<AITool>();

        if (request.UseBingSearch && _webGroundingService.IsConfigured)
        {
            tools.Add(AIFunctionFactory.Create(
                async (
                    [Description("Focused current-information query, limited to the selected Engram's topic.")] string query) =>
                {
                    var result = await _webGroundingService.SearchAsync(
                        query,
                        $"{request.CourseName}; chapter: {request.ChapterTitle}; selected Engram: {request.ChapterEngrams[request.SelectedEngramIndex].Title}",
                        cancellationToken);
                    foreach (var citation in result.Citations)
                    {
                        if (!string.IsNullOrWhiteSpace(citation.Url))
                        {
                            citations[citation.Url] = new EngramImprovementCitation
                            {
                                Title = citation.Title,
                                Url = citation.Url
                            };
                        }
                    }
                    return string.IsNullOrWhiteSpace(result.Text) ? "No relevant web results were found." : result.Text;
                },
                "search_web",
                "Searches the public web with Bing for current, reputable information relevant to the selected Engram. Returns grounded findings with citations."));
        }

        var requestedImageCount = Math.Clamp(request.ImageCount, 1, 3);
        if (request.GenerateImages && _imageService.IsConfigured)
        {
            tools.Add(AIFunctionFactory.Create(
                async (
                    [Description("Original educational image prompt, with no copyrighted characters, logos, or copied visual style.")] string prompt,
                    [Description("Short learner-facing caption for this image.")] string caption) =>
                {
                    if (generatedImages.Count >= requestedImageCount)
                    {
                        return $"The requested maximum of {requestedImageCount} image(s) has already been generated.";
                    }

                    var generated = await _imageService.GenerateAsync(prompt, cancellationToken: cancellationToken);
                    var base64 = Convert.ToBase64String(generated.ImageBytes.ToArray());
                    generatedImages.Add(new EngramImprovementSuggestedImage
                    {
                        Caption = caption,
                        Prompt = prompt,
                        ImageDataUrl = $"data:image/png;base64,{base64}",
                        ImageModel = generated.ImageModel
                    });
                    return $"Generated image {generatedImages.Count} of {requestedImageCount} with caption '{caption}'.";
                },
                "generate_image",
                $"Generates an original educational PNG. When image generation is enabled, generate exactly {requestedImageCount} useful image(s), one per call."));
        }

        var agent = _client
            .GetChatClient(_deploymentName)
            .AsAIAgent(instructions: Instructions, name: "EngramImprovementAgent", tools: tools);

        var language = request.LanguageCode.Trim().ToLowerInvariant() == "en" ? "English" : "Spanish";
        var selected = request.ChapterEngrams[request.SelectedEngramIndex];
        var chapterJson = System.Text.Json.JsonSerializer.Serialize(request.ChapterEngrams);
        var userPrompt = $"""
            OUTPUT LANGUAGE: {language}
            COURSE NAME: {request.CourseName}
            COURSE SUMMARY: {request.CourseSummary}
            CHAPTER TITLE: {request.ChapterTitle}
            CHAPTER DESCRIPTION: {request.ChapterDescription ?? string.Empty}
            FULL CHAPTER ENGRAMS IN ORDER:
            {chapterJson}
            SELECTED ENGRAM INDEX: {request.SelectedEngramIndex}
            SELECTED ENGRAM TITLE: {selected.Title}
            SELECTED ENGRAM ORIGINAL CONTENT:
            {selected.Content}
            USER INSTRUCTION:
            {request.UserInstruction}
            BING SEARCH ENABLED: {request.UseBingSearch}
            IMAGE GENERATION ENABLED: {request.GenerateImages}
            REQUESTED IMAGE COUNT: {requestedImageCount}
            """;

        var response = await agent.RunAsync<EngramImprovementProposal>(
            userPrompt, cancellationToken: cancellationToken);
        var proposal = response.Result;

        proposal.Citations = citations.Values.ToList();
        proposal.SuggestedImages = generatedImages;
        if (!request.UseBingSearch && proposal.Citations.Count > 0)
        {
            proposal.Citations = [];
        }
        if (request.GenerateImages &&
            !proposal.IsRejected &&
            generatedImages.Count != requestedImageCount)
        {
            proposal.ChangeSummary.Add(
                generatedImages.Count == 0
                    ? $"The agent could not generate the requested {requestedImageCount} image(s). Review and regenerate."
                    : $"The agent generated {generatedImages.Count} of {requestedImageCount} requested image(s). Review the available previews.");
        }

        var usage = response.Usage;
        return new EngramImprovementResult
        {
            Proposal = proposal,
            TokenUsage = new AgentTokenUsage
            {
                AgentName = "EngramImprovement",
                ModelName = _modelName,
                ModuleId = request.ChapterEngrams[request.SelectedEngramIndex].Title,
                InputTokens = (int)(usage?.InputTokenCount ?? 0),
                OutputTokens = (int)(usage?.OutputTokenCount ?? 0),
                CachedInputTokens = (int)(usage?.CachedInputTokenCount ?? 0)
            }
        };
    }
}
