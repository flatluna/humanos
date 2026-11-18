using System.Text.Json.Serialization;

namespace HumanOS.Contracts.ProcessDocuments;

/// <summary>
/// One matched/unmatched step comparison entry between the current (old) approved process structure
/// and a newly re-extracted structure from an updated source PDF ("mega reto" new-version feature).
/// Matching is done by an AI agent based on step MEANING, not step number, since numbering can shift
/// when chapters/steps are added or removed in the new document.
/// </summary>
public sealed class ProcessVersionStepChange
{
    [JsonPropertyName("status")]
    public string Status { get; set; } = "unchanged"; // added | removed | modified | unchanged

    [JsonPropertyName("chapterTitle")]
    public string ChapterTitle { get; set; } = string.Empty;

    [JsonPropertyName("oldStepId")]
    public string? OldStepId { get; set; }

    [JsonPropertyName("oldStepNumber")]
    public string? OldStepNumber { get; set; }

    [JsonPropertyName("oldStepName")]
    public string? OldStepName { get; set; }

    [JsonPropertyName("oldSourceContent")]
    public string? OldSourceContent { get; set; }

    [JsonPropertyName("newStepId")]
    public string? NewStepId { get; set; }

    [JsonPropertyName("newStepNumber")]
    public string? NewStepNumber { get; set; }

    [JsonPropertyName("newStepName")]
    public string? NewStepName { get; set; }

    [JsonPropertyName("newSourceContent")]
    public string? NewSourceContent { get; set; }

    /// <summary>Real images (screenshots/diagrams) embedded in the source document for the OLD
    /// (current, pre-change) step, if any — same objects as <see cref="ProcessStep.StepImages"/>
    /// (2026-11-16, so the version-review modal can show what image an "added"/"modified" step
    /// brought in, not just its text).</summary>
    [JsonPropertyName("oldStepImages")]
    public List<ProcessStepImage> OldStepImages { get; set; } = [];

    /// <summary>Same as <see cref="OldStepImages"/> but for the NEW (re-extracted) step.</summary>
    [JsonPropertyName("newStepImages")]
    public List<ProcessStepImage> NewStepImages { get; set; } = [];

    /// <summary>Short human-readable explanation of what changed, only populated for "modified".</summary>
    [JsonPropertyName("changeSummary")]
    public string? ChangeSummary { get; set; }

    /// <summary>Whether the user has accepted this change to be applied. Defaults to true (accept-all);
    /// the user can toggle individual entries off in the Review Changes screen before applying.</summary>
    [JsonPropertyName("accepted")]
    public bool Accepted { get; set; } = true;
}

/// <summary>Result of comparing a newly uploaded PDF against the current approved process structure.</summary>
public sealed class ProcessVersionCompareResponse
{
    [JsonPropertyName("documentId")]
    public string DocumentId { get; set; } = string.Empty;

    /// <summary>The full newly re-extracted structure — kept so the frontend can build the merged
    /// structure locally once the user has reviewed/toggled each change, without re-calling the AI.</summary>
    [JsonPropertyName("newStructure")]
    public ProcessDocumentStructure NewStructure { get; set; } = new();

    [JsonPropertyName("changes")]
    public List<ProcessVersionStepChange> Changes { get; set; } = [];

    [JsonPropertyName("addedCount")]
    public int AddedCount { get; set; }

    [JsonPropertyName("modifiedCount")]
    public int ModifiedCount { get; set; }

    [JsonPropertyName("removedCount")]
    public int RemovedCount { get; set; }

    [JsonPropertyName("unchangedCount")]
    public int UnchangedCount { get; set; }
}

/// <summary>Raw structured-output shape returned by the AI diff agent (compact — no full source text,
/// only indices/ids, to keep the matching call small and fast).</summary>
public sealed class ProcessVersionDiffAgentResult
{
    [JsonPropertyName("matches")]
    public List<ProcessVersionDiffAgentMatch> Matches { get; set; } = [];
}

