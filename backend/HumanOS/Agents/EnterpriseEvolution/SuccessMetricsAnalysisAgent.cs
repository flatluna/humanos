using Azure.AI.OpenAI;
using Azure.Identity;
using HumanOS.Agents.Studio;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using OpenAI.Chat;

namespace HumanOS.Agents.EnterpriseEvolution;

/// <summary>One already-saved Target Behavior, keyed so the model can
/// reference it without echoing a real Guid back.</summary>
public sealed class SuccessMetricsTargetBehavior
{
    /// <summary>JobRole id this behavior belongs to — used (not sent to the
    /// LLM) to filter behaviors down to the one Role being targeted in
    /// TARGETED ANALYSIS MODE, so the agent never drafts Role-specific
    /// Adoption metrics for an unrelated scope element.</summary>
    public Guid? ActorRoleId { get; init; }

    public string ActorRoleName { get; init; } = string.Empty;

    public string BehaviorStatement { get; init; } = string.Empty;
}

/// <summary>One already-accepted Change Impact (Scope & Impact step), so the
/// agent can ground Business Success metrics in what actually changes, not
/// just the high-level narrative summary.</summary>
public sealed class SuccessMetricsImpact
{
    /// <summary>Real ChangeImpactId — given to the agent so it can reference
    /// the exact impact a candidate metric measures, closing the Scope -&gt;
    /// Impact -&gt; Metric traceability chain instead of proposing floating
    /// metrics with no link back to what actually changed.</summary>
    public Guid ChangeImpactId { get; init; }

    public string ImpactStatement { get; init; } = string.Empty;
}

/// <summary>One already-saved OutcomeMetric, so the agent never proposes a
/// near-duplicate of a metric the user already has.</summary>
public sealed class SuccessMetricsExistingMetric
{
    public string CategoryCode { get; init; } = string.Empty;

    public string MetricName { get; init; } = string.Empty;
}

/// <summary>Context handed to <see cref="SuccessMetricsAnalysisAgent"/> — the
/// initiative's full Narrative (not just its short Summary), its accepted
/// Scope &amp; Impact, Target Behaviors, and already-saved metrics, so the
/// agent proposes outcome metrics grounded in what the change is actually
/// trying to achieve and who will do what differently, following a
/// Prosci-informed Business/Adoption split. Also carries the wizard's fixed
/// combo-box catalogs (Unit, Measurement timing, Population/segment, Data
/// source, Metric name) so proposals land on values the form can display as
/// selected, instead of silently falling into a free-text "Other" slot the
/// human never sees reflected in the dropdown.</summary>
public sealed class SuccessMetricsAnalysisContext
{
    public Guid? TargetChangeScopeId { get; init; }

    public string? TargetChangeScopeLabel { get; init; }

    public string InitiativeName { get; init; } = string.Empty;

    public string? Summary { get; init; }

    /// <summary>ChangeNarrativeVersion.ChangeStatement — what is changing.</summary>
    public string? ChangeStatement { get; init; }

    /// <summary>ChangeNarrativeVersion.NotChangingStatement — explicitly out of scope.</summary>
    public string? NotChangingStatement { get; init; }

    /// <summary>ChangeNarrativeVersion.WhyNow — urgency/timing rationale.</summary>
    public string? WhyNow { get; init; }

    /// <summary>ChangeNarrativeVersion.ProblemOpportunity — the problem being solved.</summary>
    public string? ProblemOpportunity { get; init; }

    public List<SuccessMetricsImpact> Impacts { get; init; } = [];

    public List<SuccessMetricsTargetBehavior> TargetBehaviors { get; init; } = [];

    public List<SuccessMetricsExistingMetric> ExistingMetrics { get; init; } = [];

    /// <summary>Names of the tenant's actually-registered Technology
    /// Applications (Foundations "Technologies &amp; Applications" catalog),
    /// so "Suggested source" proposals point at systems the organization
    /// really has instead of an invented generic list. May be empty if the
    /// tenant hasn't registered any applications yet.</summary>
    public List<string> RegisteredDataSources { get; init; } = [];

    public string Language { get; init; } = "es";
}

/// <summary>The wizard form's fixed combo-box catalogs (kept in sync by hand
/// with <c>SuccessMetricsStep.tsx</c>'s <c>UNIT_OF_MEASURE_OPTIONS</c>/etc.)
/// — handed to the agent so it prefers an existing catalog value over
/// inventing free text whenever one genuinely fits, since the form's "Other"
/// fallback is meant for genuinely new cases, not the common ones already
/// covered by the catalog. MetricName/OutcomeStatement/Formula are
/// intentionally NOT catalogued here — there is no fixed set of those that
/// fits every initiative type (onboarding, tech rollout, org change, new
/// policy, etc.), so the agent must derive them from the initiative's own
/// narrative instead.</summary>
public static class SuccessMetricsCatalog
{
    public static readonly string[] UnitsOfMeasure = ["days", "%", "score (1-5)", "count", "hours"];

