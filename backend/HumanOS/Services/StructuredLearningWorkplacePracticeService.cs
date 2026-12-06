using System.Text.Json;
using HumanOS.Agents.Studio;
using HumanOS.Contracts.Studio;
using HumanOS.Data;
using HumanOS.Models.Capabilities.Studio;
using HumanOS.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace HumanOS.Services;

/// <summary>Thrown when a practice is requested for a section/person that has no generated
/// Workplace Scenario yet — the learner must use "Generate My Workplace Scenario" first.</summary>
public sealed class WorkplacePracticeScenarioNotFoundException : Exception
{
}

public sealed class WorkplacePracticeNotFoundException : Exception
{
}

/// <summary>Thrown when "Improve with AI" is requested but the practice has no attempts yet.</summary>
public sealed class WorkplacePracticeNoAttemptsException : Exception
{
}

/// <summary>Thrown when deleting an attempt that doesn't exist on the given practice (2026-11-25).</summary>
public sealed class WorkplacePracticeAttemptNotFoundException : Exception
{
}

/// <summary>
/// "Start My Workplace Application" — PRACTICE WITH AI FEEDBACK (2026-11-23, Voice/Audio/Video
/// evidence added 2026-11-24). Orchestrates: (1) Generate Practice — Designer Agent builds
/// instructions + fixed rubric from the ALREADY-generated Workplace Scenario, and (when not
/// forced by the caller) decides the EvidenceModality itself from the Engram's own skill type;
/// (2) Submit Attempt — Feedback Agent grades submitted evidence (transcript text for
/// Voice/Audio, flagged for human review for Video) against that same fixed rubric, persisting a
/// new, non-overwritten attempt row each time. No Capability/Evidence linkage, no formal
/// mastery/pass-fail decision — see remarks on <see cref="StructuredLearningWorkplacePractice"/>.
/// </summary>
public sealed class StructuredLearningWorkplacePracticeService
{
    private readonly HumanOsDbContext _dbContext;
    private readonly StructuredLearningWorkplaceApplicationService _scenarioService;
    private readonly StructuredLearningWorkplacePracticeDesignerAgent _designerAgent;
    private readonly StructuredLearningWorkplacePracticeFeedbackAgent _feedbackAgent;
    private readonly StructuredLearningWorkplacePracticeImproveAgent _improveAgent;
    private readonly CapabilityGraphIllustrationStorageService _illustrationStorage;
    private readonly GraphIllustrationImageService _imageService;
    private readonly StructuredLearningEngramUsageService _usageService;
    private readonly ILogger<StructuredLearningWorkplacePracticeService> _logger;

    public StructuredLearningWorkplacePracticeService(
        HumanOsDbContext dbContext,
        StructuredLearningWorkplaceApplicationService scenarioService,
        StructuredLearningWorkplacePracticeDesignerAgent designerAgent,
        StructuredLearningWorkplacePracticeFeedbackAgent feedbackAgent,
        StructuredLearningWorkplacePracticeImproveAgent improveAgent,
        CapabilityGraphIllustrationStorageService illustrationStorage,
        GraphIllustrationImageService imageService,
        StructuredLearningEngramUsageService usageService,
        ILogger<StructuredLearningWorkplacePracticeService> logger)
    {
        _dbContext = dbContext;
        _scenarioService = scenarioService;
        _designerAgent = designerAgent;
        _feedbackAgent = feedbackAgent;
        _improveAgent = improveAgent;
        _illustrationStorage = illustrationStorage;
        _imageService = imageService;
        _usageService = usageService;
        _logger = logger;
    }

