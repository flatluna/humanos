using System.Collections.Concurrent;
using HumanOS.Data;
using HumanOS.Models.Capabilities.Studio;
using Microsoft.EntityFrameworkCore;

namespace HumanOS.Services;

/// <summary>
/// Owns in-memory, in-process runs of Step 3 (pedagogy generation) — same
/// non-blocking start/poll pattern as
/// <see cref="StructuredLearningExtractionOrchestrator"/>, kept as its OWN
/// separate run store/slot so extraction and pedagogy runs never contend
/// with each other.
/// </summary>
public sealed class StructuredLearningPedagogyOrchestrator
{
    private readonly StructuredLearningPedagogyService _pedagogy;
    private readonly IDbContextFactory<HumanOsDbContext> _dbContextFactory;
    private readonly ConcurrentDictionary<Guid, RunSession> _runs = new();

    private readonly object _activeRunLock = new();
    private Guid? _activeRunId;

    public StructuredLearningPedagogyOrchestrator(StructuredLearningPedagogyService pedagogy, IDbContextFactory<HumanOsDbContext> dbContextFactory)
    {
        _pedagogy = pedagogy;
        _dbContextFactory = dbContextFactory;
    }

    /// <summary>Returns the currently in-progress run, if any (2026-08-30) —
    /// same recovery pattern as TraditionalCoursePipelineOrchestrator.GetActiveRun,
    /// used by the global "a course is generating" banner so a designer who
    /// navigated away (or reloaded/lost the in-memory RunId) can still find
    /// their way back to it.</summary>
    public StructuredLearningPedagogyRunStatus? GetActiveRun()
    {
        lock (_activeRunLock)
        {
            if (_activeRunId is Guid runId &&
                _runs.TryGetValue(runId, out var session) &&
                session.LatestStatus.Stage == StructuredLearningPedagogyStage.Running)
            {
                return session.LatestStatus;
            }

            return null;
        }
    }

    public bool IsConfigured => _pedagogy.IsConfigured;

    public sealed class ActiveRunConflictException(Guid activeRunId) : Exception(
        $"Ya hay una generación de pedagogía en curso (RunId: {activeRunId}). Espera a que termine antes de iniciar otra.")
    {
        public Guid ActiveRunId { get; } = activeRunId;
    }

    /// <summary>Thrown by <see cref="Start"/> (2026-11-30 request) when one or
    /// more Engrams in scope for this run still have zero Knowledge Facts —
    /// Pedagogy must not silently fall back to text-only grounding; the
    /// designer must generate Knowledge Facts for every in-scope Engram
    /// first (e.g. via the course page's "Arreglarlos todos" banner).</summary>
    public sealed class MissingKnowledgeFactsException(int missingCount, IReadOnlyList<string> missingSectionTitles) : Exception(
        $"{missingCount} Engram{(missingCount == 1 ? "" : "s")} en este curso todavía no tienen Knowledge Facts generados: " +
        $"{string.Join(", ", missingSectionTitles.Take(5))}{(missingSectionTitles.Count > 5 ? ", ..." : "")}. " +
        "Genera los Knowledge Facts de todos los Engrams antes de iniciar Pedagogy.")
    {
        public int MissingCount { get; } = missingCount;
        public IReadOnlyList<string> MissingSectionTitles { get; } = missingSectionTitles;
    }

    /// <summary>Requests cooperative cancellation of a running pedagogy run
    /// (2026-11-30) — cancels the shared CancellationTokenSource so the
    /// in-flight SemaphoreSlim/await chain in
    /// <see cref="StructuredLearningPedagogyService.RunAsync"/> stops
    /// starting new sections and unwinds via OperationCanceledException.
    /// Any section already mid-flight when cancelled may still finish its
    /// current agent call (cooperative, not instant) — this mirrors the
    /// same best-effort semantics as .NET's own CancellationToken model.
    /// Returns false if no running run with this id exists (already
    /// finished/cancelled, or unknown id).</summary>
    public bool Cancel(Guid runId)
    {
        if (!_runs.TryGetValue(runId, out var session))
        {
            return false;
        }

        if (session.LatestStatus.Stage != StructuredLearningPedagogyStage.Running)
        {
            return false;
        }

        session.CancellationTokenSource.Cancel();
        return true;
    }

