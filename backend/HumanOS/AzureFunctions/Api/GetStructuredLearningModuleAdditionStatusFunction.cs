using System.Net;
using HumanOS.Services;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;

namespace HumanOS.AzureFunctions.Api;

/// <summary>Polls the live status of an "Add AI module" run — same polling
/// pattern as GetStructuredLearningPedagogyStatusFunction.</summary>
public sealed class GetStructuredLearningModuleAdditionStatusFunction
{
    private readonly StructuredLearningModuleAdditionOrchestrator _orchestrator;

    public GetStructuredLearningModuleAdditionStatusFunction(StructuredLearningModuleAdditionOrchestrator orchestrator)
    {
        _orchestrator = orchestrator;
    }

    [Function("GetStructuredLearningModuleAdditionStatus")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "studio/structured-learning/modules/{runId:guid}/status")]
        HttpRequestData request,
        Guid runId,
        CancellationToken cancellationToken)
    {
        try
        {
            var status = _orchestrator.GetStatus(runId);
            return await FunctionResponseFactory.SuccessResponseAsync(request, status, cancellationToken: cancellationToken);
        }
        catch (InvalidOperationException ex)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.NotFound, "RunNotFound", ex.Message, cancellationToken);
        }
    }
}