public sealed class ProcessVersionDiffAgentMatch
{
    [JsonPropertyName("status")]
    public string Status { get; set; } = "unchanged"; // added | removed | modified | unchanged

    [JsonPropertyName("oldStepId")]
    public string? OldStepId { get; set; }

    [JsonPropertyName("newStepId")]
    public string? NewStepId { get; set; }

    [JsonPropertyName("changeSummary")]
    public string? ChangeSummary { get; set; }
}

/// <summary>Request body for applying a reviewed new-version diff: the frontend sends back the final
/// merged structure (built locally from NewStructure + Changes + which ones the user accepted) plus the
/// accepted change list for logging/audit purposes.</summary>
public sealed class ProcessVersionApplyRequest
{
    [JsonPropertyName("organizationId")]
    public string? OrganizationId { get; set; }

    [JsonPropertyName("userId")]
    public string? UserId { get; set; }

    [JsonPropertyName("mergedStructure")]
    public ProcessDocumentStructure MergedStructure { get; set; } = new();

    [JsonPropertyName("acceptedChangeCount")]
    public int AcceptedChangeCount { get; set; }

    [JsonPropertyName("sourceFileName")]
    public string? SourceFileName { get; set; }

    [JsonPropertyName("sourceContentBase64")]
    public string? SourceContentBase64 { get; set; }

    /// <summary>Full reviewed diff (every entry, whether accepted or rejected, with its final "accepted"
    /// flag) so the applied version history can show exactly what changed from the previous version to
    /// this one, not just the resulting snapshot.</summary>
    [JsonPropertyName("changes")]
    public List<ProcessVersionStepChange> Changes { get; set; } = [];
}

/// <summary>Archived record of the reviewed diff applied between two consecutive versions
/// (e.g. "1.0" -> "2.0"), kept forever alongside the full structure snapshots so the version-history UI
/// can show exactly what changed at each step, not just the before/after full content.</summary>
public sealed class ProcessDocumentVersionDiffRecord
{
    [JsonPropertyName("fromVersion")]
    public string FromVersion { get; set; } = string.Empty;

    [JsonPropertyName("toVersion")]
    public string ToVersion { get; set; } = string.Empty;

    [JsonPropertyName("archivedAtUtc")]
    public DateTimeOffset ArchivedAtUtc { get; set; }

    [JsonPropertyName("changes")]
    public List<ProcessVersionStepChange> Changes { get; set; } = [];
}

public sealed class ProcessVersionApplyResponse
{
    [JsonPropertyName("documentId")]
    public string DocumentId { get; set; } = string.Empty;

    [JsonPropertyName("newVersion")]
    public string NewVersion { get; set; } = string.Empty;

    /// <summary>Blob name of the archived snapshot of the PREVIOUS structure, taken right before this
    /// apply overwrote the "current" structure — nothing is ever discarded, every applied version is
    /// kept retrievable via the version-history endpoints.</summary>
    [JsonPropertyName("archivedPreviousVersionBlobName")]
    public string? ArchivedPreviousVersionBlobName { get; set; }

    /// <summary>Blob name of the archived diff record (from-&gt;to changes) for this apply.</summary>
    [JsonPropertyName("archivedDiffBlobName")]
    public string? ArchivedDiffBlobName { get; set; }

    /// <summary>Number of Studio engram (course section) entries flagged as stale by this apply,
    /// because their source chapter was modified/removed. 0 if no Studio course has been generated yet.</summary>
    [JsonPropertyName("staleEngramSectionsCount")]
    public int StaleEngramSectionsCount { get; set; }
}

/// <summary>One entry in a document's version history (list, not content — content is fetched separately
/// via the "get one version" endpoint to keep the list response small).</summary>
public sealed class ProcessDocumentVersionSummary
{
    [JsonPropertyName("blobName")]
    public string BlobName { get; set; } = string.Empty;

    [JsonPropertyName("versionLabel")]
    public string VersionLabel { get; set; } = string.Empty;

    [JsonPropertyName("archivedAtUtc")]
    public DateTimeOffset ArchivedAtUtc { get; set; }
}
