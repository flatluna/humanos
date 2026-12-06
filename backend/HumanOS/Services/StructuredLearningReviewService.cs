using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using HumanOS.Agents.Studio;
using HumanOS.Data;
using HumanOS.Models.Capabilities.Studio;
using HumanOS.Storage;
using Microsoft.EntityFrameworkCore;

namespace HumanOS.Services;

/// <summary>
/// Structured Learning's "Edit mode" review service (2026-08-10) — mirrors
/// <see cref="BlueprintReviewService"/> (Graph's equivalent) exactly in
/// spirit: lets a reviewer tweak an already-generated section's step
/// Content or Deep Dive cards via a free-text instruction before the
/// document is published. Never touches a real student's progress (no
/// session/attempt state involved) — pre-publish review only, same as
/// Graph's own review tool. Deliberately simpler than Graph's version — no
/// illustration regeneration yet (plain text edits only).
/// </summary>
public sealed class StructuredLearningReviewService
{
    private readonly StructuredLearningStepEditorAgent _stepAgent;
    private readonly StructuredLearningExampleCardEditorAgent _cardAgent;
    private readonly GraphIllustrationImageService _imageService;
    private readonly CapabilityGraphIllustrationStorageService _illustrationStorage;
    private readonly AzureSpeechService _speechService;
    private readonly WebGroundingSearchService _webGroundingService;
    private readonly CapabilityEmbeddingService _embeddingService;
    private readonly StructuredLearningEntityExtractionService _entityExtraction;
    private readonly StructuredLearningConnectionExtractionService _connectionExtraction;
    private readonly StructuredLearningKnowledgeFactGenerationService _knowledgeFactGeneration;
    private readonly StructuredLearningGenerationUsageService _usageService;
    private readonly StructuredLearningPedagogyService _pedagogyService;
    private readonly HumanOS.Agents.Studio.StructuredLearningApplyYourKnowledgeAgent _ApplyYourKnowledgeAgent;

    public StructuredLearningReviewService(
        StructuredLearningStepEditorAgent stepAgent,
        StructuredLearningExampleCardEditorAgent cardAgent,
        GraphIllustrationImageService imageService,
        CapabilityGraphIllustrationStorageService illustrationStorage,
        AzureSpeechService speechService,
        WebGroundingSearchService webGroundingService,
        CapabilityEmbeddingService embeddingService,
        StructuredLearningEntityExtractionService entityExtraction,
        StructuredLearningConnectionExtractionService connectionExtraction,
        StructuredLearningKnowledgeFactGenerationService knowledgeFactGeneration,
        StructuredLearningGenerationUsageService usageService,
        StructuredLearningPedagogyService pedagogyService,
        HumanOS.Agents.Studio.StructuredLearningApplyYourKnowledgeAgent ApplyYourKnowledgeAgent)
    {
        _stepAgent = stepAgent;
        _cardAgent = cardAgent;
        _imageService = imageService;
        _illustrationStorage = illustrationStorage;
        _speechService = speechService;
        _webGroundingService = webGroundingService;
        _embeddingService = embeddingService;
        _entityExtraction = entityExtraction;
        _connectionExtraction = connectionExtraction;
        _knowledgeFactGeneration = knowledgeFactGeneration;
        _usageService = usageService;
        _pedagogyService = pedagogyService;
        _ApplyYourKnowledgeAgent = ApplyYourKnowledgeAgent;
    }

    public sealed class StepResult
    {
        public Guid StructuredLearningSectionStepId { get; set; }
        public StructuredLearningStepType StepType { get; set; }
        public string Content { get; set; } = string.Empty;
        public string? StepDataJson { get; set; }
        public bool IsHumanApproved { get; set; }
        public DateTime? HumanApprovedAtUtc { get; set; }
        public List<string> WebSearchCitations { get; set; } = [];
        public string? WebSearchSnippet { get; set; }
    }

