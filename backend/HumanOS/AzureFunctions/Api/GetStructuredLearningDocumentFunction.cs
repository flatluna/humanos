using System.Net;
using System.Text.Json;
using HumanOS.Contracts.Family;
using HumanOS.Data;
using HumanOS.Models.Capabilities.Studio;
using HumanOS.Services.Family;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace HumanOS.AzureFunctions.Api;

public sealed class StructuredLearningStepDetailDto
{
    public Guid StructuredLearningSectionStepId { get; set; }

    public string StepType { get; set; } = string.Empty;

    public string Content { get; set; } = string.Empty;

    public string? StepDataJson { get; set; }

    public string? PromptVersion { get; set; }

    public string? ProcessVersion { get; set; }

    public string? ModelName { get; set; }

    public string? PromptHash { get; set; }

    public string? ConfigSnapshotJson { get; set; }

    public bool IsHumanApproved { get; set; }

    public DateTime? HumanApprovedAtUtc { get; set; }

    public string? TimelineJson { get; set; }

    public string? VideoWizardStateJson { get; set; }

    public List<string>? WebSearchCitations { get; set; }
}

public sealed class StructuredLearningSectionDetailDto
{
    public Guid StructuredLearningDocumentSectionId { get; set; }

    public int SortOrder { get; set; }

    public string ChapterTitle { get; set; } = string.Empty;

    public string SubchapterTitle { get; set; } = string.Empty;

    /// <summary>The section's actual extracted/generated source text — shown
    /// read-only in the studio so a designer can verify sparse-content
    /// expansion actually produced real content (2026-08-17).</summary>
    public string Text { get; set; } = string.Empty;

    public int TotalCharacters { get; set; }

    public int TotalTokens { get; set; }

    /// <summary>Source-video clip range (seconds) this Engram covers —
    /// null for documents not created from a video (2026-11-07).</summary>
    public double? VideoStartSeconds { get; set; }

    public double? VideoEndSeconds { get; set; }

    /// <summary>When true, pedagogy generation only produces this Engram's
    /// Teaching/Learn step (2026-11-07) — see matching doc comment on
    /// StructuredLearningDocumentSection.</summary>
    public bool IsInformationalOnly { get; set; }

    public string PromptVersion { get; set; } = string.Empty;

    public string ProcessVersion { get; set; } = string.Empty;

    public string? ModelName { get; set; }

    public string? PromptHash { get; set; }

    public string? ConfigSnapshotJson { get; set; }

    public string PedagogyStatus { get; set; } = string.Empty;

    public string? PedagogyErrorMessage { get; set; }

    /// <summary>Knowledge Graph (2026-08-15) — the entity name the model chose as this
    /// section's conceptual hub/root, used by the frontend to render the tree from a
    /// single logical root instead of guessing via degree count.</summary>
    public string? KnowledgeGraphRootEntityName { get; set; }

    public List<string>? WebSearchSources { get; set; }

    public bool HasApiData { get; set; }

    /// <summary>Estimated minutes for a learner to complete this Engram,
    /// built from the actual steps present (Before you start/Learn/Deep
    /// dive/In your role/Recall/Assessment) rather than raw token counts —
    /// each step type has its own realistic fixed duration, with Deep Dive
    /// scaled by its real card count (2026-09-27).</summary>
    public int EstimatedMinutesToComplete { get; set; }

    /// <summary>How many times this Engram's pedagogy content has been
    /// (re)generated — 0 means never generated yet. Shown in Studio next to
    /// <see cref="PedagogyGeneratedAt"/> so a designer can tell an Engram
    /// apart from an older draft (2026-11-04).</summary>
    public int PedagogyVersion { get; set; }

    /// <summary>UTC timestamp of this Engram's most recent successful
    /// pedagogy (re)generation (2026-11-04).</summary>
    public DateTime? PedagogyGeneratedAt { get; set; }

    /// <summary>The EngramsIQ Evolution business process's own Version label (e.g. "2.0")
    /// active when this Engram's content was last generated/regenerated — null for Engrams
    /// not sourced from a process document. See
    /// StructuredLearningDocumentSection.SourceProcessVersionApplied's own doc comment
    /// (2026-11-18).</summary>
    public string? SourceProcessVersionApplied { get; set; }

    /// <summary>True when this Engram's <see cref="SourceProcessVersionApplied"/> is newer
    /// than at least one sibling Engram's in the same course — i.e. this is the Engram that
    /// was actually touched by the latest process update while its siblings are still on an
    /// older version label, so Studio/the employee app can show a "NEW" badge on it
    /// specifically instead of on every Engram in the course (2026-11-18).</summary>
    public bool IsNewSinceLastProcessVersion { get; set; }

    /// <summary>This Engram's source text as of the PREVIOUS process update, and the version
    /// label it was generated under — only present when this Engram has been updated by a real
    /// process change at least once; only the last two snapshots are ever kept (2026-11-18).</summary>
    public string? PreviousText { get; set; }

