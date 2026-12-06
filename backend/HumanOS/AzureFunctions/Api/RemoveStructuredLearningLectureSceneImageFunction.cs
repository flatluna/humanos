using System.Net;
using HumanOS.Services;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;

namespace HumanOS.AzureFunctions.Api;

/// <summary>
/// Removes ONLY the generated image from one scene of the Synced Teaching
/// scene player (2026-11-27, user request) — keeps the scene's text/audio
/// intact, the scene just plays with no image afterward. Distinct from
/// DeleteStructuredLearningLectureSceneFunction (which removes the whole
/// scene) and RegenerateStructuredLearningLectureSceneFunction (which swaps
/// the image for a new one instead of removing it). Always rejects the
/// request if this would leave the Engram's lecture with zero scene images.
/// </summary>
public sealed class RemoveStructuredLearningLectureSceneImageFunction
{
    private readonly StructuredLearningProfessorLectureService _lectureService;

    public RemoveStructuredLearningLectureSceneImageFunction(StructuredLearningProfessorLectureService lectureService)
    {
        _lectureService = lectureService;
    }

    [Function("RemoveStructuredLearningLectureSceneImage")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "delete", Route = "studio/structured-learning/sections/{sectionId:guid}/professor-lecture/scenes/{sceneIndex:int}/image")]
        HttpRequestData request,
        Guid sectionId,
        int sceneIndex,
        CancellationToken cancellationToken)
    {
        try
        {
            await _lectureService.RemoveSceneImageAsync(sectionId, sceneIndex, cancellationToken);
            return await FunctionResponseFactory.SuccessResponseAsync(request, new { }, cancellationToken: cancellationToken);
        }
        catch (KeyNotFoundException ex)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.NotFound, "SectionOrSceneNotFound", ex.Message, cancellationToken);
        }
        catch (InvalidOperationException ex)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "SceneImageRemovalUnavailable", ex.Message, cancellationToken);
        }
    }
}
