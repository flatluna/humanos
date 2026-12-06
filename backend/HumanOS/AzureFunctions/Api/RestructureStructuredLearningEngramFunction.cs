using System.Net;
using System.Text.Json;
using HumanOS.Agents.Studio;
using HumanOS.Data;
using HumanOS.Models.Capabilities.Studio;
using HumanOS.Services;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.EntityFrameworkCore;

namespace HumanOS.AzureFunctions.Api;

public sealed class RestructureStructuredLearningEngramRequest
{
    /// <summary>"Split" (exactly one id in <see cref="SectionIds"/>, cut
    /// into <see cref="TargetCount"/> pieces) or "Merge" (2+ ADJACENT ids
    /// in <see cref="SectionIds"/>, same chapter, combined into one).</summary>
    public string Mode { get; set; } = "Split";

    public List<Guid> SectionIds { get; set; } = [];

    /// <summary>Only used when <see cref="Mode"/> is "Split".</summary>
    public int TargetCount { get; set; } = 2;

    /// <summary>False (default) = preview only, nothing persisted. True =
    /// apply the (valid, non-rejected) proposal to the database.</summary>
    public bool Apply { get; set; }
}

public sealed class RestructuredEngramPreviewDto
{
    public string Title { get; set; } = string.Empty;

    public string Content { get; set; } = string.Empty;
}

public sealed class RestructureStructuredLearningEngramResponse
{
    public string Decision { get; set; } = string.Empty;

    public string Rationale { get; set; } = string.Empty;

    public double CoveragePercent { get; set; }

    public List<string> ValidationErrors { get; set; } = [];

    public bool Applied { get; set; }

    public List<RestructuredEngramPreviewDto> ProposedEngrams { get; set; } = [];
}

/// <summary>
/// "Course Structure Optimizer" — Engram level, PUBLISHED course (2026-12-01):
/// proposes a Split (one Engram -> several) or Merge (2+ adjacent Engrams in
/// the SAME chapter -> one) and, only when the caller passes Apply=true AND
/// the proposal is valid/not rejected, persists it against the real
/// <see cref="StructuredLearningDocumentSection"/> rows — deleting the
/// original row(s) and inserting the resolved ones in their place, same
/// SortOrder slot, content sliced/concatenated verbatim by
/// StructuredLearningOptimizationResolver (never rewritten). New rows start
/// with NotStarted pedagogy — their 6 pedagogical steps must be (re)generated
/// afterwards, same as any other newly-added section.
/// </summary>
public sealed class RestructureStructuredLearningEngramFunction
{
    private readonly StructuredLearningCourseOptimizerAgent _agent;
    private readonly HumanOsDbContext _dbContext;

    public RestructureStructuredLearningEngramFunction(StructuredLearningCourseOptimizerAgent agent, HumanOsDbContext dbContext)
    {
        _agent = agent;
        _dbContext = dbContext;
    }

