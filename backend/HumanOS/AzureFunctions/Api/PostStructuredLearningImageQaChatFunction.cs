using System.Net;
using System.Text.Json;
using HumanOS.Services;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Extensions.Logging;

namespace HumanOS.AzureFunctions.Api;

public sealed class PostStructuredLearningImageQaChatRequest
{
    public Guid? PersonId { get; set; }

    public string Message { get; set; } = string.Empty;

    public List<ImageQaChatHistoryEntry> History { get; set; } = [];

    /// <summary>The real engram visit (StructuredLearningEngramSession) this
    /// turn happened during — token usage is accumulated under this session
    /// instead of a lifetime-per-person bucket. Null if the frontend hasn't
    /// started a session yet.</summary>
    public Guid? EngramSessionId { get; set; }
}

public sealed class PostStructuredLearningImageQaChatResponse
{
    public string Message { get; set; } = string.Empty;
}

/// <summary>
/// "Ask about this image" text chat (2026-11-13) — a focused Q&amp;A agent
/// scoped to ONE attached image, grounded in its own AI explanation +
/// citations plus the full Engram text as secondary context (see
/// StructuredLearningImageQaChatService). Sibling of
/// PostStructuredLearningQaChatFunction, but keyed by illustrationId
/// instead of stepId since attached images live at the Section level.
/// </summary>
public sealed class PostStructuredLearningImageQaChatFunction
{
    private readonly StructuredLearningImageQaChatService _chatService;
    private readonly ILogger<PostStructuredLearningImageQaChatFunction> _logger;

    public PostStructuredLearningImageQaChatFunction(
        StructuredLearningImageQaChatService chatService,
        ILogger<PostStructuredLearningImageQaChatFunction> logger)
    {
        _chatService = chatService;
        _logger = logger;
    }

    [Function("PostStructuredLearningImageQaChat")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "structured-learning/illustrations/{illustrationId:guid}/qa-chat")]
        HttpRequestData request,
        Guid illustrationId,
        CancellationToken cancellationToken)
    {
        if (!_chatService.IsConfigured)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request,
                HttpStatusCode.ServiceUnavailable,
                "ImageQaNotConfigured",
                "The 'Ask about this image' agent is not configured. Verify Azure OpenAI credentials.",
                cancellationToken);
        }

        PostStructuredLearningImageQaChatRequest? body;
        try
        {
            body = await JsonSerializer.DeserializeAsync<PostStructuredLearningImageQaChatRequest>(
                request.Body,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true },
                cancellationToken);
        }
        catch (JsonException)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidJson", "The request body contains invalid JSON.", cancellationToken);
        }

        if (body is null || string.IsNullOrWhiteSpace(body.Message))
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "MissingFields", "Message is required.", cancellationToken);
        }

        try
        {
            var answer = await _chatService.AskAsync(illustrationId, body.PersonId, body.Message, body.History, cancellationToken, body.EngramSessionId);
            return await FunctionResponseFactory.SuccessResponseAsync(
                request, new PostStructuredLearningImageQaChatResponse { Message = answer }, cancellationToken: cancellationToken);
        }
        catch (KeyNotFoundException ex)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.NotFound, "ImageNotFound", ex.Message, cancellationToken);
        }
        catch (InvalidOperationException ex)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "ImageNotExplainedYet", ex.Message, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to answer 'Ask about this image' chat for illustration {IllustrationId}", illustrationId);
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.InternalServerError, "ImageQaChatFailed", ex.Message, cancellationToken);
        }
    }
}