    public async Task<StructuredLearningWorkplacePracticeResponse> GetOrCreatePracticeAsync(
        Guid sectionId,
        Guid personId,
        string? evidenceModality,
        bool forceNewCase = false,
        string? userScenarioContext = null,
        CancellationToken cancellationToken = default)
    {
        if (!forceNewCase)
        {
            var existing = await _dbContext.StructuredLearningWorkplacePractices
                .AsNoTracking()
                .Where(p => p.StructuredLearningDocumentSectionId == sectionId && p.PersonId == personId)
                .OrderByDescending(p => p.CreatedDate)
                .FirstOrDefaultAsync(cancellationToken);
            if (existing is not null)
            {
                return ToResponse(existing);
            }
        }

        if (!_designerAgent.IsConfigured)
        {
            throw new InvalidOperationException("StructuredLearningWorkplacePracticeDesignerAgent is not configured.");
        }

        // Reuses an existing Workplace Scenario when one is already cached — but, unlike the
        // original V1 design, NEVER force-generates one just to satisfy Practice (2026-11-24):
        // many Engrams (foundational/historical/conceptual content) have no natural workplace
        // deliverable, so forcing a scenario produced artificial, low-quality cases. The Designer
        // Agent itself decides whether this Engram fits a workplace-artifact practice (using the
        // scenario below when present) or a communication-scenario practice (when none fits).
        // "Practice with a new case" only regenerates the scenario when one already existed —
        // it never originates one for an Engram that never had a workplace scenario to begin with.
        StructuredLearningWorkplaceApplicationResponse? scenario = null;
        try
        {
            scenario = await _scenarioService.GetOrCreateAsync(sectionId, personId, cancellationToken: cancellationToken);
            if (forceNewCase)
            {
                try
                {
                    scenario = await _scenarioService.GetOrCreateAsync(
                        sectionId,
                        personId,
                        forceRegenerate: true,
                        userInstructions: "Create a NEW, different realistic workplace scenario (not the same case as before) that applies today's lesson to my current role, responsibilities and employer.",
                        cancellationToken: cancellationToken);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to regenerate a new workplace scenario variant for section {SectionId}; reusing the existing one.", sectionId);
                }
            }
        }
        catch (WorkplaceApplicationNotGeneratedException)
        {
            // No "In Your Role" scenario exists for this learner/section — left null; the
            // Designer Agent will choose PracticeMode = CommunicationScenario instead.
        }

        var section = await _dbContext.StructuredLearningDocumentSections
            .AsNoTracking()
            .Include(s => s.Document)
            .Include(s => s.Steps)
            .FirstOrDefaultAsync(s => s.StructuredLearningDocumentSectionId == sectionId, cancellationToken)
            ?? throw new KeyNotFoundException($"Section '{sectionId}' was not found.");

        var teachingStep = section.Steps.FirstOrDefault(s => s.StepType == StructuredLearningStepType.Teaching);
        var teachingContent = !string.IsNullOrWhiteSpace(teachingStep?.Content)
            ? teachingStep.Content
            : section.Text;

        var forcedModality = TryParseForcedModality(evidenceModality);


        var designContext = new StructuredLearningWorkplacePracticeDesignContext
        {
            CourseId = section.StructuredLearningDocumentId,
            CourseTitle = section.Document?.DocumentName ?? string.Empty,
            SectionId = sectionId,
            ChapterTitle = section.ChapterTitle,
            SubchapterTitle = section.SubchapterTitle,
            Capability = section.Capability,
            TeachingContent = teachingContent,
            // Content-aware detection (2026-11-24): the stored LanguageCode/CourseLanguageCode tags
            // are often mistagged on copied/authored documents, so sample the section's own teaching
            // content via StructuredLearningLanguageHeuristic rather than trusting those tags blindly
            // (it only falls back to the config's own LanguageCode tag when the content itself gives
            // no clear English/Spanish signal).
            TargetLanguage = StructuredLearningLanguageHeuristic.Resolve(section.ConfigSnapshotJson, teachingContent),
            RoleTitle = scenario?.RoleTitle ?? string.Empty,
            // Deliberately NOT inferred here — the existing Workplace Scenario response contract
            // doesn't expose an IsStudent flag, and this agent is instructed not to modify that
            // contract. RoleTitle alone (already student-appropriate when applicable) is sufficient
            // grounding for the Designer Agent's prompt.
            IsStudent = false,
            // "Auto" lets the Designer Agent itself pick Text/Code/Voice/Audio/Video from the
            // Engram's own skill type (2026-11-24) — only forced when the caller passed an
            // explicit, recognized value (e.g. re-running with a fixed modality).
            EvidenceModality = forcedModality?.ToString() ?? "Auto",
            ScenarioTitle = scenario?.ScenarioTitle ?? string.Empty,
            ScenarioDescription = scenario?.ScenarioText ?? string.Empty,
            WorkedExamples = scenario?.WorkedExamples ?? [],
            SmartObjectiveConnection = scenario?.SmartObjectiveConnection ?? string.Empty,
            UserScenarioContext = userScenarioContext
        };

        _logger.LogInformation("Designing workplace application practice for section {SectionId} and person {PersonId}", sectionId, personId);
        var designRun = await _designerAgent.DesignPracticeAsync(designContext, cancellationToken);
        await _usageService.RecordTextUsageAsync(
            personId,
            section.StructuredLearningDocumentId,
            sectionId,
            null,
            designRun.Usage.ModelName,
            designRun.Usage.InputTokens,
            designRun.Usage.OutputTokens,
            cancellationToken,
            stepType: "Practice",
            responseText: designRun.Result.Instructions,
            cachedInputTokens: designRun.Usage.CachedInputTokens,
            channel: "PracticeCreate");
        var design = designRun.Result;

        var resolvedModality = forcedModality ?? TryParseForcedModality(design.EvidenceModality) ?? StructuredLearningWorkplacePracticeModality.Text;

        var practice = new StructuredLearningWorkplacePractice
        {
            StructuredLearningDocumentSectionId = sectionId,
            PersonId = personId,
            PracticeTitle = design.PracticeTitle,
            Instructions = design.Instructions,
            ExpectedArtifact = design.ExpectedArtifact,
            EvidenceModality = resolvedModality,
            CriteriaJson = JsonSerializer.Serialize(design.Criteria),
            ConstraintsJson = JsonSerializer.Serialize(design.Constraints),
            CompletionGuidance = design.CompletionGuidance,
            PracticeMode = design.PracticeMode,
            CriteriaVersion = 1
        };

        // Visual aid (2026-11-24) — ONLY generated when the LLM itself decided this specific
        // practice case genuinely benefits from one (diagram, mechanism, chart, tool walkthrough),
        // never by default. Failure is swallowed so one bad image never blocks the practice case.
        if (design.VisualAidNeeded && !string.IsNullOrWhiteSpace(design.VisualAidPrompt) && _imageService.IsConfigured)
        {
            try
            {
                var generated = await _imageService.GenerateAsync(design.VisualAidPrompt, logoImageBytes: null, cancellationToken);
                await _usageService.RecordImageUsageAsync(
                    personId,
                    section.StructuredLearningDocumentId,
                    sectionId,
                    generated.ImageModel,
                    cancellationToken);
                using var imageStream = generated.ImageBytes.ToStream();
                await _illustrationStorage.UploadWorkplacePracticeImageAsync(
                    section.TenantId,
                    section.StructuredLearningDocumentId,
                    sectionId,
                    personId,
                    practice.StructuredLearningWorkplacePracticeId,
                    imageStream,
                    cancellationToken: cancellationToken);
                practice.HasVisualAidImage = true;
                practice.VisualAidCaption = design.VisualAidCaption;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to generate/upload visual aid for workplace practice in section {SectionId}", sectionId);
            }
        }

        _dbContext.StructuredLearningWorkplacePractices.Add(practice);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return ToResponse(practice);
    }

