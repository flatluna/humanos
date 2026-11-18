using System.Net;
using HumanOS.Services.EnterpriseEvolution;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;

namespace HumanOS.AzureFunctions.Api.EnterpriseEvolution;

/// <summary>GET /enterprise-evolution/initiatives/{initiativeId} — a single
/// Transformation Initiative by id.</summary>
public sealed class GetTransformationInitiativeFunction
{
    private readonly TransformationInitiativeService _initiativeService;

    public GetTransformationInitiativeFunction(TransformationInitiativeService initiativeService)
    {
        _initiativeService = initiativeService;
    }

    [Function("GetTransformationInitiative")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "enterprise-evolution/initiatives/{initiativeId:guid}")]
        HttpRequestData request,
        Guid initiativeId,
        CancellationToken cancellationToken)
    {
        var initiative = await _initiativeService.GetByIdAsync(initiativeId, cancellationToken);

        if (initiative is null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.NotFound, "TransformationInitiativeNotFound", "The requested initiative was not found.", cancellationToken);
        }

        return await FunctionResponseFactory.SuccessResponseAsync(request, initiative, cancellationToken: cancellationToken);
    }
}
