using System.Net;
using HumanOS.Services;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;

namespace HumanOS.AzureFunctions.Api;

/// <summary>
/// Projects Grow's real runtime usage into one complete student journey
/// for fast, normal, and slow learning profiles.
/// </summary>
public sealed class GetCourseCostSimulationFunction
{
    private readonly StructuredLearningEngramStatsService _statsService;

    public GetCourseCostSimulationFunction(StructuredLearningEngramStatsService statsService)
    {
        _statsService = statsService;
    }

    [Function("GetCourseCostSimulation")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", "post", Route = "tenants/{tenantId:guid}/course-cost-simulation")]
        HttpRequestData request,
        Guid tenantId,
        CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(request.Query["courseId"], out var courseId))
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidRequest",
                "'courseId' query parameter is required.", cancellationToken);
        }

        StructuredLearningEngramStatsService.CourseCostSimulationRequest? body = null;
        if (string.Equals(request.Method, "POST", StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                body = await request.ReadFromJsonAsync<StructuredLearningEngramStatsService.CourseCostSimulationRequest>(cancellationToken);
            }
            catch (System.Text.Json.JsonException)
            {
                return await FunctionResponseFactory.ErrorResponseAsync(
                    request, HttpStatusCode.BadRequest, "InvalidRequest",
                    "The simulation assumptions JSON is invalid.", cancellationToken);
            }
        }

        StructuredLearningEngramStatsService.CourseCostSimulationResult? simulation;
        try
        {
            simulation = await _statsService.SimulateCourseCostAsync(tenantId, courseId, body, cancellationToken);
        }
        catch (ArgumentException exception)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidAssumptions",
                exception.Message, cancellationToken);
        }
        if (simulation is null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.NotFound, "CourseNotFound",
                "The selected course does not exist or has no Engrams.", cancellationToken);
        }

        return await FunctionResponseFactory.SuccessResponseAsync(request, simulation, cancellationToken: cancellationToken);
    }
}
