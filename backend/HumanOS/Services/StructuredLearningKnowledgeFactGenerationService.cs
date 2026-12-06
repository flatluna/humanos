using HumanOS.Agents.Studio;
using HumanOS.Contracts.Studio;
using HumanOS.Data;
using HumanOS.Models.Capabilities.Studio;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System.Text.Json;

namespace HumanOS.Services;

public sealed class StructuredLearningKnowledgeFactGenerationResult
{
    public Guid EngramId { get; init; }
    public bool GenerationSucceeded { get; init; }
    public bool PersistenceSucceeded { get; init; }
    public int KnowledgeFactsCreated { get; init; }
    public int MissingGraphFactsCount { get; init; }
    public IReadOnlyList<Guid> KnowledgeFactIds { get; init; } = [];
    public IReadOnlyList<string> Errors { get; init; } = [];
}

/// <summary>Step 5 application service: builds a reduced request from one
/// persisted Engram/Graph, validates the proposal, then replaces its facts
/// atomically. It never invokes pedagogy or persists MissingGraphFacts.</summary>
public sealed partial class StructuredLearningKnowledgeFactGenerationService
{
    private readonly StructuredLearningKnowledgeFactGenerationAgent _agent;
    private readonly IDbContextFactory<HumanOsDbContext> _dbContextFactory;
    private readonly ILogger<StructuredLearningKnowledgeFactGenerationService> _logger;
    private readonly StructuredLearningGenerationUsageService _usageService;

    public StructuredLearningKnowledgeFactGenerationService(
        StructuredLearningKnowledgeFactGenerationAgent agent,
        IDbContextFactory<HumanOsDbContext> dbContextFactory,
        ILogger<StructuredLearningKnowledgeFactGenerationService> logger,
        StructuredLearningGenerationUsageService usageService)
    {
        _agent = agent;
        _dbContextFactory = dbContextFactory;
        _logger = logger;
        _usageService = usageService;
    }

    public bool IsConfigured => _agent.IsConfigured;