    /// <summary>Hard gate (2026-11-30 request) — Pedagogy must not start if
    /// any in-scope Engram (same PedagogyStatus/range filtering Start already
    /// uses for its progress estimate) has a non-empty source text but zero
    /// Knowledge Facts. Sections with empty/whitespace Text are excluded
    /// (they can never have facts and are not a real gap). Throws
    /// <see cref="MissingKnowledgeFactsException"/> if any are found.</summary>
    private void EnsureKnowledgeFactsExistOrThrow(Guid documentId, bool forceRegenerateAll, int? fromEngramNumber, int? toEngramNumber)
    {
        using var dbContext = _dbContextFactory.CreateDbContext();
        var orderedSections = dbContext.StructuredLearningDocumentSections
            .Where(s => s.StructuredLearningDocumentId == documentId && !s.IsRemovedAfterProcessUpdate)
            .OrderBy(s => s.SortOrder)
            .Select(s => new
            {
                s.StructuredLearningDocumentSectionId,
                s.SubchapterTitle,
                s.Text,
                s.PedagogyStatus,
                HasFacts = dbContext.StructuredLearningKnowledgeFacts.Any(f => f.EngramId == s.StructuredLearningDocumentSectionId)
            })
            .ToList();

        var filtered = forceRegenerateAll
            ? orderedSections
            : orderedSections.Where(s => s.PedagogyStatus != StructuredLearningPedagogyStatus.Completed).ToList();

        var positioned = filtered.Select((s, index) => (section: s, position: index + 1)).AsEnumerable();

        if (fromEngramNumber is > 0 || toEngramNumber is > 0)
        {
            var from = fromEngramNumber is > 0 ? fromEngramNumber.Value : 1;
            var to = toEngramNumber is > 0 ? toEngramNumber.Value : filtered.Count;
            positioned = positioned.Where(x => x.position >= from && x.position <= to);
        }

        var missing = positioned
            .Select(x => x.section)
            .Where(s => !string.IsNullOrWhiteSpace(s.Text) && !s.HasFacts)
            .ToList();

        if (missing.Count > 0)
        {
            throw new MissingKnowledgeFactsException(missing.Count, missing.Select(s => s.SubchapterTitle).ToList());
        }
    }

    private void ClaimActiveRunSlotOrThrow(Guid runId)
    {
        lock (_activeRunLock)
        {
            if (_activeRunId is Guid existingRunId &&
                _runs.TryGetValue(existingRunId, out var existingSession) &&
                existingSession.LatestStatus.Stage == StructuredLearningPedagogyStage.Running)
            {
                throw new ActiveRunConflictException(existingRunId);
            }

            _activeRunId = runId;
        }
    }

    private void ReleaseActiveRunSlot(Guid runId)
    {
        lock (_activeRunLock)
        {
            if (_activeRunId == runId)
            {
                _activeRunId = null;
            }
        }
    }

