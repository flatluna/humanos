using System.Net;
using System.Text.Json;
using HumanOS.Agents.Studio;
using HumanOS.Data;
using HumanOS.Models.Capabilities.Studio;
using HumanOS.Storage;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace HumanOS.AzureFunctions.Api;

public sealed class GenerateStructuredLearningSourceFrameRequestDto
{
    /// <summary>What the designer wants the AI to draw (e.g. "A friendly
    /// customer-service rep greeting a client at a front desk").</summary>
    public string Prompt { get; set; } = string.Empty;

    /// <summary>Optional — a company brand logo (or any other reference
    /// image), base64-encoded, the designer wants woven into the generated
    /// scene (e.g. "put this logo on the rep's shirt").</summary>
    public string? ReferenceImageBase64 { get; set; }

    public string? Caption { get; set; }
}

public sealed class GenerateStructuredLearningSourceFrameResponseDto
{
    public Guid IllustrationId { get; set; }
}

/// <summary>
/// Counterpart to <see cref="AddStructuredLearningSourceFrameFunction"/>
/// (2026-11-17) — instead of the designer uploading their own image, they
/// describe one with a prompt (optionally attaching a reference/brand-logo
/// image so the model can weave the real logo into the scene, same
/// mechanism as <see cref="GraphIllustrationImageService.GenerateAsync"/>'s
/// logo path) and the AI draws it. The result is saved exactly like an
/// uploaded image — Purpose=SourceDocument, alongside any other attached
/// images, never replacing them.
/// </summary>
public sealed class GenerateStructuredLearningSourceFrameFunction
{
    private readonly HumanOsDbContext _dbContext;
    private readonly CapabilityGraphIllustrationStorageService _illustrationStorage;
    private readonly GraphIllustrationImageService _imageService;
    private readonly ILogger<GenerateStructuredLearningSourceFrameFunction> _logger;

    public GenerateStructuredLearningSourceFrameFunction(
        HumanOsDbContext dbContext,
        CapabilityGraphIllustrationStorageService illustrationStorage,
        GraphIllustrationImageService imageService,
        ILogger<GenerateStructuredLearningSourceFrameFunction> logger)
    {
        _dbContext = dbContext;
        _illustrationStorage = illustrationStorage;
        _imageService = imageService;
        _logger = logger;
    }

    [Function("GenerateStructuredLearningSourceFrame")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "studio/structured-learning/sections/{sectionId:guid}/source-frames/generate")]
        HttpRequestData request,
        Guid sectionId,
        CancellationToken cancellationToken)
    {
        if (!_imageService.IsConfigured)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.ServiceUnavailable, "ImageGenerationNotConfigured",
                "Image generation is not configured (missing Azure OpenAI image deployment settings).",
                cancellationToken);
        }

        if (!_illustrationStorage.IsConfigured)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "StorageNotConfigured", "Image storage is not configured.", cancellationToken);
        }

        GenerateStructuredLearningSourceFrameRequestDto? body;
        try
        {
            body = await JsonSerializer.DeserializeAsync<GenerateStructuredLearningSourceFrameRequestDto>(
                request.Body,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true },
                cancellationToken);
        }
        catch (JsonException)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidRequestBody", "Could not parse the request body.", cancellationToken);
        }

        if (body is null || string.IsNullOrWhiteSpace(body.Prompt))
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "MissingPrompt", "Prompt is required.", cancellationToken);
        }

        var section = await _dbContext.StructuredLearningDocumentSections
            .FirstOrDefaultAsync(s => s.StructuredLearningDocumentSectionId == sectionId, cancellationToken);
        if (section is null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.NotFound, "SectionNotFound", $"Section '{sectionId}' was not found.", cancellationToken);
        }

        // Capped so a runaway/adversarial prompt can't blow up cost or request size.
        var prompt = body.Prompt.Length > 800 ? body.Prompt[..800] : body.Prompt;

        byte[]? referenceImageBytes = null;
        if (!string.IsNullOrWhiteSpace(body.ReferenceImageBase64))
        {
            try
            {
                referenceImageBytes = Convert.FromBase64String(body.ReferenceImageBase64);
            }
            catch (FormatException)
            {
                return await FunctionResponseFactory.ErrorResponseAsync(
                    request, HttpStatusCode.BadRequest, "InvalidReferenceImage", "ReferenceImageBase64 is not valid base64.", cancellationToken);
            }
        }

        GraphIllustrationImageService.GeneratedIllustration generated;
        try
        {
            generated = referenceImageBytes is { Length: > 0 }
                ? await _imageService.GenerateFromReferenceAsync(prompt, referenceImageBytes, cancellationToken)
                : await _imageService.GenerateAsync(prompt, cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to generate a source-frame image for section {SectionId}.", sectionId);
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadGateway, "ImageGenerationFailed", ex.Message, cancellationToken);
        }

        // Offset (500+) keeps manually-added/generated frames out of the way of the
        // 200+ range used by the self-healing SourceDocument backfill in
        // StructuredLearningProfessorLectureService, avoiding blob-path collisions —
        // same convention as AddStructuredLearningSourceFrameFunction.
        var existingCount = await _dbContext.StructuredLearningIllustrations
            .CountAsync(i => i.StructuredLearningDocumentSectionId == sectionId
                && i.Purpose == StructuredLearningIllustrationPurpose.SourceDocument, cancellationToken);

        await using var imageStream = new MemoryStream(generated.ImageBytes.ToArray());
        var storagePath = await _illustrationStorage.UploadIllustrationAsync(
            section.TenantId,
            section.StructuredLearningDocumentId,
            section.StructuredLearningDocumentSectionId,
            500 + existingCount,
            imageStream,
            "image/png",
            cancellationToken);

        var illustration = new StructuredLearningIllustration
        {
            StructuredLearningIllustrationId = Guid.NewGuid(),
            StructuredLearningDocumentSectionId = sectionId,
            StoragePath = storagePath,
            Prompt = prompt,
            Caption = string.IsNullOrWhiteSpace(body.Caption) ? null : body.Caption,
            Purpose = StructuredLearningIllustrationPurpose.SourceDocument,
            ImageModel = generated.ImageModel,
            CreatedDate = DateTime.UtcNow
        };
        _dbContext.StructuredLearningIllustrations.Add(illustration);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return await FunctionResponseFactory.SuccessResponseAsync(request, new GenerateStructuredLearningSourceFrameResponseDto
        {
            IllustrationId = illustration.StructuredLearningIllustrationId
        }, HttpStatusCode.Created, cancellationToken: cancellationToken);
    }
}
