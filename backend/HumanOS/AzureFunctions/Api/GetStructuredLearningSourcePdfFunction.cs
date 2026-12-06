using System.Net;
using HumanOS.Data;
using HumanOS.Storage;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.EntityFrameworkCore;

namespace HumanOS.AzureFunctions.Api;

/// <summary>
/// GET /studio/structured-learning/{documentId}/source-pdf — streams the
/// original, as-uploaded source PDF a Structured Learning Document course
/// was generated from (2026-11-18), the lighter-weight non-process
/// analogue of GetProcessDocumentEnrichedPdfFunction. 404 when the
/// document has no PDF attached (old document, or created from the
/// "Texto/idea" entry point with nothing to show).
/// </summary>
public sealed class GetStructuredLearningSourcePdfFunction
{
    private readonly HumanOsDbContext _dbContext;
    private readonly CapabilityMaterialStorageService _materialStorage;

    public GetStructuredLearningSourcePdfFunction(HumanOsDbContext dbContext, CapabilityMaterialStorageService materialStorage)
    {
        _dbContext = dbContext;
        _materialStorage = materialStorage;
    }

    [Function("GetStructuredLearningSourcePdf")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "studio/structured-learning/{documentId:guid}/source-pdf")]
        HttpRequestData request,
        Guid documentId,
        CancellationToken cancellationToken)
    {
        var document = await _dbContext.StructuredLearningDocuments
            .AsNoTracking()
            .Where(d => d.StructuredLearningDocumentId == documentId)
            .Select(d => new { d.TenantId, d.SourceDocumentFileName, d.SourceDocumentStoragePath })
            .FirstOrDefaultAsync(cancellationToken);

        if (document is null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.NotFound, "DocumentNotFound",
                $"No StructuredLearningDocument found with id {documentId}.", cancellationToken);
        }

        if (string.IsNullOrWhiteSpace(document.SourceDocumentStoragePath))
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.NotFound, "SourcePdfNotFound",
                "This course has no original source PDF attached.", cancellationToken);
        }

        if (!_materialStorage.IsConfigured)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.ServiceUnavailable, "StorageNotConfigured",
                "CapabilityMaterialStorageService is not configured (missing 'DataLakeStorage' connection string).",
                cancellationToken);
        }

        try
        {
            await using var blobStream = await _materialStorage.DownloadAsync(document.TenantId, document.SourceDocumentStoragePath, cancellationToken);
            using var memory = new MemoryStream();
            await blobStream.CopyToAsync(memory, cancellationToken);
            var bytes = memory.ToArray();

            var response = request.CreateResponse(HttpStatusCode.OK);
            response.Headers.Add("Content-Type", "application/pdf");
            response.Headers.Add("Access-Control-Allow-Origin", "*");
            response.Headers.Add(
                "Content-Disposition",
                $"inline; filename=\"{document.SourceDocumentFileName ?? "original.pdf"}\"");
            response.Headers.Add("Content-Length", bytes.Length.ToString());
            await response.Body.WriteAsync(bytes, cancellationToken);
            return response;
        }
        catch (Azure.RequestFailedException ex) when (ex.Status == (int)HttpStatusCode.NotFound)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.NotFound, "SourcePdfBlobNotFound",
                $"StoragePath '{document.SourceDocumentStoragePath}' has no corresponding blob in Data Lake.", cancellationToken);
        }
    }
}
