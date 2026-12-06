using HumanOS.Agents.Studio;
using HumanOS.Common;
using HumanOS.Data;
using HumanOS.Models.Capabilities.Studio;
using HumanOS.Services.DocumentClassification;
using HumanOS.Storage;
using Microsoft.Data.SqlTypes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using SharpToken;
using System.Text.Json;
using System.Threading;

namespace HumanOS.Services;

/// <summary>
/// Step 2 of the new TOC-driven "Structured Learning Document" Studio
/// pipeline: takes a designer-APPROVED outline (from the SAME wizard flow
/// as the Graph/Traditional pipelines — Material type -&gt; Upload content
/// -&gt; Review -&gt; Learning path design) and turns it into fully-extracted
/// <see cref="StructuredLearningDocumentSection"/> rows — real verbatim
/// text, character/token counts, and a semantic embedding vector.
///
/// Deliberately NO LLM judgment call in this step (only an embedding call,
/// which is not generative) — never invents/paraphrases content. The
/// Entity/Connection ontology tables exist in the schema from Step 1 but
/// are intentionally left EMPTY here; they are populated by a future,
/// separate LLM-based step (Step "2.5"/ontology), not this one.
///
/// New, additive component — does not modify the existing Graph
/// (<see cref="PdfCapabilityGraphPipelineService"/>) or Traditional
/// (<see cref="TraditionalCoursePipelineService"/>) pipelines; only reuses
/// their already-proven building blocks (PdfContentExtractionService,
/// DocumentChapterSplitter, CapabilityEmbeddingService).
/// </summary>
/// <summary>Studio Step 1 config fields (2026-08-14) — domain/subject +
/// career-skill linking and initial pedagogy defaults, all settable up
/// front instead of only after Step 2 extraction completes. Every field
/// is optional; a null pedagogy field leaves the document's existing
/// default (see StructuredLearningDocument), so Step 3 can still override
/// any of them later via UpdateStructuredLearningPedagogyConfig.</summary>
public sealed class StructuredLearningCreationOptions
{
    public string? LanguageCode { get; set; }
    public Guid? SubjectId { get; set; }

    /// <summary>See StructuredLearningDocument.SourceCapabilityCode's own doc comment.</summary>
    public string? SourceCapabilityCode { get; set; }

    /// <summary>Azure AD Object ID of the person creating this document —
    /// see StructuredLearningDocument.CreatedByOid's own doc comment.</summary>
    public string? CreatedByOid { get; set; }

    public string? CreatedByEmail { get; set; }

    /// <summary>Catalog visibility (2026-08-19) — see
    /// StructuredLearningDocument.IsGlobal's own doc comment. Defaults to
    /// false (Personal/tenant-only) when omitted.</summary>
    public bool IsGlobal { get; set; }

    /// <summary>Knowledge Graph topic scoping (2026-08-16) — see
    /// StructuredLearningDocument.TopicId's own doc comment.</summary>
    public Guid? TopicId { get; set; }

    public Guid? CapabilityDomainId { get; set; }

    public string? Category { get; set; }

    public string? TargetSkill { get; set; }

    public string? PedagogicalAudience { get; set; }

    /// <summary>"L100"/"L200"/"L300" content depth — see
    /// StructuredLearningDocument.CourseLevel's own doc comment.</summary>
    public string? CourseLevel { get; set; }

    public int? MaxDeepDiveCardsPerNode { get; set; }

    /// <summary>Designer-controlled toggle (2026-10-30) — see
    /// StructuredLearningDocument.UseScenedLecture's own doc comment.</summary>
    public bool? UseScenedLecture { get; set; }

    public bool? IncludeProductionStep { get; set; }

    public bool? IncludeRecallStep { get; set; }

    public bool? IncludeHypothesisStep { get; set; }

    public int? RecallItemsRequired { get; set; }

    public bool? IncludeAssessmentStep { get; set; }

    public StructuredLearningAssessmentQuestionType? AssessmentQuestionType { get; set; }

    public int? AssessmentQuestionsPerRound { get; set; }

    /// <summary>Knowledge Graph opt-in (2026-08-14) — null keeps the
    /// document's default (true/true). See StructuredLearningDocument's
    /// own doc comments for the exact semantics.</summary>
    public bool? IncludeKnowledgeGraphEntities { get; set; }

    public bool? IncludeKnowledgeGraphConnections { get; set; }

    /// <summary>Whether the "Q&amp;A with the professor" trigger (voice or
    /// text) is offered to students. Null keeps the default (true).</summary>
    public bool? ShowQaProfessorStep { get; set; }

    /// <summary>Whether "Speak with your agent about this example" (Deep
    /// Dive's voice tutor) is offered to students. Null keeps the default
    /// (true).</summary>
    public bool? ShowDeepDiveAgentChat { get; set; }

    /// <summary>Designer cost lever: null keeps the default (true = voice
    /// offered alongside text). False hides the voice option, text-only.</summary>
    public bool? EnableQaProfessorVoice { get; set; }

    /// <summary>Same cost lever as <see cref="EnableQaProfessorVoice"/>,
    /// for Deep Dive's agent chat. Null keeps the default (true).</summary>
    public bool? EnableDeepDiveAgentVoice { get; set; }

    /// <summary>Whether the "In your role" workplace-application step is
    /// generated/shown at all. Null keeps the default (true).</summary>
    public bool? IncludeWorkplaceApplicationStep { get; set; }

    /// <summary>Static (fixed at creation, max 3/engram) vs. Dynamic
    /// (generated per attempt). Null keeps the default (Dynamic).</summary>
    public StructuredLearningGenerationMode? RecallGenerationMode { get; set; }

    /// <summary>Same Static/Dynamic choice as <see cref="RecallGenerationMode"/>,
    /// applied to Assessment. Null keeps the default (Dynamic).</summary>
    public StructuredLearningGenerationMode? AssessmentGenerationMode { get; set; }

    /// <summary>Document Type Detection Engine (2026-08-17, Paso 3a) — the
    /// designer's confirmed choice from the wizard's outline-preview step,
    /// as one of HumanOS.Services.DocumentClassification.DocumentType's
    /// names. Null means the designer never reviewed/confirmed one, in
    /// which case StructuredLearningExtractionService classifies the
    /// document itself and stores that as a recommendation only
    /// (DocumentTypeConfirmedByUser stays false).</summary>
    public string? ConfirmedDocumentType { get; set; }

