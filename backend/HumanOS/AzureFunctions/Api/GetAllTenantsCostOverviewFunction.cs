using HumanOS.Services;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;

namespace HumanOS.AzureFunctions.Api;

/// <summary>GET /tenants/cost-overview — ranks every tenant/company by
/// estimated "courses taken" spend so a platform admin can compare
/// companies at a glance. See
/// <see cref="StructuredLearningEngramStatsService.GetAllTenantsCostOverviewAsync"/>.
/// Complements the per-tenant <see cref="GetTenantCourseConsumptionTotalsFunction"/>.</summary>
public sealed class GetAllTenantsCostOverviewFunction
{
    private readonly StructuredLearningEngramStatsService _statsService;

    public GetAllTenantsCostOverviewFunction(StructuredLearningEngramStatsService statsService)
    {
        _statsService = statsService;
    }

    [Function("GetAllTenantsCostOverview")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "tenants/cost-overview")]
        HttpRequestData request,
        CancellationToken cancellationToken)
    {
        var overview = await _statsService.GetAllTenantsCostOverviewAsync(cancellationToken);
        return await FunctionResponseFactory.SuccessResponseAsync(request, overview, cancellationToken: cancellationToken);
    }
}
