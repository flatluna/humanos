using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using HumanOS.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace HumanOS.Storage;

/// <summary>
/// Stores CapabilityGraphNode illustration images in Azure Data Lake / Blob
/// Storage. Images are NEVER stored in SQL — only their StoragePath (plus
/// generation metadata) is persisted as <see cref="HumanOS.Models.Capabilities.Graph.CapabilityGraphNodeIllustration"/>.
///
/// Container: "capability-graphs" (fixed, lowercase — Azure Blob Storage
/// requirement). Blob path uses IDs only, never human-readable names, so
/// paths stay stable across renames and don't leak content through the URL:
///
///   {tenantId}/{capabilityId}/{nodeId}/image-{NN}.png
///
/// Reuses the same "DataLakeStorage" connection string as
/// <see cref="RoleDocumentStorageService"/>.
/// </summary>
public sealed class CapabilityGraphIllustrationStorageService
{
    private const string ContainerName = "capability-graphs";

    private readonly BlobServiceClient? _blobServiceClient;

    public CapabilityGraphIllustrationStorageService(IConfiguration configuration)
    {
        var connectionString = configuration["DataLakeStorage"];

        _blobServiceClient = string.IsNullOrWhiteSpace(connectionString)
            ? null
            : new BlobServiceClient(connectionString);
    }

    public bool IsConfigured => _blobServiceClient is not null;

    /// <summary>
    /// Uploads one illustration image and returns its blob StoragePath
    /// (to be saved on a CapabilityGraphNodeIllustration row).
    /// </summary>
    public async Task<string> UploadIllustrationAsync(
        Guid tenantId,
        Guid capabilityId,
        Guid nodeId,
        int imageIndex,
        Stream imageContent,
        string contentType = "image/png",
        CancellationToken cancellationToken = default)
    {
        if (_blobServiceClient is null)
        {
            throw new InvalidOperationException(
                "Data Lake storage is not configured. Set the 'DataLakeStorage' " +
                "connection string application setting.");
        }

        var containerClient = _blobServiceClient.GetBlobContainerClient(ContainerName);
        await containerClient.CreateIfNotExistsAsync(cancellationToken: cancellationToken);

        var blobPath = $"{tenantId:D}/{capabilityId:D}/{nodeId:D}/image-{imageIndex:D2}.png";
        var blobClient = containerClient.GetBlobClient(blobPath);

        await blobClient.UploadAsync(
            imageContent,
            new BlobUploadOptions
            {
                HttpHeaders = new BlobHttpHeaders { ContentType = contentType },
            },
            cancellationToken);

        return blobPath;
    }

    /// <summary>Same as <see cref="UploadIllustrationAsync"/> but for a
    /// generated video file (2026-08-21 — Google Veo) — same container/path
    /// shape, just an ".mp4" extension and "video-" prefix instead of
    /// "image-" so both media types can coexist side by side for one
    /// section without colliding. Path is keyed by the video's OWN Guid
    /// (2026-08-22 fix — was a COUNT-based sequential index, which raced:
    /// two videos generated close together both computed the same count
    /// before either row was saved, producing the SAME blob path and
    /// silently overwriting one video's bytes with the other's).</summary>
    public async Task<string> UploadVideoAsync(
        Guid tenantId,
        Guid capabilityId,
        Guid nodeId,
        Guid videoId,
        Stream videoContent,
        string contentType = "video/mp4",
        CancellationToken cancellationToken = default)
    {
        if (_blobServiceClient is null)
        {
            throw new InvalidOperationException(
                "Data Lake storage is not configured. Set the 'DataLakeStorage' " +
                "connection string application setting.");
        }

        var containerClient = _blobServiceClient.GetBlobContainerClient(ContainerName);
        await containerClient.CreateIfNotExistsAsync(cancellationToken: cancellationToken);

        var blobPath = $"{tenantId:D}/{capabilityId:D}/{nodeId:D}/video-{videoId:D}.mp4";
        var blobClient = containerClient.GetBlobClient(blobPath);

        await blobClient.UploadAsync(
            videoContent,
            new BlobUploadOptions
            {
                HttpHeaders = new BlobHttpHeaders { ContentType = contentType },
            },
            cancellationToken);

        return blobPath;
    }