    /// <summary>Opt-in "Generar contenido con IA" (2026-08-17) — when
    /// true, every approved section flagged HasSparseContent (a bare
    /// outline/index entry with no real developed content) gets its Text
    /// generated by SectionContentExpansionAgent BEFORE being persisted,
    /// instead of using the almost-empty original text. False/omitted
    /// (the default) never touches any section's text — this is never
    /// automatic, the designer must explicitly opt in.</summary>
    public bool ExpandSparseContent { get; set; }

    /// <summary>"Main" (default) or "Economy" — which configured Azure
    /// OpenAI deployment SectionContentExpansionAgent uses. Ignored when
    /// ExpandSparseContent is false.</summary>
    public string? ContentExpansionModel { get; set; }

    /// <summary>When true (and ExpandSparseContent is true), looks up live
    /// web-search findings (WebGroundingService) for each sparse node's
    /// topic BEFORE generating content, so the expansion can cite current/
    /// verifiable facts instead of relying only on the model's own training
    /// knowledge. Best-effort — silently skipped if WebGroundingService
    /// isn't configured or the search fails.</summary>
    public bool UseWebGroundingForExpansion { get; set; }

    /// <summary>Opt-in Perplexity AI web search across every engram/lesson.
    /// When true, grounds each engram in real-time Perplexity web results
    /// and records source citations in the engram metadata.</summary>
    public bool UsePerplexitySearch { get; set; }

    /// <summary>Free-text name of the professor/author creating this course
    /// (2026-11-30) — see StructuredLearningDocument.AuthorName's own doc
    /// comment. Distinct from CreatedByEmail/CreatedByOid (the signed-in
    /// account), since a Studio admin may upload content on a professor's
    /// behalf.</summary>
    public string? AuthorName { get; set; }

    /// <summary>See StructuredLearningDocument.ContentOwnershipDisclosureAccepted's
    /// own doc comment.</summary>
    public bool ContentOwnershipDisclosureAccepted { get; set; }
}

public sealed class StructuredLearningExtractionService
{
    private const int DefaultMaxPages = 100;
    private const int DefaultMaxImagesToDescribe = 60;
    private const int DefaultMaxImagesPerPage = 5;
    private const int DefaultMaxConcurrentKnowledgeGraphSections = 5;

    /// <summary>How many leading characters of a section's own Content are
    /// used as a search anchor to locate its page range — see
    /// <see cref="ResolvePageRange"/>.</summary>
    private const int PageAnchorLength = 60;

    private readonly IdeaToDocumentAgent _ideaToDocument;
    private readonly PdfImageDescriptionAgent _pdfImageDescription;
    private readonly PdfContentExtractionService _pdfContentExtraction;
    private readonly CapabilityEmbeddingService _embeddingService;
    private readonly DocumentContextAgent _documentContext;
    private readonly GraphIllustrationImageService _imageService;
    private readonly CapabilityGraphIllustrationStorageService _illustrationStorage;
    private readonly CapabilityMaterialStorageService _materialStorage;
    private readonly StructuredLearningEntityExtractionService _entityExtraction;
    private readonly StructuredLearningConnectionExtractionService _connectionExtraction;
    private readonly StructuredLearningKnowledgeFactGenerationService _knowledgeFactGeneration;
    private readonly StructuredLearningGenerationUsageService _usageService;
    private readonly DocumentClassificationEngine _documentClassification;
    private readonly SectionContentExpansionAgent _contentExpansion;
    private readonly WebGroundingService _webGrounding;
    private readonly WebGroundingSearchService _webGroundingService;
    private readonly IDbContextFactory<HumanOsDbContext> _dbContextFactory;
    private readonly IConfiguration _configuration;
    private readonly GptEncoding _tokenEncoding = GptEncoding.GetEncoding("cl100k_base");

    public StructuredLearningExtractionService(
        IdeaToDocumentAgent ideaToDocument,
        PdfImageDescriptionAgent pdfImageDescription,
        PdfContentExtractionService pdfContentExtraction,
        CapabilityEmbeddingService embeddingService,
        DocumentContextAgent documentContext,
        GraphIllustrationImageService imageService,
        StructuredLearningEntityExtractionService entityExtraction,
        StructuredLearningConnectionExtractionService connectionExtraction,
        StructuredLearningKnowledgeFactGenerationService knowledgeFactGeneration,
        StructuredLearningGenerationUsageService usageService,
        DocumentClassificationEngine documentClassification,
        SectionContentExpansionAgent contentExpansion,
        WebGroundingService webGrounding,
        WebGroundingSearchService webGroundingService,
        IDbContextFactory<HumanOsDbContext> dbContextFactory,
        IConfiguration configuration)
    {
        _ideaToDocument = ideaToDocument;
        _pdfImageDescription = pdfImageDescription;
        _pdfContentExtraction = pdfContentExtraction;
        _embeddingService = embeddingService;
        _documentContext = documentContext;
        _imageService = imageService;
        _illustrationStorage = new CapabilityGraphIllustrationStorageService(configuration);
        _materialStorage = new CapabilityMaterialStorageService(configuration);
        _entityExtraction = entityExtraction;
        _connectionExtraction = connectionExtraction;
        _knowledgeFactGeneration = knowledgeFactGeneration;
        _usageService = usageService;
        _documentClassification = documentClassification;
        _contentExpansion = contentExpansion;
        _webGrounding = webGrounding;
        _webGroundingService = webGroundingService;
        _dbContextFactory = dbContextFactory;
        _configuration = configuration;
    }

    /// <summary>The embedding call is the only hard requirement — the
    /// rest of this step is deterministic, no-LLM extraction.</summary>
    public bool IsConfigured => _embeddingService.IsConfigured;

    public int MaxSourcePdfPages
    {
        get
        {
            var raw = _configuration["MaxCapabilitySourcePdfPages"];
            return int.TryParse(raw, out var value) && value > 0 ? value : DefaultMaxPages;
        }
    }

