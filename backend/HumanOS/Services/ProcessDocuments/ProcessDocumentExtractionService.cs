using System.Text;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Azure.AI.OpenAI;
using Azure.Identity;
using HumanOS.Contracts.ProcessDocuments;
using HumanOS.Storage;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using OpenAI.Chat;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;

namespace HumanOS.Services.ProcessDocuments;

/// <summary>
/// Extracts readable text, tables, layout elements, and structural hierarchy
/// (Chapters, Modules, Phases, Process Steps, Substeps, Objectives, Skills,
/// Deliverables, Completion Conditions, Checklists, Appendices) from a PDF process document.
/// Uses a two-tier extraction pipeline:
/// 1. Page-by-page text & layout extraction via PdfPig with fast deterministic heuristics.
/// 2. If the document is un-indexed or complex (fewer than 2 steps detected), leverages
///    Azure OpenAI to extract/infer complete Chapters, Steps, Activities, Tools, and Criteria.
/// </summary>
public sealed partial class ProcessDocumentExtractionService : IProcessDocumentExtractionService
{
    /// <summary>
    /// PHASE A — DOCUMENT INDEX ONLY. Reads the whole document's text once and returns process-level
    /// metadata plus the ordered list of Chapters (title, description, and approximate page range) —
    /// NO steps are produced here. Per-chapter step extraction (with verbatim sourceContent and image
    /// vision) is a separate call per chapter via <see cref="ChapterStepsExtractionInstructions"/>, so
    /// each chapter gets the model's full attention instead of competing for output budget in one giant
    /// call. The regex/heuristic path in <see cref="TransformToProcessStructure"/> is kept ONLY as a
    /// fallback for when no AI deployment is configured — it was found to be unreliable at extracting
    /// each step's own verbatim text, since real documents rarely use the exact "Objective:/Activities:/
    /// Skills:/..." headers it looks for.
    /// </summary>
    private const string IndexExtractionInstructions = """
        You are a document structure extraction agent. Your ONLY job in this call is to read the ENTIRE business process/policy document and return its process-level metadata plus its Chapter index — you do NOT extract individual steps here, that happens in a separate call per chapter.

        ==================================================
        1. PROCESS-LEVEL METADATA (extract once, from the document's intro/header section)
        ==================================================
        - processName, a stable short "processCode" (2-5 uppercase letters derived from the process name, e.g. "Customer Complaint Resolution" -> "CCR"), executiveSummary, purpose (one-sentence), processOwner, trigger, scope, inputs (list), finalOutput, participatingRoles (list), systemsUsed (list), applicablePolicies (list), metrics (list), version, status.
        - "executiveSummary": YOU must write this yourself, in your own words, after reading the ENTIRE document (not copied from any single line of the source). 3-5 sentences, business language, for a change-management/executive audience: what the process does end-to-end, who runs it, what triggers it, and what it produces. Do NOT just restate the document's own "Purpose:" line verbatim — synthesize it from the whole document.
        - "purpose" IS allowed to be taken from the document's own stated Purpose/Objective line if present — unlike executiveSummary, this one is meant to mirror the source.
        - Only fill fields that are genuinely stated or clearly implied by the document's own intro/scope/header section; leave a field empty rather than inventing a value. (This rule does not apply to executiveSummary, which you must always synthesize from the full document.)

        ==================================================
        2. CHAPTER IDENTIFICATION
        ==================================================
        - Do NOT mistake introductory metadata labels ("Purpose:", "Objetivo:", "Scope:", "Document ID:") for a chapter.
        - Group the document into coherent Chapters/Phases following the document's OWN section/chapter numbering ONLY if it genuinely has one (e.g. "3.1", "Phase 2", "Chapter II"). NEVER invent a grouping, title, or multi-chapter split that the document doesn't already have — you are extracting, not reorganizing.
        - If the document has NO explicit chapter/phase structure of its own (e.g. it's a flat list of "Step 1, Step 2, ... Step N" with no section headers above them), return EXACTLY ONE chapter (chapterNumber 1) whose page range is the ENTIRE document (page 1 to the last page). Do not split a flat step list into multiple invented chapters just to create structure — that forces an artificial classification decision per step/section that risks dropping content that doesn't fit any invented bucket.
        - For each chapter return: chapterNumber, title, description (one sentence), startPage, and endPage — the inclusive 1-based page range (from the "[Page N]" markers in the content below) that this chapter's own content spans. Page ranges must be contiguous and in increasing order across chapters, covering the whole document with no gaps.

        ==================================================
        3. QUALITY CHECK
        ==================================================
        Every chapter the document itself contains is represented, in reading order, with an accurate page range; no steps, activities, or other step-level detail are produced in this call.
        """;

    /// <summary>
    /// PHASE A2 — PER-CHAPTER STEP EXTRACTION, with vision. Called once per chapter identified by the
    /// index call above. Receives that one chapter's own verbatim text PLUS any real embedded images
    /// from its page range (flow diagrams, screenshots, forms) so the model can actually look at them
    /// and fold a description into the relevant step's sourceContent — never silently skip a diagram
    /// because it's "just an image". Deep analytical fields (roles, systems, business rules, etc.) are
    /// NOT requested here; those are produced later, per step, by <see cref="IStepBusinessRequirementsAnalyzer"/>.
    /// </summary>
    private const string ChapterStepsExtractionInstructions = """
        You are a document structure extraction agent. You will be given the verbatim text of ONE chapter of a business process/policy document, and possibly one or more images extracted from that chapter's own pages (diagrams, screenshots, flowcharts, forms). Your ONLY job is to extract this chapter's own ordered list of Steps — do NOT analyze roles, systems, business rules, or activities here.

        ==================================================
        1. STEP IDENTIFICATION — CRITICAL, READ CAREFULLY
        ==================================================
        - A "Step" is ONLY a top-level, explicitly numbered work step in the document's OWN numbering scheme (e.g. "3.1 Receive Complaint", "3.2 Register and Classify", "3.4 Route Case"). Use the document's own step numbers as "stepNumber" — do NOT invent new numbering.
        - DO NOT create a separate Step for: sub-actions/instructions inside a step (e.g. numbered work-instruction items like "3.4-3"), controls/business rules inside a step (e.g. "Routing control: ..."), exceptions, or checklist bullets. ALL of that content belongs INSIDE the parent step's own "sourceContent" as part of its verbatim text — never as its own Step entry.
        - If you are unsure whether something is a real step or a sub-item of a step, treat it as a sub-item (keep it inside the parent step's sourceContent). The number of Steps you output must be close to the number of top-level numbered steps a human would list in a table of contents for this chapter — NOT the number of individual instructions/rules/bullets.
        - Assign each step a "stepCode" using the pattern [ChapterNumber]-[StepNumberWithinChapter] zero-padded to two digits (e.g. "03-04"), matching the document's own step order.
        - For each step return: stepNumber, stepName (short title), sourceContent, and sourcePage.
        - "sourceContent" must be the step's OWN full supporting text (instructions, sub-actions, controls, exceptions — everything that belongs to that one step) copied as closely as possible from the source, verbatim or near-verbatim. Target roughly 800-1200 tokens per step. If a single real step's own content is genuinely longer than that, split ONLY that step into consecutive ordered parts (same stepNumber and stepName, stepCode suffixed "-p1", "-p2", ...) — never split by sub-item/control, only by size when one real step is unusually long.

        ==================================================
        2. IMAGES — LOOK AT THEM, DON'T SKIP THEM
        ==================================================
        - If one or more images are attached, actually look at each one. If it is a flowchart/diagram/screenshot that illustrates a step's process flow or a form/system screen referenced by a step, WRITE a short plain-language description of what it shows (e.g. "[Diagram: shows the approval decision flow — if amount > $500, routes to manager; else auto-approved.]") and APPEND that description as its own paragraph inside the sourceContent of whichever step it belongs to (match by the page it came from / the step whose text surrounds it).
        - If an image is purely decorative (a logo, a divider line, a background pattern) with no process content, ignore it — do not describe it or attach any text for it.

        ==================================================
        3. QUALITY CHECK
        ==================================================
        Every real numbered step in THIS chapter appears in reading order with no omissions and no fragmentation into sub-items; sourceContent is taken from the document itself (plus any genuine image descriptions), not invented; output stays limited to the step list for this one chapter.
        """;

    private readonly AIAgent? _indexAgent;
    private readonly AIAgent? _chapterAgent;
    private readonly ILogger<ProcessDocumentExtractionService>? _logger;
    private readonly IProcessDocumentStorageService? _storageService;

