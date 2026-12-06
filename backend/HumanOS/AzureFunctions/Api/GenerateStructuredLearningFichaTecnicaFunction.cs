using System.Net;
using System.Text.Json;
using HumanOS.Agents.Studio;
using HumanOS.Data;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.EntityFrameworkCore;

namespace HumanOS.AzureFunctions.Api;

/// <summary>
/// POST /studio/structured-learning/{documentId}/ficha-tecnica (2026-12-01) —
/// generates a complete institutional Ficha Técnica Académica (Tecnológico de
/// Monterrey style) for an already-built Structured Learning course, combining
/// document counts/stats sent by the frontend with the reviewer's modal inputs.
/// See <see cref="StructuredLearningFichaTecnicaAgent"/> for the generation rules.
/// </summary>
public sealed class GenerateStructuredLearningFichaTecnicaFunction
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };
    private readonly StructuredLearningFichaTecnicaAgent _agent;
    private readonly HumanOsDbContext _dbContext;

    public GenerateStructuredLearningFichaTecnicaFunction(StructuredLearningFichaTecnicaAgent agent, HumanOsDbContext dbContext)
    {
        _agent = agent;
        _dbContext = dbContext;
    }

    [Function("GenerateStructuredLearningFichaTecnica")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "studio/structured-learning/{documentId:guid}/ficha-tecnica")]
        HttpRequestData request,
        Guid documentId,
        CancellationToken cancellationToken)
    {
        StructuredLearningFichaTecnicaRequest? body;
        string rawBody;
        try
        {
            using var reader = new StreamReader(request.Body);
            rawBody = await reader.ReadToEndAsync(cancellationToken);
            body = JsonSerializer.Deserialize<StructuredLearningFichaTecnicaRequest>(rawBody, JsonOptions);
        }
        catch (JsonException ex)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidJson", $"Malformed JSON payload: {ex.Message}", cancellationToken);
        }

        if (body is null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "MissingPayload", "A valid Ficha Técnica request payload is required.", cancellationToken);
        }

        if (!_agent.IsConfigured)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.ServiceUnavailable, "AgentNotConfigured", "El agente de Ficha Técnica no está configurado.", cancellationToken);
        }

        try
        {
            var result = await _agent.GenerateAsync(body, cancellationToken);

            // Persist (2026-12-01) — so the reviewer's inputs and the generated
            // document survive a page reload/modal close, instead of living
            // only in the response of this one request.
            var document = await _dbContext.StructuredLearningDocuments
                .FirstOrDefaultAsync(d => d.StructuredLearningDocumentId == documentId, cancellationToken);
            if (document is not null)
            {
                // Store the raw request body as-sent (camelCase, matching the frontend's
                // TS interface) rather than re-serializing the deserialized C# object —
                // which would use PascalCase property names and silently fail to merge
                // back into the frontend's camelCase form state on reload.
                document.FichaTecnicaInputsJson = rawBody;
                document.FichaTecnicaMarkdown = result.MarkdownDocument;
                document.FichaTecnicaGeneratedAtUtc = DateTime.UtcNow;
                await _dbContext.SaveChangesAsync(cancellationToken);
            }

            return await FunctionResponseFactory.SuccessResponseAsync(request, result, HttpStatusCode.OK, cancellationToken);
        }
        catch (Exception ex)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.InternalServerError, "FichaTecnicaGenerationFailed", ex.Message, cancellationToken);
        }
    }
}