    public StructuredLearningPedagogyRunStatus Start(
        Guid documentId,
        string languageCode,
        bool forceRegenerateAll = false,
        byte[]? uploadedImageBytes = null,
        string? uploadedImageContentType = null,
        string? referenceImageUsageInstruction = null,
        bool? usePerplexitySearch = null,
        int? fromEngramNumber = null,
        int? toEngramNumber = null)
    {
        EnsureKnowledgeFactsExistOrThrow(documentId, forceRegenerateAll, fromEngramNumber, toEngramNumber);

        var runId = Guid.NewGuid();
        ClaimActiveRunSlotOrThrow(runId);

        string? initialDocName = null;
        int? initialPendingCount = null;
        try
        {
            using var dbContext = _dbContextFactory.CreateDbContext();
            var docSummary = dbContext.StructuredLearningDocuments
                .Where(d => d.StructuredLearningDocumentId == documentId)
                .Select(d => new
                {
                    d.DocumentName,
                    OrderedStatuses = d.Sections.OrderBy(s => s.SortOrder).Select(s => s.PedagogyStatus).ToList()
                })
                .FirstOrDefault();
            initialDocName = docSummary?.DocumentName;

            if (docSummary is not null)
            {
                // Mirror StructuredLearningPedagogyService.RunAsync's own range
                // filtering exactly: filter by PedagogyStatus first (unless
                // forceRegenerateAll), THEN assign 1-based position within
                // that filtered list, THEN apply the from/to range — so the
                // initial "Starting" estimate matches the real total the run
                // will report instead of showing the whole document's pending
                // count when a designer only asked to redo a small engram
                // range (2026-09-20).
                var filtered = forceRegenerateAll
                    ? docSummary.OrderedStatuses
                    : docSummary.OrderedStatuses.Where(s => s != StructuredLearningPedagogyStatus.Completed).ToList();

                var positioned = filtered.Select((status, index) => (status, position: index + 1)).AsEnumerable();

                if (fromEngramNumber is > 0 || toEngramNumber is > 0)
                {
                    var from = fromEngramNumber is > 0 ? fromEngramNumber.Value : 1;
                    var to = toEngramNumber is > 0 ? toEngramNumber.Value : filtered.Count;
                    positioned = positioned.Where(x => x.position >= from && x.position <= to);
                }

                initialPendingCount = positioned.Count();
            }
        }
        catch
        {
            // Best-effort only
        }

        var session = new RunSession();
        _runs[runId] = session;
        var cts = session.CancellationTokenSource;
        session.UpdateStatus(StructuredLearningPedagogyRunStatus.Running(runId, documentId, initialDocName, "Starting", initialPendingCount, 0, null, fromEngramNumber, toEngramNumber));

        session.BackgroundTask = Task.Run(async () =>
        {
            try
            {
                string? documentName = null;
                try
                {
                    await using var dbContext = await _dbContextFactory.CreateDbContextAsync(CancellationToken.None);
                    documentName = await dbContext.StructuredLearningDocuments
                        .Where(d => d.StructuredLearningDocumentId == documentId)
                        .Select(d => d.DocumentName)
                        .FirstOrDefaultAsync(CancellationToken.None);
                }
                catch
                {
                    // Best-effort only — the banner still works without a name.
                }

                var result = await _pedagogy.RunAsync(
                    documentId,
                    languageCode,
                    (step, completed, total, activeTitles) =>
                        session.UpdateStatus(StructuredLearningPedagogyRunStatus.Running(runId, documentId, documentName, step, total, completed, activeTitles, fromEngramNumber, toEngramNumber)),
                    cts.Token,
                    forceRegenerateAll,
                    uploadedImageBytes,
                    uploadedImageContentType,
                    referenceImageUsageInstruction,
                    illustrationOverride: null,
                    usePerplexitySearch: usePerplexitySearch,
                    fromEngramNumber: fromEngramNumber,
                    toEngramNumber: toEngramNumber);

                session.UpdateStatus(StructuredLearningPedagogyRunStatus.Completed(runId, documentId, result));
            }
            catch (OperationCanceledException) when (cts.IsCancellationRequested)
            {
                session.UpdateStatus(StructuredLearningPedagogyRunStatus.Failed(runId, documentId, "Cancelado por el usuario."));
            }
            catch (Exception ex)
            {
                session.UpdateStatus(StructuredLearningPedagogyRunStatus.Failed(runId, documentId, ex.Message));
            }
            finally
            {
                ReleaseActiveRunSlot(runId);
            }
        }, CancellationToken.None);

        return session.LatestStatus;
    }

    public StructuredLearningPedagogyRunStatus GetStatus(Guid runId)
    {
        if (!_runs.TryGetValue(runId, out var session))
        {
            throw new InvalidOperationException($"No structured-learning-pedagogy run found with id '{runId}'.");
        }

        return session.LatestStatus;
    }

    private sealed class RunSession
    {
        private readonly object _lock = new();
        private StructuredLearningPedagogyRunStatus _latestStatus = null!;

        public CancellationTokenSource CancellationTokenSource { get; } = new();

        public Task? BackgroundTask { get; set; }

        public StructuredLearningPedagogyRunStatus LatestStatus
        {
            get { lock (_lock) { return _latestStatus; } }
        }

        public void UpdateStatus(StructuredLearningPedagogyRunStatus status)
        {
            lock (_lock) { _latestStatus = status; }
        }
    }
}
