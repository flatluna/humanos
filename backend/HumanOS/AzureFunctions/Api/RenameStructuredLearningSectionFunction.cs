using System.Net;
using System.Text.Json;
using HumanOS.Data;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.EntityFrameworkCore;

namespace HumanOS.AzureFunctions.Api;

public sealed class RenameStructuredLearningSectionRequest
{
    public string Title { get; set; } = string.Empty;
}

public sealed class RenameStructuredLearningSectionResponseDto
{
    public Guid StructuredLearningDocumentSectionId { get; set; }

    public string SubchapterTitle { get; set; } = string.Empty;
}

/// <summary>
/// Lightweight Engram-title rename (2026-11-12) — a reviewer sometimes
/// needs to fix just the displayed <see cref="HumanOS.Models.Capabilities.Studio.StructuredLearningDocumentSection.SubchapterTitle"/>
/// (e.g. after manually deleting a duplicated Engram and the surviving
/// ones' auto-numbered titles no longer read in sequence) WITHOUT
/// triggering a full Engram regeneration — unlike
/// <see cref="EditStructuredLearningSourceTextFunction"/>, which rewrites
/// the Engram's content/steps/illustrations end-to-end. This only ever
/// touches the title column.
/// </summary>
public sealed class RenameStructuredLearningSectionFunction
{
    private readonly HumanOsDbContext _dbContext;

    public RenameStructuredLearningSectionFunction(HumanOsDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    [Function("RenameStructuredLearningSection")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "put", Route = "studio/structured-learning/sections/{sectionId:guid}/title")]
        HttpRequestData request,
        Guid sectionId,
        CancellationToken cancellationToken)
    {
        RenameStructuredLearningSectionRequest? body;
        try
        {
            body = await JsonSerializer.DeserializeAsync<RenameStructuredLearningSectionRequest>(
                request.Body, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }, cancellationToken);
        }
        catch (JsonException)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidJson", "The request body contains invalid JSON.", cancellationToken);
        }

        if (body is null || string.IsNullOrWhiteSpace(body.Title))
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "MissingTitle", "Provide a non-empty title.", cancellationToken);
        }

        var section = await _dbContext.StructuredLearningDocumentSections
            .FirstOrDefaultAsync(s => s.StructuredLearningDocumentSectionId == sectionId, cancellationToken);
        if (section is null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.NotFound, "SectionNotFound", $"No se encontró el Engram '{sectionId}'.", cancellationToken);
        }

        section.SubchapterTitle = body.Title.Trim();
        await _dbContext.SaveChangesAsync(cancellationToken);

        return await FunctionResponseFactory.SuccessResponseAsync(request, new RenameStructuredLearningSectionResponseDto
        {
            StructuredLearningDocumentSectionId = section.StructuredLearningDocumentSectionId,
            SubchapterTitle = section.SubchapterTitle
        }, cancellationToken: cancellationToken);
    }
}