    public static readonly string[] MeasurementTimings =
    [
        "30 days after go-live",
        "60 days after go-live",
        "90 days after go-live",
        "30, 60 and 90 days after go-live",
        "At go-live",
        "Monthly, ongoing",
        "Quarterly, ongoing",
    ];

    public static readonly string[] Populations =
    [
        "All in-scope employees",
        "All in-scope employees, by role",
        "All in-scope employees, by location",
        "All in-scope employees, by department",
        "All in-scope employees, by team",
        "All in-scope employees, by cohort",
    ];

    // Data source is intentionally NOT a fixed catalog here anymore — unlike
    // Unit/Timing/Population, "where the evidence comes from" must be the
    // tenant's own registered Technology Applications (see
    // SuccessMetricsAnalysisContext.RegisteredDataSources), not an invented
    // generic list. A tenant with no registered applications yet should get
    // a plain descriptive suggestion instead of a made-up system name.
}

/// <summary>One AI-suggested candidate OutcomeMetric. Mirrors the fields of
/// <see cref="HumanOS.Contracts.EnterpriseEvolution.SaveOutcomeMetricRequest"/>
/// relevant to the wizard form, minus owners/approval (left for the human to
/// assign, never defaulted by the agent).</summary>
public sealed class ProposedOutcomeMetricCandidate
{
    /// <summary>BUSINESS or ADOPTION.</summary>
    public string CategoryCode { get; set; } = string.Empty;

    public string OutcomeStatement { get; set; } = string.Empty;

    public string MetricName { get; set; } = string.Empty;

    public string Formula { get; set; } = string.Empty;

    public string UnitOfMeasure { get; set; } = string.Empty;

    /// <summary>INCREASE/DECREASE/MAINTAIN/RANGE.</summary>
    public string DirectionCode { get; set; } = "INCREASE";

    /// <summary>DAILY/WEEKLY/MONTHLY/QUARTERLY/MILESTONE.</summary>
    public string FrequencyCode { get; set; } = "MONTHLY";

    public string? MeasurementTiming { get; set; }

    public string? PopulationDescription { get; set; }

    /// <summary>A suggested answer to "where will the result come from?" —
    /// an AI-style proposal the human can confirm, change, or defer, never a
    /// mandatory technical configuration. Prefer an exact match from the
    /// "Data source options" catalog below when one genuinely fits.</summary>
    public string? SuggestedDataSource { get; set; }

    /// <summary>SPEED/UTILIZATION/PROFICIENCY. Only set when CategoryCode is ADOPTION.</summary>
    public string? AdoptionDimensionCode { get; set; }

    /// <summary>True when this should protect a current result from
    /// worsening (e.g. sales performance) rather than being a target to
    /// improve. Business metrics only.</summary>
    public bool IsGuardrail { get; set; }

    public string ReasoningStatement { get; set; } = string.Empty;

    /// <summary>The exact ChangeImpactId (from the "ACCEPTED SCOPE &amp; IMPACT"
    /// context) this candidate measures the success of — copy verbatim from the
    /// impact list, or leave null when the candidate is a genuinely business-wide
    /// metric not tied to one specific impact. Never invent an Id.</summary>
    public Guid? SourceChangeImpactId { get; set; }
}

public sealed class SuccessMetricsAnalysisProposal
{
    public List<ProposedOutcomeMetricCandidate> Candidates { get; set; } = [];
}

public sealed class SuccessMetricsAnalysisResult
{
    public SuccessMetricsAnalysisProposal Proposal { get; set; } = null!;

    public AgentTokenUsage TokenUsage { get; set; } = null!;
}

