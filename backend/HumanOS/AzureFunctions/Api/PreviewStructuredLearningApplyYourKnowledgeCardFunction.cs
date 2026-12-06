using System.Net;
using System.Text.Json;
using HumanOS.Data;
using HumanOS.Services;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;

namespace HumanOS.AzureFunctions.Api;

public sealed class PreviewStructuredLearningApplyYourKnowledgeCardRequest
{
    public string LanguageCode { get; set; } = "en";

    /// <summary>Optional professor instruction describing what this
    /// specific problem should be about (topic, angle, difficulty) —
    /// passed straight through to the Apply Your Knowledge agent.</summary>
    public string? AdditionalInstruction { get; set; }
}

public sealed class StructuredLearningApplyYourKnowledgeCardPreviewResponse
{
    public string Title { get; set; } = string.Empty;
    public string ProblemStatement { get; set; } = string.Empty;
    public string SolutionText { get; set; } = string.Empty;
    public string? ReflectionPrompt { get; set; }
    public string? IllustrationPrompt { get; set; }
    public Guid? IllustrationId { get; set; }
}

/// <summary>Apply Your Knowledge's "Generate one problem" button (2026-11-30,
/// one-at-a-time per the professor's explicit approve/reject workflow) —
/// the agent drafts ONE problem + solution + a real diagram/sketch
/// illustration, grounded in the Teaching step's own text plus its real
/// images. Nothing is added to the step yet; the Studio UI shows this
/// preview and the professor must call
/// AddStructuredLearningApplyYourKnowledgeCard (Approve) to keep it, or simply
/// discard it client-side and generate another one to reject it.</summary>
public sealed class PreviewStructuredLearningApplyYourKnowledgeCardFunction
{
    private readonly StructuredLearningReviewService _service;
    private readonly HumanOsDbContext _dbContext;

    public PreviewStructuredLearningApplyYourKnowledgeCardFunction(StructuredLearningReviewService service, HumanOsDbContext dbContext)
    {
        _service = service;
        _dbContext = dbContext;
    }

    [Function("PreviewStructuredLearningApplyYourKnowledgeCard")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "studio/structured-learning/sections/{sectionId:guid}/apply-your-knowledge/preview")]
        HttpRequestData request,
        Guid sectionId,
        CancellationToken cancellationToken)
    {
        PreviewStructuredLearningApplyYourKnowledgeCardRequest? body;
        try
        {
            body = await JsonSerializer.DeserializeAsync<PreviewStructuredLearningApplyYourKnowledgeCardRequest>(
                request.Body, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }, cancellationToken);
        }
        catch (JsonException)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidJson", "The request body contains invalid JSON.", cancellationToken);
        }

        var languageCode = string.IsNullOrWhiteSpace(body?.LanguageCode) ? "en" : body!.LanguageCode;

        try
        {
            var card = await _service.PreviewApplyYourKnowledgeCardAsync(
                _dbContext, sectionId, languageCode, body?.AdditionalInstruction, cancellationToken);
            return await FunctionResponseFactory.SuccessResponseAsync(request, new StructuredLearningApplyYourKnowledgeCardPreviewResponse
            {
                Title = card.Title,
                ProblemStatement = card.ProblemStatement,
                SolutionText = card.SolutionText,
                ReflectionPrompt = card.ReflectionPrompt,
                IllustrationPrompt = card.IllustrationPrompt,
                IllustrationId = card.IllustrationId
            }, cancellationToken: cancellationToken);
        }
        catch (InvalidOperationException ex)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "ApplyYourKnowledgePreviewFailed", ex.Message, cancellationToken);
        }
    }
}
