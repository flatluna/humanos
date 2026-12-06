using System.Net;
using HumanOS.Data;
using HumanOS.Models.Capabilities.Studio;
using HumanOS.Services;
using HumanOS.Storage;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.EntityFrameworkCore;

namespace HumanOS.AzureFunctions.Api;

/// <summary>
/// POST /studio/structured-learning/{documentId}/generate-pdf-from-content —
/// for a Structured Learning Document course with no original source PDF
/// (created from "Texto/idea", or created before PDF retention existed),
/// builds a PDF directly from what the course already has: title, audience,
/// executive summary, then one section per Engram with its token count,
/// generated step content (Hypothesis/Teaching/DeepDive/...), the images
/// used, and the original extracted source text (2026-11-18). The result is
/// attached exactly like AttachStructuredLearningSourcePdfFunction, so the
/// existing "Original PDF" card (StructuredLearningDocumentDetailPage.tsx)
/// picks it up with no frontend changes — View/Replace PDF just work.
/// </summary>
public sealed class GenerateStructuredLearningCoursePdfFunction
{
    private const int MaxEmbeddedImagesPerEngram = 6;

    private readonly HumanOsDbContext _dbContext;
    private readonly CapabilityMaterialStorageService _materialStorage;
    private readonly CapabilityGraphIllustrationStorageService _illustrationStorage;

    public GenerateStructuredLearningCoursePdfFunction(
        HumanOsDbContext dbContext,
        CapabilityMaterialStorageService materialStorage,
        CapabilityGraphIllustrationStorageService illustrationStorage)
    {
        _dbContext = dbContext;
        _materialStorage = materialStorage;
        _illustrationStorage = illustrationStorage;
    }

    [Function("GenerateStructuredLearningCoursePdf")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "studio/structured-learning/{documentId:guid}/generate-pdf-from-content")]
        HttpRequestData request,
        Guid documentId,
        CancellationToken cancellationToken)
    {
        if (!_materialStorage.IsConfigured)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.ServiceUnavailable, "StorageNotConfigured",
                "CapabilityMaterialStorageService is not configured (missing 'DataLakeStorage' connection string).",
                cancellationToken);
        }

        var document = await _dbContext.StructuredLearningDocuments
            .FirstOrDefaultAsync(d => d.StructuredLearningDocumentId == documentId, cancellationToken);

        if (document is null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.NotFound, "StructuredLearningDocumentNotFound",
                "The requested structured learning document was not found.", cancellationToken);
        }

        var sections = await _dbContext.StructuredLearningDocumentSections
            .AsNoTracking()
            .Where(s => s.StructuredLearningDocumentId == documentId)
            .OrderBy(s => s.SortOrder)
            .Select(s => new
            {
                s.StructuredLearningDocumentSectionId,
                s.SortOrder,
                s.ChapterTitle,
                s.SubchapterTitle,
                s.TotalTokens,
                s.Text,
                s.StaticRecallItemsJson,
                s.StaticAssessmentQuestionsJson,
            })
            .ToListAsync(cancellationToken);

        var sectionIds = sections.Select(s => s.StructuredLearningDocumentSectionId).ToList();

        var steps = await _dbContext.StructuredLearningSectionSteps
            .AsNoTracking()
            .Where(st => sectionIds.Contains(st.StructuredLearningDocumentSectionId))
            .OrderBy(st => st.SortOrder)
            .Select(st => new { st.StructuredLearningDocumentSectionId, st.StepType, st.Content })
            .ToListAsync(cancellationToken);

        var illustrations = await _dbContext.StructuredLearningIllustrations
            .AsNoTracking()
            .Where(i => sectionIds.Contains(i.StructuredLearningDocumentSectionId))
            .Where(i => i.MediaType == "Image")
            .Select(i => new { i.StructuredLearningDocumentSectionId, i.Purpose, i.Caption, i.StoragePath })
            .ToListAsync(cancellationToken);

        var engrams = new List<StructuredLearningCoursePdfGenerator.Engram>();
        foreach (var section in sections)
        {
            var engram = new StructuredLearningCoursePdfGenerator.Engram
            {
                SortOrder = section.SortOrder,
                ChapterTitle = section.ChapterTitle,
                SubchapterTitle = section.SubchapterTitle,
                TotalTokens = section.TotalTokens,
                SourceText = section.Text,
                StaticRecallItemsJson = section.StaticRecallItemsJson,
                StaticAssessmentQuestionsJson = section.StaticAssessmentQuestionsJson,
                Steps = steps
                    .Where(st => st.StructuredLearningDocumentSectionId == section.StructuredLearningDocumentSectionId)
                    .Select(st => new StructuredLearningCoursePdfGenerator.EngramStep
                    {
                        StepType = st.StepType.ToString(),
                        Content = st.Content,
                    })
                    .ToList(),
            };

            // The PDF only ever renders Teaching and DeepDiveCard purposed images
            // (see StructuredLearningCoursePdfGenerator), so those must be the
            // first ones downloaded/embedded — otherwise an unrelated image
            // (Hypothesis, SourceDocument, ...) could consume an embed slot and
            // leave the actual Learn/DeepDive image caption-only with no bytes.
            var sectionImages = illustrations
                .Where(i => i.StructuredLearningDocumentSectionId == section.StructuredLearningDocumentSectionId)
                .OrderBy(i => i.Purpose == StructuredLearningIllustrationPurpose.Teaching ? 0
                    : i.Purpose == StructuredLearningIllustrationPurpose.DeepDiveCard ? 1
                    : 2)
                .ToList();

            var embeddedCount = 0;
            foreach (var img in sectionImages)
            {
                byte[]? bytes = null;
                if (embeddedCount < MaxEmbeddedImagesPerEngram)
                {
                    try
                    {
                        var data = await _illustrationStorage.DownloadIllustrationBytesAsync(img.StoragePath, cancellationToken);
                        bytes = data.ToArray();
                        embeddedCount++;
                    }
                    catch
                    {
                        // Best-effort only — fall back to listing the image by caption without embedding it.
                    }
                }

                engram.Images.Add(new StructuredLearningCoursePdfGenerator.EngramImage
                {
                    Purpose = img.Purpose.ToString(),
                    Caption = img.Caption,
                    Bytes = bytes,
                });
            }

            engrams.Add(engram);
        }

        var pdfBytes = StructuredLearningCoursePdfGenerator.Generate(
            document.DocumentName,
            document.PedagogicalAudience,
            document.ExecutiveSummary,
            engrams);

        var fileName = $"{document.DocumentName}-generated-content.pdf";
        using var pdfStream = new MemoryStream(pdfBytes);
        var storagePath = await _materialStorage.UploadAsync(
            document.TenantId, fileName, pdfStream, "application/pdf", cancellationToken);

        document.SourceDocumentFileName = fileName;
        document.SourceDocumentStoragePath = storagePath;
        await _dbContext.SaveChangesAsync(cancellationToken);

        return await FunctionResponseFactory.SuccessResponseAsync(
            request,
            new { document.StructuredLearningDocumentId, document.SourceDocumentFileName },
            cancellationToken: cancellationToken);
    }
}
