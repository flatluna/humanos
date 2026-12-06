using HumanOS.Agents.Studio;
using HumanOS.Contracts.ProcessDocuments;
using HumanOS.Data;
using HumanOS.Models.Capabilities.Studio;
using Microsoft.Data.SqlTypes;
using Microsoft.EntityFrameworkCore;
using SharpToken;

namespace HumanOS.Services.ProcessDocuments;

/// <summary>
/// Generates (and selectively updates) a Studio Structured Learning course directly from an
/// EngramsIQ Evolution business process's own structure — one Engram (section) per chapter, built
/// straight from the chapter's own step text, never re-OCR'd from the enriched PDF — so each
/// Engram can be traced back to the exact process chapter/step it came from via
/// <see cref="StructuredLearningDocumentSection.SourceProcessChapterId"/>. This is what lets a new
/// process version mark only the Engrams whose source chapter actually changed as stale, instead
/// of forcing a full course regeneration every time (2026-11-14).
/// </summary>
public sealed class ProcessEngramGenerationService
{
    private readonly CapabilityEmbeddingService _embeddingService;
    private readonly StructuredLearningPedagogyOrchestrator _pedagogyOrchestrator;
    private readonly IDbContextFactory<HumanOsDbContext> _dbContextFactory;
    private readonly HumanOS.Storage.CapabilityGraphIllustrationStorageService _illustrationStorage;
    private readonly HumanOS.Agents.Studio.StructuredLearningEngramGapRestructureAgent _gapRestructureAgent;
    private readonly StructuredLearningKnowledgeFactGenerationService _knowledgeFactGeneration;
    private readonly StructuredLearningEntityExtractionService _entityExtraction;
    private readonly StructuredLearningConnectionExtractionService _connectionExtraction;
    private readonly GptEncoding _tokenEncoding = GptEncoding.GetEncoding("cl100k_base");

    public ProcessEngramGenerationService(
        CapabilityEmbeddingService embeddingService,
        StructuredLearningPedagogyOrchestrator pedagogyOrchestrator,
        IDbContextFactory<HumanOsDbContext> dbContextFactory,
        HumanOS.Storage.CapabilityGraphIllustrationStorageService illustrationStorage,
        HumanOS.Agents.Studio.StructuredLearningEngramGapRestructureAgent gapRestructureAgent,
        StructuredLearningKnowledgeFactGenerationService knowledgeFactGeneration,
        StructuredLearningEntityExtractionService entityExtraction,
        StructuredLearningConnectionExtractionService connectionExtraction)
    {
        _embeddingService = embeddingService;
        _pedagogyOrchestrator = pedagogyOrchestrator;
        _dbContextFactory = dbContextFactory;
        _illustrationStorage = illustrationStorage;
        _gapRestructureAgent = gapRestructureAgent;
        _knowledgeFactGeneration = knowledgeFactGeneration;
        _entityExtraction = entityExtraction;
        _connectionExtraction = connectionExtraction;
    }

    public bool IsConfigured => _embeddingService.IsConfigured;

    /// <summary>Builds the plain-text body for one chapter's Engram, concatenating every one of
    /// its steps' objective + extracted source content — the same text already shown inline in
    /// the enriched PDF, just without the PDF round-trip.</summary>
    private static string BuildChapterText(ProcessChapter chapter)
    {
        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(chapter.Description))
        {
            parts.Add(chapter.Description);
        }

        foreach (var step in chapter.Steps)
        {
            parts.Add($"{step.StepNumber}. {step.StepName}");
            if (!string.IsNullOrWhiteSpace(step.Objective))
            {
                parts.Add($"Objective: {step.Objective}");
            }
            if (!string.IsNullOrWhiteSpace(step.SourceContent))
            {
                parts.Add(step.SourceContent);
            }
        }

