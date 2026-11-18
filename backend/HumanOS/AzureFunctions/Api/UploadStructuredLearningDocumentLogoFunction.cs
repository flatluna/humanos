using System.Net;
using System.Text.Json;
using HumanOS.Data;
using HumanOS.Storage;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.EntityFrameworkCore;

namespace HumanOS.AzureFunctions.Api;

public sealed class UploadStructuredLearningDocumentLogoRequestDto
{
    /// <summary>Base64-encoded PNG bytes of the course logo — same
    /// "always PNG" requirement as CapabilityGraph's own brand logo upload
    /// (see CapabilityGraphIllustrationStorageService.UploadBrandLogoAsync),
    /// since the gpt-image-1.5 image-edit endpoint that consumes this file
    /// as a reference requires a valid PNG.</summary>
    public string LogoImageBase64 { get; set; } = string.Empty;
}

/// <summary>
/// Uploads/replaces a StructuredLearning document's own course logo
/// (2026-11-12) — set by the designer from the course edit page, fed into
/// every subsequent Learn-step scene illustration as a reference image so
/// the brand stays visually consistent (see
/// StructuredLearningProfessorLectureService + StructuredLearningDocument.
/// BrandLogoStoragePath). Reuses CapabilityGraphIllustrationStorageService's
/// existing blob upload plumbing, keyed by this document's own id instead
/// of a CapabilityId (StructuredLearning documents aren't backed by a
/// CapabilityGraph row).
/// </summary>
public sealed class UploadStructuredLearningDocumentLogoFunction
{
    private readonly HumanOsDbContext _dbContext;
    private readonly CapabilityGraphIllustrationStorageService _illustrationStorage;

    public UploadStructuredLearningDocumentLogoFunction(
        HumanOsDbContext dbContext,
        CapabilityGraphIllustrationStorageService illustrationStorage)
    {
        _dbContext = dbContext;
        _illustrationStorage = illustrationStorage;
    }

    [Function("UploadStructuredLearningDocumentLogo")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "studio/structured-learning/{documentId:guid}/logo")]
        HttpRequestData request,
        Guid documentId,
        CancellationToken cancellationToken)
    {
        UploadStructuredLearningDocumentLogoRequestDto? body;
        try
        {
            body = await JsonSerializer.DeserializeAsync<UploadStructuredLearningDocumentLogoRequestDto>(
                request.Body, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }, cancellationToken);
        }
        catch (JsonException)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidRequest", "A valid request body is required.", cancellationToken);
        }

        if (body is null || string.IsNullOrWhiteSpace(body.LogoImageBase64))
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
            .FirstOrDefaultAsync(d => d.StructuredLearningDocumentId == documentId, cancellationToken);

        if (document is null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.NotFound, "DocumentNotFound", $"No document found with id '{documentId}'.", cancellationToken);
        }

        if (!_illustrationStorage.IsConfigured)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.ServiceUnavailable, "StorageUnavailable", "Image storage is not configured.", cancellationToken);
        }

        using var logoStream = new MemoryStream(logoBytes);
        var storagePath = await _illustrationStorage.UploadBrandLogoAsync(document.TenantId, documentId, logoStream, cancellationToken);

        document.BrandLogoStoragePath = storagePath;
        await _dbContext.SaveChangesAsync(cancellationToken);

        return await FunctionResponseFactory.SuccessResponseAsync(request, new { ok = true, storagePath }, cancellationToken: cancellationToken);
    }
}
