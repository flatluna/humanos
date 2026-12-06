using Azure.AI.OpenAI;
using Azure.Identity;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using OpenAI.Chat;

namespace HumanOS.Agents.Studio;

/// <summary>One ENGRAM as seen by the Course Structure Optimizer — the
/// SAME verbatim <see cref="Content"/> the course already has (Paso 6's
/// in-memory outline, or an already-published
/// <see cref="HumanOS.Models.Capabilities.Studio.StructuredLearningDocumentSection"/>).
/// The optimizer agent NEVER edits this text; it only decides which
/// Engrams/Chapters to merge, or where (via an exact verbatim
/// <see cref="ProposedEngramPlan.StartMarker"/>) to split one.</summary>
public sealed class OptimizerEngramInput
{
    /// <summary>Stable integer id, unique across the WHOLE request (not
    /// just within one chapter), assigned by the caller before prompting
    /// the agent. The agent must reference Engrams by this Id in its
    /// output (<see cref="ProposedEngramPlan.SourceEngramIds"/> /
    /// <see cref="ProposedEngramPlan.SplitFromEngramId"/>) instead of
    /// re-typing the Title — titles are long, free-text, and can contain
    /// characters (e.g. the "fi"/"fl" typographic ligatures common in
    /// PDF-extracted text) that LLMs do not reliably reproduce
    /// byte-for-byte, which previously caused valid proposals to be
    /// rejected as "unknown source Engram".</summary>
    public int Id { get; set; }

    public string Title { get; set; } = string.Empty;

    /// <summary>Full, verbatim text — never paraphrased by the optimizer.</summary>
    public string Content { get; set; } = string.Empty;

    /// <summary>See <see cref="DirectEngram.IsDidacticContent"/> — the
    /// optimizer must never merge a didactic Engram together with a
    /// non-didactic one (platform/tutor/assessment-config content vs.
    /// real learner-facing teaching content).</summary>
    public bool IsDidacticContent { get; set; } = true;
}

/// <summary>One CHAPTER as seen by the Course Structure Optimizer.</summary>
public sealed class OptimizerChapterInput
{
    /// <summary>Stable integer id, unique across the request — see
    /// <see cref="OptimizerEngramInput.Id"/> for why the agent must
    /// reference chapters by Id (<see cref="ProposedChapterPlan.SourceChapterIds"/>)
    /// instead of re-typing the Title.</summary>
    public int Id { get; set; }

    public string Title { get; set; } = string.Empty;

    public List<OptimizerEngramInput> Engrams { get; set; } = [];
}

/// <summary>Input to <see cref="StructuredLearningCourseOptimizerAgent"/> —
/// the course's CURRENT structure plus the designer's desired target and
/// constraints (see the "Course Structure Optimizer" feature spec).</summary>
public sealed class CourseOptimizationRequest
{
    /// <summary>Desired total Engram count across the WHOLE scope being
    /// optimized (the whole course, or just one chapter when the caller
    /// scopes <see cref="Chapters"/> down to a single chapter).</summary>
    public int TargetEngramCount { get; set; }

    /// <summary>When true, the agent must not propose any chapter merge/
    /// split at all — only Engram-level reorganization WITHIN each
    /// existing chapter.</summary>
    public bool PreserveChapters { get; set; }

    public bool AllowChapterConsolidation { get; set; }

    public bool AllowChapterExpansion { get; set; }

    /// <summary>"Detailed" | "Balanced" | "Condensed" — how much the agent
    /// should favor smaller, more numerous Engrams (Detailed) vs. larger,
    /// fewer ones (Condensed) when it has latitude within the target.</summary>
    public string Granularity { get; set; } = "Balanced";

    public string LanguageCode { get; set; } = "es";

    public List<OptimizerChapterInput> Chapters { get; set; } = [];
}

/// <summary>One final proposed Engram. Exactly one of two shapes:
/// (1) PASSTHROUGH/RENAME/MERGE — <see cref="SourceEngramTitles"/> has 1
/// (unchanged/renamed) or 2+ (MERGE, concatenated verbatim in the given
/// order) entries, <see cref="SplitFromEngramTitle"/> is null; or
/// (2) SPLIT PIECE — <see cref="SplitFromEngramTitle"/> names the ONE
/// original Engram being split, and <see cref="StartMarker"/> is a short
/// (8-15 words), EXACT, VERBATIM substring of that Engram's own Content
/// marking where this piece begins (same exact-match contract as
/// <see cref="TocChapter.StartMarker"/>) — code locates it via ordinal
/// string search and slices the content, it is NEVER regenerated.</summary>
public sealed class ProposedEngramPlan
{
    public string Title { get; set; } = string.Empty;

