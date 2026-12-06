using System.Net;
using System.Text.Json;
using HumanOS.Agents.Studio;
using HumanOS.Services;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;

namespace HumanOS.AzureFunctions.Api;

public sealed class OptimizeStructuredLearningOutlineRequest
{
    /// <summary>"Course" (the whole outline) or "Chapter" (just one
    /// chapter, identified by <see cref="ChapterIndex"/>).</summary>
    public string Scope { get; set; } = "Course";

    /// <summary>Required when <see cref="Scope"/> is "Chapter" — 0-based
    /// index into <see cref="Chapters"/>.</summary>
    public int? ChapterIndex { get; set; }

    public int TargetEngramCount { get; set; }

    public bool PreserveChapters { get; set; } = true;

    public bool AllowChapterConsolidation { get; set; }

    public bool AllowChapterExpansion { get; set; }

    /// <summary>"Detailed" | "Balanced" | "Condensed".</summary>
    public string Granularity { get; set; } = "Balanced";

    public string LanguageCode { get; set; } = "es";

    /// <summary>The current outline exactly as shown in Paso 6 — every
    /// Node's <see cref="CapabilityOutlineNodeDto.Content"/> MUST be set
    /// (the direct-extraction tier) since the optimizer slices/concatenates
    /// this exact text.</summary>
    public List<CapabilityOutlineChapterDto> Chapters { get; set; } = [];
}

public sealed class OptimizeStructuredLearningOutlineResponse
{
    public string Decision { get; set; } = string.Empty;

    public string Rationale { get; set; } = string.Empty;

    public int CurrentChapterCount { get; set; }

    public int CurrentEngramCount { get; set; }

    public int ProposedChapterCount { get; set; }

    public int ProposedEngramCount { get; set; }

    /// <summary>The agent's own pedagogically-recommended minimum/ideal
    /// Engram count — see CourseOptimizationProposal.RecommendedEngramCount.
    /// Always set, regardless of Decision.</summary>
    public int RecommendedEngramCount { get; set; }

    public double CoveragePercent { get; set; }

    public bool ContentModified { get; set; }

    public bool ContentRemoved { get; set; }

    public bool ContentAdded { get; set; }

    public List<string> ValidationErrors { get; set; } = [];

    /// <summary>The FULL resulting outline (untouched chapters included
    /// unchanged) — only set when the proposal is valid and NOT rejected;
    /// the caller applies it by simply replacing its own outline state. Null
    /// when rejected or validation failed.</summary>
    public List<CapabilityOutlineChapterDto>? ProposedChapters { get; set; }
}

/// <summary>
/// "Course Structure Optimizer" — Course/Chapter level (2026-12-01): proposes
/// (NEVER auto-applies) a restructure of Paso 6's in-memory outline. Operates
/// entirely on data already in the designer's browser — nothing is persisted
/// here; the caller applies an accepted proposal by replacing its own
/// `outline` state with <see cref="OptimizeStructuredLearningOutlineResponse.ProposedChapters"/>,
/// same as the existing "Mejorar títulos con IA" flow
/// (see RefineOutlineTitlesFunction).
/// </summary>
public sealed class OptimizeStructuredLearningOutlineFunction
{
    private readonly StructuredLearningCourseOptimizerAgent _agent;

    public OptimizeStructuredLearningOutlineFunction(StructuredLearningCourseOptimizerAgent agent)
    {
        _agent = agent;
    }

