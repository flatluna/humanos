using HumanOS.Agents.Studio;
using HumanOS.Data;
using HumanOS.Models.Capabilities.Studio;
using Microsoft.Data.SqlTypes;
using Microsoft.EntityFrameworkCore;

namespace HumanOS.Services;

/// <summary>
/// Knowledge Graph (2026-08-14) — extracts entities from one
/// <see cref="StructuredLearningDocumentSection"/> ("Engram") at a time,
/// via <see cref="StructuredLearningEntityExtractionAgent"/>, then:
/// 1) finds-or-creates the canonical <see cref="StructuredLearningEntity"/>
///    catalog row (deduplicated per tenant by normalized name + type);
/// 2) links it to the section via <see cref="StructuredLearningEntitySection"/>,
///    preserving the exact source evidence.
///
/// Idempotent by design: re-running for the same section never creates a
/// duplicate catalog entity (unique index on TenantId+NormalizedValue+
/// EntityType) nor a duplicate link row (unique index on EntityId+SectionId)
/// — both are look-up-then-insert, matching every other Studio service's
/// resumable-run discipline. Never modifies <see cref="StructuredLearningDocumentSection.Text"/>.
/// </summary>
public sealed class StructuredLearningEntityExtractionService
{
    private readonly StructuredLearningEntityExtractionAgent _extractionAgent;
    private readonly CapabilityEmbeddingService _embeddingService;
    private readonly StructuredLearningGenerationUsageService _usageService;
    private readonly StructuredLearningEntityClassService _entityClassService;
    private readonly IDbContextFactory<HumanOsDbContext> _dbContextFactory;

    public StructuredLearningEntityExtractionService(
        StructuredLearningEntityExtractionAgent extractionAgent,
        CapabilityEmbeddingService embeddingService,
        StructuredLearningGenerationUsageService usageService,
        StructuredLearningEntityClassService entityClassService,
        IDbContextFactory<HumanOsDbContext> dbContextFactory)
    {
        _extractionAgent = extractionAgent;
        _embeddingService = embeddingService;
        _usageService = usageService;
        _entityClassService = entityClassService;
        _dbContextFactory = dbContextFactory;
    }

    /// <summary>Entity extraction itself is the hard requirement; the
    /// embedding call is best-effort (entity still gets created/linked
    /// without it — only semantic-fallback retrieval degrades).</summary>
    public bool IsConfigured => _extractionAgent.IsConfigured;