    public ProcessDocumentExtractionService(
        IConfiguration? configuration = null,
        ILogger<ProcessDocumentExtractionService>? logger = null,
        IProcessDocumentStorageService? storageService = null)
    {
        _logger = logger;
        _storageService = storageService;

        if (configuration is null) return;

        // Dedicated settings for gpt-6.1-sol — same deployment already proven reliable for other
        // document-structuring agents (see HumanOS.Agents.Family.ProfesorExpertAgent), falling back to
        // the general-purpose Azure OpenAI settings only if the Gpt61Sol-specific ones aren't configured.
        var endpoint = configuration["Gpt61SolEndpoint"]
            ?? configuration["Gpt61Sol__Endpoint"]
            ?? configuration["AzureOpenAIEndpoint"];

        var deploymentName = configuration["Gpt61SolDeploymentName"]
            ?? configuration["Gpt61Sol__DeploymentName"]
            ?? configuration["AzureOpenAIEconomyDeploymentName"]
            ?? configuration["AzureOpenAIDeploymentName"];

        var apiKey = configuration["Gpt61SolApiKey"]
            ?? configuration["Gpt61Sol__ApiKey"]
            ?? configuration["AzureOpenAIApiKey"];

        if (string.IsNullOrWhiteSpace(endpoint) || string.IsNullOrWhiteSpace(deploymentName))
        {
            _indexAgent = null;
            _chapterAgent = null;
            return;
        }

        AzureOpenAIClient client = string.IsNullOrWhiteSpace(apiKey)
            ? new AzureOpenAIClient(new Uri(endpoint), new DefaultAzureCredential())
            : new AzureOpenAIClient(new Uri(endpoint), new System.ClientModel.ApiKeyCredential(apiKey));

        // Two separate AIAgent instances over the same underlying client/deployment — each AIAgent binds
        // its own fixed system instructions at construction, so a single shared agent can't serve both the
        // whole-document index call and the per-chapter, vision-enabled step call with different rules.
        _indexAgent = client
            .GetChatClient(deploymentName)
            .AsAIAgent(instructions: IndexExtractionInstructions, name: "ProcessDocumentIndexAgent");

        _chapterAgent = client
            .GetChatClient(deploymentName)
            .AsAIAgent(instructions: ChapterStepsExtractionInstructions, name: "ProcessDocumentChapterStepsAgent");
    }

    public bool IsAiConfigured => _indexAgent is not null && _chapterAgent is not null;

    private enum StepSubSectionState
    {
        None,
        Objective,
        Activities,
        Skills,
        Deliverables,
        CompletionCondition,
        Checklist
    }

    [GeneratedRegex(@"^(cap[ií]tulo|chapter)\s+(\d+|[ivxlcdm]+)[\s:\.\-]*(.*)$", RegexOptions.IgnoreCase)]
    private static partial Regex ChapterRegex();

    [GeneratedRegex(@"^(m[oó]dulo|module)\s+(\d+|[ivxlcdm]+)[\s:\.\-]*(.*)$", RegexOptions.IgnoreCase)]
    private static partial Regex ModuleRegex();

    [GeneratedRegex(@"^(fase|phase)\s+(\d+|[ivxlcdm]+)[\s:\.\-]*(.*)$", RegexOptions.IgnoreCase)]
    private static partial Regex PhaseRegex();

    [GeneratedRegex(@"^(\d+[\.\-\)]\s*)?(paso|step)\s+(\d+(\.\d+)*)[\s:\.\-]*(.*)$", RegexOptions.IgnoreCase)]
    private static partial Regex ExplicitStepRegex();

    [GeneratedRegex(@"^(objetivo(\s+del\s+paso)?|objective(\s+of\s+the\s+step)?|goal|prop[oó]sito|meta|purpose|alcance|scope|descripci[oó]n(\s+del\s+paso)?)[\s:\-]*(.*)$", RegexOptions.IgnoreCase)]
    private static partial Regex ObjectiveHeaderRegex();

    [GeneratedRegex(@"^(actividades(\s+requeridas)?|required\s+activities|activities|tareas(\s+requeridas)?|tasks|qu[eé]\s+debe\s+hacer(\s+el\s+[a-z\s]+)?|what\s+the\s+[a-z\s]+\s+must\s+do|what\s+to\s+do|acciones(\s+a\s+realizar)?|actions|responsabilidades|responsibilities|procedimiento|procedure|instrucciones|instructions|pasos\s+a\s+seguir|antes\s+de\s+la\s+reuni[oó]n|before\s+the\s+meeting|durante\s+la\s+reuni[oó]n|during\s+the\s+meeting|despu[eé]s\s+de\s+la\s+reuni[oó]n|after\s+the\s+meeting)[\s:\-]*(.*)$", RegexOptions.IgnoreCase)]
    private static partial Regex ActivitiesHeaderRegex();

    [GeneratedRegex(@"^(habilidades(\s+requeridas)?|required\s+skills|skills|competencias(\s+requeridas)?|capacidades|capabilities|knowledge\s+and\s+skills)[\s:\-]*(.*)$", RegexOptions.IgnoreCase)]
    private static partial Regex SkillsHeaderRegex();

    [GeneratedRegex(@"^(entregables(\s+esperados)?|deliverables|expected\s+deliverables|outputs|resultados(\s+esperados)?|artefactos|artifacts|productos)[\s:\-]*(.*)$", RegexOptions.IgnoreCase)]
    private static partial Regex DeliverablesHeaderRegex();

    [GeneratedRegex(@"^(condici[oó]n\s+de\s+finalizaci[oó]n|criterio(s)?\s+de\s+[eé]xito|completion\s+condition|completion\s+criteria|success\s+criteria|criterio(s)?\s+de\s+aceptaci[oó]n|acceptance\s+criteria|definition\s+of\s+done|criterio(s)?\s+de\s+terminaci[oó]n|completado\s+cuando|complete\s+when)[\s:\-]*(.*)$", RegexOptions.IgnoreCase)]
    private static partial Regex CompletionConditionHeaderRegex();

    [GeneratedRegex(@"^(\d+)\.(\d+)[\s:\.\-]+(.*)$")]
    private static partial Regex NumberedSubSectionRegex();

    [GeneratedRegex(@"^(\d+)\.[\s:\-]*(.*)$")]
    private static partial Regex TopLevelNumberedRegex();

    [GeneratedRegex(@"^(anexo|ap[eé]ndice|appendix)\s*([a-z0-9]*)[\s:\.\-]*(.*)$", RegexOptions.IgnoreCase)]
    private static partial Regex AppendixRegex();

    [GeneratedRegex(@"^\[([ xX✓✔])\]\s*(.*)$")]
    private static partial Regex CheckboxBracketRegex();

    [GeneratedRegex(@"^[☐☑✓✔]\s*(.*)$")]
    private static partial Regex CheckboxSymbolRegex();

    [GeneratedRegex(@"^[\-\*•]\s*(.*)$")]
    private static partial Regex BulletListRegex();

    public async Task<(RawDocumentExtractionResult Raw, ProcessDocumentStructure Structured)> ExtractAndStructureAsync(
        byte[] pdfBytes,
        string fileName,
        string documentId,
        string? providedProcessName,
        string? processDescription,
        string sourceStoragePath,
        CancellationToken cancellationToken = default,
        string? organizationId = null)
    {
        if (pdfBytes == null || pdfBytes.Length == 0)
        {
            throw new ArgumentException("PDF content cannot be null or empty.", nameof(pdfBytes));
        }

        using var memoryStream = new MemoryStream(pdfBytes);
        using var pdfDocument = PdfDocument.Open(memoryStream);

        var rawResult = ExtractRawDocument(pdfDocument, documentId);

        // The AI (index + per-chapter vision) pipeline is now the PRIMARY extraction path whenever a
        // model is configured — the regex/heuristic path below is unreliable at pulling each step's own
        // verbatim text (it only recognizes a handful of hard-coded "Objective:/Activities:/..." headers),
        // so it is kept ONLY as a fallback for when no AI deployment is configured, or the AI call fails.
        if (_indexAgent is not null && _chapterAgent is not null)
        {
            try
            {
                var aiStructured = await ExtractStructureWithAiTwoPhaseAsync(
                    pdfBytes,
                    rawResult,
                    documentId,
                    providedProcessName,
                    processDescription,
                    fileName,
                    sourceStoragePath,
                    cancellationToken,
                    organizationId);

                if (aiStructured != null && aiStructured.Chapters.Sum(c => c.Steps.Count) > 0)
                {
                    // Tables are simple/reliable enough from the deterministic PdfPig pass — reuse it
                    // rather than asking the LLM to re-transcribe tabular data.
                    var deterministicTablesOnly = TransformToProcessStructure(
                        rawResult, pdfDocument, fileName, documentId, providedProcessName, processDescription, sourceStoragePath);
                    aiStructured.Tables = deterministicTablesOnly.Tables;
                    aiStructured.Appendices = deterministicTablesOnly.Appendices;
                    return (rawResult, aiStructured);
                }

                _logger?.LogWarning(
                    "AI two-phase extraction produced no steps for document {DocumentId}; falling back to regex extraction.",
                    documentId);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger?.LogError(ex, "AI two-phase extraction failed for document {DocumentId}; falling back to regex extraction.", documentId);
            }
        }

        var structured = TransformToProcessStructure(
            rawResult,
            pdfDocument,
            fileName,
            documentId,
            providedProcessName,
            processDescription,
            sourceStoragePath);

        return (rawResult, structured);
    }