    [Function("OptimizeStructuredLearningOutline")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "studio/capability-graph/preview-outline/optimize")]
        HttpRequestData request,
        CancellationToken cancellationToken)
    {
        if (!_agent.IsConfigured)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.ServiceUnavailable, "CourseOptimizerNotConfigured",
                "The Course Structure Optimizer is not configured (missing Azure OpenAI settings).", cancellationToken);
        }

        OptimizeStructuredLearningOutlineRequest? body;
        try
        {
            body = await JsonSerializer.DeserializeAsync<OptimizeStructuredLearningOutlineRequest>(
                request.Body, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }, cancellationToken);
        }
        catch (JsonException)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidJson", "The request body contains invalid JSON.", cancellationToken);
        }

        if (body is null || body.Chapters.Count == 0 || body.TargetEngramCount <= 0)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidRequest",
                "'chapters' (non-empty) and a positive 'targetEngramCount' are required.", cancellationToken);
        }

        var isChapterScope = string.Equals(body.Scope, "Chapter", StringComparison.OrdinalIgnoreCase);
        if (isChapterScope && (body.ChapterIndex is null || body.ChapterIndex < 0 || body.ChapterIndex >= body.Chapters.Count))
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidChapterIndex",
                "'chapterIndex' must be a valid index into 'chapters' when scope is 'Chapter'.", cancellationToken);
        }

        if (body.Chapters.Any(c => c.Nodes.Any(n => n.Content is null)))
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "MissingEngramContent",
                "Every node must have its own verbatim 'content' set (direct-extraction tier) for the optimizer to run.", cancellationToken);
        }

        var allOriginalChapters = body.Chapters.Select(ToOptimizerChapter).ToList();
        AssignOptimizerIds(allOriginalChapters);
        var scopedOriginalChapters = isChapterScope
            ? [allOriginalChapters[body.ChapterIndex!.Value]]
            : allOriginalChapters;

        var optimizationRequest = new CourseOptimizationRequest
        {
            TargetEngramCount = body.TargetEngramCount,
            PreserveChapters = isChapterScope || body.PreserveChapters,
            AllowChapterConsolidation = !isChapterScope && body.AllowChapterConsolidation,
            AllowChapterExpansion = !isChapterScope && body.AllowChapterExpansion,
            Granularity = body.Granularity,
            LanguageCode = string.IsNullOrWhiteSpace(body.LanguageCode) ? "es" : body.LanguageCode,
            Chapters = scopedOriginalChapters,
        };

        var currentEngramCount = allOriginalChapters.Sum(c => c.Engrams.Count);
        CourseOptimizationProposal proposal;
        try
        {
            proposal = await _agent.ProposeAsync(optimizationRequest, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadGateway, "OptimizerCallFailed", ex.Message, cancellationToken);
        }

        var (resolvedScopedChapters, validation) = StructuredLearningOptimizationResolver.Resolve(scopedOriginalChapters, proposal);

        var response = new OptimizeStructuredLearningOutlineResponse
        {
            Decision = validation.IsValid ? proposal.Decision : "Rejected",
            Rationale = proposal.Rationale,
            CurrentChapterCount = allOriginalChapters.Count,
            CurrentEngramCount = currentEngramCount,
            RecommendedEngramCount = proposal.RecommendedEngramCount,
            CoveragePercent = validation.CoveragePercent,
            ContentModified = validation.ContentModified,
            ContentRemoved = validation.ContentRemoved,
            ContentAdded = validation.ContentAdded,
            ValidationErrors = validation.Errors,
        };

        if (!validation.IsValid || string.Equals(proposal.Decision, "Rejected", StringComparison.OrdinalIgnoreCase))
        {
            response.ProposedChapterCount = allOriginalChapters.Count;
            response.ProposedEngramCount = currentEngramCount;
            response.ProposedChapters = null;
            return await FunctionResponseFactory.SuccessResponseAsync(request, response, cancellationToken: cancellationToken);
        }

        var finalChapters = isChapterScope
            ? allOriginalChapters.Select((c, i) => i == body.ChapterIndex!.Value ? resolvedScopedChapters[0] : c).ToList()
            : resolvedScopedChapters;

        response.ProposedChapterCount = finalChapters.Count;
        response.ProposedEngramCount = finalChapters.Sum(c => c.Engrams.Count);
        response.ProposedChapters = finalChapters.Select(ToOutlineDto).ToList();

        return await FunctionResponseFactory.SuccessResponseAsync(request, response, cancellationToken: cancellationToken);
    }

    private static OptimizerChapterInput ToOptimizerChapter(CapabilityOutlineChapterDto chapter) => new()
    {
        Title = chapter.Title,
        Engrams = chapter.Nodes.Select(n => new OptimizerEngramInput
        {
            Title = n.Title,
            Content = n.Content ?? string.Empty,
            IsDidacticContent = n.IsDidacticContent,
        }).ToList(),
    };

    /// <summary>Assigns stable, unique integer Ids to every chapter/Engram
    /// so the optimizer agent can reference them exactly (see
    /// <see cref="OptimizerEngramInput.Id"/>) instead of re-typing titles,
    /// which LLMs do not always reproduce byte-for-byte (e.g. typographic
    /// ligatures in PDF-extracted text).</summary>
    private static void AssignOptimizerIds(List<OptimizerChapterInput> chapters)
    {
        var engramId = 0;
        for (var i = 0; i < chapters.Count; i++)
        {
            chapters[i].Id = i;
            foreach (var engram in chapters[i].Engrams)
            {
                engram.Id = engramId++;
            }
        }
    }

    private static CapabilityOutlineChapterDto ToOutlineDto(OptimizerChapterInput chapter)
    {
        var nodes = chapter.Engrams.Select(e => new CapabilityOutlineNodeDto
        {
            Title = e.Title,
            Content = e.Content,
            IsDidacticContent = e.IsDidacticContent,
            TotalCharacters = e.Content.Length,
            // Rough estimate, same convention already used by the frontend
            // for hand-edited node content (NewStructuredLearningPage.tsx).
            TotalTokens = Math.Max(1, e.Content.Length / 4),
        }).ToList();

        return new CapabilityOutlineChapterDto
        {
            Title = chapter.Title,
            Nodes = nodes,
            TotalCharacters = nodes.Sum(n => n.TotalCharacters),
            TotalTokens = nodes.Sum(n => n.TotalTokens),
        };
    }
}