    /// <summary>Normalizes a raw entity/alias/query string for exact-match
    /// comparisons — lowercased, trimmed, internal whitespace collapsed.
    /// Public so retrieval can normalize a user query the same way.</summary>
    public static string Normalize(string value) =>
        string.Join(' ', value.Trim().ToLowerInvariant().Split(
            (char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    /// <summary>Knowledge Graph Topic scoping (2026-08-16) — document-
    /// structural entity types (an article/section/document reference, NOT
    /// a general legal/domain concept) must be scoped by Topic to avoid
    /// e.g. "Artículo 1o." of two unrelated laws colliding just because
    /// both share the same broader SubjectId. Best-effort keyword match
    /// since EntityType is free text from the LLM, not a fixed enum.</summary>
    public static bool IsDocumentStructuralType(string entityType)
    {
        var t = entityType.ToLowerInvariant();
        return t.Contains("article") || t.Contains("legalreference") || t.Contains("documentsection") ||
               t.Contains("clause") || t == "document" || t.Contains("legaldocument");
    }

    /// <summary>Whether a master-registry candidate entity is in scope for
    /// THIS document's Topic — general concepts (non-structural) are always
    /// in scope (shared across the whole domain); structural entities
    /// (Article/LegalReference/...) require an EXACT TopicId match so
    /// "Artículo 1o." from a different law never becomes a match
    /// candidate.</summary>
    public static bool IsCandidateInScope(string candidateEntityType, Guid? candidateTopicId, Guid? documentTopicId) =>
        !IsDocumentStructuralType(candidateEntityType) || candidateTopicId == documentTopicId;

    private static bool IsEducationalContainer(string name, string entityType)
    {
        var normalizedName = Normalize(name).Replace(" ", string.Empty, StringComparison.Ordinal);
        var normalizedType = Normalize(entityType).Replace(" ", string.Empty, StringComparison.Ordinal);
        return normalizedName is "engram" or "learningmodule" or "learningunit" or "lesson" or "chapter" or "section" ||
               normalizedType is "engram" or "learningmodule" or "learningunit";
    }

    /// <summary>Strips OCR image descriptions (e.g. descriptions of national seals, stamps,
    /// letterhead emblems) from the raw section text before feeding to the LLM extractor.</summary>
    public static string CleanSectionText(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return string.Empty;
        var cleaned = System.Text.RegularExpressions.Regex.Replace(
            text,
            @"\[(?:Descripci[óo]n\s+de\s+imagen|Image\s+description)[^\]]*\][\s\S]*?(?=(?:\r?\n){2,}[A-ZÁÉÍÓÚ0-9]|$)",
            string.Empty,
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        return cleaned.Trim();
    }

    /// <summary>Extracts and persists entities for ONE section. Safe to
    /// call repeatedly (idempotent) — returns the number of NEW entity-to-
    /// section links created (0 if everything already existed or the
    /// section had no extractable entities).
    /// <paramref name="additionalContext"/> (2026-11-28) — optional extra
    /// text to feed the extractor ALONGSIDE the section's source text,
    /// WITHOUT ever writing it into <see cref="StructuredLearningDocumentSection.Text"/>.
    /// Used so an attached visual aid's "Explain with AI" text can enrich
    /// the Knowledge Graph for this Engram even though it was never part of
    /// the original source document.</summary>
    public async Task<int> ExtractForSectionAsync(Guid sectionId, CancellationToken cancellationToken, string? additionalContext = null)
    {
        await using var dbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);

        var section = await dbContext.StructuredLearningDocumentSections
            .FirstOrDefaultAsync(s => s.StructuredLearningDocumentSectionId == sectionId, cancellationToken)
            ?? throw new InvalidOperationException($"No se encontró la sección '{sectionId}'.");

        // Master de Clases (2026-08-14, Fase 2): only meaningful when the
        // document has a domain (SubjectId) set — documents created before
        // this feature (or without a Subject picked) fall back to the
        // original free-text EntityType behavior.
        var document = await dbContext.StructuredLearningDocuments
            .Where(d => d.StructuredLearningDocumentId == section.StructuredLearningDocumentId)
            .Select(d => new { d.SubjectId, d.TopicId })
            .FirstOrDefaultAsync(cancellationToken);
        var subjectId = document?.SubjectId;
        var topicId = document?.TopicId;

        var existingClasses = subjectId is Guid domainId
            ? await _entityClassService.GetForDomainAsync(section.TenantId, domainId, cancellationToken)
            : [];

        // Master registry (2026-08-15, GraphRAG-style entity resolution):
        // the REAL canonical entities already saved for this domain, from
        // OTHER Engrams processed earlier (never from this section itself —
        // extraction stays strictly per-Engram). Fase 4 (2026-08-15): ranked
        // by semantic similarity to THIS section's own already-computed
        // Embedding — same VectorDistance pattern as
        // NodeKnowledgeIndexService.SearchAsync — instead of just "most
        // recent N", so the candidate list actually reflects what's
        // relevant to this section's text. Entities with no embedding yet
        // (legacy rows) are appended afterwards, most-recent-first, so
        // nothing is silently excluded from consideration. Short "m0",
        // "m1"... ids are generated here (never by the model) so the
        // response only ever has to echo back a short token instead of
        // repeating full entity names.
        const int semanticCandidateCount = 40;
        const int fallbackCandidateCount = 20;
        var masterEntities = new List<(Guid Id, string Name, List<string> Aliases)>();
        if (subjectId is Guid subject)
        {
            var semanticMatches = await dbContext.StructuredLearningEntities
                .Where(e => e.TenantId == section.TenantId && e.SubjectId == subject && e.Embedding != null)
                .OrderBy(e => EF.Functions.VectorDistance("cosine", e.Embedding!.Value, section.Embedding))
                .Take(semanticCandidateCount)
                .Select(e => new { e.StructuredLearningEntityId, e.Name, e.Aliases, e.EntityType, e.TopicId })
                .ToListAsync(cancellationToken);
            masterEntities.AddRange(semanticMatches
                .Where(e => IsCandidateInScope(e.EntityType, e.TopicId, topicId))
                .Select(e => (e.StructuredLearningEntityId, e.Name, e.Aliases)));

            var seenIds = masterEntities.Select(e => e.Id).ToHashSet();
            var noEmbeddingFallback = await dbContext.StructuredLearningEntities
                .Where(e => e.TenantId == section.TenantId && e.SubjectId == subject && e.Embedding == null && !seenIds.Contains(e.StructuredLearningEntityId))
                .OrderByDescending(e => e.CreatedDate)
                .Take(fallbackCandidateCount)
                .Select(e => new { e.StructuredLearningEntityId, e.Name, e.Aliases, e.EntityType, e.TopicId })
                .ToListAsync(cancellationToken);
            masterEntities.AddRange(noEmbeddingFallback
                .Where(e => IsCandidateInScope(e.EntityType, e.TopicId, topicId))
                .Select(e => (e.StructuredLearningEntityId, e.Name, e.Aliases)));
        }
        var masterIdMap = new Dictionary<string, Guid>();
        var masterCandidates = new List<(string Id, string Name, IReadOnlyList<string> Aliases)>();
        for (var i = 0; i < masterEntities.Count; i++)
        {
            var candidateId = $"m{i}";
            masterIdMap[candidateId] = masterEntities[i].Id;
            masterCandidates.Add((candidateId, masterEntities[i].Name, masterEntities[i].Aliases));
        }

        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        var cleanedText = CleanSectionText(section.Text);
        if (!string.IsNullOrWhiteSpace(additionalContext))
        {
            // Clearly labeled so the extractor can still attribute findings to the real
            // source text vs. an AI-generated description of an attached visual aid —
            // section.Text itself is never mutated by this.
            cleanedText = $"{cleanedText}\n\n[AI explanation of an attached visual aid]\n{additionalContext.Trim()}";
        }
        var extractionResult = await _extractionAgent.ExtractAsync(
            section.SubchapterTitle, cleanedText, existingClasses.Select(c => c.DisplayLabel).ToList(), masterCandidates, cancellationToken);
        stopwatch.Stop();

        try
        {
            await _usageService.RecordAsync(
                section.StructuredLearningDocumentId, sectionId, "KnowledgeGraph", "StructuredLearningEntityExtractionAgent",
                extractionResult.ModelName, extractionResult.InputTokens, extractionResult.OutputTokens,
                extractionResult.CachedInputTokens, stopwatch.ElapsedMilliseconds, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Usage logging must never break the actual extraction it measures.
        }

        var extraction = extractionResult.Response;
        extraction.Entities = MergeEquivalentExtractions(extraction.Entities);
        if (extraction.Entities.Count == 0)
        {
            return 0;
        }

        // Persistence retry (2026-08-18): sections are processed in
        // parallel (see StructuredLearningExtractionService's
        // Parallel.ForEachAsync), each with its own DbContext — two
        // sections can both decide the SAME new entity/alias doesn't exist
        // yet (neither has committed) and both try to insert it, tripping
        // the unique index on (TenantId, NormalizedValue, EntityType) at
        // SaveChangesAsync time ("An error occurred while saving the
        // entity changes"). Retrying with a BRAND NEW DbContext re-runs
        // ResolveEntityAsync's lookups, which will now find the row the
        // other task just committed and reuse it instead of re-inserting —
        // no re-call to the (expensive) extraction LLM needed.
        const int maxAttempts = 3;
        for (var attempt = 1; attempt <= maxAttempts; attempt++)
        {
            try
            {
                var earlyIds = await PersistEntitiesAsync(sectionId, section.TenantId, subjectId, topicId, section.Text, extraction.Entities, masterIdMap, removeStaleLinks: true, cancellationToken);
                return earlyIds.Count;
            }
            catch (DbUpdateException) when (attempt < maxAttempts)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(150 * attempt), cancellationToken);
            }
        }

        return (await PersistEntitiesAsync(sectionId, section.TenantId, subjectId, topicId, section.Text, extraction.Entities, masterIdMap, removeStaleLinks: true, cancellationToken)).Count;
    }

    /// <summary>Genuinely incremental counterpart to <see cref="ExtractForSectionAsync"/>
    /// for the "Explain with AI" visual-aid flow (2026-11-28 fix) ONLY — never called by
    /// the from-scratch Engram generation pipeline or the manual "Regenerate Graph and
    /// Knowledge Facts" button (which doesn't touch entities at all). Scopes extraction to
    /// JUST this one image's own explanation text (never the whole section's combined
    /// text), and ADDS the resulting entity links without removing any existing ones —
    /// unlike <see cref="ExtractForSectionAsync"/>, which always full-replaces every
    /// entity link for the section and can silently drop entities that came from
    /// previously-explained images when the LLM's re-extraction over a larger combined
    /// context doesn't re-mention every one of them.</summary>
    public async Task<int> ExtractIncrementalForSectionAsync(Guid sectionId, string additionalContext, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(additionalContext))
        {
            return 0;
        }

        await using var dbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);

        var section = await dbContext.StructuredLearningDocumentSections
            .FirstOrDefaultAsync(s => s.StructuredLearningDocumentSectionId == sectionId, cancellationToken)
            ?? throw new InvalidOperationException($"No se encontró la sección '{sectionId}'.");

        var document = await dbContext.StructuredLearningDocuments
            .Where(d => d.StructuredLearningDocumentId == section.StructuredLearningDocumentId)
            .Select(d => new { d.SubjectId, d.TopicId })
            .FirstOrDefaultAsync(cancellationToken);
        var subjectId = document?.SubjectId;
        var topicId = document?.TopicId;

        var existingClasses = subjectId is Guid domainId
            ? await _entityClassService.GetForDomainAsync(section.TenantId, domainId, cancellationToken)
            : [];

        // Master registry candidates must still include entities ALREADY linked to this
        // section (not just other Engrams) so the LLM can resolve against them instead of
        // creating near-duplicates (e.g. "Red neuronal" vs "Red neuronal artificial").
        const int semanticCandidateCount = 40;
        const int fallbackCandidateCount = 20;
        var masterEntities = new List<(Guid Id, string Name, List<string> Aliases)>();
        var alreadyLinkedEntities = await dbContext.StructuredLearningEntitySections
            .Where(l => l.StructuredLearningDocumentSectionId == sectionId)
            .Select(l => new { l.Entity.StructuredLearningEntityId, l.Entity.Name, l.Entity.Aliases })
            .Distinct()
            .ToListAsync(cancellationToken);
        masterEntities.AddRange(alreadyLinkedEntities.Select(e => (e.StructuredLearningEntityId, e.Name, e.Aliases)));

        if (subjectId is Guid subject)
        {
            var seenIds = masterEntities.Select(e => e.Id).ToHashSet();
            var semanticMatches = await dbContext.StructuredLearningEntities
                .Where(e => e.TenantId == section.TenantId && e.SubjectId == subject && e.Embedding != null && !seenIds.Contains(e.StructuredLearningEntityId))
                .OrderBy(e => EF.Functions.VectorDistance("cosine", e.Embedding!.Value, section.Embedding))
                .Take(semanticCandidateCount)
                .Select(e => new { e.StructuredLearningEntityId, e.Name, e.Aliases, e.EntityType, e.TopicId })
                .ToListAsync(cancellationToken);
            masterEntities.AddRange(semanticMatches
                .Where(e => IsCandidateInScope(e.EntityType, e.TopicId, topicId))
                .Select(e => (e.StructuredLearningEntityId, e.Name, e.Aliases)));

            seenIds = masterEntities.Select(e => e.Id).ToHashSet();
            var noEmbeddingFallback = await dbContext.StructuredLearningEntities
                .Where(e => e.TenantId == section.TenantId && e.SubjectId == subject && e.Embedding == null && !seenIds.Contains(e.StructuredLearningEntityId))
                .OrderByDescending(e => e.CreatedDate)
                .Take(fallbackCandidateCount)
                .Select(e => new { e.StructuredLearningEntityId, e.Name, e.Aliases, e.EntityType, e.TopicId })
                .ToListAsync(cancellationToken);
            masterEntities.AddRange(noEmbeddingFallback
                .Where(e => IsCandidateInScope(e.EntityType, e.TopicId, topicId))
                .Select(e => (e.StructuredLearningEntityId, e.Name, e.Aliases)));
        }

        var masterIdMap = new Dictionary<string, Guid>();
        var masterCandidates = new List<(string Id, string Name, IReadOnlyList<string> Aliases)>();
        for (var i = 0; i < masterEntities.Count; i++)
        {
            var candidateId = $"m{i}";
            masterIdMap[candidateId] = masterEntities[i].Id;
            masterCandidates.Add((candidateId, masterEntities[i].Name, masterEntities[i].Aliases));
        }

        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        // Scoped to JUST this image's own text (never section.Text, never other images'
        // explanations) — that's what makes this call genuinely incremental.
        var scopedText = $"[AI explanation of an attached visual aid]\n{additionalContext.Trim()}";
        var extractionResult = await _extractionAgent.ExtractAsync(
            section.SubchapterTitle, scopedText, existingClasses.Select(c => c.DisplayLabel).ToList(), masterCandidates, cancellationToken);
        stopwatch.Stop();

        try
        {
            await _usageService.RecordAsync(
                section.StructuredLearningDocumentId, sectionId, "KnowledgeGraph", "StructuredLearningEntityExtractionAgent",
                extractionResult.ModelName, extractionResult.InputTokens, extractionResult.OutputTokens,
                extractionResult.CachedInputTokens, stopwatch.ElapsedMilliseconds, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Usage logging must never break the actual extraction it measures.
        }

        var extraction = extractionResult.Response;
        extraction.Entities = MergeEquivalentExtractions(extraction.Entities);
        if (extraction.Entities.Count == 0)
        {
            return 0;
        }

        const int maxAttempts = 3;
        for (var attempt = 1; attempt <= maxAttempts; attempt++)
        {
            try
            {
                var addedIds = await PersistEntitiesAsync(sectionId, section.TenantId, subjectId, topicId, scopedText, extraction.Entities, masterIdMap, removeStaleLinks: false, cancellationToken);
                return addedIds.Count;
            }
            catch (DbUpdateException) when (attempt < maxAttempts)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(150 * attempt), cancellationToken);
            }
        }