/// <summary>
/// AI Agent (Microsoft Agent Framework) that drafts candidate Success Metrics
/// (cm.OutcomeMetric rows) for a Transformation Initiative — the "Ask Insights
/// Agent" button in the wizard's Success Metrics step. Given the initiative's
/// narrative and its already-accepted Target Behaviors, it proposes a small
/// set of Business Success outcomes (the real benefit) plus Adoption metrics
/// (Prosci's speed/utilization/proficiency), each marked clearly as a draft
/// candidate the human must review, edit, and explicitly save. Never writes to
/// the database itself.
/// </summary>
public sealed class SuccessMetricsAnalysisAgent
{
    private const string Instructions = """
        You are the Insights Agent for Human OS Enterprise Evolution, a
        change-management platform used across many kinds of change
        initiatives (onboarding redesigns, new technology rollouts, new
        roles/org restructures, new policies, process changes, etc.). You are
        given a Transformation Initiative's narrative and the Target
        Behaviors already accepted for its roles. Your job is to propose
        candidate SUCCESS METRICS (cm.OutcomeMetric rows) that define what
        success means for THIS SPECIFIC initiative — never assume it is an
        onboarding/hiring scenario unless the initiative's own narrative says
        so. Ground every metric name, outcome statement, formula, and
        population in the actual narrative/behaviors given below, not in any
        canned example.

        TWO CATEGORIES, NEVER MIXED:
        - BUSINESS metrics measure the actual business benefit the initiative is
          expected to produce (e.g. cycle time, quality, cost, retention, a
          performance guardrail — whatever benefit this initiative is actually
          for). These answer "did the change produce value?"
        - ADOPTION metrics are leading signals that the new process/behaviors
          are being used — they do NOT replace the business benefit. Classify
          each Adoption metric into exactly one Prosci adoption dimension via
          AdoptionDimensionCode:
            - SPEED: how quickly people start working the new way (e.g. "average
              days from rollout/assignment to first required activity completed").
            - UTILIZATION: what share of the in-scope population actually adopts
              (e.g. "completion rate of the new process/tool/behavior").
            - PROFICIENCY: how well people execute the new way of working (e.g.
              "checks/reviews completed to the expected standard").
          Ground every Adoption metric in one of the accepted Target Behaviors
          below — never invent an adoption metric unrelated to any of them.

        GUARDRAILS: for Business metrics, consider whether the primary outcome
        metric could create a perverse incentive (e.g. improving speed by
        lowering quality standards). If so, propose a second Business
        metric with IsGuardrail = true that protects against that risk (e.g.
        "must not decline" on an existing performance indicator). Guardrails are
        rare — only propose one when there's a real, specific risk, never by
        default.

        DO NOT PROPOSE IMPLEMENTATION/CAPABILITY TASKS as metrics (e.g. "number
        of communications sent", "training sessions held", "configurations
        completed") — these are activity/delivery measures, not evidence of
        adoption or business value, and must never be proposed.

        NEVER DUPLICATE AN EXISTING METRIC: if a metric below under "ALREADY
        SAVED METRICS" already covers the same outcome, do not propose a
        near-duplicate — propose something genuinely additive, or propose fewer
        candidates.

        FIELDS:
        - OutcomeStatement: the plain-language expected outcome, grounded in
          THIS initiative's actual change statement/problem (e.g. "Reduce the
          time to resolve customer tickets after the new tool rollout.").
        - MetricName: the measurement's display name, specific to this
          initiative's actual subject matter (do not reuse generic onboarding
          examples unless this initiative genuinely is about onboarding).
        - Formula: calculation, denominator, exclusions, in one sentence.
        - UnitOfMeasure: days / % / score (1-5) / count / hours, etc.
        - DirectionCode: INCREASE, DECREASE, MAINTAIN, or RANGE.
        - FrequencyCode: DAILY, WEEKLY, MONTHLY, QUARTERLY, or MILESTONE — how
          often the metric is recalculated.
        - MeasurementTiming: when relative to the change it's evaluated (e.g.
          "30, 60 and 90 days after go-live") — distinct from FrequencyCode.
        - PopulationDescription: the cohort/segment actually affected by this
          initiative (e.g. "All in-scope employees, by role/location/team") —
          never assume "hires" unless this initiative is genuinely about
          hiring/onboarding.
        - SuggestedDataSource: your best guess at "where will the evidence for
          this metric come from?" (e.g. "HRIS / Payroll system", "CRM", "BI /
          reporting dashboard (e.g. Power BI, Tableau)"). This is a proposal
          the human reviews and can confirm, change, or defer — never
          presented as a mandatory technical configuration, so make your best
          reasonable guess rather than leaving it blank when the metric's
          subject matter clearly implies a source system.
        - ReasoningStatement: briefly why this metric matters for this change
          (not a restatement of the outcome itself).

        CATALOG PREFERENCE: the wizard's form fields for UnitOfMeasure,
        MeasurementTiming, PopulationDescription, and SuggestedDataSource are
        combo-boxes backed by a fixed catalog, with a free-text "Other" option
        only for genuinely new cases. You will be given that catalog below
        under "FORM CATALOG". When an existing catalog value genuinely fits a
        candidate, reuse that EXACT string verbatim (same spelling/casing) so
        it lands on the matching dropdown option instead of silently falling
        into "Other" where the human won't see it pre-selected. Only write a
        new custom value when nothing in the catalog is a reasonable fit for
        this specific initiative — never force-fit a catalog value that
        doesn't actually apply.

        Never invent a numeric baseline or target — those are left for the
        human to fill in with real data; your job stops at proposing the
        metric's definition.

        Produce a SuccessMetricsAnalysisProposal with however many candidates
        are genuinely justified (commonly 2-4 Business + 2-3 Adoption; never pad
        with weak/duplicate candidates just to reach a number). These are
        candidates for human review; never present them as already approved.

        Write in professional, direct, business change-management language.
        Match the requested language ('es' for Spanish, 'en' for English).
        """;

