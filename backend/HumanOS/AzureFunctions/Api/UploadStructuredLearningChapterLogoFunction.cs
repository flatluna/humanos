using System.Net;
using System.Text.Json;
using HumanOS.Data;
using HumanOS.Services;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.EntityFrameworkCore;

namespace HumanOS.AzureFunctions.Api;

public sealed class UploadStructuredLearningChapterLogoRequestDto
{
    public string ChapterTitle { get; set; } = string.Empty;

    /// <summary>Base64-encoded PNG bytes of the chapter's own logo — same
    /// "always PNG" requirement as the course-level logo (the gpt-image-1.5
    /// image-edit endpoint that consumes this file as a reference requires
    /// a valid PNG).</summary>
    public string LogoImageBase64 { get; set; } = string.Empty;
}

/// <summary>
/// Uploads/replaces a single chapter/module's own logo (2026-11-12) — see
/// <see cref="HumanOS.Models.Capabilities.Studio.StructuredLearningChapterDesign"/>.
/// Overrides the course-level StructuredLearningDocument.BrandLogoStoragePath
/// for every Engram in this chapter only.
/// </summary>
public sealed class UploadStructuredLearningChapterLogoFunction
{
    private readonly HumanOsDbContext _dbContext;
    private readonly StructuredLearningChapterDesignService _chapterDesignService;

    public UploadStructuredLearningChapterLogoFunction(
        HumanOsDbContext dbContext,
        StructuredLearningChapterDesignService chapterDesignService)
    {
        _dbContext = dbContext;
        _chapterDesignService = chapterDesignService;
    }

    [Function("UploadStructuredLearningChapterLogo")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "studio/structured-learning/{documentId:guid}/chapters/design/logo")]
        HttpRequestData request,
        Guid documentId,
        CancellationToken cancellationToken)
    {
        UploadStructuredLearningChapterLogoRequestDto? body;
        try
        {
            body = await JsonSerializer.DeserializeAsync<UploadStructuredLearningChapterLogoRequestDto>(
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

        if (string.IsNullOrWhiteSpace(body.LogoImageBase64))
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "LogoRequired", "'logoImageBase64' is required.", cancellationToken);
        }

        byte[] logoBytes;
        try
        {
            logoBytes = Convert.FromBase64String(body.LogoImageBase64);
        }
        catch (FormatException)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidLogoImage", "'logoImageBase64' is not valid base64.", cancellationToken);
        }

        var document = await _dbContext.StructuredLearningDocuments
            .AsNoTracking()
            .FirstOrDefaultAsync(d => d.StructuredLearningDocumentId == documentId, cancellationToken);

        if (document is null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.NotFound, "DocumentNotFound", $"No document found with id '{documentId}'.", cancellationToken);
        }

        var storagePath = await _chapterDesignService.SetLogoAsync(
            documentId, body.ChapterTitle.Trim(), logoBytes, document.TenantId, cancellationToken);

        return await FunctionResponseFactory.SuccessResponseAsync(request, new { ok = true, storagePath }, cancellationToken: cancellationToken);
    }
}