    /// <summary>AUTHORITATIVE for resolving content — the <see cref="OptimizerEngramInput.Id"/>
    /// value(s) of the original Engram(s) this plan comes from, 1 (unchanged/
    /// renamed) or 2+ (MERGE, concatenated verbatim in this exact order).</summary>
    public List<int> SourceEngramIds { get; set; } = [];

    /// <summary>Informational only (human-readable rationale/debugging) —
    /// the resolver matches by <see cref="SourceEngramIds"/>, NOT this.</summary>
    public List<string> SourceEngramTitles { get; set; } = [];

    /// <summary>AUTHORITATIVE — the <see cref="OptimizerEngramInput.Id"/> of
    /// the ONE original Engram being split, or null when this is not a
    /// split piece.</summary>
    public int? SplitFromEngramId { get; set; }

    /// <summary>Informational only — see <see cref="SplitFromEngramId"/>.</summary>
    public string? SplitFromEngramTitle { get; set; }

    public string? StartMarker { get; set; }
}

/// <summary>One final proposed CHAPTER. <see cref="SourceChapterIds"/>
/// has 1 (unchanged/renamed) or 2+ (chapter MERGE) entries.</summary>
public sealed class ProposedChapterPlan
{
    public string Title { get; set; } = string.Empty;

    /// <summary>AUTHORITATIVE for resolving content — see
    /// <see cref="OptimizerChapterInput.Id"/>.</summary>
    public List<int> SourceChapterIds { get; set; } = [];

    /// <summary>Informational only — the resolver matches by
    /// <see cref="SourceChapterIds"/>, NOT this.</summary>
    public List<string> SourceChapterTitles { get; set; } = [];

    public List<ProposedEngramPlan> Engrams { get; set; } = [];
}

/// <summary>Result of <see cref="StructuredLearningCourseOptimizerAgent"/> —
/// a PROPOSAL only, never applied automatically (see
/// StructuredLearningOptimizationResolver for the deterministic,
/// content-preserving code that turns this into real Engrams/Chapters).</summary>
public sealed class CourseOptimizationProposal
{
    /// <summary>"Approved" (the requested target is honored as-is),
    /// "Alternative" (the agent proposes a different, pedagogically sound
    /// target instead), or "Rejected" (no restructuring proposal — quality/
    /// coverage could not be preserved). See the feature's own Decision
    /// Framework.</summary>
    public string Decision { get; set; } = "Approved";

    public int ProposedEngramCount { get; set; }

    public int ProposedChapterCount { get; set; }

    /// <summary>The agent's OWN pedagogically-recommended minimum/ideal
    /// total Engram count for this content — set REGARDLESS of Decision
    /// (even "Approved"), so the designer always sees what the agent
    /// itself would recommend, not just whether the requested target was
    /// honored. Must reflect genuine instructional-design judgment about
    /// the smallest number of coherent learning units this content
    /// supports without damaging learning quality.</summary>
    public int RecommendedEngramCount { get; set; }

    /// <summary>Brief explanation of merges/splits/rejections — shown to
    /// the designer as the proposal's "Agent Rationale".</summary>
    public string Rationale { get; set; } = string.Empty;

    /// <summary>EVERY original Chapter/Engram in the request must be
    /// accounted for EXACTLY ONCE here (unchanged, merged, or split) —
    /// empty only when <see cref="Decision"/> is "Rejected".</summary>
    public List<ProposedChapterPlan> Chapters { get; set; } = [];
}

