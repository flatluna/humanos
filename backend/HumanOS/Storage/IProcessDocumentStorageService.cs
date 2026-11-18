using HumanOS.Contracts.ProcessDocuments;

namespace HumanOS.Storage;

public interface IProcessDocumentStorageService
{
    bool IsConfigured { get; }

    Task<string> UploadSourcePdfAsync(
        string organizationId,
        string documentId,
        string fileName,
        Stream content,
        CancellationToken cancellationToken = default);

    Task<Stream> DownloadEnrichedPdfAsync(
        string organizationId,
        string storagePath,
        CancellationToken cancellationToken = default);

    /// <summary>Downloads the original PDF exactly as uploaded by HR (before any extraction/enrichment),
    /// so HR can always compare "what I uploaded" vs. the enriched version Studio consumes.</summary>
    Task<Stream> DownloadSourcePdfAsync(
        string organizationId,
        string storagePath,
        CancellationToken cancellationToken = default);

    /// <summary>Copies the CURRENT source PDF (as uploaded by HR) into a never-overwritten
    /// version-history path (process-documents/{documentId}/source-archive/{versionLabel}.pdf) BEFORE
    /// it gets replaced by a newer upload, so every past version's original PDF stays downloadable.
    /// Returns false (no-op) if there is no current source PDF to archive yet.</summary>
    Task<bool> ArchiveSourcePdfAsync(
        string organizationId,
        string documentId,
        string versionLabel,
        CancellationToken cancellationToken = default);

    /// <summary>Downloads an archived version's original source PDF (saved by ArchiveSourcePdfAsync).
    /// Returns null if no PDF was archived for that version label (e.g. versions created before this
    /// feature existed).</summary>
    Task<Stream?> DownloadArchivedSourcePdfAsync(
        string organizationId,
        string documentId,
        string versionLabel,
        CancellationToken cancellationToken = default);

    Task<string> UploadEnrichedPdfAsync(
        string organizationId,
        string documentId,
        string fileName,
        Stream content,
        CancellationToken cancellationToken = default);

    Task<string> UploadStepImageAsync(
        string organizationId,
        string documentId,
        string blobFileName,
        Stream content,
        string contentType,
        CancellationToken cancellationToken = default);

    Task<string> SaveRawExtractionAsync(
        string organizationId,
        string documentId,
        RawDocumentExtractionResult rawResult,
        CancellationToken cancellationToken = default);

    Task<string> SaveStructuredResultAsync(
        string organizationId,
        string documentId,
        ProcessDocumentStructure structuredResult,
        CancellationToken cancellationToken = default);

    Task<ProcessDocumentStructure?> GetStructuredResultAsync(
        string organizationId,
        string documentId,
        CancellationToken cancellationToken = default);

    /// <summary>Archives a structure snapshot under a never-overwritten version history path
    /// (process-documents/{documentId}/structured/versions/{versionLabel}-{timestampUtc}.json),
    /// so every applied "new version" keeps the prior content retrievable instead of being lost.</summary>
    Task<string> ArchiveStructuredVersionAsync(
        string organizationId,
        string documentId,
        string versionLabel,
        ProcessDocumentStructure structuredResult,
        CancellationToken cancellationToken = default);

    /// <summary>Lists archived version snapshots for a document, most recent first.</summary>
    Task<List<ProcessDocumentVersionSummary>> ListArchivedVersionsAsync(
        string organizationId,
        string documentId,
        CancellationToken cancellationToken = default);

    /// <summary>Fetches one archived version snapshot by its blob name (as returned by ListArchivedVersionsAsync).</summary>
    Task<ProcessDocumentStructure?> GetArchivedVersionAsync(
        string organizationId,
        string documentId,
        string blobName,
        CancellationToken cancellationToken = default);

    /// <summary>Archives the reviewed diff (list of step changes) applied between two consecutive
    /// versions — kept forever next to the full snapshots so "what changed from v1 to v2" is always
    /// retrievable, not just the resulting content.</summary>
    Task<string> SaveVersionDiffAsync(
        string organizationId,
        string documentId,
        string fromVersion,
        string toVersion,
        List<ProcessVersionStepChange> changes,
        CancellationToken cancellationToken = default);

    /// <summary>Lists every archived version-to-version diff for a document, most recent first.</summary>
    Task<List<ProcessDocumentVersionDiffRecord>> ListVersionDiffsAsync(
        string organizationId,
        string documentId,
        CancellationToken cancellationToken = default);

    /// <summary>Permanently deletes one archived structure snapshot blob (as returned by
    /// ListArchivedVersionsAsync). Used only when "undoing" the most-recently-applied version, never for
    /// arbitrary mid-history deletion.</summary>
    Task DeleteArchivedVersionAsync(
        string organizationId,
        string documentId,
        string blobName,
        CancellationToken cancellationToken = default);

    /// <summary>Deletes the archived source PDF for one version label (saved by ArchiveSourcePdfAsync),
    /// if it exists. No-op if nothing was archived for that label.</summary>
    Task DeleteArchivedSourcePdfAsync(
        string organizationId,
        string documentId,
        string versionLabel,
        CancellationToken cancellationToken = default);

    /// <summary>Deletes every archived version-diff record whose ToVersion matches (there should normally
    /// be exactly one, but this clears duplicates from retried applies too).</summary>
    Task DeleteVersionDiffsByToVersionAsync(
        string organizationId,
        string documentId,
        string toVersion,
        CancellationToken cancellationToken = default);

    Task<bool> HasDocumentAsync(
        string organizationId,
        string documentId,
        CancellationToken cancellationToken = default);

    Task<string> SaveEmployeeAssignmentAsync(
        string organizationId,
        string assignmentId,
        EmployeeStepLearningAssignmentResponse assignment,
        CancellationToken cancellationToken = default);

    Task<EmployeeStepLearningAssignmentResponse?> GetEmployeeAssignmentAsync(
        string organizationId,
        string assignmentId,
        CancellationToken cancellationToken = default);

    /// <summary>Deletes every blob under process-documents/{documentId}/ for an organization — used to
    /// clean up a process that was never "Approved & Saved" (so it never got a SQL ProcessDocument row,
    /// meaning it's invisible in the processes list but its blob-only draft still exists and can be
    /// reopened by direct URL). Returns the number of blobs deleted.</summary>
    Task<int> DeleteDocumentBlobsAsync(
        string organizationId,
        string documentId,
        CancellationToken cancellationToken = default);
}