    /// <summary>Lists every past practice case ever generated for this section/student, newest
    /// first — none are ever deleted, so this is the full reviewable practice history
    /// (2026-11-24).</summary>
    public async Task<List<StructuredLearningWorkplacePracticeHistorySummary>> GetHistoryAsync(
        Guid sectionId,
        Guid personId,
        CancellationToken cancellationToken = default)
    {
        var practices = await _dbContext.StructuredLearningWorkplacePractices
            .AsNoTracking()
            .Where(p => p.StructuredLearningDocumentSectionId == sectionId && p.PersonId == personId)
            .OrderByDescending(p => p.CreatedDate)
            .ToListAsync(cancellationToken);

        var attemptCounts = await _dbContext.StructuredLearningWorkplacePracticeAttempts
            .AsNoTracking()
            .Where(a => practices.Select(p => p.StructuredLearningWorkplacePracticeId).Contains(a.StructuredLearningWorkplacePracticeId))
            .GroupBy(a => a.StructuredLearningWorkplacePracticeId)
            .Select(g => new { PracticeId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.PracticeId, x => x.Count, cancellationToken);

        return practices.Select(p => new StructuredLearningWorkplacePracticeHistorySummary
        {
            PracticeId = p.StructuredLearningWorkplacePracticeId,
            PracticeTitle = p.PracticeTitle,
            CreatedDate = p.CreatedDate,
            AttemptCount = attemptCounts.GetValueOrDefault(p.StructuredLearningWorkplacePracticeId),
            PracticeMode = p.PracticeMode
        }).ToList();
    }

    /// <summary>Fetches one specific past practice case by id — used so the student can review an
    /// older case without it being replaced by the latest one (2026-11-24).</summary>
    public async Task<StructuredLearningWorkplacePracticeResponse?> GetHistoryItemAsync(
        Guid sectionId,
        Guid personId,
        Guid practiceId,
        CancellationToken cancellationToken = default)
    {
        var practice = await _dbContext.StructuredLearningWorkplacePractices
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.StructuredLearningWorkplacePracticeId == practiceId
                && p.StructuredLearningDocumentSectionId == sectionId
                && p.PersonId == personId, cancellationToken);

        return practice is null ? null : ToResponse(practice);
    }