    /// <summary>Configurable via 'MaxConcurrentKnowledgeGraphSections' app
    /// setting (2026-08-17) — how many sections run concurrently for each
    /// Knowledge Graph pass (entities/connections/facts). Each section
    /// already uses its own IDbContextFactory-created context internally,
    /// so concurrency here is safe; bounded (not unbounded) to avoid
    /// tripping Azure OpenAI's rate limit — same pattern as
    /// MaxConcurrentChapters/MaxConcurrentNodeBlueprintDesigns elsewhere.
    /// Defaults to 3.</summary>
    public int MaxConcurrentKnowledgeGraphSections
    {
        get
        {
            var raw = _configuration["MaxConcurrentKnowledgeGraphSections"];
            return int.TryParse(raw, out var value) && value > 0 ? value : DefaultMaxConcurrentKnowledgeGraphSections;
        }
    }

    public sealed class PdfTooLargeException(int pageCount, int maxPages) : Exception(
        $"The PDF has {pageCount} pages, which exceeds the configured maximum of {maxPages} pages.")
    {
        public int PageCount { get; } = pageCount;

        public int MaxPages { get; } = maxPages;
    }

    /// <summary>Entry point for an uploaded PDF source document.</summary>
    public async Task<StructuredLearningExtractionResult> RunFromPdfAsync(
        byte[] pdfBytes,
        string fileName,
        string documentName,
        Guid tenantId,
        Guid sessionId,
        List<CapabilityOutlineChapterDto> approvedOutline,
        Action<string> reportProgress,
        CancellationToken cancellationToken,
        StructuredLearningCreationOptions? creationOptions = null)
    {
        reportProgress("Extracting document text");

        var maxImagesToDescribe = _configuration.GetValue<int?>("MaxCapabilityPdfImagesToDescribe") ?? DefaultMaxImagesToDescribe;
        var maxImagesPerPage = _configuration.GetValue<int?>("MaxCapabilityPdfImagesPerPage") ?? DefaultMaxImagesPerPage;

        var extraction = await _pdfContentExtraction.ExtractAsync(
            pdfBytes, _pdfImageDescription, maxImagesToDescribe, maxImagesPerPage, reportProgress, cancellationToken);

        if (extraction.PageCount > MaxSourcePdfPages)
        {
            throw new PdfTooLargeException(extraction.PageCount, MaxSourcePdfPages);
        }

        // Separate, plain (no image descriptions folded in) re-extraction
        // used ONLY for best-effort page-range lookup — see
        // ResolvePageRange's doc comment for why this is safe even though
        // it's a different string than extraction.CombinedText.
        List<PdfTextExtractor.PageExtractionResult> plainPages;
        using (var stream = new MemoryStream(pdfBytes))
        {
            plainPages = PdfTextExtractor.ExtractPagesWithImages(stream);
        }

        // Best-effort: retain the original, as-uploaded PDF so a reviewer can always
        // re-open "what actually generated this course" (2026-11-18, lighter-weight
        // analogue of ProcessDocument's enriched-PDF retention). Never block course
        // creation if Data Lake storage isn't configured or the upload fails.
        string? sourceDocumentStoragePath = null;
        try
        {
            using var pdfStream = new MemoryStream(pdfBytes);
            sourceDocumentStoragePath = await _materialStorage.UploadAsync(
                tenantId, fileName, pdfStream, "application/pdf", cancellationToken);
        }
        catch
        {
            sourceDocumentStoragePath = null;
        }

        return await RunFromDocumentTextAsync(
            extraction.CombinedText, documentName, plainPages, tenantId, sessionId, approvedOutline, reportProgress, cancellationToken, creationOptions,
            sourceDocumentFileName: fileName, sourceDocumentStoragePath: sourceDocumentStoragePath);
    }

    /// <summary>Entry point for the "Texto/idea" source (no PDF) — no page
    /// numbers exist for this source, so every section's PageFrom/PageTo
    /// stays null.</summary>
    public async Task<StructuredLearningExtractionResult> RunFromDescriptionAsync(
        string description,
        string documentName,
        Guid tenantId,
        Guid sessionId,
        List<CapabilityOutlineChapterDto> approvedOutline,
        string? preExpandedDocumentText,
        string languageCode,
        bool strictSyllabusMode,
        Action<string> reportProgress,
        CancellationToken cancellationToken,
        StructuredLearningCreationOptions? creationOptions = null,
        List<CapabilityOutlineChapterDto>? fullOutlineForBoundaries = null)
    {
        string documentText;
        if (!string.IsNullOrWhiteSpace(preExpandedDocumentText))
        {
            documentText = preExpandedDocumentText;
        }
        else
        {
            reportProgress("Expandiendo la idea en un documento completo");
            var expansion = await _ideaToDocument.ExpandAsync(documentName, description, languageCode, strictSyllabusMode, cancellationToken);
            documentText = expansion.DocumentText;
        }

        return await RunFromDocumentTextAsync(
            documentText, documentName, null, tenantId, sessionId, approvedOutline, reportProgress, cancellationToken, creationOptions, fullOutlineForBoundaries);
    }