    /// <summary>
    /// Two-phase AI extraction: (1) one call over the whole document's text to get process metadata +
    /// the chapter index with page ranges, then (2) one call PER chapter — that chapter's own text plus
    /// any real images from its page range, with vision — to get that chapter's ordered steps with
    /// verbatim sourceContent (image descriptions folded in where relevant).
    /// </summary>
    private async Task<ProcessDocumentStructure?> ExtractStructureWithAiTwoPhaseAsync(
        byte[] pdfBytes,
        RawDocumentExtractionResult rawResult,
        string documentId,
        string? providedProcessName,
        string? processDescription,
        string fileName,
        string sourceStoragePath,
        CancellationToken cancellationToken,
        string? organizationId = null)
    {
        if (_indexAgent is null || _chapterAgent is null) return null;

        var stopwatch = System.Diagnostics.Stopwatch.StartNew();

        // ---- Phase A: whole-document index (metadata + chapters + page ranges) ----
        var indexSb = new StringBuilder();
        indexSb.AppendLine("Read the ENTIRE document below and return its process-level metadata plus its Chapter index, following your instructions (no steps in this call):");
        indexSb.AppendLine($"File Name: {fileName}");
        if (!string.IsNullOrWhiteSpace(providedProcessName)) indexSb.AppendLine($"Suggested Process Name: {providedProcessName}");
        if (!string.IsNullOrWhiteSpace(processDescription)) indexSb.AppendLine($"Suggested Description: {processDescription}");
        indexSb.AppendLine("\n=== EXTRACTED DOCUMENT CONTENT (PAGE BY PAGE) ===");
        foreach (var p in rawResult.Paragraphs)
        {
            if (!string.IsNullOrWhiteSpace(p.Content))
            {
                indexSb.AppendLine($"[Page {p.PageNumber}] {p.Content}");
            }
        }
        indexSb.AppendLine("=== END OF CONTENT ===");

        ProcessStructureAiResponse? indexResult;
        try
        {
            var indexResponse = await _indexAgent.RunAsync<ProcessStructureAiResponse>(indexSb.ToString(), cancellationToken: cancellationToken);
            indexResult = indexResponse.Result;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger?.LogError(ex, "AI document index extraction failed for document {DocumentId}", documentId);
            return null;
        }

        if (indexResult == null || indexResult.Chapters.Count == 0) return null;

        var procName = !string.IsNullOrWhiteSpace(providedProcessName) ? providedProcessName
                     : (!string.IsNullOrWhiteSpace(indexResult.ProcessName) ? indexResult.ProcessName : Path.GetFileNameWithoutExtension(fileName));
        var processCode = !string.IsNullOrWhiteSpace(indexResult.ProcessCode) ? indexResult.ProcessCode.Trim().ToUpperInvariant() : DeriveProcessCode(procName);

        // Real embedded images per page (diagrams/screenshots/forms), reused for vision context in each
        // chapter's step-extraction call. Best-effort only — a failure here must never block text extraction.
        List<PdfTextExtractor.PageExtractionResult> pageImages = [];
        try
        {
            using var imgStream = new MemoryStream(pdfBytes);
            pageImages = PdfTextExtractor.ExtractPagesWithImages(imgStream);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger?.LogWarning(ex, "Best-effort image extraction for chapter vision context failed for document {DocumentId}.", documentId);
        }

        var lastPage = rawResult.PageCount > 0 ? rawResult.PageCount : rawResult.Paragraphs.Count > 0 ? rawResult.Paragraphs.Max(p => p.PageNumber) : 1;
        var chapters = new List<ProcessChapter>();
        int stepCounter = 1;
        int previousChapterEndPage = 0;

        // ---- Phase A2: one call per chapter (text + vision) ----
        foreach (var chAi in indexResult.Chapters)
        {
            var chapterNumber = string.IsNullOrWhiteSpace(chAi.ChapterNumber) ? (chapters.Count + 1).ToString() : chAi.ChapterNumber;
            var ch = new ProcessChapter
            {
                ChapterId = $"ch-{chapters.Count + 1}",
                ChapterNumber = chapterNumber,
                Title = !string.IsNullOrWhiteSpace(chAi.Title) ? chAi.Title : $"Fase {chapters.Count + 1}",
                Description = chAi.Description ?? string.Empty,
                Steps = []
            };

            var startPage = chAi.StartPage > 0 ? chAi.StartPage : 1;
            var endPage = chAi.EndPage >= startPage ? chAi.EndPage : lastPage;

            // The whole-document index call occasionally produces chapters whose page ranges overlap a
            // prior chapter's range by more than the intentional 1-page continuation overlap (e.g. it
            // re-detects the same section under a slightly different title). If left unclamped, the later
            // chapter's own call would re-read pages already fully owned by an earlier chapter and emit
            // duplicate steps for content that chapter already extracted. Chapters must own strictly
            // increasing, non-overlapping page ranges; only the ±1 page continuation overlap added inside
            // ExtractChapterStepsAsync is allowed to see a neighboring chapter's edge page.
            if (startPage <= previousChapterEndPage)
            {
                startPage = previousChapterEndPage + 1;
            }
            if (endPage < startPage)
            {
                endPage = startPage;
            }
            previousChapterEndPage = endPage;

            var chapterStepDtos = await ExtractChapterStepsAsync(
                rawResult, pageImages, ch, startPage, endPage, documentId, cancellationToken);

            int stepIndexInChapter = 1;
            foreach (var stAi in chapterStepDtos)
            {
                var stepCode = !string.IsNullOrWhiteSpace(stAi.StepCode)
                    ? stAi.StepCode
                    : $"{chapterNumber.PadLeft(2, '0')}-{stepIndexInChapter:D2}";

                var step = new ProcessStep
                {
                    StepId = $"step-{stepCounter}",
                    StepCode = stepCode,
                    StepNumber = !string.IsNullOrWhiteSpace(stAi.StepNumber) ? stAi.StepNumber : stepCounter.ToString(),
                    StepName = stAi.StepName,
                    SourceContent = stAi.SourceContent ?? string.Empty,
                    SourcePages = stAi.SourcePage > 0 ? [stAi.SourcePage] : [startPage]
                };
                // Deep analytical fields (roles, systems, trigger, business rules, exceptions, activities, etc.)
                // are intentionally left at their default/empty values here. They are populated later, one
                // step at a time, by IStepBusinessRequirementsAnalyzer using step.SourceContent as input.

                // Real embedded images from this step's own page(s) — same raster bytes already sent to
                // the chapter agent as vision context above, now kept on the step itself (never AI-generated,
                // capped per step) so the Review screen, the version-diff comparison, and later Studio Engram
                // generation can all show/reuse the actual source-document image (2026-11-16). Persisted to
                // the process's own Data Lake folder (same simple pattern as every other process-document
                // asset) via IProcessDocumentStorageService.UploadStepImageAsync — best-effort: a storage
                // failure keeps the embedded DataUrl working, just without a StoragePath.
                // The step's own reported page sometimes has no genuinely-embedded image while a
                // neighboring page within the SAME chapter does (e.g. the AI step-splitter
                // attributes "Create a New Lead" to page 2's instructions but the actual
                // SalesRep form screenshot is embedded on page 3) — search the whole chapter's
                // page range, not just the step's own page. The whole-page vector-drawing
                // rasterization fallback (IsFullPageRasterFallback — a screenshot of the whole
                // page mixing in surrounding body text) is NEVER shown to the user; only
                // genuinely-embedded images are used here (2026-11-16).
                const int MaxImagesPerStep = 3;
                var stepImageCandidates = pageImages
                    .Where(pg => pg.PageNumber >= startPage && pg.PageNumber <= endPage)
                    .SelectMany(pg => pg.Images.Select(img => (pg.PageNumber, img)))
                    .Where(x => !x.img.IsFullPageRasterFallback)
                    .Take(MaxImagesPerStep)
                    .ToList();

                step.StepImages = [];
                var stepImageIndex = 0;
                foreach (var (pageNumber, img) in stepImageCandidates)
                {
                    var extension = img.ContentType == "image/jpeg" ? "jpg" : "png";
                    var stepImage = new ProcessStepImage
                    {
                        SourcePage = pageNumber,
                        ContentType = img.ContentType,
                        DataUrl = $"data:{img.ContentType};base64,{Convert.ToBase64String(img.Bytes)}"
                    };

                    if (_storageService is not null && !string.IsNullOrWhiteSpace(organizationId))
                    {
                        try
                        {
                            await using var imgStream = new MemoryStream(img.Bytes);
                            stepImage.StoragePath = await _storageService.UploadStepImageAsync(
                                organizationId,
                                documentId,
                                $"step-{stepCounter}-{stepImageIndex}.{extension}",
                                imgStream,
                                img.ContentType,
                                cancellationToken);
                        }
                        catch (Exception ex) when (ex is not OperationCanceledException)
                        {
                            _logger?.LogWarning(ex, "Failed to upload step image to Data Lake for document {DocumentId}, step {StepId}", documentId, step.StepId);
                        }
                    }

                    step.StepImages.Add(stepImage);
                    stepImageIndex++;
                }

                stepCounter++;
                stepIndexInChapter++;
                ch.Steps.Add(step);
            }

            chapters.Add(ch);
        }

        stopwatch.Stop();
        _logger?.LogInformation(
            "AI two-phase extraction derived {Chapters} chapters and {Steps} steps for document {DocumentId} in {Ms}ms",
            chapters.Count,
            stepCounter - 1,
            documentId,
            stopwatch.ElapsedMilliseconds);

        return new ProcessDocumentStructure
        {
            DocumentId = documentId,
            ProcessName = procName,
            ProcessCode = processCode,
            DocumentTitle = procName,
            ExecutiveSummary = indexResult.ExecutiveSummary ?? string.Empty,
            Purpose = indexResult.Purpose ?? (!string.IsNullOrWhiteSpace(indexResult.Description) ? indexResult.Description : string.Empty),
            ProcessOwner = indexResult.ProcessOwner ?? string.Empty,
            Trigger = indexResult.Trigger ?? string.Empty,
            Scope = indexResult.Scope ?? string.Empty,
            Inputs = indexResult.Inputs ?? [],
            FinalOutput = indexResult.FinalOutput ?? string.Empty,
            ParticipatingRoles = indexResult.ParticipatingRoles ?? [],
            SystemsUsed = indexResult.SystemsUsed ?? [],
            ApplicablePolicies = indexResult.ApplicablePolicies ?? [],
            Metrics = indexResult.Metrics ?? [],
            Version = string.IsNullOrWhiteSpace(indexResult.Version) ? "1.0" : indexResult.Version,
            Status = string.IsNullOrWhiteSpace(indexResult.Status) ? "Draft" : indexResult.Status,
            PageCount = rawResult.PageCount,
            EstimatedTokenCount = rawResult.Content.Length / 4,
            UploadedAtUtc = DateTime.UtcNow,
            SourceFile = new SourceFileInfo
            {
                FileName = fileName,
                StoragePath = sourceStoragePath,
                ContentType = "application/pdf"
            },
            Chapters = chapters,
            Tables = [],
            Appendices = [],
            Warnings = [],
            ProcessingStatus = "completed"
        };
    }

