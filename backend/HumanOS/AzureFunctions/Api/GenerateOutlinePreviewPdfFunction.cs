using System.Net;
using HumanOS.Services;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;

namespace HumanOS.AzureFunctions.Api;

/// <summary>Request body for <see cref="GenerateOutlinePreviewPdfFunction"/> —
/// the outline the designer is currently looking at in Step 6 of the
/// "Nuevo curso" wizard (already returned by PreviewCapabilityOutlineFunction,
/// possibly hand-edited/regenerated titles since), sent back as-is so the
/// PDF always matches exactly what's on screen.</summary>
public sealed class GenerateOutlinePreviewPdfRequest
{
    public string CourseName { get; set; } = string.Empty;

    public List<CapabilityOutlineChapterDto> Chapters { get; set; } = [];

    public string LanguageCode { get; set; } = "es";
}

/// <summary>
/// POST /studio/capability-outline/generate-preview-pdf (2026-11-26) —
/// lets the designer download a single PDF with the FULL outline (every
/// chapter + every engram's complete verbatim content, with non-didactic
/// flags called out) produced by the outline-preview step, so they can
/// review 100% of the extracted content end-to-end before approving it and
/// moving on to actual course generation. Stateless — takes the outline
/// directly in the request body (no persisted document needed yet at this
/// stage of the wizard) and returns raw PDF bytes for direct download.
/// </summary>
public sealed class GenerateOutlinePreviewPdfFunction
{
    [Function("GenerateOutlinePreviewPdf")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "studio/capability-outline/generate-preview-pdf")]
        HttpRequestData request,
        CancellationToken cancellationToken)
    {
        var body = await request.ReadFromJsonAsync<GenerateOutlinePreviewPdfRequest>(cancellationToken);

        if (body is null || body.Chapters.Count == 0)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "MissingOutline",
                "Chapters is required and must contain at least one chapter.", cancellationToken);
        }

        var courseName = string.IsNullOrWhiteSpace(body.CourseName) ? "Curso" : body.CourseName;
        var languageCode = body.LanguageCode.Trim().ToLowerInvariant() == "en" ? "en" : "es";
        var pdfBytes = CapabilityOutlinePreviewPdfGenerator.Generate(courseName, body.Chapters, languageCode);

        var response = request.CreateResponse(HttpStatusCode.OK);
        response.Headers.Add("Content-Type", "application/pdf");
        response.Headers.Add("Content-Disposition", $"attachment; filename=\"{SanitizeFileName(courseName)}-indice-revision.pdf\"");
        await response.Body.WriteAsync(pdfBytes, cancellationToken);
        return response;
    }

    private static string SanitizeFileName(string name)
    {
        foreach (var invalid in Path.GetInvalidFileNameChars())
        {
            name = name.Replace(invalid, '-');
        }
        return name;
    }
}