    public async Task<StructuredLearningKnowledgeFactGenerationResult> GenerateValidateAndPersistAsync(
        Guid engramId, CancellationToken cancellationToken)
    {
        _logger.LogInformation("Starting Knowledge Facts generation for Engram {EngramId}", engramId);
        await using var readContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        var section = await readContext.StructuredLearningDocumentSections
            .Include(s => s.Document)
            .SingleOrDefaultAsync(s => s.StructuredLearningDocumentSectionId == engramId, cancellationToken);
        if (section is null)
        {
            return Failure(engramId, "Engram was not found.");
        }
        if (string.IsNullOrWhiteSpace(section.Text))
        {
            return Failure(engramId, "Engram SourceText is empty.");
        }

        var language = ResolveLanguage(section.Document?.ConfigSnapshotJson, section.ConfigSnapshotJson, section.Text, _logger, engramId);
        var entityRows = await readContext.StructuredLearningEntitySections
            .Where(link => link.StructuredLearningDocumentSectionId == engramId)
            .Select(link => new
            {
                link.Entity.StructuredLearningEntityId,
                link.Entity.Name,
                link.Entity.EntityType,
                link.Entity.Description,
                link.Entity.Aliases
            })
            .Distinct()
            .ToListAsync(cancellationToken);
        var connectionRows = await readContext.StructuredLearningConnections
            .Where(connection => connection.StructuredLearningDocumentId == section.StructuredLearningDocumentId &&
                                 connection.SourceSectionId == engramId)
            .Include(connection => connection.SourceEntity)
            .Include(connection => connection.TargetEntity)
            .ToListAsync(cancellationToken);
        var entityInputs = entityRows.Select(entity => new StructuredLearningKnowledgeFactEntityInput
        {
            EntityId = entity.StructuredLearningEntityId,
            CanonicalName = entity.Name,
            EntityType = entity.EntityType,
            Description = entity.Description,
            Aliases = entity.Aliases.ToList()
        }).ToList();
        var connectionInputs = connectionRows.Select(connection => new StructuredLearningKnowledgeFactConnectionInput
        {
            ConnectionId = connection.StructuredLearningConnectionId,
            SourceEntityId = connection.SourceEntityId,
            SourceEntityName = connection.SourceEntity.Name,
            TargetEntityId = connection.TargetEntityId,
            TargetEntityName = connection.TargetEntity.Name,
            RelationshipCategory = connection.RelationshipCategory,
            RelationshipLabel = connection.RelationshipLabel,
            Evidence = connection.Evidence,
            EpistemicStatus = connection.EpistemicStatus,
            Confidence = connection.Confidence
        }).ToList();
        var hadPreviousFacts = await readContext.StructuredLearningKnowledgeFacts
            .AnyAsync(fact => fact.EngramId == engramId, cancellationToken);
        var request = new StructuredLearningKnowledgeFactGenerationRequest
        {
            EngramId = engramId,
            EngramName = section.SubchapterTitle,
            Language = language,
            SourceText = section.Text,
            Entities = entityInputs,
            Connections = connectionInputs
        };
        _logger.LogInformation("Knowledge Facts request for Engram {EngramId}: {EntityCount} entities, {ConnectionCount} connections", engramId, entityInputs.Count, connectionInputs.Count);

        StructuredLearningKnowledgeFactGenerationResponse response;
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            // Raw (unvalidated): the model occasionally puts one invalid
            // fact (e.g. a discontinuous Composite GraphPath) alongside many
            // otherwise-valid ones. Validating fact-by-fact below drops only
            // the bad apples instead of discarding the whole batch, which
            // previously turned a single bad fact into zero facts for the
            // entire Engram.
            var (rawResponse, usage) = await _agent.GenerateRawWithUsageAsync(request, cancellationToken);
            RepairMojibakeInPlace(rawResponse);
            stopwatch.Stop();
            try
            {
                await _usageService.RecordAsync(
                    section.StructuredLearningDocumentId, engramId, "KnowledgeFacts", usage.AgentName,
                    usage.ModelName, usage.InputTokens, usage.OutputTokens, usage.CachedInputTokens,
                    stopwatch.ElapsedMilliseconds, cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Usage logging must never break the actual generation it measures.
            }
            response = rawResponse;
            // The model is asked to echo EngramId/EngramName/Language back
            // verbatim, but these echoed values are never actually used for
            // anything besides a self-consistency check below — the real
            // engramId/EngramName/Language always come from the request. A
            // single mistyped GUID digit or subtly altered accent in the
            // echoed title used to fail that check and silently wipe out
            // every otherwise-valid fact for the whole Engram. Trust the
            // request's own identity instead of requiring a perfect echo.
            response.EngramId = request.EngramId;
            response.EngramName = request.EngramName;
            response.Language = request.Language;
            response.KnowledgeFacts = FilterValidFacts(request, response, entityInputs, connectionInputs, engramId);
            if (response.KnowledgeFacts.Count == 0)
            {
                // Empty is only a hard failure when it would REGRESS an
                // engram that already had persisted facts (protects against
                // a flaky/failed regeneration silently wiping good data).
                // A genuinely sparse engram (e.g. a bare outline entry with
                // no real content, or no Entities/Connections to derive
                // facts from) legitimately has zero facts on its FIRST
                // generation — that's a valid, not an error, outcome.
                if (hadPreviousFacts)
                {
                    throw new InvalidOperationException("Knowledge Fact generation returned no valid KnowledgeFacts; previous facts must be preserved.");
                }
            }
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _logger.LogWarning(exception, "Knowledge Facts generation/validation failed for Engram {EngramId}; previous facts retained", engramId);
            return Failure(engramId, exception.Message);
        }

        _logger.LogInformation("Knowledge Facts validated for Engram {EngramId}: {FactCount} proposed, {MissingCount} missing graph facts", engramId, response.KnowledgeFacts.Count, response.MissingGraphFacts.Count);
        try
        {
            await using var writeContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
            var executionStrategy = writeContext.Database.CreateExecutionStrategy();
            await executionStrategy.ExecuteAsync(async () =>
            {
                await using var transaction = await writeContext.Database.BeginTransactionAsync(cancellationToken);
                var previousFacts = await writeContext.StructuredLearningKnowledgeFacts
                    .Where(fact => fact.EngramId == engramId)
                    .ToListAsync(cancellationToken);
                writeContext.StructuredLearningKnowledgeFacts.RemoveRange(previousFacts);
                foreach (var proposal in response.KnowledgeFacts)
                {
                    var fact = new StructuredLearningKnowledgeFact
                    {
                        KnowledgeFactId = Guid.NewGuid(),
                        EngramId = engramId,
                        Statement = NormalizeWhitespace(proposal.Statement),
                        FactType = proposal.FactType,
                        Importance = proposal.Importance,
                        DerivationType = proposal.DerivationType,
                        EpistemicStatus = proposal.EpistemicStatus,
                        Confidence = proposal.Confidence,
                        Language = language,
                        CreatedAt = DateTime.UtcNow
                    };
                    writeContext.StructuredLearningKnowledgeFacts.Add(fact);
                    foreach (var pathStep in proposal.GraphPath.OrderBy(step => step.StepOrder))
                    {
                        writeContext.StructuredLearningKnowledgeFactGraphPathSteps.Add(new StructuredLearningKnowledgeFactGraphPathStep
                        {
                            KnowledgeFactGraphPathStepId = Guid.NewGuid(),
                            KnowledgeFactId = fact.KnowledgeFactId,
                            ConnectionId = pathStep.ConnectionId,
                            StepOrder = pathStep.StepOrder,
                            CreatedAt = DateTime.UtcNow
                        });
                    }
                }

                await writeContext.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
            });
            var persisted = await LoadPersistedAsync(engramId, cancellationToken);
            var persistedIds = persisted.Select(fact => fact.KnowledgeFactId).ToList();
            _logger.LogInformation("Knowledge Facts transaction committed for Engram {EngramId}: {FactCount} facts", engramId, persisted.Count);
            return new StructuredLearningKnowledgeFactGenerationResult
            {
                EngramId = engramId,
                GenerationSucceeded = true,
                PersistenceSucceeded = true,
                KnowledgeFactsCreated = persisted.Count,
                MissingGraphFactsCount = response.MissingGraphFacts.Count,
                KnowledgeFactIds = persistedIds
            };
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _logger.LogError(exception, "Knowledge Facts transaction rolled back for Engram {EngramId}", engramId);
            return Failure(engramId, exception.Message, generationSucceeded: true);
        }
    }

