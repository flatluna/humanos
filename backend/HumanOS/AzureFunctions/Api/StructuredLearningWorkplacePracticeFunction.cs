using System.Net;
using System.Text.Json;
using System.Web;
using HumanOS.Contracts.Studio;
using HumanOS.Services;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Extensions.Logging;

namespace HumanOS.AzureFunctions.Api;

/// <summary>"Start My Workplace Application" — Generate Practice / Submit Attempt / list attempts
/// (2026-11-23). See <see cref="StructuredLearningWorkplacePracticeService"/>.</summary>
public sealed class StructuredLearningWorkplacePracticeFunction
{
    private readonly StructuredLearningWorkplacePracticeService _service;
    private readonly ILogger<StructuredLearningWorkplacePracticeFunction> _logger;

    public StructuredLearningWorkplacePracticeFunction(
        StructuredLearningWorkplacePracticeService service,
        ILogger<StructuredLearningWorkplacePracticeFunction> logger)
    {
        _service = service;
        _logger = logger;
    }

    [Function("GetStructuredLearningWorkplacePractice")]
    public async Task<HttpResponseData> RunGetAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "studio/structured-learning/sections/{sectionId:guid}/workplace-application/practice")]
        HttpRequestData request,
        Guid sectionId,
        CancellationToken cancellationToken)
    {
        var query = HttpUtility.ParseQueryString(request.Url.Query);
        if (!Guid.TryParse(query["personId"], out var personId))
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidRequest", "'personId' query parameter is required.", cancellationToken);
        }

        try
        {
            var forceNewCase = bool.TryParse(query["forceNewCase"], out var fnc) && fnc;
            var userScenarioContext = query["userScenarioContext"];
            var result = await _service.GetOrCreatePracticeAsync(sectionId, personId, query["evidenceModality"], forceNewCase, userScenarioContext, cancellationToken);
            var response = await FunctionResponseFactory.SuccessResponseAsync(request, result, cancellationToken: cancellationToken);
            response.Headers.Add("Cache-Control", "no-store, no-cache, must-revalidate");
            return response;
        }
        catch (WorkplacePracticeScenarioNotFoundException)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.NotFound, "WorkplaceScenarioNotGenerated",
                "Generate the Workplace Scenario ('In Your Role') for this section/person before starting a practice.",
                cancellationToken);
        }
        catch (KeyNotFoundException ex)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.NotFound, "SectionNotFound", ex.Message, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to get/create workplace application practice for section {SectionId}", sectionId);
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.InternalServerError, "WorkplacePracticeFailed", ex.Message, cancellationToken);
        }
    }

    [Function("PostStructuredLearningWorkplacePracticeAttempt")]
    public async Task<HttpResponseData> RunSubmitAttemptAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "studio/structured-learning/workplace-application/practice/{practiceId:guid}/attempts")]
        HttpRequestData request,
        Guid practiceId,
        CancellationToken cancellationToken)
    {
        try
        {
            var body = await JsonSerializer.DeserializeAsync<SubmitStructuredLearningWorkplacePracticeAttemptRequest>(
                request.Body, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }, cancellationToken);
            if (body is null || body.PersonId == Guid.Empty || string.IsNullOrWhiteSpace(body.EvidenceText))
            {
                return await FunctionResponseFactory.ErrorResponseAsync(
                    request, HttpStatusCode.BadRequest, "InvalidRequest",
                    "'personId' and 'evidenceText' are required.", cancellationToken);
            }

            var result = await _service.SubmitAttemptAsync(practiceId, body.PersonId, body.EvidenceText, cancellationToken);
            var response = await FunctionResponseFactory.SuccessResponseAsync(request, result, cancellationToken: cancellationToken);
            response.Headers.Add("Cache-Control", "no-store");
            return response;
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(ex, "Invalid workplace practice attempt request for practice {PracticeId}", practiceId);
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidRequest", "Invalid JSON request.", cancellationToken);
        }
        catch (WorkplacePracticeNotFoundException)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.NotFound, "PracticeNotFound", "Practice not found for this person.", cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to grade workplace application practice attempt {PracticeId}", practiceId);
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.InternalServerError, "WorkplacePracticeAttemptFailed", ex.Message, cancellationToken);
        }
    }

    [Function("PostStructuredLearningWorkplacePracticeImprove")]
    public async Task<HttpResponseData> RunImproveAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "studio/structured-learning/workplace-application/practice/{practiceId:guid}/improve")]
        HttpRequestData request,
        Guid practiceId,
        CancellationToken cancellationToken)
    {
        try
        {
            var body = await JsonSerializer.DeserializeAsync<ImproveStructuredLearningWorkplacePracticeAttemptRequest>(
                request.Body, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }, cancellationToken);
            if (body is null || body.PersonId == Guid.Empty)
            {
                return await FunctionResponseFactory.ErrorResponseAsync(
                    request, HttpStatusCode.BadRequest, "InvalidRequest", "'personId' is required.", cancellationToken);
            }

            var result = await _service.ImproveLastAttemptAsync(practiceId, body.PersonId, cancellationToken);
            var response = await FunctionResponseFactory.SuccessResponseAsync(request, result, cancellationToken: cancellationToken);
            response.Headers.Add("Cache-Control", "no-store");
            return response;
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(ex, "Invalid improve-draft request for practice {PracticeId}", practiceId);
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidRequest", "Invalid JSON request.", cancellationToken);
        }
        catch (WorkplacePracticeNotFoundException)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.NotFound, "PracticeNotFound", "Practice not found for this person.", cancellationToken);
        }
        catch (WorkplacePracticeNoAttemptsException)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.Conflict, "NoAttemptsYet", "Submit at least one attempt before requesting an AI-improved draft.", cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to generate improved draft for practice {PracticeId}", practiceId);
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.InternalServerError, "WorkplacePracticeImproveFailed", ex.Message, cancellationToken);
        }
    }

    [Function("GetStructuredLearningWorkplacePracticeAttempts")]
    public async Task<HttpResponseData> RunGetAttemptsAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "studio/structured-learning/workplace-application/practice/{practiceId:guid}/attempts")]
        HttpRequestData request,
        Guid practiceId,
        CancellationToken cancellationToken)
    {
        var query = HttpUtility.ParseQueryString(request.Url.Query);
        if (!Guid.TryParse(query["personId"], out var personId))
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidRequest", "'personId' query parameter is required.", cancellationToken);
        }

        try
        {
            var result = await _service.GetAttemptsAsync(practiceId, personId, cancellationToken);
            var response = await FunctionResponseFactory.SuccessResponseAsync(request, result, cancellationToken: cancellationToken);
            response.Headers.Add("Cache-Control", "no-store, no-cache, must-revalidate");
            return response;
        }
        catch (WorkplacePracticeNotFoundException)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.NotFound, "PracticeNotFound", "Practice not found for this person.", cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to list workplace application practice attempts for practice {PracticeId}", practiceId);
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.InternalServerError, "WorkplacePracticeAttemptsFailed", ex.Message, cancellationToken);
        }
    }

    [Function("GetStructuredLearningWorkplacePracticeHistory")]
    public async Task<HttpResponseData> RunGetHistoryAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "studio/structured-learning/sections/{sectionId:guid}/workplace-application/practice/history")]
        HttpRequestData request,
        Guid sectionId,
        CancellationToken cancellationToken)
    {
        var query = HttpUtility.ParseQueryString(request.Url.Query);
        if (!Guid.TryParse(query["personId"], out var personId))
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidRequest", "'personId' query parameter is required.", cancellationToken);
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
            _logger.LogError(ex, "Failed to list workplace application practice history for section {SectionId}", sectionId);
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.InternalServerError, "WorkplacePracticeHistoryFailed", ex.Message, cancellationToken);
        }
    }

    [Function("GetStructuredLearningWorkplacePracticeHistoryItem")]
    public async Task<HttpResponseData> RunGetHistoryItemAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "studio/structured-learning/sections/{sectionId:guid}/workplace-application/practice/history/{practiceId:guid}")]
        HttpRequestData request,
        Guid sectionId,
        Guid practiceId,
        CancellationToken cancellationToken)
    {
        var query = HttpUtility.ParseQueryString(request.Url.Query);
        if (!Guid.TryParse(query["personId"], out var personId))
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidRequest", "'personId' query parameter is required.", cancellationToken);
        }

        try
        {
            var result = await _service.GetHistoryItemAsync(sectionId, personId, practiceId, cancellationToken);
            if (result is null)
            {
                return await FunctionResponseFactory.ErrorResponseAsync(
                    request, HttpStatusCode.NotFound, "PracticeNotFound", "Practice case not found for this person.", cancellationToken);
            }

            var response = await FunctionResponseFactory.SuccessResponseAsync(request, result, cancellationToken: cancellationToken);
            response.Headers.Add("Cache-Control", "no-store, no-cache, must-revalidate");
            return response;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to get workplace application practice history item {PracticeId}", practiceId);
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.InternalServerError, "WorkplacePracticeHistoryFailed", ex.Message, cancellationToken);
        }
    }

    /// <summary>Deletes one past practice case and all of its attempts (2026-11-25) — lets the
    /// student/admin remove a case they no longer want kept in "Past practices".</summary>
    [Function("DeleteStructuredLearningWorkplacePracticeHistoryItem")]
    public async Task<HttpResponseData> RunDeleteHistoryItemAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "delete", Route = "studio/structured-learning/sections/{sectionId:guid}/workplace-application/practice/history/{practiceId:guid}")]
        HttpRequestData request,
        Guid sectionId,
        Guid practiceId,
        CancellationToken cancellationToken)
    {
        var query = HttpUtility.ParseQueryString(request.Url.Query);
        if (!Guid.TryParse(query["personId"], out var personId))
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidRequest", "'personId' query parameter is required.", cancellationToken);
        }

        try
        {
            await _service.DeletePracticeCaseAsync(sectionId, personId, practiceId, cancellationToken);
            var response = request.CreateResponse(HttpStatusCode.NoContent);
            response.Headers.Add("Cache-Control", "no-store");
            return response;
        }
        catch (WorkplacePracticeNotFoundException)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.NotFound, "PracticeNotFound", "Practice case not found for this person.", cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to delete workplace application practice case {PracticeId}", practiceId);
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.InternalServerError, "WorkplacePracticeDeleteFailed", ex.Message, cancellationToken);
        }
    }

    /// <summary>Deletes one individual attempt within a practice case (2026-11-25) — the case
    /// itself and its other attempts are kept.</summary>
    [Function("DeleteStructuredLearningWorkplacePracticeAttempt")]
    public async Task<HttpResponseData> RunDeleteAttemptAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "delete", Route = "studio/structured-learning/workplace-application/practice/{practiceId:guid}/attempts/{attemptId:guid}")]
        HttpRequestData request,
        Guid practiceId,
        Guid attemptId,
        CancellationToken cancellationToken)
    {
        var query = HttpUtility.ParseQueryString(request.Url.Query);
        if (!Guid.TryParse(query["personId"], out var personId))
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidRequest", "'personId' query parameter is required.", cancellationToken);
        }

        try
        {
            await _service.DeleteAttemptAsync(practiceId, personId, attemptId, cancellationToken);
            var response = request.CreateResponse(HttpStatusCode.NoContent);
            response.Headers.Add("Cache-Control", "no-store");
            return response;
        }
        catch (WorkplacePracticeNotFoundException)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.NotFound, "PracticeNotFound", "Practice not found for this person.", cancellationToken);
        }
        catch (WorkplacePracticeAttemptNotFoundException)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.NotFound, "AttemptNotFound", "Attempt not found for this practice.", cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to delete workplace application practice attempt {AttemptId}", attemptId);
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.InternalServerError, "WorkplacePracticeDeleteFailed", ex.Message, cancellationToken);
        }
    }
}