    /// <summary>Extracts one chapter's own ordered steps: its verbatim text (sliced from the whole
    /// document by the chapter's page range) plus any real embedded images from that same page range,
    /// sent together to <see cref="_chapterAgent"/> so it can describe diagrams/screenshots it sees and
    /// fold that description into the right step's sourceContent. Caps images per call (matching the
    /// project's existing "best-effort, capped" image-to-LLM convention) to keep token/cost bounded.</summary>
    private async Task<List<ProcessStepAiDto>> ExtractChapterStepsAsync(
        RawDocumentExtractionResult rawResult,
        List<PdfTextExtractor.PageExtractionResult> pageImages,
        ProcessChapter chapter,
        int startPage,
        int endPage,
        string documentId,
        CancellationToken cancellationToken)
    {
        const int MaxImagesPerChapterCall = 6;

        var chapterText = new StringBuilder();
        chapterText.AppendLine($"Chapter {chapter.ChapterNumber}: {chapter.Title}");
        if (!string.IsNullOrWhiteSpace(chapter.Description)) chapterText.AppendLine(chapter.Description);
        // Pull in a 1-page overlap on each side of the chapter's own page range. The whole-document index
        // call estimates chapter page boundaries from a quick read and sometimes mis-places the boundary
        // right in the middle of a step whose content continues onto the next/previous page (e.g. a step
        // header near a page's bottom with its body on the next page) — without the overlap, this call
        // would never see that continuation and would emit a truncated step. The instructions below tell
        // the model to use the extra pages only to complete straddling steps, not to claim the neighboring
        // chapter's own steps as its own.
        var contentStartPage = Math.Max(1, startPage - 1);
        var contentEndPage = endPage + 1;
        chapterText.AppendLine("\n=== CHAPTER CONTENT (PAGE BY PAGE) ===");
        chapterText.AppendLine($"This chapter's OWN page range is {startPage}-{endPage}. Pages outside that range (if shown below) are OVERLAP pages, included for ONE purpose only: to let you recover the rest of a step whose heading already appears on this chapter's own last page but whose body text got cut off by the page boundary. Hard rules: (1) A step belongs to this chapter ONLY if its heading (e.g. \"Step N. ...\") appears on a page within {startPage}-{endPage}. (2) If an overlap page contains its own new step heading, that heading belongs to a different chapter's own extraction call — do NOT output it, do NOT output any step whose heading starts on an overlap page, even if it looks related to this chapter's topic. (3) Use overlap-page text only to append to the body of a step already opened within {startPage}-{endPage}; never to create a new step entry.");
        foreach (var p in rawResult.Paragraphs.Where(p => p.PageNumber >= contentStartPage && p.PageNumber <= contentEndPage))
        {
            if (!string.IsNullOrWhiteSpace(p.Content))
            {
                chapterText.AppendLine($"[Page {p.PageNumber}] {p.Content}");
            }
        }
        chapterText.AppendLine("=== END OF CHAPTER CONTENT ===");
        chapterText.AppendLine("\nExtract this chapter's ordered list of steps now, following your instructions.");

        var contentParts = new List<AIContent> { new TextContent(chapterText.ToString()) };
        var imagesAttached = 0;
        foreach (var page in pageImages.Where(pg => pg.PageNumber >= contentStartPage && pg.PageNumber <= contentEndPage))
        {
            foreach (var img in page.Images)
            {
                if (imagesAttached >= MaxImagesPerChapterCall) break;
                contentParts.Add(new DataContent(img.Bytes, img.ContentType) { AdditionalProperties = new() { ["detail"] = "low" } });
                imagesAttached++;
            }
            if (imagesAttached >= MaxImagesPerChapterCall) break;
        }

        try
        {
            var message = new Microsoft.Extensions.AI.ChatMessage(ChatRole.User, contentParts);
            var response = await _chapterAgent!.RunAsync<ProcessChapterStepsAiResponse>(message, cancellationToken: cancellationToken);
            return response.Result?.Steps ?? [];
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger?.LogError(ex, "AI chapter step extraction failed for document {DocumentId}, chapter {ChapterNumber}", documentId, chapter.ChapterNumber);
            return [];
        }
    }

    /// <inheritdoc />
    public string ExtractFullDocumentText(byte[] pdfBytes, string documentId)
    {
        if (pdfBytes == null || pdfBytes.Length == 0)
        {
            return string.Empty;
        }

        using var memoryStream = new MemoryStream(pdfBytes);
        using var pdfDocument = PdfDocument.Open(memoryStream);
        return ExtractRawDocument(pdfDocument, documentId).Content;
    }

    private static RawDocumentExtractionResult ExtractRawDocument(PdfDocument pdfDocument, string documentId)
    {
        var raw = new RawDocumentExtractionResult
        {
            DocumentId = documentId,
            PageCount = pdfDocument.NumberOfPages
        };

        var fullContentBuilder = new StringBuilder();

        foreach (var page in pdfDocument.GetPages())
        {
            var pageNum = page.Number;
            var pageText = page.Text ?? string.Empty;

            // Extract lines: prefer splitting page.Text by newlines; if absent/single-line, group words by Y coordinate
            List<string> lines;
            var rawLines = pageText.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (rawLines.Length > 1)
            {
                lines = rawLines.ToList();
            }
            else
            {
                var words = page.GetWords().ToList();
                if (words.Count > 0)
                {
                    lines = words
                        .GroupBy(w => Math.Round(w.BoundingBox.Bottom / 4.0) * 4.0)
                        .OrderByDescending(g => g.Key)
                        .Select(g => string.Join(" ", g.OrderBy(w => w.BoundingBox.Left).Select(w => w.Text)).Trim())
                        .Where(l => !string.IsNullOrWhiteSpace(l))
                        .ToList();
                }
                else
                {
                    lines = rawLines.ToList();
                }
            }

            fullContentBuilder.AppendLine($"--- Page {pageNum} ---");
            foreach (var l in lines)
            {
                fullContentBuilder.AppendLine(l);
            }

            var inTableBlock = false;
            var currentTableLines = new List<string>();

            for (var i = 0; i < lines.Count; i++)
            {
                var line = lines[i];

                // Detect table rows (e.g. pipe delimited or tab/multiple column formatted)
                if (IsTableRow(line))
                {
                    inTableBlock = true;
                    currentTableLines.Add(line);
                    continue;
                }
                else if (inTableBlock)
                {
                    // End of table block
                    if (currentTableLines.Count >= 2)
                    {
                        var rawTable = ParseRawTable(currentTableLines, pageNum);
                        if (rawTable != null)
                        {
                            raw.Tables.Add(rawTable);
                        }
                    }
                    inTableBlock = false;
                    currentTableLines.Clear();
                }

                // Check for selection marks (checkboxes)
                var boxMatch = CheckboxBracketRegex().Match(line);
                if (boxMatch.Success)
                {
                    var isChecked = !string.IsNullOrWhiteSpace(boxMatch.Groups[1].Value);
                    raw.SelectionMarks.Add(new RawSelectionMark
                    {
                        State = isChecked ? "selected" : "unselected",
                        Label = boxMatch.Groups[2].Value.Trim(),
                        PageNumber = pageNum
                    });
                }
                else
                {
                    var symbolMatch = CheckboxSymbolRegex().Match(line);
                    if (symbolMatch.Success)
                    {
                        var isChecked = line.StartsWith('☑') || line.StartsWith('✓') || line.StartsWith('✔');
                        raw.SelectionMarks.Add(new RawSelectionMark
                        {
                            State = isChecked ? "selected" : "unselected",
                            Label = symbolMatch.Groups[1].Value.Trim(),
                            PageNumber = pageNum
                        });
                    }
                }

                // Check for bullet lists
                var bulletMatch = BulletListRegex().Match(line);
                if (bulletMatch.Success)
                {
                    raw.Lists.Add(new RawList
                    {
                        Items = [bulletMatch.Groups[1].Value.Trim()],
                        PageNumber = pageNum
                    });
                }

                // Paragraph role detection (heading vs regular paragraph)
                var isHeading = IsHeadingCandidate(line);
                var role = isHeading ? (i == 0 && pageNum == 1 ? "title" : "sectionHeading") : null;

                if (isHeading)
                {
                    raw.Headings.Add(new RawHeading
                    {
                        Level = DetermineHeadingLevel(line),
                        Text = line,
                        PageNumber = pageNum
                    });
                }

                raw.Paragraphs.Add(new RawParagraph
                {
                    Content = line,
                    Role = role,
                    PageNumber = pageNum
                });
            }

            if (inTableBlock && currentTableLines.Count >= 2)
            {
                var rawTable = ParseRawTable(currentTableLines, pageNum);
                if (rawTable != null)
                {
                    raw.Tables.Add(rawTable);
                }
            }
        }

        raw.Content = fullContentBuilder.ToString();
        return raw;
    }

    private static bool IsTableRow(string line)
    {
        if (string.IsNullOrWhiteSpace(line)) return false;

        // Pipe table format: "| Col1 | Col2 |"
        if (line.Contains('|') && line.Count(c => c == '|') >= 2)
        {
            // Ignore separator lines like "|---|---|"
            var withoutPipes = line.Replace("|", "").Replace("-", "").Replace(":", "").Trim();
            return withoutPipes.Length > 0 || line.Contains("---");
        }

        // Tab delimited or double/triple space separated tabular layout with at least 2 columns
        var parts = Regex.Split(line, @"\t+|\s{3,}");
        return parts.Length >= 2 && !line.StartsWith('#') && !line.StartsWith('*');
    }