    /// <summary>Deletes one past practice case and all of its attempts (2026-11-25) — lets a
    /// student/admin remove a case they no longer want kept in "Past practices".</summary>
    public async Task DeletePracticeCaseAsync(
        Guid sectionId,
        Guid personId,
        Guid practiceId,
        CancellationToken cancellationToken = default)
    {
        var practice = await _dbContext.StructuredLearningWorkplacePractices
            .FirstOrDefaultAsync(p => p.StructuredLearningWorkplacePracticeId == practiceId
                && p.StructuredLearningDocumentSectionId == sectionId
                && p.PersonId == personId, cancellationToken)
            ?? throw new WorkplacePracticeNotFoundException();

        var attempts = await _dbContext.StructuredLearningWorkplacePracticeAttempts
            .Where(a => a.StructuredLearningWorkplacePracticeId == practiceId)
            .ToListAsync(cancellationToken);
        _dbContext.StructuredLearningWorkplacePracticeAttempts.RemoveRange(attempts);
        _dbContext.StructuredLearningWorkplacePractices.Remove(practice);
        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Deletes one individual attempt within a practice case (2026-11-25) — the case
    /// itself and its other attempts are kept.</summary>
    public async Task DeleteAttemptAsync(
        Guid practiceId,
        Guid personId,
        Guid attemptId,
        CancellationToken cancellationToken = default)
    {
        var practiceExists = await _dbContext.StructuredLearningWorkplacePractices
            .AsNoTracking()
            .AnyAsync(p => p.StructuredLearningWorkplacePracticeId == practiceId && p.PersonId == personId, cancellationToken);
        if (!practiceExists)
        {
            throw new WorkplacePracticeNotFoundException();
        }

        var attempt = await _dbContext.StructuredLearningWorkplacePracticeAttempts
            .FirstOrDefaultAsync(a => a.StructuredLearningWorkplacePracticeAttemptId == attemptId
                && a.StructuredLearningWorkplacePracticeId == practiceId, cancellationToken)
            ?? throw new WorkplacePracticeAttemptNotFoundException();

        _dbContext.StructuredLearningWorkplacePracticeAttempts.Remove(attempt);
        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<StructuredLearningWorkplacePracticeAttemptResponse> SubmitAttemptAsync(
        Guid practiceId,
        Guid personId,
        string evidenceText,
        CancellationToken cancellationToken = default)
    {
        if (!_feedbackAgent.IsConfigured)
        {
            throw new InvalidOperationException("StructuredLearningWorkplacePracticeFeedbackAgent is not configured.");
        }

        var practice = await _dbContext.StructuredLearningWorkplacePractices
            .FirstOrDefaultAsync(p => p.StructuredLearningWorkplacePracticeId == practiceId && p.PersonId == personId, cancellationToken)
            ?? throw new WorkplacePracticeNotFoundException();

        var criteria = JsonSerializer.Deserialize<List<StructuredLearningWorkplacePracticeCriterion>>(practice.CriteriaJson) ?? [];
        var constraints = string.IsNullOrWhiteSpace(practice.ConstraintsJson)
            ? []
            : JsonSerializer.Deserialize<List<string>>(practice.ConstraintsJson) ?? [];

        var feedbackContext = new StructuredLearningWorkplacePracticeFeedbackContext
        {
            PracticeTitle = practice.PracticeTitle,
            Instructions = practice.Instructions,
            ExpectedArtifact = practice.ExpectedArtifact,
            Criteria = criteria,
            Constraints = constraints,
            EvidenceModality = practice.EvidenceModality.ToString(),
            SubmittedEvidenceText = evidenceText?.Trim() ?? string.Empty,
            TargetLanguage = "en" // resolved below from section config when available
        };

        var section = await _dbContext.StructuredLearningDocumentSections
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.StructuredLearningDocumentSectionId == practice.StructuredLearningDocumentSectionId, cancellationToken);
        if (section is not null)
        {
            feedbackContext.TargetLanguage = StructuredLearningLanguageHeuristic.Resolve(section.ConfigSnapshotJson, practice.Instructions);
        }

        _logger.LogInformation("Grading workplace application practice attempt for practice {PracticeId} and person {PersonId}", practiceId, personId);
        if (section is not null)
        {
            await _usageService.RecordPracticeEvidenceSubmittedAsync(
                personId,
                section.StructuredLearningDocumentId,
                practice.StructuredLearningDocumentSectionId,
                practiceId,
                feedbackContext.SubmittedEvidenceText,
                cancellationToken);
        }
        var feedbackRun = await _feedbackAgent.GradeAttemptAsync(feedbackContext, cancellationToken);
        await _usageService.RecordTextUsageAsync(
            personId,
            section?.StructuredLearningDocumentId,
            practice.StructuredLearningDocumentSectionId,
            null,
            feedbackRun.Usage.ModelName,
            feedbackRun.Usage.InputTokens,
            feedbackRun.Usage.OutputTokens,
            cancellationToken,
            stepType: "Practice",
            questionText: feedbackContext.SubmittedEvidenceText,
            responseText: feedbackRun.Result.OverallFeedback,
            cachedInputTokens: feedbackRun.Usage.CachedInputTokens,
            channel: "PracticeGrade");
        var feedback = feedbackRun.Result;

        var nextAttemptNumber = await _dbContext.StructuredLearningWorkplacePracticeAttempts
            .Where(a => a.StructuredLearningWorkplacePracticeId == practiceId)
            .Select(a => (int?)a.AttemptNumber)
            .MaxAsync(cancellationToken) is int maxAttempt ? maxAttempt + 1 : 1;

        var attempt = new StructuredLearningWorkplacePracticeAttempt
        {
            StructuredLearningWorkplacePracticeId = practiceId,
            AttemptNumber = nextAttemptNumber,
            EvidenceModality = practice.EvidenceModality,
            SubmittedEvidenceText = feedbackContext.SubmittedEvidenceText,
            CriteriaResultsJson = JsonSerializer.Serialize(feedback.CriteriaResults),
            OverallFeedback = feedback.OverallFeedback,
            StrengthsJson = JsonSerializer.Serialize(feedback.Strengths),
            ImprovementAreasJson = JsonSerializer.Serialize(feedback.ImprovementAreas),
            SuggestedNextAttempt = feedback.SuggestedNextAttempt,
            RequiresHumanReview = feedback.RequiresHumanReview,
            HumanReviewReason = feedback.HumanReviewReason
        };

        _dbContext.StructuredLearningWorkplacePracticeAttempts.Add(attempt);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return new StructuredLearningWorkplacePracticeAttemptResponse
        {
            AttemptId = attempt.StructuredLearningWorkplacePracticeAttemptId,
            PracticeId = practiceId,
            AttemptNumber = attempt.AttemptNumber,
            SubmittedEvidenceText = attempt.SubmittedEvidenceText,
            CriteriaResults = feedback.CriteriaResults,
            OverallFeedback = feedback.OverallFeedback,
            Strengths = feedback.Strengths,
            ImprovementAreas = feedback.ImprovementAreas,
            SuggestedNextAttempt = feedback.SuggestedNextAttempt,
            RequiresHumanReview = feedback.RequiresHumanReview,
            HumanReviewReason = feedback.HumanReviewReason,
            SubmittedAt = attempt.SubmittedAt
        };
    }

    public async Task<List<StructuredLearningWorkplacePracticeAttemptResponse>> GetAttemptsAsync(
        Guid practiceId,
        Guid personId,
        CancellationToken cancellationToken = default)
    {
        var practiceExists = await _dbContext.StructuredLearningWorkplacePractices
            .AsNoTracking()
            .AnyAsync(p => p.StructuredLearningWorkplacePracticeId == practiceId && p.PersonId == personId, cancellationToken);
        if (!practiceExists)
        {
            throw new WorkplacePracticeNotFoundException();
        }

        var attempts = await _dbContext.StructuredLearningWorkplacePracticeAttempts
            .AsNoTracking()
            .Where(a => a.StructuredLearningWorkplacePracticeId == practiceId)
            .OrderBy(a => a.AttemptNumber)
            .ToListAsync(cancellationToken);

        return attempts.Select(a => new StructuredLearningWorkplacePracticeAttemptResponse
        {
            AttemptId = a.StructuredLearningWorkplacePracticeAttemptId,
            PracticeId = practiceId,
            AttemptNumber = a.AttemptNumber,
            SubmittedEvidenceText = a.SubmittedEvidenceText,
            CriteriaResults = JsonSerializer.Deserialize<List<StructuredLearningWorkplacePracticeCriterionResult>>(a.CriteriaResultsJson) ?? [],
            OverallFeedback = a.OverallFeedback,
            Strengths = JsonSerializer.Deserialize<List<string>>(a.StrengthsJson) ?? [],
            ImprovementAreas = JsonSerializer.Deserialize<List<string>>(a.ImprovementAreasJson) ?? [],
            SuggestedNextAttempt = a.SuggestedNextAttempt,
            RequiresHumanReview = a.RequiresHumanReview,
            HumanReviewReason = a.HumanReviewReason,
            SubmittedAt = a.SubmittedAt
        }).ToList();
    }

    /// <summary>"Improve with AI" (2026-11-24) — rewrites the person's LAST attempt for this
    /// practice into a stronger draft using that attempt's own feedback. Returns an editable draft
    /// only; nothing is persisted as a new attempt until the learner submits it themselves.</summary>
    public async Task<StructuredLearningWorkplacePracticeImprovedDraftResponse> ImproveLastAttemptAsync(
        Guid practiceId,
        Guid personId,
        CancellationToken cancellationToken = default)
    {
        if (!_improveAgent.IsConfigured)
        {
            throw new InvalidOperationException("StructuredLearningWorkplacePracticeImproveAgent is not configured.");
        }

        var practice = await _dbContext.StructuredLearningWorkplacePractices
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.StructuredLearningWorkplacePracticeId == practiceId && p.PersonId == personId, cancellationToken)
            ?? throw new WorkplacePracticeNotFoundException();

        var lastAttempt = await _dbContext.StructuredLearningWorkplacePracticeAttempts
            .AsNoTracking()
            .Where(a => a.StructuredLearningWorkplacePracticeId == practiceId)
            .OrderByDescending(a => a.AttemptNumber)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new WorkplacePracticeNoAttemptsException();

        var criteria = JsonSerializer.Deserialize<List<StructuredLearningWorkplacePracticeCriterion>>(practice.CriteriaJson) ?? [];
        var constraints = string.IsNullOrWhiteSpace(practice.ConstraintsJson)
            ? []
            : JsonSerializer.Deserialize<List<string>>(practice.ConstraintsJson) ?? [];

        var previousFeedback = new StructuredLearningWorkplacePracticeFeedbackResult
        {
            CriteriaResults = JsonSerializer.Deserialize<List<StructuredLearningWorkplacePracticeCriterionResult>>(lastAttempt.CriteriaResultsJson) ?? [],
            OverallFeedback = lastAttempt.OverallFeedback,
            Strengths = JsonSerializer.Deserialize<List<string>>(lastAttempt.StrengthsJson) ?? [],
            ImprovementAreas = JsonSerializer.Deserialize<List<string>>(lastAttempt.ImprovementAreasJson) ?? [],
            SuggestedNextAttempt = lastAttempt.SuggestedNextAttempt
        };

        var section = await _dbContext.StructuredLearningDocumentSections
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.StructuredLearningDocumentSectionId == practice.StructuredLearningDocumentSectionId, cancellationToken);
        var targetLanguage = StructuredLearningLanguageHeuristic.Resolve(section?.ConfigSnapshotJson, practice.Instructions);

