using System.Net;
using HumanOS.Data;
using HumanOS.Services;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;

namespace HumanOS.AzureFunctions.Api;

/// <summary>Structured Learning's "Edit mode" — removes ONE Apply Your Knowledge
/// card (by index), no LLM call.</summary>
public sealed class DeleteStructuredLearningApplyYourKnowledgeCardFunction
{
    private readonly StructuredLearningReviewService _service;
    private readonly HumanOsDbContext _dbContext;

    public DeleteStructuredLearningApplyYourKnowledgeCardFunction(StructuredLearningReviewService service, HumanOsDbContext dbContext)
    {
        _service = service;
        _dbContext = dbContext;
    }

    [Function("DeleteStructuredLearningApplyYourKnowledgeCard")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "delete", Route = "studio/structured-learning/sections/{sectionId:guid}/apply-your-knowledge/cards/{cardIndex:int}")]
        HttpRequestData request,
        Guid sectionId,
        int cardIndex,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await _service.DeleteApplyYourKnowledgeCardAsync(_dbContext, sectionId, cardIndex, cancellationToken);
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
                request, HttpStatusCode.BadRequest, "InvalidCardDelete", ex.Message, cancellationToken);
        }
    }
}