    private async Task<StructuredLearningExtractionResult> RunFromDocumentTextAsync(
        string documentText,
        string documentName,
        List<PdfTextExtractor.PageExtractionResult>? plainPages,
        Guid tenantId,
        Guid sessionId,
        List<CapabilityOutlineChapterDto> approvedOutline,
        Action<string> reportProgress,
        CancellationToken cancellationToken,
        StructuredLearningCreationOptions? creationOptions = null,
        List<CapabilityOutlineChapterDto>? fullOutlineForBoundaries = null,
        string? sourceDocumentFileName = null,
        string? sourceDocumentStoragePath = null)
    {
        if (string.IsNullOrWhiteSpace(documentText))
        {
            throw new InvalidOperationException("No extractable text was found for this document.");
        }

        if (approvedOutline is not { Count: > 0 })
        {
            throw new InvalidOperationException("An approved outline (Learning path design) is required for Step 2.");
        }

        reportProgress("Localizando secciones aprobadas");

        // Describe any real step images attached to approved-outline nodes (2026-11-03
        // "process images reach the engram agent" fix) BEFORE splitting into section
        // materials — appending the description directly into node.Content is what lets
        // the downstream TEXT-ONLY pipeline (Curador/GraphArchitect/section designer)
        // actually account for what the real figure shows, instead of silently dropping
        // every image that came from the HumanOS Enterprise process document.
        // Keyed the same way as sparseNodeTitles below (chapter.Title, node.Title) so the
        // real decoded image bytes can be re-attached, by that same key, to whichever
        // persisted section ends up matching this node — see the Source Document
        // StructuredLearningIllustration rows created in the section-persist loop below.
        var nodeRealImages = new Dictionary<(string ChapterTitle, string NodeTitle), List<(byte[] Bytes, string ContentType)>>();

        foreach (var chapter in approvedOutline)
        {
            foreach (var node in chapter.Nodes)
            {
                if (node.ImageDataUrls is not { Count: > 0 } || string.IsNullOrEmpty(node.Content))
                {
                    continue;
                }

                foreach (var dataUrl in node.ImageDataUrls)
                {
                    var decoded = TryDecodeDataUrl(dataUrl);
                    if (decoded is null)
                    {
                        continue;
                    }

                    var key = (chapter.Title, node.Title);
                    if (!nodeRealImages.TryGetValue(key, out var list))
                    {
                        list = [];
                        nodeRealImages[key] = list;
                    }
                    list.Add((decoded.Value.Bytes, decoded.Value.ContentType));

                    try
                    {
                        var described = await _pdfImageDescription.DescribeAsync(
                            decoded.Value.Bytes, decoded.Value.ContentType, node.Content, cancellationToken);
                        node.Content += $"\n\n[Imagen real adjunta a esta sección — descripción visual]:\n{described.Description}";
                    }
                    catch
                    {
                        // Best-effort: a failed/unconfigured vision call should never block
                        // course generation — the node's own text content still goes through.
                    }
                }
            }
        }

        var source = new RawMaterialItem { Type = RawMaterialType.Pdf, Label = documentName, Content = documentText };
        var sectionItems = DocumentChapterSplitter.BuildMaterialsFromApprovedOutline(source, approvedOutline, fullOutlineForBoundaries);

        // Opt-in content expansion (2026-08-17) — a set of (ChapterTitle,
        // NodeTitle) pairs the designer's outline flagged as sparse
        // (bare index entries with no real content), used below to decide
        // which sections get their Text generated by
        // SectionContentExpansionAgent instead of the almost-empty original.
        var sparseNodeTitles = new HashSet<(string ChapterTitle, string NodeTitle)>();
        foreach (var chapter in approvedOutline)
        {
            foreach (var node in chapter.Nodes.Where(n => n.HasSparseContent))
            {
                sparseNodeTitles.Add((chapter.Title, node.Title));
            }
        }

        var pageOffsets = plainPages is null ? null : BuildPageOffsets(plainPages);
        var plainJoinedText = plainPages is null ? null : string.Join("\n\n", plainPages.Select(p => p.Text).Where(t => !string.IsNullOrWhiteSpace(t)));

        await using var dbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);

        // Document Type Detection (2026-08-17, Paso 1/3a) — deterministic,
        // runs once on the whole document's own text before any section is
        // persisted. If the designer already confirmed a type in the
        // wizard's outline-preview step, that choice is stored as-is
        // (DocumentTypeConfirmedByUser=true) instead of being silently
        // re-classified/overridden.
        string detectedDocumentType;
        double? detectedDocumentTypeConfidence;
        string? confirmedDocumentType;
        bool documentTypeConfirmedByUser;
        if (!string.IsNullOrWhiteSpace(creationOptions?.ConfirmedDocumentType) &&
            Enum.TryParse<DocumentType>(creationOptions!.ConfirmedDocumentType, out var confirmedType))
        {
            documentTypeConfirmedByUser = true;
            detectedDocumentType = confirmedType.ToString();
            detectedDocumentTypeConfidence = null;
            confirmedDocumentType = confirmedType.ToString();
        }
        else
        {
            documentTypeConfirmedByUser = false;
            var classification = _documentClassification.Classify(documentText);
            detectedDocumentType = classification.PrimaryType.ToString();
            detectedDocumentTypeConfidence = classification.Confidence;
            confirmedDocumentType = null;
        }

