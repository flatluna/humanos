using System.Net;
using System.Text.Json;
using HumanOS.Data;
using HumanOS.Services;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.EntityFrameworkCore;

namespace HumanOS.AzureFunctions.Api;

public sealed class StructuredLearningModuleEngramImageRequest
{
    /// <summary>Base64-encoded bytes of a real chart/data image (e.g. a
    /// histogram) to attach to this Engram — see
    /// StructuredLearningSectionAdditionService.ChartImageInput's own doc
    /// comment for how it's used (2026-11-12).</summary>
    public string ContentBase64 { get; set; } = string.Empty;

    public string ContentType { get; set; } = "image/png";
}

public sealed class StructuredLearningModuleEngramRequest
{
    public string Title { get; set; } = string.Empty;

    public string Instruction { get; set; } = string.Empty;

    public List<StructuredLearningModuleEngramImageRequest> ChartImages { get; set; } = [];
}

public sealed class StartStructuredLearningModuleAdditionRequest
{
    public string ChapterTitle { get; set; } = string.Empty;

    public List<StructuredLearningModuleEngramRequest> Engrams { get; set; } = [];

    public string LanguageCode { get; set; } = "es";

    /// <summary>Insert the new chapter right after this existing chapter's
    /// title. Ignored when <see cref="InsertAtBeginning"/> is true. Null/
    /// not-found appends the new chapter at the very end of the document.</summary>
    public string? InsertAfterChapterTitle { get; set; }

    public bool InsertAtBeginning { get; set; }

    /// <summary>"None" | "AiGenerated" (default) — see
    /// AddStructuredLearningSectionRequest.IllustrationMode's doc comment;
    /// upload-based modes aren't offered here since a whole module has many
    /// Engrams, each with its own illustration.</summary>
    public string IllustrationMode { get; set; } = "AiGenerated";

    public bool? UsePerplexitySearch { get; set; }

    /// <summary>Optional per-module illustration-style override (2026-11-12) —
    /// see StructuredLearningChapterDesign's own doc comment. Applied BEFORE
    /// generation starts so every Engram illustration in this new module
    /// already uses it instead of the course-level ImageStyleDescription.</summary>
    public string? ChapterImageStyleDescription { get; set; }

    /// <summary>Optional base64 PNG bytes for this new module's own logo
    /// (2026-11-12) — same "always PNG" requirement as the course-level logo.</summary>
    public string? ChapterLogoImageBase64 { get; set; }
}

/// <summary>
/// Starts the "Add AI module" feature (2026-11-12): generates a brand-new
/// chapter made up of one or more AI-generated Engrams (each with its full
/// 6-step pedagogy + Knowledge Graph) and appends it to an already-existing
/// structured-learning document. Mirrors StartStructuredLearningPedagogyFunction's
/// non-blocking start/poll pattern.
/// </summary>
public sealed class StartStructuredLearningModuleAdditionFunction
{
    private readonly StructuredLearningModuleAdditionOrchestrator _orchestrator;
    private readonly HumanOsDbContext _dbContext;
    private readonly StructuredLearningChapterDesignService _chapterDesignService;

    public StartStructuredLearningModuleAdditionFunction(
        StructuredLearningModuleAdditionOrchestrator orchestrator,
        HumanOsDbContext dbContext,
        StructuredLearningChapterDesignService chapterDesignService)
    {
        _orchestrator = orchestrator;
        _dbContext = dbContext;
        _chapterDesignService = chapterDesignService;
    }