    public async Task<List<StructuredLearningKnowledgeFact>> LoadPersistedAsync(Guid engramId, CancellationToken cancellationToken)
    {
        await using var context = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        return await context.StructuredLearningKnowledgeFacts
            .Where(fact => fact.EngramId == engramId)
            .OrderBy(fact => fact.Importance)
            .ThenBy(fact => fact.KnowledgeFactId)
            .ToListAsync(cancellationToken);
    }

    /// <summary>Incremental companion to <see cref="GenerateValidateAndPersistAsync"/>
    /// (2026-11-28), used ONLY by the "Explain with AI" visual-aid flow —
    /// never by the from-scratch Engram generation pipeline or the manual
    /// "Regenerate Graph and Knowledge Facts" button, both of which keep
    /// calling <see cref="GenerateValidateAndPersistAsync"/> exactly as
    /// before (full delete-then-regenerate of every Fact for the Engram).
    /// This method NEVER deletes existing facts — it asks the agent to
    /// derive facts using only the entities/connections touched by
    /// <paramref name="newConnectionIds"/> (plus their connected entities)
    /// as context, then ADDS any valid, non-duplicate result.
    /// <paramref name="additionalContext"/> (2026-11-28 fix) — the new
    /// connections being faceted here were themselves extracted from an
    /// attached image's AI explanation text, which is NOT part of
    /// section.Text. Without appending it here too, every proposed fact's
    /// evidence quote (necessarily drawn from that image text) fails
    /// <see cref="ValidateAgainstPersistedContext"/>'s "evidence must appear
    /// in SourceText" check and gets silently dropped — reproduced live on
    /// 2026-11-28 (16 facts proposed, 0 survived, all logged as "has
    /// evidence not found in the Engram SourceText").</summary>
    public async Task<StructuredLearningKnowledgeFactGenerationResult> GenerateIncrementalFactsForNewConnectionsAsync(
        Guid engramId, IReadOnlyCollection<Guid> newConnectionIds, CancellationToken cancellationToken, string? additionalContext = null)
    {
        if (newConnectionIds.Count == 0)
        {
            return new StructuredLearningKnowledgeFactGenerationResult { EngramId = engramId, GenerationSucceeded = true, PersistenceSucceeded = true, KnowledgeFactsCreated = 0 };
        }

        await using var readContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        var section = await readContext.StructuredLearningDocumentSections
            .Include(s => s.Document)
            .SingleOrDefaultAsync(s => s.StructuredLearningDocumentSectionId == engramId, cancellationToken);
        if (section is null || string.IsNullOrWhiteSpace(section.Text))
        {
            return Failure(engramId, "Engram was not found or has no SourceText.");
        }

        var combinedSourceText = string.IsNullOrWhiteSpace(additionalContext)
            ? section.Text
            : $"{section.Text}\n\n[AI explanation of an attached visual aid]\n{additionalContext.Trim()}";

        var language = ResolveLanguage(section.Document?.ConfigSnapshotJson, section.ConfigSnapshotJson, section.Text, _logger, engramId);
        var connectionRows = await readContext.StructuredLearningConnections
            .Where(connection => newConnectionIds.Contains(connection.StructuredLearningConnectionId))
            .Include(connection => connection.SourceEntity)
            .Include(connection => connection.TargetEntity)
            .ToListAsync(cancellationToken);
        if (connectionRows.Count == 0)
        {
            return new StructuredLearningKnowledgeFactGenerationResult { EngramId = engramId, GenerationSucceeded = true, PersistenceSucceeded = true, KnowledgeFactsCreated = 0 };
        }

        var touchedEntityIds = connectionRows.Select(c => c.SourceEntityId).Concat(connectionRows.Select(c => c.TargetEntityId)).Distinct().ToList();
        var entityRows = await readContext.StructuredLearningEntitySections
            .Where(link => link.StructuredLearningDocumentSectionId == engramId && touchedEntityIds.Contains(link.StructuredLearningEntityId))
            .Select(link => new { link.Entity.StructuredLearningEntityId, link.Entity.Name, link.Entity.EntityType, link.Entity.Description, link.Entity.Aliases })
            .Distinct()
            .ToListAsync(cancellationToken);
        var entityInputs = entityRows.Select(entity => new StructuredLearningKnowledgeFactEntityInput
        {
            EntityId = entity.StructuredLearningEntityId,
            CanonicalName = entity.Name,
            EntityType = entity.EntityType,
            Description = entity.Description,
            Aliases = entity.Aliases.ToList()
        }).ToList();
        var connectionInputs = connectionRows.Select(connection => new StructuredLearningKnowledgeFactConnectionInput
        {
            ConnectionId = connection.StructuredLearningConnectionId,
            SourceEntityId = connection.SourceEntityId,
            SourceEntityName = connection.SourceEntity.Name,
            TargetEntityId = connection.TargetEntityId,
            TargetEntityName = connection.TargetEntity.Name,
            RelationshipCategory = connection.RelationshipCategory,
            RelationshipLabel = connection.RelationshipLabel,
            Evidence = connection.Evidence,
            EpistemicStatus = connection.EpistemicStatus,
            Confidence = connection.Confidence
        }).ToList();

        var request = new StructuredLearningKnowledgeFactGenerationRequest
        {
            EngramId = engramId,
            EngramName = section.SubchapterTitle,
            Language = language,
            SourceText = combinedSourceText,
            Entities = entityInputs,
            Connections = connectionInputs
        };

        StructuredLearningKnowledgeFactGenerationResponse response;
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            var (rawResponse, usage) = await _agent.GenerateRawWithUsageAsync(request, cancellationToken);
            RepairMojibakeInPlace(rawResponse);
            stopwatch.Stop();
            try
            {
                await _usageService.RecordAsync(
                    section.StructuredLearningDocumentId, engramId, "KnowledgeFacts", usage.AgentName,
                    usage.ModelName, usage.InputTokens, usage.OutputTokens, usage.CachedInputTokens,
                    stopwatch.ElapsedMilliseconds, cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Usage logging must never break the actual generation it measures.
            }
            response = rawResponse;
            response.EngramId = request.EngramId;
            response.EngramName = request.EngramName;
            response.Language = request.Language;
            response.KnowledgeFacts = FilterValidFacts(request, response, entityInputs, connectionInputs, engramId);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _logger.LogWarning(exception, "Incremental Knowledge Facts generation failed for Engram {EngramId}; existing facts retained", engramId);
            return Failure(engramId, exception.Message);
        }

        try
        {
            await using var writeContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
            var existingStatements = await writeContext.StructuredLearningKnowledgeFacts
                .Where(fact => fact.EngramId == engramId)
                .Select(fact => fact.Statement)
                .ToListAsync(cancellationToken);
            var existingStatementSet = new HashSet<string>(existingStatements.Select(s => NormalizeWhitespace(s).ToLowerInvariant()), StringComparer.OrdinalIgnoreCase);

            var createdIds = new List<Guid>();
            var executionStrategy = writeContext.Database.CreateExecutionStrategy();
            await executionStrategy.ExecuteAsync(async () =>
            {
                await using var transaction = await writeContext.Database.BeginTransactionAsync(cancellationToken);
                foreach (var proposal in response.KnowledgeFacts)
                {
                    // Never delete anything here — only skip a proposal that
                    // literally duplicates a fact already persisted (e.g. a
                    // re-run of the same image explanation).
                    if (!existingStatementSet.Add(NormalizeWhitespace(proposal.Statement).ToLowerInvariant()))
                    {
                        continue;
                    }

                    var fact = new StructuredLearningKnowledgeFact
                    {
                        KnowledgeFactId = Guid.NewGuid(),
                        EngramId = engramId,
                        Statement = NormalizeWhitespace(proposal.Statement),
                        FactType = proposal.FactType,
                        Importance = proposal.Importance,
                        DerivationType = proposal.DerivationType,
                        EpistemicStatus = proposal.EpistemicStatus,
                        Confidence = proposal.Confidence,
                        Language = language,
                        CreatedAt = DateTime.UtcNow
                    };
                    writeContext.StructuredLearningKnowledgeFacts.Add(fact);
                    foreach (var pathStep in proposal.GraphPath.OrderBy(step => step.StepOrder))
                    {
                        writeContext.StructuredLearningKnowledgeFactGraphPathSteps.Add(new StructuredLearningKnowledgeFactGraphPathStep
                        {
                            KnowledgeFactGraphPathStepId = Guid.NewGuid(),
                            KnowledgeFactId = fact.KnowledgeFactId,
                            ConnectionId = pathStep.ConnectionId,
                            StepOrder = pathStep.StepOrder,
                            CreatedAt = DateTime.UtcNow
                        });
                    }
                    createdIds.Add(fact.KnowledgeFactId);
                }

                await writeContext.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
            });

            _logger.LogInformation("Incremental Knowledge Facts committed for Engram {EngramId}: {FactCount} new facts", engramId, createdIds.Count);
            return new StructuredLearningKnowledgeFactGenerationResult
            {
                EngramId = engramId,
                GenerationSucceeded = true,
                PersistenceSucceeded = true,
                KnowledgeFactsCreated = createdIds.Count,
                KnowledgeFactIds = createdIds
            };
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _logger.LogError(exception, "Incremental Knowledge Facts transaction rolled back for Engram {EngramId}", engramId);
            return Failure(engramId, exception.Message, generationSucceeded: true);
        }
    }

