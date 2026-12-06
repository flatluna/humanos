using System.Net;
using System.Text.Json;
using HumanOS.Agents.Studio;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;

namespace HumanOS.AzureFunctions.Api;

/// <summary>
/// POST /studio/structured-learning/{documentId}/ficha-tecnica/suggest-fields
/// (2026-12-01) — the "Sugerir con IA" button in the Ficha Técnica modal: reads
/// the course's name/summary/chapters and proposes values for the modal's form
/// fields (editable afterwards). Deliberately does NOT suggest Coordinadores
/// Académicos or Programas Competidores. See
/// <see cref="StructuredLearningFichaTecnicaFieldSuggestionAgent"/>.
/// </summary>
public sealed class SuggestStructuredLearningFichaTecnicaFieldsFunction
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };
    private readonly StructuredLearningFichaTecnicaFieldSuggestionAgent _agent;

    public SuggestStructuredLearningFichaTecnicaFieldsFunction(StructuredLearningFichaTecnicaFieldSuggestionAgent agent)
    {
        _agent = agent;
    }

    [Function("SuggestStructuredLearningFichaTecnicaFields")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "studio/structured-learning/{documentId:guid}/ficha-tecnica/suggest-fields")]
        HttpRequestData request,
        Guid documentId,
        CancellationToken cancellationToken)
    {
        StructuredLearningFichaTecnicaFieldSuggestionRequest? body;
        try
        {
            body = await JsonSerializer.DeserializeAsync<StructuredLearningFichaTecnicaFieldSuggestionRequest>(request.Body, JsonOptions, cancellationToken);
        }
        catch (JsonException ex)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidJson", $"Malformed JSON payload: {ex.Message}", cancellationToken);
        }

        if (body is null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "MissingPayload", "A valid field-suggestion request payload is required.", cancellationToken);
        }

        if (!_agent.IsConfigured)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.ServiceUnavailable, "AgentNotConfigured", "El agente de sugerencias de Ficha Técnica no está configurado.", cancellationToken);
        }

        try
        {
            var result = await _agent.SuggestAsync(body, cancellationToken);
            return await FunctionResponseFactory.SuccessResponseAsync(request, result, HttpStatusCode.OK, cancellationToken);
        }
        catch (Exception ex)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.InternalServerError, "FichaTecnicaFieldSuggestionFailed", ex.Message, cancellationToken);
        }
    }
}