        var document = new StructuredLearningDocument
        {
            StructuredLearningDocumentId = Guid.NewGuid(),
            TenantId = tenantId,
            CreatedByOid = creationOptions?.CreatedByOid,
            CreatedByEmail = creationOptions?.CreatedByEmail,
            IsGlobal = creationOptions?.IsGlobal ?? false,
            SessionId = sessionId,
            DocumentName = documentName,
            SourceDocumentFileName = sourceDocumentFileName,
            SourceDocumentStoragePath = sourceDocumentStoragePath,
            SourceCapabilityCode = creationOptions?.SourceCapabilityCode,
            CreatedDate = DateTime.UtcNow,
            DetectedDocumentType = detectedDocumentType,
            DetectedDocumentTypeConfidence = detectedDocumentTypeConfidence,
            ConfirmedDocumentType = confirmedDocumentType,
            DocumentTypeConfirmedByUser = documentTypeConfirmedByUser,
            SubjectId = creationOptions?.SubjectId,
            TopicId = creationOptions?.TopicId,
            CapabilityDomainId = creationOptions?.CapabilityDomainId,
            Category = creationOptions?.Category,
            TargetSkill = creationOptions?.TargetSkill,
            PedagogicalAudience = creationOptions?.PedagogicalAudience,
            CourseLevel = creationOptions?.CourseLevel,
            MaxDeepDiveCardsPerNode = creationOptions?.MaxDeepDiveCardsPerNode,
            UseScenedLecture = creationOptions?.UseScenedLecture ?? true,
            IncludeProductionStep = creationOptions?.IncludeProductionStep ?? true,
            IncludeRecallStep = creationOptions?.IncludeRecallStep ?? true,
            RecallItemsRequired = creationOptions?.RecallItemsRequired,
            IncludeAssessmentStep = creationOptions?.IncludeAssessmentStep ?? true,
            AssessmentQuestionType = creationOptions?.AssessmentQuestionType ?? StructuredLearningAssessmentQuestionType.MultipleChoice,
            AssessmentQuestionsPerRound = creationOptions?.AssessmentQuestionsPerRound,
            IncludeKnowledgeGraphEntities = creationOptions?.IncludeKnowledgeGraphEntities ?? true,
            IncludeKnowledgeGraphConnections = creationOptions?.IncludeKnowledgeGraphConnections ?? true,
            ShowQaProfessorStep = creationOptions?.ShowQaProfessorStep ?? true,
            ShowDeepDiveAgentChat = creationOptions?.ShowDeepDiveAgentChat ?? true,
            EnableQaProfessorVoice = creationOptions?.EnableQaProfessorVoice ?? true,
            EnableDeepDiveAgentVoice = creationOptions?.EnableDeepDiveAgentVoice ?? true,
            IncludeWorkplaceApplicationStep = creationOptions?.IncludeWorkplaceApplicationStep ?? true,
            IncludeHypothesisStep = creationOptions?.IncludeHypothesisStep ?? true,
            RecallGenerationMode = creationOptions?.RecallGenerationMode ?? StructuredLearningGenerationMode.Dynamic,
            AssessmentGenerationMode = creationOptions?.AssessmentGenerationMode ?? StructuredLearningGenerationMode.Dynamic,
            // 2026-11-28 fix: the chosen course language was only ever written into
            // ConfigSnapshotJson below (a write-only snapshot blob never read back
            // for this purpose), never into this real column — every later feature
            // that reads document.CourseLanguageCode (Preview/Edit source text,
            // RunAsync regeneration) saw null and silently fell back to English,
            // even for Spanish-created courses.
            CourseLanguageCode = string.IsNullOrWhiteSpace(creationOptions?.LanguageCode) ? null : creationOptions.LanguageCode,
            AuthorName = string.IsNullOrWhiteSpace(creationOptions?.AuthorName) ? null : creationOptions.AuthorName,
            ContentOwnershipDisclosureAccepted = creationOptions?.ContentOwnershipDisclosureAccepted ?? false
        };
        document.ConfigSnapshotJson = JsonSerializer.Serialize(new
        {
            LanguageCode = creationOptions?.LanguageCode,
            IncludeHypothesisStep = creationOptions?.IncludeHypothesisStep ?? true,
            UsePerplexitySearch = creationOptions?.UsePerplexitySearch ?? false
        });
        dbContext.StructuredLearningDocuments.Add(document);
        await dbContext.SaveChangesAsync(cancellationToken);

        var totalCharacters = 0;
        var totalTokens = 0;
        var pageSearchFrom = 0;