        return (await PersistEntitiesAsync(sectionId, section.TenantId, subjectId, topicId, scopedText, extraction.Entities, masterIdMap, removeStaleLinks: false, cancellationToken)).Count;
    }

    /// <summary>Incremental-scope helper for the "Explain with AI" visual-aid
    /// flow (2026-11-28) ONLY — never called by the from-scratch Engram
    /// generation pipeline. Finds which of the entities already linked to
    /// this section are actually mentioned (by canonical name or alias) in
    /// <paramref name="additionalContext"/> (the attached image's AI
    /// explanation text), so a caller can scope a follow-up connection
    /// extraction to just those "new to this image" entities instead of the
    /// whole section's Knowledge Graph. Read-only — does not re-extract or
    /// persist anything; call <see cref="ExtractForSectionAsync"/> first.</summary>
    public async Task<IReadOnlyList<Guid>> FindEntitiesMentionedInTextAsync(Guid sectionId, string text, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return [];
        }

        await using var dbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        var linkedEntities = await dbContext.StructuredLearningEntitySections
            .Where(l => l.StructuredLearningDocumentSectionId == sectionId)
            .Select(l => new { l.StructuredLearningEntityId, l.Entity.Name, l.Entity.Aliases })
            .Distinct()
            .ToListAsync(cancellationToken);

        var matches = new List<Guid>();
        foreach (var entity in linkedEntities)
        {
            var namesToCheck = new List<string> { entity.Name };
            if (entity.Aliases is { Count: > 0 })
            {
                namesToCheck.AddRange(entity.Aliases);
            }
            if (namesToCheck.Any(name => !string.IsNullOrWhiteSpace(name) && text.Contains(name, StringComparison.OrdinalIgnoreCase)))
            {
                matches.Add(entity.StructuredLearningEntityId);
            }
        }

        return matches;
    }

    private async Task<List<Guid>> PersistEntitiesAsync(
        Guid sectionId, Guid tenantId, Guid? subjectId, Guid? topicId, string sectionText,
        List<ExtractedEntityDto> entities, Dictionary<string, Guid> masterIdMap, bool removeStaleLinks, CancellationToken cancellationToken)
    {
        await using var dbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);

        if (removeStaleLinks)
        {
            // Full replace (2026-09-26, mirrors StructuredLearningConnectionExtractionService's own
            // "REPLACES" behavior): a re-run of this method almost always means the section's Text
            // just changed (edit/review flow) — stale links pointing at sentences that no longer
            // exist in the section must be cleared first, or old and new entity mentions would pile
            // up together forever. This only removes the LINK to this section, never the shared
            // master Entity row itself (still used by other sections).
            var staleLinks = await dbContext.StructuredLearningEntitySections
                .Where(l => l.StructuredLearningDocumentSectionId == sectionId)
                .ToListAsync(cancellationToken);
            dbContext.StructuredLearningEntitySections.RemoveRange(staleLinks);
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        // removeStaleLinks == false (2026-11-28, ExtractIncrementalForSectionAsync): existing
        // links are left untouched — the "alreadyLinked" AnyAsync check further down already
        // skips re-adding a link that's already there, so this is purely additive.

        // Tracks entity ids already added to THIS batch (2026-08-26 fix) —
        // the DB-only AnyAsync check below can't see rows added earlier in
        // this same loop (not yet flushed), so two extracted mentions that
        // both resolve to the same entity (e.g. two aliases of one already-
        // known entity) would both pass it and hit the unique index
        // (EntityId, SectionId) together at SaveChangesAsync.
        var linkedEntityIdsInBatch = new HashSet<Guid>();

        var newlyLinkedEntityIds = new List<Guid>();
        foreach (var extracted in entities)
        {
            if (string.IsNullOrWhiteSpace(extracted.CanonicalName) || string.IsNullOrWhiteSpace(extracted.SourceText) ||
                IsEducationalContainer(extracted.CanonicalName, extracted.EntityType))
            {
                continue;
            }

            var (entity, resolutionStatus, matchConfidence, matchReason) = await ResolveEntityAsync(
                dbContext, tenantId, subjectId, topicId, extracted, masterIdMap, cancellationToken);

            if (!linkedEntityIdsInBatch.Add(entity.StructuredLearningEntityId))
            {
                continue;
            }

            var alreadyLinked = await dbContext.StructuredLearningEntitySections.AnyAsync(
                l => l.StructuredLearningEntityId == entity.StructuredLearningEntityId &&
                     l.StructuredLearningDocumentSectionId == sectionId,
                cancellationToken);
            if (alreadyLinked)
            {
                continue;
            }

            var startPosition = sectionText.IndexOf(extracted.SourceText, StringComparison.Ordinal);
            dbContext.StructuredLearningEntitySections.Add(new StructuredLearningEntitySection
            {
                StructuredLearningEntitySectionId = Guid.NewGuid(),
                StructuredLearningEntityId = entity.StructuredLearningEntityId,
                StructuredLearningDocumentSectionId = sectionId,
                TenantId = tenantId,
                SourceText = extracted.SourceText,
                StartPosition = startPosition >= 0 ? startPosition : null,
                EndPosition = startPosition >= 0 ? startPosition + extracted.SourceText.Length : null,
                ResolutionStatus = resolutionStatus,
                MatchConfidence = matchConfidence,
                MatchReason = matchReason,
                CreatedDate = DateTime.UtcNow
            });
            newlyLinkedEntityIds.Add(entity.StructuredLearningEntityId);
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return newlyLinkedEntityIds;
    }

    /// <summary>Resolves ONE extracted entity against the master registry
    /// for this domain — trusts the LLM's matched/new/ambiguous decision
    /// (<see cref="ExtractedEntityDto.ResolutionStatus"/>) FIRST, falling
    /// back to the original exact-normalized-name match only as a safety
    /// net (e.g. if the model picked "new" for an entity that in fact
    /// already exists verbatim). "ambiguous" entities still get a row (so
    /// the section keeps its evidence) but as a NEW entity — never merged
    /// automatically — so they can be reviewed/merged manually later.</summary>
    private async Task<(StructuredLearningEntity Entity, string ResolutionStatus, double? MatchConfidence, string? MatchReason)> ResolveEntityAsync(
        HumanOsDbContext dbContext, Guid tenantId, Guid? domainId, Guid? topicId, ExtractedEntityDto extracted,
        Dictionary<string, Guid> masterIdMap, CancellationToken cancellationToken)
    {
        extracted.EntityType = MasterEntityClasses.NormalizeEntityType(extracted.EntityType, extracted.CanonicalName);
        var normalized = Normalize(extracted.CanonicalName);

        // Master de Clases (2026-08-14, Fase 2): resolve/create the reusable
        // class BEFORE the entity lookup, so a document with no domain set
        // simply skips this (EntityClassId stays null, same as before).
        Guid? entityClassId = null;
        if (domainId is Guid domain)
        {
            var entityClass = await _entityClassService.FindOrCreateAsync(
                tenantId, domain, extracted.EntityType, extracted.EntityType, extracted.EntityTypeDescription, cancellationToken);
            entityClassId = entityClass.StructuredLearningEntityClassId;
        }

        // LLM-mediated resolution (2026-08-15) — trust a confident "matched"
        // decision against a real candidate from the master registry.
        if (extracted.ResolutionStatus == "matched" &&
            extracted.Confidence >= 0.90 &&
            !string.IsNullOrWhiteSpace(extracted.MasterEntityCandidateId) &&
            masterIdMap.TryGetValue(extracted.MasterEntityCandidateId, out var matchedEntityId))
        {
            var matchedEntity = await dbContext.StructuredLearningEntities.FirstOrDefaultAsync(
                e => e.StructuredLearningEntityId == matchedEntityId, cancellationToken);
            if (matchedEntity is not null)
            {
                MergeNewAliases(matchedEntity, extracted.Aliases);
                matchedEntity.EntityClassId ??= entityClassId;
                matchedEntity.OntologicalClass ??= extracted.OntologicalClass;
                return (matchedEntity, "matched", extracted.Confidence, extracted.MatchReason);
            }
        }

        // Safety net: exact normalized-name match within the domain, even
        // if the model said "new"/"ambiguous" — never fragment an obvious
        // literal duplicate just because the model missed it. Document-
        // structural types (Article/LegalReference/...) ALSO require the
        // same TopicId, so "Artículo 1o." from a different law never merges
        // just because both share the same broader SubjectId. The
        // structural-type check can't be translated to SQL (it's a plain
        // C# helper), so candidates are materialized first, then filtered.
        StructuredLearningEntity? existing;
        if (domainId is Guid)
        {
            var candidates = await dbContext.StructuredLearningEntities
                .Where(e => e.TenantId == tenantId && e.NormalizedValue == normalized)
                .ToListAsync(cancellationToken);
            existing = candidates.FirstOrDefault(e => !IsDocumentStructuralType(e.EntityType) || e.TopicId == topicId);

            if (existing is null)
            {
                var aliasCandidates = await dbContext.StructuredLearningEntities
                    .Where(e => e.TenantId == tenantId)
                    .ToListAsync(cancellationToken);
                existing = aliasCandidates.FirstOrDefault(e =>
                    (!IsDocumentStructuralType(e.EntityType) || e.TopicId == topicId) &&
                    e.Aliases.Any(alias => Normalize(alias) == normalized));
            }
        }
        else
        {
            existing = await dbContext.StructuredLearningEntities.FirstOrDefaultAsync(
                e => e.TenantId == tenantId && e.NormalizedValue == normalized && e.EntityType == extracted.EntityType,
                cancellationToken);
        }
        if (existing is not null)
        {
            MergeNewAliases(existing, extracted.Aliases);
            existing.EntityClassId ??= entityClassId;
            existing.OntologicalClass ??= extracted.OntologicalClass;
            return (existing, "matched", 1.0, "Exact normalized name match within this domain.");
        }

        // Genuinely new or ambiguous (never auto-merged) — create a new
        // catalog row; "ambiguous" ones are flagged via ResolutionStatus on
        // the link row for later human review, not silently merged.
        var status = extracted.ResolutionStatus is "ambiguous" ? "ambiguous" : "new";
        var confidence = extracted.ResolutionStatus is "ambiguous" ? (double?)extracted.Confidence : null;

        float[]? embedding = null;
        if (_embeddingService.IsConfigured)
        {
            var embeddingText = string.Join(" | ", new[] { extracted.CanonicalName, extracted.Description }
                .Concat(extracted.Aliases)
                .Where(s => !string.IsNullOrWhiteSpace(s)));
            embedding = await _embeddingService.GenerateEmbeddingAsync(embeddingText, cancellationToken);
        }

        var entity = new StructuredLearningEntity
        {
            StructuredLearningEntityId = Guid.NewGuid(),
            TenantId = tenantId,
            SubjectId = domainId,
            TopicId = topicId,
            Name = extracted.CanonicalName,
            EntityType = extracted.EntityType,
            EntityClassId = entityClassId,
            Description = extracted.Description,
            OntologicalClass = extracted.OntologicalClass,
            Aliases = extracted.Aliases,
            NormalizedValue = normalized,
            Embedding = embedding is null ? null : new SqlVector<float>(embedding),
            CreatedDate = DateTime.UtcNow
        };
        dbContext.StructuredLearningEntities.Add(entity);
        return (entity, status, confidence, extracted.MatchReason);
    }

    private static void MergeNewAliases(StructuredLearningEntity entity, List<string> newAliases)
    {
        var toAdd = newAliases.Where(a => !entity.Aliases.Contains(a, StringComparer.OrdinalIgnoreCase)).ToList();
        if (toAdd.Count > 0)
        {
            entity.Aliases = entity.Aliases.Concat(toAdd).ToList();
        }
    }

    private static List<ExtractedEntityDto> MergeEquivalentExtractions(List<ExtractedEntityDto> extractions)
    {
        var merged = new List<ExtractedEntityDto>();
        foreach (var extraction in extractions)
        {
            var forms = extraction.Aliases.Append(extraction.CanonicalName)
                .Where(form => !string.IsNullOrWhiteSpace(form))
                .Select(Normalize)
                .ToHashSet(StringComparer.Ordinal);
            var equivalent = merged.FirstOrDefault(existing =>
                forms.Overlaps(existing.Aliases.Append(existing.CanonicalName)
                    .Where(form => !string.IsNullOrWhiteSpace(form))
                    .Select(Normalize)));
            if (equivalent is null)
            {
                merged.Add(extraction);
                continue;
            }

            var aliasesToAdd = extraction.Aliases.Append(extraction.CanonicalName)
                .Where(alias => !string.Equals(alias, equivalent.CanonicalName, StringComparison.OrdinalIgnoreCase))
                .Where(alias => !equivalent.Aliases.Contains(alias, StringComparer.OrdinalIgnoreCase))
                .ToList();
            equivalent.Aliases.AddRange(aliasesToAdd);
            if (string.IsNullOrWhiteSpace(equivalent.Description))
            {
                equivalent.Description = extraction.Description;
            }
        }

        return merged;
    }
}