    private static RawTable? ParseRawTable(List<string> lines, int pageNum)
    {
        var cleanedLines = lines.Where(l => !Regex.IsMatch(l, @"^[\s\|\-:]+$")).ToList();
        if (cleanedLines.Count == 0) return null;

        var rows = new List<List<string>>();
        foreach (var line in cleanedLines)
        {
            List<string> cells;
            if (line.Contains('|'))
            {
                cells = line.Split('|', StringSplitOptions.TrimEntries)
                    .Where((_, idx) => idx > 0 || !line.StartsWith('|'))
                    .Where(c => !string.IsNullOrEmpty(c))
                    .ToList();
            }
            else
            {
                cells = Regex.Split(line, @"\t+|\s{3,}")
                    .Select(c => c.Trim())
                    .Where(c => !string.IsNullOrEmpty(c))
                    .ToList();
            }

            if (cells.Count > 0)
            {
                rows.Add(cells);
            }
        }

        if (rows.Count == 0) return null;

        var headers = rows[0];
        var dataRows = rows.Skip(1).ToList();

        return new RawTable
        {
            PageNumber = pageNum,
            RowCount = rows.Count,
            ColumnCount = headers.Count,
            Headers = headers,
            Rows = dataRows
        };
    }

    private static bool IsHeadingCandidate(string line)
    {
        if (string.IsNullOrWhiteSpace(line) || line.Length > 150) return false;
        var clean = StripMarkdownAndDecorations(line);

        if (ChapterRegex().IsMatch(clean) ||
            ModuleRegex().IsMatch(clean) ||
            PhaseRegex().IsMatch(clean) ||
            ExplicitStepRegex().IsMatch(clean) ||
            AppendixRegex().IsMatch(clean) ||
            ObjectiveHeaderRegex().IsMatch(clean) ||
            ActivitiesHeaderRegex().IsMatch(clean) ||
            SkillsHeaderRegex().IsMatch(clean) ||
            DeliverablesHeaderRegex().IsMatch(clean) ||
            CompletionConditionHeaderRegex().IsMatch(clean))
        {
            return true;
        }

        if (line.StartsWith('#')) return true;

        // ALL CAPS heading candidate of reasonable length
        if (clean.Length >= 4 && clean == clean.ToUpperInvariant() && Regex.IsMatch(clean, @"[A-Z]"))
        {
            return true;
        }

        // Title prefix keywords
        if (Regex.IsMatch(clean, @"^(proceso|procedimiento|manual|gu[ií]a|instrucci[oó]n|politica|pol[ií]tica)[\s:\-]", RegexOptions.IgnoreCase))
        {
            return true;
        }

        return false;
    }

    private static int DetermineHeadingLevel(string line)
    {
        if (line.StartsWith("###")) return 3;
        if (line.StartsWith("##")) return 2;
        if (line.StartsWith('#')) return 1;

        if (ChapterRegex().IsMatch(line) || ModuleRegex().IsMatch(line)) return 1;
        if (PhaseRegex().IsMatch(line)) return 2;
        if (ExplicitStepRegex().IsMatch(line)) return 3;
        return 2;
    }