    /// <summary>Applies a reviewer's free-text instruction to ONE step's
    /// Content — only valid for Hypothesis/Teaching/Production (DeepDive is
    /// edited card-by-card instead; Recall/Assessment have no static
    /// Content to edit — their questions are generated live). A fresh AI
    /// edit always resets any prior human sign-off — it needs its own
    /// review.</summary>
    public async Task<StepResult> EditStepContentAsync(
        HumanOsDbContext dbContext, Guid sectionId, StructuredLearningStepType stepType, string instruction, bool usePerplexitySearch = false, CancellationToken cancellationToken = default)
    {
        if (stepType is StructuredLearningStepType.DeepDive or StructuredLearningStepType.Recall or StructuredLearningStepType.Assessment)
        {
            throw new InvalidOperationException(
                $"StepType {stepType} has no static Content to edit this way — DeepDive is edited card-by-card, Recall/Assessment are generated live during practice.");
        }

        var section = await dbContext.StructuredLearningDocumentSections
            .Include(s => s.Steps)
            .FirstOrDefaultAsync(s => s.StructuredLearningDocumentSectionId == sectionId, cancellationToken)
            ?? throw new InvalidOperationException($"StructuredLearningDocumentSection {sectionId} not found.");

        var step = section.Steps.FirstOrDefault(s => s.StepType == stepType)
            ?? throw new InvalidOperationException($"Section {sectionId} has no {stepType} step.");

        string? perplexityFindings = null;
        List<string> citations = [];
        if (usePerplexitySearch)
        {
            if (!_webGroundingService.IsConfigured)
            {
                throw new InvalidOperationException("La búsqueda web (Azure AI Foundry Bing Grounding) no está configurada en local.settings.json. Verifica 'AzureAIFoundryProjectEndpoint', 'WebGroundingDeploymentName' y 'BingGroundingConnectionId'.");
            }

            try
            {
                var searchQuery = $"{section.ChapterTitle}: {section.SubchapterTitle}. {instruction}";
                var searchResult = await _webGroundingService.SearchAsync(searchQuery, cancellationToken);
                if (!string.IsNullOrWhiteSpace(searchResult.Answer))
                {
                    perplexityFindings = searchResult.Answer;
                    citations = searchResult.Citations;
                }
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException($"Error consultando Perplexity Search: {ex.Message}", ex);
            }
        }

        var prompt = BuildStepEditPrompt(section, stepType, step.Content, instruction, perplexityFindings);
        var editStopwatch = System.Diagnostics.Stopwatch.StartNew();
        var (result, editUsage) = await _stepAgent.EditStepWithUsageAsync(prompt, cancellationToken);
        editStopwatch.Stop();
        try
        {
            await _usageService.RecordAsync(
                section.StructuredLearningDocumentId, sectionId, "Edit", editUsage.AgentName, editUsage.ModelName,
                editUsage.InputTokens, editUsage.OutputTokens, editUsage.CachedInputTokens,
                editStopwatch.ElapsedMilliseconds, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Usage logging must never break the actual edit it measures.
        }

        step.Content = result.UpdatedContent;
        step.IsHumanApproved = false;
        step.HumanApprovedAtUtc = null;

        if (!string.IsNullOrWhiteSpace(result.IllustrationPrompt))
        {
            var purpose = stepType switch
            {
                StructuredLearningStepType.Hypothesis => StructuredLearningIllustrationPurpose.Hypothesis,
                StructuredLearningStepType.Teaching => StructuredLearningIllustrationPurpose.Teaching,
                _ => StructuredLearningIllustrationPurpose.Teaching
            };

            var newIllustrationId = await TryGenerateIllustrationAsync(
                dbContext, section, result.IllustrationPrompt, section.SubchapterTitle, cancellationToken, purpose);

            if (newIllustrationId is not null)
            {
                step.StepDataJson = JsonSerializer.Serialize(new { IllustrationId = newIllustrationId });
            }
        }

        // Regenerate and replace speech audio if Teaching content changed
        if (stepType == StructuredLearningStepType.Teaching)
        {
            await RegenerateTeachingAudioAsync(dbContext, section, step, citations, cancellationToken);
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        if (stepType == StructuredLearningStepType.Teaching)
        {
            await ResyncKnowledgeGraphAfterTeachingEditAsync(dbContext, section, step.Content, cancellationToken);
        }

        var finalResult = ToStepResult(step);
        finalResult.WebSearchCitations = citations;
        finalResult.WebSearchSnippet = perplexityFindings;
        return finalResult;
    }

    public sealed class SourceTextResult
    {
        public string Text { get; set; } = string.Empty;
        public int VersionNumber { get; set; }
        public StepResult? UpdatedTeachingStep { get; set; }
        /// <summary>EVERY step of this Engram after the full regeneration
        /// (Hypothesis/Teaching/DeepDive/Recall/Production/Assessment) —
        /// each one has a brand-new StructuredLearningSectionStepId (the
        /// old steps were deleted, not updated in place), so the caller
        /// must REPLACE its entire Steps array with this list rather than
        /// trying to patch individual steps by their old id.</summary>
        public List<StepResult> AllSteps { get; set; } = [];
        public List<string> WebSearchCitations { get; set; } = [];
    }

    public sealed class SourceTextVersionDto
    {
        public int VersionNumber { get; set; }
        public string Text { get; set; } = string.Empty;
        public string? Instruction { get; set; }
        public DateTime CreatedDate { get; set; }
    }

    /// <summary>One audit entry for a hand-edited step Content — see
    /// <see cref="Models.Capabilities.Studio.StructuredLearningSectionStepContentVersion"/>.</summary>
    public sealed class StepContentVersionDto
    {
        public int VersionNumber { get; set; }
        public string Content { get; set; } = string.Empty;
        public string? EditedByEmail { get; set; }
        public DateTime CreatedDate { get; set; }
    }

    /// <summary>One row of the unified "who changed what and when" audit
    /// trail for a section (2026-11-19) — merges, in a single
    /// chronological list, the 3 kinds of edits a reviewer can make from
    /// the "Edit source text with AI" box: (1) "SourceText" — the
    /// canonical source text itself changed (triggers a full Engram
    /// regeneration), (2) "Narration" — only the Teaching ("Learn") step's
    /// wording was reworded via a free-text instruction (no content/graph
    /// change), (3) "Image" — the Teaching step's illustration was
    /// regenerated from an image instruction. See
    /// <see cref="StructuredLearningReviewService.GetAuditTrailAsync"/>.</summary>
    public sealed class AuditTrailEntryDto
    {
        /// <summary>"SourceText", "Narration", or "Image".</summary>
        public string Type { get; set; } = string.Empty;
        /// <summary>This entry's own version number within its own type's
        /// history (e.g. SourceText version 2) — null for "Image" entries,
        /// which have no version-number concept of their own.</summary>
        public int? VersionNumber { get; set; }
        /// <summary>The version number immediately before this one, for
        /// the SAME type — null for version 0 (nothing before it) and for
        /// "Image" entries.</summary>
        public int? PreviousVersionNumber { get; set; }
        /// <summary>Who made this edit — null if unknown (e.g. rows saved
        /// before this field existed, or the original AI-generated
        /// version/image from the Engram's first build).</summary>
        public string? EditedByEmail { get; set; }
        /// <summary>The reviewer's free-text instruction/prompt that
        /// produced this entry — the source-text edit instruction for
        /// "SourceText", the narration instruction for "Narration", or the
        /// image instruction/final illustration prompt for "Image". Null
        /// for an original/version-0 row with no instruction behind it.</summary>
        public string? Instruction { get; set; }
        /// <summary>Short preview of the resulting text (SourceText/
        /// Narration) — always null for "Image" entries (see
        /// <see cref="StoragePath"/> instead).</summary>
        public string? TextPreview { get; set; }
        /// <summary>Blob path of the resulting illustration — only set for
        /// "Image" entries.</summary>
        public string? StoragePath { get; set; }
        public DateTime CreatedDate { get; set; }
    }

    /// <summary>Edits a section's own canonical SOURCE text (2026-11-11) —
    /// the verbatim text every pedagogical step is grounded in, shown
    /// read-only in Studio's "Original PDF/text for this Engram" panel —
    /// then fully REGENERATES this one Engram (Hypothesis/Teaching/
    /// DeepDive/Recall/Production/Assessment, illustrations, audio,
    /// Knowledge Graph/Facts) from the new text, exactly as if the Engram
    /// were brand new, driven by three independent reviewer inputs:
    /// <paramref name="newText"/> (the literal replacement for the source
    /// text itself — if omitted, the text is left as-is and only the
    /// instructions below steer the regeneration), <paramref name="instruction"/>
    /// (general guidance for the AI about this specific Engram, applied
    /// across every step), and <paramref name="imageInstruction"/>
    /// (guidance specifically for the illustration(s) this Engram
    /// generates, most importantly the Teaching/"Learn" step's image).
    /// Every edit to the source text is versioned (see
    /// <see cref="StructuredLearningSectionTextVersion"/>) — the original
    /// text is preserved forever as version 0, and only the source text
    /// itself is versioned (not the AI-derived Content/image/audio, which
    /// only ever keeps its latest generation).</summary>
    public async Task<SourceTextResult> EditSourceTextAsync(
        HumanOsDbContext dbContext, Guid sectionId, string? newText, string? instruction, string? imageInstruction,
        bool usePerplexitySearch = false, string? editedByEmail = null, CancellationToken cancellationToken = default,
        string? previewedTeachingContent = null, string? previewedIllustrationPrompt = null,
        string? previewedImageBase64 = null, string? previewedImageContentType = null,
        List<string>? previewedWebSearchCitations = null)
    {
        if (string.IsNullOrWhiteSpace(newText) && string.IsNullOrWhiteSpace(instruction) && string.IsNullOrWhiteSpace(imageInstruction))
        {
            throw new InvalidOperationException("Provide at least one of: new text, an AI instruction, or an image instruction.");
        }

        var section = await dbContext.StructuredLearningDocumentSections
            .Include(s => s.Steps)
            .FirstOrDefaultAsync(s => s.StructuredLearningDocumentSectionId == sectionId, cancellationToken)
            ?? throw new InvalidOperationException($"StructuredLearningDocumentSection {sectionId} not found.");

        var document = await dbContext.StructuredLearningDocuments
            .FirstOrDefaultAsync(d => d.StructuredLearningDocumentId == section.StructuredLearningDocumentId, cancellationToken)
            ?? throw new InvalidOperationException($"StructuredLearningDocument {section.StructuredLearningDocumentId} not found.");

        var oldText = section.Text;

        // Capture the ORIGINAL text as version 0 the first time this section's
        // source text is ever edited — never overwritten again afterwards.
        var hasAnyVersion = await dbContext.StructuredLearningSectionTextVersions
            .AnyAsync(v => v.StructuredLearningDocumentSectionId == sectionId, cancellationToken);
        if (!hasAnyVersion)
        {
            dbContext.StructuredLearningSectionTextVersions.Add(new StructuredLearningSectionTextVersion
            {
                StructuredLearningDocumentSectionId = sectionId,
                VersionNumber = 0,
                Text = oldText,
                Instruction = null,
                EditedByEmail = null,
                CreatedDate = section.CreatedDate == default ? DateTime.UtcNow : section.CreatedDate
            });
        }

        // The literal text itself only changes when the reviewer actually
        // supplied replacement text — a pure instruction/image-instruction
        // edit (no new text) still triggers a full regeneration, but
        // against the UNCHANGED source text, and does not create a new
        // source-text version (there's nothing new to version).
        var effectiveText = string.IsNullOrWhiteSpace(newText) ? oldText : newText;
        var textActuallyChanged = !string.IsNullOrWhiteSpace(newText) && newText != oldText;

        var nextVersionNumber = await dbContext.StructuredLearningSectionTextVersions
            .Where(v => v.StructuredLearningDocumentSectionId == sectionId)
            .Select(v => (int?)v.VersionNumber)
            .MaxAsync(cancellationToken) ?? 0;

        if (textActuallyChanged)
        {
            nextVersionNumber += 1;
            dbContext.StructuredLearningSectionTextVersions.Add(new StructuredLearningSectionTextVersion
            {
                StructuredLearningDocumentSectionId = sectionId,
                VersionNumber = nextVersionNumber,
                Text = effectiveText,
                Instruction = instruction,
                EditedByEmail = string.IsNullOrWhiteSpace(editedByEmail) ? null : editedByEmail,
                CreatedDate = DateTime.UtcNow
            });
            section.Text = effectiveText;
            section.TotalCharacters = effectiveText.Length;
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        // 2026-11-28: ANY edit (text, narration instruction, and/or image
        // instruction) now always runs the FULL "Restart this one Engram"
        // pipeline below — same as if the reviewer had used "Restart
        // engrams" scoped to just this Engram — so Hypothesis/DeepDive/
        // Recall/Production/Assessment/Knowledge Graph/Facts are always
        // rebuilt fresh using the course's own original defaults (language,
        // recall mode, narration mode, logo, etc.), never left stale. A
        // previous "narration-only" shortcut used to skip all of this when
        // the literal source text wasn't changed — removed because a
        // reviewer's narration/image instruction is still a real content
        // change that DeepDive/Recall/Assessment should reflect too.
        // See ApplyNarrationOnlyInstructionAsync for the now-unused lighter
        // path kept only for reference/potential reuse.

        // Re-extract the Knowledge Graph (entities/connections) and
        // Knowledge Facts from the (possibly just-updated) source text
        // BEFORE the full regeneration below — DeepDive, Hypothesis, and
        // Knowledge Facts grounding all read from these, so if the text
        // changed they must never be left stale/derived from the OLD
        // text. Mirrors ResyncKnowledgeGraphAfterTeachingEditAsync's same
        // "always resync, best-effort" behavior for Teaching-step edits.
        if (textActuallyChanged)
        {
            await ResyncKnowledgeGraphForSourceTextEditAsync(dbContext, section, effectiveText, cancellationToken);
        }

        // 1-based position of this section within the document's own
        // SortOrder sequence — RunAsync's fromEngramNumber/toEngramNumber
        // range filter is expressed in THESE positions, not raw SortOrder
        // values, so this must match exactly how StructuredLearningPedagogyService
        // computes it (see its own fromEngramNumber/toEngramNumber doc comment).
        var orderedSectionIds = await dbContext.StructuredLearningDocumentSections
            .Where(s => s.StructuredLearningDocumentId == section.StructuredLearningDocumentId)
            .OrderBy(s => s.SortOrder)
            .Select(s => s.StructuredLearningDocumentSectionId)
            .ToListAsync(cancellationToken);
        var engramPosition = orderedSectionIds.IndexOf(sectionId) + 1;
        if (engramPosition <= 0)
        {
            throw new InvalidOperationException($"Could not resolve Engram position for section {sectionId}.");
        }

        // 2026-11-12 fix: without an explicit override, RunAsync's own
        // "video frame fallback" (StructuredLearningPedagogyService.ProcessSectionAsync)
        // auto-applies Mode="EnhanceVideoFrame" whenever this section has ANY real
        // SourceDocument illustration — which just re-renders a higher-quality copy
        // of the SAME OLD frame/diagram and EARLY-RETURNS before ever touching the
        // designer's fresh, new-text-driven IllustrationPrompt. The professor-lecture
        // narration, however, IS built from that fresh IllustrationPrompt (designed
        // from the brand-new source text), so the two ended up completely
        // disconnected: the narration describing a diagram the actual image never
        // became (e.g. narrating "Hidden Layer 1/2" labels from the OLD diagram while
        // the new source text is entirely about the training loop's 7 steps).
        // Passing an explicit "AiGeneratedFromUpload" override here instead makes the
        // real source image ONLY a style/content reference for a brand NEW image the
        // designer generates straight from the (possibly just-edited) source text —
        // so the image is created FIRST, from the same text/instructions the
        // narration is about to be written from, keeping both in sync.
        // Prefer the lesson's CURRENT Teaching illustration (what the learner actually
        // sees today) as the reference image — not the raw original SourceDocument
        // page — so the regenerated image stays visually continuous with the lesson
        // as the reviewer knows it. Fall back to the SourceDocument page only if no
        // Teaching illustration exists yet (e.g. first-ever regeneration).
        SectionIllustrationOverride? illustrationOverride = null;
        var sourceFrame = await dbContext.StructuredLearningIllustrations
            .Where(i => i.StructuredLearningDocumentSectionId == sectionId
                && i.Purpose == StructuredLearningIllustrationPurpose.Teaching
                && !i.IsExcludedFromGeneration)
            .OrderByDescending(i => i.CreatedDate)
            .FirstOrDefaultAsync(cancellationToken)
            ?? await dbContext.StructuredLearningIllustrations
            .Where(i => i.StructuredLearningDocumentSectionId == sectionId
                && i.Purpose == StructuredLearningIllustrationPurpose.SourceDocument
                && !i.IsExcludedFromGeneration)
            .OrderBy(i => i.CreatedDate)
            .FirstOrDefaultAsync(cancellationToken);
        if (sourceFrame is not null)
        {
            try
            {
                var frameBytes = await _illustrationStorage.DownloadIllustrationBytesAsync(sourceFrame.StoragePath, cancellationToken);
                illustrationOverride = new SectionIllustrationOverride
                {
                    SectionId = sectionId,
                    Mode = "AiGeneratedFromUpload",
                    UploadedImageBytes = frameBytes.ToArray(),
                    UploadedImageContentType = "image/jpeg",
                    ReferenceImageUsageInstruction = imageInstruction,
                };
            }
            catch (Exception ex)
            {
                // Best-effort: fall through with no override — RunAsync's own
                // video-frame fallback (or plain AiGenerated) still applies.
                Console.Error.WriteLine($"[EditSourceTextAsync] DownloadIllustrationBytesAsync failed for {sourceFrame.StoragePath}: {ex}");
            }
        }

        // Full regeneration — runs the SAME pipeline used when the Engram
        // was first created (Hypothesis/Teaching/DeepDive/Recall/
        // Production/Assessment, illustrations, audio, and Knowledge Facts
        // re-derivation from the just-refreshed Knowledge Graph above),
        // scoped to just this one Engram via fromEngramNumber==toEngramNumber
        // ==its own position, forced to run even though it's already
        // Completed (forceRegenerateAll), grounded in the (possibly
        // just-updated) source text above, and steered by the reviewer's
        // general instruction and/or image instruction.
        // 2026-11-18 fix: a reviewer instruction that explicitly asks for a
        // different output language (e.g. "responde en español") must
        // actually change the language passed into the pipeline — the
        // designer agent's own "LANGUAGE HARD RULE" otherwise dominates any
        // contrary wording buried in a free-text instruction, so detecting
        // the request here and overriding languageCode is what makes it
        // reliably take effect (the prompt-side exception alone is not
        // enough to guarantee compliance).
        var engramLanguageCode = DetectRequestedLanguageOverride(instruction) ?? document.CourseLanguageCode ?? "en";

        await _pedagogyService.RunAsync(
            section.StructuredLearningDocumentId,
            engramLanguageCode,
            (_, _, _, _) => { },
            cancellationToken,
            forceRegenerateAll: true,
            usePerplexitySearch: usePerplexitySearch,
            fromEngramNumber: engramPosition,
            toEngramNumber: engramPosition,
            illustrationOverride: illustrationOverride,
            additionalInstruction: instruction,
            imageInstruction: imageInstruction);

        // 2026-11-28: when the reviewer already saw and approved a PREVIEW
        // of this exact edit's Teaching text/image, overwrite the just
        // -regenerated Teaching step's Content/illustration with that exact
        // preview verbatim — the full regen above still freshly rebuilds
        // Hypothesis/DeepDive/Recall/Production/Assessment/Knowledge Graph
        // from the (possibly unchanged) source text as intended, but the
        // Teaching text/image the reviewer actually reviewed must be what
        // ends up published, not a brand-new, independent generation of it.
        if (!string.IsNullOrWhiteSpace(previewedTeachingContent))
        {
            var trackedTeachingStep = await dbContext.StructuredLearningSectionSteps
                .FirstOrDefaultAsync(s => s.StructuredLearningDocumentSectionId == sectionId && s.StepType == StructuredLearningStepType.Teaching, cancellationToken);
            if (trackedTeachingStep is not null)
            {
                var hasAnyContentVersion = await dbContext.StructuredLearningSectionStepContentVersions
                    .AnyAsync(v => v.StructuredLearningSectionStepId == trackedTeachingStep.StructuredLearningSectionStepId, cancellationToken);
                if (!hasAnyContentVersion)
                {
                    dbContext.StructuredLearningSectionStepContentVersions.Add(new StructuredLearningSectionStepContentVersion
                    {
                        StructuredLearningSectionStepId = trackedTeachingStep.StructuredLearningSectionStepId,
                        VersionNumber = 0,
                        Content = trackedTeachingStep.Content,
                        Instruction = null,
                        EditedByEmail = null,
                        CreatedDate = trackedTeachingStep.CreatedDate == default ? DateTime.UtcNow : trackedTeachingStep.CreatedDate
                    });
                }
                var nextContentVersionNumber = (await dbContext.StructuredLearningSectionStepContentVersions
                    .Where(v => v.StructuredLearningSectionStepId == trackedTeachingStep.StructuredLearningSectionStepId)
                    .Select(v => (int?)v.VersionNumber)
                    .MaxAsync(cancellationToken) ?? 0) + 1;
                dbContext.StructuredLearningSectionStepContentVersions.Add(new StructuredLearningSectionStepContentVersion
                {
                    StructuredLearningSectionStepId = trackedTeachingStep.StructuredLearningSectionStepId,
                    VersionNumber = nextContentVersionNumber,
                    Content = previewedTeachingContent,
                    Instruction = instruction,
                    EditedByEmail = string.IsNullOrWhiteSpace(editedByEmail) ? null : editedByEmail,
                    CreatedDate = DateTime.UtcNow
                });

                trackedTeachingStep.Content = previewedTeachingContent;

                if (!string.IsNullOrWhiteSpace(previewedImageBase64))
                {
                    var newIllustrationId = await PersistPregeneratedIllustrationAsync(
                        dbContext, section, Convert.FromBase64String(previewedImageBase64), previewedIllustrationPrompt ?? string.Empty,
                        section.SubchapterTitle, StructuredLearningIllustrationPurpose.Teaching, editedByEmail, cancellationToken);
                    if (newIllustrationId is not null)
                    {
                        trackedTeachingStep.StepDataJson = JsonSerializer.Serialize(new { IllustrationId = newIllustrationId });
                    }
                }

                // Narration audio must always match whatever Teaching text
                // ends up published — regenerate it from the just-overwritten
                // (previewed) content, same "professor explaining the class"
                // narration voice used everywhere else.
                await RegenerateTeachingAudioAsync(dbContext, section, trackedTeachingStep, previewedWebSearchCitations, cancellationToken);

                await dbContext.SaveChangesAsync(cancellationToken);
            }
        }

        var regeneratedSection = await dbContext.StructuredLearningDocumentSections
            .Include(s => s.Steps)
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.StructuredLearningDocumentSectionId == sectionId, cancellationToken);
        var regeneratedTeachingStep = regeneratedSection?.Steps.FirstOrDefault(s => s.StepType == StructuredLearningStepType.Teaching);

        return new SourceTextResult
        {
            Text = regeneratedSection?.Text ?? effectiveText,
            VersionNumber = nextVersionNumber,
            UpdatedTeachingStep = regeneratedTeachingStep is null ? null : ToStepResult(regeneratedTeachingStep),
            AllSteps = regeneratedSection?.Steps.Select(ToStepResult).ToList() ?? [],
            WebSearchCitations = previewedWebSearchCitations ?? []
        };
    }

    /// <summary>The "no content change" branch of <see cref="EditSourceTextAsync"/>
    /// (2026-11-18) — the reviewer's source text was NOT replaced, so only
    /// the Teaching ("Learn") step's narration is reworded (grounded
    /// strictly in the unchanged source text, via the same narration-only
    /// guard rail as <see cref="BuildStepEditPrompt"/>) and its audio is
    /// regenerated. Every other step, and the Knowledge Graph/Facts, are
    /// left completely untouched — there is nothing new to re-derive them
    /// from.</summary>
    private async Task<SourceTextResult> ApplyNarrationOnlyInstructionAsync(
        HumanOsDbContext dbContext, StructuredLearningDocumentSection section, string? instruction, string? imageInstruction,
        bool usePerplexitySearch, int currentVersionNumber, string sourceText, string? editedByEmail, CancellationToken cancellationToken,
        string? previewedTeachingContent = null, string? previewedIllustrationPrompt = null,
        string? previewedImageBase64 = null, string? previewedImageContentType = null,
        List<string>? previewedWebSearchCitations = null)
    {
        // 2026-11-28: when the reviewer already saw and approved a PREVIEW
        // (via PreviewSourceTextEditAsync) of this exact edit, reuse that
        // preview's own Teaching text/image/citations verbatim instead of
        // calling the editor agent and image model AGAIN here — a second,
        // independent generation call almost never reproduces the exact same
        // wording/image the reviewer just reviewed and approved (both calls
        // are non-deterministic LLM/image-model calls), which is why
        // reviewers kept seeing the real result differ from the preview.
        var hasPreviewedContent = !string.IsNullOrWhiteSpace(previewedTeachingContent);

        var teachingStep = section.Steps.FirstOrDefault(s => s.StepType == StructuredLearningStepType.Teaching);
        if (teachingStep is null)
        {
            // No Teaching step yet to reword (e.g. Engram never generated) —
            // nothing to do, return the section exactly as it is.
            return new SourceTextResult
            {
                Text = sourceText,
                VersionNumber = currentVersionNumber,
                UpdatedTeachingStep = null,
                AllSteps = section.Steps.Select(ToStepResult).ToList(),
                WebSearchCitations = []
            };
        }

        EditStructuredLearningStepResponse result;
        List<string> citations;
        if (hasPreviewedContent)
        {
            // Reuse the exact preview result verbatim — no new agent call,
            // no new web search, so the Approve result matches what the
            // reviewer already reviewed.
            result = new EditStructuredLearningStepResponse
            {
                UpdatedContent = previewedTeachingContent!,
                IllustrationPrompt = previewedIllustrationPrompt
            };
            citations = previewedWebSearchCitations ?? [];
        }
        else
        {
            string? perplexityFindings = null;
            citations = [];
            if (usePerplexitySearch && !string.IsNullOrWhiteSpace(instruction) && _webGroundingService.IsConfigured)
            {
                try
                {
                    var searchQuery = $"{section.ChapterTitle}: {section.SubchapterTitle}. {instruction}";
                    var searchResult = await _webGroundingService.SearchAsync(searchQuery, cancellationToken);
                    if (!string.IsNullOrWhiteSpace(searchResult.Answer))
                    {
                        perplexityFindings = searchResult.Answer;
                        citations = searchResult.Citations;
                    }
                }
                catch (Exception)
                {
                    // Best-effort — a failed web search must never block the
                    // (much more important) narration reword below.
                }
            }

            // instruction may be null here if the reviewer only supplied an
            // imageInstruction — BuildStepEditPrompt still needs some guidance
            // text, so fall back to a no-op style instruction in that case.
            var effectiveInstruction = string.IsNullOrWhiteSpace(instruction)
                ? "Keep the narration exactly as it is — no style changes requested."
                : instruction;

            var prompt = BuildStepEditPrompt(section, StructuredLearningStepType.Teaching, teachingStep.Content, effectiveInstruction, perplexityFindings);
            var editStopwatch = System.Diagnostics.Stopwatch.StartNew();
            AgentTokenUsage editUsage;
            (result, editUsage) = await _stepAgent.EditStepWithUsageAsync(prompt, cancellationToken);
            editStopwatch.Stop();
            try
            {
                await _usageService.RecordAsync(
                    section.StructuredLearningDocumentId, section.StructuredLearningDocumentSectionId, "Edit", editUsage.AgentName, editUsage.ModelName,
                    editUsage.InputTokens, editUsage.OutputTokens, editUsage.CachedInputTokens,
                    editStopwatch.ElapsedMilliseconds, cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Usage logging must never break the actual edit it measures.
            }
        }

        // Capture the pre-edit Content as version 0 the first time this step's
        // narration is ever reworded via this path — never overwritten again
        // (2026-11-19 — unified audit trail; mirrors the lazy version-0
        // capture used for source text / manual edits).
        var hasAnyContentVersion = await dbContext.StructuredLearningSectionStepContentVersions
            .AnyAsync(v => v.StructuredLearningSectionStepId == teachingStep.StructuredLearningSectionStepId, cancellationToken);
        if (!hasAnyContentVersion)
        {
            dbContext.StructuredLearningSectionStepContentVersions.Add(new StructuredLearningSectionStepContentVersion
            {
                StructuredLearningSectionStepId = teachingStep.StructuredLearningSectionStepId,
                VersionNumber = 0,
                Content = teachingStep.Content,
                Instruction = null,
                EditedByEmail = null,
                CreatedDate = teachingStep.CreatedDate == default ? DateTime.UtcNow : teachingStep.CreatedDate
            });
        }

        var nextContentVersionNumber = await dbContext.StructuredLearningSectionStepContentVersions
            .Where(v => v.StructuredLearningSectionStepId == teachingStep.StructuredLearningSectionStepId)
            .Select(v => (int?)v.VersionNumber)
            .MaxAsync(cancellationToken) ?? 0;
        nextContentVersionNumber += 1;
        dbContext.StructuredLearningSectionStepContentVersions.Add(new StructuredLearningSectionStepContentVersion
        {
            StructuredLearningSectionStepId = teachingStep.StructuredLearningSectionStepId,
            VersionNumber = nextContentVersionNumber,
            Content = result.UpdatedContent,
            Instruction = instruction,
            EditedByEmail = string.IsNullOrWhiteSpace(editedByEmail) ? null : editedByEmail,
            CreatedDate = DateTime.UtcNow
        });

        teachingStep.Content = result.UpdatedContent;
        teachingStep.IsHumanApproved = false;
        teachingStep.HumanApprovedAtUtc = null;

        // Only touch the illustration if the reviewer actually asked for an
        // image change (or the narration reword itself suggested a new one)
        // — a pure narration tweak should not silently regenerate the image.
        if (!string.IsNullOrWhiteSpace(imageInstruction) && !string.IsNullOrWhiteSpace(result.IllustrationPrompt))
        {
            // Reuse the already-generated PREVIEW image bytes verbatim when
            // available — persist them as-is instead of calling the image
            // model a second time (which could produce a different image
            // than the one the reviewer already reviewed and approved).
            var newIllustrationId = !string.IsNullOrWhiteSpace(previewedImageBase64)
                ? await PersistPregeneratedIllustrationAsync(
                    dbContext, section, Convert.FromBase64String(previewedImageBase64), result.IllustrationPrompt,
                    section.SubchapterTitle, StructuredLearningIllustrationPurpose.Teaching, editedByEmail, cancellationToken)
                : await TryGenerateIllustrationAsync(
                    dbContext, section, result.IllustrationPrompt, section.SubchapterTitle, cancellationToken, StructuredLearningIllustrationPurpose.Teaching, editedByEmail);
            if (newIllustrationId is not null)
            {
                teachingStep.StepDataJson = JsonSerializer.Serialize(new { IllustrationId = newIllustrationId });
            }
        }

        await RegenerateTeachingAudioAsync(dbContext, section, teachingStep, citations, cancellationToken);

        await dbContext.SaveChangesAsync(cancellationToken);

        return new SourceTextResult
        {
            Text = sourceText,
            VersionNumber = currentVersionNumber,
            UpdatedTeachingStep = ToStepResult(teachingStep),
            AllSteps = section.Steps.Select(ToStepResult).ToList(),
            WebSearchCitations = citations
        };
    }

    /// <summary>Best-effort, keyword-based detection of an explicit
    /// language request inside a reviewer's free-text per-Engram AI
    /// instruction (e.g. "da la explicación en español", "respond in
    /// English"). Returns an ISO language code ("es"/"en"/"pt"/"fr") to
    /// override the course's own <see cref="StructuredLearningDocument.CourseLanguageCode"/>
    /// for this one Engram's regeneration, or null if no explicit language
    /// request was detected (the course's own language is then used, as
    /// before). This exists because the designer agent's own "LANGUAGE HARD
    /// RULE" otherwise dominates contrary wording buried in a free-text
    /// instruction — actually changing the languageCode parameter passed
    /// into the pipeline is what reliably makes the request take
    /// effect.</summary>
    /// <summary>Verbs/phrasings that signal an actual REQUEST to switch the
    /// output language, as opposed to the instruction merely mentioning a
    /// language in passing (e.g. "no cambies los términos en inglés" — a
    /// styling note about English terminology, not a request to regenerate
    /// everything in English). 2026-11-28 fix: the previous version did a
    /// bare substring match on "inglés"/"español"/etc. anywhere in the
    /// instruction, so ANY mention of a language name — even just
    /// describing the topic, e.g. a PLN lesson talking about "materiales en
    /// otros idiomas" — silently flipped the whole regeneration's language.
    /// Now a language keyword only counts if a directive verb appears
    /// within a few words of it, in either order.</summary>
    private static readonly string[] LanguageDirectiveVerbs =
    [
        "responde", "respond", "escribe", "write", "contesta", "answer", "genera", "regenera", "regenerate",
        "produce", "cambia", "cambialo", "cámbialo", "convierte", "traduce", "traducelo", "tradúcelo", "translate",
        "pon", "ponlo", "switch", "put", "quiero", "haz", "hazlo", "usa", "use",
    ];

    private static bool HasNearbyLanguageDirective(string normalizedText, params string[] languageTokens)
    {
        var words = normalizedText.Split([' ', '\n', '\r', '\t', '.', ',', ';', ':', '!', '¡', '¿', '?'], StringSplitOptions.RemoveEmptyEntries);
        for (var i = 0; i < words.Length; i++)
        {
            if (!languageTokens.Any(token => words[i].Contains(token)))
            {
                continue;
            }

            var windowStart = Math.Max(0, i - 4);
            var windowEnd = Math.Min(words.Length - 1, i + 4);
            for (var j = windowStart; j <= windowEnd; j++)
            {
                if (LanguageDirectiveVerbs.Any(verb => words[j].Contains(verb)))
                {
                    return true;
                }
            }
        }
        return false;
    }

    private static string? DetectRequestedLanguageOverride(string? instruction)
    {
        if (string.IsNullOrWhiteSpace(instruction))
        {
            return null;
        }

        var text = instruction.ToLowerInvariant();
        if (HasNearbyLanguageDirective(text, "español", "espanol", "castellano"))
        {
            return "es";
        }
        if (HasNearbyLanguageDirective(text, "ingles", "inglés", "english"))
        {
            return "en";
        }
        if (HasNearbyLanguageDirective(text, "portugues", "português", "portuguese"))
        {
            return "pt";
        }
        if (HasNearbyLanguageDirective(text, "frances", "français", "french"))
        {
            return "fr";
        }
        return null;
    }

    /// <summary>Fully deletes and re-extracts this section's Knowledge
    /// Graph (entities/connections) and Knowledge Facts from its NEW
    /// source text, before the full Engram regeneration reads from them —
    /// same rationale and best-effort semantics as
    /// <see cref="ResyncKnowledgeGraphAfterTeachingEditAsync"/> (a failure
    /// here must never undo the already-saved text edit; pedagogy
    /// generation gracefully falls back to Text-only grounding if this
    /// doesn't succeed).</summary>
    private async Task ResyncKnowledgeGraphForSourceTextEditAsync(
        HumanOsDbContext dbContext, StructuredLearningDocumentSection section, string newText, CancellationToken cancellationToken)
    {
        try
        {
            if (_embeddingService.IsConfigured)
            {
                section.Embedding = new Microsoft.Data.SqlTypes.SqlVector<float>(
                    await _embeddingService.GenerateEmbeddingAsync(newText, cancellationToken));
                await dbContext.SaveChangesAsync(cancellationToken);
            }

            if (_entityExtraction.IsConfigured)
            {
                await _entityExtraction.ExtractForSectionAsync(section.StructuredLearningDocumentSectionId, cancellationToken);
            }
            if (_connectionExtraction.IsConfigured)
            {
                await _connectionExtraction.ExtractForSectionAsync(section.StructuredLearningDocumentSectionId, cancellationToken);
            }
            if (_knowledgeFactGeneration.IsConfigured)
            {
                await _knowledgeFactGeneration.GenerateValidateAndPersistAsync(section.StructuredLearningDocumentSectionId, cancellationToken);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Best-effort — same graceful-skip rationale as ResyncKnowledgeGraphAfterTeachingEditAsync.
        }
    }

    /// <summary>Read-only list of every saved source-text version for this
    /// section, oldest (version 0, the original) first.</summary>
    public async Task<List<SourceTextVersionDto>> GetSourceTextVersionsAsync(
        HumanOsDbContext dbContext, Guid sectionId, CancellationToken cancellationToken = default)
    {
        return await dbContext.StructuredLearningSectionTextVersions
            .Where(v => v.StructuredLearningDocumentSectionId == sectionId)
            .OrderBy(v => v.VersionNumber)
            .Select(v => new SourceTextVersionDto
            {
                VersionNumber = v.VersionNumber,
                Text = v.Text,
                Instruction = v.Instruction,
                CreatedDate = v.CreatedDate
            })
            .ToListAsync(cancellationToken);
    }

    /// <summary>Read-only audit trail of every hand-edit ever made to a
    /// step's Content (who/when/previous text), oldest (version 0, the
    /// AI-generated text as of the first edit) first.</summary>
    public async Task<List<StepContentVersionDto>> GetStepContentVersionsAsync(
        HumanOsDbContext dbContext, Guid stepId, CancellationToken cancellationToken = default)
    {
        return await dbContext.StructuredLearningSectionStepContentVersions
            .Where(v => v.StructuredLearningSectionStepId == stepId)
            .OrderBy(v => v.VersionNumber)
            .Select(v => new StepContentVersionDto
            {
                VersionNumber = v.VersionNumber,
                Content = v.Content,
                EditedByEmail = v.EditedByEmail,
                CreatedDate = v.CreatedDate
            })
            .ToListAsync(cancellationToken);
    }

    /// <summary>Unified "who changed what and when" audit trail for a
    /// section (2026-11-19) — merges every <see cref="StructuredLearningSectionTextVersion"/>
    /// (source text edits), every <see cref="StructuredLearningSectionStepContentVersion"/>
    /// for the section's Teaching step (narration-only edits), and every
    /// <see cref="StructuredLearningIllustration"/> with Purpose=Teaching
    /// for the section (image edits) into one list, newest first. See
    /// <see cref="AuditTrailEntryDto"/> for the per-row shape.</summary>
    public async Task<List<AuditTrailEntryDto>> GetAuditTrailAsync(
        HumanOsDbContext dbContext, Guid sectionId, CancellationToken cancellationToken = default)
    {
        const int previewLength = 220;
        static string? Preview(string? text) =>
            string.IsNullOrEmpty(text) ? text : (text.Length <= previewLength ? text : text[..previewLength] + "…");

        var entries = new List<AuditTrailEntryDto>();

        var sourceTextVersions = await dbContext.StructuredLearningSectionTextVersions
            .Where(v => v.StructuredLearningDocumentSectionId == sectionId)
            .OrderBy(v => v.VersionNumber)
            .ToListAsync(cancellationToken);
        for (var i = 0; i < sourceTextVersions.Count; i++)
        {
            var v = sourceTextVersions[i];
            entries.Add(new AuditTrailEntryDto
            {
                Type = "SourceText",
                VersionNumber = v.VersionNumber,
                PreviousVersionNumber = i == 0 ? null : sourceTextVersions[i - 1].VersionNumber,
                EditedByEmail = v.EditedByEmail,
                Instruction = v.Instruction,
                TextPreview = Preview(v.Text),
                CreatedDate = v.CreatedDate
            });
        }

        var teachingStepId = await dbContext.StructuredLearningSectionSteps
            .Where(s => s.StructuredLearningDocumentSectionId == sectionId && s.StepType == StructuredLearningStepType.Teaching)
            .Select(s => (Guid?)s.StructuredLearningSectionStepId)
            .FirstOrDefaultAsync(cancellationToken);
        if (teachingStepId is not null)
        {
            var contentVersions = await dbContext.StructuredLearningSectionStepContentVersions
                .Where(v => v.StructuredLearningSectionStepId == teachingStepId)
                .OrderBy(v => v.VersionNumber)
                .ToListAsync(cancellationToken);
            for (var i = 0; i < contentVersions.Count; i++)
            {
                var v = contentVersions[i];
                entries.Add(new AuditTrailEntryDto
                {
                    Type = "Narration",
                    VersionNumber = v.VersionNumber,
                    PreviousVersionNumber = i == 0 ? null : contentVersions[i - 1].VersionNumber,
                    EditedByEmail = v.EditedByEmail,
                    Instruction = v.Instruction,
                    TextPreview = Preview(v.Content),
                    CreatedDate = v.CreatedDate
                });
            }
        }

        var illustrations = await dbContext.StructuredLearningIllustrations
            .Where(i => i.StructuredLearningDocumentSectionId == sectionId && i.Purpose == StructuredLearningIllustrationPurpose.Teaching)
            .OrderBy(i => i.CreatedDate)
            .ToListAsync(cancellationToken);
        foreach (var illustration in illustrations)
        {
            entries.Add(new AuditTrailEntryDto
            {
                Type = "Image",
                VersionNumber = null,
                PreviousVersionNumber = null,
                EditedByEmail = illustration.EditedByEmail,
                Instruction = illustration.Prompt,
                StoragePath = illustration.StoragePath,
                CreatedDate = illustration.CreatedDate
            });
        }

        return entries.OrderByDescending(e => e.CreatedDate).ToList();
    }

    /// <summary>Directly persists a reviewer's own hand-edited Content for
    /// ONE step — no AI call at all, and marks it as human-approved (the
    /// caller MUST have already obtained the reviewer's explicit
    /// confirmation that they read it and take responsibility for it,
    /// since the AI is not perfect and can alter or invent content). Same
    /// StepType restriction as <see cref="EditStepContentAsync"/>. Every
    /// edit is audited (who/when/previous text) — see
    /// <see cref="GetStepContentVersionsAsync"/> — currently only exposed
    /// in Studio's UI for the Teaching ("Learn") step.</summary>
    public async Task<StepResult> SetStepContentManuallyAsync(
        HumanOsDbContext dbContext, Guid sectionId, StructuredLearningStepType stepType, string content, string? editedByEmail, CancellationToken cancellationToken = default)
    {
        if (stepType is StructuredLearningStepType.DeepDive or StructuredLearningStepType.Recall or StructuredLearningStepType.Assessment)
        {
            throw new InvalidOperationException(
                $"StepType {stepType} has no static Content to edit this way — DeepDive is edited card-by-card, Recall/Assessment are generated live during practice.");
        }

        var section = await dbContext.StructuredLearningDocumentSections
            .Include(s => s.Steps)
            .FirstOrDefaultAsync(s => s.StructuredLearningDocumentSectionId == sectionId, cancellationToken)
            ?? throw new InvalidOperationException($"StructuredLearningDocumentSection {sectionId} not found.");

        var step = section.Steps.FirstOrDefault(s => s.StepType == stepType)
            ?? throw new InvalidOperationException($"Section {sectionId} has no {stepType} step.");

        // Capture the AI-generated text as version 0 the first time this
        // step's Content is ever hand-edited — never overwritten again.
        var hasAnyContentVersion = await dbContext.StructuredLearningSectionStepContentVersions
            .AnyAsync(v => v.StructuredLearningSectionStepId == step.StructuredLearningSectionStepId, cancellationToken);
        if (!hasAnyContentVersion)
        {
            dbContext.StructuredLearningSectionStepContentVersions.Add(new StructuredLearningSectionStepContentVersion
            {
                StructuredLearningSectionStepId = step.StructuredLearningSectionStepId,
                VersionNumber = 0,
                Content = step.Content,
                EditedByEmail = null,
                CreatedDate = step.CreatedDate == default ? DateTime.UtcNow : step.CreatedDate
            });
        }

        var nextContentVersionNumber = await dbContext.StructuredLearningSectionStepContentVersions
            .Where(v => v.StructuredLearningSectionStepId == step.StructuredLearningSectionStepId)
            .Select(v => (int?)v.VersionNumber)
            .MaxAsync(cancellationToken) ?? 0;
        nextContentVersionNumber += 1;
        dbContext.StructuredLearningSectionStepContentVersions.Add(new StructuredLearningSectionStepContentVersion
        {
            StructuredLearningSectionStepId = step.StructuredLearningSectionStepId,
            VersionNumber = nextContentVersionNumber,
            Content = content,
            EditedByEmail = string.IsNullOrWhiteSpace(editedByEmail) ? null : editedByEmail,
            CreatedDate = DateTime.UtcNow
        });

        step.Content = content;
        step.IsHumanApproved = true;
        step.HumanApprovedAtUtc = DateTime.UtcNow;

        // Regenerate and replace speech audio if Teaching content was edited manually
        if (stepType == StructuredLearningStepType.Teaching)
        {
            await RegenerateTeachingAudioAsync(dbContext, section, step, citations: null, cancellationToken);
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        // Deliberately does NOT call ResyncKnowledgeGraphAfterTeachingEditAsync here.
        // A manual Content edit is a narration/style tweak (tone, greeting, framing) on
        // top of text already generated from the section's real source document — it
        // must never overwrite section.Text (the canonical source used for embeddings /
        // Knowledge Graph / Knowledge Facts and for full Engram regeneration) with the
        // edited narration. If the user needs to add genuinely new factual information,
        // they should use the "AI instructions for this Engram" regeneration flow (or
        // edit the source text directly), which re-runs the full pipeline from the real
        // source and keeps the Knowledge Graph/Facts correctly in sync. This keeps manual
        // edits intentionally low-risk: they only affect what the student reads/hears.

        return ToStepResult(step);
    }

    /// <summary>Always runs after ANY Teaching edit (AI or manual) — no opt-in, per
    /// explicit product decision: leaving the Knowledge Graph/Facts derived from the OLD
    /// text would silently drift out of sync with what the section now actually teaches.
    /// Syncs the section's own canonical Text (source of truth for embeddings/Knowledge
    /// Graph/Knowledge Facts extraction) to the edited Teaching Content, then fully
    /// deletes and re-extracts entities/connections/facts for this section from it.
    /// Best-effort: a failure here must never undo the text/audio edit that already
    /// succeeded and was saved.</summary>
    private async Task ResyncKnowledgeGraphAfterTeachingEditAsync(
        HumanOsDbContext dbContext, StructuredLearningDocumentSection section, string newTeachingContent, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(newTeachingContent))
        {
            return;
        }

        try
        {
            section.Text = newTeachingContent;
            section.TotalCharacters = newTeachingContent.Length;
            if (_embeddingService.IsConfigured)
            {
                section.Embedding = new Microsoft.Data.SqlTypes.SqlVector<float>(
                    await _embeddingService.GenerateEmbeddingAsync(newTeachingContent, cancellationToken));
            }
            await dbContext.SaveChangesAsync(cancellationToken);

            if (_entityExtraction.IsConfigured)
            {
                await _entityExtraction.ExtractForSectionAsync(section.StructuredLearningDocumentSectionId, cancellationToken);
            }
            if (_connectionExtraction.IsConfigured)
            {
                await _connectionExtraction.ExtractForSectionAsync(section.StructuredLearningDocumentSectionId, cancellationToken);
            }
            if (_knowledgeFactGeneration.IsConfigured)
            {
                await _knowledgeFactGeneration.GenerateValidateAndPersistAsync(section.StructuredLearningDocumentSectionId, cancellationToken);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Best-effort — same graceful-skip rationale as StructuredLearningSectionAdditionService's own Knowledge Graph calls.
        }
    }

    private async Task RegenerateTeachingAudioAsync(
        HumanOsDbContext dbContext,
        StructuredLearningDocumentSection section,
        StructuredLearningSectionStep step,
        List<string>? citations,
        CancellationToken cancellationToken)
    {
        if (!_speechService.IsConfigured || !_illustrationStorage.IsConfigured || string.IsNullOrWhiteSpace(step.Content))
        {
            return;
        }

        try
        {
            // Detect language
            var padded = $" {step.Content.ToLowerInvariant()} ";
            string[] englishWords = [" the ", " and ", " you ", " is ", " to ", " your ", " with ", " that ", " this "];
            string[] spanishWords = [" el ", " la ", " de ", " que ", " los ", " las ", " para ", " con ", " es ", " tu "];
            var isEnglish = englishWords.Count(w => padded.Contains(w)) > spanishWords.Count(w => padded.Contains(w));
            var voiceName = isEnglish ? "en-US-AndrewNeural" : "es-MX-CecilioNeural";

            var audioBytes = await _speechService.SynthesizeAsync(step.Content, voiceName, cancellationToken);
            using var audioStream = new MemoryStream(audioBytes);

            var storagePath = await _illustrationStorage.UploadLectureAudioAsync(
                section.TenantId,
                section.StructuredLearningDocumentId,
                section.StructuredLearningDocumentSectionId,
                audioStream,
                contentType: "audio/mpeg",
                cancellationToken: cancellationToken);

            // Update StepDataJson with the speech storage path while preserving illustration id
            Guid? illustrationId = null;
            if (!string.IsNullOrWhiteSpace(step.StepDataJson))
            {
                try
                {
                    using var doc = JsonDocument.Parse(step.StepDataJson);
                    if (doc.RootElement.TryGetProperty("IllustrationId", out var prop) && prop.ValueKind == JsonValueKind.String)
                    {
                        if (Guid.TryParse(prop.GetString(), out var parsedId)) illustrationId = parsedId;
                    }
                }
                catch { }
            }

            step.StepDataJson = JsonSerializer.Serialize(new
            {
                IllustrationId = illustrationId,
                SpeechStoragePath = storagePath,
                WebSearchCitations = citations ?? []
            });
        }
        catch
        {
            // Best-effort: synthesis failure does not prevent saving text changes.
        }
    }

    public static StructuredLearningExampleCardDto CreateInstructionAlignedCard(string instruction)
    {
        var trimmed = (instruction ?? string.Empty).Trim();
        var normalized = Regex.Replace(trimmed, @"\s+", " ");
        var subject = string.IsNullOrWhiteSpace(normalized) ? "Lesson concept" : normalized.Trim('.', ' ', ';', ':');

        var title = BuildInstructionTitle(subject);
        var text = $"The requested scene is: {subject}. This card focuses on that exact idea and describes it directly.";
        var illustrationPrompt = $"A clear educational illustration of {subject}. Single focal scene, realistic learning setting, no text, no logo, no watermark, clean composition.";

        return new StructuredLearningExampleCardDto
        {
            Title = title,
            Text = text,
            Emoji = null,
            IllustrationPrompt = illustrationPrompt,
            IllustrationId = null
        };
    }

    private static EditStructuredLearningExampleCardResponse ToAgentResponse(StructuredLearningExampleCardDto card)
    {
        return new EditStructuredLearningExampleCardResponse
        {
            Title = card.Title,
            Text = card.Text,
            Emoji = card.Emoji,
            IllustrationPrompt = card.IllustrationPrompt
        };
    }

    public async Task<StepResult> EditExampleCardAsync(
        HumanOsDbContext dbContext, Guid sectionId, int cardIndex, string instruction, CancellationToken cancellationToken = default)
    {
        var (section, step, cards) = await LoadDeepDiveStepAsync(dbContext, sectionId, cancellationToken);
        if (cardIndex < 0 || cardIndex >= cards.Count)
        {
            throw new InvalidOperationException($"Card index {cardIndex} is out of range (this step has {cards.Count} cards).");
        }

        var current = cards[cardIndex];
        var directCard = ShouldUseDirectInstructionCard(instruction)
            ? CreateInstructionAlignedCard(instruction)
            : null;

        var result = directCard is not null
            ? ToAgentResponse(directCard)
            : await _cardAgent.EditCardAsync(BuildCardEditPrompt(section, cards, cardIndex, current, instruction), cancellationToken);

        var illustrationPrompt = string.IsNullOrWhiteSpace(result.IllustrationPrompt)
            ? BuildFallbackIllustrationPrompt(result.Title, result.Text)
            : result.IllustrationPrompt;

        var newIllustrationId = await TryGenerateIllustrationAsync(
            dbContext, section, illustrationPrompt, result.Title, cancellationToken);

        cards[cardIndex] = new StructuredLearningExampleCardDto
        {
            Title = result.Title,
            Text = result.Text,
            Emoji = result.Emoji,
            IllustrationPrompt = illustrationPrompt,
            IllustrationId = newIllustrationId ?? current.IllustrationId
        };

        step.StepDataJson = JsonSerializer.Serialize(cards);
        await dbContext.SaveChangesAsync(cancellationToken);

        return ToStepResult(step);
    }

    public async Task<StepResult> AddExampleCardAsync(
        HumanOsDbContext dbContext, Guid sectionId, string instruction, CancellationToken cancellationToken = default)
    {
        var (section, step, cards) = await LoadDeepDiveStepAsync(dbContext, sectionId, cancellationToken);

        var directCard = ShouldUseDirectInstructionCard(instruction)
            ? CreateInstructionAlignedCard(instruction)
            : null;

        var result = directCard is not null
            ? ToAgentResponse(directCard)
            : await _cardAgent.EditCardAsync(BuildCardEditPrompt(section, cards, cardIndex: null, current: null, instruction), cancellationToken);

        var illustrationPrompt = string.IsNullOrWhiteSpace(result.IllustrationPrompt)
            ? BuildFallbackIllustrationPrompt(result.Title, result.Text)
            : result.IllustrationPrompt;

        var newIllustrationId = await TryGenerateIllustrationAsync(
            dbContext, section, illustrationPrompt, result.Title, cancellationToken);

        cards.Add(new StructuredLearningExampleCardDto
        {
            Title = result.Title,
            Text = result.Text,
            Emoji = result.Emoji,
            IllustrationPrompt = illustrationPrompt,
            IllustrationId = newIllustrationId
        });

        step.StepDataJson = JsonSerializer.Serialize(cards);
        await dbContext.SaveChangesAsync(cancellationToken);

        return ToStepResult(step);
    }

    public async Task<StepResult> DeleteExampleCardAsync(
        HumanOsDbContext dbContext, Guid sectionId, int cardIndex, CancellationToken cancellationToken = default)
    {
        var (_, step, cards) = await LoadDeepDiveStepAsync(dbContext, sectionId, cancellationToken);
        if (cardIndex < 0 || cardIndex >= cards.Count)
        {
            throw new InvalidOperationException($"Card index {cardIndex} is out of range (this step has {cards.Count} cards).");
        }

        cards.RemoveAt(cardIndex);
        step.StepDataJson = JsonSerializer.Serialize(cards);
        await dbContext.SaveChangesAsync(cancellationToken);

        return ToStepResult(step);
    }

    private static async Task<(StructuredLearningDocumentSection Section, StructuredLearningSectionStep Step, List<StructuredLearningExampleCardDto> Cards)> LoadDeepDiveStepAsync(
        HumanOsDbContext dbContext, Guid sectionId, CancellationToken cancellationToken)
    {
        var section = await dbContext.StructuredLearningDocumentSections
            .Include(s => s.Steps)
            .FirstOrDefaultAsync(s => s.StructuredLearningDocumentSectionId == sectionId, cancellationToken)
            ?? throw new InvalidOperationException($"StructuredLearningDocumentSection {sectionId} not found.");

        var step = section.Steps.FirstOrDefault(s => s.StepType == StructuredLearningStepType.DeepDive)
            ?? throw new InvalidOperationException($"Section {sectionId} has no Deep Dive step.");

        var cards = string.IsNullOrWhiteSpace(step.StepDataJson)
            ? []
            : JsonSerializer.Deserialize<List<StructuredLearningExampleCardDto>>(step.StepDataJson) ?? [];

        return (section, step, cards);
    }

    /// <summary>Apply Your Knowledge's "Generate one problem" button (2026-11-30,
    /// revised to one-at-a-time per the professor's explicit approve/reject
    /// workflow) — the agent drafts ONE problem + solution + illustration,
    /// grounded in the Teaching step's own text plus the captions/prompts
    /// of its real images. The illustration is generated and persisted
    /// immediately (so the professor can actually see it to decide), but
    /// the card itself is NOT added to the step yet — the caller must call
    /// <see cref="ApproveApplyYourKnowledgeCardAsync"/> to keep it, or simply
    /// discard the response to reject it and try again. The optional
    /// <paramref name="additionalInstruction"/> is the professor's own
    /// free-text description of what this problem should be about (topic,
    /// angle, difficulty) — passed straight through to the agent, which can
    /// use it to steer the problem while still grounding it in the lesson
    /// text.</summary>
    public async Task<StructuredLearningApplyYourKnowledgeCardDto> PreviewApplyYourKnowledgeCardAsync(
        HumanOsDbContext dbContext, Guid sectionId, string languageCode, string? additionalInstruction = null, CancellationToken cancellationToken = default)
    {
        if (!_ApplyYourKnowledgeAgent.IsConfigured)
        {
            throw new InvalidOperationException("StructuredLearningApplyYourKnowledgeAgent is not configured (missing Azure OpenAI settings).");
        }

        var section = await dbContext.StructuredLearningDocumentSections
            .Include(s => s.Steps)
            .FirstOrDefaultAsync(s => s.StructuredLearningDocumentSectionId == sectionId, cancellationToken)
            ?? throw new InvalidOperationException($"StructuredLearningDocumentSection {sectionId} not found.");

        var teachingStep = section.Steps.FirstOrDefault(s => s.StepType == StructuredLearningStepType.Teaching)
            ?? throw new InvalidOperationException($"Section {sectionId} has no Teaching step to ground problems in.");

        var imageCaptions = await dbContext.StructuredLearningIllustrations
            .Where(i => i.StructuredLearningDocumentSectionId == sectionId
                && (i.Purpose == StructuredLearningIllustrationPurpose.Teaching || i.Purpose == StructuredLearningIllustrationPurpose.SourceDocument))
            .Select(i => i.Caption ?? i.Prompt)
            .Where(c => !string.IsNullOrWhiteSpace(c))
            .ToListAsync(cancellationToken);

        var designStopwatch = System.Diagnostics.Stopwatch.StartNew();
        var design = await _ApplyYourKnowledgeAgent.DesignAsync(
            section.ChapterTitle, section.SubchapterTitle, teachingStep.Content, imageCaptions, cardCount: 1, languageCode, cancellationToken, additionalInstruction);
        designStopwatch.Stop();
        try
        {
            await _usageService.RecordAsync(
                section.StructuredLearningDocumentId, sectionId, "Edit", design.TokenUsage.AgentName, design.TokenUsage.ModelName,
                design.TokenUsage.InputTokens, design.TokenUsage.OutputTokens, design.TokenUsage.CachedInputTokens,
                designStopwatch.ElapsedMilliseconds, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Usage logging must never break card generation itself.
        }

        if (design.Response.Cards is not { Count: > 0 })
        {
            throw new InvalidOperationException("The Apply Your Knowledge agent did not return a card.");
        }

        var c = design.Response.Cards[0];
        var illustrationId = string.IsNullOrWhiteSpace(c.IllustrationPrompt)
            ? null
            : await TryGenerateIllustrationAsync(dbContext, section, c.IllustrationPrompt, c.Title, cancellationToken, StructuredLearningIllustrationPurpose.ApplyYourKnowledgeCard);

        return new StructuredLearningApplyYourKnowledgeCardDto
        {
            Title = c.Title,
            ProblemStatement = c.ProblemStatement,
            SolutionText = c.SolutionText,
            ReflectionPrompt = c.ReflectionPrompt,
            IllustrationPrompt = c.IllustrationPrompt,
            IllustrationId = illustrationId
        };
    }

    /// <summary>Appends an already-approved card (professor clicked
    /// "Approve" on an AI preview, or typed one manually) to the Problem
    /// Solving step, creating the step row the first time it's called for a
    /// section that doesn't have one yet (pre-existing Engrams), placed
    /// right after Teaching in SortOrder. When <paramref name="card"/>
    /// already carries an IllustrationId (an approved AI preview whose
    /// image was already generated), that image is reused as-is — it is
    /// NEVER regenerated here.</summary>
    public async Task<StepResult> ApproveApplyYourKnowledgeCardAsync(
        HumanOsDbContext dbContext, Guid sectionId, StructuredLearningApplyYourKnowledgeCardDto card, CancellationToken cancellationToken = default)
    {
        var section = await dbContext.StructuredLearningDocumentSections
            .Include(s => s.Steps)
            .FirstOrDefaultAsync(s => s.StructuredLearningDocumentSectionId == sectionId, cancellationToken)
            ?? throw new InvalidOperationException($"StructuredLearningDocumentSection {sectionId} not found.");

        var illustrationId = card.IllustrationId;
        if (illustrationId is null && !string.IsNullOrWhiteSpace(card.IllustrationPrompt))
        {
            // Manually-written card (no AI preview behind it) with its own
            // illustration prompt typed by the professor — generate it now.
            illustrationId = await TryGenerateIllustrationAsync(
                dbContext, section, card.IllustrationPrompt, card.Title, cancellationToken, StructuredLearningIllustrationPurpose.ApplyYourKnowledgeCard);
        }

        var step = section.Steps.FirstOrDefault(s => s.StepType == StructuredLearningStepType.ApplyYourKnowledge);
        if (step is null)
        {
            var teachingStep = section.Steps.FirstOrDefault(s => s.StepType == StructuredLearningStepType.Teaching);
            step = new StructuredLearningSectionStep
            {
                StructuredLearningSectionStepId = Guid.NewGuid(),
                StructuredLearningDocumentSectionId = sectionId,
                TenantId = section.TenantId,
                StepType = StructuredLearningStepType.ApplyYourKnowledge,
                SortOrder = (teachingStep?.SortOrder ?? 0) + 1,
                Content = string.Empty,
                CreatedDate = DateTime.UtcNow
            };

            // Shift every step that came after Teaching down by one so the
            // new Apply Your Knowledge step slots in right after it.
            if (teachingStep is not null)
            {
                foreach (var other in section.Steps.Where(s => s.SortOrder > teachingStep.SortOrder))
                {
                    other.SortOrder++;
                }
            }

            dbContext.StructuredLearningSectionSteps.Add(step);
        }

        var cards = string.IsNullOrWhiteSpace(step.StepDataJson)
            ? new List<StructuredLearningApplyYourKnowledgeCardDto>()
            : JsonSerializer.Deserialize<List<StructuredLearningApplyYourKnowledgeCardDto>>(step.StepDataJson) ?? [];

        cards.Add(new StructuredLearningApplyYourKnowledgeCardDto
        {
            Title = card.Title,
            ProblemStatement = card.ProblemStatement,
            SolutionText = card.SolutionText,
            ReflectionPrompt = card.ReflectionPrompt,
            IllustrationPrompt = card.IllustrationPrompt,
            IllustrationId = illustrationId
        });

        step.StepDataJson = JsonSerializer.Serialize(cards);
        await dbContext.SaveChangesAsync(cancellationToken);

        return ToStepResult(step);
    }

    /// <summary>Apply Your Knowledge's "Edit mode" (2026-11-30) — deliberately
    /// simpler than DeepDive's instruction-driven AI editor: the bulk
    /// generation agent (StructuredLearningApplyYourKnowledgeAgent) already
    /// drafts every card from the lesson text + image captions, so manual
    /// edits here are direct field patches typed by the reviewing
    /// professor, with no extra LLM call needed.</summary>
    public async Task<StepResult> EditApplyYourKnowledgeCardAsync(
        HumanOsDbContext dbContext, Guid sectionId, int cardIndex, StructuredLearningApplyYourKnowledgeCardDto edited, CancellationToken cancellationToken = default)
    {
        var (section, step, cards) = await LoadApplyYourKnowledgeStepAsync(dbContext, sectionId, cancellationToken);
        if (cardIndex < 0 || cardIndex >= cards.Count)
        {
            throw new InvalidOperationException($"Card index {cardIndex} is out of range (this step has {cards.Count} cards).");
        }

        var current = cards[cardIndex];
        var illustrationPrompt = string.IsNullOrWhiteSpace(edited.IllustrationPrompt) ? current.IllustrationPrompt : edited.IllustrationPrompt;
        var illustrationChanged = !string.Equals(illustrationPrompt, current.IllustrationPrompt, StringComparison.Ordinal);

        var newIllustrationId = illustrationChanged
            ? await TryGenerateIllustrationAsync(dbContext, section, illustrationPrompt, edited.Title, cancellationToken, StructuredLearningIllustrationPurpose.ApplyYourKnowledgeCard)
            : null;

        cards[cardIndex] = new StructuredLearningApplyYourKnowledgeCardDto
        {
            Title = edited.Title,
            ProblemStatement = edited.ProblemStatement,
            SolutionText = edited.SolutionText,
            ReflectionPrompt = edited.ReflectionPrompt,
            IllustrationPrompt = illustrationPrompt,
            IllustrationId = newIllustrationId ?? current.IllustrationId
        };

        step.StepDataJson = JsonSerializer.Serialize(cards);
        await dbContext.SaveChangesAsync(cancellationToken);

        return ToStepResult(step);
    }

    public Task<StepResult> AddApplyYourKnowledgeCardAsync(
        HumanOsDbContext dbContext, Guid sectionId, StructuredLearningApplyYourKnowledgeCardDto card, CancellationToken cancellationToken = default)
    {
        // Manual "write it myself" add shares ApproveApplyYourKnowledgeCardAsync's
        // logic exactly — both append one finished card, creating the step
        // row the first time if it doesn't exist yet.
        return ApproveApplyYourKnowledgeCardAsync(dbContext, sectionId, card, cancellationToken);
    }

    public async Task<StepResult> DeleteApplyYourKnowledgeCardAsync(
        HumanOsDbContext dbContext, Guid sectionId, int cardIndex, CancellationToken cancellationToken = default)
    {
        var (_, step, cards) = await LoadApplyYourKnowledgeStepAsync(dbContext, sectionId, cancellationToken);
        if (cardIndex < 0 || cardIndex >= cards.Count)
        {
            throw new InvalidOperationException($"Card index {cardIndex} is out of range (this step has {cards.Count} cards).");
        }

        cards.RemoveAt(cardIndex);
        step.StepDataJson = JsonSerializer.Serialize(cards);
        await dbContext.SaveChangesAsync(cancellationToken);

        return ToStepResult(step);
    }

    private static async Task<(StructuredLearningDocumentSection Section, StructuredLearningSectionStep Step, List<StructuredLearningApplyYourKnowledgeCardDto> Cards)> LoadApplyYourKnowledgeStepAsync(
        HumanOsDbContext dbContext, Guid sectionId, CancellationToken cancellationToken)
    {
        var section = await dbContext.StructuredLearningDocumentSections
            .Include(s => s.Steps)
            .FirstOrDefaultAsync(s => s.StructuredLearningDocumentSectionId == sectionId, cancellationToken)
            ?? throw new InvalidOperationException($"StructuredLearningDocumentSection {sectionId} not found.");

        var step = section.Steps.FirstOrDefault(s => s.StepType == StructuredLearningStepType.ApplyYourKnowledge)
            ?? throw new InvalidOperationException($"Section {sectionId} has no Apply Your Knowledge step.");

        var cards = string.IsNullOrWhiteSpace(step.StepDataJson)
            ? []
            : JsonSerializer.Deserialize<List<StructuredLearningApplyYourKnowledgeCardDto>>(step.StepDataJson) ?? [];

        return (section, step, cards);
    }

    /// <summary>Persists already-generated image bytes (e.g. from a preview
    /// the reviewer already saw and approved) as a new Teaching illustration
    /// — mirrors <see cref="TryGenerateIllustrationAsync"/>'s storage/DB
    /// bookkeeping exactly, but skips the image-model call entirely.</summary>
    private async Task<Guid?> PersistPregeneratedIllustrationAsync(
        HumanOsDbContext dbContext,
        StructuredLearningDocumentSection section,
        byte[] imageBytes,
        string illustrationPrompt,
        string caption,
        StructuredLearningIllustrationPurpose purpose,
        string? editedByEmail,
        CancellationToken cancellationToken)
    {
        if (imageBytes.Length == 0 || !_illustrationStorage.IsConfigured)
        {
            return null;
        }

        try
        {
            var imageIndex = await dbContext.StructuredLearningIllustrations
                .Where(i => i.StructuredLearningDocumentSectionId == section.StructuredLearningDocumentSectionId)
                .CountAsync(cancellationToken);

            using var stream = new MemoryStream(imageBytes);
            var storagePath = await _illustrationStorage.UploadIllustrationAsync(
                section.TenantId,
                section.StructuredLearningDocumentSectionId,
                section.StructuredLearningDocumentSectionId,
                imageIndex + 1,
                stream,
                cancellationToken: cancellationToken);

            var illustration = new StructuredLearningIllustration
            {
                StructuredLearningIllustrationId = Guid.NewGuid(),
                StructuredLearningDocumentSectionId = section.StructuredLearningDocumentSectionId,
                StoragePath = storagePath,
                Prompt = illustrationPrompt,
                Caption = caption,
                Purpose = purpose,
                ImageModel = "preview-reuse",
                EditedByEmail = string.IsNullOrWhiteSpace(editedByEmail) ? null : editedByEmail,
                CreatedDate = DateTime.UtcNow
            };

            dbContext.StructuredLearningIllustrations.Add(illustration);
            await dbContext.SaveChangesAsync(cancellationToken);
            return illustration.StructuredLearningIllustrationId;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return null;
        }
    }

    private async Task<Guid?> TryGenerateIllustrationAsync(
        HumanOsDbContext dbContext,
        StructuredLearningDocumentSection section,
        string illustrationPrompt,
        string caption,
        CancellationToken cancellationToken,
        StructuredLearningIllustrationPurpose purpose = StructuredLearningIllustrationPurpose.DeepDiveCard,
        string? editedByEmail = null)
    {
        if (string.IsNullOrWhiteSpace(illustrationPrompt) || !_imageService.IsConfigured || !_illustrationStorage.IsConfigured)
        {
            return null;
        }

        try
        {
            var imageIndex = await dbContext.StructuredLearningIllustrations
                .Where(i => i.StructuredLearningDocumentSectionId == section.StructuredLearningDocumentSectionId)
                .CountAsync(cancellationToken);

            var generated = await _imageService.GenerateAsync(illustrationPrompt, cancellationToken: cancellationToken);
            using var stream = generated.ImageBytes.ToStream();
            var storagePath = await _illustrationStorage.UploadIllustrationAsync(
                section.TenantId,
                section.StructuredLearningDocumentSectionId,
                section.StructuredLearningDocumentSectionId,
                imageIndex + 1,
                stream,
                cancellationToken: cancellationToken);

            var illustration = new StructuredLearningIllustration
            {
                StructuredLearningIllustrationId = Guid.NewGuid(),
                StructuredLearningDocumentSectionId = section.StructuredLearningDocumentSectionId,
                StoragePath = storagePath,
                Prompt = illustrationPrompt,
                Caption = caption,
                Purpose = purpose,
                ImageModel = generated.ImageModel,
                Width = generated.Width,
                Height = generated.Height,
                EditedByEmail = string.IsNullOrWhiteSpace(editedByEmail) ? null : editedByEmail,
                CreatedDate = DateTime.UtcNow
            };

            dbContext.StructuredLearningIllustrations.Add(illustration);
            await dbContext.SaveChangesAsync(cancellationToken);
            return illustration.StructuredLearningIllustrationId;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return null;
        }
    }

    private static bool ShouldUseDirectInstructionCard(string instruction)
    {
        var trimmed = (instruction ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(trimmed)) return false;

        var normalized = Regex.Replace(trimmed, @"\s+", " ");
        if (normalized.Length > 220) return false;

        var lower = normalized.ToLowerInvariant();
        return !lower.Contains("how")
            && !lower.Contains("compare")
            && !lower.Contains("explain")
            && !lower.Contains("analyze")
            && !lower.Contains("summarize")
            && !lower.Contains("what is")
            && !lower.Contains("why")
            && !lower.Contains("when")
            && !lower.Contains("list");
    }

    private static string BuildInstructionTitle(string subject)
    {
        var cleaned = Regex.Replace(subject, @"\s+", " ").Trim();
        if (string.IsNullOrWhiteSpace(cleaned)) return "Lesson Concept";

        return cleaned.Length <= 50
            ? cleaned
            : string.Join(' ', cleaned.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(8));
    }

    private static string BuildFallbackIllustrationPrompt(string title, string text)
    {
        var cleanTitle = title.Trim();
        var cleanText = text.Trim();
        var subject = string.IsNullOrWhiteSpace(cleanTitle)
            ? (string.IsNullOrWhiteSpace(cleanText) ? "the lesson concept" : cleanText)
            : cleanTitle;

        return $"A clear educational illustration showing {subject}. " +
               "Single focal scene, realistic and polished, professional learning app style, no text, no letters, no numbers, no words in the image, clean composition.";
    }

    private static StepResult ToStepResult(StructuredLearningSectionStep step) => new()
    {
        StructuredLearningSectionStepId = step.StructuredLearningSectionStepId,
        StepType = step.StepType,
        Content = step.Content,
        StepDataJson = step.StepDataJson,
        IsHumanApproved = step.IsHumanApproved,
        HumanApprovedAtUtc = step.HumanApprovedAtUtc
    };

    private static string BuildStepEditPrompt(
        StructuredLearningDocumentSection section, StructuredLearningStepType stepType, string currentContent, string instruction, string? perplexityFindings = null)
    {
        var builder = new StringBuilder();
        builder.AppendLine($"Chapter: {section.ChapterTitle}");
        builder.AppendLine($"Section: {section.SubchapterTitle}");
        builder.AppendLine("SECTION SOURCE TEXT (only source of truth):");
        builder.AppendLine(section.Text);
        builder.AppendLine();

        if (!string.IsNullOrWhiteSpace(perplexityFindings))
        {
            builder.AppendLine("=== PERPLEXITY AI REAL-TIME WEB SEARCH FINDINGS ===");
            builder.AppendLine(perplexityFindings.Trim());
            builder.AppendLine("=================================================");
            builder.AppendLine();
        }

        builder.AppendLine($"STEP TYPE: {stepType}");
        builder.AppendLine("CURRENT CONTENT:");
        builder.AppendLine(currentContent);
        builder.AppendLine();
        builder.AppendLine($"REVIEWER INSTRUCTION: {instruction}");
        builder.AppendLine();
        builder.AppendLine("SCOPE OF THE REVIEWER INSTRUCTION ABOVE (strict):");
        builder.AppendLine("- The instruction may ONLY change HOW this step is narrated/explained/structured for the student (tone, greeting, pacing, adding a closing summary, how to address the class, etc.).");
        builder.AppendLine("- The instruction must NEVER be used to add, remove, or change actual factual content/claims beyond what is already grounded in SECTION SOURCE TEXT above.");
        builder.AppendLine("- If the instruction asks for new information, facts, or claims not present in SECTION SOURCE TEXT, DO NOT add them — politely keep the content grounded in SECTION SOURCE TEXT and only apply the narration/style change. To change actual content, the reviewer must edit the section's source text directly instead.");
        builder.AppendLine("- DO NOT SHORTEN THE CONTENT: keep every concept/example/explanation already present in CURRENT CONTENT, in full. Applying the instruction means ADDING or ADJUSTING the requested framing element (e.g. a greeting, a closing question) ON TOP OF the existing explanation — never summarizing or cutting it down, even if that was not explicitly forbidden.");

        if (stepType == StructuredLearningStepType.Teaching)
        {
            builder.AppendLine();
            builder.AppendLine("CRITICAL TEACHING STEP AUDIO & UNIVERSAL DELIVERY REQUIREMENTS:");
            builder.AppendLine("- This Teaching step is delivered as a spoken masterclass lecture for all students and converted directly into audio via Text-to-Speech (TTS).");
            builder.AppendLine("- The lecture is universal and generic: NEVER include individual personal names (NO 'Alejandro', NO 'Student', NO 'Learner').");
            builder.AppendLine("- Address the class warmly and universally (e.g., 'Hola y bienvenidos a esta clase...', 'Hello and welcome to this lecture...').");
            builder.AppendLine("- Write in pure spoken paragraphs suitable for automated voice audio (NO markdown headers #, NO bullet points *, NO brackets).");
        }

        return builder.ToString();
    }

    private static string BuildCardEditPrompt(
        StructuredLearningDocumentSection section,
        List<StructuredLearningExampleCardDto> cards,
        int? cardIndex,
        StructuredLearningExampleCardDto? current,
        string instruction)
    {
        var builder = new StringBuilder();
        builder.AppendLine($"Chapter: {section.ChapterTitle}");
        builder.AppendLine($"Section: {section.SubchapterTitle}");
        builder.AppendLine("SECTION SOURCE TEXT (only source of truth):");
        builder.AppendLine(section.Text);
        builder.AppendLine();

        var otherTitles = cards
            .Where((_, i) => i != cardIndex)
            .Select(c => c.Title)
            .ToList();
        if (otherTitles.Count > 0)
        {
            builder.AppendLine("OTHER EXISTING CARD TITLES (for context/dedup):");
            foreach (var title in otherTitles) builder.AppendLine($"- {title}");
            builder.AppendLine();
        }

        if (current is not null)
        {
            builder.AppendLine("MODE: EDIT");
            builder.AppendLine($"CURRENT CARD TITLE: {current.Title}");
            builder.AppendLine($"CURRENT CARD TEXT: {current.Text}");
            builder.AppendLine($"CURRENT CARD EMOJI: {current.Emoji ?? "(none)"}");
        }
        else
        {
            builder.AppendLine("MODE: ADD (no current card — invent a brand-new one)");
        }
        builder.AppendLine();
        builder.AppendLine("CRITICAL PRIORITY RULE: the reviewer's instruction is the highest-priority requirement for this card.");
        builder.AppendLine("Treat the reviewer's instruction as the exact card topic. The card must follow that topic even if the overall section discusses something broader or different.");
        builder.AppendLine("Do not default to generic section-language summaries. If the reviewer provides a concrete scene or subject, this card should be about that concrete scene, not a general overview of the chapter.");
        builder.AppendLine("Keep the card simple and literal: short title, one clear sentence of text, and one matching illustration scene.");
        builder.AppendLine("The instruction may be about any topic (math, science, law, history, sign language, technology, etc.) — never assume a fixed default domain.");
        builder.AppendLine("OUTPUT FORMAT EXPECTED: 1) Title with the exact subject, 2) Text describing that exact scene, 3) IllustrationPrompt matching the same subject and scene.");
        builder.AppendLine($"REVIEWER INSTRUCTION: {instruction}");
        return builder.ToString();
    }
}