    /// <summary>Validates each proposed fact independently (reusing the same
    /// identity/structural/context checks as the strict path) and keeps only
    /// the ones that pass, logging a warning for every fact it drops. This
    /// prevents one malformed fact from wiping out an entire otherwise-good
    /// generation for the Engram.</summary>
    private List<StructuredLearningGeneratedKnowledgeFact> FilterValidFacts(
        StructuredLearningKnowledgeFactGenerationRequest request,
        StructuredLearningKnowledgeFactGenerationResponse response,
        IReadOnlyList<StructuredLearningKnowledgeFactEntityInput> entities,
        IReadOnlyList<StructuredLearningKnowledgeFactConnectionInput> connections,
        Guid engramId)
    {
        var validFacts = new List<StructuredLearningGeneratedKnowledgeFact>();
        var seenStatements = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var fact in response.KnowledgeFacts)
        {
            var candidate = new StructuredLearningKnowledgeFactGenerationResponse
            {
                EngramId = response.EngramId,
                EngramName = response.EngramName,
                Language = response.Language,
                KnowledgeFacts = [fact]
            };
            try
            {
                ValidateAgainstPersistedContext(request, candidate, entities, connections);
                if (!seenStatements.Add(NormalizeWhitespace(fact.Statement).ToLowerInvariant()))
                {
                    _logger.LogWarning("Knowledge Facts generation for Engram {EngramId} dropped duplicate fact '{Statement}'", engramId, fact.Statement);
                    continue;
                }
                validFacts.Add(fact);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                _logger.LogWarning("Knowledge Facts generation for Engram {EngramId} dropped invalid fact '{Statement}': {Reason}", engramId, fact.Statement, exception.Message);
            }
        }