        return string.Join("\n\n", parts.Where(p => !string.IsNullOrWhiteSpace(p)));
    }

    /// <summary>Builds the plain-text body for one step's Engram-equivalent unit — the same
    /// fragment that <see cref="BuildChapterText"/> contributes per step, used standalone so a
    /// step can be embedded and compared on its own (finer granularity than a whole chapter).</summary>
    private static string BuildStepText(ProcessStep step)
    {
        var parts = new List<string> { $"{step.StepNumber}. {step.StepName}" };
        if (!string.IsNullOrWhiteSpace(step.Objective))
        {
            parts.Add($"Objective: {step.Objective}");
        }
        if (!string.IsNullOrWhiteSpace(step.SourceContent))
        {
            parts.Add(step.SourceContent);
        }

        return string.Join("\n\n", parts.Where(p => !string.IsNullOrWhiteSpace(p)));
    }

    /// <summary>One unit of the CURRENT process structure's content, embedded with the exact same
    /// <see cref="CapabilityEmbeddingService.GenerateEmbeddingAsync"/> call used to build every
    /// existing Engram's <see cref="StructuredLearningDocumentSection.Embedding"/> — this is what
    /// lets the update-impact comparison be a true like-for-like vector match instead of a fragile
    /// title string match (2026-11-18, "mega challenge" step 2).</summary>
    public sealed class CandidateExtractionItem
    {
        public required string Kind { get; init; } // "chapter" or "step"
        public required string ChapterId { get; init; }
        public string? StepId { get; init; }

        /// <summary>Raw step number from the CURRENT process structure (e.g. "4"), only populated for
        /// Kind == "step" — the authoritative key for same-slot matching against an OLD section whose
        /// title encodes "Step 4. ..." (2026-11-18, step-number-aware update-impact matching).</summary>
        public string? StepNumber { get; init; }

        public required string Title { get; init; }
        public required string Text { get; init; }
        public required float[] Embedding { get; init; }

        /// <summary>Real images (screenshots/diagrams) extracted from the source document for this
        /// step, if any — same objects as <see cref="ProcessStep.StepImages"/>, carried through so a
        /// step reclassified as "modified" (same step number, different content) can surface its new
        /// image for the Engram update (2026-11-18).</summary>
        public List<ProcessStepImage> StepImages { get; init; } = [];
    }

    /// <summary>Step 1 of the Engram-update wizard: re-runs the SAME text-building + embedding
    /// pipeline used to originally create a process-sourced Engram (<see cref="BuildChapterText"/>/
    /// <see cref="BuildStepText"/> + <see cref="CapabilityEmbeddingService.GenerateEmbeddingAsync"/>)
    /// against the CURRENT process structure, producing one candidate per chapter AND one per step
    /// — so whichever granularity the live course's Engrams happen to use (one-per-chapter for
    /// courses generated by this service, finer for legacy/backfilled courses), the real best match
    /// is found by vector similarity regardless. Read-only: does not touch the course.</summary>
    public async Task<List<CandidateExtractionItem>> BuildCandidateExtractionAsync(
        ProcessDocumentStructure structure,
        CancellationToken cancellationToken)
    {
        var candidates = new List<CandidateExtractionItem>();

        foreach (var chapter in structure.Chapters)
        {
            var chapterText = BuildChapterText(chapter);
            if (!string.IsNullOrWhiteSpace(chapterText))
            {
                var chapterEmbedding = await _embeddingService.GenerateEmbeddingAsync(chapterText, cancellationToken);
                candidates.Add(new CandidateExtractionItem
                {
                    Kind = "chapter",
                    ChapterId = chapter.ChapterId,
                    Title = chapter.Title,
                    Text = chapterText,
                    Embedding = chapterEmbedding,
                });
            }

            foreach (var step in chapter.Steps)
            {
                var stepText = BuildStepText(step);
                if (string.IsNullOrWhiteSpace(stepText)) continue;

                var stepEmbedding = await _embeddingService.GenerateEmbeddingAsync(stepText, cancellationToken);
                candidates.Add(new CandidateExtractionItem
                {
                    Kind = "step",
                    ChapterId = chapter.ChapterId,
                    StepId = step.StepId,
                    StepNumber = step.StepNumber,
                    Title = $"{step.StepNumber}. {step.StepName}",
                    Text = stepText,
                    Embedding = stepEmbedding,
                    StepImages = step.StepImages,
                });
            }
        }

        return candidates;
    }

    /// <summary>First-time generation: creates a brand-new Structured Learning document with one
    /// section per process chapter. Returns the new document's ID (caller persists it onto
    /// <c>ProcessDocument.StudioDocumentId</c>).</summary>
    public async Task<Guid> GenerateAsync(
        Guid processDocumentId,
        Guid tenantId,
        string processTitle,
        ProcessDocumentStructure structure,
        string languageCode,
        CancellationToken cancellationToken,
        string? processVersion = null)
    {
        await using var dbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);

        var document = new StructuredLearningDocument
        {
            StructuredLearningDocumentId = Guid.NewGuid(),
            TenantId = tenantId,
            IsGlobal = false,
            SessionId = Guid.NewGuid(),
            DocumentName = processTitle,
            SourceCapabilityCode = "enterprise-evolution-process",
            ExecutiveSummary = structure.ExecutiveSummary,
            CourseLanguageCode = languageCode,
            UseScenedLecture = true,
            IncludeProductionStep = true,
            IncludeRecallStep = true,
            IncludeAssessmentStep = true,
            IncludeKnowledgeGraphEntities = false,
            IncludeKnowledgeGraphConnections = false,
            IncludeWorkplaceApplicationStep = true,
            IncludeHypothesisStep = true,
            CreatedDate = DateTime.UtcNow,
        };
        dbContext.StructuredLearningDocuments.Add(document);
        await dbContext.SaveChangesAsync(cancellationToken);

        var sortOrder = 0;
        foreach (var chapter in structure.Chapters)
        {
            var text = BuildChapterText(chapter);
            if (string.IsNullOrWhiteSpace(text))
            {
                continue;
            }

            await CreateSectionAsync(dbContext, document, processDocumentId, chapter, text, sortOrder, cancellationToken, processVersion);
            sortOrder++;
        }

        StartPedagogy(document.StructuredLearningDocumentId, languageCode);
        return document.StructuredLearningDocumentId;
    }

    /// <summary>Adds sections for any process chapter not yet linked to this Studio document (new
    /// chapters introduced by a new process version), onto an already-generated course.</summary>
    public async Task AddMissingChaptersAsync(
        Guid processDocumentId,
        Guid studioDocumentId,
        Guid tenantId,
        ProcessDocumentStructure structure,
        string languageCode,
        CancellationToken cancellationToken,
        string? processVersion = null)
    {
        await using var dbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);

        var document = await dbContext.StructuredLearningDocuments
            .FirstOrDefaultAsync(d => d.StructuredLearningDocumentId == studioDocumentId, cancellationToken);
        if (document == null) return;

        var existingChapterIds = await dbContext.StructuredLearningDocumentSections
            .Where(s => s.StructuredLearningDocumentId == studioDocumentId)
            .Select(s => s.SourceProcessChapterId)
            .ToListAsync(cancellationToken);
        var existingSet = existingChapterIds.Where(id => id != null).ToHashSet();

        var nextSortOrder = await dbContext.StructuredLearningDocumentSections
            .Where(s => s.StructuredLearningDocumentId == studioDocumentId)
            .Select(s => (int?)s.SortOrder)
            .MaxAsync(cancellationToken) ?? -1;
        nextSortOrder++;

        var addedAny = false;
        foreach (var chapter in structure.Chapters)
        {
            if (existingSet.Contains(chapter.ChapterId)) continue;

            var text = BuildChapterText(chapter);
            if (string.IsNullOrWhiteSpace(text)) continue;

            await CreateSectionAsync(dbContext, document, processDocumentId, chapter, text, nextSortOrder, cancellationToken, processVersion);
            nextSortOrder++;
            addedAny = true;
        }

        if (addedAny)
        {
            StartPedagogy(studioDocumentId, languageCode);
        }
    }

    /// <summary>Flags every section linked to one of the given (modified/removed) chapter IDs as
    /// stale, without touching its content yet — HR/Studio can then review and trigger
    /// <see cref="RegenerateStaleSectionsAsync"/> explicitly.</summary>
    public async Task<int> MarkStaleAsync(
        Guid studioDocumentId,
        IReadOnlyCollection<string> changedChapterIds,
        CancellationToken cancellationToken)
    {
        if (changedChapterIds.Count == 0) return 0;

        await using var dbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        var sections = await dbContext.StructuredLearningDocumentSections
            .Where(s => s.StructuredLearningDocumentId == studioDocumentId
                && s.SourceProcessChapterId != null
                && changedChapterIds.Contains(s.SourceProcessChapterId!))
            .ToListAsync(cancellationToken);

        foreach (var section in sections)
        {
            section.IsStaleAfterProcessUpdate = true;
        }

        if (sections.Count > 0)
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        return sections.Count;
    }

    /// <summary>Refreshes every stale section's text/embedding from the CURRENT process structure
    /// (matched by SourceProcessChapterId), clears the stale flag, resets its pedagogy status so
    /// the next <see cref="StructuredLearningPedagogyOrchestrator.Start"/> call regenerates only
    /// these (every other, non-stale, already-Completed section is skipped automatically).</summary>
    public async Task<int> RegenerateStaleSectionsAsync(
        Guid studioDocumentId,
        ProcessDocumentStructure currentStructure,
        string languageCode,
        CancellationToken cancellationToken,
        string? processVersion = null)
    {
        await using var dbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        var staleSections = await dbContext.StructuredLearningDocumentSections
            .Where(s => s.StructuredLearningDocumentId == studioDocumentId && s.IsStaleAfterProcessUpdate)
            .ToListAsync(cancellationToken);

        if (staleSections.Count == 0) return 0;

        var chapterById = currentStructure.Chapters.ToDictionary(c => c.ChapterId);

        var updatedCount = 0;
        foreach (var section in staleSections)
        {
            if (section.SourceProcessChapterId == null || !chapterById.TryGetValue(section.SourceProcessChapterId, out var chapter))
            {
                // Chapter was removed entirely in the new version — leave the Engram as-is
                // (still stale) rather than silently blanking real content; HR should decide
                // whether to delete this Engram manually.
                continue;
            }

            var text = BuildChapterText(chapter);
            if (string.IsNullOrWhiteSpace(text)) continue;

            section.PreviousText = section.Text;
            section.PreviousProcessVersionApplied = section.SourceProcessVersionApplied;

            section.ChapterTitle = chapter.Title;
            section.Capability = chapter.Title;
            section.Text = text;
            section.TotalCharacters = text.Length;
            section.TotalTokens = _tokenEncoding.Encode(text).Count;
            section.Embedding = new SqlVector<float>(await _embeddingService.GenerateEmbeddingAsync(text, cancellationToken));
            section.IsStaleAfterProcessUpdate = false;
            section.PedagogyStatus = StructuredLearningPedagogyStatus.NotStarted;
            section.SourceProcessVersionApplied = processVersion;
            updatedCount++;
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        if (updatedCount > 0)
        {
            StartPedagogy(studioDocumentId, languageCode);
        }

        return updatedCount;
    }

    /// <summary>One Engram's approved Fase 1 update: the EXACT text/images already shown to the
    /// reviewer in the Antes/Después preview (never re-derived/re-extracted here), so what gets
    /// applied is guaranteed to be what was approved.</summary>
    public sealed class Fase1SectionUpdate
    {
        public required Guid SectionId { get; init; }
        public required string NewText { get; init; }
        public List<Fase1ImageUpdate> NewStepImages { get; init; } = [];
    }

    public sealed class Fase1ImageUpdate
    {
        public int SourcePage { get; init; }
        public string ContentType { get; init; } = "image/png";
        public string DataUrl { get; init; } = "";
    }

    /// <summary>Result of applying a batch of Fase 1 updates: how many Engrams' text/images were
    /// updated, the pedagogy run that was kicked off to regenerate them (so the caller can poll its
    /// live step-by-step progress — same mechanism Step 3 of "Create Knowledge from PDF" already
    /// uses), and whether this course has Knowledge Graph entity/connection extraction enabled (so
    /// the UI can show that phase as "not applicable" instead of a fake pending step when it's off,
    /// as it is for this test course) (2026-11-18).</summary>
    public sealed class Fase1ApplyResult
    {
        public int UpdatedCount { get; init; }
        public Guid? PedagogyRunId { get; init; }
        public bool IncludeKnowledgeGraphEntities { get; init; }
        public bool IncludeKnowledgeGraphConnections { get; init; }
    }

    /// <summary>Applies the reviewer-approved Fase 1 (vector + LLM) updates directly — same overall
    /// pipeline as a brand-new Engram or Studio's "Edit mode" content replacement: update the
    /// section's text/embedding, replace its source-document images, then rerun the SAME pedagogy
    /// orchestrator (all of the document's configured steps — Teaching/scenes, Production, Recall,
    /// Assessment, Workplace Application, Hypothesis — and, if this course has them enabled,
    /// Knowledge Graph entity/connection extraction) using the course's OWN original
    /// CourseLanguageCode, never a hardcoded language (2026-11-18). Throws
    /// <see cref="StructuredLearningPedagogyOrchestrator.ActiveRunConflictException"/> verbatim
    /// (does NOT swallow it) so the caller can tell the reviewer a generation is already running
    /// instead of silently doing nothing.</summary>
    public async Task<Fase1ApplyResult> ApplyFase1SectionUpdatesAsync(
        Guid studioDocumentId,
        IReadOnlyList<Fase1SectionUpdate> updates,
        CancellationToken cancellationToken,
        string? processVersion = null)
    {
        if (updates.Count == 0) return new Fase1ApplyResult { UpdatedCount = 0 };

        await using var dbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        var document = await dbContext.StructuredLearningDocuments
            .FirstOrDefaultAsync(d => d.StructuredLearningDocumentId == studioDocumentId, cancellationToken);
        if (document == null) return new Fase1ApplyResult { UpdatedCount = 0 };


        var sectionIds = updates.Select(u => u.SectionId).ToList();
        var sections = await dbContext.StructuredLearningDocumentSections
            .Where(s => sectionIds.Contains(s.StructuredLearningDocumentSectionId))
            .ToListAsync(cancellationToken);
        var updateBySectionId = updates.ToDictionary(u => u.SectionId);

        var updatedCount = 0;
        foreach (var section in sections)
        {
            var update = updateBySectionId[section.StructuredLearningDocumentSectionId];
            if (string.IsNullOrWhiteSpace(update.NewText)) continue;

            section.PreviousText = section.Text;
            section.PreviousProcessVersionApplied = section.SourceProcessVersionApplied;

            section.Text = update.NewText;
            section.TotalCharacters = update.NewText.Length;
            section.TotalTokens = _tokenEncoding.Encode(update.NewText).Count;
            section.Embedding = new SqlVector<float>(await _embeddingService.GenerateEmbeddingAsync(update.NewText, cancellationToken));
            section.IsStaleAfterProcessUpdate = false;
            section.PedagogyStatus = StructuredLearningPedagogyStatus.NotStarted;
            section.SourceProcessVersionApplied = processVersion;
            updatedCount++;

            await ReplaceSourceDocumentImagesAsync(dbContext, section, update.NewStepImages, cancellationToken);
        }

        if (updatedCount == 0) return new Fase1ApplyResult { UpdatedCount = 0 };

        await dbContext.SaveChangesAsync(cancellationToken);

        // Unlike the other generation paths in this class, this one must NOT silently swallow a
        // conflict — the reviewer needs to know their update didn't start so they don't think it
        // silently failed.
        var runStatus = _pedagogyOrchestrator.Start(studioDocumentId, document.CourseLanguageCode);

        return new Fase1ApplyResult
        {
            UpdatedCount = updatedCount,
            PedagogyRunId = runStatus.RunId,
            IncludeKnowledgeGraphEntities = document.IncludeKnowledgeGraphEntities,
            IncludeKnowledgeGraphConnections = document.IncludeKnowledgeGraphConnections,
        };
    }

    /// <summary>Preview-only (no DB writes): reads every current Engram of the given course plus
    /// an already-generated Gap Analysis' detected changes, and asks
    /// <see cref="HumanOS.Agents.Studio.StructuredLearningEngramGapRestructureAgent"/> to propose
    /// which Engrams stay Unchanged, which need their content Modified, which should be Removed,
    /// and which brand-new Engrams are needed for Added process content with no existing match —
    /// the Deploy-step "Studio course impact" panel's follow-up action (2026-12-03). Throws if the
    /// agent isn't configured; callers should check <see cref="IsConfigured"/>-equivalent on the
    /// injected agent first if they want a friendlier error.</summary>
    public async Task<HumanOS.Agents.Studio.EngramGapRestructureResponse> BuildGapRestructureProposalAsync(
        Guid studioDocumentId,
        IReadOnlyList<HumanOS.Contracts.EnterpriseEvolution.GapAnalysisChange> changes,
        string languageCode,
        CancellationToken cancellationToken)
    {
        await using var dbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        var sections = await dbContext.StructuredLearningDocumentSections
            .AsNoTracking()
            .Where(s => s.StructuredLearningDocumentId == studioDocumentId)
            .OrderBy(s => s.SortOrder)
            .Select(s => new HumanOS.Agents.Studio.EngramGapRestructureInputSection
            {
                SectionId = s.StructuredLearningDocumentSectionId,
                SortOrder = s.SortOrder,
                ChapterTitle = s.ChapterTitle,
                SubchapterTitle = s.SubchapterTitle,
                Text = s.Text,
            })
            .ToListAsync(cancellationToken);

        var result = await _gapRestructureAgent.ProposeAsync(
            changes.Select(c => (c.Topic, c.StatusCode, c.ChangeSummary)).ToList(),
            sections,
            languageCode,
            cancellationToken);

        // The agent only returns each existing item's SectionId, not an echo of its input text —
        // stamp the original stored text back on here so the reviewer can diff it against
        // ProposedText instead of having to re-read the whole drafted replacement to spot the change.
        var textBySectionId = sections.ToDictionary(s => s.SectionId, s => s.Text);
        foreach (var item in result.Response.Items)
        {
            if (item.SectionId.HasValue && textBySectionId.TryGetValue(item.SectionId.Value, out var originalText))
            {
                item.OriginalText = originalText;
            }
        }

        return result.Response;
    }

    /// <summary>Result of <see cref="ApplyGapRestructureAsync"/>: how many Engrams were updated
    /// in-place (Modified), created brand-new (New), and soft-removed (Removed), plus the single
    /// pedagogy run kicked off to (re)generate Teaching/Recall/Assessment/Workplace/Hypothesis and,
    /// if enabled for this course, Knowledge Graph entities/connections — for ALL touched (Modified
    /// + New) Engrams in one batch, mirroring <see cref="Fase1ApplyResult"/>'s shape so the frontend
    /// can reuse the exact same progress-polling UI (2026-12-03).</summary>
    public sealed class GapRestructureApplyResult
    {
        public int ModifiedCount { get; init; }
        public int NewCount { get; init; }
        public int RemovedCount { get; init; }
        public Guid? PedagogyRunId { get; init; }
        public bool IncludeKnowledgeGraphEntities { get; init; }
        public bool IncludeKnowledgeGraphConnections { get; init; }
    }

    /// <summary>Applies the reviewer-approved subset of a gap-restructure proposal (see
    /// <see cref="BuildGapRestructureProposalAsync"/>): Modified items get their text/embedding
    /// replaced in place, New items become brand-new sections appended at the end, Removed items are
    /// soft-flagged (<see cref="StructuredLearningDocumentSection.IsRemovedAfterProcessUpdate"/> —
    /// never hard-deleted, so prior learner evidence stays auditable), then ONE pedagogy run is
    /// started covering every Modified + New Engram together. Unchanged/rejected items are ignored
    /// entirely. Throws <see cref="StructuredLearningPedagogyOrchestrator.ActiveRunConflictException"/>
    /// verbatim if a run is already in progress, same as <see cref="ApplyFase1SectionUpdatesAsync"/>.</summary>
    public async Task<GapRestructureApplyResult> ApplyGapRestructureAsync(
        Guid studioDocumentId,
        IReadOnlyList<HumanOS.Agents.Studio.EngramGapRestructureItemDto> approvedItems,
        CancellationToken cancellationToken,
        string? processVersion = null)
    {
        await using var dbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        var document = await dbContext.StructuredLearningDocuments
            .FirstOrDefaultAsync(d => d.StructuredLearningDocumentId == studioDocumentId, cancellationToken);
        if (document == null)
        {
            return new GapRestructureApplyResult { ModifiedCount = 0, NewCount = 0, RemovedCount = 0 };
        }

        var modifiedItems = approvedItems
            .Where(i => i.Action == HumanOS.Agents.Studio.EngramGapRestructureAction.Modified && i.SectionId.HasValue && !string.IsNullOrWhiteSpace(i.ProposedText))
            .ToList();
        var removedItems = approvedItems
            .Where(i => i.Action == HumanOS.Agents.Studio.EngramGapRestructureAction.Removed && i.SectionId.HasValue)
            .ToList();
        var newItems = approvedItems
            .Where(i => i.Action == HumanOS.Agents.Studio.EngramGapRestructureAction.New && !string.IsNullOrWhiteSpace(i.ProposedText))
            .ToList();

        var touchedSectionIds = modifiedItems.Select(i => i.SectionId!.Value)
            .Concat(removedItems.Select(i => i.SectionId!.Value))
            .ToList();
        var sectionsById = touchedSectionIds.Count == 0
            ? new Dictionary<Guid, StructuredLearningDocumentSection>()
            : await dbContext.StructuredLearningDocumentSections
                .Where(s => touchedSectionIds.Contains(s.StructuredLearningDocumentSectionId))
                .ToDictionaryAsync(s => s.StructuredLearningDocumentSectionId, cancellationToken);

        var modifiedCount = 0;
        foreach (var item in modifiedItems)
        {
            if (!sectionsById.TryGetValue(item.SectionId!.Value, out var section)) continue;

            var newText = item.ProposedText!;
            section.PreviousText = section.Text;
            section.PreviousProcessVersionApplied = section.SourceProcessVersionApplied;

            section.Text = newText;
            section.TotalCharacters = newText.Length;
            section.TotalTokens = _tokenEncoding.Encode(newText).Count;
            section.Embedding = new SqlVector<float>(await _embeddingService.GenerateEmbeddingAsync(newText, cancellationToken));
            section.IsStaleAfterProcessUpdate = false;
            section.PedagogyStatus = StructuredLearningPedagogyStatus.NotStarted;
            section.SourceProcessVersionApplied = processVersion;
            modifiedCount++;
        }

        var removedCount = 0;
        foreach (var item in removedItems)
        {
            if (!sectionsById.TryGetValue(item.SectionId!.Value, out var section)) continue;
            section.IsRemovedAfterProcessUpdate = true;
            removedCount++;
        }

        var nextSortOrder = (await dbContext.StructuredLearningDocumentSections
            .Where(s => s.StructuredLearningDocumentId == studioDocumentId)
            .Select(s => (int?)s.SortOrder)
            .MaxAsync(cancellationToken) ?? -1) + 1;

        // Idempotency guard (2026-12-04): a prior Apply attempt may have already inserted this
        // exact "New" item (e.g. the reviewer retried after the run failed partway through before
        // Knowledge Facts existed) — re-approving the SAME cached proposal must not create a
        // second duplicate Engram for it. Match on Chapter+Title, the same identity a New item is
        // defined by.
        var existingTitlesByChapter = (await dbContext.StructuredLearningDocumentSections
            .Where(s => s.StructuredLearningDocumentId == studioDocumentId && !s.IsRemovedAfterProcessUpdate)
            .Select(s => new { s.ChapterTitle, s.SubchapterTitle })
            .ToListAsync(cancellationToken))
            .Select(s => ((s.ChapterTitle ?? string.Empty), (s.SubchapterTitle ?? string.Empty)))
            .ToHashSet();

        var newCount = 0;
        var newSectionIds = new List<Guid>();
        foreach (var item in newItems)
        {
            if (existingTitlesByChapter.Contains(((item.ChapterTitle ?? string.Empty), (item.Title ?? string.Empty))))
            {
                // Already applied in a previous attempt — skip to avoid a duplicate Engram.
                continue;
            }

            var text = item.ProposedText!;
            var embedding = await _embeddingService.GenerateEmbeddingAsync(text, cancellationToken);
            var newSectionId = Guid.NewGuid();
            dbContext.StructuredLearningDocumentSections.Add(new StructuredLearningDocumentSection
            {
                StructuredLearningDocumentSectionId = newSectionId,
                StructuredLearningDocumentId = document.StructuredLearningDocumentId,
                TenantId = document.TenantId,
                SortOrder = nextSortOrder++,
                ChapterTitle = item.ChapterTitle,
                Capability = item.ChapterTitle,
                SubchapterTitle = item.Title,
                Text = text,
                TotalCharacters = text.Length,
                TotalTokens = _tokenEncoding.Encode(text).Count,
                Embedding = new SqlVector<float>(embedding),
                CreatedDate = DateTime.UtcNow,
                SourceProcessVersionApplied = processVersion,
            });
            newSectionIds.Add(newSectionId);
            newCount++;
        }

        if (modifiedCount == 0 && removedCount == 0 && newCount == 0)
        {
            return new GapRestructureApplyResult { ModifiedCount = 0, NewCount = 0, RemovedCount = 0 };
        }

        document.ContentUpdatedAtUtc = DateTime.UtcNow;
        await dbContext.SaveChangesAsync(cancellationToken);

        // Knowledge Facts generation derives every fact from this Engram's own Knowledge Graph
        // entities/connections (see StructuredLearningKnowledgeFactGenerationService) — a brand-new
        // "New" Engram has neither yet, so without extracting them first, Knowledge Fact generation
        // silently succeeds with zero facts (not an error), which then fails Pedagogy's hard gate
        // anyway. Modified Engrams got new Text too, so their existing graph is now stale and must
        // be re-extracted as well. Run entities -> connections -> Knowledge Facts, in that order, for
        // every touched (Modified + New) Engram before Pedagogy starts (2026-12-04).
        var touchedForGraph = modifiedItems.Select(i => i.SectionId!.Value).Concat(newSectionIds).ToList();
        foreach (var sectionId in touchedForGraph)
        {
            await _entityExtraction.ExtractForSectionAsync(sectionId, cancellationToken);
            await _connectionExtraction.ExtractForSectionAsync(sectionId, cancellationToken);
        }

        // Knowledge Facts must exist for every touched (Modified + New) Engram BEFORE Pedagogy can
        // start (StructuredLearningPedagogyOrchestrator.Start hard-gates on this) — generate them
        // here, one Engram at a time, so the whole regeneration pipeline (Knowledge Facts ->
        // Teaching/Recall/Assessment/Knowledge Graph) runs end to end for every changed/new Engram
        // instead of failing with MissingKnowledgeFactsException (2026-12-04).
        var touchedForFacts = touchedForGraph;
        foreach (var sectionId in touchedForFacts)
        {
            await _knowledgeFactGeneration.GenerateValidateAndPersistAsync(sectionId, cancellationToken);
        }

        Guid? pedagogyRunId = null;
        if (modifiedCount > 0 || newCount > 0)
        {
            // Must not silently swallow a conflict — the reviewer needs to know their apply didn't
            // kick off regeneration so they don't think it silently finished.
            var runStatus = _pedagogyOrchestrator.Start(studioDocumentId, document.CourseLanguageCode);
            pedagogyRunId = runStatus.RunId;
        }

        return new GapRestructureApplyResult
        {
            ModifiedCount = modifiedCount,
            NewCount = newCount,
            RemovedCount = removedCount,
            PedagogyRunId = pedagogyRunId,
            IncludeKnowledgeGraphEntities = document.IncludeKnowledgeGraphEntities,
            IncludeKnowledgeGraphConnections = document.IncludeKnowledgeGraphConnections,
        };
    }

    /// <summary>Replaces a section's real source-document images (same
    /// <see cref="StructuredLearningIllustrationPurpose.SourceDocument"/> purpose as every other
    /// Engram's process-sourced images) with the ones approved in the Fase 1 preview — removes the
    /// stale ones first (both the DB rows and their blobs) so an Engram whose content completely
    /// changed doesn't keep showing the OLD step's picture alongside the new one.</summary>
    private async Task ReplaceSourceDocumentImagesAsync(
        HumanOsDbContext dbContext,
        StructuredLearningDocumentSection section,
        IReadOnlyList<Fase1ImageUpdate> newImages,
        CancellationToken cancellationToken)
    {
        var existing = await dbContext.StructuredLearningIllustrations
            .Where(i => i.StructuredLearningDocumentSectionId == section.StructuredLearningDocumentSectionId
                && i.Purpose == StructuredLearningIllustrationPurpose.SourceDocument)
            .ToListAsync(cancellationToken);
        foreach (var old in existing)
        {
            if (_illustrationStorage.IsConfigured && !string.IsNullOrWhiteSpace(old.StoragePath))
            {
                try { await _illustrationStorage.DeleteIllustrationAsync(old.StoragePath, cancellationToken); }
                catch { /* best-effort cleanup — a dangling blob is harmless */ }
            }
        }
        dbContext.StructuredLearningIllustrations.RemoveRange(existing);

        if (!_illustrationStorage.IsConfigured || newImages.Count == 0) return;

        var imageIndex = 0;
        foreach (var image in newImages)
        {
            if (string.IsNullOrWhiteSpace(image.DataUrl)) { imageIndex++; continue; }

            byte[] imageBytes;
            try
            {
                var commaIndex = image.DataUrl.IndexOf(',');
                var base64 = commaIndex >= 0 ? image.DataUrl[(commaIndex + 1)..] : image.DataUrl;
                imageBytes = Convert.FromBase64String(base64);
            }
            catch (FormatException) { imageIndex++; continue; }

            string storagePath;
            try
            {
                await using var imageStream = new MemoryStream(imageBytes);
                storagePath = await _illustrationStorage.UploadIllustrationAsync(
                    section.TenantId,
                    section.StructuredLearningDocumentId,
                    section.StructuredLearningDocumentSectionId,
                    imageIndex,
                    imageStream,
                    string.IsNullOrWhiteSpace(image.ContentType) ? "image/png" : image.ContentType,
                    cancellationToken);
            }
            catch (Exception) { imageIndex++; continue; }

            dbContext.StructuredLearningIllustrations.Add(new StructuredLearningIllustration
            {
                StructuredLearningIllustrationId = Guid.NewGuid(),
                StructuredLearningDocumentSectionId = section.StructuredLearningDocumentSectionId,
                StoragePath = storagePath,
                Prompt = $"Imported from the updated business process source document (page {image.SourcePage})",
                Purpose = StructuredLearningIllustrationPurpose.SourceDocument,
                ImageModel = "process-document-extraction",
                CreatedDate = DateTime.UtcNow
            });
            imageIndex++;
        }
    }

    private async Task CreateSectionAsync(
        HumanOsDbContext dbContext,
        StructuredLearningDocument document,
        Guid processDocumentId,
        ProcessChapter chapter,
        string text,
        int sortOrder,
        CancellationToken cancellationToken,
        string? processVersion = null)
    {
        var embedding = await _embeddingService.GenerateEmbeddingAsync(text, cancellationToken);
        var section = new StructuredLearningDocumentSection
        {
            StructuredLearningDocumentSectionId = Guid.NewGuid(),
            StructuredLearningDocumentId = document.StructuredLearningDocumentId,
            TenantId = document.TenantId,
            SortOrder = sortOrder,
            ChapterTitle = chapter.Title,
            Capability = chapter.Title,
            SubchapterTitle = chapter.Title,
            Text = text,
            TotalCharacters = text.Length,
            TotalTokens = _tokenEncoding.Encode(text).Count,
            Embedding = new SqlVector<float>(embedding),
            CreatedDate = DateTime.UtcNow,
            SourceProcessDocumentId = processDocumentId,
            SourceProcessChapterId = chapter.ChapterId,
            SourceProcessStepId = chapter.Steps.FirstOrDefault()?.StepId,
            SourceProcessVersionApplied = processVersion,
        };
        dbContext.StructuredLearningDocumentSections.Add(section);
        await dbContext.SaveChangesAsync(cancellationToken);

        await AttachChapterStepImagesAsync(dbContext, section, chapter, cancellationToken);
    }

    /// <summary>
    /// Carries over the chapter's steps' REAL extracted source-document images (2026-11-16,
    /// see <see cref="HumanOS.Contracts.ProcessDocuments.ProcessStepImage"/>) onto the new Engram
    /// as <see cref="StructuredLearningIllustrationPurpose.SourceDocument"/> attachments — same
    /// gallery/pipeline as a reviewer manually attaching or an "Explain with AI" image, so every
    /// Engram automatically shows the real screenshots/diagrams from the business process document
    /// that covers it, instead of the designer having to re-upload them by hand in Studio.
    /// Best-effort: a storage failure here must never fail the course/section generation itself,
    /// since the section's text content is already safely persisted.
    /// </summary>
    private async Task AttachChapterStepImagesAsync(
        HumanOsDbContext dbContext,
        StructuredLearningDocumentSection section,
        ProcessChapter chapter,
        CancellationToken cancellationToken)
    {
        if (!_illustrationStorage.IsConfigured) return;

        var images = chapter.Steps
            .SelectMany(step => (step.StepImages ?? []).Select(img => (step, img)))
            .Where(pair => !string.IsNullOrWhiteSpace(pair.img.DataUrl))
            .ToList();
        if (images.Count == 0) return;

        var imageIndex = 0;
        foreach (var (step, image) in images)
        {
            byte[] imageBytes;
            try
            {
                var commaIndex = image.DataUrl.IndexOf(',');
                var base64 = commaIndex >= 0 ? image.DataUrl[(commaIndex + 1)..] : image.DataUrl;
                imageBytes = Convert.FromBase64String(base64);
            }
            catch (FormatException)
            {
                continue;
            }

            string storagePath;
            try
            {
                await using var imageStream = new MemoryStream(imageBytes);
                storagePath = await _illustrationStorage.UploadIllustrationAsync(
                    section.TenantId,
                    section.StructuredLearningDocumentId,
                    section.StructuredLearningDocumentSectionId,
                    imageIndex,
                    imageStream,
                    string.IsNullOrWhiteSpace(image.ContentType) ? "image/png" : image.ContentType,
                    cancellationToken);
            }
            catch (Exception)
            {
                imageIndex++;
                continue;
            }

            dbContext.StructuredLearningIllustrations.Add(new StructuredLearningIllustration
            {
                StructuredLearningIllustrationId = Guid.NewGuid(),
                StructuredLearningDocumentSectionId = section.StructuredLearningDocumentSectionId,
                StoragePath = storagePath,
                Prompt = $"Imported from the business process source document, step {step.StepNumber} \"{step.StepName}\" (page {image.SourcePage})",
                Purpose = StructuredLearningIllustrationPurpose.SourceDocument,
                ImageModel = "process-document-extraction",
                CreatedDate = DateTime.UtcNow
            });
            imageIndex++;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Best-effort: pedagogy generation runs in-process/background (same pattern as every
    /// other Studio entry point) — a failure to kick it off here must never fail the
    /// generation/update call itself, since the sections are already safely persisted.</summary>
    private void StartPedagogy(Guid studioDocumentId, string languageCode)
    {
        try
        {
            _pedagogyOrchestrator.Start(studioDocumentId, languageCode);
        }
        catch
        {
            // Best-effort — designer can manually resume generation from Studio if this is busy.
        }
    }
}