        _logger.LogInformation("Generating improved draft for practice {PracticeId}, person {PersonId}, attempt {AttemptNumber}", practiceId, personId, lastAttempt.AttemptNumber);
        var improved = await _improveAgent.ImproveAsync(
            practice.PracticeTitle,
            practice.Instructions,
            constraints,
            practice.EvidenceModality.ToString(),
            lastAttempt.SubmittedEvidenceText,
            previousFeedback,
            targetLanguage,
            cancellationToken);
        await _usageService.RecordTextUsageAsync(
            personId,
            section?.StructuredLearningDocumentId,
            practice.StructuredLearningDocumentSectionId,
            null,
            improved.Usage.ModelName,
            improved.Usage.InputTokens,
            improved.Usage.OutputTokens,
            cancellationToken,
            stepType: "Practice",
            questionText: lastAttempt.SubmittedEvidenceText,
            responseText: improved.Result.ImprovedDraftText,
            cachedInputTokens: improved.Usage.CachedInputTokens,
            channel: "PracticeImprove");
        return improved.Result;
    }

    /// <summary>Parses an explicit caller-forced modality string ("Text"/"Code"/"Voice"/"Audio"/
    /// "Video") — null/empty/unrecognized means "let the Designer Agent choose" (see
    /// <see cref="GetOrCreatePracticeAsync"/>, which then uses "Auto" in the design context and
    /// trusts <see cref="StructuredLearningWorkplacePracticeDesignResult.EvidenceModality"/>).</summary>
    private static StructuredLearningWorkplacePracticeModality? TryParseForcedModality(string? modality)
        => Enum.TryParse<StructuredLearningWorkplacePracticeModality>(modality, ignoreCase: true, out var parsed)
            ? parsed
            : null;

    private static StructuredLearningWorkplacePracticeResponse ToResponse(StructuredLearningWorkplacePractice practice)
    {
        return new StructuredLearningWorkplacePracticeResponse
        {
            PracticeId = practice.StructuredLearningWorkplacePracticeId,
            SectionId = practice.StructuredLearningDocumentSectionId,
            PersonId = practice.PersonId,
            PracticeTitle = practice.PracticeTitle,
            Instructions = practice.Instructions,
            ExpectedArtifact = practice.ExpectedArtifact,
            EvidenceModality = practice.EvidenceModality.ToString(),
            Criteria = JsonSerializer.Deserialize<List<StructuredLearningWorkplacePracticeCriterion>>(practice.CriteriaJson) ?? [],
            Constraints = string.IsNullOrWhiteSpace(practice.ConstraintsJson)
                ? []
                : JsonSerializer.Deserialize<List<string>>(practice.ConstraintsJson) ?? [],
            CompletionGuidance = practice.CompletionGuidance,
            CriteriaVersion = practice.CriteriaVersion,
            PracticeMode = practice.PracticeMode,
            VisualAidCaption = practice.HasVisualAidImage ? practice.VisualAidCaption : string.Empty,
            VisualAidImageUrl = practice.HasVisualAidImage ? BuildPracticeImageUrl(practice) : string.Empty,
            CreatedDate = practice.CreatedDate
        };
    }

    private static string BuildPracticeImageUrl(StructuredLearningWorkplacePractice practice) =>
        $"http://localhost:7071/api/studio/structured-learning/sections/{practice.StructuredLearningDocumentSectionId:D}/workplace-application/practice/{practice.StructuredLearningWorkplacePracticeId:D}/image?personId={practice.PersonId:D}";
}