    public string? PreviousProcessVersionApplied { get; set; }

    public List<StructuredLearningStepDetailDto> Steps { get; set; } = [];

    /// <summary>Real images extracted from the section's source material
    /// (e.g. synchronized video frames, Purpose=SourceDocument) — shown
    /// separately from AI-generated step illustrations so a designer can
    /// see the actual source alongside the generated content (2026-11-05).</summary>
    public List<StructuredLearningSourceIllustrationDto> SourceIllustrations { get; set; } = [];
}

public sealed class StructuredLearningSourceIllustrationDto
{
    public Guid StructuredLearningIllustrationId { get; set; }

    public string? Caption { get; set; }

    public double? VideoTimestampSeconds { get; set; }

    public bool IsExplainedByAi { get; set; }

    /// <summary>This attached image's OWN standalone explanation text (2026-11-12, revised) —
    /// never appended to the Teaching step's narration. Null until explained.</summary>
    public string? AiExplanationText { get; set; }

    /// <summary>Whether this image has its own standalone synthesized audio clip available
    /// at GET /studio/structured-learning/source-frames/{id}/explanation-audio.</summary>
    public bool HasExplanationAudio { get; set; }

    /// <summary>Source URLs used to enrich the explanation with live web research findings
    /// beyond what's literally visible in the image (2026-11-12). Empty if none.</summary>
    public List<string> AiExplanationCitations { get; set; } = [];
}

public sealed class StructuredLearningDocumentDetailResponse
{
    public Guid StructuredLearningDocumentId { get; set; }

    public string DocumentName { get; set; } = string.Empty;

    /// <summary>Original file name of the source PDF this course was generated
    /// from, if one was attached/uploaded — null otherwise (e.g. "Texto/idea"
    /// entry point, or a course created before this field existed). The UI
    /// uses this to decide whether to show a PDF viewer link or an "attach
    /// original PDF" upload control.</summary>
    public string? SourceDocumentFileName { get; set; }

    public DateTime CreatedDate { get; set; }

    /// <summary>UTC timestamp of the last content change after creation (e.g. a
    /// Gap-driven Engram restructure apply) — null if never restructured. Used
    /// by the course page to show an "Actualizado - {fecha}" badge.</summary>
    public DateTime? ContentUpdatedAtUtc { get; set; }

    /// <summary>External code linking this document back to its origin
    /// (e.g. "USA-PUBLIC-FIRST_GRADE-MATH-ELEM1-MATH-01") — lets the UI
    /// show how/where a course with no SubjectId/CapabilityDomainId (e.g.
    /// courses handed off from the Family app's academic recommender) was
    /// actually created. Null for documents not created from such a flow.</summary>
    public string? SourceCapabilityCode { get; set; }

    /// <summary>Content depth/seniority ("L100"/"L200"/"L300") the
    /// designer selected at Step 1 — orthogonal to PedagogicalAudience.</summary>
    public string? CourseLevel { get; set; }

    public bool IsGlobal { get; set; }

    public bool IsPublished { get; set; }

    public Guid? SubjectId { get; set; }

    public Guid? CapabilityDomainId { get; set; }

    public Guid? TopicId { get; set; }

    public string? Category { get; set; }

    public string? TargetSkill { get; set; }

    public string? ExecutiveSummary { get; set; }

    /// <summary>Azure AI Video Indexer id of the source video this course
    /// was generated from (via Engrams) — null for documents authored from
    /// a PDF/process document. Lets the employee app tell apart a
    /// video-origin course and show its <see cref="ExecutiveSummary"/>
    /// (the video's summary) prominently.</summary>
    public string? SourceVideoId { get; set; }

    public string? LanguageCode { get; set; }

    /// <summary>"SoftSkill" or "TechnicalSkill".</summary>
    public string? SkillType { get; set; }

    public string? AuthorName { get; set; }

    public string? AuthorCourseName { get; set; }

    public DateTime? PresentedDate { get; set; }

    public string? PresentedEntityType { get; set; }

    public string? PresentedEntityName { get; set; }

    /// <summary>Language the course TEXT/pedagogy was/should be generated
    /// in, chosen explicitly at creation time — distinct from
    /// <see cref="LanguageCode"/> above (which only reflects the language
    /// actually used by the LAST pedagogy run, derived from
    /// ConfigSnapshotJson, and is null until a run has completed).</summary>
    public string? CourseLanguageCode { get; set; }

    public Guid? CoverIllustrationId { get; set; }

    public string? PedagogicalAudience { get; set; }

    public string? PromptVersion { get; set; }

    public string? ProcessVersion { get; set; }

    public string? ModelName { get; set; }

    public string? PromptHash { get; set; }

    public string? ConfigSnapshotJson { get; set; }

    public int? MaxDeepDiveCardsPerNode { get; set; }

    public bool UseScenedLecture { get; set; }

    /// <summary>See StructuredLearningDocument.BrandLogoStoragePath's own doc comment (2026-11-12).</summary>
    public string? BrandLogoStoragePath { get; set; }

