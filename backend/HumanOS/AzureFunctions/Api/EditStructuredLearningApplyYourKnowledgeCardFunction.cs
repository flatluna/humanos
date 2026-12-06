using System.Net;
using System.Text.Json;
using HumanOS.Data;
using HumanOS.Services;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;

namespace HumanOS.AzureFunctions.Api;

/// <summary>Structured Learning's "Edit mode" — patches ONE Apply Your Knowledge
/// card's fields (by index); a changed IllustrationPrompt regenerates that
/// card's image, every other card untouched.</summary>
public sealed class EditStructuredLearningApplyYourKnowledgeCardFunction
{
    private readonly StructuredLearningReviewService _service;
    private readonly HumanOsDbContext _dbContext;

    public EditStructuredLearningApplyYourKnowledgeCardFunction(StructuredLearningReviewService service, HumanOsDbContext dbContext)
    {
        _service = service;
        _dbContext = dbContext;
    }

    [Function("EditStructuredLearningApplyYourKnowledgeCard")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "studio/structured-learning/sections/{sectionId:guid}/apply-your-knowledge/cards/{cardIndex:int}/edit")]
        HttpRequestData request,
        Guid sectionId,
        int cardIndex,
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
            var result = await _service.EditApplyYourKnowledgeCardAsync(_dbContext, sectionId, cardIndex, new HumanOS.Agents.Studio.StructuredLearningApplyYourKnowledgeCardDto
            {
                Title = body.Title,
                ProblemStatement = body.ProblemStatement,
                SolutionText = body.SolutionText,
                ReflectionPrompt = body.ReflectionPrompt,
                IllustrationPrompt = body.IllustrationPrompt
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
                request, HttpStatusCode.BadRequest, "InvalidCardEdit", ex.Message, cancellationToken);
        }
    }
}