        return validFacts;
    }

    private static void ValidateAgainstPersistedContext(
        StructuredLearningKnowledgeFactGenerationRequest request,
        StructuredLearningKnowledgeFactGenerationResponse response,
        IReadOnlyList<StructuredLearningKnowledgeFactEntityInput> entities,
        IReadOnlyList<StructuredLearningKnowledgeFactConnectionInput> connections)
    {
        StructuredLearningKnowledgeFactGenerationAgent.ValidateResponse(request, response);
        var entityIds = entities.Select(entity => entity.EntityId).ToHashSet();
        var entityTypes = entities.ToDictionary(entity => entity.EntityId, entity => entity.EntityType);
        var connectionMap = connections.ToDictionary(connection => connection.ConnectionId);
        var sourceText = NormalizeWhitespace(request.SourceText);
        foreach (var fact in response.KnowledgeFacts)
        {
            if (fact.SourceEntityIds.Any(id => !entityIds.Contains(id)))
            {
                throw new InvalidOperationException($"Fact '{fact.Statement}' references an entity outside the Engram.");
            }
            foreach (var evidence in fact.Evidence)
            {
                var normalizedEvidence = NormalizeWhitespace(evidence);
                if (!sourceText.Contains(normalizedEvidence, StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidOperationException($"Fact '{fact.Statement}' has evidence not found in the Engram SourceText.");
                }
            }
            var pathIds = fact.GraphPath.Select(step => step.ConnectionId).ToList();
            var pathEntityIds = pathIds
                .SelectMany(pathId => new[] { connectionMap[pathId].SourceEntityId, connectionMap[pathId].TargetEntityId })
                .Distinct()
                .ToHashSet();
            if (!fact.SourceEntityIds.ToHashSet().SetEquals(pathEntityIds))
            {
                throw new InvalidOperationException($"Fact '{fact.Statement}' has SourceEntityIds inconsistent with its GraphPath.");
            }
            if (fact.SourceEntityIds.Count > 0 && fact.SourceEntityIds.All(id => IsEducationalContainer(entityTypes[id])))
            {
                throw new InvalidOperationException($"Fact '{fact.Statement}' is based only on an educational container.");
            }
            foreach (var pathId in pathIds)
            {
                if (!connectionMap.ContainsKey(pathId))
                {
                    throw new InvalidOperationException($"Fact '{fact.Statement}' references a connection outside the Engram.");
                }
                var connection = connectionMap[pathId];
                if (connection.SourceEntityId == Guid.Empty || connection.TargetEntityId == Guid.Empty)
                {
                    throw new InvalidOperationException($"Fact '{fact.Statement}' references an invalid connection.");
                }
            }
        }
    }

    private static string NormalizeWhitespace(string value) =>
        string.Join(' ', value.Trim().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    /// <summary>Repairs a reproducible mojibake bug observed in gpt-5-mini's
    /// Spanish-language structured-output responses for this agent
    /// (2026-10-08): strict JSON-schema constrained decoding occasionally
    /// drops a Latin accented character and replaces it with a literal
    /// " XX" (a space + its 2-digit Latin-1/CP1252 hex byte, no leading
    /// zero) — e.g. "imágenes" becomes "im E1genes", "relación" becomes
    /// "relaci F3n". Every Evidence fragment then fails its exact
    /// substring-of-SourceText check, so EVERY fact with an accented word
    /// gets silently dropped, turning any Spanish Engram into 0 Knowledge
    /// Facts. Only touches known Spanish-accent byte codes glued directly
    /// to surrounding letters (never English/ASCII text, never a real
    /// standalone token like a product code) to avoid false positives.</summary>
    internal static string RepairMojibake(string value)
    {
        if (string.IsNullOrEmpty(value) || !value.Contains(' '))
        {
            return value;
        }

        return MojibakeHexPattern().Replace(value, match =>
        {
            var hex = match.Groups["hex"].Value.ToUpperInvariant();
            return Latin1AccentByHex.TryGetValue(hex, out var ch) ? ch.ToString() : match.Value;
        });
    }

    private static void RepairMojibakeInPlace(StructuredLearningKnowledgeFactGenerationResponse response)
    {
        foreach (var fact in response.KnowledgeFacts)
        {
            fact.Statement = RepairMojibake(fact.Statement);
            for (var i = 0; i < fact.Evidence.Count; i++)
            {
                fact.Evidence[i] = RepairMojibake(fact.Evidence[i]);
            }
        }
        foreach (var missing in response.MissingGraphFacts)
        {
            missing.Statement = RepairMojibake(missing.Statement);
        }
    }

    private static readonly Dictionary<string, char> Latin1AccentByHex = new(StringComparer.OrdinalIgnoreCase)
    {
        ["C1"] = 'Á', ["C9"] = 'É', ["CD"] = 'Í', ["D3"] = 'Ó', ["DA"] = 'Ú',
        ["E1"] = 'á', ["E9"] = 'é', ["ED"] = 'í', ["F3"] = 'ó', ["FA"] = 'ú',
        ["D1"] = 'Ñ', ["F1"] = 'ñ', ["DC"] = 'Ü', ["FC"] = 'ü',
        ["A1"] = '¡', ["BF"] = '¿',
    };

    [System.Text.RegularExpressions.GeneratedRegex(@"(?<=\p{L}) (?<hex>[A-Fa-f0-9]{2})(?=\p{L})")]
    private static partial System.Text.RegularExpressions.Regex MojibakeHexPattern();

    private static string ResolveLanguage(string? documentConfigJson, string? sectionConfigJson, string? sampleText, ILogger logger, Guid engramId)
    {
        foreach (var configJson in new[] { sectionConfigJson, documentConfigJson })
        {
            if (string.IsNullOrWhiteSpace(configJson)) continue;
            try
            {
                var snapshot = JsonSerializer.Deserialize<JsonElement>(configJson);
                foreach (var prop in snapshot.EnumerateObject())
                {
                    if (string.Equals(prop.Name, "languageCode", StringComparison.OrdinalIgnoreCase) &&
                        prop.Value.ValueKind == JsonValueKind.String)
                    {
                        var code = prop.Value.GetString();
                        if (!string.IsNullOrWhiteSpace(code))
                        {
                            var resolved = code.Trim().ToLowerInvariant().StartsWith("es") ? "es" : "en";
                            logger.LogInformation("Resolved language '{Resolved}' from config for Engram {EngramId}", resolved, engramId);
                            return resolved;
                        }
                    }
                }
            }
            catch (JsonException) { }
        }

        var detected = DetectLanguageCode(sampleText);
        logger.LogInformation("No persisted languageCode found in config for Engram {EngramId}; heuristic detected '{Detected}'", engramId, detected);
        return detected;
    }

    private static string DetectLanguageCode(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return "es";
        }

        var padded = $" {text.ToLowerInvariant()} ";
        string[] englishWords = [" the ", " and ", " you ", " is ", " to ", " your ", " with ", " that ", " this "];
        string[] spanishWords = [" el ", " la ", " de ", " que ", " los ", " las ", " para ", " con ", " es ", " tu ", " artículo ", " articulo ", " ley ", " uif ", " sat "];

        var englishHits = englishWords.Count(w => padded.Contains(w));
        var spanishHits = spanishWords.Count(w => padded.Contains(w));

        return spanishHits >= englishHits ? "es" : "en";
    }

    private static bool IsEducationalContainer(string entityType) =>
        NormalizeWhitespace(entityType).Replace(" ", string.Empty, StringComparison.OrdinalIgnoreCase) is
            "learningmodule" or "section" or "activity" or "engram";

    private static StructuredLearningKnowledgeFactGenerationResult Failure(Guid engramId, string error, bool generationSucceeded = false) => new()
    {
        EngramId = engramId,
        GenerationSucceeded = generationSucceeded,
        PersistenceSucceeded = false,
        Errors = [error]
    };
}