    /// <summary>See StructuredLearningDocument.ImageStyleDescription's own doc comment (2026-11-12).</summary>
    public string? ImageStyleDescription { get; set; }

    public bool IncludeProductionStep { get; set; }

    public bool IncludeRecallStep { get; set; }

    public int? RecallItemsRequired { get; set; }

    public bool IncludeAssessmentStep { get; set; }

    public string AssessmentQuestionType { get; set; } = string.Empty;

    public int? AssessmentQuestionsPerRound { get; set; }

    /// <summary>Document Type Detection Engine (2026-08-17) — the engine's
    /// recommendation, e.g. "Law"/"Procedure"/"Unknown".</summary>
    public string? DetectedDocumentType { get; set; }

    public double? DetectedDocumentTypeConfidence { get; set; }

    /// <summary>The designer's final choice after reviewing the
    /// recommendation — null until confirmed via
    /// ConfirmStructuredLearningDocumentType.</summary>
    public string? ConfirmedDocumentType { get; set; }

    public bool DocumentTypeConfirmedByUser { get; set; }

    public bool ShowKnowledgeGraphToLearners { get; set; }

    public bool ShowQaProfessorStep { get; set; }

    public bool ShowDeepDiveAgentChat { get; set; }

    public bool EnableQaProfessorVoice { get; set; }

    public bool EnableDeepDiveAgentVoice { get; set; }

    public bool IncludeWorkplaceApplicationStep { get; set; }

    public bool IncludeHypothesisStep { get; set; }

    public string RecallGenerationMode { get; set; } = string.Empty;

    public string AssessmentGenerationMode { get; set; } = string.Empty;

    /// <summary>Original Family recommendation (country/education system/
    /// grade/subject/age-range) this document was created from — looked up
    /// via <see cref="SourceCapabilityCode"/>. Null when the document wasn't
    /// handed off from Family, or no matching recommendation is found.</summary>
    public FamilyCapabilityOriginResponse? FamilyOrigin { get; set; }

    public List<StructuredLearningSectionDetailDto> Sections { get; set; } = [];

    /// <summary>Per-chapter/module logo + image-style overrides (2026-11-12) —
    /// see StructuredLearningChapterDesign's own doc comment. One entry per
    /// chapter title that has at least one override set; a chapter absent
    /// from this list simply inherits the document-level
    /// BrandLogoStoragePath/ImageStyleDescription above.</summary>
    public List<StructuredLearningChapterDesignDto> ChapterDesigns { get; set; } = [];

    /// <summary>Set only when this course was generated FROM an EngramsIQ Evolution business
    /// process document (<c>ProcessDocumentRecord.StudioDocumentId</c> points back here) — lets
    /// Studio/the employee app show "Proceso: {title} · Departamento: {dept} · v{version}"
    /// prominently so it's obvious this is a process-based course and which department owns it
    /// (2026-11-18).</summary>
    public ProcessCourseOriginDto? ProcessOrigin { get; set; }
}

/// <summary>See <see cref="StructuredLearningDocumentDetailResponse.ProcessOrigin"/>'s own doc
/// comment.</summary>
public sealed class ProcessCourseOriginDto
{
    public Guid ProcessDocumentId { get; set; }

    public string ProcessTitle { get; set; } = string.Empty;

    /// <summary>The process document's current Version label (e.g. "2.0") — the "ground truth"
    /// every Engram's own <see cref="StructuredLearningSectionDetailDto.SourceProcessVersionApplied"/>
    /// is compared against.</summary>
    public string? CurrentVersion { get; set; }

    public Guid? DepartmentId { get; set; }

    public string? DepartmentName { get; set; }
}

/// <summary>See StructuredLearningChapterDesign's own doc comment (2026-11-12).</summary>
public sealed class StructuredLearningChapterDesignDto
{
    public string ChapterTitle { get; set; } = string.Empty;

    public string? BrandLogoStoragePath { get; set; }

    public string? ImageStyleDescription { get; set; }
}

/// <summary>Full detail of a Structured Learning Document — its pedagogical
/// config plus every section and whatever Step 3 content has been
/// generated for it so far (empty Steps list for sections still
/// NotStarted/Generating/Failed).</summary>
public sealed class GetStructuredLearningDocumentFunction
{
    private readonly HumanOsDbContext _dbContext;
    private readonly FamilyCapabilityService _familyCapabilityService;

    public GetStructuredLearningDocumentFunction(HumanOsDbContext dbContext, FamilyCapabilityService familyCapabilityService)
    {
        _dbContext = dbContext;
        _familyCapabilityService = familyCapabilityService;
    }

