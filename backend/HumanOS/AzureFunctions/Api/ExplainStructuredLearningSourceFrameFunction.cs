using System.Net;
using HumanOS.Data;
using HumanOS.Models.Capabilities.Studio;
using HumanOS.Storage;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace HumanOS.AzureFunctions.Api;

public sealed class ExplainStructuredLearningSourceFrameResponseDto
{
    /// <summary>This attached image's OWN standalone explanation text (2026-11-12, revised).
    /// Never appended to the Teaching step's narration — the main lesson image/lecture are
    /// untouched. The frontend shows this next to the image's thumbnail.</summary>
    public string ExplanationText { get; set; } = string.Empty;

    /// <summary>True if a standalone audio clip for this explanation was synthesized and is
    /// available via GetStructuredLearningIllustrationExplanationAudio; false if speech
    /// synthesis wasn't configured or failed (text-only explanation in that case).</summary>
    public bool HasAudio { get; set; }

    /// <summary>Source URLs used to enrich the explanation with live web research findings
    /// beyond what's literally visible in the image (2026-11-12). Empty if web search wasn't
    /// configured or found nothing.</summary>
    public List<string> Citations { get; set; } = [];

    /// <summary>True if this explanation's text was also fed into the Knowledge Graph entity
    /// extractor for this Engram (2026-11-28, best-effort — false if extraction isn't
    /// configured or failed; the explanation itself is still saved either way).</summary>
    public bool KnowledgeGraphUpdated { get; set; }
}

/// <summary>
/// Explicit, opt-in "Explain with AI" reviewer action (2026-11-12, revised) — sends ONE
/// already-attached image (Purpose=SourceDocument) to
/// <see cref="HumanOS.Agents.Studio.AttachedImageExplanationAgent"/> (vision) and produces
/// its OWN standalone explanation text + audio clip, stored on the illustration row itself.
/// The Engram's main lesson image and Teaching step narration/audio are NEVER touched by
/// this. Deliberately NOT triggered automatically on upload (see
/// AddStructuredLearningSourceFrameFunction) — the reviewer decides, one image at a time,
/// which attached images are worth the extra LLM/TTS cost. Capped at 3 explained images per
/// Engram (StructuredLearningDocumentSection); the 4th+ request is rejected with
/// MaxExplainedImagesReached. Re-running this on an already-explained image (2026-11-16,
/// "Regenerate" button) OVERWRITES its previous explanation text/audio — it does not count
/// as a new slot against the per-Engram cap.
/// </summary>
public sealed class ExplainStructuredLearningSourceFrameFunction
{
    private const int MaxExplainedImagesPerEngram = 3;

    private readonly HumanOsDbContext _dbContext;
    private readonly CapabilityGraphIllustrationStorageService _illustrationStorage;
    private readonly HumanOS.Services.StructuredLearningProfessorLectureService _lectureService;
    private readonly HumanOS.Services.StructuredLearningEntityExtractionService _entityExtraction;
    private readonly HumanOS.Services.StructuredLearningConnectionExtractionService _connectionExtraction;
    private readonly HumanOS.Services.StructuredLearningKnowledgeFactGenerationService _knowledgeFactGeneration;
    private readonly ILogger<ExplainStructuredLearningSourceFrameFunction> _logger;

    public ExplainStructuredLearningSourceFrameFunction(
        HumanOsDbContext dbContext,
        CapabilityGraphIllustrationStorageService illustrationStorage,
        HumanOS.Services.StructuredLearningProfessorLectureService lectureService,
        HumanOS.Services.StructuredLearningEntityExtractionService entityExtraction,
        HumanOS.Services.StructuredLearningConnectionExtractionService connectionExtraction,
        HumanOS.Services.StructuredLearningKnowledgeFactGenerationService knowledgeFactGeneration,
        ILogger<ExplainStructuredLearningSourceFrameFunction> logger)
    {
        _dbContext = dbContext;
        _illustrationStorage = illustrationStorage;
        _lectureService = lectureService;
        _entityExtraction = entityExtraction;
        _connectionExtraction = connectionExtraction;
        _knowledgeFactGeneration = knowledgeFactGeneration;
        _logger = logger;
    }