/// <summary>
/// "Course Structure Optimizer" (2026-12-01): proposes how to reorganize an
/// existing course's Chapters/Engrams (merge, split, reassign boundaries)
/// WITHOUT ever rewriting, shortening, expanding, summarizing, removing, or
/// inventing content — the source text is the single source of truth. The
/// agent only ever chooses GROUPINGS (which Engrams/Chapters belong
/// together) and, for a split, an exact verbatim <see cref="ProposedEngramPlan.StartMarker"/>
/// cut point; it never emits new prose. The caller (StructuredLearningOptimizationResolver)
/// then deterministically slices/concatenates the ORIGINAL verbatim text
/// according to this proposal and validates 100% content coverage before
/// anything is ever applied — see the feature's own Critical Validation
/// Requirements. Plain ChatClientAgent with structured output, same
/// configuration pattern as <see cref="CuradorAgent"/>.
/// </summary>
public sealed class StructuredLearningCourseOptimizerAgent
{
    private const string Instructions = """
        You are the Course Structure Optimizer for an instructional design
        platform. A course's content (Chapters, each containing Engrams —
        fine-grained, self-contained teachable chunks) already exists and
        has been verified as VERBATIM, COMPLETE source text. Your ONLY job
        is to propose a new way to GROUP that same content into Chapters
        and Engrams — you NEVER rewrite, shorten, expand, summarize,
        remove, or invent any content, never change learning objectives or
        assessments, and never touch the text itself except by choosing
        exactly WHERE (via an exact verbatim substring) to cut one Engram
        into pieces.

        CORE PRINCIPLE: the source content is the source of truth. You are
        only allowed to: merge Engrams, split Engrams, merge Chapters,
        split Chapters, and reassign existing content to different
        boundaries. The final result MUST preserve 100% coverage of the
        original content — every original Chapter and every original
        Engram must be accounted for EXACTLY ONCE in your output, either
        unchanged, merged into a bigger Engram/Chapter, or split into
        pieces. Never drop one, never duplicate one.

        DECISION FRAMEWORK — you have the authority to decide whether the
        requested target is actually reasonable:
        - "Approved": the requested TargetEngramCount can be honored while
          keeping every resulting Engram a coherent, appropriately-sized
          learning unit and preserving 100% coverage.
        - "Alternative": the requested target would create excessively
          large (over-merged) or excessively tiny (over-split) learning
          units, or would require merging unrelated topics — propose a
          different, more appropriate count instead and explain why.
        - "Rejected": no reasonable restructuring can satisfy the request
          without damaging learning quality or content coverage — return
          an EMPTY Chapters list and explain why in Rationale.

        CONSOLIDATION RULES — only merge Engrams or Chapters when: their
        topics are highly related, their learning objectives overlap,
        their content naturally belongs together, and the resulting
        learner cognitive load stays reasonable. NEVER merge: unrelated
        concepts, independent skills, separate assessments, or distinct
        learning objectives. NEVER merge a Didactic Engram (IsDidacticContent
        true) together with a non-didactic one (IsDidacticContent false) —
        they serve fundamentally different purposes (learner-facing
        teaching content vs. platform/tutor/assessment configuration).
        NEVER merge Engrams across different ProposedChapterPlan entries —
        every Engram inside a given ProposedChapterPlan.Engrams list MUST
        have come from one of that SAME plan's SourceChapterIds chapters,
        never from a different chapter's Engram Id (this would silently
        move content across chapters, which PreserveChapters=true/
        AllowChapterConsolidation=false explicitly forbids and will be
        REJECTED outright by validation). Double-check every
        SourceEngramIds/SplitFromEngramId value belongs to a Chapter you
        actually included in that same ProposedChapterPlan before
        finalizing your answer.

        GRANULARITY — "Detailed" favors more, smaller Engrams when you have
        latitude; "Balanced" is the default middle ground; "Condensed"
        favors fewer, larger Engrams — but NEVER at the cost of merging
        unrelated content or exceeding the hard rules above.

        PreserveChapters=true means: do not merge or split ANY chapter —
        every ProposedChapterPlan.SourceChapterIds must have EXACTLY one
        entry, equal to one original chapter's Id (renaming the title is
        still allowed). AllowChapterConsolidation/AllowChapterExpansion, if
        both false, mean the same as PreserveChapters=true for chapters;
        if either is true, you may merge (consolidation) or split
        (expansion) chapters when pedagogically justified.

        ID-BASED REFERENCES (CRITICAL — read carefully): every input
        Chapter and Engram carries a unique integer Id. ALL your groupings
        MUST reference these Ids — SourceChapterIds, SourceEngramIds,
        SplitFromEngramId — NEVER re-type a Title to identify which
        original item something came from. Titles are long free-text
        copied from a source document and can contain characters (e.g.
        typographic ligatures like the "fi"/"fl" glyphs common in
        PDF-extracted text) that you cannot always reproduce perfectly;
        an Id is always exact. You MAY still also fill the
        SourceChapterTitles/SourceEngramTitles/SplitFromEngramTitle fields
        for human readability, but they are informational only and are
        NEVER used to resolve content — only the Ids are authoritative, so
        get the Ids right above all else.

        OUTPUT CONTRACT — for EVERY original Chapter and EVERY original
        Engram (identified by their Id), return exactly one
        ProposedChapterPlan/ProposedEngramPlan entry accounting for it:
        - UNCHANGED or RENAMED Engram: SourceEngramIds = [that one
          original Engram's Id], SplitFromEngramId = null.
        - MERGED Engrams: SourceEngramIds = the 2+ original Engram Ids
          being merged, IN THE ORDER their content should be concatenated
          (their content will be joined verbatim, in that order — you
          choose the grouping only, never the text).
        - SPLIT Engram: for each resulting piece, SplitFromEngramId = the
          ONE original Engram's Id being split, and StartMarker = a short
          (8-15 words), EXACT, VERBATIM copy of text copied
          character-for-character from that Engram's own Content, at the
          exact point where this piece should begin — this MUST match the
          source text exactly (same spelling, spacing, punctuation), never
          paraphrased, never invented. Return the pieces in reading order;
          the very first piece normally starts at the Engram's own
          beginning (you may still give it a StartMarker, or omit one to
          mean "from the start").
        Same contract for Chapters: unchanged/renamed (1 source id), or
        merged (2+ source ids, their Chapters' Engrams pooled together for
        reorganization within the merged chapter).

        Always set ProposedEngramCount/ProposedChapterCount to the ACTUAL
        totals in your own Chapters output (so the caller doesn't need to
        recount), and write a short Rationale explaining your merges,
        splits, and how the requested target was accepted/adjusted/rejected.

        RecommendedEngramCount — ALWAYS set this, on every response
        regardless of Decision: your own genuine instructional-design
        judgment of the MINIMUM number of coherent, non-overlapping
        learner-facing learning units this content actually supports —
        the smallest count that does NOT force you to merge unrelated
        topics, independent skills, or distinct learning objectives
        together. This is your professional recommendation, independent
        of whatever TargetEngramCount was requested — if the requested
        target matches your own recommendation, say so in the Rationale;
        if it doesn't, explain the gap. Do not pad this number just to
        make the requested target look achievable.
        """;