    [Function("GetStructuredLearningDocument")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "studio/structured-learning/{documentId:guid}")]
        HttpRequestData request,
        Guid documentId,
        CancellationToken cancellationToken)
    {
        var document = await _dbContext.StructuredLearningDocuments
            .Include(d => d.Sections).ThenInclude(s => s.Steps)
            .FirstOrDefaultAsync(d => d.StructuredLearningDocumentId == documentId, cancellationToken);

        if (document is null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.NotFound, "DocumentNotFound", $"No document found with id '{documentId}'.", cancellationToken);
        }

        // Gap-restructure "Removed" Engrams are soft-deleted (evidence/history kept for
        // compliance) — exclude them from every downstream usage in this function (course
        // view/edit, cover illustration, section versions, etc.) in one place instead of chasing
        // every individual consumer below (2026-12-03).
        document.Sections = document.Sections.Where(s => !s.IsRemovedAfterProcessUpdate).ToList();

        var sectionIds = document.Sections.Select(s => s.StructuredLearningDocumentSectionId).ToList();
        var sourceIllustrationsBySectionId = (await _dbContext.StructuredLearningIllustrations
            .Where(i => sectionIds.Contains(i.StructuredLearningDocumentSectionId) && i.Purpose == StructuredLearningIllustrationPurpose.SourceDocument && !i.IsExcludedFromGeneration)
            .OrderBy(i => i.CreatedDate)
            .Select(i => new { i.StructuredLearningDocumentSectionId, i.StructuredLearningIllustrationId, i.Caption, i.VideoTimestampSeconds, i.IsExplainedByAi, i.AiExplanationText, i.AiExplanationAudioStoragePath, i.AiExplanationCitationsJson })
            .ToListAsync(cancellationToken))
            .GroupBy(i => i.StructuredLearningDocumentSectionId)
            .ToDictionary(
                g => g.Key,
                g => g.Select(i => new StructuredLearningSourceIllustrationDto
                {
                    StructuredLearningIllustrationId = i.StructuredLearningIllustrationId,
                    Caption = i.Caption,
                    VideoTimestampSeconds = i.VideoTimestampSeconds,
                    IsExplainedByAi = i.IsExplainedByAi,
                    AiExplanationText = i.AiExplanationText,
                    HasExplanationAudio = !string.IsNullOrWhiteSpace(i.AiExplanationAudioStoragePath),
                    AiExplanationCitations = string.IsNullOrWhiteSpace(i.AiExplanationCitationsJson)
                        ? []
                        : (System.Text.Json.JsonSerializer.Deserialize<List<string>>(i.AiExplanationCitationsJson) ?? []),
                }).ToList());

        var firstSectionId = document.Sections.OrderBy(s => s.SortOrder).Select(s => s.StructuredLearningDocumentSectionId).FirstOrDefault();
        var coverIllustrationId = firstSectionId == default
            ? null
            : await _dbContext.StructuredLearningIllustrations
                .Where(i => i.StructuredLearningDocumentSectionId == firstSectionId)
                .OrderBy(i => i.CreatedDate)
                .Select(i => (Guid?)i.StructuredLearningIllustrationId)
                .FirstOrDefaultAsync(cancellationToken);

        var sectionVersions = document.Sections
            .Select(s => s.SourceProcessVersionApplied)
            .Where(v => !string.IsNullOrWhiteSpace(v))
            .Distinct()
            .ToList();
        var latestProcessSectionVersion = sectionVersions.Count > 0
            ? sectionVersions.OrderByDescending(v => v, ProcessVersionComparer.Instance).First()
            : null;
        // Only worth flagging "NEW" when the sections actually disagree on version — a course
        // whose every Engram shares the same version (fresh full generation, or everything synced
        // after a "Regenerate all stale") has nothing to contrast against.
        var hasMixedVersions = sectionVersions.Count > 1;

        // The formal process-document Version label doesn't always change between a full course
        // generation and a later selective (Fase 1) update to a handful of Engrams — the business
        // process can stay "v2.0" while only a few steps get regenerated under it. PedagogyVersion
        // (the per-section generation counter) still tells them apart: sections touched by a
        // selective update end up with a higher count than their never-touched siblings. Only
        // worth flagging when the counts actually disagree for the same reason as above.
        var minPedagogyVersion = document.Sections.Count > 0
            ? document.Sections.Min(s => s.PedagogyVersion)
            : 0;
        var hasMixedPedagogyVersions = document.Sections
            .Select(s => s.PedagogyVersion)
            .Distinct()
            .Count() > 1;

        var response = new StructuredLearningDocumentDetailResponse
        {
            StructuredLearningDocumentId = document.StructuredLearningDocumentId,
            DocumentName = document.DocumentName,
            SourceDocumentFileName = document.SourceDocumentFileName,
            CreatedDate = document.CreatedDate,
            ContentUpdatedAtUtc = document.ContentUpdatedAtUtc,
            SourceCapabilityCode = document.SourceCapabilityCode,
            CourseLevel = document.CourseLevel,
            IsGlobal = document.IsGlobal,
            IsPublished = document.IsPublished,
            SubjectId = document.SubjectId,
            CapabilityDomainId = document.CapabilityDomainId,
            TopicId = document.TopicId,
            Category = document.Category,
            TargetSkill = document.TargetSkill,
            ExecutiveSummary = document.ExecutiveSummary,
            SourceVideoId = document.SourceVideoId,
            LanguageCode = ResolveLanguageCode(document.ConfigSnapshotJson),
            SkillType = document.SkillType,
            AuthorName = document.AuthorName,
            AuthorCourseName = document.AuthorCourseName,
            PresentedDate = document.PresentedDate,
            PresentedEntityType = document.PresentedEntityType,
            PresentedEntityName = document.PresentedEntityName,
            CourseLanguageCode = document.CourseLanguageCode,
            CoverIllustrationId = coverIllustrationId,
            PedagogicalAudience = document.PedagogicalAudience,
            PromptVersion = document.PromptVersion,
            ProcessVersion = document.ProcessVersion,
            ModelName = document.ModelName,
            PromptHash = document.PromptHash,
            ConfigSnapshotJson = document.ConfigSnapshotJson,
            MaxDeepDiveCardsPerNode = document.MaxDeepDiveCardsPerNode,
            UseScenedLecture = document.UseScenedLecture,
            BrandLogoStoragePath = document.BrandLogoStoragePath,
            ImageStyleDescription = document.ImageStyleDescription,
            IncludeProductionStep = document.IncludeProductionStep,
            IncludeRecallStep = document.IncludeRecallStep,
            RecallItemsRequired = document.RecallItemsRequired,
            IncludeAssessmentStep = document.IncludeAssessmentStep,
            AssessmentQuestionType = document.AssessmentQuestionType.ToString(),
            AssessmentQuestionsPerRound = document.AssessmentQuestionsPerRound,
            DetectedDocumentType = document.DetectedDocumentType,
            DetectedDocumentTypeConfidence = document.DetectedDocumentTypeConfidence,
            ConfirmedDocumentType = document.ConfirmedDocumentType,
            DocumentTypeConfirmedByUser = document.DocumentTypeConfirmedByUser,
            ShowKnowledgeGraphToLearners = document.ShowKnowledgeGraphToLearners,
            ShowQaProfessorStep = document.ShowQaProfessorStep,
            ShowDeepDiveAgentChat = document.ShowDeepDiveAgentChat,
            EnableQaProfessorVoice = document.EnableQaProfessorVoice,
            EnableDeepDiveAgentVoice = document.EnableDeepDiveAgentVoice,
            IncludeWorkplaceApplicationStep = document.IncludeWorkplaceApplicationStep,
            IncludeHypothesisStep = document.IncludeHypothesisStep,
            RecallGenerationMode = document.RecallGenerationMode.ToString(),
            AssessmentGenerationMode = document.AssessmentGenerationMode.ToString(),
            FamilyOrigin = await _familyCapabilityService.GetRecommendationOriginByCodeAsync(document.SourceCapabilityCode, cancellationToken),
            Sections = document.Sections
                .OrderBy(s => s.SortOrder)
                .Select(s => new StructuredLearningSectionDetailDto
                {
                    StructuredLearningDocumentSectionId = s.StructuredLearningDocumentSectionId,
                    SortOrder = s.SortOrder,
                    ChapterTitle = s.ChapterTitle,
                    SubchapterTitle = s.SubchapterTitle,
                    Text = s.Text,
                    TotalCharacters = s.TotalCharacters,
                    TotalTokens = s.TotalTokens,
                    PromptVersion = s.PromptVersion ?? string.Empty,
                    ProcessVersion = s.ProcessVersion ?? string.Empty,
                    ModelName = s.ModelName,
                    PromptHash = s.PromptHash,
                    ConfigSnapshotJson = s.ConfigSnapshotJson,
                    PedagogyStatus = s.PedagogyStatus.ToString(),
                    PedagogyErrorMessage = s.PedagogyErrorMessage,
                    PedagogyVersion = s.PedagogyVersion,
                    PedagogyGeneratedAt = s.PedagogyGeneratedAt,
                    SourceProcessVersionApplied = s.SourceProcessVersionApplied,
                    IsNewSinceLastProcessVersion = (hasMixedVersions
                            && !string.IsNullOrWhiteSpace(s.SourceProcessVersionApplied)
                            && string.Equals(s.SourceProcessVersionApplied, latestProcessSectionVersion, StringComparison.Ordinal))
                        || (hasMixedPedagogyVersions && s.PedagogyVersion > minPedagogyVersion),
                    PreviousText = s.PreviousText,
                    PreviousProcessVersionApplied = s.PreviousProcessVersionApplied,
                    KnowledgeGraphRootEntityName = s.KnowledgeGraphRootEntityName,
                    VideoStartSeconds = s.VideoStartSeconds,
                    VideoEndSeconds = s.VideoEndSeconds,
                    IsInformationalOnly = s.IsInformationalOnly,
                    WebSearchSources = ExtractSourcesFromConfigSnapshot(s.ConfigSnapshotJson),
                    HasApiData = CheckHasApiData(s.ConfigSnapshotJson),
                    EstimatedMinutesToComplete = EstimateMinutesToComplete(s.Steps, document.RecallItemsRequired, document.AssessmentQuestionsPerRound),
                    SourceIllustrations = sourceIllustrationsBySectionId.TryGetValue(s.StructuredLearningDocumentSectionId, out var sourceIllustrations)
                        ? sourceIllustrations
                        : [],
                    Steps = s.Steps
                        .OrderBy(st => st.SortOrder)
                        .Select(st => new StructuredLearningStepDetailDto
                        {
                            StructuredLearningSectionStepId = st.StructuredLearningSectionStepId,
                            StepType = st.StepType.ToString(),
                            Content = st.Content,
                            StepDataJson = st.StepDataJson,
                            PromptVersion = st.PromptVersion,
                            ProcessVersion = st.ProcessVersion,
                            ModelName = st.ModelName,
                            PromptHash = st.PromptHash,
                            ConfigSnapshotJson = st.ConfigSnapshotJson,
                            IsHumanApproved = st.IsHumanApproved,
                            HumanApprovedAtUtc = st.HumanApprovedAtUtc,
                            TimelineJson = st.TimelineJson,
                            VideoWizardStateJson = st.VideoWizardStateJson,
                            WebSearchCitations = ExtractCitationsFromStepData(st.StepDataJson)
                        })
                        .ToList()
                })
                .ToList()
        };

        response.ChapterDesigns = await _dbContext.StructuredLearningChapterDesigns
            .AsNoTracking()
            .Where(c => c.StructuredLearningDocumentId == documentId)
            .Select(c => new StructuredLearningChapterDesignDto
            {
                ChapterTitle = c.ChapterTitle,
                BrandLogoStoragePath = c.BrandLogoStoragePath,
                ImageStyleDescription = c.ImageStyleDescription,
            })
            .ToListAsync(cancellationToken);

        var processRecord = await _dbContext.ProcessDocuments
            .AsNoTracking()
            .Where(p => p.StudioDocumentId == documentId)
            .Select(p => new { p.ProcessDocumentId, p.Title, p.Version, p.DepartmentId })
            .FirstOrDefaultAsync(cancellationToken);
        if (processRecord != null)
        {
            string? departmentName = processRecord.DepartmentId.HasValue
                ? await _dbContext.Departments
                    .AsNoTracking()
                    .Where(d => d.DepartmentId == processRecord.DepartmentId.Value)
                    .Select(d => d.Name)
                    .FirstOrDefaultAsync(cancellationToken)
                : null;
            response.ProcessOrigin = new ProcessCourseOriginDto
            {
                ProcessDocumentId = processRecord.ProcessDocumentId,
                ProcessTitle = processRecord.Title,
                CurrentVersion = processRecord.Version,
                DepartmentId = processRecord.DepartmentId,
                DepartmentName = departmentName,
            };
        }

        return await FunctionResponseFactory.SuccessResponseAsync(request, response, cancellationToken: cancellationToken);
    }

    /// <summary>Version-aware comparer for process document "Version" labels (e.g. "1.0",
    /// "2.0", "2.10") — compares numerically segment-by-segment when possible so "2.10" sorts
    /// after "2.2", falling back to a plain ordinal string comparison for anything that doesn't
    /// parse as a dotted numeric version (2026-11-18).</summary>
    private sealed class ProcessVersionComparer : IComparer<string?>
    {
        public static readonly ProcessVersionComparer Instance = new();

        public int Compare(string? x, string? y)
        {
            if (Version.TryParse(NormalizeForParse(x), out var vx) && Version.TryParse(NormalizeForParse(y), out var vy))
            {
                return vx.CompareTo(vy);
            }
            return string.CompareOrdinal(x, y);
        }

        private static string NormalizeForParse(string? value)
        {
            if (string.IsNullOrWhiteSpace(value)) return "0.0";
            var trimmed = value.Trim();
            // .NET's Version requires at least two numeric segments ("2" alone fails to parse).
            return trimmed.Contains('.') ? trimmed : $"{trimmed}.0";
        }
    }

    /// <summary>Estimates learner completion time (minutes) for one Engram
    /// from the ACTUAL steps present, using a fixed realistic duration per
    /// step type instead of a token/word count (2026-09-27 fix — a designer
    /// correctly pointed out token-derived estimates don't match how long a
    /// human actually spends per step). Deep Dive scales by its real
    /// illustrated-panel count (a single card can be a multi-panel sequence,
    /// see CountDeepDivePanels). Recall/Assessment scale by the document's
    /// CONFIGURED item counts (known before the learner starts) instead of
    /// trying to predict real per-learner mistakes — each question already
    /// bakes in an average read+answer+retry-on-error buffer, so more
    /// configured questions realistically means more time regardless of how
    /// many the learner actually gets wrong (2026-09-28 follow-up fix).</summary>
    private static int EstimateMinutesToComplete(
        ICollection<Models.Capabilities.Studio.StructuredLearningSectionStep> steps,
        int? recallItemsRequired,
        int? assessmentQuestionsPerRound)
    {
        const int minutesPerRecallItem = 1; // read the prompt + answer + occasional retry
        const int minutesPerAssessmentQuestion = 2; // read + answer + review feedback on a miss

        var totalMinutes = 0;
        foreach (var step in steps)
        {
            totalMinutes += step.StepType switch
            {
                Models.Capabilities.Studio.StructuredLearningStepType.Hypothesis => 2, // "Before you start"
                Models.Capabilities.Studio.StructuredLearningStepType.Teaching => 6, // "Learn" — reading + narrated audio
                Models.Capabilities.Studio.StructuredLearningStepType.DeepDive => 2 * CountDeepDivePanels(step.StepDataJson),
                Models.Capabilities.Studio.StructuredLearningStepType.Production => 4, // "In your role"
                Models.Capabilities.Studio.StructuredLearningStepType.Recall => Math.Max(3, minutesPerRecallItem * (recallItemsRequired ?? 3)),
                Models.Capabilities.Studio.StructuredLearningStepType.Assessment => Math.Max(5, minutesPerAssessmentQuestion * (assessmentQuestionsPerRound ?? 3)),
                _ => 0,
            };
        }

        return Math.Max(totalMinutes, 3);
    }

    /// <summary>DeepDive's StepDataJson is persisted as a bare JSON array of
    /// ExampleCards (see StructuredLearningPedagogyService.BuildStepDataJson).
    /// A single card can itself be a multi-panel illustrated sequence (its
    /// own IllustrationIds/IllustrationPrompts array, e.g. a 4-step visual
    /// derivation) — counting only the number of CARDS badly undercounts
    /// that content, so this sums each card's panel count instead
    /// (2026-09-28 fix), defaulting to 1 panel per card when neither array
    /// is present.</summary>
    private static int CountDeepDivePanels(string? stepDataJson)
    {
        if (string.IsNullOrWhiteSpace(stepDataJson))
        {
            return 1;
        }

        try
        {
            using var json = JsonDocument.Parse(stepDataJson);
            if (json.RootElement.ValueKind != JsonValueKind.Array)
            {
                return 1;
            }

            var totalPanels = 0;
            foreach (var card in json.RootElement.EnumerateArray())
            {
                var panelCount = 1;
                if (card.TryGetProperty("IllustrationIds", out var ids) && ids.ValueKind == JsonValueKind.Array && ids.GetArrayLength() > 0)
                {
                    panelCount = ids.GetArrayLength();
                }
                else if (card.TryGetProperty("IllustrationPrompts", out var prompts) && prompts.ValueKind == JsonValueKind.Array && prompts.GetArrayLength() > 0)
                {
                    panelCount = prompts.GetArrayLength();
                }

                totalPanels += panelCount;
            }

            return Math.Max(1, totalPanels);
        }
        catch (JsonException)
        {
            return 1;
        }
    }

    private static string? ResolveLanguageCode(string? configSnapshotJson)
    {        if (string.IsNullOrWhiteSpace(configSnapshotJson))
        {
            return null;
        }

        try
        {
            using var json = JsonDocument.Parse(configSnapshotJson);
            if (json.RootElement.TryGetProperty("LanguageCode", out var language) ||
                json.RootElement.TryGetProperty("languageCode", out language))
            {
                return language.GetString();
            }
        }
        catch (JsonException)
        {
            // Ignore malformed historical snapshots; the field is optional.
        }

        return null;
    }

    private static List<string>? ExtractCitationsFromStepData(string? stepDataJson)
    {
        if (string.IsNullOrWhiteSpace(stepDataJson)) return null;
        try
        {
            using var doc = JsonDocument.Parse(stepDataJson);
            if (doc.RootElement.TryGetProperty("WebSearchCitations", out var prop) && prop.ValueKind == JsonValueKind.Array)
            {
                var list = new List<string>();
                foreach (var el in prop.EnumerateArray())
                {
                    var str = el.GetString();
                    if (!string.IsNullOrWhiteSpace(str)) list.Add(str);
                }
                return list.Count > 0 ? list : null;
            }
        }
        catch { }
        return null;
    }

    private static List<string>? ExtractSourcesFromConfigSnapshot(string? configSnapshotJson)
    {
        if (string.IsNullOrWhiteSpace(configSnapshotJson)) return null;
        try
        {
            using var doc = JsonDocument.Parse(configSnapshotJson);
            if ((doc.RootElement.TryGetProperty("WebSearchSources", out var prop) ||
                 doc.RootElement.TryGetProperty("webSearchSources", out prop)) && prop.ValueKind == JsonValueKind.Array)
            {
                var list = new List<string>();
                foreach (var el in prop.EnumerateArray())
                {
                    var str = el.GetString();
                    if (!string.IsNullOrWhiteSpace(str)) list.Add(str);
                }
                return list.Count > 0 ? list : null;
            }
        }
        catch { }
        return null;
    }

    private static bool CheckHasApiData(string? configSnapshotJson)
    {
        if (string.IsNullOrWhiteSpace(configSnapshotJson)) return false;
        try
        {
            using var doc = JsonDocument.Parse(configSnapshotJson);
            if ((doc.RootElement.TryGetProperty("HasApiData", out var prop) ||
                 doc.RootElement.TryGetProperty("hasApiData", out prop)) && prop.ValueKind == JsonValueKind.True)
            {
                return true;
            }
        }
        catch { }
        return false;
    }
}

