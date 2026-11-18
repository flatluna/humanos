using HumanOS.Services.EnterpriseEvolution;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;

namespace HumanOS.AzureFunctions.Api.EnterpriseEvolution;

/// <summary>GET /tenants/{tenantId}/enterprise-evolution/initiatives —
/// every non-deleted change for a tenant. Powers the Enterprise Evolution
/// console's initiative list.</summary>
public sealed class GetTransformationInitiativesFunction
{
    private readonly TransformationInitiativeService _initiativeService;

    public GetTransformationInitiativesFunction(TransformationInitiativeService initiativeService)
    {
        _initiativeService = initiativeService;
    }

    [Function("GetTransformationInitiatives")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "tenants/{tenantId:guid}/enterprise-evolution/initiatives")]
        HttpRequestData request,
        Guid tenantId,
        CancellationToken cancellationToken)
    {
        var initiatives = await _initiativeService.GetByTenantAsync(tenantId, cancellationToken);
        return await FunctionResponseFactory.SuccessResponseAsync(request, initiatives, cancellationToken: cancellationToken);
    }
}