    private static ProcessDocumentStructure TransformToProcessStructure(
        RawDocumentExtractionResult raw,
        PdfDocument pdfDocument,
        string fileName,
        string documentId,
        string? providedProcessName,
        string? processDescription,
        string sourceStoragePath)
    {
        var warnings = new List<string>();

        // 1. Identify document title
        var detectedTitle = ExtractDocumentTitle(raw, pdfDocument);
        var documentTitle = !string.IsNullOrWhiteSpace(detectedTitle) ? detectedTitle : "Documento de Proceso";

        // Do not use the PDF filename as process name when document provides a clear title.
        string processName;
        if (!string.IsNullOrWhiteSpace(providedProcessName))
        {
            processName = providedProcessName.Trim();
        }
        else if (!string.IsNullOrWhiteSpace(detectedTitle))
        {
            processName = detectedTitle;
        }
        else
        {
            processName = Path.GetFileNameWithoutExtension(fileName);
            warnings.Add("No clear document title was detected in the document; used file name as process name fallback.");
        }

        // 2. Extract Tables
        var structuredTables = new List<ProcessTable>();
        var tableIdx = 1;
        foreach (var t in raw.Tables)
        {
            structuredTables.Add(new ProcessTable
            {
                TableId = $"tbl-{tableIdx++}",
                Title = t.Headers.Count > 0 ? string.Join(" | ", t.Headers.Take(2)) : $"Tabla p.{t.PageNumber}",
                Headers = t.Headers,
                Rows = t.Rows,
                SourcePage = t.PageNumber
            });
        }

        // 3. Process lines to identify Chapters, Modules, Phases, Steps, Substeps, Appendices
        var chapters = new List<ProcessChapter>();
        var appendices = new List<ProcessAppendix>();

        ProcessChapter? currentChapter = null;
        ProcessModule? currentModule = null;
        ProcessPhase? currentPhase = null;
        ProcessStep? currentStep = null;

        var allLinesWithPages = new List<(string Line, int Page)>();
        foreach (var p in raw.Paragraphs)
        {
            if (!string.IsNullOrWhiteSpace(p.Content))
            {
                allLinesWithPages.Add((p.Content, p.PageNumber));
            }
        }

        var totalStepsFound = 0;
        var hasClearProcessStructure = false;
        var currentSubSection = StepSubSectionState.None;
        string? pendingActivityNumber = null;
        string? pendingSkillName = null;

        for (var i = 0; i < allLinesWithPages.Count; i++)
        {
            var (rawLine, pageNum) = allLinesWithPages[i];
            if (string.IsNullOrWhiteSpace(rawLine)) continue;

            var cleanLine = StripMarkdownAndDecorations(rawLine);
            if (string.IsNullOrWhiteSpace(cleanLine)) continue;

            // Check Appendix
            var appendixMatch = AppendixRegex().Match(cleanLine);
            if (appendixMatch.Success)
            {
                currentSubSection = StepSubSectionState.None;
                currentStep = null;
                pendingActivityNumber = null;
                pendingSkillName = null;

                var appTitle = cleanLine.Trim();
                var appContentBuilder = new StringBuilder();
                var appPages = new HashSet<int> { pageNum };

                // Collect following lines until another top-level section
                while (i + 1 < allLinesWithPages.Count)
                {
                    var nextClean = StripMarkdownAndDecorations(allLinesWithPages[i + 1].Line);
                    if (ChapterRegex().IsMatch(nextClean) ||
                        ExplicitStepRegex().IsMatch(nextClean) ||
                        AppendixRegex().IsMatch(nextClean))
                    {
                        break;
                    }
                    i++;
                    appContentBuilder.AppendLine(allLinesWithPages[i].Line);
                    appPages.Add(allLinesWithPages[i].Page);
                }

                appendices.Add(new ProcessAppendix
                {
                    AppendixId = $"app-{appendices.Count + 1}",
                    Title = appTitle,
                    Content = appContentBuilder.ToString().Trim(),
                    SourcePages = appPages.OrderBy(p => p).ToList()
                });
                continue;
            }

            // Check Chapter
            var chapterMatch = ChapterRegex().Match(cleanLine);
            if (chapterMatch.Success)
            {
                hasClearProcessStructure = true;
                currentSubSection = StepSubSectionState.None;
                currentStep = null;
                pendingActivityNumber = null;
                pendingSkillName = null;

                currentChapter = new ProcessChapter
                {
                    ChapterId = $"ch-{chapters.Count + 1}",
                    ChapterNumber = chapterMatch.Groups[2].Value,
                    Title = string.IsNullOrWhiteSpace(chapterMatch.Groups[3].Value) ? cleanLine : chapterMatch.Groups[3].Value.Trim(),
                    Description = string.Empty
                };
                chapters.Add(currentChapter);
                currentModule = null;
                currentPhase = null;
                continue;
            }

            // Check Module
            var moduleMatch = ModuleRegex().Match(cleanLine);
            if (moduleMatch.Success)
            {
                hasClearProcessStructure = true;
                currentSubSection = StepSubSectionState.None;
                currentStep = null;
                pendingActivityNumber = null;
                pendingSkillName = null;

                if (currentChapter == null)
                {
                    currentChapter = CreateDefaultChapter(chapters.Count + 1);
                    chapters.Add(currentChapter);
                }

                currentModule = new ProcessModule
                {
                    ModuleId = $"mod-{currentChapter.Modules.Count + 1}",
                    ModuleNumber = moduleMatch.Groups[2].Value,
                    Title = string.IsNullOrWhiteSpace(moduleMatch.Groups[3].Value) ? cleanLine : moduleMatch.Groups[3].Value.Trim()
                };
                currentChapter.Modules.Add(currentModule);
                currentPhase = null;
                continue;
            }

            // Check Phase
            var phaseMatch = PhaseRegex().Match(cleanLine);
            if (phaseMatch.Success)
            {
                hasClearProcessStructure = true;
                currentSubSection = StepSubSectionState.None;
                currentStep = null;
                pendingActivityNumber = null;
                pendingSkillName = null;

                if (currentChapter == null)
                {
                    currentChapter = CreateDefaultChapter(chapters.Count + 1);
                    chapters.Add(currentChapter);
                }

                currentPhase = new ProcessPhase
                {
                    PhaseId = $"ph-{((currentModule?.Phases.Count ?? 0) + 1)}",
                    PhaseNumber = phaseMatch.Groups[2].Value,
                    Name = string.IsNullOrWhiteSpace(phaseMatch.Groups[3].Value) ? cleanLine : phaseMatch.Groups[3].Value.Trim()
                };

                if (currentModule != null)
                {
                    currentModule.Phases.Add(currentPhase);
                }
                continue;
            }

            // Check Step
            // Rule: "Do not interpret a numbered list as a process automatically unless the surrounding context supports it."
            var isExplicitStep = ExplicitStepRegex().Match(cleanLine);
            var isNumberedStepCandidate = isExplicitStep.Success
                ? false
                : (currentSubSection == StepSubSectionState.None && IsContextualProcessStep(cleanLine, allLinesWithPages, i));

            if (isExplicitStep.Success || isNumberedStepCandidate)
            {
                hasClearProcessStructure = true;
                currentSubSection = StepSubSectionState.None;
                pendingActivityNumber = null;
                pendingSkillName = null;

                if (currentChapter == null)
                {
                    currentChapter = CreateDefaultChapter(chapters.Count + 1);
                    chapters.Add(currentChapter);
                }

                totalStepsFound++;
                var stepNum = isExplicitStep.Success
                    ? isExplicitStep.Groups[3].Value
                    : (TopLevelNumberedRegex().Match(cleanLine).Groups[1].Value);
                var stepName = isExplicitStep.Success
                    ? (string.IsNullOrWhiteSpace(isExplicitStep.Groups[5].Value) ? cleanLine : isExplicitStep.Groups[5].Value.Trim())
                    : ExtractStepNameFromNumberedLine(cleanLine);

                currentStep = new ProcessStep
                {
                    StepId = $"step-{totalStepsFound}",
                    StepNumber = string.IsNullOrWhiteSpace(stepNum) ? totalStepsFound.ToString() : stepNum,
                    StepName = stepName,
                    SourcePages = [pageNum]
                };
                currentChapter.Steps.Add(currentStep);
                continue;
            }

            // If we are inside an active step, extract its substeps, objectives, activities, skills, deliverables, completion conditions, checklists
            if (currentStep != null)
            {
                // Always capture the step's own verbatim text here, regardless of which (if any) of the
                // specific sub-section parsers below also recognizes this line — otherwise documents that
                // don't use the exact "Objective:/Activities:/Skills:/..." headers this heuristic looks for
                // end up with an empty SourceContent and the Review Process Steps screen shows no text at all.
                currentStep.SourceContent = currentStep.SourceContent.Length == 0
                    ? cleanLine
                    : currentStep.SourceContent + "\n" + cleanLine;

                if (!currentStep.SourcePages.Contains(pageNum))
                {
                    currentStep.SourcePages.Add(pageNum);
                }

                // Check for Objectives
                var objMatch = ObjectiveHeaderRegex().Match(cleanLine);
                if (objMatch.Success)
                {
                    currentSubSection = StepSubSectionState.Objective;
                    pendingActivityNumber = null;
                    pendingSkillName = null;
                    var remainder = objMatch.Groups[objMatch.Groups.Count - 1].Value.Trim();
                    if (!string.IsNullOrWhiteSpace(remainder))
                    {
                        currentStep.Objective = remainder;
                    }
                    continue;
                }

                // Check for Required Activities
                var actMatch = ActivitiesHeaderRegex().Match(cleanLine);
                if (actMatch.Success)
                {
                    currentSubSection = StepSubSectionState.Activities;
                    pendingActivityNumber = null;
                    pendingSkillName = null;
                    var remainder = actMatch.Groups[actMatch.Groups.Count - 1].Value.Trim();
                    if (!string.IsNullOrWhiteSpace(remainder))
                    {
                        currentStep.RequiredActivities.Add(remainder);
                    }
                    continue;
                }

                // Check for Required Skills
                var skillMatch = SkillsHeaderRegex().Match(cleanLine);
                if (skillMatch.Success)
                {
                    currentSubSection = StepSubSectionState.Skills;
                    pendingActivityNumber = null;
                    pendingSkillName = null;
                    var remainder = skillMatch.Groups[skillMatch.Groups.Count - 1].Value.Trim();
                    if (!string.IsNullOrWhiteSpace(remainder))
                    {
                        var skills = remainder.Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                        currentStep.RequiredSkills.AddRange(skills);
                    }
                    continue;
                }

                // Check for Deliverables
                var delivMatch = DeliverablesHeaderRegex().Match(cleanLine);
                if (delivMatch.Success)
                {
                    currentSubSection = StepSubSectionState.Deliverables;
                    pendingActivityNumber = null;
                    pendingSkillName = null;
                    var remainder = delivMatch.Groups[delivMatch.Groups.Count - 1].Value.Trim();
                    if (!string.IsNullOrWhiteSpace(remainder))
                    {
                        var delivs = remainder.Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                        currentStep.Deliverables.AddRange(delivs);
                    }
                    continue;
                }

                // Check for Completion Condition
                var compMatch = CompletionConditionHeaderRegex().Match(cleanLine);
                if (compMatch.Success)
                {
                    currentSubSection = StepSubSectionState.CompletionCondition;
                    pendingActivityNumber = null;
                    pendingSkillName = null;
                    var remainder = compMatch.Groups[compMatch.Groups.Count - 1].Value.Trim();
                    if (!string.IsNullOrWhiteSpace(remainder))
                    {
                        currentStep.CompletionCondition = remainder;
                    }
                    continue;
                }

                // Check for Checklists: checkboxes [ ], [x], ☐, ☑
                var checkMatch = CheckboxBracketRegex().Match(cleanLine);
                if (checkMatch.Success)
                {
                    currentStep.Checklists.Add(checkMatch.Groups[2].Value.Trim());
                    continue;
                }
                var symCheckMatch = CheckboxSymbolRegex().Match(cleanLine);
                if (symCheckMatch.Success)
                {
                    currentStep.Checklists.Add(symCheckMatch.Groups[1].Value.Trim());
                    continue;
                }

                // Handle lines according to current sub-section state
                if (currentSubSection == StepSubSectionState.Objective)
                {
                    if (!IsHeadingCandidate(cleanLine))
                    {
                        if (string.IsNullOrWhiteSpace(currentStep.Objective))
                        {
                            currentStep.Objective = cleanLine;
                        }
                        else
                        {
                            currentStep.Objective += " " + cleanLine;
                        }
                        continue;
                    }
                }
                else if (currentSubSection == StepSubSectionState.Activities)
                {
                    var numItemMatch = TopLevelNumberedRegex().Match(cleanLine);
                    if (numItemMatch.Success)
                    {
                        var actText = numItemMatch.Groups[1].Value.Trim();
                        // In TopLevelNumberedRegex: group 1 is digits, group 2 is remainder text
                        var restText = numItemMatch.Groups.Count > 1 ? numItemMatch.Groups[numItemMatch.Groups.Count - 1].Value.Trim() : string.Empty;
                        if (!string.IsNullOrWhiteSpace(restText) && restText != actText)
                        {
                            currentStep.RequiredActivities.Add(restText);
                            pendingActivityNumber = null;
                        }
                        else
                        {
                            pendingActivityNumber = actText;
                        }
                        continue;
                    }

                    if (pendingActivityNumber != null)
                    {
                        currentStep.RequiredActivities.Add(cleanLine);
                        pendingActivityNumber = null;
                        continue;
                    }

                    var bullet = BulletListRegex().Match(cleanLine);
                    if (bullet.Success)
                    {
                        currentStep.RequiredActivities.Add(bullet.Groups[1].Value.Trim());
                        continue;
                    }

                    var subMatch = NumberedSubSectionRegex().Match(cleanLine);
                    if (subMatch.Success)
                    {
                        currentStep.Substeps.Add(new ProcessSubstep
                        {
                            SubstepId = $"{currentStep.StepId}-{currentStep.Substeps.Count + 1}",
                            SubstepNumber = $"{subMatch.Groups[1].Value}.{subMatch.Groups[2].Value}",
                            Name = subMatch.Groups[3].Value.Trim(),
                            Description = string.Empty
                        });
                        continue;
                    }

                    // Continuation of previous activity or plain text activity
                    if (!IsHeadingCandidate(cleanLine))
                    {
                        if (currentStep.RequiredActivities.Count > 0 && !cleanLine.EndsWith('.'))
                        {
                            currentStep.RequiredActivities[^1] += " " + cleanLine;
                        }
                        else
                        {
                            currentStep.RequiredActivities.Add(cleanLine);
                        }
                        continue;
                    }
                }
                else if (currentSubSection == StepSubSectionState.Skills)
                {
                    // Ignore common table header titles
                    if (Regex.IsMatch(cleanLine, @"^(skill|what\s+the\s+[a-z\s]+\s+must\s+be\s+able\s+to\s+do|habilidad|competencia|descripci[oó]n)$", RegexOptions.IgnoreCase))
                    {
                        continue;
                    }

                    var bullet = BulletListRegex().Match(cleanLine);
                    var skillText = bullet.Success ? bullet.Groups[1].Value.Trim() : cleanLine;

                    var colonIdx = skillText.IndexOf(':');
                    var dashIdx = skillText.IndexOf('-');
                    var sepIdx = colonIdx > 0 ? colonIdx : dashIdx;

                    if (sepIdx > 0 && sepIdx < 45 && sepIdx < skillText.Length - 1)
                    {
                        currentStep.RequiredSkills.Add(skillText);
                        pendingSkillName = null;
                        continue;
                    }

                    if (pendingSkillName == null)
                    {
                        if (skillText.Length < 50 && !skillText.EndsWith('.'))
                        {
                            pendingSkillName = skillText;
                            continue;
                        }
                        else
                        {
                            currentStep.RequiredSkills.Add(skillText);
                            continue;
                        }
                    }
                    else
                    {
                        currentStep.RequiredSkills.Add($"{pendingSkillName}: {skillText}");
                        pendingSkillName = null;
                        continue;
                    }
                }
                else if (currentSubSection == StepSubSectionState.Deliverables)
                {
                    var bullet = BulletListRegex().Match(cleanLine);
                    var item = bullet.Success ? bullet.Groups[1].Value.Trim() : cleanLine;
                    if (!IsHeadingCandidate(cleanLine))
                    {
                        currentStep.Deliverables.Add(item);
                        continue;
                    }
                }
                else if (currentSubSection == StepSubSectionState.CompletionCondition)
                {
                    if (!IsHeadingCandidate(cleanLine))
                    {
                        if (string.IsNullOrWhiteSpace(currentStep.CompletionCondition))
                        {
                            currentStep.CompletionCondition = cleanLine;
                        }
                        else
                        {
                            currentStep.CompletionCondition += " " + cleanLine;
                        }
                        continue;
                    }
                }

                // If not in an active sub-section: Check for Substeps: e.g. "1.1", "Paso 1.a", "a)"
                var subMatchFallback = NumberedSubSectionRegex().Match(cleanLine);
                if (subMatchFallback.Success)
                {
                    currentStep.Substeps.Add(new ProcessSubstep
                    {
                        SubstepId = $"{currentStep.StepId}-{currentStep.Substeps.Count + 1}",
                        SubstepNumber = $"{subMatchFallback.Groups[1].Value}.{subMatchFallback.Groups[2].Value}",
                        Name = subMatchFallback.Groups[3].Value.Trim(),
                        Description = string.Empty
                    });
                    continue;
                }

                // Check for bullet items under step
                var bulletFallback = BulletListRegex().Match(cleanLine);
                if (bulletFallback.Success)
                {
                    var item = bulletFallback.Groups[1].Value.Trim();
                    if (currentStep.RequiredActivities.Count == 0 && currentStep.Substeps.Count == 0)
                    {
                        currentStep.RequiredActivities.Add(item);
                    }
                    else
                    {
                        currentStep.Substeps.Add(new ProcessSubstep
                        {
                            SubstepId = $"{currentStep.StepId}-{currentStep.Substeps.Count + 1}",
                            SubstepNumber = $"{currentStep.Substeps.Count + 1}",
                            Name = item,
                            Description = string.Empty
                        });
                    }
                    continue;
                }

                // General descriptive text under step: if no objective set yet, populate it
                if (string.IsNullOrWhiteSpace(currentStep.Objective) && cleanLine.Length > 20 && !IsHeadingCandidate(cleanLine))
                {
                    currentStep.Objective = cleanLine;
                    continue;
                }
            }
            else if (currentChapter != null && string.IsNullOrWhiteSpace(currentChapter.Description) && !IsHeadingCandidate(cleanLine))
            {
                currentChapter.Description = cleanLine;
            }
        }

        if (pendingSkillName != null && currentStep != null && !currentStep.RequiredSkills.Contains(pendingSkillName))
        {
            currentStep.RequiredSkills.Add(pendingSkillName);
        }

        // Attach relevant table content (skills, activities, deliverables) to steps on the same page
        foreach (var chapter in chapters)
        {
            foreach (var step in chapter.Steps)
            {
                var matchingTables = structuredTables
                    .Where(t => step.SourcePages.Contains(t.SourcePage))
                    .ToList();

                foreach (var table in matchingTables)
                {
                    var hasSkillHeader = table.Headers.Any(h => Regex.IsMatch(h, @"(skill|habilidad|competencia|capacidad)", RegexOptions.IgnoreCase));
                    if (hasSkillHeader)
                    {
                        foreach (var row in table.Rows)
                        {
                            if (row.Count >= 2 && !string.IsNullOrWhiteSpace(row[0]))
                            {
                                var skillText = $"{row[0].Trim()}: {row[1].Trim()}";
                                if (!step.RequiredSkills.Contains(skillText))
                                {
                                    step.RequiredSkills.Add(skillText);
                                }
                            }
                            else if (row.Count == 1 && !string.IsNullOrWhiteSpace(row[0]))
                            {
                                var skillText = row[0].Trim();
                                if (!step.RequiredSkills.Contains(skillText))
                                {
                                    step.RequiredSkills.Add(skillText);
                                }
                            }
                        }
                    }

                    var hasActivityHeader = table.Headers.Any(h => Regex.IsMatch(h, @"(activit|activid|task|tarea|acci[oó]n|action)", RegexOptions.IgnoreCase));
                    if (hasActivityHeader)
                    {
                        foreach (var row in table.Rows)
                        {
                            var actText = string.Join(" - ", row.Where(c => !string.IsNullOrWhiteSpace(c))).Trim();
                            if (!string.IsNullOrWhiteSpace(actText) && !step.RequiredActivities.Contains(actText))
                            {
                                step.RequiredActivities.Add(actText);
                            }
                        }
                    }

                    var hasDeliverableHeader = table.Headers.Any(h => Regex.IsMatch(h, @"(deliverable|entregable|resultado|producto|output|artefacto)", RegexOptions.IgnoreCase));
                    if (hasDeliverableHeader)
                    {
                        foreach (var row in table.Rows)
                        {
                            var delivText = string.Join(" - ", row.Where(c => !string.IsNullOrWhiteSpace(c))).Trim();
                            if (!string.IsNullOrWhiteSpace(delivText) && !step.Deliverables.Contains(delivText))
                            {
                                step.Deliverables.Add(delivText);
                            }
                        }
                    }
                }
            }
        }

        // Check if no clear process structure was found
        if (!hasClearProcessStructure || totalStepsFound == 0)
        {
            warnings.Add("El documento no presenta una estructura secuencial de proceso explícita (pasos/fases). Se extrajo el contenido como estructura general narrativa.");
            if (chapters.Count == 0)
            {
                var generalChapter = new ProcessChapter
                {
                    ChapterId = "ch-1",
                    ChapterNumber = "1",
                    Title = documentTitle,
                    Description = !string.IsNullOrWhiteSpace(processDescription) ? processDescription : "Contenido general del documento",
                    Steps = []
                };
                chapters.Add(generalChapter);
            }
        }

        return new ProcessDocumentStructure
        {
            DocumentId = documentId,
            ProcessName = processName,
            DocumentTitle = documentTitle,
            SourceFile = new SourceFileInfo
            {
                FileName = fileName,
                ContentType = "application/pdf",
                StoragePath = sourceStoragePath
            },
            Chapters = chapters,
            Tables = structuredTables,
            Appendices = appendices,
            Warnings = warnings,
            ProcessingStatus = "completed"
        };
    }