    /// <summary>
    /// Uploads an engram professor lecture audio file (speech) to Azure Data Lake
    /// under {tenantId}/{capabilityId}/{nodeId}/speech/lecture.mp3.
    /// </summary>
    public async Task<string> UploadLectureAudioAsync(
        Guid tenantId,
        Guid capabilityId,
        Guid nodeId,
        Stream audioContent,
        string contentType = "audio/mpeg",
        CancellationToken cancellationToken = default)
    {
        if (_blobServiceClient is null)
        {
            throw new InvalidOperationException(
                "Data Lake storage is not configured. Set the 'DataLakeStorage' " +
                "connection string application setting.");
        }

        var containerClient = _blobServiceClient.GetBlobContainerClient(ContainerName);
        await containerClient.CreateIfNotExistsAsync(cancellationToken: cancellationToken);

        var blobPath = $"{tenantId:D}/{capabilityId:D}/{nodeId:D}/speech/lecture.mp3";
        var blobClient = containerClient.GetBlobClient(blobPath);

        await blobClient.UploadAsync(
            audioContent,
            new BlobUploadOptions
            {
                HttpHeaders = new BlobHttpHeaders { ContentType = contentType },
            },
            cancellationToken);

        return blobPath;
    }

    /// <summary>Same as <see cref="UploadLectureAudioAsync(Guid,Guid,Guid,Stream,string,CancellationToken)"/>
    /// but for ONE manually-attached image's OWN standalone "Explain with AI" audio clip
    /// (2026-11-12, revised) — completely separate from the Engram's lecture.mp3, keyed by
    /// illustrationId so each of up to 3 explained images per Engram has its own coexisting
    /// file under {tenantId}/{capabilityId}/{nodeId}/speech/explanation-{illustrationId}.mp3.</summary>
    public async Task<string> UploadIllustrationExplanationAudioAsync(
        Guid tenantId,
        Guid capabilityId,
        Guid nodeId,
        Guid illustrationId,
        Stream audioContent,
        string contentType = "audio/mpeg",
        CancellationToken cancellationToken = default)
    {
        if (_blobServiceClient is null)
        {
            throw new InvalidOperationException(
                "Data Lake storage is not configured. Set the 'DataLakeStorage' " +
                "connection string application setting.");
        }

        var containerClient = _blobServiceClient.GetBlobContainerClient(ContainerName);
        await containerClient.CreateIfNotExistsAsync(cancellationToken: cancellationToken);

        var blobPath = $"{tenantId:D}/{capabilityId:D}/{nodeId:D}/speech/explanation-{illustrationId:D}.mp3";
        var blobClient = containerClient.GetBlobClient(blobPath);

        await blobClient.UploadAsync(
            audioContent,
            new BlobUploadOptions
            {
                HttpHeaders = new BlobHttpHeaders { ContentType = contentType },
            },
            cancellationToken);

        return blobPath;
    }

    /// <summary>Same as <see cref="UploadLectureAudioAsync(Guid,Guid,Guid,Stream,string,CancellationToken)"/>
    /// but for ONE scene's own short audio clip (2026-10-08 — synced image+audio Teaching
    /// player): path is keyed by sceneIndex so every scene's clip coexists side by side
    /// under {tenantId}/{capabilityId}/{nodeId}/speech/scene-{sceneIndex:D2}.mp3, instead of
    /// all scenes overwriting the single "lecture.mp3" path.</summary>
    public async Task<string> UploadLectureSceneAudioAsync(
        Guid tenantId,
        Guid capabilityId,
        Guid nodeId,
        int sceneIndex,
        Stream audioContent,
        string contentType = "audio/mpeg",
        CancellationToken cancellationToken = default)
    {
        if (_blobServiceClient is null)
        {
            throw new InvalidOperationException(
                "Data Lake storage is not configured. Set the 'DataLakeStorage' " +
                "connection string application setting.");
        }

        var containerClient = _blobServiceClient.GetBlobContainerClient(ContainerName);
        await containerClient.CreateIfNotExistsAsync(cancellationToken: cancellationToken);

        var blobPath = $"{tenantId:D}/{capabilityId:D}/{nodeId:D}/speech/scene-{sceneIndex:D2}.mp3";
        var blobClient = containerClient.GetBlobClient(blobPath);

        await blobClient.UploadAsync(
            audioContent,
            new BlobUploadOptions
            {
                HttpHeaders = new BlobHttpHeaders { ContentType = contentType },
            },
            cancellationToken);

        return blobPath;
    }

