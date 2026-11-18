using System.Collections.Concurrent;
using HumanOS.Data;
using Microsoft.EntityFrameworkCore;

namespace HumanOS.Services;

/// <summary>
/// "Add AI module" feature (2026-11-12) — appends a brand-new chapter (one
/// or more AI-generated Engrams) to an ALREADY EXISTING structured-learning
/// document, reusing <see cref="StructuredLearningSectionAdditionService"/>
/// as-is for each Engram (full 6-step pedagogy + Knowledge Graph per
/// Engram, exactly like the manual "Add Engram" feature) instead of
/// duplicating any generation logic. Same in-memory, non-blocking
/// start/poll pattern as <see cref="StructuredLearningPedagogyOrchestrator"/>.
/// </summary>
public sealed class StructuredLearningModuleAdditionOrchestrator
{
    private readonly StructuredLearningSectionAdditionService _sectionAddition;
    private readonly IDbContextFactory<HumanOsDbContext> _dbContextFactory;
    private readonly ConcurrentDictionary<Guid, RunSession> _runs = new();

    public StructuredLearningModuleAdditionOrchestrator(
        StructuredLearningSectionAdditionService sectionAddition,
        IDbContextFactory<HumanOsDbContext> dbContextFactory)
    {
        _sectionAddition = sectionAddition;
        _dbContextFactory = dbContextFactory;
    }

    public bool IsConfigured => _sectionAddition.IsConfigured;

    public sealed class ModuleEngramInput
    {
        /// <summary>Short title shown while the run is in progress — the
        /// real SubchapterTitle is whatever the AI agent actually invents
        /// from <see cref="Instruction"/> (same as the manual Add Engram
        /// flow).</summary>
        public string Title { get; set; } = string.Empty;

        /// <summary>What this Engram should teach — fed as-is into
        /// StructuredLearningSectionAdditionService.AddSectionAsync's own
        /// "instruction" parameter.</summary>
        public string Instruction { get; set; } = string.Empty;

        /// <summary>Real chart/data images (e.g. histograms) the professor
        /// attaches to THIS Engram (2026-11-12) — see
        /// StructuredLearningSectionAdditionService.ChartImageInput's own
        /// doc comment for how they're used.</summary>
        public List<StructuredLearningSectionAdditionService.ChartImageInput> ChartImages { get; set; } = [];
    }

    /// <summary>Starts a background run that creates <paramref name="engrams"/>
    /// in document order under a brand-new <paramref name="chapterTitle"/>.
    /// Position is resolved ONCE, before the first Engram is created:
    /// <paramref name="insertAtBeginning"/> wins if true; otherwise
    /// <paramref name="insertAfterChapterTitle"/> places the new chapter
    /// right after that existing chapter; null/not-found appends at the
    /// very end of the document. Every later Engram in this SAME new
    /// chapter then simply appends after the previous one, exactly like
    /// StructuredLearningSectionAdditionService already does for an
    /// existing chapter.</summary>
    public StructuredLearningModuleAdditionRunStatus Start(
        Guid documentId,
        string chapterTitle,
        IReadOnlyList<ModuleEngramInput> engrams,
        string languageCode,
        string? insertAfterChapterTitle,
        bool insertAtBeginning,
        string illustrationMode,
        bool? usePerplexitySearch)
    {
        if (string.IsNullOrWhiteSpace(chapterTitle))
        {
            throw new InvalidOperationException("Se requiere el título del nuevo módulo/capítulo.");
        }

        if (engrams.Count == 0)
        {
            throw new InvalidOperationException("Se requiere al menos un Engram para el nuevo módulo.");
        }

        var runId = Guid.NewGuid();
        var session = new RunSession();
        _runs[runId] = session;
        var createdIds = new List<Guid>();
        session.UpdateStatus(StructuredLearningModuleAdditionRunStatus.Running(
            runId, documentId, chapterTitle, "Starting", engrams.Count, 0, null, createdIds));

        session.BackgroundTask = Task.Run(async () =>
        {
            try
            {
                int firstEngramSortOrder;
                await using (var dbContext = await _dbContextFactory.CreateDbContextAsync(CancellationToken.None))
                {
                    var allSortOrders = await dbContext.StructuredLearningDocumentSections
                        .Where(s => s.StructuredLearningDocumentId == documentId)
                        .Select(s => new { s.SortOrder, s.ChapterTitle })
                        .ToListAsync(CancellationToken.None);

                    if (allSortOrders.Count == 0)
                    {
                        firstEngramSortOrder = 1;
                    }
                    else if (insertAtBeginning)
                    {
                        firstEngramSortOrder = allSortOrders.Min(s => s.SortOrder);
                    }
                    else
                    {
                        var afterChapterMax = string.IsNullOrWhiteSpace(insertAfterChapterTitle)
                            ? (int?)null
                            : allSortOrders.Where(s => s.ChapterTitle == insertAfterChapterTitle)
                                .Select(s => (int?)s.SortOrder)
                                .Max();

                        firstEngramSortOrder = afterChapterMax.HasValue
                            ? afterChapterMax.Value + 1
                            : allSortOrders.Max(s => s.SortOrder) + 1;
                    }
                }

                for (var i = 0; i < engrams.Count; i++)
                {
                    var engram = engrams[i];
                    session.UpdateStatus(StructuredLearningModuleAdditionRunStatus.Running(
                        runId, documentId, chapterTitle, "GeneratingEngram", engrams.Count, i, engram.Title, createdIds));

                    var newSectionId = await _sectionAddition.AddSectionAsync(
                        documentId,
                        chapterTitle,
                        engram.Instruction,
                        languageCode,
                        requiresSectionIds: [],
                        requiredBySectionIds: [],
                        illustrationMode: illustrationMode,
                        uploadedImageBytes: null,
                        uploadedImageContentType: null,
                        referenceImageUsageInstruction: null,
                        cancellationToken: CancellationToken.None,
                        usePerplexitySearch: usePerplexitySearch,
                        explicitSortOrderForNewChapter: i == 0 ? firstEngramSortOrder : null,
                        chartImages: engram.ChartImages);

                    createdIds.Add(newSectionId);

                    session.UpdateStatus(StructuredLearningModuleAdditionRunStatus.Running(
                        runId, documentId, chapterTitle, "GeneratingEngram", engrams.Count, i + 1, null, createdIds));
                }

                session.UpdateStatus(StructuredLearningModuleAdditionRunStatus.Completed(runId, documentId, chapterTitle, engrams.Count, createdIds));
            }
            catch (Exception ex)
            {
                session.UpdateStatus(StructuredLearningModuleAdditionRunStatus.Failed(
                    runId, documentId, chapterTitle, ex.Message, engrams.Count, createdIds.Count, createdIds));
            }
        }, CancellationToken.None);

        return session.LatestStatus;
    }

    public StructuredLearningModuleAdditionRunStatus GetStatus(Guid runId)
    {
        if (!_runs.TryGetValue(runId, out var session))
        {
            throw new InvalidOperationException($"No se encontró ninguna ejecución de adición de módulo con id '{runId}'.");
        }

        return session.LatestStatus;
    }

    private sealed class RunSession
    {
        private readonly object _lock = new();
        private StructuredLearningModuleAdditionRunStatus _latestStatus = null!;

        public Task? BackgroundTask { get; set; }

        public StructuredLearningModuleAdditionRunStatus LatestStatus
        {
            get { lock (_lock) { return _latestStatus; } }
        }

        public void UpdateStatus(StructuredLearningModuleAdditionRunStatus status)
        {
            lock (_lock) { _latestStatus = status; }
        }
    }
}