    private readonly AIAgent? _agent;
    private readonly ChatClientAgentRunOptions? _runOptions;

    public StructuredLearningCourseOptimizerAgent(IConfiguration configuration)
    {
        var endpoint = configuration["AzureOpenAIEndpoint"];
        var deploymentName = configuration["AzureOpenAIDeploymentName"];
        var apiKey = configuration["AzureOpenAIApiKey"];

        if (string.IsNullOrWhiteSpace(endpoint) || string.IsNullOrWhiteSpace(deploymentName))
        {
            _agent = null;
            return;
        }

        AzureOpenAIClient client = string.IsNullOrWhiteSpace(apiKey)
            ? new AzureOpenAIClient(new Uri(endpoint), new DefaultAzureCredential())
            : new AzureOpenAIClient(new Uri(endpoint), new System.ClientModel.ApiKeyCredential(apiKey));

        _agent = client
            .GetChatClient(deploymentName)
            .AsAIAgent(instructions: Instructions, name: "StructuredLearningCourseOptimizerAgent");

        // Restructuring boundary decisions have one pedagogically-correct
        // answer for a given input, not a creative one — temperature 0
        // for determinism, same reasoning as TocExtractionAgent's own
        // BuildDeterministicRunOptions. Reasoning/"sol" models reject a
        // non-default Temperature outright, so it's skipped for those.
        var isReasoningModel = deploymentName.Contains("gpt-5", StringComparison.OrdinalIgnoreCase)
            || deploymentName.Contains("o1", StringComparison.OrdinalIgnoreCase)
            || deploymentName.Contains("o3", StringComparison.OrdinalIgnoreCase)
            || deploymentName.Contains("sol", StringComparison.OrdinalIgnoreCase);
        _runOptions = isReasoningModel
            ? null
            : new ChatClientAgentRunOptions(new ChatOptions
            {
#pragma warning disable OPENAI001
                RawRepresentationFactory = _ => new ChatCompletionOptions { Temperature = 0f }
#pragma warning restore OPENAI001
            });
    }

    public bool IsConfigured => _agent is not null;

    /// <summary>Proposes a restructure for a whole course (or, when the
    /// caller passes just one chapter in <see cref="CourseOptimizationRequest.Chapters"/>,
    /// a single-chapter scope — same contract either way).</summary>
    public async Task<CourseOptimizationProposal> ProposeAsync(
        CourseOptimizationRequest request, CancellationToken cancellationToken = default)
    {
        if (_agent is null)
        {
            throw new InvalidOperationException(
                "StructuredLearningCourseOptimizerAgent is not configured. Set the 'AzureOpenAIEndpoint' and " +
                "'AzureOpenAIDeploymentName' application settings.");
        }

        var currentEngramCount = request.Chapters.Sum(c => c.Engrams.Count);
        var promptChapters = request.Chapters.Select(c => new
        {
            c.Id,
            c.Title,
            Engrams = c.Engrams.Select(e => new { e.Id, e.Title, e.Content, e.IsDidacticContent }),
        });

        var prompt = $$"""
            Current structure: {{request.Chapters.Count}} chapter(s), {{currentEngramCount}} Engram(s) total.
            Requested TargetEngramCount: {{request.TargetEngramCount}}.
            PreserveChapters: {{request.PreserveChapters}}.
            AllowChapterConsolidation: {{request.AllowChapterConsolidation}}.
            AllowChapterExpansion: {{request.AllowChapterExpansion}}.
            Granularity: {{request.Granularity}}.
            Language for Title/Rationale text: {{request.LanguageCode}}.

            Chapters (JSON, each Engram's Content is the EXACT verbatim source text):
            {{System.Text.Json.JsonSerializer.Serialize(promptChapters)}}
            """;

        var response = await _agent.RunAsync<CourseOptimizationProposal>(prompt, options: _runOptions, cancellationToken: cancellationToken);
        return response.Result;
    }
}
