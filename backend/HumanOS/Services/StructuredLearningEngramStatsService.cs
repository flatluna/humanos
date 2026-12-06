using HumanOS.Agentic.Runtime;
using HumanOS.Agents.Studio;
using HumanOS.Contracts.Tenancy;
using HumanOS.Data;
using HumanOS.Models.Capabilities.Studio;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;

namespace HumanOS.Services;

/// <summary>
/// Read-only reporting over data already captured by
/// <see cref="StructuredLearningEngramSessionService"/> (session/step
/// timing), the Recall/Assessment engines (attempts/rounds), and
/// <see cref="StructuredLearningEngramUsageService"/> (tokens) — no new
/// capture, just aggregation (2026-10-02). Answers: how long a student
/// spent in a session and in each step, how many Recall attempts
/// failed/mastered, Assessment pass/fail counts, and token usage — per
/// real session, or rolled up for an engram across every session/person.
/// </summary>
public sealed class StructuredLearningEngramStatsService
{
    private readonly HumanOsDbContext _dbContext;
    private readonly IConfiguration _configuration;
    private readonly IMemoryCache _cache;

    public StructuredLearningEngramStatsService(
        HumanOsDbContext dbContext,
        IConfiguration configuration,
        IMemoryCache cache)
    {
        _dbContext = dbContext;
        _configuration = configuration;
        _cache = cache;
    }

    public sealed class StepStat
    {
        public Guid SessionId { get; set; }
        public Guid? StructuredLearningDocumentSectionId { get; set; }
        public string StepType { get; set; } = string.Empty;
        public DateTime StartedDate { get; set; }
        public DateTime? CompletedDate { get; set; }
        public int DurationSeconds { get; set; }
        public long DurationMilliseconds { get; set; }
        public bool IsEstimated { get; set; }
    }

    public sealed class RecallStat
    {
        public int AttemptsCount { get; set; }
        public int MasteredCount { get; set; }
        public int FailedCount { get; set; }
        public double? AverageScore { get; set; }
    }

    public sealed class AssessmentStat
    {
        public int RoundsCount { get; set; }
        public int PassedRounds { get; set; }
        public int FailedRounds { get; set; }
        public int QuestionsCount { get; set; }
        public int IncorrectAnswers { get; set; }
    }

    public sealed class UsageStat
    {
        public string Channel { get; set; } = string.Empty;
        public string? ModelName { get; set; }
        public int InputTokens { get; set; }
        public int OutputTokens { get; set; }
        public int DurationSeconds { get; set; }
        public int CallCount { get; set; }
        public decimal EstimatedCostUsd { get; set; }
    }

    public sealed class UsageCostStat
    {
        public string StepType { get; set; } = string.Empty;
        public string Channel { get; set; } = string.Empty;
        public string ModelName { get; set; } = string.Empty;
        public int CallCount { get; set; }
        public int InputTokens { get; set; }
        public decimal InputRatePerMillionTokens { get; set; }
        public decimal InputCostUsd { get; set; }
        public int OutputTokens { get; set; }
        public decimal OutputRatePerMillionTokens { get; set; }
        public decimal OutputCostUsd { get; set; }
        public decimal TotalCostUsd { get; set; }
    }

    /// <summary>Combined time + token view for ONE of the 6 pedagogy steps
    /// (2026-10-02) — merges StructuredLearningEngramSessionStep timing with
    /// StructuredLearningEngramRuntimeUsage tokens (now tagged with StepType),
    /// split by Voice/Text channel since Teaching and DeepDive support both.</summary>
    public sealed class StepSummary
    {
        public string StepType { get; set; } = string.Empty;
        public int SessionsCount { get; set; }
        public int TotalDurationSeconds { get; set; }
        public int AverageDurationSeconds { get; set; }
        public bool HasEstimatedTiming { get; set; }
        public int InputTokens { get; set; }
        public int OutputTokens { get; set; }
        public int VoiceInputTokens { get; set; }
        public int VoiceOutputTokens { get; set; }
        public int TextInputTokens { get; set; }
        public int TextOutputTokens { get; set; }
        public string ModelNames { get; set; } = string.Empty;
        public decimal EstimatedCostUsd { get; set; }
    }

    public sealed class SessionStatsResult
    {
        public Guid StructuredLearningEngramSessionId { get; set; }
        public DateTime StartedDate { get; set; }
        public DateTime? CompletedDate { get; set; }
        public int DurationSeconds { get; set; }
        public List<StepStat> Steps { get; set; } = [];
        public RecallStat Recall { get; set; } = new();
        public AssessmentStat Assessment { get; set; } = new();
        public List<UsageStat> Usage { get; set; } = [];
    }

    public sealed class EngramStatsResult
    {
        public Guid StructuredLearningDocumentSectionId { get; set; }
        public int TotalSessionsVisited { get; set; }
        public int TotalTimeSeconds { get; set; }
        public int VoiceSessionCount { get; set; }
        public int AverageTimeSecondsPerVisit { get; set; }
        public int TotalInputTokens { get; set; }
        public int TotalOutputTokens { get; set; }
        public decimal EstimatedCostUsd { get; set; }
        public long TextToSpeechCharacterCount { get; set; }
        public decimal TextToSpeechEstimatedCostUsd { get; set; }
        public int UnassignedInputTokens { get; set; }
        public int UnassignedOutputTokens { get; set; }
        public List<StepStat> StepBreakdown { get; set; } = [];
        public List<StepSummary> StepSummaries { get; set; } = [];
        public RecallStat Recall { get; set; } = new();
        public AssessmentStat Assessment { get; set; } = new();
        public List<UsageStat> Usage { get; set; } = [];
        public List<UsageCostStat> UsageCostBreakdown { get; set; } = [];
    }

    /// <summary>One row per course (document) this person has any enrollment
    /// or activity in — powers the per-user learning dashboard's course
    /// breakdown charts (2026-10-03).</summary>
    public sealed class PersonCourseDashboardRow
    {
        public Guid StructuredLearningDocumentId { get; set; }
        public string DocumentName { get; set; } = string.Empty;
        public int SectionCount { get; set; }
        public int CompletedSectionCount { get; set; }
        public bool IsCompleted { get; set; }
        public int TotalTimeSeconds { get; set; }
        public int TotalInputTokens { get; set; }
        public int TotalOutputTokens { get; set; }
        public long TextToSpeechCharacterCount { get; set; }
        public decimal TextToSpeechEstimatedCostUsd { get; set; }
        public decimal EstimatedCostUsd { get; set; }
    }

    /// <summary>One "Reactivar Engrama" (Brain spaced-repetition review)
    /// node this person has ever reviewed — real duration/cost rolled up
    /// across every session recorded in <see cref="Models.Learning.EngramReviewSessionUsage"/>
    /// (2026-10-04). Cost is Realtime-voice-per-minute only (this feature
    /// is voice-only, no separate token ledger exists for it yet).</summary>
    public sealed class PersonEngramReviewNodeRow
    {
        public Guid CapabilityGraphNodeId { get; set; }
        public string NodeName { get; set; } = string.Empty;
        public int SessionCount { get; set; }
        public int TotalDurationSeconds { get; set; }
        public decimal EstimatedCostUsd { get; set; }
    }

    /// <summary>Real "Reactivar Engrama" spend summary for ONE person
    /// (2026-10-04) — totals plus a per-node breakdown. Separate domain
    /// from <see cref="PersonLearningDashboardResult"/> (that one covers
    /// in-course Learn/Recall/Assessment runtime; this one covers Brain's
    /// standalone spaced-repetition review feature).</summary>
    public sealed class PersonEngramReviewUsageResult
    {
        public int TotalSessions { get; set; }
        public int TotalDurationSeconds { get; set; }
        public decimal EstimatedCostUsd { get; set; }
        public List<PersonEngramReviewNodeRow> Nodes { get; set; } = [];
    }

    /// <summary>Full cross-course learning dashboard for ONE person
    /// (2026-10-03) — courses completed/in progress, engrams mastered,
    /// token/cost/time totals (courses + Buddy voice usage), Recall/
    /// Assessment pass rates, and a per-course breakdown for bar/pie
    /// charts. Powers the admin "Users" person detail page's "Dashboard"
    /// tab. <see cref="TotalEstimatedCostUsd"/> and <see cref="TotalTimeSeconds"/>
    /// are the grand totals (courses + Buddy); <see cref="CourseEstimatedCostUsd"/>
    /// is courses only, matching the sum of <see cref="Courses"/>' own costs.</summary>
    public sealed class PersonLearningDashboardResult
    {
        public int CoursesCompleted { get; set; }
        public int CoursesInProgress { get; set; }
        public int TotalEngramsCompleted { get; set; }
        public int TotalEngramsAvailable { get; set; }
        public int TotalInputTokens { get; set; }
        public int TotalOutputTokens { get; set; }

        /// <summary>Grand total: course token costs + Buddy voice cost.</summary>
        public decimal TotalEstimatedCostUsd { get; set; }

        /// <summary>Course (engram) token costs only — matches the sum of
        /// <see cref="Courses"/>' own <see cref="PersonCourseDashboardRow.EstimatedCostUsd"/>.</summary>
        public decimal CourseEstimatedCostUsd { get; set; }

        /// <summary>Grand total: course time + Buddy conversation time.</summary>
        public int TotalTimeSeconds { get; set; }

        public RecallStat Recall { get; set; } = new();
        public AssessmentStat Assessment { get; set; } = new();
        public List<PersonCourseDashboardRow> Courses { get; set; } = [];

        /// <summary>This person's own Workplace Companion (Buddy) voice
        /// usage — session count, duration, and estimated cost.</summary>
        public TenantBuddyUsageResponse Buddy { get; set; } = new();
    }

    /// <summary>One row per engram (section) for the tenant-wide admin
    /// dashboard (2026-10-02) — same categories as <see cref="GetEngramStatsAsync"/>
    /// plus identifying labels (course/chapter/engram names) and a rolled-up
    /// estimated cost, so every engram across every course the tenant owns
    /// can be listed/sorted at once.</summary>
    public sealed class TenantEngramStatRow
    {
        public Guid StructuredLearningDocumentId { get; set; }
        public string DocumentName { get; set; } = string.Empty;
        public Guid StructuredLearningDocumentSectionId { get; set; }
        public string ChapterTitle { get; set; } = string.Empty;
        public string SubchapterTitle { get; set; } = string.Empty;
        public int TotalSessionsVisited { get; set; }
        public int TotalTimeSeconds { get; set; }
        public RecallStat Recall { get; set; } = new();
        public AssessmentStat Assessment { get; set; } = new();
        public List<UsageStat> Usage { get; set; } = [];
        public int TotalInputTokens { get; set; }
        public int TotalOutputTokens { get; set; }
        public int VoiceSessionCount { get; set; }
        public long TextToSpeechCharacterCount { get; set; }
        public decimal TextToSpeechEstimatedCostUsd { get; set; }
        public decimal EstimatedCostUsd { get; set; }
    }

    /// <summary>Aggregate "courses taken" totals across EVERY engram this
    /// tenant's employees have ever visited (2026-10-06) — rolled up from
    /// <see cref="TenantEngramStatRow"/> so the tenant admin dashboard can
    /// show ONE "Cursos tomados" total (sessions, tokens, realtime voice,
    /// Recall/Assessment pass-fail, estimated cost) instead of only the
    /// per-engram list. Mirrors <see cref="HumanOS.Contracts.Tenancy.TenantCourseTotalsResponse"/>
    /// which covers the "Cursos generados" (creation) side.</summary>
    public sealed class TenantCourseConsumptionTotalsResult
    {
        public int CourseCount { get; set; }
        public int EngramsVisitedCount { get; set; }
        public int SessionsCount { get; set; }
        public int VoiceSessionCount { get; set; }
        public int TotalTimeSeconds { get; set; }
        public long InputTokens { get; set; }
        public long OutputTokens { get; set; }
        public long TotalTokens => InputTokens + OutputTokens;
        public long TextToSpeechCharacterCount { get; set; }
        public decimal TextToSpeechEstimatedCostUsd { get; set; }
        public decimal EstimatedCostUsd { get; set; }
        public RecallStat Recall { get; set; } = new();
        public AssessmentStat Assessment { get; set; } = new();
        public List<UsageStat> UsageByChannel { get; set; } = [];
        public List<TenantConsumedCourseSummary> Courses { get; set; } = [];
        public TenantTextProfessorTotals TextProfessor { get; set; } = new();
        public TenantVoiceProfessorTotals VoiceProfessor { get; set; } = new();
        public List<TenantConsumptionStepTotals> StepTotals { get; set; } = [];
        public List<TenantPracticePhaseTotals> PracticePhases { get; set; } = [];
        public int PracticeCasesGenerated { get; set; }
        public int PracticeAttemptsCompleted { get; set; }
        public List<TenantBillableCallRow> RecentCalls { get; set; } = [];
        public int EngramSessionCount => SessionsCount;
    }

    public sealed class TenantConsumedCourseSummary
    {
        public Guid StructuredLearningDocumentId { get; set; }
        public string DocumentName { get; set; } = string.Empty;
        public int EngramCount { get; set; }
        public int EngramsVisitedCount { get; set; }
        public int SessionsCount { get; set; }
        public int VoiceSessionCount { get; set; }
        public int TotalTimeSeconds { get; set; }
        public long InputTokens { get; set; }
        public long OutputTokens { get; set; }
        public decimal EstimatedCostUsd { get; set; }
        public List<UsageStat> UsageByChannel { get; set; } = [];
    }

    public sealed class TenantTextProfessorTotals
    {
        public int SessionCount { get; set; }
        public int TextCallCount { get; set; }
        public int LearnCallCount { get; set; }
        public int DeepDiveCallCount { get; set; }
        public long InputTokens { get; set; }
        public long CachedInputTokens { get; set; }
        public long OutputTokens { get; set; }
        public decimal EstimatedCostUsd { get; set; }
        public List<string> Models { get; set; } = [];
    }

