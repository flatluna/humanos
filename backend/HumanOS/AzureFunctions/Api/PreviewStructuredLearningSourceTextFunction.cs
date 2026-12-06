using System.Net;
using System.Text.Json;
using HumanOS.Data;
using HumanOS.Services;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.EntityFrameworkCore;

namespace HumanOS.AzureFunctions.Api;

public sealed class PreviewStructuredLearningSourceTextRequest
{
    /// <summary>Same semantics as <see cref="EditStructuredLearningSourceTextRequest.NewText"/>
    /// — if omitted, the Engram's current source text is used as-is for the preview.</summary>
    public string? NewText { get; set; }
    public string? Instruction { get; set; }
    public string? ImageInstruction { get; set; }
    public bool UsePerplexitySearch { get; set; }
}

public sealed class PreviewStructuredLearningSourceTextResponseDto
{
    public string ProposedTeachingContent { get; set; } = string.Empty;
    public string? IllustrationPrompt { get; set; }
    public string? ImageBase64 { get; set; }
    public string? ImageContentType { get; set; }
    public List<string> WebSearchCitations { get; set; } = [];
}

/// <summary>
/// Step 1 of Studio's 2-step "Edit source text with AI" flow (2026-11-28):
/// returns the proposed Teaching step text and the illustration that WOULD
/// be published, without saving/regenerating anything (no audio, no
/// Knowledge Graph/Facts resync, no steps rebuild). The reviewer approves
/// or cancels based on this preview; only approving calls
/// EditStructuredLearningSourceText (step 2), which runs the real, full
/// pipeline from scratch. See
/// <see cref="StructuredLearningPedagogyService.PreviewSourceTextEditAsync"/>.
/// </summary>
public sealed class PreviewStructuredLearningSourceTextFunction
{
    private readonly StructuredLearningPedagogyService _pedagogyService;
    private readonly HumanOsDbContext _dbContext;

    public PreviewStructuredLearningSourceTextFunction(StructuredLearningPedagogyService pedagogyService, HumanOsDbContext dbContext)
    {
        _pedagogyService = pedagogyService;
        _dbContext = dbContext;
    }

    [Function("PreviewStructuredLearningSourceText")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "studio/structured-learning/sections/{sectionId:guid}/source-text/preview")]
        HttpRequestData request,
        Guid sectionId,
        CancellationToken cancellationToken)
    {
        PreviewStructuredLearningSourceTextRequest? body;
        try
        {
            body = await JsonSerializer.DeserializeAsync<PreviewStructuredLearningSourceTextRequest>(
                request.Body, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }, cancellationToken);
        }
        catch (JsonException)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidJson", "The request body contains invalid JSON.", cancellationToken);
        }

        if (body is null || (string.IsNullOrWhiteSpace(body.NewText) && string.IsNullOrWhiteSpace(body.Instruction) && string.IsNullOrWhiteSpace(body.ImageInstruction)))
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "MissingFields", "Provide at least one of: new text, an AI instruction, or an image instruction.", cancellationToken);
        }

        try
        {
            var section = await _dbContext.StructuredLearningDocumentSections
                .FirstOrDefaultAsync(s => s.StructuredLearningDocumentSectionId == sectionId, cancellationToken)
                ?? throw new InvalidOperationException($"StructuredLearningDocumentSection {sectionId} not found.");
            var document = await _dbContext.StructuredLearningDocuments
                .FirstOrDefaultAsync(d => d.StructuredLearningDocumentId == section.StructuredLearningDocumentId, cancellationToken)
                ?? throw new InvalidOperationException($"StructuredLearningDocument {section.StructuredLearningDocumentId} not found.");

            var effectiveText = string.IsNullOrWhiteSpace(body.NewText) ? section.Text : body.NewText;

            var preview = await _pedagogyService.PreviewSourceTextEditAsync(
                sectionId,
                document.CourseLanguageCode ?? "en",
                effectiveText,
                body.Instruction,
                body.ImageInstruction,
                body.UsePerplexitySearch,
                cancellationToken);

            return await FunctionResponseFactory.SuccessResponseAsync(request, new PreviewStructuredLearningSourceTextResponseDto
            {
                ProposedTeachingContent = preview.ProposedTeachingContent,
                IllustrationPrompt = preview.IllustrationPrompt,
                ImageBase64 = preview.ImageBase64,
                ImageContentType = preview.ImageContentType,
                WebSearchCitations = preview.WebSearchCitations
            }, cancellationToken: cancellationToken);
        }
        catch (InvalidOperationException ex)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidSourceTextPreview", ex.Message, cancellationToken);
        }
    }
}
