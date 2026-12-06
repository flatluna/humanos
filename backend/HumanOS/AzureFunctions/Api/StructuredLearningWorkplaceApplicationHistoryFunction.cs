using System.Net;
using System.Web;
using HumanOS.Services;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Extensions.Logging;

namespace HumanOS.AzureFunctions.Api;

/// <summary>
/// Lists and retrieves past Workplace Application ("In your role") cases — every case ever
/// generated is kept (never overwritten, see StructuredLearningWorkplaceApplicationHistory), so a
/// student can review any past case or generate a new one without losing earlier ones (2026-11-24).
/// </summary>
public sealed class StructuredLearningWorkplaceApplicationHistoryFunction
{
    private readonly StructuredLearningWorkplaceApplicationService _service;
    private readonly ILogger<StructuredLearningWorkplaceApplicationHistoryFunction> _logger;

    public StructuredLearningWorkplaceApplicationHistoryFunction(
        StructuredLearningWorkplaceApplicationService service,
        ILogger<StructuredLearningWorkplaceApplicationHistoryFunction> logger)
    {
        _service = service;
        _logger = logger;
    }

    [Function("ListStructuredLearningWorkplaceApplicationHistory")]
    public async Task<HttpResponseData> RunListAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "studio/structured-learning/sections/{sectionId:guid}/workplace-application/history")]
        HttpRequestData request,
        Guid sectionId,
        CancellationToken cancellationToken)
    {
        var query = HttpUtility.ParseQueryString(request.Url.Query);
        if (!Guid.TryParse(query["personId"] ?? query["studentId"] ?? query["employeeId"], out var personId))
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidRequest", "'personId' is required.", cancellationToken);
        }

        try
        {
            var result = await _service.GetHistoryAsync(sectionId, personId, cancellationToken);
            var response = await FunctionResponseFactory.SuccessResponseAsync(request, result, cancellationToken: cancellationToken);
            response.Headers.Add("Cache-Control", "no-store, no-cache, must-revalidate");
            return response;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to list workplace application history for section {SectionId}", sectionId);
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.InternalServerError, "InternalError", "Failed to list workplace application history.", cancellationToken);
        }
    }

    [Function("GetStructuredLearningWorkplaceApplicationHistoryItem")]
    public async Task<HttpResponseData> RunGetItemAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "studio/structured-learning/sections/{sectionId:guid}/workplace-application/history/{historyId:guid}")]
        HttpRequestData request,
        Guid sectionId,
        Guid historyId,
        CancellationToken cancellationToken)
    {
        var query = HttpUtility.ParseQueryString(request.Url.Query);
        if (!Guid.TryParse(query["personId"] ?? query["studentId"] ?? query["employeeId"], out var personId))
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidRequest", "'personId' is required.", cancellationToken);
        }

        try
        {
            var result = await _service.GetHistoryItemAsync(sectionId, personId, historyId, cancellationToken);
            if (result is null)
            {
                return await FunctionResponseFactory.ErrorResponseAsync(
                    request, HttpStatusCode.NotFound, "HistoryItemNotFound", "This case was not found.", cancellationToken);
            }

            var response = await FunctionResponseFactory.SuccessResponseAsync(request, result, cancellationToken: cancellationToken);
            response.Headers.Add("Cache-Control", "no-store, no-cache, must-revalidate");
            return response;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to get workplace application history item {HistoryId} for section {SectionId}", historyId, sectionId);
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.InternalServerError, "InternalError", "Failed to get workplace application history item.", cancellationToken);
        }
    }
}