    /// <summary>Same idea as <see cref="UploadLectureSceneAudioAsync"/> but for
    /// one YoungLearner Engram Card's own short "Profe" audio clip (2026-10-08),
    /// under {tenantId}/{capabilityId}/{nodeId}/speech/card-{cardIndex:D2}.mp3 —
    /// a separate path segment from "scene-" so a Teaching step that happens to
    /// carry both Scenes and Cards never has its blobs collide.</summary>
    public async Task<string> UploadLectureCardAudioAsync(
        Guid tenantId,
        Guid capabilityId,
        Guid nodeId,
        int cardIndex,
        Stream audioContent,
        string contentType = "audio/mpeg",
        CancellationToken cancellationToken = default)
    {
        if (_blobServiceClient is null)
        {
            throw new InvalidOperationException(
                "Data Lake storage is not configured. Set the 'DataLakeStorage' " +
                "connection string application setting.");
        }

        var containerClient = _blobServiceClient.GetBlobContainerClient(ContainerName);
        await containerClient.CreateIfNotExistsAsync(cancellationToken: cancellationToken);

        var blobPath = $"{tenantId:D}/{capabilityId:D}/{nodeId:D}/speech/card-{cardIndex:D2}.mp3";
        var blobClient = containerClient.GetBlobClient(blobPath);

        await blobClient.UploadAsync(
            audioContent,
            new BlobUploadOptions
            {
                HttpHeaders = new BlobHttpHeaders { ContentType = contentType },
            },
            cancellationToken);

        return blobPath;
    }

    /// <summary>Same idea as <see cref="UploadLectureCardAudioAsync"/> but for
    /// one Concept card's domain-agnostic RecognitionCue clip (2026-10-08 —
    /// see EngramCard.RecognitionCue), under
    /// {tenantId}/{capabilityId}/{nodeId}/speech/card-{cardIndex:D2}-cue.mp3 —
    /// a separate blob so playing the cue alone (for a later Grouping card's
    /// tap-to-select game) never also plays this card's full Explanation and
    /// gives away the answer.</summary>
    public async Task<string> UploadCardRecognitionCueAudioAsync(
        Guid tenantId,
        Guid capabilityId,
        Guid nodeId,
        int cardIndex,
        Stream audioContent,
        string contentType = "audio/mpeg",
        CancellationToken cancellationToken = default)
    {
        if (_blobServiceClient is null)
        {
            throw new InvalidOperationException(
                "Data Lake storage is not configured. Set the 'DataLakeStorage' " +
                "connection string application setting.");
        }

        var containerClient = _blobServiceClient.GetBlobContainerClient(ContainerName);
        await containerClient.CreateIfNotExistsAsync(cancellationToken: cancellationToken);

        var blobPath = $"{tenantId:D}/{capabilityId:D}/{nodeId:D}/speech/card-{cardIndex:D2}-cue.mp3";
        var blobClient = containerClient.GetBlobClient(blobPath);

        await blobClient.UploadAsync(
            audioContent,
            new BlobUploadOptions
            {
                HttpHeaders = new BlobHttpHeaders { ContentType = contentType },
            },
            cancellationToken);

        return blobPath;
    }

