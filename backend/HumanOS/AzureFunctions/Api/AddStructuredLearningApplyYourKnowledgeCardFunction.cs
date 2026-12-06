using System.Net;
using System.Text.Json;
using HumanOS.Data;
using HumanOS.Services;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;

namespace HumanOS.AzureFunctions.Api;

public sealed class StructuredLearningApplyYourKnowledgeCardRequest
{
    public string Title { get; set; } = string.Empty;
    public string ProblemStatement { get; set; } = string.Empty;
    public string SolutionText { get; set; } = string.Empty;
    public string? ReflectionPrompt { get; set; }
    public string? IllustrationPrompt { get; set; }

    /// <summary>When set, this is an approved AI preview (from
    /// PreviewStructuredLearningApplyYourKnowledgeCard) whose illustration was
    /// already generated — it is reused as-is and NEVER regenerated.</summary>
    public Guid? IllustrationId { get; set; }
}

/// <summary>Structured Learning's "Edit mode" — appends ONE finished Problem
/// Solving card, either typed directly by the professor ("write it myself",
/// no IllustrationId) or approved from an AI preview (IllustrationId set,
/// reused as-is).</summary>
public sealed class AddStructuredLearningApplyYourKnowledgeCardFunction
{
    private readonly StructuredLearningReviewService _service;
    private readonly HumanOsDbContext _dbContext;

    public AddStructuredLearningApplyYourKnowledgeCardFunction(StructuredLearningReviewService service, HumanOsDbContext dbContext)
    {
        _service = service;
        _dbContext = dbContext;
    }

    [Function("AddStructuredLearningApplyYourKnowledgeCard")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "studio/structured-learning/sections/{sectionId:guid}/apply-your-knowledge/cards/add")]
        HttpRequestData request,
        Guid sectionId,
        CancellationToken cancellationToken)
    {
        StructuredLearningApplyYourKnowledgeCardRequest? body;
        try
        {
            body = await JsonSerializer.DeserializeAsync<StructuredLearningApplyYourKnowledgeCardRequest>(
                request.Body, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }, cancellationToken);
        }
        catch (JsonException)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidJson", "The request body contains invalid JSON.", cancellationToken);
        }

        if (body is null || string.IsNullOrWhiteSpace(body.Title) || string.IsNullOrWhiteSpace(body.ProblemStatement) || string.IsNullOrWhiteSpace(body.SolutionText))
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "MissingFields", "Title, ProblemStatement and SolutionText are required.", cancellationToken);
        }

        try
        {
            var result = await _service.AddApplyYourKnowledgeCardAsync(_dbContext, sectionId, new HumanOS.Agents.Studio.StructuredLearningApplyYourKnowledgeCardDto
            {
                Title = body.Title,
                ProblemStatement = body.ProblemStatement,
                SolutionText = body.SolutionText,
                ReflectionPrompt = body.ReflectionPrompt,
                IllustrationPrompt = body.IllustrationPrompt,
                IllustrationId = body.IllustrationId
            }, cancellationToken);
            return await FunctionResponseFactory.SuccessResponseAsync(request, new StructuredLearningStepDetailDto
            {
                StructuredLearningSectionStepId = result.StructuredLearningSectionStepId,
                StepType = result.StepType.ToString(),
                Content = result.Content,
                StepDataJson = result.StepDataJson
            }, cancellationToken: cancellationToken);
        }
        catch (InvalidOperationException ex)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidCardAdd", ex.Message, cancellationToken);
        }
    }
}
