using System.Net;
using System.Text.Json;
using HumanOS.Services;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;

namespace HumanOS.AzureFunctions.Api;

/// <summary>
/// Requests cooperative cancellation of an in-progress Step 3 (pedagogy
/// generation) run (2026-11-30) — lets a designer stop a long-running
/// generation they started by mistake, or want to pause to regenerate
/// Knowledge Facts first, instead of waiting for all N engrams to finish.
/// </summary>
public sealed class CancelStructuredLearningPedagogyFunction
{
    private readonly StructuredLearningPedagogyOrchestrator _orchestrator;

    public CancelStructuredLearningPedagogyFunction(StructuredLearningPedagogyOrchestrator orchestrator)
    {
        _orchestrator = orchestrator;
    }

    public sealed class CancelRequest
    {
        public Guid RunId { get; set; }
    }

    [Function("CancelStructuredLearningPedagogy")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "studio/structured-learning/pedagogy/cancel")]
        HttpRequestData request,
        CancellationToken cancellationToken)
    {
        var body = await JsonSerializer.DeserializeAsync<CancelRequest>(
            request.Body, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }, cancellationToken);

        if (body is null || body.RunId == Guid.Empty)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidRequest", "'runId' is required.", cancellationToken);
        }

        var cancelled = _orchestrator.Cancel(body.RunId);
        return await FunctionResponseFactory.SuccessResponseAsync(request, new { Cancelled = cancelled }, cancellationToken: cancellationToken);
    }
}