/// <summary>Lets a designer remove a raw extracted video frame
/// (Purpose=SourceDocument) from a section before re-running "Restart
/// engrams" (2026-11-06) — trims the per-frame LLM narration/enhancement
/// pipeline down to only the frames worth keeping, speeding up the run.
/// Soft delete: sets IsExcludedFromGeneration instead of removing the row,
/// so the blob/metadata is preserved and the action is easy to reason
/// about if ever needed again.</summary>
public sealed class DeleteStructuredLearningSourceFrameFunction
{
    private readonly HumanOsDbContext _dbContext;
    private readonly HumanOS.Services.StructuredLearningEntityExtractionService _entityExtraction;
    private readonly HumanOS.Services.StructuredLearningConnectionExtractionService _connectionExtraction;
    private readonly HumanOS.Services.StructuredLearningKnowledgeFactGenerationService _knowledgeFactGeneration;
    private readonly ILogger<DeleteStructuredLearningSourceFrameFunction> _logger;

    public DeleteStructuredLearningSourceFrameFunction(
        HumanOsDbContext dbContext,
        HumanOS.Services.StructuredLearningEntityExtractionService entityExtraction,
        HumanOS.Services.StructuredLearningConnectionExtractionService connectionExtraction,
        HumanOS.Services.StructuredLearningKnowledgeFactGenerationService knowledgeFactGeneration,
        ILogger<DeleteStructuredLearningSourceFrameFunction> logger)
    {
        _dbContext = dbContext;
        _entityExtraction = entityExtraction;
        _connectionExtraction = connectionExtraction;
        _knowledgeFactGeneration = knowledgeFactGeneration;
        _logger = logger;
    }