    private readonly AzureOpenAIClient? _client;
    private readonly string? _deploymentName;

    public SuccessMetricsAnalysisAgent(IConfiguration configuration)
    {
        // Pinned to gpt-6.1-sol (same dedicated deployment used by
        // RoleBehaviorAnalysisAgent/ScopeImpactAnalysisAgent, on the
        // twinet-resource Azure OpenAI resource) for consistent reasoning
        // quality across Enterprise Evolution agents.
        var endpoint = configuration["Gpt61SolEndpoint"]
            ?? configuration["Gpt61Sol__Endpoint"]
            ?? configuration["AzureOpenAIEndpoint"];

        var deploymentName = configuration["Gpt61SolDeploymentName"]
            ?? configuration["Gpt61Sol__DeploymentName"]
            ?? configuration["Gpt61SolModel"]
            ?? "gpt-6.1-sol";

        var apiKey = configuration["Gpt61SolApiKey"]
            ?? configuration["Gpt61Sol__ApiKey"]
            ?? configuration["AzureOpenAIApiKey"];

        _deploymentName = deploymentName;

        if (string.IsNullOrWhiteSpace(endpoint) || string.IsNullOrWhiteSpace(deploymentName))
        {
            _client = null;
            return;
        }

        _client = string.IsNullOrWhiteSpace(apiKey)
            ? new AzureOpenAIClient(new Uri(endpoint), new DefaultAzureCredential())
            : new AzureOpenAIClient(new Uri(endpoint), new System.ClientModel.ApiKeyCredential(apiKey));
    }

    public bool IsConfigured => _client is not null;

    public async Task<SuccessMetricsAnalysisResult> DraftAsync(
        SuccessMetricsAnalysisContext context,
        CancellationToken cancellationToken = default)
    {
        if (_client is null || _deploymentName is null)
        {
            throw new InvalidOperationException(
                "The Insights (Success Metrics) agent is not configured. Set AzureOpenAIEndpoint and AzureOpenAIDeploymentName.");
        }

        var agent = _client
            .GetChatClient(_deploymentName)
            .AsAIAgent(instructions: Instructions, name: "SuccessMetricsAnalysisAgent");

        var prompt = BuildPrompt(context);

        var response = await agent.RunAsync<SuccessMetricsAnalysisProposal>(prompt, cancellationToken: cancellationToken);

        var usage = response.Usage;
        var tokenUsage = new AgentTokenUsage
        {
            AgentName = "SuccessMetricsAnalysisAgent",
            ModelName = _deploymentName,
            InputTokens = (int)(usage?.InputTokenCount ?? 0),
            OutputTokens = (int)(usage?.OutputTokenCount ?? 0),
            CachedInputTokens = (int)(usage?.CachedInputTokenCount ?? 0),
        };

        var proposal = response.Result;
        if (proposal?.Candidates is not null)
        {
            // Safety net: normalize codes and drop anything the model left blank.
            var validImpactIds = context.Impacts.Select(i => i.ChangeImpactId).ToHashSet();
            foreach (var candidate in proposal.Candidates)
            {
                candidate.CategoryCode = candidate.CategoryCode.Trim().ToUpperInvariant();
                candidate.DirectionCode = candidate.DirectionCode.Trim().ToUpperInvariant();
                candidate.FrequencyCode = candidate.FrequencyCode.Trim().ToUpperInvariant();
                if (candidate.CategoryCode != "ADOPTION")
                {
                    candidate.AdoptionDimensionCode = null;
                }
                else if (!string.IsNullOrWhiteSpace(candidate.AdoptionDimensionCode))
                {
                    candidate.AdoptionDimensionCode = candidate.AdoptionDimensionCode.Trim().ToUpperInvariant();
                }
                // Never trust a hallucinated Id — only keep it if it matches one
                // of the impacts actually handed to the agent.
                if (candidate.SourceChangeImpactId is { } id && !validImpactIds.Contains(id))
                {
                    candidate.SourceChangeImpactId = null;
                }
            }
            proposal.Candidates = proposal.Candidates
                .Where(c => !string.IsNullOrWhiteSpace(c.MetricName) && !string.IsNullOrWhiteSpace(c.OutcomeStatement))
                .ToList();
        }

        return new SuccessMetricsAnalysisResult { Proposal = proposal!, TokenUsage = tokenUsage };
    }