        for (var i = 0; i < sectionItems.Count; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var item = sectionItems[i];
            reportProgress($"Extracting section {i + 1}/{sectionItems.Count}: {item.ChapterTitle}");

            // Opt-in content expansion (2026-08-17) — this section was
            // flagged sparse (bare outline entry) at preview time; if the
            // designer opted in, generate real content BEFORE persisting
            // instead of using the almost-empty original text.
            if (creationOptions?.ExpandSparseContent == true
                && _contentExpansion.IsConfigured
                && sparseNodeTitles.Contains((item.LevelTitle ?? item.ChapterTitle ?? string.Empty, item.ChapterTitle ?? string.Empty)))
            {
                item.Content = await ExpandSparseSectionContentAsync(
                    item, document, creationOptions, reportProgress, cancellationToken);
            }

            var characterCount = item.Content.Length;
            var tokenCount = _tokenEncoding.Encode(item.Content).Count;
            var embeddingStopwatch = System.Diagnostics.Stopwatch.StartNew();
            var embedding = await _embeddingService.GenerateEmbeddingAsync(item.Content, cancellationToken);
            embeddingStopwatch.Stop();

            (int? pageFrom, int? pageTo) = (null, null);
            if (pageOffsets is not null && plainJoinedText is not null)
            {
                (pageFrom, pageTo, pageSearchFrom) = ResolvePageRange(plainJoinedText, pageOffsets, item.Content, pageSearchFrom);
            }

            var section = new StructuredLearningDocumentSection
            {
                StructuredLearningDocumentSectionId = Guid.NewGuid(),
                StructuredLearningDocumentId = document.StructuredLearningDocumentId,
                TenantId = tenantId,
                SortOrder = i,
                ChapterTitle = item.LevelTitle ?? item.ChapterTitle ?? documentName,
                Capability = item.LevelTitle ?? item.ChapterTitle ?? documentName,
                SubchapterTitle = item.ChapterTitle ?? string.Empty,
                Text = item.Content,
                TotalCharacters = characterCount,
                TotalTokens = tokenCount,
                Embedding = new SqlVector<float>(embedding),
                PageFrom = pageFrom,
                PageTo = pageTo,
                CreatedDate = DateTime.UtcNow
            };
            dbContext.StructuredLearningDocumentSections.Add(section);
            // Persisted immediately per section (not batched at the end) so
            // an interrupted run never loses already-paid-for embedding calls.
            await dbContext.SaveChangesAsync(cancellationToken);

            // Attach every REAL source-document image belonging to this node (2026-11-03) as
            // its own StructuredLearningIllustration row (Purpose=SourceDocument) — a section
            // can have more than one figure, so each one gets uploaded and persisted as a
            // separate numbered row, exactly like multi-scene Teaching illustrations, so the
            // student-facing player can show every real figure alongside the professor's own
            // generated illustration/narration instead of only ever surfacing one image.
            var sourceImageKey = (section.ChapterTitle, section.SubchapterTitle);
            if (nodeRealImages.TryGetValue(sourceImageKey, out var realImages) && _illustrationStorage.IsConfigured)
            {
                for (var imgIndex = 0; imgIndex < realImages.Count; imgIndex++)
                {
                    try
                    {
                        var (imgBytes, imgContentType) = realImages[imgIndex];
                        await using var imgStream = new MemoryStream(imgBytes);
                        var storagePath = await _illustrationStorage.UploadIllustrationAsync(
                            tenantId, section.StructuredLearningDocumentSectionId, section.StructuredLearningDocumentSectionId,
                            100 + imgIndex, imgStream, imgContentType, cancellationToken);

                        dbContext.StructuredLearningIllustrations.Add(new StructuredLearningIllustration
                        {
                            StructuredLearningDocumentSectionId = section.StructuredLearningDocumentSectionId,
                            StoragePath = storagePath,
                            Prompt = "Real source-document image (HumanOS process step)",
                            Caption = section.SubchapterTitle,
                            Purpose = StructuredLearningIllustrationPurpose.SourceDocument,
                            ImageModel = "source-document",
                            CreatedDate = DateTime.UtcNow
                        });
                        await dbContext.SaveChangesAsync(cancellationToken);
                    }
                    catch
                    {
                        // Best-effort: never let a failed image upload block course generation.
                    }
                }
            }

            try
            {
                // Embedding calls have no separate in/out split — logged as
                // input-only (this section's own token count) for future
                // cost/timing analysis of Step 2 itself.
                await _usageService.RecordAsync(
                    document.StructuredLearningDocumentId, section.StructuredLearningDocumentSectionId, "Extraction",
                    "CapabilityEmbeddingService", null, tokenCount, 0, 0, embeddingStopwatch.ElapsedMilliseconds, cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Usage logging must never break extraction itself.
            }

            totalCharacters += characterCount;
            totalTokens += tokenCount;
        }

        await GenerateDocumentContextAndCoverAsync(dbContext, document, documentText, tenantId, creationOptions, reportProgress, cancellationToken);
        if (document.IncludeKnowledgeGraphEntities)
        {
            try
            {
                await GenerateKnowledgeGraphAsync(document.StructuredLearningDocumentId, reportProgress, cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Best-effort (2026-08-17) — the document's sections,
                // embeddings, entities and connections are ALREADY
                // persisted at this point (each one committed as it was
                // produced, never batched at the end); a Knowledge Facts
                // failure for one section (e.g. a section with almost no
                // real content to derive facts from) must never discard
                // all of that already-completed, already-paid-for work by
                // failing the whole Step 2 run.
                reportProgress($"Knowledge Graph/Facts incomplete for this document; the rest of the extraction is kept ({ex.Message})");
            }
        }

        return new StructuredLearningExtractionResult
        {
            StructuredLearningDocumentId = document.StructuredLearningDocumentId,
            DocumentName = documentName,
            SectionCount = sectionItems.Count,
            TotalCharacters = totalCharacters,
            TotalTokens = totalTokens
        };
    }

    /// <summary>Knowledge Graph (2026-08-14) — chained automatically right
    /// after every section's text/embedding exist, so the designer never
    /// has to trigger it manually (unlike Step 3's pedagogy config, this
    /// step is fully deterministic-in-scope and needs no configuration).
    /// Best-effort per section, same graceful-skip rationale as the
    /// executive summary/cover image above — a section whose extraction
    /// fails (or the whole feature being unconfigured) never blocks the
    /// rest of Step 2 from completing.</summary>
    /// <summary>Public entry point to (re)build the Knowledge Graph for an
    /// ALREADY-extracted document — backward compatibility for documents
    /// extracted before this feature existed (or before it was configured),
    /// and a manual retry path if it was skipped due to a transient error.
    /// Idempotent (same guarantee as the per-section service it calls).</summary>
    public Task BackfillKnowledgeGraphAsync(Guid documentId, Action<string> reportProgress, CancellationToken cancellationToken) =>
        GenerateKnowledgeGraphAsync(documentId, reportProgress, cancellationToken);

    private async Task GenerateKnowledgeGraphAsync(
        Guid documentId, Action<string> reportProgress, CancellationToken cancellationToken)
    {
        if (!_entityExtraction.IsConfigured)
        {
            return;
        }

        bool includeConnections;
        await using (var readContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken))
        {
            includeConnections = await readContext.StructuredLearningDocuments
                .Where(d => d.StructuredLearningDocumentId == documentId)
                .Select(d => d.IncludeKnowledgeGraphConnections)
                .FirstOrDefaultAsync(cancellationToken);
        }

        List<Guid> sectionIds;
        await using (var readContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken))
        {
            sectionIds = await readContext.StructuredLearningDocumentSections
                .Where(s => s.StructuredLearningDocumentId == documentId)
                .OrderBy(s => s.SortOrder)
                .Select(s => s.StructuredLearningDocumentSectionId)
                .ToListAsync(cancellationToken);
        }

        var parallelOptions = new ParallelOptions
        {
            MaxDegreeOfParallelism = MaxConcurrentKnowledgeGraphSections,
            CancellationToken = cancellationToken
        };

