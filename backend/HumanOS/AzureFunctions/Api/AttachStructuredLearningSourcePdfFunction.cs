using System.Net;
using System.Text.Json;
using HumanOS.Data;
using HumanOS.Storage;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.EntityFrameworkCore;

namespace HumanOS.AzureFunctions.Api;

/// <summary>
/// POST /studio/structured-learning/{documentId}/source-pdf — attaches (or
/// replaces) the original source PDF for a Structured Learning Document
/// course, including courses created before PDF retention existed or
/// created from the "Texto/idea" entry point (no PDF to begin with). This
/// is the retroactive "attach" path; <see cref="StructuredLearningExtractionService"/>
/// handles automatic retention for newly-created courses.
/// </summary>
public sealed class AttachStructuredLearningSourcePdfFunction
{
    private readonly HumanOsDbContext _dbContext;
    private readonly CapabilityMaterialStorageService _materialStorage;

    public AttachStructuredLearningSourcePdfFunction(HumanOsDbContext dbContext, CapabilityMaterialStorageService materialStorage)
    {
        _dbContext = dbContext;
        _materialStorage = materialStorage;
    }

    public sealed class AttachRequest
    {
        public string FileName { get; set; } = string.Empty;

        public string ContentBase64 { get; set; } = string.Empty;
    }

    [Function("AttachStructuredLearningSourcePdf")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "studio/structured-learning/{documentId:guid}/source-pdf")]
        HttpRequestData request,
        Guid documentId,
        CancellationToken cancellationToken)
    {
        if (!_materialStorage.IsConfigured)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.ServiceUnavailable, "StorageNotConfigured",
                "CapabilityMaterialStorageService is not configured (missing 'DataLakeStorage' connection string).",
                cancellationToken);
        }

        var body = await JsonSerializer.DeserializeAsync<AttachRequest>(
            request.Body,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true },
            cancellationToken) ?? new AttachRequest();

        if (string.IsNullOrWhiteSpace(body.FileName) || string.IsNullOrWhiteSpace(body.ContentBase64))
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "MissingFile",
                "'fileName' and 'contentBase64' are required.", cancellationToken);
        }

        byte[] pdfBytes;
        try
        {
            pdfBytes = Convert.FromBase64String(body.ContentBase64);
        }
        catch (FormatException)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidBase64", "'contentBase64' is not valid base64.", cancellationToken);
        }

        var document = await _dbContext.StructuredLearningDocuments
            .FirstOrDefaultAsync(d => d.StructuredLearningDocumentId == documentId, cancellationToken);

        if (document is null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.NotFound, "StructuredLearningDocumentNotFound",
                "The requested structured learning document was not found.", cancellationToken);
        }

        using var pdfStream = new MemoryStream(pdfBytes);
        var storagePath = await _materialStorage.UploadAsync(
            document.TenantId, body.FileName, pdfStream, "application/pdf", cancellationToken);

        document.SourceDocumentFileName = body.FileName;
        document.SourceDocumentStoragePath = storagePath;
        await _dbContext.SaveChangesAsync(cancellationToken);

        return await FunctionResponseFactory.SuccessResponseAsync(
            request,
            new { document.StructuredLearningDocumentId, document.SourceDocumentFileName },
            cancellationToken: cancellationToken);
    }
}