    [Function("ExplainStructuredLearningSourceFrame")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "studio/structured-learning/source-frames/{illustrationId:guid}/explain")]
        HttpRequestData request,
        Guid illustrationId,
        CancellationToken cancellationToken)
    {
        if (!_illustrationStorage.IsConfigured)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "StorageNotConfigured", "Image storage is not configured.", cancellationToken);
        }

        var illustration = await _dbContext.StructuredLearningIllustrations
            .FirstOrDefaultAsync(i => i.StructuredLearningIllustrationId == illustrationId, cancellationToken);
        if (illustration is null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.NotFound, "IllustrationNotFound", $"Illustration '{illustrationId}' was not found.", cancellationToken);
        }

        var sectionId = illustration.StructuredLearningDocumentSectionId;
        // Soft-deleted (IsExcludedFromGeneration) images are hidden from the gallery and
        // don't count toward the cap — otherwise explaining images, deleting them, and
        // re-attaching new ones would eventually lock out the Engram forever. Re-running
        // "Explain with AI" on an already-explained image (2026-11-16) doesn't add a NEW
        // explained image, so it's excluded from its own count here — otherwise the very
        // last slot's own re-run would spuriously trip the cap.
        var explainedCount = await _dbContext.StructuredLearningIllustrations
            .CountAsync(i => i.StructuredLearningDocumentSectionId == sectionId && i.IsExplainedByAi && !i.IsExcludedFromGeneration
                && i.StructuredLearningIllustrationId != illustrationId, cancellationToken);
        if (explainedCount >= MaxExplainedImagesPerEngram)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "MaxExplainedImagesReached",
                $"At most {MaxExplainedImagesPerEngram} attached images can be explained by AI per Engram.", cancellationToken);
        }

        byte[] imageBytes;
        try
        {
            var content = await _illustrationStorage.DownloadIllustrationBytesAsync(illustration.StoragePath, cancellationToken);
            imageBytes = content.ToArray();
        }
        catch (Azure.RequestFailedException ex) when (ex.Status == (int)HttpStatusCode.NotFound)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.NotFound, "ImageBlobNotFound",
                $"StoragePath '{illustration.StoragePath}' has no corresponding blob in Data Lake.", cancellationToken);
        }

        string? updatedContent;
        HumanOS.Services.StructuredLearningProfessorLectureService.AttachedImageExplanationOutcome? outcome;
        try
        {
            // Images uploaded through this gallery are always stored/served as PNG
            // (see GetStructuredLearningIllustrationImageFunction), regardless of the
            // original file's format.
            outcome = await _lectureService.ExplainAttachedImageAsync(
                sectionId, illustrationId, imageBytes, "image/png", explainedCount + 1, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to generate the AI explanation for attached image {IllustrationId} in section {SectionId}.", illustrationId, sectionId);
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.InternalServerError, "ExplanationFailed", "Failed to generate the AI explanation for this image.", cancellationToken);
        }

        if (outcome is null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "SectionOrTeachingStepNotFound",
                "Could not locate this image's section or Teaching step.", cancellationToken);
        }

        illustration.IsExplainedByAi = true;
        illustration.AiExplanationText = outcome.Text;
        illustration.AiExplanationAudioStoragePath = outcome.AudioStoragePath;
        illustration.AiExplanationCitationsJson = outcome.Citations.Count > 0
            ? System.Text.Json.JsonSerializer.Serialize(outcome.Citations)
            : null;
        // Keep the AI's own explanation as the illustration's Caption too, when the
        // reviewer didn't already provide one, so it also shows next to the thumbnail.
        if (string.IsNullOrWhiteSpace(illustration.Caption))
        {
            illustration.Caption = outcome.Text.Length > 500 ? outcome.Text[^500..] : outcome.Text;
        }
        await _dbContext.SaveChangesAsync(cancellationToken);

        // Knowledge Graph enrichment (2026-11-28, best-effort) — this explanation is
        // genuinely new knowledge about the Engram that never existed in the source
        // document text, so feed it to the entity extractor too. Never blocks or fails
        // the explanation itself if the Knowledge Graph isn't configured or errors out.
        var knowledgeGraphUpdated = false;
        if (_entityExtraction.IsConfigured)
        {
            try
            {
                // Genuinely incremental entity extraction (2026-11-28, 2nd fix) —
                // ExtractForSectionAsync's entity persistence does a FULL REPLACE of every
                // entity link for sectionId (see StructuredLearningEntityExtractionService.
                // PersistEntitiesAsync). The first attempt at fixing this fed it every
                // explained image's combined text as additionalContext, hoping a bigger
                // context would make the LLM re-mention everything — but re-extraction
                // over a large combined block is NOT guaranteed to re-mention every
                // previously-found entity, so entities from earlier images still got
                // silently dropped on the next full-replace. ExtractIncrementalForSectionAsync
                // scopes extraction to JUST this image's own text and only ADDS links,
                // never removing any — mirrors the already-incremental connections flow below.
                await _entityExtraction.ExtractIncrementalForSectionAsync(sectionId, outcome.Text, cancellationToken);
                knowledgeGraphUpdated = true;

                // Incremental Connections + Facts (2026-11-28) — unlike the
                // from-scratch generation pipeline and the manual "Regenerate
                // Graph and Knowledge Facts" button (both still use the full
                // delete-then-regenerate methods, untouched), this flow only
                // ADDS: it scopes the connection extractor to the entities
                // actually mentioned in this image's own explanation text, so
                // a single "Explain with AI" click never wipes/rebuilds the
                // whole Engram's Knowledge Graph — just links the new
                // concepts in. Much faster, and never touches pre-existing
                // connections/facts.
                if (_connectionExtraction.IsConfigured)
                {
                    var mentionedEntityIds = await _entityExtraction.FindEntitiesMentionedInTextAsync(sectionId, outcome.Text, cancellationToken);
                    if (mentionedEntityIds.Count > 0)
                    {
                        var newConnectionIds = await _connectionExtraction.ExtractIncrementalForSectionAsync(
                            sectionId, new HashSet<Guid>(mentionedEntityIds), cancellationToken, outcome.Text);
                        if (newConnectionIds.Count > 0 && _knowledgeFactGeneration.IsConfigured)
                        {
                            await _knowledgeFactGeneration.GenerateIncrementalFactsForNewConnectionsAsync(sectionId, newConnectionIds, cancellationToken, outcome.Text);
                        }
                    }
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "Failed to refresh the Knowledge Graph from attached image {IllustrationId}'s AI explanation in section {SectionId}.", illustrationId, sectionId);
            }
        }

        return await FunctionResponseFactory.SuccessResponseAsync(request, new ExplainStructuredLearningSourceFrameResponseDto
        {
            ExplanationText = outcome.Text,
            HasAudio = !string.IsNullOrWhiteSpace(outcome.AudioStoragePath),
            Citations = [.. outcome.Citations],
            KnowledgeGraphUpdated = knowledgeGraphUpdated
        }, HttpStatusCode.OK, cancellationToken: cancellationToken);
    }
}