        var entitiesCompleted = 0;
        await Parallel.ForEachAsync(sectionIds, parallelOptions, async (sectionId, ct) =>
        {
            reportProgress($"Construyendo grafo de conocimiento (entidades) {Interlocked.Increment(ref entitiesCompleted)}/{sectionIds.Count}");
            try
            {
                await QuotaRetryPolicy.ExecuteAsync(
                    () => _entityExtraction.ExtractForSectionAsync(sectionId, ct),
                    classify: ClassifyRateLimitException,
                    ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // ex.Message alone is the generic EF wrapper text ("...See the
                // inner exception for details.") — surface InnerException too
                // so a real cause (e.g. a unique-index race) is actually visible.
                var detail = ex.InnerException?.Message ?? ex.Message;
                reportProgress($"Entity extraction skipped for a section; continuing ({detail})");
            }
        });

        // Edges pass runs strictly AFTER every section's entities exist —
        // an edge can legitimately reference an entity that was only found
        // in an EARLIER section, and the extraction agent is only ever
        // given ONE section's own linked entities as its candidate list.
        // NOTE (fixed 2026-11-27): this pass being skipped/disabled must
        // NEVER skip the independent Knowledge Facts pass below — Facts
        // only depend on entities, not on connections. This used to
        // `return` here, which silently left Facts at 0 whenever
        // connections were toggled off or unconfigured.
        if (!includeConnections || !_connectionExtraction.IsConfigured)
        {
            Console.WriteLine($"[KG-DEBUG] connections pass SKIPPED: includeConnections={includeConnections} isConfigured={_connectionExtraction.IsConfigured}"); // TEMP DEBUG (2026-08-15)
        }
        else
        {
            var connectionPassSucceeded = true;
            var connectionsCompleted = 0;
            await Parallel.ForEachAsync(sectionIds, parallelOptions, async (sectionId, ct) =>
            {
                reportProgress($"Construyendo grafo de conocimiento (relaciones) {Interlocked.Increment(ref connectionsCompleted)}/{sectionIds.Count}");
                try
                {
                    await QuotaRetryPolicy.ExecuteAsync(
                        () => _connectionExtraction.ExtractForSectionAsync(sectionId, ct),
                        classify: ClassifyRateLimitException,
                        ct);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    connectionPassSucceeded = false;
                    // The SDK's own ex.Message is often empty for 400s — the real
                    // reason lives in the raw HTTP response body (2026-10-06,
                    // diagnosing recurring "invalid_request_error" on specific
                    // sections). Pull it out so the next failure is actionable.
                    var rawDetail = ex.Message;
                    if (ex is System.ClientModel.ClientResultException clientEx)
                    {
                        try
                        {
                            var rawResponse = clientEx.GetRawResponse();
                            if (rawResponse?.Content is not null)
                            {
                                rawDetail = rawResponse.Content.ToString();
                            }
                        }
                        catch { /* best-effort diagnostics only */ }
                    }
                    Console.WriteLine($"[KG-DEBUG] connection extraction FAILED for section {sectionId}: {ex}\n[KG-DEBUG] raw response body: {rawDetail}"); // TEMP DEBUG (2026-08-15, extended 2026-10-06)
                    reportProgress($"Relationship extraction skipped for a section; continuing ({ex.Message})");
                }
            });
        }

        if (!_knowledgeFactGeneration.IsConfigured)
        {
            return;
        }

        var factsCompleted = 0;
        var factFailures = new System.Collections.Concurrent.ConcurrentBag<string>();
        await Parallel.ForEachAsync(sectionIds, parallelOptions, async (sectionId, ct) =>
        {
            reportProgress($"Generating Knowledge Facts {Interlocked.Increment(ref factsCompleted)}/{sectionIds.Count}");
            var factResult = await QuotaRetryPolicy.ExecuteAsync(
                () => _knowledgeFactGeneration.GenerateValidateAndPersistAsync(sectionId, ct),
                classify: ClassifyRateLimitException,
                ct);
            if (!factResult.PersistenceSucceeded)
            {
                reportProgress($"Knowledge Facts skipped for a section ({string.Join("; ", factResult.Errors)})");
                factFailures.Add($"Engram '{sectionId}': {string.Join("; ", factResult.Errors)}");
            }
        });

        if (!factFailures.IsEmpty)
        {
            throw new InvalidOperationException(
                $"Knowledge Facts generation/persistence failed for {factFailures.Count} Engram(s): {string.Join(" | ", factFailures)}");
        }
    }

    /// <summary>Classifies an Azure OpenAI 429 "quota exceeded" exception
    /// for <see cref="QuotaRetryPolicy"/> — honors a server-provided
    /// Retry-After delay when present, otherwise falls back to
    /// QuotaRetryPolicy's own default backoff (TimeSpan.Zero). Returns null
    /// for any other exception (not retryable here).</summary>
    private static TimeSpan? ClassifyRateLimitException(Exception ex)
    {
        if (ex is not System.ClientModel.ClientResultException { Status: 429 } clientEx)
        {
            return null;
        }

        try
        {
            var headers = clientEx.GetRawResponse()?.Headers;
            if (headers is not null && headers.TryGetValue("Retry-After", out var raw)
                && int.TryParse(raw, out var seconds) && seconds > 0)
            {
                return TimeSpan.FromSeconds(seconds);
            }
        }
        catch
        {
            // Best-effort header parsing — fall through to the generic backoff.
        }

        return TimeSpan.Zero;
    }