    [Function("DeleteStructuredLearningSourceFrame")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "delete", Route = "studio/structured-learning/sections/{sectionId:guid}/source-frames/{illustrationId:guid}")]
        HttpRequestData request,
        Guid sectionId,
        Guid illustrationId,
        CancellationToken cancellationToken)
    {
        var illustration = await _dbContext.StructuredLearningIllustrations
            .FirstOrDefaultAsync(
                i => i.StructuredLearningIllustrationId == illustrationId
                    && i.StructuredLearningDocumentSectionId == sectionId
                    && i.Purpose == StructuredLearningIllustrationPurpose.SourceDocument,
                cancellationToken);

        if (illustration is null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.NotFound, "SourceFrameNotFound",
                $"No source frame found with id '{illustrationId}' in section '{sectionId}'.", cancellationToken);
        }

        var wasExplainedByAi = illustration.IsExplainedByAi;
        illustration.IsExcludedFromGeneration = true;
        await _dbContext.SaveChangesAsync(cancellationToken);

        // Knowledge Graph refresh (2026-11-28, fixes stale KG on delete) — a soft-deleted
        // image's entities/connections/facts used to linger in the graph until the designer
        // happened to explain/regenerate some OTHER image later, silently confusing anyone
        // looking at the graph right after deleting. If this image had been explained,
        // immediately re-extract from the section's own text plus every STILL-remaining
        // explained image's text (excluding this one), so the graph reflects reality right
        // away. Best-effort: never blocks or fails the delete itself.
        if (wasExplainedByAi && _entityExtraction.IsConfigured)
        {
            try
            {
                var remainingExplanationTexts = await _dbContext.StructuredLearningIllustrations
                    .Where(i => i.StructuredLearningDocumentSectionId == sectionId && i.IsExplainedByAi && !i.IsExcludedFromGeneration
                        && !string.IsNullOrWhiteSpace(i.AiExplanationText))
                    .Select(i => i.AiExplanationText!)
                    .ToListAsync(cancellationToken);
                var combinedAdditionalContext = string.Join("\n\n---\n\n", remainingExplanationTexts);

                await _entityExtraction.ExtractForSectionAsync(sectionId, cancellationToken, combinedAdditionalContext);
                if (_connectionExtraction.IsConfigured)
                {
                    await _connectionExtraction.ExtractForSectionAsync(sectionId, cancellationToken, combinedAdditionalContext);
                    if (_knowledgeFactGeneration.IsConfigured)
                    {
                        await _knowledgeFactGeneration.GenerateValidateAndPersistAsync(sectionId, cancellationToken);
                    }
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "Failed to refresh the Knowledge Graph after deleting explained image {IllustrationId} in section {SectionId}.", illustrationId, sectionId);
            }
        }

        return await FunctionResponseFactory.SuccessResponseAsync(request, new { }, HttpStatusCode.OK, cancellationToken);
    }
}
