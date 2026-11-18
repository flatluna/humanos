using System.Net;
using HumanOS.Data;
using HumanOS.Storage;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.EntityFrameworkCore;

namespace HumanOS.AzureFunctions.Api;

/// <summary>
/// Streams ONE manually-attached image's OWN standalone "Explain with AI" audio clip
/// (2026-11-12, revised) — completely separate from the Engram's main lecture.mp3, set by
/// ExplainStructuredLearningSourceFrameFunction on <c>AiExplanationAudioStoragePath</c>.
/// </summary>
public sealed class GetStructuredLearningIllustrationExplanationAudioFunction
{
    private readonly HumanOsDbContext _dbContext;
    private readonly CapabilityGraphIllustrationStorageService _storageService;

    public GetStructuredLearningIllustrationExplanationAudioFunction(
        HumanOsDbContext dbContext,
        CapabilityGraphIllustrationStorageService storageService)
    {
        _dbContext = dbContext;
        _storageService = storageService;
    }

    [Function("GetStructuredLearningIllustrationExplanationAudio")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "studio/structured-learning/source-frames/{illustrationId:guid}/explanation-audio")]
        HttpRequestData request,
        Guid illustrationId,
        CancellationToken cancellationToken)
    {
        if (!_storageService.IsConfigured)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.ServiceUnavailable, "StorageNotConfigured", "Data Lake is not configured.", cancellationToken);
        }

        var storagePath = await _dbContext.StructuredLearningIllustrations
            .AsNoTracking()
            .Where(i => i.StructuredLearningIllustrationId == illustrationId)
            .Select(i => i.AiExplanationAudioStoragePath)
            .FirstOrDefaultAsync(cancellationToken);

        if (string.IsNullOrWhiteSpace(storagePath))
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.NotFound, "AudioNotFound", "No explanation audio is available for this image.", cancellationToken);
        }

        try
        {
            // Buffered download + real Range/206 support via HttpRangeSupport (2026-11-18) —
            // Content-Length alone isn't enough for <audio>.duration; Chrome probes the end of
            // MP3s via a Range request to compute duration when there's no exact duration in
            // the file header. Same fix as GetStructuredLearningSectionAudioFunction.
            var content = await _storageService.DownloadIllustrationBytesAsync(storagePath, cancellationToken);
            return await HttpRangeSupport.WriteRangeableResponseAsync(
                request, content.ToMemory(), "audio/mpeg", "no-cache, no-store, must-revalidate", cancellationToken);
        }
        catch (Azure.RequestFailedException ex) when (ex.Status == (int)HttpStatusCode.NotFound)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.NotFound, "AudioBlobNotFound",
                $"Explanation audio blob '{storagePath}' was not found in Data Lake.", cancellationToken);
        }
    }
}
