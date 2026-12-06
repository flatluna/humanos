using System.Net;
using HumanOS.Data;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.EntityFrameworkCore;

namespace HumanOS.AzureFunctions.Api;

/// <summary>
/// Result of a previously persisted Ficha Técnica Académica for a document, or
/// an "empty" result (HasData = false) when the course has never generated one.
/// </summary>
public sealed class StructuredLearningFichaTecnicaPersistedResult
{
    public bool HasData { get; set; }
    public string? InputsJson { get; set; }
    public string? MarkdownDocument { get; set; }
    public DateTime? GeneratedAtUtc { get; set; }
}

/// <summary>
/// GET /studio/structured-learning/{documentId}/ficha-tecnica (2026-12-01) —
/// returns the last Ficha Técnica Académica generated for this course (inputs
/// + markdown), so the modal can reopen with everything the reviewer already
/// filled in instead of starting blank. See
/// <see cref="GenerateStructuredLearningFichaTecnicaFunction"/> for how it is saved.
/// </summary>
public sealed class GetStructuredLearningFichaTecnicaFunction
{
    private readonly HumanOsDbContext _dbContext;

    public GetStructuredLearningFichaTecnicaFunction(HumanOsDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    [Function("GetStructuredLearningFichaTecnica")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "studio/structured-learning/{documentId:guid}/ficha-tecnica")]
        HttpRequestData request,
        Guid documentId,
        CancellationToken cancellationToken)
    {
        var document = await _dbContext.StructuredLearningDocuments
            .Where(d => d.StructuredLearningDocumentId == documentId)
            .Select(d => new { d.FichaTecnicaInputsJson, d.FichaTecnicaMarkdown, d.FichaTecnicaGeneratedAtUtc })
            .FirstOrDefaultAsync(cancellationToken);

        if (document is null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.NotFound, "DocumentNotFound", "Structured Learning document not found.", cancellationToken);
        }

        var result = new StructuredLearningFichaTecnicaPersistedResult
        {
            HasData = !string.IsNullOrWhiteSpace(document.FichaTecnicaMarkdown),
            InputsJson = document.FichaTecnicaInputsJson,
            MarkdownDocument = document.FichaTecnicaMarkdown,
            GeneratedAtUtc = document.FichaTecnicaGeneratedAtUtc,
        };

        return await FunctionResponseFactory.SuccessResponseAsync(request, result, HttpStatusCode.OK, cancellationToken);
    }
}