    /// <summary>Same idea as <see cref="UploadCardRecognitionCueAudioAsync"/>
    /// but for one card's standalone real sound-effect clip (2026-10-08 — see
    /// EngramCard.SoundEffectLabel/SoundEffectStoragePath), under
    /// {tenantId}/{capabilityId}/{nodeId}/speech/card-{cardIndex:D2}-sfx.mp3 —
    /// stored separately from the combined narration+effect clip at
    /// AudioStoragePath so the effect alone can be replayed/reused later
    /// (e.g. by a future recognition game).</summary>
    public async Task<string> UploadCardSoundEffectAudioAsync(
        Guid tenantId,
        Guid capabilityId,
        Guid nodeId,
        int cardIndex,
        Stream audioContent,
        string contentType = "audio/mpeg",
        CancellationToken cancellationToken = default)
    {
        if (_blobServiceClient is null)
        {
            throw new InvalidOperationException(
                "Data Lake storage is not configured. Set the 'DataLakeStorage' " +
                "connection string application setting.");
        }

        var containerClient = _blobServiceClient.GetBlobContainerClient(ContainerName);
        await containerClient.CreateIfNotExistsAsync(cancellationToken: cancellationToken);

        var blobPath = $"{tenantId:D}/{capabilityId:D}/{nodeId:D}/speech/card-{cardIndex:D2}-sfx.mp3";
        var blobClient = containerClient.GetBlobClient(blobPath);

        await blobClient.UploadAsync(
            audioContent,
            new BlobUploadOptions
            {
                HttpHeaders = new BlobHttpHeaders { ContentType = contentType },
            },
            cancellationToken);

        return blobPath;
    }

    /// <summary>Same idea as <see cref="UploadIllustrationAsync"/> but for one
    /// YoungLearner Engram Card's own illustration (2026-10-08), under
    /// {tenantId}/{capabilityId}/{nodeId}/image-card-{cardIndex:D2}.png — a
    /// separate filename prefix from "image-" (Scenes) so both can coexist.</summary>
    public async Task<string> UploadCardIllustrationAsync(
        Guid tenantId,
        Guid capabilityId,
        Guid nodeId,
        int cardIndex,
        Stream imageContent,
        string contentType = "image/png",
        CancellationToken cancellationToken = default)
    {
        if (_blobServiceClient is null)
        {
            throw new InvalidOperationException(
                "Data Lake storage is not configured. Set the 'DataLakeStorage' " +
                "connection string application setting.");
        }

        var containerClient = _blobServiceClient.GetBlobContainerClient(ContainerName);
        await containerClient.CreateIfNotExistsAsync(cancellationToken: cancellationToken);

        var blobPath = $"{tenantId:D}/{capabilityId:D}/{nodeId:D}/image-card-{cardIndex:D2}.png";
        var blobClient = containerClient.GetBlobClient(blobPath);

        await blobClient.UploadAsync(
            imageContent,
            new BlobUploadOptions
            {
                HttpHeaders = new BlobHttpHeaders { ContentType = contentType },
            },
            cancellationToken);

        return blobPath;
    }

    /// <summary>
    /// Uploads a personalized workplace application audio file to Azure Data Lake
    /// under {tenantId}/{capabilityId}/{nodeId}/workplace/{personId}/application.mp3.
    /// </summary>
    public async Task<string> UploadWorkplaceAudioAsync(
        Guid tenantId,
        Guid capabilityId,
        Guid nodeId,
        Guid personId,
        Stream audioContent,
        string contentType = "audio/mpeg",
        CancellationToken cancellationToken = default)
    {
        if (_blobServiceClient is null)
        {
            throw new InvalidOperationException("Data Lake storage is not configured.");
        }

        var containerClient = _blobServiceClient.GetBlobContainerClient(ContainerName);
        await containerClient.CreateIfNotExistsAsync(cancellationToken: cancellationToken);

        var blobPath = $"{tenantId:D}/{capabilityId:D}/{nodeId:D}/workplace/{personId:D}/application.mp3";
        var blobClient = containerClient.GetBlobClient(blobPath);

        // Delete existing blob first if present to ensure clean recreation
        await blobClient.DeleteIfExistsAsync(cancellationToken: cancellationToken);

        await blobClient.UploadAsync(
            audioContent,
            new BlobUploadOptions
            {
                HttpHeaders = new BlobHttpHeaders { ContentType = contentType },
            },
            cancellationToken);

        return blobPath;
    }