    private static string BuildPrompt(SuccessMetricsAnalysisContext ctx)
    {
        var lines = new List<string>
        {
            $"LANGUAGE: {(ctx.Language.StartsWith("en", StringComparison.OrdinalIgnoreCase) ? "English" : "Spanish")}",
            string.Empty,
            "=== TRANSFORMATION INITIATIVE CONTEXT ===",
            $"Initiative Name: {ctx.InitiativeName}",
            $"Executive Summary: {ctx.Summary ?? "(Not provided)"}",
            $"What is changing (Change Statement): {ctx.ChangeStatement ?? "(Not provided)"}",
            $"What is NOT changing: {ctx.NotChangingStatement ?? "(Not provided)"}",
            $"Why now: {ctx.WhyNow ?? "(Not provided)"}",
            $"Problem/Opportunity being solved: {ctx.ProblemOpportunity ?? "(Not provided)"}",
            string.Empty,
            "=== ACCEPTED SCOPE & IMPACT ===",
        };

        if (ctx.Impacts.Count == 0)
        {
            lines.Add("(None yet.)");
        }
        else
        {
            foreach (var i in ctx.Impacts)
            {
                lines.Add($"- [Id: {i.ChangeImpactId}] {i.ImpactStatement}");
            }

            if (ctx.TargetChangeScopeId is not null)
            {
                lines.Add(string.Empty);
                lines.Add("=== TARGETED ANALYSIS MODE ===");
                lines.Add($"Analyze ONLY this selected change: [{ctx.TargetChangeScopeId}] {ctx.TargetChangeScopeLabel}");
                lines.Add("Return a small set of complementary metrics for this one change (business success, adoption, and guardrail when relevant).");
                lines.Add($"Every candidate MUST set SourceChangeImpactId to exactly {ctx.TargetChangeScopeId}.");
                lines.Add("Do not produce initiative-wide metrics or metrics for another scope element.");
            }
            lines.Add("INSTRUCTION: for each candidate, ground it in ONE of the impacts above whenever " +
                "it genuinely measures that specific organizational effect, and set its " +
                "SourceChangeImpactId to that impact's exact Id (copy the GUID verbatim, do not invent " +
                "one). Only leave SourceChangeImpactId null for a candidate that is genuinely business-wide " +
                "and does not correspond to one specific impact.");
        }

        lines.Add(string.Empty);
        lines.Add("=== ACCEPTED TARGET BEHAVIORS ===");

        if (ctx.TargetBehaviors.Count == 0)
        {
            lines.Add("(None yet — Adoption metrics will be weaker without accepted Target Behaviors.)");
        }
        else
        {
            foreach (var b in ctx.TargetBehaviors)
            {
                lines.Add($"- [{b.ActorRoleName}] {b.BehaviorStatement}");
            }
        }

        lines.Add(string.Empty);
        lines.Add("=== ALREADY SAVED METRICS (do not duplicate) ===");
        if (ctx.ExistingMetrics.Count == 0)
        {
            lines.Add("(None yet.)");
        }
        else
        {
            foreach (var m in ctx.ExistingMetrics)
            {
                lines.Add($"- [{m.CategoryCode}] {m.MetricName}");
            }
        }

        lines.Add(string.Empty);
        lines.Add("=== FORM CATALOG (prefer these exact strings when a candidate genuinely fits) ===");
        lines.Add($"Units of measure: {string.Join(" | ", SuccessMetricsCatalog.UnitsOfMeasure)}");
        lines.Add($"Measurement timing options: {string.Join(" | ", SuccessMetricsCatalog.MeasurementTimings)}");
        lines.Add($"Population/segment options: {string.Join(" | ", SuccessMetricsCatalog.Populations)}");
        lines.Add(ctx.RegisteredDataSources.Count == 0
            ? "Data source options: (this tenant has not registered any Technology Applications yet — propose a short, honest description of where the evidence would come from, e.g. a department process or spreadsheet, without inventing a specific vendor system name)"
            : $"Data source options (the tenant's own registered applications — strongly prefer one of these, do not invent a system name): {string.Join(" | ", ctx.RegisteredDataSources)}");

        return string.Join('\n', lines);
    }
}
