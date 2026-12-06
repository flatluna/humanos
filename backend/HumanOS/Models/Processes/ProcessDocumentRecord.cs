using HumanOS.Models.Tenancy;
using HumanOS.Models.OrgStructure;
using HumanOS.Models.People;

namespace HumanOS.Models.Processes;

/// <summary>
/// Persisted process document header and metadata.
/// Belongs to a tenant whose Blob container holds the raw/structured JSON artifacts.
/// </summary>
public sealed class ProcessDocumentRecord
{
    public Guid ProcessDocumentId { get; set; }

    public Guid TenantId { get; set; }

    public Tenant? Tenant { get; set; }

    public Guid? DepartmentId { get; set; }

    public Department? Department { get; set; }

    public Guid? JobRoleId { get; set; }

    public JobRole? JobRole { get; set; }

    /// <summary>Person accountable for this process as a business asset (e.g. the process
    /// owner who keeps it current). Independent from who uploaded/analyzed the document.</summary>
    public Guid? OwnerPersonId { get; set; }

    public Person? OwnerPerson { get; set; }

    /// <summary>Person who authored the document content. This is independent from
    /// the authenticated person who created the record.</summary>
    public Guid? AuthorPersonId { get; set; }

    public Person? AuthorPerson { get; set; }

    /// <summary>Authenticated tenant person who created the record.</summary>
    public Guid? CreatedByPersonId { get; set; }

    public Person? CreatedByPerson { get; set; }

    public string DocumentType { get; set; } = "BusinessProcess";

    public string Title { get; set; } = null!;

    public string? Code { get; set; }

    public string Version { get; set; } = "1.0";

    public string? Description { get; set; }

    /// <summary>
    /// Consolidated full text extracted from the process manual,
    /// enabling fast SQL search and RAG indexing.
    /// </summary>
    public string? FullText { get; set; }

    /// <summary>
    /// Tenant container name in Blob Storage (e.g. {tenantId}).
    /// </summary>
    public string StorageContainer { get; set; } = string.Empty;

    /// <summary>
    /// Relative blob path to the structured JSON representation.
    /// </summary>
    public string StorageBlobPath { get; set; } = string.Empty;

    public string Status { get; set; } = "Draft"; // Draft, Analyzed, Approved, Published

    /// <summary>Container-prefixed blob path (same shape as <see cref="StorageBlobPath"/>) of the
    /// "enriched" PDF generated at save time — index + extracted text + correctly-matched images, inline.
    /// When present, this is the file handed to Studio for course generation instead of the original
    /// source PDF (see ProcessDocumentFunction.SaveProcessAsCapability).</summary>
    public string? EnrichedPdfStoragePath { get; set; }

    /// <summary>Display file name for <see cref="EnrichedPdfStoragePath"/>.</summary>
    public string? EnrichedPdfFileName { get; set; }

    public int TotalStepsCount { get; set; }

    public int UniqueSkillsCount { get; set; }

    /// <summary>When true, this process applies to every Department/Role in the
    /// tenant and <see cref="ScopedDepartments"/>/<see cref="ScopedJobRoles"/>
    /// are ignored. Distinct from the single-value <see cref="DepartmentId"/>/
    /// <see cref="JobRoleId"/> above (those are unused by the current UI).</summary>
    public bool AppliesToAllDepartments { get; set; }

    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;

    public DateTime UpdatedDate { get; set; } = DateTime.UtcNow;

    public List<ProcessChapterRecord> Chapters { get; set; } = [];

    public List<ProcessStepRecord> Steps { get; set; } = [];

    /// <summary>Departments this process must be followed by (many-to-many; ignored when <see cref="AppliesToAllDepartments"/> is true).</summary>
    public List<ProcessDocumentDepartment> ScopedDepartments { get; set; } = [];

    /// <summary>Job Roles this process must be followed by (many-to-many; ignored when <see cref="AppliesToAllDepartments"/> is true).</summary>
    public List<ProcessDocumentJobRole> ScopedJobRoles { get; set; } = [];

    /// <summary>Skill gaps from the Step 4 whole-process Learning Recommendation that HR
    /// confirmed as actual training requirements for this process.</summary>
    public List<ProcessSkillRequirement> SkillRequirements { get; set; } = [];

    /// <summary>Set once this whole process has been saved to the Capability Catalog
    /// (see ProcessDocumentFunction.SaveProcessAsCapability) as a "department-processes"
    /// Skill — lets re-saving update the same catalog entry instead of duplicating it.</summary>
    public Guid? CapabilitySkillId { get; set; }

    /// <summary>Set once "Generar curso en Studio" has created a Structured Learning course
    /// directly from this process's chapters/steps — lets re-generation add/update sections on
    /// this same course instead of creating a duplicate course every time (2026-11-14).</summary>
    public Guid? StudioDocumentId { get; set; }

    /// <summary>Snapshot of <see cref="Version"/> at the moment the Studio course was last
    /// generated/updated (initial generation or "Actualizar estos engrams") — lets the Enterprise
    /// UI show "course built from v1.0, process is now v2.0" even when nothing is currently
    /// flagged stale (2026-11-17).</summary>
    public string? StudioCourseGeneratedFromVersion { get; set; }

    /// <summary>Cached JSON of the last <c>EngramGapRestructureResponse</c> built by
    /// StructuredLearningEngramGapRestructureAgent for this process (2026-12-04) — building this
    /// proposal reads every current Engram's full text through an LLM call, so re-running it on
    /// every page load/reload would burn tokens for nothing. The gap-restructure review page loads
    /// this cache first and only calls the agent again when the reviewer explicitly asks to
    /// regenerate (e.g. the Gap Analysis itself changed).</summary>
    public string? GapRestructureProposalJson { get; set; }

    /// <summary>The Gap Analysis action item id the cached proposal above was built from — if the
    /// reviewer opens this page for a DIFFERENT Gap Analysis item, the cache is stale/irrelevant
    /// and must not be served.</summary>
    public Guid? GapRestructureProposalGapAnalysisActionItemId { get; set; }

    /// <summary>When the cached proposal above was generated — shown to the reviewer so they know
    /// how fresh it is before deciding whether to regenerate.</summary>
    public DateTime? GapRestructureProposalGeneratedAtUtc { get; set; }

    /// <summary>The Gap Analysis action item id whose proposal was last successfully applied via
    /// <c>ApplyGapRestructureAsync</c> (2026-12-04) — lets the review page detect "this exact
    /// restructure was already applied" on load/reload and show a confirmation banner instead of
    /// the "Aplicar cambios aprobados" button again, preventing a reviewer from re-applying (and
    /// duplicating) an already-applied proposal.</summary>
    public Guid? GapRestructureAppliedGapAnalysisActionItemId { get; set; }

    /// <summary>When the restructure above was applied — shown to the reviewer in the
    /// "already applied" banner.</summary>
    public DateTime? GapRestructureAppliedAtUtc { get; set; }
}