    [Function("RestructureStructuredLearningEngram")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "studio/structured-learning/{documentId:guid}/sections/restructure")]
        HttpRequestData request,
        Guid documentId,
        CancellationToken cancellationToken)
    {
        if (!_agent.IsConfigured)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.ServiceUnavailable, "CourseOptimizerNotConfigured",
                "The Course Structure Optimizer is not configured (missing Azure OpenAI settings).", cancellationToken);
        }

        RestructureStructuredLearningEngramRequest? body;
        try
        {
            body = await JsonSerializer.DeserializeAsync<RestructureStructuredLearningEngramRequest>(
                request.Body, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }, cancellationToken);
        }
        catch (JsonException)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidJson", "The request body contains invalid JSON.", cancellationToken);
        }

        var isSplit = string.Equals(body?.Mode, "Split", StringComparison.OrdinalIgnoreCase);
        var isMerge = string.Equals(body?.Mode, "Merge", StringComparison.OrdinalIgnoreCase);
        if (body is null || (!isSplit && !isMerge))
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidRequest", "'mode' must be 'Split' or 'Merge'.", cancellationToken);
        }

        if (isSplit && (body.SectionIds.Count != 1 || body.TargetCount < 2))
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidRequest",
                "Split requires exactly one 'sectionIds' entry and a 'targetCount' of at least 2.", cancellationToken);
        }

        if (isMerge && body.SectionIds.Count < 2)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidRequest",
                "Merge requires at least two 'sectionIds' entries.", cancellationToken);
        }

        var sections = await _dbContext.StructuredLearningDocumentSections
            .Where(s => s.StructuredLearningDocumentId == documentId && body.SectionIds.Contains(s.StructuredLearningDocumentSectionId))
            .OrderBy(s => s.SortOrder)
            .ToListAsync(cancellationToken);

        if (sections.Count != body.SectionIds.Count)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.NotFound, "SectionNotFound",
                "One or more of the requested sections were not found in this document.", cancellationToken);
        }

        if (sections.Select(s => s.ChapterTitle).Distinct().Count() > 1)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "DifferentChapters",
                "All sections must belong to the same chapter to be restructured together.", cancellationToken);
        }

        var chapterTitle = sections[0].ChapterTitle;
        var sourceChapter = new OptimizerChapterInput
        {
            Id = 0,
            Title = chapterTitle,
            Engrams = sections.Select((s, i) => new OptimizerEngramInput
            {
                Id = i,
                Title = s.SubchapterTitle,
                Content = s.Text,
                IsDidacticContent = true,
            }).ToList(),
        };

        var optimizationRequest = new CourseOptimizationRequest
        {
            TargetEngramCount = isSplit ? body.TargetCount : 1,
            PreserveChapters = true,
            AllowChapterConsolidation = false,
            AllowChapterExpansion = false,
            Granularity = "Balanced",
            Chapters = [sourceChapter],
        };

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

        var (resolvedChapters, validation) = StructuredLearningOptimizationResolver.Resolve([sourceChapter], proposal);
        var isValid = validation.IsValid && !string.Equals(proposal.Decision, "Rejected", StringComparison.OrdinalIgnoreCase);

        var response = new RestructureStructuredLearningEngramResponse
        {
            Decision = isValid ? proposal.Decision : "Rejected",
            Rationale = proposal.Rationale,
            CoveragePercent = validation.CoveragePercent,
            ValidationErrors = validation.Errors,
            ProposedEngrams = isValid
                ? resolvedChapters[0].Engrams.Select(e => new RestructuredEngramPreviewDto { Title = e.Title, Content = e.Content }).ToList()
                : [],
        };

        if (!isValid || !body.Apply)
        {
            return await FunctionResponseFactory.SuccessResponseAsync(request, response, cancellationToken: cancellationToken);
        }

        var insertAtSortOrder = sections[0].SortOrder;
        var tenantId = sections[0].TenantId;
        var capability = sections[0].Capability;
        var pageFrom = sections.Min(s => s.PageFrom);
        var pageTo = sections.Max(s => s.PageTo);

        var newSections = resolvedChapters[0].Engrams.Select((e, i) => new StructuredLearningDocumentSection
        {
            StructuredLearningDocumentSectionId = Guid.NewGuid(),
            StructuredLearningDocumentId = documentId,
            TenantId = tenantId,
            SortOrder = insertAtSortOrder + i,
            ChapterTitle = chapterTitle,
            Capability = capability,
            SubchapterTitle = e.Title,
            Text = e.Content,
            TotalCharacters = e.Content.Length,
            TotalTokens = Math.Max(1, e.Content.Length / 4),
            PageFrom = pageFrom,
            PageTo = pageTo,
            PedagogyStatus = StructuredLearningPedagogyStatus.NotStarted,
            CreatedDate = DateTime.UtcNow,
        }).ToList();

        await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);

        var removedIds = sections.Select(s => s.StructuredLearningDocumentSectionId).ToList();
        await _dbContext.StructuredLearningSectionSteps
            .Where(st => removedIds.Contains(st.StructuredLearningDocumentSectionId))
            .ExecuteDeleteAsync(cancellationToken);
        _dbContext.StructuredLearningDocumentSections.RemoveRange(sections);
        await _dbContext.SaveChangesAsync(cancellationToken);

        _dbContext.StructuredLearningDocumentSections.AddRange(newSections);
        await _dbContext.SaveChangesAsync(cancellationToken);

        // Re-sequence every remaining section in the document so SortOrder
        // stays a dense, gapless sequence after inserting a different
        // number of rows than were removed.
        var allSections = await _dbContext.StructuredLearningDocumentSections
            .Where(s => s.StructuredLearningDocumentId == documentId)
            .OrderBy(s => s.SortOrder)
            .ToListAsync(cancellationToken);
        for (var i = 0; i < allSections.Count; i++)
        {
            allSections[i].SortOrder = i;
        }
        await _dbContext.SaveChangesAsync(cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        response.Applied = true;
        return await FunctionResponseFactory.SuccessResponseAsync(request, response, cancellationToken: cancellationToken);
    }
}