    private static string ExtractDocumentTitle(RawDocumentExtractionResult raw, PdfDocument pdfDocument)
    {
        // 1. Check first page for keywords like PROCESO DE ..., PROCEDIMIENTO PARA ..., MANUAL ..., POLICY ...
        var firstPageText = raw.Paragraphs
            .Where(p => p.PageNumber == 1)
            .Select(p => p.Content)
            .ToList();

        foreach (var line in firstPageText)
        {
            var clean = StripMarkdownAndDecorations(line);
            if (clean.StartsWith("Purpose:", StringComparison.OrdinalIgnoreCase) ||
                clean.StartsWith("Objetivo:", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (Regex.IsMatch(clean, @"^(proceso|procedimiento|manual|gu[ií]a|instrucci[oó]n|norma|pol[ií]tica|global\s+business|travel\s+policy|policy)\b", RegexOptions.IgnoreCase))
            {
                return CleanTitle(clean);
            }
        }

        // 2. Check first page paragraphs with title role (excluding "Purpose:" / "Objetivo:")
        var titleParagraph = raw.Paragraphs
            .FirstOrDefault(p => p.PageNumber == 1 && (p.Role == "title" || p.Role == "sectionHeading") && p.Content.Length > 3 && !p.Content.Trim().StartsWith("Purpose:", StringComparison.OrdinalIgnoreCase));

        if (titleParagraph != null && !titleParagraph.Content.StartsWith("---"))
        {
            return CleanTitle(titleParagraph.Content);
        }

        // 3. Fallback to first non-empty heading (excluding Purpose)
        var firstHeading = raw.Headings.FirstOrDefault(h => h.PageNumber == 1 && h.Text.Length > 3 && !h.Text.Trim().StartsWith("Purpose:", StringComparison.OrdinalIgnoreCase));
        if (firstHeading != null)
        {
            return CleanTitle(firstHeading.Text);
        }

        // 4. Try largest font words on first page using PdfPig
        try
        {
            var firstPage = pdfDocument.GetPage(1);
            var words = firstPage.GetWords().ToList();
            if (words.Count > 0)
            {
                var maxFontSize = words.Max(w => w.Letters.Count > 0 ? w.Letters.Max(l => l.PointSize) : w.BoundingBox.Height);
                var largeWords = words
                    .Where(w => {
                        var size = w.Letters.Count > 0 ? w.Letters.Max(l => l.PointSize) : w.BoundingBox.Height;
                        return Math.Abs(size - maxFontSize) < 1.0;
                    })
                    .OrderBy(w => w.BoundingBox.Left)
                    .Select(w => w.Text);

                var titleCandidate = string.Join(" ", largeWords).Trim();
                if (titleCandidate.Length >= 4 && titleCandidate.Length <= 120)
                {
                    return CleanTitle(titleCandidate);
                }
            }
        }
        catch
        {
            // Ignore PdfPig geometry errors and fall through
        }

        return string.Empty;
    }

    private static string StripMarkdownAndDecorations(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return string.Empty;
        var cleaned = text.Trim();
        cleaned = Regex.Replace(cleaned, @"^#{1,6}\s*", "");
        cleaned = Regex.Replace(cleaned, @"^(\*\*|\*|__|_)\s*", "");
        cleaned = Regex.Replace(cleaned, @"\s*(\*\*|\*|__|_)$", "");
        return cleaned.Trim();
    }

    private static string CleanTitle(string rawTitle)
    {
        var cleaned = StripMarkdownAndDecorations(rawTitle).Trim('#', ' ', '\t', '\r', '\n');
        cleaned = Regex.Replace(cleaned, @"^(t[ií]tulo|title|asunto|subject)[\s:\-]+", "", RegexOptions.IgnoreCase);
        return cleaned.Trim();
    }

    private static bool IsContextualProcessStep(string line, List<(string Line, int Page)> allLines, int currentIndex)
    {
        var clean = StripMarkdownAndDecorations(line);
        var match = TopLevelNumberedRegex().Match(clean);
        if (!match.Success) return false;

        var textAfterNumber = match.Groups.Count > 1 ? match.Groups[match.Groups.Count - 1].Value.Trim() : string.Empty;
        if (string.IsNullOrWhiteSpace(textAfterNumber)) return false;

        // Check if explicit step keyword is present
        if (Regex.IsMatch(textAfterNumber, @"^(paso|step|fase|etapa|tarea|task|secci[oó]n|section|pol[ií]tica|policy)\s*\d*", RegexOptions.IgnoreCase))
        {
            return true;
        }

        // Top-level numbered items (1. Title, 2. Title, 3. Title) in policy, SOP, and procedure manuals
        // represent the work steps/policies of the process if they are followed by bullets or descriptive text
        if (int.TryParse(match.Groups[1].Value, out var stepNumInt) && stepNumInt >= 1 && stepNumInt <= 50)
        {
            // Check next lines to see if it has content (bullets, descriptions) or if next numbered items follow
            if (currentIndex + 1 < allLines.Count)
            {
                var nextLine = StripMarkdownAndDecorations(allLines[currentIndex + 1].Line);
                if (BulletListRegex().IsMatch(nextLine) ||
                    CheckboxSymbolRegex().IsMatch(nextLine) ||
                    CheckboxBracketRegex().IsMatch(nextLine) ||
                    (nextLine.Length > 10 && !TopLevelNumberedRegex().IsMatch(nextLine)))
                {
                    return true;
                }
            }

            // Or if there is a sequence: e.g. 1. ... followed later by 2. ...
            for (var nextIdx = currentIndex + 1; nextIdx < Math.Min(allLines.Count, currentIndex + 15); nextIdx++)
            {
                var nextCandidate = StripMarkdownAndDecorations(allLines[nextIdx].Line);
                var nextMatch = TopLevelNumberedRegex().Match(nextCandidate);
                if (nextMatch.Success && int.TryParse(nextMatch.Groups[1].Value, out var nextInt) && nextInt == stepNumInt + 1)
                {
                    return true;
                }
            }
        }

        // Check surrounding context: was the previous heading/line a process section?
        // E.g., "PASOS DEL PROCESO", "FLUJO DE TRABAJO", "PROCEDIMIENTO", "ETAPAS", "POLICY", "MANUAL"
        for (var k = Math.Max(0, currentIndex - 5); k < currentIndex; k++)
        {
            var prevLine = StripMarkdownAndDecorations(allLines[k].Line);
            if (Regex.IsMatch(prevLine, @"(pasos|proceso|etapas|procedimiento|flujo|instrucciones|workflow|policy|policies|pol[ií]tica|manual|guide|guideline)", RegexOptions.IgnoreCase))
            {
                return true;
            }
        }

        // If line contains action verb in infinitive or imperative (Spanish/English) typical of process steps
        if (Regex.IsMatch(textAfterNumber, @"^(ingresar|validar|solicitar|revisar|aprobar|ejecutar|configurar|generar|enviar|guardar|notificar|crear|actualizar|enter|validate|submit|review|approve|execute|configure|generate|send|save|notify|create|update)\b", RegexOptions.IgnoreCase))
        {
            return true;
        }

        return false;
    }

    private static string ExtractStepNameFromNumberedLine(string line)
    {
        var clean = StripMarkdownAndDecorations(line);
        var match = TopLevelNumberedRegex().Match(clean);
        if (match.Success && match.Groups.Count > 1 && !string.IsNullOrWhiteSpace(match.Groups[match.Groups.Count - 1].Value))
        {
            return match.Groups[match.Groups.Count - 1].Value.Trim();
        }
        return clean;
    }

    private static ProcessChapter CreateDefaultChapter(int index)
    {
        return new ProcessChapter
        {
            ChapterId = $"ch-{index}",
            ChapterNumber = index.ToString(),
            Title = $"Capítulo {index}",
            Description = string.Empty
        };
    }

    /// <summary>Derives a stable 2-5 letter process code from a process name (e.g. "Customer Complaint Resolution" -&gt; "CCR").</summary>
    private static string DeriveProcessCode(string processName)
    {
        if (string.IsNullOrWhiteSpace(processName)) return "PRC";

        var words = processName
            .Split([' ', '-', '_', '/', '\\'], StringSplitOptions.RemoveEmptyEntries)
            .Where(w => w.Length > 1 || char.IsLetter(w[0]))
            .ToList();

        if (words.Count == 0) return "PRC";

        var code = words.Count > 1
            ? string.Concat(words.Take(5).Select(w => char.ToUpperInvariant(w[0])))
            : processName.Length >= 3 ? processName[..3].ToUpperInvariant() : processName.ToUpperInvariant();

        return code.Length >= 2 ? code : "PRC";
    }
}

public sealed class ProcessStructureAiResponse
{
    [JsonPropertyName("processName")]
    public string ProcessName { get; set; } = string.Empty;

    [JsonPropertyName("processCode")]
    public string ProcessCode { get; set; } = string.Empty;

    [JsonPropertyName("description")]
    public string Description { get; set; } = string.Empty;

    [JsonPropertyName("executiveSummary")]
    public string ExecutiveSummary { get; set; } = string.Empty;

    [JsonPropertyName("purpose")]
    public string Purpose { get; set; } = string.Empty;

    [JsonPropertyName("processOwner")]
    public string ProcessOwner { get; set; } = string.Empty;

    [JsonPropertyName("trigger")]
    public string Trigger { get; set; } = string.Empty;

    [JsonPropertyName("scope")]
    public string Scope { get; set; } = string.Empty;

    [JsonPropertyName("inputs")]
    public List<string> Inputs { get; set; } = [];

    [JsonPropertyName("finalOutput")]
    public string FinalOutput { get; set; } = string.Empty;

    [JsonPropertyName("participatingRoles")]
    public List<string> ParticipatingRoles { get; set; } = [];

    [JsonPropertyName("systemsUsed")]
    public List<string> SystemsUsed { get; set; } = [];

    [JsonPropertyName("applicablePolicies")]
    public List<string> ApplicablePolicies { get; set; } = [];

    [JsonPropertyName("metrics")]
    public List<string> Metrics { get; set; } = [];

    [JsonPropertyName("version")]
    public string Version { get; set; } = "1.0";

    [JsonPropertyName("status")]
    public string Status { get; set; } = "Draft";

    [JsonPropertyName("chapters")]
    public List<ProcessChapterAiDto> Chapters { get; set; } = [];
}

public sealed class ProcessChapterAiDto
{
    [JsonPropertyName("chapterNumber")]
    public string ChapterNumber { get; set; } = "1";

    [JsonPropertyName("title")]
    public string Title { get; set; } = string.Empty;

    [JsonPropertyName("description")]
    public string Description { get; set; } = string.Empty;

    /// <summary>Only populated by the Phase A index call; unused in the per-chapter steps call.</summary>
    [JsonPropertyName("startPage")]
    public int StartPage { get; set; }

    /// <summary>Only populated by the Phase A index call; unused in the per-chapter steps call.</summary>
    [JsonPropertyName("endPage")]
    public int EndPage { get; set; }

    [JsonPropertyName("steps")]
    public List<ProcessStepAiDto> Steps { get; set; } = [];
}

/// <summary>Response shape for the Phase A2 per-chapter steps call (<see cref="ProcessDocumentExtractionService.ExtractChapterStepsAsync"/>) —
/// just the ordered list of this one chapter's steps.</summary>
public sealed class ProcessChapterStepsAiResponse
{
    [JsonPropertyName("steps")]
    public List<ProcessStepAiDto> Steps { get; set; } = [];
}

/// <summary>
/// PHASE A index DTO — intentionally minimal. Deep analytical fields (roles, systems, trigger, business rules,
/// exceptions, activities, etc.) are NOT requested here; they are produced later, per step, by
/// <see cref="IStepBusinessRequirementsAnalyzer"/> using this step's own <see cref="SourceContent"/>.
/// </summary>
public sealed class ProcessStepAiDto
{
    [JsonPropertyName("stepCode")]
    public string StepCode { get; set; } = string.Empty;

    [JsonPropertyName("stepNumber")]
    public string StepNumber { get; set; } = string.Empty;

    [JsonPropertyName("stepName")]
    public string StepName { get; set; } = string.Empty;

    [JsonPropertyName("sourceContent")]
    public string SourceContent { get; set; } = string.Empty;

    [JsonPropertyName("sourcePage")]
    public int SourcePage { get; set; } = 1;
}