    /// <summary>
    /// Uploads a personalized workplace application JSON file to Azure Data Lake
    /// under {tenantId}/{capabilityId}/{nodeId}/workplace/{personId}/application.json.
    /// </summary>
    public async Task<string> UploadWorkplaceJsonAsync(
        Guid tenantId,
        Guid capabilityId,
        Guid nodeId,
        Guid personId,
        string jsonContent,
        CancellationToken cancellationToken = default)
    {
        if (_blobServiceClient is null)
        {
            throw new InvalidOperationException("Data Lake storage is not configured.");
        }

        var containerClient = _blobServiceClient.GetBlobContainerClient(ContainerName);
        await containerClient.CreateIfNotExistsAsync(cancellationToken: cancellationToken);

        var blobPath = $"{tenantId:D}/{capabilityId:D}/{nodeId:D}/workplace/{personId:D}/application.json";
        var blobClient = containerClient.GetBlobClient(blobPath);

        using var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(jsonContent));
        await blobClient.UploadAsync(
            stream,
            new BlobUploadOptions
            {
                HttpHeaders = new BlobHttpHeaders { ContentType = "application/json; charset=utf-8" },
            },
            cancellationToken);

        return blobPath;
    }

    /// <summary>
    /// Downloads a previously-uploaded JSON file from Azure Data Lake as string, or null if not found.
    /// </summary>
    public async Task<string?> DownloadWorkplaceJsonAsync(
        Guid tenantId,
        Guid capabilityId,
        Guid nodeId,
        Guid personId,
        CancellationToken cancellationToken = default)
    {
        if (_blobServiceClient is null) return null;

        var containerClient = _blobServiceClient.GetBlobContainerClient(ContainerName);
        var blobPath = $"{tenantId:D}/{capabilityId:D}/{nodeId:D}/workplace/{personId:D}/application.json";
        var blobClient = containerClient.GetBlobClient(blobPath);

        if (!await blobClient.ExistsAsync(cancellationToken))
        {
            return null;
        }

        var response = await blobClient.DownloadContentAsync(cancellationToken);
        return response.Value.Content.ToString();
    }

    public string GetWorkplaceAudioStoragePath(Guid tenantId, Guid capabilityId, Guid nodeId, Guid personId) =>
        $"{tenantId:D}/{capabilityId:D}/{nodeId:D}/workplace/{personId:D}/application.mp3";

    public string GetWorkplaceJsonStoragePath(Guid tenantId, Guid capabilityId, Guid nodeId, Guid personId) =>
        $"{tenantId:D}/{capabilityId:D}/{nodeId:D}/workplace/{personId:D}/application.json";

    /// <summary>Uploads one CQI Type 6 ("The Verifier") extra example illustration tied to the
    /// employee's own job role — path {tenantId}/{capabilityId}/{nodeId}/workplace/{personId}/cqi-example-{NN}.png.
    /// Distinct from the per-node illustrations so it never collides with the Studio pipeline's images.</summary>
    public async Task<string> UploadWorkplaceExampleImageAsync(
        Guid tenantId,
        Guid capabilityId,
        Guid nodeId,
        Guid personId,
        int imageIndex,
        Stream imageContent,
        string contentType = "image/png",
        CancellationToken cancellationToken = default)
    {
        if (_blobServiceClient is null)
        {
            throw new InvalidOperationException("Data Lake storage is not configured.");
        }

        var containerClient = _blobServiceClient.GetBlobContainerClient(ContainerName);
        await containerClient.CreateIfNotExistsAsync(cancellationToken: cancellationToken);

        var blobPath = GetWorkplaceExampleImageStoragePath(tenantId, capabilityId, nodeId, personId, imageIndex);
        var blobClient = containerClient.GetBlobClient(blobPath);
        await blobClient.DeleteIfExistsAsync(cancellationToken: cancellationToken);

        await blobClient.UploadAsync(
            imageContent,
            new BlobUploadOptions { HttpHeaders = new BlobHttpHeaders { ContentType = contentType } },
            cancellationToken);

        return blobPath;
    }

    public string GetWorkplaceExampleImageStoragePath(Guid tenantId, Guid capabilityId, Guid nodeId, Guid personId, int imageIndex) =>
        $"{tenantId:D}/{capabilityId:D}/{nodeId:D}/workplace/{personId:D}/cqi-example-{imageIndex:D2}.png";

    /// <summary>Overwrites an EXISTING video blob at a known StoragePath in
    /// place (2026-08-22) — used for in-place edits like trimming, where
    /// the illustration row/id/path must stay the same, only the bytes
    /// change.</summary>
    public async Task OverwriteVideoAsync(string storagePath, Stream videoContent, CancellationToken cancellationToken = default)
    {
        if (_blobServiceClient is null)
        {
            throw new InvalidOperationException(
                "Data Lake storage is not configured. Set the 'DataLakeStorage' " +
                "connection string application setting.");
        }

        var containerClient = _blobServiceClient.GetBlobContainerClient(ContainerName);
        var blobClient = containerClient.GetBlobClient(storagePath);

        await blobClient.UploadAsync(
            videoContent,
            new BlobUploadOptions { HttpHeaders = new BlobHttpHeaders { ContentType = "video/mp4" } },
            cancellationToken);
    }

    /// <summary>
    /// Uploads a single course-level cover image representing the WHOLE
    /// capability (distinct from per-node illustrations) and returns its
    /// blob StoragePath (to be saved on CapabilityGraph.CoverImageStoragePath).
    /// Same "capability-graphs" container, path shape
    /// "{tenantId}/{capabilityId}/cover.png" (no nodeId segment).
    /// </summary>
    public async Task<string> UploadCoverImageAsync(
        Guid tenantId,
        Guid capabilityId,
        Stream imageContent,
        string contentType = "image/png",
        CancellationToken cancellationToken = default)
    {
        if (_blobServiceClient is null)
        {
            throw new InvalidOperationException(
                "Data Lake storage is not configured. Set the 'DataLakeStorage' " +
                "connection string application setting.");
        }

        var containerClient = _blobServiceClient.GetBlobContainerClient(ContainerName);
        await containerClient.CreateIfNotExistsAsync(cancellationToken: cancellationToken);

        var blobPath = $"{tenantId:D}/{capabilityId:D}/cover.png";
        var blobClient = containerClient.GetBlobClient(blobPath);

        await blobClient.UploadAsync(
            imageContent,
            new BlobUploadOptions
            {
                HttpHeaders = new BlobHttpHeaders { ContentType = contentType },
            },
            cancellationToken);

        return blobPath;
    }

    /// <summary>Downloads a previously-uploaded illustration image by its StoragePath.</summary>
    public async Task<Stream> DownloadIllustrationAsync(
        string storagePath,
        CancellationToken cancellationToken = default)
    {
        if (_blobServiceClient is null)
        {
            throw new InvalidOperationException(
                "Data Lake storage is not configured. Set the 'DataLakeStorage' " +
                "connection string application setting.");
        }

        var containerClient = _blobServiceClient.GetBlobContainerClient(ContainerName);
        var blobClient = containerClient.GetBlobClient(storagePath);

        var response = await blobClient.DownloadStreamingAsync(cancellationToken: cancellationToken);
        return response.Value.Content;
    }

    /// <summary>Same blob as <see cref="DownloadIllustrationAsync"/> but
    /// buffered into memory with its exact byte length known upfront
    /// (2026-08-22) — needed by callers that must set a real Content-Length/
    /// Accept-Ranges response instead of chunked transfer, which browsers
    /// require to reliably locate a trailing 'moov' atom in an .mp4 whose
    /// metadata wasn't written "faststart" (the video plays but its audio
    /// track silently fails to be recognized otherwise).</summary>
    public async Task<BinaryData> DownloadIllustrationBytesAsync(
        string storagePath,
        CancellationToken cancellationToken = default)
    {
        if (_blobServiceClient is null)
        {
            throw new InvalidOperationException(
                "Data Lake storage is not configured. Set the 'DataLakeStorage' " +
                "connection string application setting.");
        }

        var containerClient = _blobServiceClient.GetBlobContainerClient(ContainerName);
        var blobClient = containerClient.GetBlobClient(storagePath);

        var response = await blobClient.DownloadContentAsync(cancellationToken: cancellationToken);
        return response.Value.Content;
    }


    /// <summary>Deletes one illustration/video blob (2026-08-21, used for
    /// Veo video deletion) — a no-op (not an error) if the blob is already
    /// gone, same "best-effort cleanup" convention as the rest of this
    /// class's callers.</summary>
    public async Task DeleteIllustrationAsync(string storagePath, CancellationToken cancellationToken = default)
    {
        if (_blobServiceClient is null)
        {
            throw new InvalidOperationException(
                "Data Lake storage is not configured. Set the 'DataLakeStorage' " +
                "connection string application setting.");
        }

        var containerClient = _blobServiceClient.GetBlobContainerClient(ContainerName);
        var blobClient = containerClient.GetBlobClient(storagePath);
        await blobClient.DeleteIfExistsAsync(cancellationToken: cancellationToken);
    }

    /// <summary>
    /// Uploads the company/brand logo a designer attached at capability-
    /// creation time (2026-08-04) and returns its blob StoragePath (to be
    /// saved on CapabilityGraph.BrandLogoStoragePath). Same "capability-graphs"
    /// container, path shape "{tenantId}/{capabilityId}/brand-logo.png" (no
    /// nodeId segment, same as the cover image). Always stored as PNG — the
    /// gpt-image-1.5 image-edit endpoint that consumes this file requires a
    /// valid PNG, so the frontend upload control only accepts PNG files.
    /// </summary>
    public async Task<string> UploadBrandLogoAsync(
        Guid tenantId,
        Guid capabilityId,
        Stream imageContent,
        CancellationToken cancellationToken = default)
    {
        if (_blobServiceClient is null)
        {
            throw new InvalidOperationException(
                "Data Lake storage is not configured. Set the 'DataLakeStorage' " +
                "connection string application setting.");
        }

        var containerClient = _blobServiceClient.GetBlobContainerClient(ContainerName);
        await containerClient.CreateIfNotExistsAsync(cancellationToken: cancellationToken);

        var blobPath = $"{tenantId:D}/{capabilityId:D}/brand-logo.png";
        var blobClient = containerClient.GetBlobClient(blobPath);

        await blobClient.UploadAsync(
            imageContent,
            new BlobUploadOptions
            {
                HttpHeaders = new BlobHttpHeaders { ContentType = "image/png" },
            },
            cancellationToken);

        return blobPath;
    }

    /// <summary>Downloads a previously-uploaded brand logo image by its StoragePath.</summary>
    public async Task<Stream> DownloadBrandLogoAsync(
        string storagePath,
        CancellationToken cancellationToken = default)
    {
        if (_blobServiceClient is null)
        {
            throw new InvalidOperationException(
                "Data Lake storage is not configured. Set the 'DataLakeStorage' " +
                "connection string application setting.");
        }

        var containerClient = _blobServiceClient.GetBlobContainerClient(ContainerName);
        var blobClient = containerClient.GetBlobClient(storagePath);

        var response = await blobClient.DownloadStreamingAsync(cancellationToken: cancellationToken);
        return response.Value.Content;
    }

    /// <summary>
    /// Resolves the capability's brand logo (if one was attached at creation
    /// time) and downloads its bytes, ready to feed into
    /// <see cref="Agents.Studio.GraphIllustrationImageService.GenerateAsync"/>
    /// as a reference image. Used by every call site that generates
    /// illustrations AFTER initial capability creation (Assessment, Tutor
    /// Recall, BlueprintReview edits, AddCapabilityGraphNode) so the same
    /// brand logo keeps being used consistently, not just in the first batch
    /// of images. Best-effort: returns null on ANY failure (no logo attached,
    /// storage not configured, blob missing) so a missing/broken logo never
    /// blocks image generation.
    /// </summary>
    public async Task<byte[]?> TryGetBrandLogoBytesAsync(
        HumanOsDbContext dbContext,
        Guid capabilityId,
        CancellationToken cancellationToken = default)
    {
        if (_blobServiceClient is null)
        {
            return null;
        }

        try
        {
            var storagePath = await dbContext.CapabilityGraphs
                .AsNoTracking()
                .Where(g => g.CapabilityId == capabilityId)
                .Select(g => g.BrandLogoStoragePath)
                .FirstOrDefaultAsync(cancellationToken);

            if (string.IsNullOrWhiteSpace(storagePath))
            {
                return null;
            }

            await using var stream = await DownloadBrandLogoAsync(storagePath, cancellationToken);
            using var memoryStream = new MemoryStream();
            await stream.CopyToAsync(memoryStream, cancellationToken);
            return memoryStream.ToArray();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return null;
        }
    }

    /// <summary>
    /// Same as <see cref="TryGetBrandLogoBytesAsync"/> but for a
    /// StructuredLearning document's OWN logo (2026-11-12) — StructuredLearning
    /// documents aren't backed by a CapabilityGraph row, so their brand logo
    /// is looked up via StructuredLearningDocument.BrandLogoStoragePath
    /// instead. Same blob container/path shape (uploaded via
    /// <see cref="UploadBrandLogoAsync"/> keyed by the document's own id).
    /// Best-effort: returns null on any failure.
    /// </summary>
    public async Task<byte[]?> TryGetStructuredLearningDocumentLogoBytesAsync(
        HumanOsDbContext dbContext,
        Guid structuredLearningDocumentId,
        CancellationToken cancellationToken = default)
    {
        if (_blobServiceClient is null)
        {
            return null;
        }

        try
        {
            var storagePath = await dbContext.StructuredLearningDocuments
                .AsNoTracking()
                .Where(d => d.StructuredLearningDocumentId == structuredLearningDocumentId)
                .Select(d => d.BrandLogoStoragePath)
                .FirstOrDefaultAsync(cancellationToken);

            if (string.IsNullOrWhiteSpace(storagePath))
            {
                return null;
            }

            await using var stream = await DownloadBrandLogoAsync(storagePath, cancellationToken);
            using var memoryStream = new MemoryStream();
            await stream.CopyToAsync(memoryStream, cancellationToken);
            return memoryStream.ToArray();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return null;
        }
    }

    /// <summary>
    /// Uploads a per-chapter/module logo (2026-11-12, see
    /// <see cref="Models.Capabilities.Studio.StructuredLearningChapterDesign"/>)
    /// — same blob container/PNG requirement as <see cref="UploadBrandLogoAsync"/>,
    /// but keyed by chapter (via <paramref name="chapterSlug"/>) so each module
    /// in the same document can have its own distinct logo without colliding
    /// with the document's own course-level logo or another chapter's.
    /// </summary>
    public async Task<string> UploadStructuredLearningChapterLogoAsync(
        Guid tenantId,
        Guid structuredLearningDocumentId,
        string chapterSlug,
        Stream imageContent,
        CancellationToken cancellationToken = default)
    {
        if (_blobServiceClient is null)
        {
            throw new InvalidOperationException(
                "Data Lake storage is not configured. Set the 'DataLakeStorage' " +
                "connection string application setting.");
        }

        var containerClient = _blobServiceClient.GetBlobContainerClient(ContainerName);
        await containerClient.CreateIfNotExistsAsync(cancellationToken: cancellationToken);

        var blobPath = $"{tenantId:D}/{structuredLearningDocumentId:D}/chapter-logos/{chapterSlug}.png";
        var blobClient = containerClient.GetBlobClient(blobPath);

        await blobClient.UploadAsync(
            imageContent,
            new BlobUploadOptions
            {
                HttpHeaders = new BlobHttpHeaders { ContentType = "image/png" },
            },
            cancellationToken);

        return blobPath;
    }
}