    public sealed class TenantVoiceProfessorTotals
    {
        public int SessionCount { get; set; }
        public int LearnSessionCount { get; set; }
        public int DeepDiveSessionCount { get; set; }
        public int DurationSeconds { get; set; }
        public long AudioInputTokens { get; set; }
        public long CachedAudioInputTokens { get; set; }
        public long AudioOutputTokens { get; set; }
        public long TextInputTokens { get; set; }
        public long CachedTextInputTokens { get; set; }
        public long TextOutputTokens { get; set; }
        public decimal RealtimeModelCostUsd { get; set; }
        public decimal TranscriptionCostUsd { get; set; }
        public decimal EstimatedCostUsd { get; set; }
        public List<string> Models { get; set; } = [];
    }

    public sealed class TenantConsumptionStepTotals
    {
        public string StepType { get; set; } = string.Empty;
        public int TextCalls { get; set; }
        public int VoiceSessions { get; set; }
        public int TextToSpeechCalls { get; set; }
        public int ImageCount { get; set; }
        public long InputTokens { get; set; }
        public long CachedInputTokens { get; set; }
        public long OutputTokens { get; set; }
        public long VisibleOutputTokens { get; set; }
        public long InternalOutputTokens { get; set; }
        public long AudioCharacters { get; set; }
        public int DurationSeconds { get; set; }
        public decimal EstimatedCostUsd { get; set; }

        // Channel-split breakdown (Text-only vs Voice-only) so the UI can show, per learning
        // step, a dedicated "text usage" and "voice usage" figure instead of a mixed total.
        public long TextInputTokens { get; set; }
        public long TextCachedInputTokens { get; set; }
        public long TextOutputTokens { get; set; }
        public decimal TextCostUsd { get; set; }
        public long VoiceAudioInputTokens { get; set; }
        public long VoiceCachedAudioInputTokens { get; set; }
        public long VoiceAudioOutputTokens { get; set; }
        public decimal VoiceCostUsd { get; set; }
        public decimal ImageCostUsd { get; set; }
    }

    public sealed class TenantPracticePhaseTotals
    {
        public string Phase { get; set; } = string.Empty;
        public int Count { get; set; }
        public long InputTokens { get; set; }
        public long CachedInputTokens { get; set; }
        public long OutputTokens { get; set; }
        public int VoiceDurationSeconds { get; set; }
        public int ImagesGenerated { get; set; }
        public decimal EstimatedCostUsd { get; set; }
    }

    /// <summary>Sums <see cref="GetTenantEngramStatsAsync"/> into a single
    /// tenant-wide "courses taken" total (2026-10-06) — powers the Courses
    /// tab's "Cursos tomados" totals section.</summary>
    public async Task<TenantCourseConsumptionTotalsResult> GetTenantCourseConsumptionTotalsAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        var rows = await GetTenantEngramStatsAsync(tenantId, cancellationToken);
        var personIds = await _dbContext.People.AsNoTracking()
            .Where(p => p.TenantId == tenantId)
            .Select(p => p.PersonId)
            .ToListAsync(cancellationToken);
        var rawUsage = await _dbContext.StructuredLearningEngramRuntimeUsages.AsNoTracking()
            .Where(u => u.PersonId != null && personIds.Contains(u.PersonId.Value)
                && u.StructuredLearningDocumentSectionId != null)
            .ToListAsync(cancellationToken);
        var practiceCasesGenerated = await _dbContext.StructuredLearningWorkplacePractices
            .AsNoTracking()
            .CountAsync(p => personIds.Contains(p.PersonId), cancellationToken);
        var practiceAttemptsCompleted = await _dbContext.StructuredLearningWorkplacePracticeAttempts
            .AsNoTracking()
            .CountAsync(a => personIds.Contains(a.Practice.PersonId), cancellationToken);

        // Every count/token/cost figure below is derived from the SAME source —
        // the raw billing ledger (rawUsage) — so the hero totals, the Text/Voice
        // Professor cards and the submodule audit table can never disagree with
        // each other (2026-11-24). Only Recall/Assessment outcome stats (mastered,
        // passed, failed...) still come from `rows`, because that data lives in
        // separate Recall/Assessment tables that have no equivalent billing row.
        var documentNameById = rows
            .GroupBy(r => r.StructuredLearningDocumentId)
            .ToDictionary(g => g.Key, g => g.Select(r => r.DocumentName).FirstOrDefault(n => !string.IsNullOrWhiteSpace(n)) ?? string.Empty);
        var usedCourseIds = rawUsage
            .Where(r => r.StructuredLearningDocumentId.HasValue)
            .Select(r => r.StructuredLearningDocumentId!.Value)
            .Distinct()
            .ToList();
        var courseEngramCounts = await _dbContext.StructuredLearningDocuments
            .AsNoTracking()
            .Where(d => usedCourseIds.Contains(d.StructuredLearningDocumentId))
            .Select(d => new { d.StructuredLearningDocumentId, EngramCount = d.Sections.Count })
            .ToDictionaryAsync(d => d.StructuredLearningDocumentId, d => d.EngramCount, cancellationToken);
        var ttsUsageRows = rawUsage.Where(r => r.Channel == "TextToSpeech").ToList();

        var result = new TenantCourseConsumptionTotalsResult
        {
            CourseCount = rawUsage.Select(r => r.StructuredLearningDocumentId).Distinct().Count(),
            EngramsVisitedCount = rawUsage.Select(r => r.StructuredLearningDocumentSectionId).Distinct().Count(),
            SessionsCount = rawUsage.Where(r => r.StructuredLearningEngramSessionId.HasValue)
                .Select(r => r.StructuredLearningEngramSessionId!.Value).Distinct().Count(),
            VoiceSessionCount = rawUsage.Count(r => r.Channel == "Voice" && r.DurationSeconds > 0),
            TotalTimeSeconds = rawUsage.Where(r => r.Channel == "Voice").Sum(r => r.DurationSeconds),
            InputTokens = rawUsage.Sum(r => (long)r.InputTokens),
            OutputTokens = rawUsage.Sum(r => (long)r.OutputTokens),
            TextToSpeechCharacterCount = ttsUsageRows.Sum(r => (long)r.CharacterCount),
            TextToSpeechEstimatedCostUsd = Math.Round(EstimateUsageCost(ttsUsageRows), 4),
            EstimatedCostUsd = Math.Round(EstimateUsageCost(rawUsage), 4),
            PracticeCasesGenerated = practiceCasesGenerated,
            PracticeAttemptsCompleted = practiceAttemptsCompleted,
            Recall = new RecallStat
            {
                AttemptsCount = rows.Sum(r => r.Recall.AttemptsCount),
                MasteredCount = rows.Sum(r => r.Recall.MasteredCount),
                FailedCount = rows.Sum(r => r.Recall.FailedCount),
            },
            Assessment = new AssessmentStat
            {
                RoundsCount = rows.Sum(r => r.Assessment.RoundsCount),
                PassedRounds = rows.Sum(r => r.Assessment.PassedRounds),
                FailedRounds = rows.Sum(r => r.Assessment.FailedRounds),
                QuestionsCount = rows.Sum(r => r.Assessment.QuestionsCount),
                IncorrectAnswers = rows.Sum(r => r.Assessment.IncorrectAnswers),
            },
            UsageByChannel = rawUsage
                .GroupBy(u => new { u.Channel, u.ModelName })
                .Select(g => new UsageStat
                {
                    Channel = g.Key.Channel,
                    ModelName = g.Key.ModelName,
                    InputTokens = g.Sum(u => u.InputTokens),
                    OutputTokens = g.Sum(u => u.OutputTokens),
                    DurationSeconds = g.Sum(u => u.DurationSeconds),
                    CallCount = g.Count(),
                    EstimatedCostUsd = Math.Round(EstimateUsageCost(g.ToList()), 4),
                })
                .OrderByDescending(u => u.InputTokens + u.OutputTokens)
                .ToList(),
            Courses = rawUsage
                .Where(r => r.StructuredLearningDocumentId.HasValue)
                .GroupBy(r => r.StructuredLearningDocumentId!.Value)
                .Select(group =>
                {
                    var groupList = group.ToList();
                    return new TenantConsumedCourseSummary
                    {
                        StructuredLearningDocumentId = group.Key,
                        DocumentName = documentNameById.TryGetValue(group.Key, out var name) ? name : string.Empty,
                        EngramCount = courseEngramCounts.TryGetValue(group.Key, out var engramCount)
                            ? engramCount
                            : groupList.Select(r => r.StructuredLearningDocumentSectionId).Distinct().Count(),
                        EngramsVisitedCount = groupList.Select(r => r.StructuredLearningDocumentSectionId).Distinct().Count(),
                        SessionsCount = groupList.Where(r => r.StructuredLearningEngramSessionId.HasValue)
                            .Select(r => r.StructuredLearningEngramSessionId!.Value).Distinct().Count(),
                        VoiceSessionCount = groupList.Count(r => r.Channel == "Voice" && r.DurationSeconds > 0),
                        TotalTimeSeconds = groupList.Where(r => r.Channel == "Voice").Sum(r => r.DurationSeconds),
                        InputTokens = groupList.Sum(r => (long)r.InputTokens),
                        OutputTokens = groupList.Sum(r => (long)r.OutputTokens),
                        EstimatedCostUsd = Math.Round(EstimateUsageCost(groupList), 4),
                        UsageByChannel = groupList
                            .GroupBy(u => new { u.Channel, u.ModelName })
                            .Select(g => new UsageStat
                            {
                                Channel = g.Key.Channel,
                                ModelName = g.Key.ModelName,
                                InputTokens = g.Sum(u => u.InputTokens),
                                OutputTokens = g.Sum(u => u.OutputTokens),
                                DurationSeconds = g.Sum(u => u.DurationSeconds),
                                CallCount = g.Count(),
                                EstimatedCostUsd = Math.Round(EstimateUsageCost(g.ToList()), 4),
                            })
                            .ToList(),
                    };
                })
                .OrderByDescending(course => course.EstimatedCostUsd)
                .ToList(),
        };

        AddTenantUsageAuditTotals(result, rawUsage);
        AddRecentBillableCalls(result, rawUsage, rows);

