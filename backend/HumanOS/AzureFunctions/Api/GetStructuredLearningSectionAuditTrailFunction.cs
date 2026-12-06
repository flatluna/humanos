using HumanOS.Data;
using HumanOS.Services;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;

namespace HumanOS.AzureFunctions.Api;

/// <summary>One row of the unified audit trail returned to Studio's "Edit
/// source text with AI" box — see
/// <see cref="StructuredLearningReviewService.AuditTrailEntryDto"/>.</summary>
public sealed class StructuredLearningAuditTrailEntryDto
{
    public string Type { get; set; } = string.Empty;
    public int? VersionNumber { get; set; }
    public int? PreviousVersionNumber { get; set; }
    public string? EditedByEmail { get; set; }
    public string? Instruction { get; set; }
    public string? TextPreview { get; set; }
    public string? StoragePath { get; set; }
    public DateTime CreatedDate { get; set; }
}

/// <summary>
/// Unified "who changed what and when" audit trail for a section
/// (2026-11-19) — merges source-text edits, Teaching-step narration-only
/// edits, and Teaching-step image regenerations into one chronological
/// list, so a reviewer can see every change made to an Engram from a
/// single table instead of three separate version-history views. See
/// <see cref="StructuredLearningReviewService.GetAuditTrailAsync"/>.
/// </summary>
public sealed class GetStructuredLearningSectionAuditTrailFunction
{
    private readonly StructuredLearningReviewService _service;
    private readonly HumanOsDbContext _dbContext;

    public GetStructuredLearningSectionAuditTrailFunction(StructuredLearningReviewService service, HumanOsDbContext dbContext)
    {
        _service = service;
        _dbContext = dbContext;
    }

    [Function("GetStructuredLearningSectionAuditTrail")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "studio/structured-learning/sections/{sectionId:guid}/audit-trail")]
        HttpRequestData request,
        Guid sectionId,
        CancellationToken cancellationToken)
    {
        var entries = await _service.GetAuditTrailAsync(_dbContext, sectionId, cancellationToken);
        return await FunctionResponseFactory.SuccessResponseAsync(
            request,
            entries.Select(e => new StructuredLearningAuditTrailEntryDto
            {
                Type = e.Type,
                VersionNumber = e.VersionNumber,
                PreviousVersionNumber = e.PreviousVersionNumber,
                EditedByEmail = e.EditedByEmail,
                Instruction = e.Instruction,
                TextPreview = e.TextPreview,
                StoragePath = e.StoragePath,
                CreatedDate = e.CreatedDate
            }).ToList(),
            cancellationToken: cancellationToken);
    }
}
