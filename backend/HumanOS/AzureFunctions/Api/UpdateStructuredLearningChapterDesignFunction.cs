using System.Net;
using System.Text.Json;
using HumanOS.Data;
using HumanOS.Services;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.EntityFrameworkCore;

namespace HumanOS.AzureFunctions.Api;

public sealed class UpdateStructuredLearningChapterDesignRequestDto
{
    /// <summary>Must match an existing StructuredLearningDocumentSection.ChapterTitle
    /// exactly (plain string match — chapters aren't a separate entity).</summary>
    public string ChapterTitle { get; set; } = string.Empty;

    /// <summary>Free-text desired setting/style for this chapter's own Learn-step
    /// illustrations — overrides the course-level ImageStyleDescription for
    /// Engrams in this chapter only. Null/empty clears the override (falls
    /// back to the course-level description again).</summary>
    public string? ImageStyleDescription { get; set; }
}

/// <summary>
/// Saves (or clears) a single chapter/module's own ImageStyleDescription
/// override (2026-11-12) — see
/// <see cref="HumanOS.Models.Capabilities.Studio.StructuredLearningChapterDesign"/>.
/// Logo uploads for a chapter use the separate
/// UploadStructuredLearningChapterLogoFunction endpoint (binary payload,
/// same split as the course-level logo/description endpoints).
/// </summary>
public sealed class UpdateStructuredLearningChapterDesignFunction
{
    private readonly HumanOsDbContext _dbContext;
    private readonly StructuredLearningChapterDesignService _chapterDesignService;

    public UpdateStructuredLearningChapterDesignFunction(
        HumanOsDbContext dbContext,
        StructuredLearningChapterDesignService chapterDesignService)
    {
        _dbContext = dbContext;
        _chapterDesignService = chapterDesignService;
    }

    [Function("UpdateStructuredLearningChapterDesign")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "studio/structured-learning/{documentId:guid}/chapters/design")]
        HttpRequestData request,
        Guid documentId,
        CancellationToken cancellationToken)
    {
        UpdateStructuredLearningChapterDesignRequestDto? body;
        try
        {
            body = await JsonSerializer.DeserializeAsync<UpdateStructuredLearningChapterDesignRequestDto>(
                request.Body, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }, cancellationToken);
        }
        catch (JsonException)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidRequest", "A valid request body is required.", cancellationToken);
        }

        if (body is null || string.IsNullOrWhiteSpace(body.ChapterTitle))
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "ChapterTitleRequired", "'chapterTitle' is required.", cancellationToken);
        }

        if (body.ImageStyleDescription is { Length: > 2000 })
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "ImageStyleDescriptionTooLong", "'imageStyleDescription' must be 2000 characters or fewer.", cancellationToken);
        }

        var documentExists = await _dbContext.StructuredLearningDocuments
            .AnyAsync(d => d.StructuredLearningDocumentId == documentId, cancellationToken);

        if (!documentExists)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.NotFound, "DocumentNotFound", $"No document found with id '{documentId}'.", cancellationToken);
        }

        await _chapterDesignService.SetImageStyleDescriptionAsync(
            documentId, body.ChapterTitle.Trim(), body.ImageStyleDescription, cancellationToken);

        return await FunctionResponseFactory.SuccessResponseAsync(request, new { ok = true }, cancellationToken: cancellationToken);
    }
}