        return result;
    }

    /// <summary>One real billable log row, shaped for an admin-facing
    /// drill-down table (2026-11-24) — the same shape as the per-Engram
    /// "individual billable calls" list already shown in Grow, but scoped
    /// to a whole tenant and capped so the response stays small.</summary>
    public sealed class TenantBillableCallRow
    {
        public DateTime CreatedDate { get; set; }
        public string DocumentName { get; set; } = string.Empty;
        public string StepType { get; set; } = string.Empty;
        public string Channel { get; set; } = string.Empty;
        public string? ModelName { get; set; }
        public long InputTokens { get; set; }
        public long CachedInputTokens { get; set; }
        public long OutputTokens { get; set; }
        public long VisibleOutputTokens { get; set; }
        public long InternalOutputTokens { get; set; }
        public int DurationSeconds { get; set; }
        public decimal EstimatedCostUsd { get; set; }
    }

    /// <summary>Caps the per-call drill-down at the most recent N rows per
    /// step so a very active tenant doesn't blow up the response — admins
    /// browsing "recent activity" care about the latest calls, not every
    /// call ever made.</summary>
    private const int MaxRecentCallsPerStep = 25;

    private void AddRecentBillableCalls(
        TenantCourseConsumptionTotalsResult result,
        List<StructuredLearningEngramRuntimeUsage> rows,
        List<TenantEngramStatRow> engramRows)
    {
        var documentNameBySection = engramRows
            .GroupBy(r => r.StructuredLearningDocumentSectionId)
            .ToDictionary(g => g.Key, g => g.First().DocumentName);

        result.RecentCalls = rows
            .Where(r => r.Channel is "Text" or "Voice" or "TextToSpeech" && !string.IsNullOrWhiteSpace(r.StepType))
            .GroupBy(r => r.StepType!)
            .SelectMany(stepGroup => stepGroup
                .OrderByDescending(r => r.CreatedDate)
                .Take(MaxRecentCallsPerStep)
                .Select(r => new TenantBillableCallRow
                {
                    CreatedDate = r.CreatedDate,
                    DocumentName = r.StructuredLearningDocumentSectionId.HasValue
                        && documentNameBySection.TryGetValue(r.StructuredLearningDocumentSectionId.Value, out var name)
                        ? name
                        : string.Empty,
                    StepType = stepGroup.Key,
                    Channel = r.Channel,
                    ModelName = r.ModelName,
                    InputTokens = r.InputTokens,
                    CachedInputTokens = r.CachedInputTokens,
                    OutputTokens = r.OutputTokens,
                    VisibleOutputTokens = r.ResponseTextTokens ?? 0,
                    InternalOutputTokens = r.ReasoningOutputTokens ?? 0,
                    DurationSeconds = r.DurationSeconds,
                    EstimatedCostUsd = Math.Round(EstimateUsageCost([r]), 7),
                }))
            .OrderByDescending(c => c.CreatedDate)
            .ToList();
    }

    /// <summary>One tenant's row in the cross-tenant cost overview
    /// (2026-11-24) — a lighter-weight sibling of
    /// <see cref="TenantCourseConsumptionTotalsResult"/> that skips the
    /// per-engram/per-step breakdown so every tenant can be summed and
    /// ranked by spend in a single call.</summary>
    public sealed class TenantCostOverviewRow
    {
        public Guid TenantId { get; set; }
        public string TenantName { get; set; } = string.Empty;
        public string OrgType { get; set; } = string.Empty;
        public bool IsActive { get; set; }
        public int ActivePeopleCount { get; set; }
        public int CourseCount { get; set; }
        public int EngramsVisitedCount { get; set; }
        public int SessionsCount { get; set; }
        public int VoiceSessionCount { get; set; }
        public int VoiceDurationSeconds { get; set; }
        public long InputTokens { get; set; }
        public long OutputTokens { get; set; }
        public long TotalTokens => InputTokens + OutputTokens;
        public decimal TextProfessorCostUsd { get; set; }
        public decimal VoiceProfessorCostUsd { get; set; }
        public decimal TextToSpeechCostUsd { get; set; }
        public decimal OtherCostUsd { get; set; }
        public decimal LearningCostUsd { get; set; }
        public decimal DeepDiveCostUsd { get; set; }
        public decimal ProductionCostUsd { get; set; }
        public decimal RecallCostUsd { get; set; }
        public decimal AssessmentCostUsd { get; set; }
        public decimal PracticeCostUsd { get; set; }
        public decimal ImageQaCostUsd { get; set; }
        public decimal AiAgentChatCostUsd { get; set; }
        public decimal EstimatedCostUsd { get; set; }
        public int RecallAttemptsCount { get; set; }
        public int AssessmentRoundsCount { get; set; }
    }

    public sealed class TenantCostOverviewResult
    {
        public List<TenantCostOverviewRow> Tenants { get; set; } = [];
        public int TenantCount { get; set; }
        public decimal GrandTotalCostUsd { get; set; }
        public long GrandTotalTokens { get; set; }
        public int GrandTotalSessions { get; set; }
        public int GrandTotalCourses { get; set; }
    }

    public sealed class CourseCostSimulationResult
    {
        public Guid CourseId { get; set; }
        public string CourseName { get; set; } = string.Empty;
        public int EngramCount { get; set; }
        public int ObservedLearnerCount { get; set; }
        public int ObservedLearnerEngramCount { get; set; }
        public List<CourseCostSimulationProfile> Profiles { get; set; } = [];
    }

    public sealed class CourseCostSimulationProfile
    {
        public string ProfileType { get; set; } = string.Empty;
        public int TotalInteractions { get; set; }
        public long InputTokens { get; set; }
        public long CachedInputTokens { get; set; }
        public long OutputTokens { get; set; }
        public int VoiceDurationSeconds { get; set; }
        public long TextToSpeechCharacters { get; set; }
        public int ImagesGenerated { get; set; }
        public int PracticesGenerated { get; set; }
        public int PracticeAttempts { get; set; }
        public int EstimatedDurationMinutes { get; set; }
        public decimal TotalCostUsd { get; set; }
        public List<CourseCostSimulationStep> Steps { get; set; } = [];
    }

    public sealed class CourseCostSimulationStep
    {
        public string StepType { get; set; } = string.Empty;
        public decimal TextCallsPerEngram { get; set; }
        public decimal VoiceSessionsPerEngram { get; set; }
        public decimal TextToSpeechCallsPerEngram { get; set; }
        public decimal ImagesPerEngram { get; set; }
        public int TextCalls { get; set; }
        public int VoiceSessions { get; set; }
        public int TextToSpeechCalls { get; set; }
        public int ImageCount { get; set; }
        public long InputTokens { get; set; }
        public long CachedInputTokens { get; set; }
        public long OutputTokens { get; set; }
        public long TextInputTokens { get; set; }
        public long TextCachedInputTokens { get; set; }
        public long TextOutputTokens { get; set; }
        public long VoiceAudioInputTokens { get; set; }
        public long VoiceCachedAudioInputTokens { get; set; }
        public long VoiceAudioOutputTokens { get; set; }
        public int DurationSeconds { get; set; }
        public long AudioCharacters { get; set; }
        public decimal EstimatedCostUsd { get; set; }
    }

    public sealed class CourseCostSimulationRequest
    {
        public string TextModel { get; set; } = "gpt-5-mini";
        public string RealtimeModel { get; set; } = "gpt-realtime-mini";
        public string ImageModel { get; set; } = "gpt-image-2";
        public string PracticeGenerationModel { get; set; } = "gpt-5-mini";
        public decimal ImageCostUsd { get; set; } = 0.04m;
        public List<CourseCostSimulationProfileAssumption> Profiles { get; set; } = [];
    }

    public sealed class CourseCostSimulationProfileAssumption
    {
        public string ProfileType { get; set; } = string.Empty;
        public decimal BaseStudyMinutesPerEngram { get; set; } = 6m;
        public decimal TextInteractionsPerEngram { get; set; } = 3m;
        public decimal VoiceSessionsPerEngram { get; set; } = 0.5m;
        public decimal MinutesPerVoiceSession { get; set; } = 2m;
        public decimal TtsNarrationsPerEngram { get; set; } = 1m;
        public decimal AdditionalAttemptsPerEngram { get; set; } = 1m;
        public Dictionary<string, decimal> StepMinutes { get; set; } = [];
    }

    public async Task<CourseCostSimulationResult?> SimulateCourseCostAsync(
        Guid tenantId,
        Guid courseId,
        CourseCostSimulationRequest? request,
        CancellationToken cancellationToken)
    {
        var course = await _dbContext.StructuredLearningDocuments
            .AsNoTracking()
            .Where(d => d.StructuredLearningDocumentId == courseId)
            .Select(d => new
            {
                d.DocumentName,
                EngramCount = d.Sections.Count,
            })
            .SingleOrDefaultAsync(cancellationToken);

        if (course is null || course.EngramCount == 0)
        {
            return null;
        }

        var usageRows = await (
            from usage in _dbContext.StructuredLearningEngramRuntimeUsages.AsNoTracking()
            join person in _dbContext.People.AsNoTracking() on usage.PersonId equals person.PersonId
            where person.TenantId == tenantId
                && usage.StructuredLearningDocumentId == courseId
                && usage.PersonId != null
                && usage.StructuredLearningDocumentSectionId != null
            select usage)
            .ToListAsync(cancellationToken);

        var referenceUsageRows = await (
            from usage in _dbContext.StructuredLearningEngramRuntimeUsages.AsNoTracking()
            join person in _dbContext.People.AsNoTracking() on usage.PersonId equals person.PersonId
            where person.TenantId == tenantId
                && usage.PersonId != null
                && usage.StructuredLearningDocumentSectionId != null
            select usage)
            .ToListAsync(cancellationToken);

        var observedLearnerEngrams = usageRows
            .Select(row => new { row.PersonId, row.StructuredLearningDocumentSectionId })
            .Distinct()
            .Count();
        var observedLearners = usageRows.Select(row => row.PersonId).Distinct().Count();
        if (observedLearnerEngrams == 0)
        {
            return new CourseCostSimulationResult
            {
                CourseId = courseId,
                CourseName = course.DocumentName,
                EngramCount = course.EngramCount,
            };
        }

        var stepOrder = new[]
        {
            "Hypothesis", "Teaching", "DeepDive", "Production", "Recall",
            "Assessment", "Practice", "ImageQa", "AiAgentChat", "Other",
        };
        var profiles = request?.Profiles.Count > 0
            ? request.Profiles.Select(profile => (
                Type: profile.ProfileType,
                TextMultiplier: Math.Max(0m, profile.TextInteractionsPerEngram / 5m),
                VoiceMultiplier: Math.Max(0m, profile.VoiceSessionsPerEngram / 1.4m),
                TtsMultiplier: Math.Max(0m, profile.TtsNarrationsPerEngram),
                RepeatsMultiplier: Math.Max(0m, 1m + profile.AdditionalAttemptsPerEngram * 0.40m),
                profile.BaseStudyMinutesPerEngram,
                profile.TextInteractionsPerEngram,
                profile.VoiceSessionsPerEngram,
                profile.MinutesPerVoiceSession,
                profile.TtsNarrationsPerEngram,
                profile.AdditionalAttemptsPerEngram,
                profile.StepMinutes)).ToArray()
            : new[]
            {
                (Type: "Fast", TextMultiplier: 0.40m, VoiceMultiplier: 0.14m, TtsMultiplier: 0.50m, RepeatsMultiplier: 1.00m, BaseStudyMinutesPerEngram: 2m, TextInteractionsPerEngram: 2m, VoiceSessionsPerEngram: 0.2m, MinutesPerVoiceSession: 1.5m, TtsNarrationsPerEngram: 0.5m, AdditionalAttemptsPerEngram: 0m, StepMinutes: new Dictionary<string, decimal> { ["Hypothesis"] = 0.3m, ["Teaching"] = 1.5m, ["DeepDive"] = 0.5m, ["Production"] = 0.8m, ["Recall"] = 0.5m, ["Assessment"] = 0.4m, ["Practice"] = 1.0m }),
                (Type: "Normal", TextMultiplier: 1.00m, VoiceMultiplier: 0.50m, TtsMultiplier: 1.00m, RepeatsMultiplier: 1.40m, BaseStudyMinutesPerEngram: 3.5m, TextInteractionsPerEngram: 5m, VoiceSessionsPerEngram: 0.7m, MinutesPerVoiceSession: 2m, TtsNarrationsPerEngram: 1m, AdditionalAttemptsPerEngram: 1m, StepMinutes: new Dictionary<string, decimal> { ["Hypothesis"] = 0.4m, ["Teaching"] = 2.4m, ["DeepDive"] = 0.8m, ["Production"] = 1.2m, ["Recall"] = 0.8m, ["Assessment"] = 0.8m, ["Practice"] = 1.6m }),
                (Type: "Slow", TextMultiplier: 1.60m, VoiceMultiplier: 0.80m, TtsMultiplier: 1.50m, RepeatsMultiplier: 1.80m, BaseStudyMinutesPerEngram: 5m, TextInteractionsPerEngram: 8m, VoiceSessionsPerEngram: 1.2m, MinutesPerVoiceSession: 2m, TtsNarrationsPerEngram: 1.5m, AdditionalAttemptsPerEngram: 2m, StepMinutes: new Dictionary<string, decimal> { ["Hypothesis"] = 0.7m, ["Teaching"] = 4.2m, ["DeepDive"] = 1.4m, ["Production"] = 2.1m, ["Recall"] = 1.4m, ["Assessment"] = 1.4m, ["Practice"] = 2.8m }),
            };
        foreach (var requiredType in new[] { "Fast", "Normal", "Slow" })
        {
            if (!profiles.Any(profile => string.Equals(profile.Type, requiredType, StringComparison.OrdinalIgnoreCase)))
            {
                throw new ArgumentException($"Missing assumptions for {requiredType}.", nameof(request));
            }
        }

        var result = new CourseCostSimulationResult
        {
            CourseId = courseId,
            CourseName = course.DocumentName,
            EngramCount = course.EngramCount,
            ObservedLearnerCount = observedLearners,
            ObservedLearnerEngramCount = observedLearnerEngrams,
        };

        foreach (var profile in profiles)
        {
            var profileType = profile.Type;
            var steps = BuildSimulationSteps(
                referenceUsageRows,
                stepOrder,
                course.EngramCount,
                profileType,
                profile.TextMultiplier,
                profile.VoiceMultiplier,
                profile.TtsMultiplier,
                profile.RepeatsMultiplier,
                request?.TextModel ?? "gpt-5-mini",
                request?.RealtimeModel ?? "gpt-realtime-mini",
                request?.PracticeGenerationModel ?? "gpt-5-mini",
                request?.ImageCostUsd ?? 0.04m);
            result.Profiles.Add(new CourseCostSimulationProfile
            {
                ProfileType = profileType,
                TotalInteractions = steps.Sum(step => step.TextCalls + step.VoiceSessions + step.TextToSpeechCalls),
                InputTokens = steps.Sum(step => step.InputTokens),
                CachedInputTokens = steps.Sum(step => step.CachedInputTokens),
                OutputTokens = steps.Sum(step => step.OutputTokens),
                VoiceDurationSeconds = steps.Sum(step => step.DurationSeconds),
                TextToSpeechCharacters = steps.Sum(step => step.AudioCharacters),
                ImagesGenerated = steps.Sum(step => step.ImageCount),
                PracticesGenerated = profileType switch
                {
                    "Fast" => (int)Math.Round(course.EngramCount * 0.25m, MidpointRounding.AwayFromZero),
                    "Normal" => course.EngramCount,
                    _ => (int)Math.Round(course.EngramCount * 1.50m, MidpointRounding.AwayFromZero),
                },
                PracticeAttempts = profileType switch
                {
                    "Fast" => course.EngramCount,
                    "Normal" => course.EngramCount * 2,
                    _ => course.EngramCount * 3,
                },
                EstimatedDurationMinutes = (int)Math.Round(
                    (profile.StepMinutes.Count > 0
                        ? profile.StepMinutes.Values.Sum()
                        : profile.BaseStudyMinutesPerEngram
                            + profile.TextInteractionsPerEngram * 0.50m
                            + profile.VoiceSessionsPerEngram * profile.MinutesPerVoiceSession
                            + profile.TtsNarrationsPerEngram * 0.25m
                            + profile.AdditionalAttemptsPerEngram * 1.50m) * course.EngramCount,
                    MidpointRounding.AwayFromZero),
                TotalCostUsd = Math.Round(steps.Sum(step => step.EstimatedCostUsd), 8),
                Steps = steps,
            });
        }

        return result;
    }

    private List<CourseCostSimulationStep> BuildSimulationSteps(
        List<StructuredLearningEngramRuntimeUsage> usageRows,
        IReadOnlyList<string> stepOrder,
        int engramCount,
        string profileType,
        decimal textFactor,
        decimal voiceFactor,
        decimal ttsFactor,
        decimal repeatsFactor,
        string textModel,
        string realtimeModel,
        string practiceGenerationModel,
        decimal imageCostUsd)
    {
        static int Count(decimal value) => (int)Math.Round(value, MidpointRounding.AwayFromZero);
        static long Long(decimal value) => (long)Math.Round(value, MidpointRounding.AwayFromZero);
        decimal ExpectedTextCalls(string stepType) => stepType switch
        {
            "Hypothesis" => 0m,
            "Teaching" => 2m * textFactor,
            "DeepDive" => 1m * textFactor,
            "Production" => 1m * textFactor,
            "Recall" => 2m * repeatsFactor,
            "Assessment" => 1m * repeatsFactor,
            "Practice" => profileType switch
            {
                "Fast" => 1.25m,
                "Normal" => 3m,
                _ => 4.5m,
            },
            "ImageQa" => 0.25m * textFactor,
            "AiAgentChat" => 0.25m * textFactor,
            _ => 0m,
        };
        decimal ExpectedVoiceSessions(string stepType) => stepType switch
        {
            "Teaching" => 1m * voiceFactor,
            "DeepDive" => 0.35m * voiceFactor,
            "Production" => 0m,
            "Practice" => 0.40m * voiceFactor,
            _ => 0m,
        };
        decimal ExpectedTtsCalls(string stepType) => stepType switch
        {
            "Production" => 1m * ttsFactor,
            _ => 0m,
        };
        decimal ExpectedImages(string stepType) => stepType switch
        {
            "Teaching" => profileType == "Slow" ? 0.25m : 0m,
            "Practice" => profileType switch
            {
                "Fast" => 0.25m,
                "Normal" => 0.50m,
                _ => 1m,
            },
            _ => 0m,
        };

        return stepOrder
            .Select(stepType =>
            {
                var rows = stepType == "Other"
                    ? usageRows.Where(row => !stepOrder.Contains(row.StepType ?? string.Empty)).ToList()
                    : usageRows.Where(row => string.Equals(row.StepType, stepType, StringComparison.Ordinal)).ToList();
                var textRows = rows.Where(row =>
                    row.Channel is "Text" or "PracticeCreate" or "PracticeGrade" or "PracticeImprove").ToList();
                var voiceRows = rows.Where(row => row.Channel == "Voice").ToList();
                var ttsRows = rows.Where(row => row.Channel == "TextToSpeech").ToList();
                var imageRows = rows.Where(row => row.Channel == "Image").ToList();
                var textCallsPerEngram = ExpectedTextCalls(stepType);
                var voiceSessionsPerEngram = ExpectedVoiceSessions(stepType);
                var textToSpeechCallsPerEngram = ExpectedTtsCalls(stepType);
                var imagesPerEngram = ExpectedImages(stepType);
                var textCalls = textCallsPerEngram * engramCount;
                var voiceSessions = voiceSessionsPerEngram * engramCount;
                var ttsCalls = textToSpeechCallsPerEngram * engramCount;
                var images = imagesPerEngram * engramCount;

                decimal AverageCost(List<StructuredLearningEngramRuntimeUsage> source)
                {
                    if (source.Count == 0) return 0m;
                    var selectedTextModel = source.Any(row =>
                        row.Channel is "PracticeCreate" or "PracticeGrade" or "PracticeImprove")
                        ? practiceGenerationModel
                        : textModel;
                    return EstimateUsageCost(source.Select(row =>
                    {
                        var copy = new StructuredLearningEngramRuntimeUsage
                        {
                            Channel = row.Channel,
                            ModelName = row.Channel == "Voice" ? realtimeModel : selectedTextModel,
                            InputTokens = row.InputTokens,
                            CachedInputTokens = row.CachedInputTokens,
                            OutputTokens = row.OutputTokens,
                            AudioInputTokens = row.AudioInputTokens,
                            CachedAudioInputTokens = row.CachedAudioInputTokens,
                            AudioOutputTokens = row.AudioOutputTokens,
                            TextInputTokens = row.TextInputTokens,
                            CachedTextInputTokens = row.CachedTextInputTokens,
                            TextOutputTokens = row.TextOutputTokens,
                            CharacterCount = row.CharacterCount,
                            DurationSeconds = row.DurationSeconds,
                        };
                        return copy;
                    }).ToList()) / source.Count;
                }

                decimal Average(IEnumerable<int> values, int fallback = 0)
                {
                    var list = values.ToList();
                    return list.Count == 0 ? fallback : (decimal)list.Average();
                }

                return new CourseCostSimulationStep
                {
                    StepType = stepType,
                    TextCallsPerEngram = textCallsPerEngram,
                    VoiceSessionsPerEngram = voiceSessionsPerEngram,
                    TextToSpeechCallsPerEngram = textToSpeechCallsPerEngram,
                    ImagesPerEngram = imagesPerEngram,
                    TextCalls = Count(textCalls),
                    VoiceSessions = Count(voiceSessions),
                    TextToSpeechCalls = Count(ttsCalls),
                    ImageCount = Count(images),
                    InputTokens = Long(
                        Average(textRows.Select(row => row.InputTokens)) * textCalls
                        + Average(voiceRows.Select(row => row.InputTokens)) * voiceSessions
                        + Average(ttsRows.Select(row => row.InputTokens)) * ttsCalls),
                    CachedInputTokens = Long(
                        Average(textRows.Select(row => row.CachedInputTokens)) * textCalls
                        + Average(voiceRows.Select(row => row.CachedInputTokens)) * voiceSessions),
                    OutputTokens = Long(
                        Average(textRows.Select(row => row.OutputTokens)) * textCalls
                        + Average(voiceRows.Select(row => row.OutputTokens)) * voiceSessions),
                    TextInputTokens = Long(Average(textRows.Select(row => row.InputTokens)) * textCalls),
                    TextCachedInputTokens = Long(Average(textRows.Select(row => row.CachedInputTokens)) * textCalls),
                    TextOutputTokens = Long(Average(textRows.Select(row => row.OutputTokens)) * textCalls),
                    VoiceAudioInputTokens = Long(Average(voiceRows.Select(row => row.AudioInputTokens)) * voiceSessions),
                    VoiceCachedAudioInputTokens = Long(Average(voiceRows.Select(row => row.CachedAudioInputTokens)) * voiceSessions),
                    VoiceAudioOutputTokens = Long(Average(voiceRows.Select(row => row.AudioOutputTokens)) * voiceSessions),
                    DurationSeconds = Count(Average(voiceRows.Select(row => row.DurationSeconds)) * voiceSessions),
                    AudioCharacters = Long(Average(ttsRows.Select(row => row.CharacterCount)) * ttsCalls),
                    EstimatedCostUsd = Math.Round(
                        AverageCost(textRows) * textCalls
                        + AverageCost(voiceRows) * voiceSessions
                        + AverageCost(ttsRows) * ttsCalls
                        + images * (imageRows.Count > 0
                            ? AverageCost(imageRows)
                            : imageCostUsd),
                        8),
                };
            })
            .ToList();
    }

    /// <summary>Ranks every tenant/company by estimated "courses taken"
    /// spend (2026-11-24) so a platform admin can compare companies at a
    /// glance instead of opening each tenant individually. Powers the Admin
    /// app's "Cost overview" page.</summary>
    public async Task<TenantCostOverviewResult> GetAllTenantsCostOverviewAsync(CancellationToken cancellationToken)
    {
        const string cacheKey = "tenant-cost-overview-v2";
        if (_cache.TryGetValue(cacheKey, out TenantCostOverviewResult? cached) && cached is not null)
        {
            return cached;
        }

        var tenants = await _dbContext.Tenants.AsNoTracking()
            .Select(t => new { t.TenantId, t.Name, t.OrgType, t.IsActive })
            .ToListAsync(cancellationToken);

        var metricsByTenant = await (
            from usage in _dbContext.StructuredLearningEngramRuntimeUsages.AsNoTracking()
            join person in _dbContext.People.AsNoTracking() on usage.PersonId equals person.PersonId
            where usage.StructuredLearningDocumentSectionId != null && person.TenantId != null
            group new { usage, person } by person.TenantId!.Value into tenantGroup
            select new
            {
                TenantId = tenantGroup.Key,
                ActivePeopleCount = tenantGroup.Select(x => x.usage.PersonId).Distinct().Count(),
                CourseCount = tenantGroup.Select(x => x.usage.StructuredLearningDocumentId).Distinct().Count(),
                EngramsVisitedCount = tenantGroup.Select(x => x.usage.StructuredLearningDocumentSectionId).Distinct().Count(),
                SessionsCount = tenantGroup.Where(x => x.usage.StructuredLearningEngramSessionId != null)
                    .Select(x => x.usage.StructuredLearningEngramSessionId).Distinct().Count(),
                VoiceSessionCount = tenantGroup.Count(x => x.usage.Channel == "Voice" && x.usage.DurationSeconds > 0),
                VoiceDurationSeconds = tenantGroup.Where(x => x.usage.Channel == "Voice").Sum(x => x.usage.DurationSeconds),
                InputTokens = tenantGroup.Sum(x => (long)x.usage.InputTokens),
                OutputTokens = tenantGroup.Sum(x => (long)x.usage.OutputTokens),
                RecallAttemptsCount = tenantGroup.Count(x => x.usage.StepType == "Recall"),
                AssessmentRoundsCount = tenantGroup.Count(x => x.usage.StepType == "Assessment"),
            })
            .ToDictionaryAsync(row => row.TenantId, cancellationToken);

        var usageGroups = await (
            from usage in _dbContext.StructuredLearningEngramRuntimeUsages.AsNoTracking()
            join person in _dbContext.People.AsNoTracking() on usage.PersonId equals person.PersonId
            where usage.StructuredLearningDocumentSectionId != null && person.TenantId != null
            group usage by new { TenantId = person.TenantId!.Value, usage.StepType, usage.Channel, usage.ModelName } into usageGroup
            select new StructuredLearningEngramRuntimeUsage
            {
                PersonId = usageGroup.Key.TenantId,
                StepType = usageGroup.Key.StepType,
                Channel = usageGroup.Key.Channel,
                ModelName = usageGroup.Key.ModelName,
                InputTokens = usageGroup.Sum(x => x.InputTokens),
                CachedInputTokens = usageGroup.Sum(x => x.CachedInputTokens),
                OutputTokens = usageGroup.Sum(x => x.OutputTokens),
                AudioInputTokens = usageGroup.Sum(x => x.AudioInputTokens),
                CachedAudioInputTokens = usageGroup.Sum(x => x.CachedAudioInputTokens),
                AudioOutputTokens = usageGroup.Sum(x => x.AudioOutputTokens),
                TextInputTokens = usageGroup.Sum(x => x.TextInputTokens),
                CachedTextInputTokens = usageGroup.Sum(x => x.CachedTextInputTokens),
                TextOutputTokens = usageGroup.Sum(x => x.TextOutputTokens),
                CharacterCount = usageGroup.Sum(x => x.CharacterCount),
                DurationSeconds = usageGroup.Sum(x => x.DurationSeconds),
            })
            .ToListAsync(cancellationToken);

        var rowsByTenant = usageGroups
            .Where(row => row.PersonId.HasValue)
            .GroupBy(row => row.PersonId!.Value)
            .ToDictionary(group => group.Key, group => group.ToList());

        var overviewRows = new List<TenantCostOverviewRow>();
        foreach (var tenant in tenants)
        {
            if (!rowsByTenant.TryGetValue(tenant.TenantId, out var rows)
                || !metricsByTenant.TryGetValue(tenant.TenantId, out var metrics)
                || rows.Count == 0)
            {
                continue; // Keep the overview focused on tenants with real activity/spend.
            }

            var textProfessorRows = rows.Where(r => r.Channel == "Text" && r.StepType is "Teaching" or "DeepDive").ToList();
            var voiceProfessorRows = rows.Where(r => r.Channel == "Voice" && r.StepType is "Teaching" or "DeepDive").ToList();
            var ttsRows = rows.Where(r => r.Channel == "TextToSpeech").ToList();

            var textProfessorCost = EstimateUsageCost(textProfessorRows);
            var voiceProfessorCost = EstimateUsageCost(voiceProfessorRows);
            var ttsCost = EstimateUsageCost(ttsRows);
            var totalCost = Math.Round(EstimateUsageCost(rows), 4);
            var learningCost = Math.Round(EstimateUsageCost(rows.Where(r => r.StepType == "Teaching").ToList()), 4);
            var deepDiveCost = Math.Round(EstimateUsageCost(rows.Where(r => r.StepType == "DeepDive").ToList()), 4);
            var productionCost = Math.Round(EstimateUsageCost(rows.Where(r => r.StepType == "Production").ToList()), 4);
            var recallCost = Math.Round(EstimateUsageCost(rows.Where(r => r.StepType == "Recall").ToList()), 4);
            var assessmentCost = Math.Round(EstimateUsageCost(rows.Where(r => r.StepType == "Assessment").ToList()), 4);
            var practiceCost = Math.Round(EstimateUsageCost(rows.Where(r => r.StepType == "Practice").ToList()), 4);
            var imageQaCost = Math.Round(EstimateUsageCost(rows.Where(r => r.StepType == "ImageQa").ToList()), 4);
            var aiAgentChatCost = Math.Round(EstimateUsageCost(rows.Where(r => r.StepType == "AiAgentChat").ToList()), 4);
            var classifiedCost = learningCost + deepDiveCost + productionCost + recallCost + assessmentCost
                + practiceCost + imageQaCost + aiAgentChatCost;
            var unclassifiedCost = Math.Round(totalCost - classifiedCost, 4);

            overviewRows.Add(new TenantCostOverviewRow
            {
                TenantId = tenant.TenantId,
                TenantName = tenant.Name,
                OrgType = tenant.OrgType,
                IsActive = tenant.IsActive,
                ActivePeopleCount = metrics.ActivePeopleCount,
                CourseCount = metrics.CourseCount,
                EngramsVisitedCount = metrics.EngramsVisitedCount,
                SessionsCount = metrics.SessionsCount,
                VoiceSessionCount = metrics.VoiceSessionCount,
                VoiceDurationSeconds = metrics.VoiceDurationSeconds,
                InputTokens = metrics.InputTokens,
                OutputTokens = metrics.OutputTokens,
                TextProfessorCostUsd = Math.Round(textProfessorCost, 4),
                VoiceProfessorCostUsd = Math.Round(voiceProfessorCost, 4),
                TextToSpeechCostUsd = Math.Round(ttsCost, 4),
                OtherCostUsd = unclassifiedCost,
                LearningCostUsd = learningCost,
                DeepDiveCostUsd = deepDiveCost,
                ProductionCostUsd = productionCost,
                RecallCostUsd = recallCost,
                AssessmentCostUsd = assessmentCost,
                PracticeCostUsd = practiceCost,
                ImageQaCostUsd = imageQaCost,
                AiAgentChatCostUsd = aiAgentChatCost,
                EstimatedCostUsd = totalCost,
                RecallAttemptsCount = metrics.RecallAttemptsCount,
                AssessmentRoundsCount = metrics.AssessmentRoundsCount,
            });
        }

        overviewRows = overviewRows.OrderByDescending(r => r.EstimatedCostUsd).ToList();

        var result = new TenantCostOverviewResult
        {
            Tenants = overviewRows,
            TenantCount = overviewRows.Count,
            GrandTotalCostUsd = Math.Round(overviewRows.Sum(r => r.EstimatedCostUsd), 4),
            GrandTotalTokens = overviewRows.Sum(r => r.TotalTokens),
            GrandTotalSessions = overviewRows.Sum(r => r.SessionsCount),
            GrandTotalCourses = overviewRows.Sum(r => r.CourseCount),
        };

        _cache.Set(cacheKey, result, TimeSpan.FromMinutes(1));
        return result;
    }

    private void AddTenantUsageAuditTotals(
        TenantCourseConsumptionTotalsResult result,
        List<StructuredLearningEngramRuntimeUsage> rows)
    {
        var textProfessorRows = rows.Where(r =>
            r.Channel == "Text" && r.StepType is "Teaching" or "DeepDive").ToList();
        var voiceProfessorRows = rows.Where(r =>
            r.Channel == "Voice" && r.StepType is "Teaching" or "DeepDive").ToList();

        result.TextProfessor = new TenantTextProfessorTotals
        {
            SessionCount = textProfessorRows
                .Where(r => r.StructuredLearningEngramSessionId.HasValue)
                .Select(r => r.StructuredLearningEngramSessionId!.Value)
                .Distinct().Count(),
            TextCallCount = textProfessorRows.Count,
            LearnCallCount = textProfessorRows.Count(r => r.StepType == "Teaching"),
            DeepDiveCallCount = textProfessorRows.Count(r => r.StepType == "DeepDive"),
            InputTokens = textProfessorRows.Sum(r => (long)r.InputTokens),
            CachedInputTokens = textProfessorRows.Sum(r => (long)r.CachedInputTokens),
            OutputTokens = textProfessorRows.Sum(r => (long)r.OutputTokens),
            EstimatedCostUsd = EstimateUsageCost(textProfessorRows),
            Models = textProfessorRows.Select(r => r.ModelName)
                .Where(m => !string.IsNullOrWhiteSpace(m)).Select(m => m!).Distinct().Order().ToList(),
        };

        var voiceRealtimeCost = EstimateUsageCost(voiceProfessorRows);
        var voiceTranscriptionCost = voiceProfessorRows.Sum(r => r.DurationSeconds) / 60m
            * ReadRate("AgentPricing:Whisper1PerMinuteUsd", 0.006m);
        result.VoiceProfessor = new TenantVoiceProfessorTotals
        {
            // The observer and browser may each persist a row for the same call before/after
            // they merge on VoiceCallId. Duration is the stable client signal that the call
            // actually existed; token-only observer rows remain in cost/token totals but are
            // not counted as separate sessions.
            SessionCount = voiceProfessorRows.Count(r => r.DurationSeconds > 0),
            LearnSessionCount = voiceProfessorRows.Count(r => r.StepType == "Teaching" && r.DurationSeconds > 0),
            DeepDiveSessionCount = voiceProfessorRows.Count(r => r.StepType == "DeepDive" && r.DurationSeconds > 0),
            DurationSeconds = voiceProfessorRows.Sum(r => r.DurationSeconds),
            AudioInputTokens = voiceProfessorRows.Sum(r => (long)r.AudioInputTokens),
            CachedAudioInputTokens = voiceProfessorRows.Sum(r => (long)r.CachedAudioInputTokens),
            AudioOutputTokens = voiceProfessorRows.Sum(r => (long)r.AudioOutputTokens),
            TextInputTokens = voiceProfessorRows.Sum(r => (long)r.TextInputTokens),
            CachedTextInputTokens = voiceProfessorRows.Sum(r => (long)r.CachedTextInputTokens),
            TextOutputTokens = voiceProfessorRows.Sum(r => (long)r.TextOutputTokens),
            RealtimeModelCostUsd = voiceRealtimeCost - voiceTranscriptionCost,
            TranscriptionCostUsd = voiceTranscriptionCost,
            EstimatedCostUsd = voiceRealtimeCost,
            Models = voiceProfessorRows.Select(r => r.ModelName)
                .Where(m => !string.IsNullOrWhiteSpace(m)).Select(m => m!).Distinct().Order().ToList(),
        };

        var canonicalSteps = new[]
        {
            "Hypothesis", "Teaching", "DeepDive", "Production",
            "Recall", "Assessment", "Practice", "ImageQa", "AiAgentChat",
        };
        result.StepTotals = canonicalSteps.Select(stepType =>
        {
            var matching = rows.Where(r => r.StepType == stepType).ToList();
            var tokenChannels = matching.Where(r =>
                r.Channel is "Text" or "PracticeCreate" or "PracticeGrade" or "PracticeImprove").ToList();
            var textRows = matching.Where(r => r.Channel == "Text").ToList();
            var voiceRows = matching.Where(r => r.Channel == "Voice").ToList();
            return new TenantConsumptionStepTotals
            {
                StepType = stepType,
                TextCalls = tokenChannels.Count,
                VoiceSessions = voiceRows.Count(r => r.DurationSeconds > 0),
                TextToSpeechCalls = matching.Count(r => r.Channel == "TextToSpeech"),
                ImageCount = matching.Where(r => r.Channel == "Image").Sum(r => Math.Max(1, r.CharacterCount)),
                InputTokens = matching.Sum(r => (long)r.InputTokens),
                CachedInputTokens = matching.Sum(r => (long)r.CachedInputTokens),
                OutputTokens = matching.Sum(r => (long)r.OutputTokens),
                VisibleOutputTokens = matching.Sum(r => (long)(r.ResponseTextTokens ?? 0)),
                InternalOutputTokens = matching.Sum(r => (long)(r.ReasoningOutputTokens ?? 0)),
                AudioCharacters = matching.Where(r => r.Channel == "TextToSpeech").Sum(r => (long)r.CharacterCount),
                DurationSeconds = voiceRows.Sum(r => r.DurationSeconds),
                EstimatedCostUsd = EstimateUsageCost(matching),
                TextInputTokens = textRows.Sum(r => (long)r.InputTokens),
                TextCachedInputTokens = textRows.Sum(r => (long)r.CachedInputTokens),
                TextOutputTokens = textRows.Sum(r => (long)r.OutputTokens),
                TextCostUsd = EstimateUsageCost(textRows),
                VoiceAudioInputTokens = voiceRows.Sum(r => (long)r.AudioInputTokens),
                VoiceCachedAudioInputTokens = voiceRows.Sum(r => (long)r.CachedAudioInputTokens),
                VoiceAudioOutputTokens = voiceRows.Sum(r => (long)r.AudioOutputTokens),
                VoiceCostUsd = EstimateUsageCost(voiceRows),
                ImageCostUsd = EstimateUsageCost(matching.Where(r => r.Channel == "Image").ToList()),
            };
        }).ToList();

        var practiceRows = rows.Where(r => r.StepType == "Practice").ToList();
        var phases = new[]
        {
            (Phase: "CreatePractice", Channels: new HashSet<string>(["PracticeCreate", "Image"])),
            (Phase: "RealtimeVoice", Channels: new HashSet<string>(["Voice"])),
            (Phase: "SubmitEvidence", Channels: new HashSet<string>(["Evidence"])),
            (Phase: "GlobalFeedback", Channels: new HashSet<string>(["PracticeGrade"])),
            (Phase: "ImproveDraft", Channels: new HashSet<string>(["PracticeImprove"])),
        };
        result.PracticePhases = phases.Select(definition =>
        {
            var matching = practiceRows.Where(r => definition.Channels.Contains(r.Channel)).ToList();
            return new TenantPracticePhaseTotals
            {
                Phase = definition.Phase,
                Count = definition.Phase == "RealtimeVoice"
                    ? matching.Count(r => r.DurationSeconds > 0)
                    : matching.Count,
                InputTokens = matching.Sum(r => (long)r.InputTokens),
                CachedInputTokens = matching.Sum(r => (long)r.CachedInputTokens),
                OutputTokens = matching.Sum(r => (long)r.OutputTokens),
                VoiceDurationSeconds = matching.Where(r => r.Channel == "Voice").Sum(r => r.DurationSeconds),
                ImagesGenerated = matching.Where(r => r.Channel == "Image").Sum(r => Math.Max(1, r.CharacterCount)),
                EstimatedCostUsd = EstimateUsageCost(matching),
            };
        }).ToList();
    }

    /// <summary>Every engram touched by any of this tenant's own employees
    /// (not by course ownership — most Structured Learning courses are
    /// global/shared, same convention as <see cref="TenantBuddyUsageService"/>'s
    /// person-tenant join), with session/step time, Recall/Assessment
    /// pass-fail counts, and token usage — powers the tenant admin
    /// dashboard's "Engrams" tab.</summary>
    public async Task<List<TenantEngramStatRow>> GetTenantEngramStatsAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        var personIds = await _dbContext.People
            .AsNoTracking()
            .Where(p => p.TenantId == tenantId)
            .Select(p => p.PersonId)
            .ToListAsync(cancellationToken);

        if (personIds.Count == 0) return [];

        var stepRows = await (
            from step in _dbContext.StructuredLearningEngramSessionSteps.AsNoTracking()
            join session in _dbContext.StructuredLearningEngramSessions.AsNoTracking()
                on step.StructuredLearningEngramSessionId equals session.StructuredLearningEngramSessionId
            where session.PersonId != null && personIds.Contains(session.PersonId.Value) && step.StructuredLearningDocumentSectionId != null
            select step
        ).ToListAsync(cancellationToken);

        var stepEndBoundsForTenant = await GetStepEndBoundsAsync(stepRows, cancellationToken);

        var recallRows = await _dbContext.StructuredLearningRecallAttempts
            .AsNoTracking()
            .Where(a => a.PersonId != null && personIds.Contains(a.PersonId.Value))
            .Select(a => new { a.StructuredLearningDocumentSectionId, a.RecallScore })
            .ToListAsync(cancellationToken);

        var roundRows = await _dbContext.StructuredLearningAssessmentRounds
            .AsNoTracking()
            .Include(r => r.Questions)
            .Where(r => r.PersonId != null && personIds.Contains(r.PersonId.Value))
            .ToListAsync(cancellationToken);

        var usageRows = await _dbContext.StructuredLearningEngramRuntimeUsages
            .AsNoTracking()
            .Where(u => u.PersonId != null && personIds.Contains(u.PersonId.Value) && u.StructuredLearningDocumentSectionId != null)
            .ToListAsync(cancellationToken);

        var sectionIds = stepRows.Select(s => s.StructuredLearningDocumentSectionId!.Value)
            .Concat(recallRows.Select(a => a.StructuredLearningDocumentSectionId))
            .Concat(roundRows.Select(r => r.StructuredLearningDocumentSectionId))
            .Concat(usageRows.Select(u => u.StructuredLearningDocumentSectionId!.Value))
            .Distinct()
            .ToList();

        if (sectionIds.Count == 0) return [];

        var sections = await _dbContext.StructuredLearningDocumentSections
            .AsNoTracking()
            .Where(s => sectionIds.Contains(s.StructuredLearningDocumentSectionId))
            .Select(s => new { s.StructuredLearningDocumentSectionId, s.StructuredLearningDocumentId, s.ChapterTitle, s.SubchapterTitle })
            .ToListAsync(cancellationToken);

        var documentIds = sections.Select(s => s.StructuredLearningDocumentId).Distinct().ToList();
        var documentNames = await _dbContext.StructuredLearningDocuments
            .AsNoTracking()
            .Where(d => documentIds.Contains(d.StructuredLearningDocumentId))
            .Select(d => new { d.StructuredLearningDocumentId, d.DocumentName })
            .ToDictionaryAsync(d => d.StructuredLearningDocumentId, d => d.DocumentName, cancellationToken);

        var result = new List<TenantEngramStatRow>();
        foreach (var section in sections)
        {
            var sectionId = section.StructuredLearningDocumentSectionId;
            var stepsForSection = stepRows.Where(s => s.StructuredLearningDocumentSectionId == sectionId).ToList();
            var stepStats = BuildStepStats(stepsForSection, stepEndBoundsForTenant);
            var recallScores = recallRows.Where(a => a.StructuredLearningDocumentSectionId == sectionId).Select(a => a.RecallScore).ToList();
            var rounds = roundRows.Where(r => r.StructuredLearningDocumentSectionId == sectionId).ToList();
            var usage = usageRows.Where(u => u.StructuredLearningDocumentSectionId == sectionId).ToList();
            var usageStats = BuildUsageStats(usage);

            result.Add(new TenantEngramStatRow
            {
                StructuredLearningDocumentId = section.StructuredLearningDocumentId,
                DocumentName = documentNames.GetValueOrDefault(section.StructuredLearningDocumentId, string.Empty),
                StructuredLearningDocumentSectionId = sectionId,
                ChapterTitle = section.ChapterTitle,
                SubchapterTitle = section.SubchapterTitle,
                TotalSessionsVisited = stepsForSection.Select(s => s.StructuredLearningEngramSessionId).Distinct().Count(),
                TotalTimeSeconds = (int)(stepStats.Sum(s => s.DurationMilliseconds) / 1000),
                Recall = BuildRecallStat(recallScores),
                Assessment = BuildAssessmentStat(rounds),
                Usage = usageStats,
                TotalInputTokens = usageStats.Sum(u => u.InputTokens),
                TotalOutputTokens = usageStats.Sum(u => u.OutputTokens),
                VoiceSessionCount = usage.Count(u => u.Channel == "Voice" && u.DurationSeconds > 0),
                TextToSpeechCharacterCount = usage.Where(u => u.Channel == "TextToSpeech").Sum(u => (long)u.CharacterCount),
                TextToSpeechEstimatedCostUsd = EstimateTextToSpeechCost(usage),
                EstimatedCostUsd = EstimateUsageCost(usage),
            });
        }

        return result;
    }

    /// <summary>One row per engram (section) touched by a single person,
    /// across every course they have activity in — same richness as
    /// <see cref="GetEngramStatsAsync(Guid, Guid?, CancellationToken)"/>
    /// (VoiceSessionCount, UsageCostBreakdown, TextToSpeech) but computed
    /// in ONE batched set of queries instead of looping per-section per-
    /// course (2026-10-03). Powers the admin "Brain" tab's per-course,
    /// per-engram breakdown without the N+1 fetch the frontend used to do
    /// (one document fetch + one stats fetch per section, per course).</summary>
    public sealed class PersonEngramStatRow
    {
        public Guid StructuredLearningDocumentId { get; set; }
        public string DocumentName { get; set; } = string.Empty;
        public Guid StructuredLearningDocumentSectionId { get; set; }
        public string ChapterTitle { get; set; } = string.Empty;
        public string SubchapterTitle { get; set; } = string.Empty;
        public int SortOrder { get; set; }
        public int TotalSessionsVisited { get; set; }
        public int TotalTimeSeconds { get; set; }
        public int VoiceSessionCount { get; set; }
        public RecallStat Recall { get; set; } = new();
        public AssessmentStat Assessment { get; set; } = new();
        public List<UsageStat> Usage { get; set; } = [];
        public List<UsageCostStat> UsageCostBreakdown { get; set; } = [];
        public int TotalInputTokens { get; set; }
        public int TotalOutputTokens { get; set; }
        public long TextToSpeechCharacterCount { get; set; }
        public decimal TextToSpeechEstimatedCostUsd { get; set; }
    }

    /// <summary>Every engram this one person has any activity on, across
    /// every course — see <see cref="PersonEngramStatRow"/>. Powers the
    /// admin Person Detail page's "Brain" tab: a cheap single round-trip
    /// instead of fetching each enrolled course's document then each of
    /// its sections' stats one at a time.</summary>
    public async Task<List<PersonEngramStatRow>> GetPersonEngramStatsAsync(Guid personId, CancellationToken cancellationToken)
    {
        var stepRows = await (
            from step in _dbContext.StructuredLearningEngramSessionSteps.AsNoTracking()
            join session in _dbContext.StructuredLearningEngramSessions.AsNoTracking()
                on step.StructuredLearningEngramSessionId equals session.StructuredLearningEngramSessionId
            where session.PersonId == personId && step.StructuredLearningDocumentSectionId != null
            select step
        ).ToListAsync(cancellationToken);

        var stepEndBounds = await GetStepEndBoundsAsync(stepRows, cancellationToken);

        var recallRows = await _dbContext.StructuredLearningRecallAttempts
            .AsNoTracking()
            .Where(a => a.PersonId == personId)
            .Select(a => new { a.StructuredLearningDocumentSectionId, a.RecallScore })
            .ToListAsync(cancellationToken);

        var roundRows = await _dbContext.StructuredLearningAssessmentRounds
            .AsNoTracking()
            .Include(r => r.Questions)
            .Where(r => r.PersonId == personId)
            .ToListAsync(cancellationToken);

        var usageRows = await _dbContext.StructuredLearningEngramRuntimeUsages
            .AsNoTracking()
            .Where(u => u.PersonId == personId && u.StructuredLearningDocumentSectionId != null)
            .ToListAsync(cancellationToken);

        var sectionIds = stepRows.Select(s => s.StructuredLearningDocumentSectionId!.Value)
            .Concat(recallRows.Select(a => a.StructuredLearningDocumentSectionId))
            .Concat(roundRows.Select(r => r.StructuredLearningDocumentSectionId))
            .Concat(usageRows.Select(u => u.StructuredLearningDocumentSectionId!.Value))
            .Distinct()
            .ToList();

        if (sectionIds.Count == 0) return [];

        // Azure Speech (TextToSpeech) audio is generated once per engram and
        // then reused by whichever student plays it back — it is a shared
        // content cost, not this one person's own spend. Unlike every other
        // metric here (Recall/Assessment/Voice usage — real per-student
        // interaction), TTS usage is rolled up for the WHOLE engram across
        // every student who triggered it, not filtered to this personId
        // (2026-10-03 — otherwise a student who never personally generated
        // narration audio always saw $0.0000 even when the engram itself
        // has real Azure Speech spend from other students).
        var ttsUsageRows = await _dbContext.StructuredLearningEngramRuntimeUsages
            .AsNoTracking()
            .Where(u => u.Channel == "TextToSpeech" && u.StructuredLearningDocumentSectionId != null && sectionIds.Contains(u.StructuredLearningDocumentSectionId!.Value))
            .ToListAsync(cancellationToken);

        var sections = await _dbContext.StructuredLearningDocumentSections
            .AsNoTracking()
            .Where(s => sectionIds.Contains(s.StructuredLearningDocumentSectionId))
            .Select(s => new { s.StructuredLearningDocumentSectionId, s.StructuredLearningDocumentId, s.ChapterTitle, s.SubchapterTitle, s.SortOrder })
            .ToListAsync(cancellationToken);

        var documentIds = sections.Select(s => s.StructuredLearningDocumentId).Distinct().ToList();
        var documentNames = await _dbContext.StructuredLearningDocuments
            .AsNoTracking()
            .Where(d => documentIds.Contains(d.StructuredLearningDocumentId))
            .Select(d => new { d.StructuredLearningDocumentId, d.DocumentName })
            .ToDictionaryAsync(d => d.StructuredLearningDocumentId, d => d.DocumentName, cancellationToken);

        var result = new List<PersonEngramStatRow>();
        foreach (var section in sections)
        {
            var sectionId = section.StructuredLearningDocumentSectionId;
            var stepsForSection = stepRows.Where(s => s.StructuredLearningDocumentSectionId == sectionId).ToList();
            var stepStats = BuildStepStats(stepsForSection, stepEndBounds);
            var recallScores = recallRows.Where(a => a.StructuredLearningDocumentSectionId == sectionId).Select(a => a.RecallScore).ToList();
            var rounds = roundRows.Where(r => r.StructuredLearningDocumentSectionId == sectionId).ToList();
            var usage = usageRows.Where(u => u.StructuredLearningDocumentSectionId == sectionId).ToList();
            var ttsUsageForSection = ttsUsageRows.Where(u => u.StructuredLearningDocumentSectionId == sectionId).ToList();

            result.Add(new PersonEngramStatRow
            {
                StructuredLearningDocumentId = section.StructuredLearningDocumentId,
                DocumentName = documentNames.GetValueOrDefault(section.StructuredLearningDocumentId, string.Empty),
                StructuredLearningDocumentSectionId = sectionId,
                ChapterTitle = section.ChapterTitle,
                SubchapterTitle = section.SubchapterTitle,
                SortOrder = section.SortOrder,
                TotalSessionsVisited = stepsForSection.Select(s => s.StructuredLearningEngramSessionId).Distinct().Count(),
                TotalTimeSeconds = (int)(stepStats.Sum(s => s.DurationMilliseconds) / 1000),
                VoiceSessionCount = usage.Count(u => u.Channel == "Voice" && u.DurationSeconds > 0),
                Recall = BuildRecallStat(recallScores),
                Assessment = BuildAssessmentStat(rounds),
                Usage = BuildUsageStats(usage),
                UsageCostBreakdown = BuildUsageCostBreakdown(usage),
                TotalInputTokens = usage.Sum(u => u.InputTokens),
                TotalOutputTokens = usage.Sum(u => u.OutputTokens),
                TextToSpeechCharacterCount = ttsUsageForSection.Sum(u => (long)u.CharacterCount),
                TextToSpeechEstimatedCostUsd = EstimateTextToSpeechCost(ttsUsageForSection),
            });
        }

        return result.OrderBy(r => r.DocumentName).ThenBy(r => r.SortOrder).ToList();
    }

    /// <summary>One engram's latest attempt for one student — course name,
    /// engram title, order, score, status, and completion date. The single
    /// shared shape both <see cref="TecContigoContextBuilder"/> and
    /// <see cref="BuddyContextBuilder"/> format into their own
    /// bilingual text, instead of each re-querying/duplicating this same
    /// "latest round per section" reduction (2026-10-03).</summary>
    public sealed class PersonEngramCompletionRow
    {
        public Guid StructuredLearningDocumentSectionId { get; set; }
        public string CourseName { get; set; } = string.Empty;
        public string EngramTitle { get; set; } = string.Empty;
        public int SortOrder { get; set; }
        public int? FinalScore { get; set; }
        public string Status { get; set; } = string.Empty;
        public DateTime CompletedDate { get; set; }
    }

    /// <summary>Every Structured Learning engram this person has attempted,
    /// reduced to each section's single latest round — the shared source of
    /// truth for "how many/which engrams has this person completed",
    /// consumed by both tecBot's and Buddy's context builders so neither
    /// hand-rolls its own copy of this query.</summary>
    public async Task<List<PersonEngramCompletionRow>> GetPersonEngramCompletionsAsync(Guid personId, CancellationToken cancellationToken)
    {
        var allRounds = await _dbContext.StructuredLearningAssessmentRounds
            .AsNoTracking()
            .Where(round => round.PersonId == personId)
            .Select(round => new
            {
                round.StructuredLearningDocumentSectionId,
                CourseName = round.Section.Document.DocumentName,
                EngramTitle = round.Section.SubchapterTitle,
                round.Section.SortOrder,
                round.FinalScore,
                Status = round.Status.ToString(),
                round.CompletedDate,
                round.CreatedDate,
            })
            .ToListAsync(cancellationToken);

        return allRounds
            .GroupBy(round => round.StructuredLearningDocumentSectionId)
            .Select(group => group.OrderByDescending(round => round.CreatedDate).First())
            .Select(round => new PersonEngramCompletionRow
            {
                StructuredLearningDocumentSectionId = round.StructuredLearningDocumentSectionId,
                CourseName = round.CourseName,
                EngramTitle = round.EngramTitle,
                SortOrder = round.SortOrder,
                FinalScore = round.FinalScore,
                Status = round.Status,
                CompletedDate = round.CompletedDate ?? round.CreatedDate,
            })
            .ToList();
    }

    /// <summary>Full stats for ONE course-visit session — duration, per-step
    /// timing, Recall pass/fail counts, Assessment pass/fail counts, tokens.</summary>
    public async Task<SessionStatsResult?> GetSessionStatsAsync(Guid sessionId, CancellationToken cancellationToken)
    {
        var session = await _dbContext.StructuredLearningEngramSessions
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.StructuredLearningEngramSessionId == sessionId, cancellationToken);
        if (session is null) return null;

        var stepRows = await _dbContext.StructuredLearningEngramSessionSteps
            .AsNoTracking()
            .Where(s => s.StructuredLearningEngramSessionId == sessionId)
            .ToListAsync(cancellationToken);

        var recallAttempts = await _dbContext.StructuredLearningRecallAttempts
            .AsNoTracking()
            .Where(a => a.StructuredLearningEngramSessionId == sessionId)
            .Select(a => a.RecallScore)
            .ToListAsync(cancellationToken);

        var rounds = await _dbContext.StructuredLearningAssessmentRounds
            .AsNoTracking()
            .Include(r => r.Questions)
            .Where(r => r.StructuredLearningEngramSessionId == sessionId)
            .ToListAsync(cancellationToken);

        var usageRows = await _dbContext.StructuredLearningEngramRuntimeUsages
            .AsNoTracking()
            .Where(u => u.StructuredLearningEngramSessionId == sessionId)
            .ToListAsync(cancellationToken);

        var steps = BuildStepStats(stepRows, sessionId, session.CompletedDate ?? session.LastActivityDate);
        return new SessionStatsResult
        {
            StructuredLearningEngramSessionId = session.StructuredLearningEngramSessionId,
            StartedDate = session.StartedDate,
            CompletedDate = session.CompletedDate,
            DurationSeconds = (int)(steps.Sum(s => s.DurationMilliseconds) / 1000),
            Steps = steps,
            Recall = BuildRecallStat(recallAttempts),
            Assessment = BuildAssessmentStat(rounds),
            Usage = BuildUsageStats(usageRows),
        };
    }

    /// <summary>Aggregated stats for ONE engram (section) across every
    /// session and student that ever visited it.</summary>
    /// <summary>Aggregated stats for ONE engram (section) — across every
    /// session/student that ever visited it when <paramref name="personId"/>
    /// is null, or scoped to just that one person's own sessions/attempts/
    /// rounds/usage when provided (2026-10-03, powers the admin "per user"
    /// course dashboard).</summary>
    public async Task<EngramStatsResult> GetEngramStatsAsync(Guid sectionId, Guid? personId, CancellationToken cancellationToken)
    {
        var stepRowsQuery = _dbContext.StructuredLearningEngramSessionSteps
            .AsNoTracking()
            .Where(s => s.StructuredLearningDocumentSectionId == sectionId);
        var stepRows = personId is null
            ? await stepRowsQuery.ToListAsync(cancellationToken)
            : await (
                from step in stepRowsQuery
                join session in _dbContext.StructuredLearningEngramSessions.AsNoTracking()
                    on step.StructuredLearningEngramSessionId equals session.StructuredLearningEngramSessionId
                where session.PersonId == personId.Value
                select step
            ).ToListAsync(cancellationToken);

        var recallAttemptsQuery = _dbContext.StructuredLearningRecallAttempts
            .AsNoTracking()
            .Where(a => a.StructuredLearningDocumentSectionId == sectionId);
        if (personId is not null) recallAttemptsQuery = recallAttemptsQuery.Where(a => a.PersonId == personId.Value);
        var recallAttempts = await recallAttemptsQuery.Select(a => a.RecallScore).ToListAsync(cancellationToken);

        var roundsQuery = _dbContext.StructuredLearningAssessmentRounds
            .AsNoTracking()
            .Include(r => r.Questions)
            .Where(r => r.StructuredLearningDocumentSectionId == sectionId);
        if (personId is not null) roundsQuery = roundsQuery.Where(r => r.PersonId == personId.Value);
        var rounds = await roundsQuery.ToListAsync(cancellationToken);

        var usageRowsQuery = _dbContext.StructuredLearningEngramRuntimeUsages
            .AsNoTracking()
            .Where(u => u.StructuredLearningDocumentSectionId == sectionId);
        if (personId is not null) usageRowsQuery = usageRowsQuery.Where(u => u.PersonId == personId.Value);
        var usageRows = await usageRowsQuery.ToListAsync(cancellationToken);

        var stepEndBounds = await GetStepEndBoundsAsync(stepRows, cancellationToken);
        var stepStats = BuildStepStats(stepRows, stepEndBounds);

        var totalTimeSeconds = (int)(stepStats.Sum(s => s.DurationMilliseconds) / 1000);
        var sessionCount = stepRows.Select(s => s.StructuredLearningEngramSessionId).Distinct().Count();

        return new EngramStatsResult
        {
            StructuredLearningDocumentSectionId = sectionId,
            TotalSessionsVisited = sessionCount,
            TotalTimeSeconds = totalTimeSeconds,
            VoiceSessionCount = usageRows.Count(u => u.Channel == "Voice" && u.DurationSeconds > 0),
            AverageTimeSecondsPerVisit = sessionCount == 0 ? 0 : totalTimeSeconds / sessionCount,
            TotalInputTokens = usageRows.Sum(u => u.InputTokens),
            TotalOutputTokens = usageRows.Sum(u => u.OutputTokens),
            EstimatedCostUsd = EstimateUsageCost(usageRows),
            TextToSpeechCharacterCount = usageRows.Where(u => u.Channel == "TextToSpeech").Sum(u => (long)u.CharacterCount),
            TextToSpeechEstimatedCostUsd = EstimateTextToSpeechCost(usageRows),
            UnassignedInputTokens = usageRows.Where(u => !CanonicalStepTypes.Contains(u.StepType ?? string.Empty)).Sum(u => u.InputTokens),
            UnassignedOutputTokens = usageRows.Where(u => !CanonicalStepTypes.Contains(u.StepType ?? string.Empty)).Sum(u => u.OutputTokens),
            StepBreakdown = stepStats,
            StepSummaries = BuildStepSummaries(stepStats, usageRows),
            Recall = BuildRecallStat(recallAttempts),
            Assessment = BuildAssessmentStat(rounds),
            Usage = BuildUsageStats(usageRows),
            UsageCostBreakdown = BuildUsageCostBreakdown(usageRows),
        };
    }

    /// <summary>Back-compat overload — stats across every session/student.</summary>
    public Task<EngramStatsResult> GetEngramStatsAsync(Guid sectionId, CancellationToken cancellationToken) =>
        GetEngramStatsAsync(sectionId, personId: null, cancellationToken);

    /// <summary>Full cross-course learning dashboard for ONE person
    /// (2026-10-03) — discovers every course the person is enrolled in OR
    /// has any real activity on (sessions/Recall/Assessment/usage), then
    /// bulk-loads (not per-section looped) every stats row scoped to that
    /// person across all those courses' sections, and rolls it up both
    /// overall and per-course. Powers the admin "Users" person detail
    /// page's "Dashboard" tab (KPIs + bar/pie charts).</summary>
    public async Task<PersonLearningDashboardResult> GetPersonLearningDashboardAsync(Guid personId, CancellationToken cancellationToken)
    {
        var enrolledDocIds = await _dbContext.StructuredLearningDocumentEnrollments
            .AsNoTracking()
            .Where(e => e.PersonId == personId)
            .Select(e => e.StructuredLearningDocumentId)
            .ToListAsync(cancellationToken);

        var sessionSectionIds = await (
            from step in _dbContext.StructuredLearningEngramSessionSteps.AsNoTracking()
            join session in _dbContext.StructuredLearningEngramSessions.AsNoTracking()
                on step.StructuredLearningEngramSessionId equals session.StructuredLearningEngramSessionId
            where session.PersonId == personId && step.StructuredLearningDocumentSectionId != null
            select step.StructuredLearningDocumentSectionId!.Value
        ).Distinct().ToListAsync(cancellationToken);

        var recallSectionIds = await _dbContext.StructuredLearningRecallAttempts
            .AsNoTracking()
            .Where(a => a.PersonId == personId)
            .Select(a => a.StructuredLearningDocumentSectionId)
            .Distinct()
            .ToListAsync(cancellationToken);

        var roundSectionIds = await _dbContext.StructuredLearningAssessmentRounds
            .AsNoTracking()
            .Where(r => r.PersonId == personId)
            .Select(r => r.StructuredLearningDocumentSectionId)
            .Distinct()
            .ToListAsync(cancellationToken);

        var usageSectionIds = await _dbContext.StructuredLearningEngramRuntimeUsages
            .AsNoTracking()
            .Where(u => u.PersonId == personId && u.StructuredLearningDocumentSectionId != null)
            .Select(u => u.StructuredLearningDocumentSectionId!.Value)
            .Distinct()
            .ToListAsync(cancellationToken);

        var touchedSectionIds = sessionSectionIds
            .Concat(recallSectionIds)
            .Concat(roundSectionIds)
            .Concat(usageSectionIds)
            .Distinct()
            .ToList();

        var docIdsFromActivity = touchedSectionIds.Count == 0
            ? []
            : await _dbContext.StructuredLearningDocumentSections
                .AsNoTracking()
                .Where(s => touchedSectionIds.Contains(s.StructuredLearningDocumentSectionId))
                .Select(s => s.StructuredLearningDocumentId)
                .Distinct()
                .ToListAsync(cancellationToken);

        var allDocIds = docIdsFromActivity.Concat(enrolledDocIds).Distinct().ToList();
        if (allDocIds.Count == 0) return new PersonLearningDashboardResult();

        var documents = await _dbContext.StructuredLearningDocuments
            .AsNoTracking()
            .Include(d => d.Sections)
            .Where(d => allDocIds.Contains(d.StructuredLearningDocumentId))
            .ToListAsync(cancellationToken);

        var allSectionIds = documents.SelectMany(d => d.Sections.Select(s => s.StructuredLearningDocumentSectionId)).ToList();

        var stepRows = allSectionIds.Count == 0
            ? []
            : await (
                from step in _dbContext.StructuredLearningEngramSessionSteps.AsNoTracking()
                join session in _dbContext.StructuredLearningEngramSessions.AsNoTracking()
                    on step.StructuredLearningEngramSessionId equals session.StructuredLearningEngramSessionId
                where session.PersonId == personId
                    && step.StructuredLearningDocumentSectionId != null
                    && allSectionIds.Contains(step.StructuredLearningDocumentSectionId!.Value)
                select step
            ).ToListAsync(cancellationToken);

        var recallRows = allSectionIds.Count == 0
            ? []
            : await _dbContext.StructuredLearningRecallAttempts
                .AsNoTracking()
                .Where(a => a.PersonId == personId && allSectionIds.Contains(a.StructuredLearningDocumentSectionId))
                .ToListAsync(cancellationToken);

        var roundRows = allSectionIds.Count == 0
            ? []
            : await _dbContext.StructuredLearningAssessmentRounds
                .AsNoTracking()
                .Include(r => r.Questions)
                .Where(r => r.PersonId == personId && allSectionIds.Contains(r.StructuredLearningDocumentSectionId))
                .ToListAsync(cancellationToken);

        var usageRows = allSectionIds.Count == 0
            ? []
            : await _dbContext.StructuredLearningEngramRuntimeUsages
                .AsNoTracking()
                .Where(u => u.PersonId == personId && u.StructuredLearningDocumentSectionId != null && allSectionIds.Contains(u.StructuredLearningDocumentSectionId!.Value))
                .ToListAsync(cancellationToken);

        var stepEndBounds = await GetStepEndBoundsAsync(stepRows, cancellationToken);
        var stepStats = BuildStepStats(stepRows, stepEndBounds);

        var courses = new List<PersonCourseDashboardRow>();
        foreach (var document in documents)
        {
            var sectionIdsForDoc = document.Sections.Select(s => s.StructuredLearningDocumentSectionId).ToHashSet();
            var docSteps = stepStats.Where(s => s.StructuredLearningDocumentSectionId.HasValue && sectionIdsForDoc.Contains(s.StructuredLearningDocumentSectionId.Value)).ToList();
            var docUsage = usageRows.Where(u => u.StructuredLearningDocumentSectionId.HasValue && sectionIdsForDoc.Contains(u.StructuredLearningDocumentSectionId.Value)).ToList();
            var docRounds = roundRows.Where(r => sectionIdsForDoc.Contains(r.StructuredLearningDocumentSectionId)).ToList();
            var completedSectionCount = docRounds
                .Where(r => r.Status == StructuredLearningAssessmentRoundStatus.Passed)
                .Select(r => r.StructuredLearningDocumentSectionId)
                .Distinct()
                .Count();
            var sectionCount = document.Sections.Count;

            courses.Add(new PersonCourseDashboardRow
            {
                StructuredLearningDocumentId = document.StructuredLearningDocumentId,
                DocumentName = document.DocumentName,
                SectionCount = sectionCount,
                CompletedSectionCount = completedSectionCount,
                IsCompleted = sectionCount > 0 && completedSectionCount >= sectionCount,
                TotalTimeSeconds = (int)(docSteps.Sum(s => s.DurationMilliseconds) / 1000),
                TotalInputTokens = docUsage.Sum(u => u.InputTokens),
                TotalOutputTokens = docUsage.Sum(u => u.OutputTokens),
                EstimatedCostUsd = EstimateUsageCost(docUsage),
            });
        }

        return new PersonLearningDashboardResult
        {
            CoursesCompleted = courses.Count(c => c.IsCompleted),
            CoursesInProgress = courses.Count(c => !c.IsCompleted),
            TotalEngramsCompleted = courses.Sum(c => c.CompletedSectionCount),
            TotalEngramsAvailable = courses.Sum(c => c.SectionCount),
            TotalInputTokens = usageRows.Sum(u => u.InputTokens),
            TotalOutputTokens = usageRows.Sum(u => u.OutputTokens),
            CourseEstimatedCostUsd = EstimateUsageCost(usageRows),
            TotalEstimatedCostUsd = EstimateUsageCost(usageRows), // Buddy cost merged in by GetPersonLearningDashboardFunction.
            TotalTimeSeconds = (int)(stepStats.Sum(s => s.DurationMilliseconds) / 1000), // Buddy time merged in by the Function too.
            Recall = BuildRecallStat(recallRows.Select(r => r.RecallScore).ToList()),
            Assessment = BuildAssessmentStat(roundRows),
            Courses = courses.OrderByDescending(c => c.TotalInputTokens + c.TotalOutputTokens).ToList(),
        };
    }

    /// <summary>Loads the whole course timeline so a step ends no later than
    /// the next step, even in another engram. Repairs reporting for historical
    /// missing or late completion events without rewriting stored timestamps.</summary>
    private async Task<Dictionary<Guid, DateTime>> GetStepEndBoundsAsync(List<StructuredLearningEngramSessionStep> rows, CancellationToken cancellationToken)
    {
        var sessionIds = rows.Select(s => s.StructuredLearningEngramSessionId).Distinct().ToList();
        if (sessionIds.Count == 0) return [];
        var sessionEndBounds = await _dbContext.StructuredLearningEngramSessions
            .AsNoTracking()
            .Where(s => sessionIds.Contains(s.StructuredLearningEngramSessionId))
            .ToDictionaryAsync(s => s.StructuredLearningEngramSessionId, s => s.CompletedDate ?? s.LastActivityDate, cancellationToken);
        var timeline = await _dbContext.StructuredLearningEngramSessionSteps
            .AsNoTracking()
            .Where(s => sessionIds.Contains(s.StructuredLearningEngramSessionId))
            .ToListAsync(cancellationToken);
        return BuildStepEndBounds(timeline, sessionEndBounds);
    }

    private static Dictionary<Guid, DateTime> BuildStepEndBounds(
        List<StructuredLearningEngramSessionStep> rows, Dictionary<Guid, DateTime> sessionEndBounds)
    {
        var bounds = new Dictionary<Guid, DateTime>();
        foreach (var sessionSteps in rows.GroupBy(s => s.StructuredLearningEngramSessionId))
        {
            var starts = sessionSteps.GroupBy(s => s.StartedDate).OrderBy(g => g.Key).ToList();
            var sessionEnd = sessionEndBounds.GetValueOrDefault(sessionSteps.Key, DateTime.UtcNow);
            for (var i = 0; i < starts.Count; i++)
            {
                var end = i + 1 < starts.Count && starts[i + 1].Key < sessionEnd
                    ? starts[i + 1].Key : sessionEnd;
                foreach (var step in starts[i])
                {
                    bounds[step.StructuredLearningEngramSessionStepId] = end;
                }
            }
        }
        return bounds;
    }

    private static List<StepStat> BuildStepStats(List<StructuredLearningEngramSessionStep> rows, Dictionary<Guid, DateTime> stepEndBounds)
    {
        var now = DateTime.UtcNow;
        return rows.Select(s =>
        {
            var endBound = stepEndBounds.GetValueOrDefault(s.StructuredLearningEngramSessionStepId, now);
            if (s.CompletedDate is DateTime completed && completed < endBound) endBound = completed;
            if (endBound > now) endBound = now;
            var durationMilliseconds = s.ActiveDurationMilliseconds
                ?? Math.Max(0, (long)(endBound - s.StartedDate).TotalMilliseconds);
            return new StepStat
            {
                SessionId = s.StructuredLearningEngramSessionId,
                StructuredLearningDocumentSectionId = s.StructuredLearningDocumentSectionId,
                StepType = s.StepType,
                StartedDate = s.StartedDate,
                CompletedDate = s.CompletedDate,
                DurationSeconds = (int)(durationMilliseconds / 1000),
                DurationMilliseconds = durationMilliseconds,
                IsEstimated = s.ActiveDurationMilliseconds == null,
            };
        }).ToList();
    }

    /// <summary>Overload for the single-session path, which already knows
    /// its own end boundary without a lookup.</summary>
    private static List<StepStat> BuildStepStats(List<StructuredLearningEngramSessionStep> rows, Guid sessionId, DateTime endBound) =>
        BuildStepStats(rows, BuildStepEndBounds(rows, new Dictionary<Guid, DateTime> { [sessionId] = endBound }));

    internal static int CalculateSessionDuration(List<StructuredLearningEngramSessionStep> rows, Guid sessionId, DateTime endBound) =>
        (int)(BuildStepStats(rows, sessionId, endBound).Sum(s => s.DurationMilliseconds) / 1000);

    /// <summary>One row per canonical pedagogy step (fixed order, always all
    /// 6 even with zero data) — merges step timing with token usage now
    /// tagged by StepType, split by Voice/Text channel, plus model name(s)
    /// and estimated cost via <see cref="TokenCostEstimator"/>.</summary>
    private static readonly string[] CanonicalStepTypes = ["Hypothesis", "Teaching", "DeepDive", "Production", "Recall", "Assessment", "Practice"];

    private List<StepSummary> BuildStepSummaries(List<StepStat> stepStats, List<StructuredLearningEngramRuntimeUsage> usageRows)
    {
        return CanonicalStepTypes.Select(stepType =>
        {
            var matchingSteps = stepStats.Where(s => s.StepType == stepType).ToList();
            var matchingUsage = usageRows.Where(u => u.StepType == stepType).ToList();
            return new StepSummary
            {
                StepType = stepType,
                SessionsCount = matchingSteps.Select(s => s.SessionId).Distinct().Count(),
                TotalDurationSeconds = (int)(matchingSteps.Sum(s => s.DurationMilliseconds) / 1000),
                AverageDurationSeconds = matchingSteps.Count == 0 ? 0
                    : (int)(matchingSteps.Sum(s => s.DurationMilliseconds) / 1000
                        / matchingSteps.Select(s => s.SessionId).Distinct().Count()),
                HasEstimatedTiming = matchingSteps.Any(s => s.IsEstimated),
                InputTokens = matchingUsage.Sum(u => u.InputTokens),
                OutputTokens = matchingUsage.Sum(u => u.OutputTokens),
                VoiceInputTokens = matchingUsage.Where(u => u.Channel == "Voice").Sum(u => u.InputTokens),
                VoiceOutputTokens = matchingUsage.Where(u => u.Channel == "Voice").Sum(u => u.OutputTokens),
                TextInputTokens = matchingUsage.Where(u => u.Channel == "Text").Sum(u => u.InputTokens),
                TextOutputTokens = matchingUsage.Where(u => u.Channel == "Text").Sum(u => u.OutputTokens),
                ModelNames = string.Join(", ", matchingUsage.Select(u => u.ModelName).Where(m => !string.IsNullOrWhiteSpace(m)).Distinct()),
                EstimatedCostUsd = EstimateUsageCost(matchingUsage),
            };
        }).ToList();
    }

    private List<UsageCostStat> BuildUsageCostBreakdown(List<StructuredLearningEngramRuntimeUsage> usageRows)
    {
        return usageRows
            .GroupBy(u => new
            {
                StepType = string.IsNullOrWhiteSpace(u.StepType) ? "(unassigned)" : u.StepType!,
                u.Channel,
                ModelName = string.IsNullOrWhiteSpace(u.ModelName) ? "(unknown model)" : u.ModelName!,
            })
            .Select(group =>
            {
                if (group.Key.Channel == "TextToSpeech")
                {
                    var characters = group.Sum(u => (long)u.CharacterCount);
                    return new UsageCostStat
                    {
                        StepType = group.Key.StepType,
                        Channel = group.Key.Channel,
                        ModelName = group.Key.ModelName,
                        CallCount = group.Count(),
                        TotalCostUsd = Math.Round(characters / 1_000_000m
                            * ReadRate("AgentPricing:AzureSpeechNeuralPerMillionCharactersUsd", 16m), 4),
                    };
                }
                if (group.Key.Channel == "Image")
                {
                    var imageCount = group.Sum(u => Math.Max(1, u.CharacterCount));
                    var imageRate = ReadRate("AgentPricing:PerImage", 0.04m);
                    return new UsageCostStat
                    {
                        StepType = group.Key.StepType,
                        Channel = group.Key.Channel,
                        ModelName = group.Key.ModelName,
                        CallCount = group.Count(),
                        InputTokens = 0,
                        OutputTokens = 0,
                        TotalCostUsd = imageCount * imageRate,
                    };
                }
                if (group.Key.Channel == "Voice")
                {
                    var voiceCost = EstimateRealtimeVoiceCost(group.ToList());
                    return new UsageCostStat
                    {
                        StepType = group.Key.StepType,
                        Channel = group.Key.Channel,
                        ModelName = group.Key.ModelName,
                        CallCount = group.Count(),
                        InputTokens = group.Sum(u => u.InputTokens),
                        OutputTokens = group.Sum(u => u.OutputTokens),
                        TotalCostUsd = voiceCost,
                    };
                }
                var modelUsage = group.Select(u => new AgentTokenUsage
                {
                    AgentName = "StructuredLearningQaProfessorAgent",
                    ModelName = group.Key.ModelName == "(unknown model)" ? string.Empty : group.Key.ModelName,
                    InputTokens = u.InputTokens,
                    OutputTokens = u.OutputTokens,
                }).ToList();
                var pricing = TokenCostEstimator.EstimateByModel(modelUsage, _configuration).Single();
                var inputTokens = group.Sum(u => u.InputTokens);
                var outputTokens = group.Sum(u => u.OutputTokens);
                var inputCostUsd = inputTokens / 1_000_000m * pricing.InputRatePerMillionTokens;
                var outputCostUsd = outputTokens / 1_000_000m * pricing.OutputRatePerMillionTokens;

                return new UsageCostStat
                {
                    StepType = group.Key.StepType,
                    Channel = group.Key.Channel,
                    ModelName = group.Key.ModelName,
                    CallCount = group.Count(),
                    InputTokens = inputTokens,
                    InputRatePerMillionTokens = pricing.InputRatePerMillionTokens,
                    InputCostUsd = inputCostUsd,
                    OutputTokens = outputTokens,
                    OutputRatePerMillionTokens = pricing.OutputRatePerMillionTokens,
                    OutputCostUsd = outputCostUsd,
                    TotalCostUsd = inputCostUsd + outputCostUsd,
                };
            })
            .OrderByDescending(row => row.TotalCostUsd)
            .ToList();
    }

    /// <summary>Real USD estimate for a set of usage rows, via the same
    /// per-model rate table every other cost dashboard in this app uses.</summary>
    public decimal EstimateUsageCost(List<StructuredLearningEngramRuntimeUsage> usageRows)
    {
        var tokenUsage = usageRows
            .Where(u => u.Channel is "Text" or "PracticeCreate" or "PracticeGrade" or "PracticeImprove")
            .Select(u => new AgentTokenUsage
            {
                AgentName = "StructuredLearningQaProfessorAgent",
                ModelName = u.ModelName ?? string.Empty,
                InputTokens = u.InputTokens,
                CachedInputTokens = u.CachedInputTokens,
                OutputTokens = u.OutputTokens,
            })
            .ToList();
        return TokenCostEstimator.Estimate(tokenUsage, illustrationsGeneratedCount: 0, _configuration).TotalCostUsd
            + EstimateTextToSpeechCost(usageRows)
            + EstimateRealtimeVoiceCost(usageRows.Where(u => u.Channel == "Voice").ToList())
            + usageRows.Where(u => u.Channel == "Image").Sum(u => Math.Max(1, u.CharacterCount)) * ReadRate("AgentPricing:PerImage", 0.04m);
    }

    private decimal EstimateRealtimeVoiceCost(List<StructuredLearningEngramRuntimeUsage> rows) =>
        rows.Sum(row =>
        {
            var model = string.IsNullOrWhiteSpace(row.ModelName) ? "gpt-realtime-mini" : row.ModelName;
            var prefix = $"AgentPricing:Models:{model}";
            return (row.AudioInputTokens - row.CachedAudioInputTokens) / 1_000_000m
                    * ReadRate($"{prefix}:AudioInputPerMillionTokens", 10.00m)
                + row.CachedAudioInputTokens / 1_000_000m
                    * ReadRate($"{prefix}:CachedAudioInputPerMillionTokens", 0.30m)
                + row.AudioOutputTokens / 1_000_000m
                    * ReadRate($"{prefix}:AudioOutputPerMillionTokens", 20.00m)
                + (row.TextInputTokens - row.CachedTextInputTokens) / 1_000_000m
                    * ReadRate($"{prefix}:TextInputPerMillionTokens", 0.60m)
                + row.CachedTextInputTokens / 1_000_000m
                    * ReadRate($"{prefix}:CachedTextInputPerMillionTokens", 0.06m)
                + row.TextOutputTokens / 1_000_000m
                    * ReadRate($"{prefix}:TextOutputPerMillionTokens", 2.40m)
                + row.DurationSeconds / 60m
                    * ReadRate("AgentPricing:Whisper1PerMinuteUsd", 0.006m);
        });

    private decimal ReadRate(string key, decimal fallback)
    {
        var raw = _configuration[key];
        return decimal.TryParse(raw, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var configured)
            ? configured
            : fallback;
    }

    private decimal EstimateTextToSpeechCost(List<StructuredLearningEngramRuntimeUsage> usageRows)
    {
        var raw = _configuration["AgentPricing:AzureSpeechNeuralPerMillionCharactersUsd"];
        var rate = decimal.TryParse(raw, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var configured)
            ? configured
            : 16m;
        return Math.Round(usageRows.Where(u => u.Channel == "TextToSpeech")
            .Sum(u => (decimal)u.CharacterCount) / 1_000_000m * rate, 4);
    }


    private static RecallStat BuildRecallStat(List<int> scores) => new()
    {
        AttemptsCount = scores.Count,
        MasteredCount = scores.Count(s => RecallLoopGate.IsMastered(s)),
        FailedCount = scores.Count(s => !RecallLoopGate.IsMastered(s)),
        AverageScore = scores.Count == 0 ? null : scores.Average()
    };

    private static AssessmentStat BuildAssessmentStat(List<StructuredLearningAssessmentRound> rounds) => new()
    {
        RoundsCount = rounds.Count,
        PassedRounds = rounds.Count(r => r.Status == StructuredLearningAssessmentRoundStatus.Passed),
        FailedRounds = rounds.Count(r => r.Status == StructuredLearningAssessmentRoundStatus.Failed),
        QuestionsCount = rounds.Sum(r => r.Questions.Count),
        IncorrectAnswers = rounds.Sum(r => r.Questions.Count(q => q.Correctness == StructuredLearningAssessmentAnswerCorrectness.Incorrect))
    };

    private List<UsageStat> BuildUsageStats(List<StructuredLearningEngramRuntimeUsage> rows) =>
        rows.GroupBy(u => new { u.Channel, u.ModelName })
            .Select(g => new UsageStat
            {
                Channel = g.Key.Channel,
                ModelName = g.Key.ModelName,
                InputTokens = g.Sum(u => u.InputTokens),
                OutputTokens = g.Sum(u => u.OutputTokens),
                DurationSeconds = g.Sum(u => u.DurationSeconds),
                CallCount = g.Count(),
                EstimatedCostUsd = EstimateUsageCost(g.ToList()),
            }).ToList();

    /// <summary>Real "Reactivar Engrama" (Brain spaced-repetition review)
    /// spend for ONE person (2026-10-04) — reads every row ever recorded
    /// in <see cref="Models.Learning.EngramReviewSessionUsage"/> for them,
    /// groups by node, and converts duration into $ using the same
    /// Realtime-per-minute rate as every other voice feature. Real
    /// measured data only — no proxy, since this table is only populated
    /// by actual session teardowns.</summary>
    public async Task<PersonEngramReviewUsageResult> GetPersonEngramReviewUsageAsync(Guid personId, CancellationToken cancellationToken)
    {
        var rows = await _dbContext.EngramReviewSessionUsages
            .AsNoTracking()
            .Where(u => u.PersonId == personId)
            .ToListAsync(cancellationToken);

        var result = new PersonEngramReviewUsageResult
        {
            TotalSessions = rows.Count,
            TotalDurationSeconds = rows.Sum(r => r.DurationSeconds),
        };

        var realtimePerMinuteUsd = ReadDecimalConfig("AgentPricing:RealtimePerMinuteUsd", 0.045m);
        result.EstimatedCostUsd = Math.Round(result.TotalDurationSeconds / 60m * realtimePerMinuteUsd, 4);

        var nodeIds = rows.Where(r => r.CapabilityGraphNodeId.HasValue)
            .Select(r => r.CapabilityGraphNodeId!.Value)
            .Distinct()
            .ToList();

        var nodeNames = nodeIds.Count == 0
            ? new Dictionary<Guid, string>()
            : await _dbContext.CapabilityGraphNodes
                .AsNoTracking()
                .Where(n => nodeIds.Contains(n.CapabilityGraphNodeId))
                .Select(n => new { n.CapabilityGraphNodeId, n.Name })
                .ToDictionaryAsync(n => n.CapabilityGraphNodeId, n => n.Name, cancellationToken);

        result.Nodes = rows
            .Where(r => r.CapabilityGraphNodeId.HasValue)
            .GroupBy(r => r.CapabilityGraphNodeId!.Value)
            .Select(g =>
            {
                var durationSeconds = g.Sum(r => r.DurationSeconds);
                return new PersonEngramReviewNodeRow
                {
                    CapabilityGraphNodeId = g.Key,
                    NodeName = nodeNames.TryGetValue(g.Key, out var name) ? name : "—",
                    SessionCount = g.Count(),
                    TotalDurationSeconds = durationSeconds,
                    EstimatedCostUsd = Math.Round(durationSeconds / 60m * realtimePerMinuteUsd, 4),
                };
            })
            .OrderByDescending(n => n.EstimatedCostUsd)
            .ToList();

        return result;
    }

    private decimal ReadDecimalConfig(string key, decimal fallback)
    {
        var raw = _configuration[key];
        return decimal.TryParse(raw, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var value)
            ? value
            : fallback;
    }
}