    [Function("StartStructuredLearningModuleAddition")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "studio/structured-learning/{documentId:guid}/modules/add")]
        HttpRequestData request,
        Guid documentId,
        CancellationToken cancellationToken)
    {
        if (!_orchestrator.IsConfigured)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.ServiceUnavailable, "StructuredLearningModuleAdditionNotConfigured",
                "Adding a module is not configured (missing Azure OpenAI settings).", cancellationToken);
        }

        StartStructuredLearningModuleAdditionRequest? body;
        try
        {
            body = await JsonSerializer.DeserializeAsync<StartStructuredLearningModuleAdditionRequest>(
                request.Body, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }, cancellationToken);
        }
        catch (JsonException)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidJson", "The request body contains invalid JSON.", cancellationToken);
        }

        if (body is null || string.IsNullOrWhiteSpace(body.ChapterTitle) || body.Engrams.Count == 0)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "MissingFields", "ChapterTitle and at least one Engram are required.", cancellationToken);
        }

        if (body.Engrams.Any(e => string.IsNullOrWhiteSpace(e.Instruction)))
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "MissingFields", "Every Engram requires a non-empty Instruction.", cancellationToken);
        }

        var engramInputs = new List<StructuredLearningModuleAdditionOrchestrator.ModuleEngramInput>();
        foreach (var engram in body.Engrams)
        {
            var chartImages = new List<StructuredLearningSectionAdditionService.ChartImageInput>();
            foreach (var image in engram.ChartImages)
            {
                if (string.IsNullOrWhiteSpace(image.ContentBase64)) continue;
                byte[] imageBytes;
                try
                {
                    imageBytes = Convert.FromBase64String(image.ContentBase64);
                }
                catch (FormatException)
                {
                    return await FunctionResponseFactory.ErrorResponseAsync(
                        request, HttpStatusCode.BadRequest, "InvalidBase64",
                        $"A chart image for Engram '{engram.Title}' is not valid base64.", cancellationToken);
                }
                chartImages.Add(new StructuredLearningSectionAdditionService.ChartImageInput(
                    imageBytes, string.IsNullOrWhiteSpace(image.ContentType) ? "image/png" : image.ContentType));
            }
            engramInputs.Add(new StructuredLearningModuleAdditionOrchestrator.ModuleEngramInput
            {
                Title = engram.Title,
                Instruction = engram.Instruction,
                ChartImages = chartImages
            });
        }

        var languageCode = string.IsNullOrWhiteSpace(body.LanguageCode) ? "es" : body.LanguageCode;
        var illustrationMode = string.IsNullOrWhiteSpace(body.IllustrationMode) ? "AiGenerated" : body.IllustrationMode;

        // Apply this module's own logo/style BEFORE generation starts, so
        // every Engram illustration generated during this run already picks
        // up the chapter-level override instead of the course-level one
        // (2026-11-12).
        if (!string.IsNullOrWhiteSpace(body.ChapterImageStyleDescription))
        {
            await _chapterDesignService.SetImageStyleDescriptionAsync(
                documentId, body.ChapterTitle.Trim(), body.ChapterImageStyleDescription, cancellationToken);
        }

        if (!string.IsNullOrWhiteSpace(body.ChapterLogoImageBase64))
        {
            byte[] chapterLogoBytes;
            try
            {
                chapterLogoBytes = Convert.FromBase64String(body.ChapterLogoImageBase64);
            }
            catch (FormatException)
            {
                return await FunctionResponseFactory.ErrorResponseAsync(
                    request, HttpStatusCode.BadRequest, "InvalidLogoImage", "'chapterLogoImageBase64' is not valid base64.", cancellationToken);
            }

            var tenantId = await _dbContext.StructuredLearningDocuments
                .AsNoTracking()
                .Where(d => d.StructuredLearningDocumentId == documentId)
                .Select(d => d.TenantId)
                .FirstOrDefaultAsync(cancellationToken);

            await _chapterDesignService.SetLogoAsync(documentId, body.ChapterTitle.Trim(), chapterLogoBytes, tenantId, cancellationToken);
        }

        try
        {
            var status = _orchestrator.Start(
                documentId,
                body.ChapterTitle,
                engramInputs,
                languageCode,
                body.InsertAfterChapterTitle,
                body.InsertAtBeginning,
                illustrationMode,
                body.UsePerplexitySearch);

            return await FunctionResponseFactory.SuccessResponseAsync(request, status, cancellationToken: cancellationToken);
        }
        catch (InvalidOperationException ex)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidModuleAddition", ex.Message, cancellationToken);
        }
    }
}
