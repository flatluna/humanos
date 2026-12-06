using System.Net;
using System.Text.Json;
using HumanOS.Data;
using HumanOS.Models.Capabilities.Studio;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace HumanOS.AzureFunctions.Api;

public sealed class GetOrGenerateStructuredLearningEntityDefinitionRequestDto
{
    /// <summary>The Engram (section) the student was viewing when they clicked this entity —
    /// used ONLY as disambiguation context (which sense of the term applies), never to make the
    /// cached Description specific to this one Engram.</summary>
    public Guid SectionId { get; set; }

    /// <summary>Student opted in to live web research ("Web IQ") to enrich a definition that
    /// still needs to be generated. Ignored when the Description is already cached.</summary>
    public bool UseWebSearch { get; set; }
}

public sealed class GetOrGenerateStructuredLearningEntityDefinitionResponseDto
{
    public Guid EntityId { get; set; }
    public string Definition { get; set; } = string.Empty;
    public bool WasGenerated { get; set; }
    public List<string> Citations { get; set; } = [];
}

/// <summary>
/// "¿Qué estás aprendiendo?" entity glossary (2026-11-28) — the student-facing Learn/Real
/// experience's on-demand term lookup. Returns the entity's already-cached
/// <see cref="StructuredLearningEntity.Description"/> immediately if present (the common case
/// after the first student anywhere ever asks about it); otherwise generates ONE standalone,
/// general-purpose glossary definition via <see cref="HumanOS.Agents.Studio.StructuredLearningEntityDefinitionAgent"/>
/// (optionally grounded with live Bing web search), persists it on that catalog row, and
/// returns it. Because <see cref="StructuredLearningEntity"/> is a TENANT-WIDE shared catalog
/// row, this generates each distinct entity's definition AT MOST ONCE per tenant, regardless of
/// how many different Engrams/documents/students ask about it afterward.
/// </summary>
public sealed class GetOrGenerateStructuredLearningEntityDefinitionFunction
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    private readonly HumanOsDbContext _dbContext;
    private readonly HumanOS.Agents.Studio.StructuredLearningEntityDefinitionAgent _definitionAgent;
    private readonly HumanOS.Services.WebGroundingSearchService _webGroundingSearch;
    private readonly ILogger<GetOrGenerateStructuredLearningEntityDefinitionFunction> _logger;

    public GetOrGenerateStructuredLearningEntityDefinitionFunction(
        HumanOsDbContext dbContext,
        HumanOS.Agents.Studio.StructuredLearningEntityDefinitionAgent definitionAgent,
        HumanOS.Services.WebGroundingSearchService webGroundingSearch,
        ILogger<GetOrGenerateStructuredLearningEntityDefinitionFunction> logger)
    {
        _dbContext = dbContext;
        _definitionAgent = definitionAgent;
        _webGroundingSearch = webGroundingSearch;
        _logger = logger;
    }

    [Function("GetOrGenerateStructuredLearningEntityDefinition")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "studio/structured-learning/entities/{entityId:guid}/definition")]
        HttpRequestData request,
        Guid entityId,
        CancellationToken cancellationToken)
    {
        GetOrGenerateStructuredLearningEntityDefinitionRequestDto? body;
        try
        {
            body = await JsonSerializer.DeserializeAsync<GetOrGenerateStructuredLearningEntityDefinitionRequestDto>(request.Body, JsonOptions, cancellationToken);
        }
        catch (JsonException)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidJson", "The request body contains invalid JSON.", cancellationToken);
        }

        if (body is null || body.SectionId == Guid.Empty)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "SectionIdRequired", "A SectionId is required for disambiguation context.", cancellationToken);
        }

        var entity = await _dbContext.StructuredLearningEntities
            .FirstOrDefaultAsync(e => e.StructuredLearningEntityId == entityId, cancellationToken);
        if (entity is null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.NotFound, "EntityNotFound", "No StructuredLearningEntity was found with that id.", cancellationToken);
        }

        if (!string.IsNullOrWhiteSpace(entity.Description))
        {
            return await FunctionResponseFactory.SuccessResponseAsync(
                request,
                new GetOrGenerateStructuredLearningEntityDefinitionResponseDto
                {
                    EntityId = entity.StructuredLearningEntityId,
                    Definition = entity.Description,
                    WasGenerated = false,
                },
                cancellationToken: cancellationToken);
        }

        if (!_definitionAgent.IsConfigured)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.ServiceUnavailable, "EntityDefinitionAgentNotConfigured",
                "The entity glossary agent is not configured.", cancellationToken);
        }

        var section = await _dbContext.StructuredLearningDocumentSections
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.StructuredLearningDocumentSectionId == body.SectionId, cancellationToken);
        if (section is null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.NotFound, "SectionNotFound", "No StructuredLearningDocumentSection was found with that id.", cancellationToken);
        }

        var languageCode = await _dbContext.StructuredLearningDocuments
            .AsNoTracking()
            .Where(d => d.StructuredLearningDocumentId == section.StructuredLearningDocumentId)
            .Select(d => d.CourseLanguageCode)
            .FirstOrDefaultAsync(cancellationToken) ?? "es";

        var citations = new List<string>();
        string? webResearchFindings = null;
        if (body.UseWebSearch && _webGroundingSearch.IsConfigured)
        {
            try
            {
                var searchResult = await _webGroundingSearch.SearchAsync(
                    $"{entity.Name} ({entity.EntityType})", cancellationToken);
                webResearchFindings = searchResult.Answer;
                citations.AddRange(searchResult.Citations);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Web search for entity definition {EntityId} ({EntityName}) failed; continuing without it.", entityId, entity.Name);
            }
        }

        string definition;
        try
        {
            definition = await _definitionAgent.DefineAsync(
                entity.Name, entity.EntityType, entity.Aliases, section.Text, languageCode, webResearchFindings, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to generate a glossary definition for entity {EntityId} ({EntityName}).", entityId, entity.Name);
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.InternalServerError, "DefinitionGenerationFailed", "Failed to generate a definition for this term.", cancellationToken);
        }

        entity.Description = definition;
        await _dbContext.SaveChangesAsync(cancellationToken);

        return await FunctionResponseFactory.SuccessResponseAsync(
            request,
            new GetOrGenerateStructuredLearningEntityDefinitionResponseDto
            {
                EntityId = entity.StructuredLearningEntityId,
                Definition = definition,
                WasGenerated = true,
                Citations = citations,
            },
            cancellationToken: cancellationToken);
    }
}