    private async Task GenerateDocumentContextAndCoverAsync(
        HumanOsDbContext dbContext,
        StructuredLearningDocument document,
        string documentText,
        Guid tenantId,
        StructuredLearningCreationOptions? creationOptions,
        Action<string> reportProgress,
        CancellationToken cancellationToken)
    {
        if (_documentContext.IsConfigured)
        {
            try
            {
                reportProgress("Generating executive summary");
                var context = await _documentContext.ExtractAsync(
                    document.DocumentName,
                    new CuratedCorpus
                    {
                        Summary = documentText[..Math.Min(documentText.Length, 4000)],
                        Chunks = [new CuratedChunk { Tag = document.DocumentName, Content = documentText }]
                    },
                    string.Equals(creationOptions?.LanguageCode, "en", StringComparison.OrdinalIgnoreCase) ? "en" : "es",
                    cancellationToken);
                document.ExecutiveSummary = context.Context.ExecutiveSummary;
                await dbContext.SaveChangesAsync(cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                reportProgress("Executive summary skipped; continuing with creation");
            }
        }

        if (!_imageService.IsConfigured || !_illustrationStorage.IsConfigured || document.Sections.Count == 0)
            return;

        try
        {
            reportProgress("Generating cover image");
            var prompt = $"Create a clean, educational course cover image for a learning path titled '{document.DocumentName}'. " +
                "Visually represent the subject matter from this source summary, with no readable text, no logos, and a professional classroom style. " +
                document.ExecutiveSummary;
            var generated = await _imageService.GenerateAsync(prompt, cancellationToken: cancellationToken);
            await using var stream = generated.ImageBytes.ToStream();
            var firstSectionId = document.Sections.OrderBy(s => s.SortOrder).First().StructuredLearningDocumentSectionId;
            var storagePath = await _illustrationStorage.UploadIllustrationAsync(
                tenantId, firstSectionId, firstSectionId, 0, stream, cancellationToken: cancellationToken);
            dbContext.StructuredLearningIllustrations.Add(new StructuredLearningIllustration
            {
                StructuredLearningDocumentSectionId = firstSectionId,
                StoragePath = storagePath,
                Prompt = prompt,
                Caption = document.DocumentName,
                Purpose = StructuredLearningIllustrationPurpose.Cover,
                ImageModel = generated.ImageModel,
                Width = generated.Width,
                Height = generated.Height
            });
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            reportProgress("Cover image skipped; continuing with creation");
        }
    }

    /// <summary>Opt-in content expansion (2026-08-17) for ONE sparse
    /// section — generates real explanatory content via
    /// SectionContentExpansionAgent (optionally grounded with a live web
    /// search first), falling back to the original sparse text on any
    /// failure (best-effort, never blocks the run over an enhancement).</summary>
    private async Task<string> ExpandSparseSectionContentAsync(
        RawMaterialItem item,
        StructuredLearningDocument document,
        StructuredLearningCreationOptions creationOptions,
        Action<string> reportProgress,
        CancellationToken cancellationToken)
    {
        try
        {
            reportProgress($"Generating content with AI for: {item.ChapterTitle}");

            string? groundingFindings = null;
            if (creationOptions.UseWebGroundingForExpansion && _webGrounding.IsConfigured)
            {
                try
                {
                    var grounding = await _webGrounding.SearchAsync(item.ChapterTitle ?? string.Empty, item.LevelTitle ?? document.DocumentName, cancellationToken);
                    groundingFindings = grounding.Text;
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    // Best-effort — proceed without grounding findings.
                }
            }
            else if (creationOptions.UsePerplexitySearch && _webGroundingService.IsConfigured)
            {
                try
                {
                    var searchQuery = $"{item.LevelTitle}: {item.ChapterTitle}".Trim();
                    var search = await _webGroundingService.SearchAsync(searchQuery, cancellationToken);
                    if (!string.IsNullOrWhiteSpace(search.Answer))
                    {
                        groundingFindings = search.Answer;
                    }
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    // Best-effort
                }
            }

            var modelChoice = string.Equals(creationOptions.ContentExpansionModel, "Economy", StringComparison.OrdinalIgnoreCase)
                ? ContentExpansionModelChoice.Economy
                : ContentExpansionModelChoice.Main;

            var languageCode = string.IsNullOrWhiteSpace(creationOptions.LanguageCode) ? "es" : creationOptions.LanguageCode;
            var expansion = await _contentExpansion.ExpandAsync(
                item.ChapterTitle ?? string.Empty,
                item.LevelTitle ?? string.Empty,
                document.DocumentName,
                languageCode,
                modelChoice,
                groundingFindings,
                cancellationToken);

            try
            {
                await _usageService.RecordAsync(
                    document.StructuredLearningDocumentId, null, "ContentExpansion", "SectionContentExpansionAgent",
                    expansion.TokenUsage.ModelName, expansion.TokenUsage.InputTokens, expansion.TokenUsage.OutputTokens,
                    expansion.TokenUsage.CachedInputTokens, 0, cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Usage logging must never break extraction itself.
            }

            return string.IsNullOrWhiteSpace(expansion.ExpandedText) ? item.Content : expansion.ExpandedText;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            reportProgress($"No se pudo generar contenido con IA para '{item.ChapterTitle}'; se usa el texto original");
            return item.Content;
        }
    }

    /// <summary>Decodes a "data:&lt;content-type&gt;;base64,&lt;...&gt;" URL (the format
    /// <see cref="HumanOS.Contracts.ProcessDocuments.ProcessStepImage.DataUrl"/> uses) into raw
    /// bytes + content type, or null if the string isn't a well-formed data URL.</summary>
    private static (byte[] Bytes, string ContentType)? TryDecodeDataUrl(string dataUrl)
    {
        if (string.IsNullOrWhiteSpace(dataUrl) || !dataUrl.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var commaIndex = dataUrl.IndexOf(',');
        if (commaIndex < 0)
        {
            return null;
        }

        var header = dataUrl[5..commaIndex];
        var contentType = header.Split(';')[0];
        if (string.IsNullOrWhiteSpace(contentType))
        {
            contentType = "image/png";
        }

        try
        {
            var bytes = Convert.FromBase64String(dataUrl[(commaIndex + 1)..]);
            return (bytes, contentType);
        }
        catch (FormatException)
        {
            return null;
        }
    }

    /// <summary>Offset (in the plain, no-image-description page join) where
    /// each page's text begins, paired with that page's 1-based number.</summary>
    private static List<(int Offset, int PageNumber)> BuildPageOffsets(List<PdfTextExtractor.PageExtractionResult> pages)
    {
        var offsets = new List<(int Offset, int PageNumber)>();
        var cursor = 0;
        foreach (var page in pages)
        {
            if (string.IsNullOrWhiteSpace(page.Text))
            {
                continue;
            }

            offsets.Add((cursor, page.PageNumber));
            cursor += page.Text.Length + 2; // "\n\n" separator
        }

        return offsets;
    }

    /// <summary>
    /// Best-effort page-range lookup: searches for a short anchor (this
    /// section's own leading characters) inside a PLAIN re-join of the
    /// PDF's pages (no AI image descriptions folded in — those are only
    /// ever APPENDED after a page's real text, never inserted before it,
    /// so a section's own leading text is unaffected and still appears
    /// verbatim in this plain text). Never blocks extraction — returns
    /// (null, null) if the anchor can't be located.
    /// </summary>
    private static (int? PageFrom, int? PageTo, int NextSearchFrom) ResolvePageRange(
        string plainJoinedText, List<(int Offset, int PageNumber)> pageOffsets, string sectionContent, int searchFrom)
    {
        var anchor = sectionContent.TrimStart();
        anchor = anchor[..Math.Min(PageAnchorLength, anchor.Length)];
        if (string.IsNullOrWhiteSpace(anchor))
        {
            return (null, null, searchFrom);
        }

        var matchStart = plainJoinedText.IndexOf(anchor, Math.Min(searchFrom, plainJoinedText.Length), StringComparison.Ordinal);
        if (matchStart < 0)
        {
            return (null, null, searchFrom);
        }

        var matchEnd = Math.Min(matchStart + sectionContent.Length, plainJoinedText.Length - 1);

        var pageFrom = PageAt(pageOffsets, matchStart);
        var pageTo = PageAt(pageOffsets, matchEnd);
        return (pageFrom, pageTo, matchStart);
    }

    private static int? PageAt(List<(int Offset, int PageNumber)> pageOffsets, int offset)
    {
        var page = pageOffsets.LastOrDefault(p => p.Offset <= offset);
        return page.PageNumber == 0 ? pageOffsets.FirstOrDefault().PageNumber : page.PageNumber;
    }
}
