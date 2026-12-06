using System.Net;
using System.Text.Json;
using HumanOS.Agents.Studio;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;

namespace HumanOS.AzureFunctions.Api;

public sealed class ImproveOutlineEngramFunction
{
    private readonly EngramImprovementAgent _agent;

    public ImproveOutlineEngramFunction(EngramImprovementAgent agent)
    {
        _agent = agent;
    }

    [Function("ImproveOutlineEngram")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "studio/engram-improvement/propose")]
        HttpRequestData request,
        CancellationToken cancellationToken)
    {
        if (!_agent.IsConfigured)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request,
                HttpStatusCode.ServiceUnavailable,
                "EngramImprovementNotConfigured",
                "The Engram improvement agent is not configured.",
                cancellationToken);
        }

        EngramImprovementRequest? body;
        try
        {
            body = await JsonSerializer.DeserializeAsync<EngramImprovementRequest>(
                request.Body,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true },
                cancellationToken);
        }
        catch (JsonException)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidJson", "The request body is invalid JSON.", cancellationToken);
        }

        if (body is null ||
            body.ChapterEngrams.Count == 0 ||
            body.SelectedEngramIndex < 0 ||
            body.SelectedEngramIndex >= body.ChapterEngrams.Count ||
            string.IsNullOrWhiteSpace(body.UserInstruction))
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request,
                HttpStatusCode.BadRequest,
                "InvalidRequest",
                "ChapterEngrams, a valid SelectedEngramIndex, and UserInstruction are required.",
                cancellationToken);
        }

        body.LanguageCode = body.LanguageCode.Trim().ToLowerInvariant() == "en" ? "en" : "es";
        body.ImageCount = Math.Clamp(body.ImageCount, 1, 3);

        if (body.UseBingSearch && !_agent.CanSearchWeb)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request,
                HttpStatusCode.ServiceUnavailable,
                "BingSearchNotConfigured",
                "Bing Search was requested but web grounding is not configured.",
                cancellationToken);
        }

        if (body.GenerateImages && !_agent.CanGenerateImages)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request,
                HttpStatusCode.ServiceUnavailable,
                "ImageGenerationNotConfigured",
                "Image generation was requested but the illustration service is not configured.",
                cancellationToken);
        }

        var result = await _agent.ImproveAsync(body, cancellationToken);
        return await FunctionResponseFactory.SuccessResponseAsync(
            request, result.Proposal, cancellationToken: cancellationToken);
    }
}
