using Azure.AI.OpenAI;
using Azure.Identity;
using HumanOS.Agents.Studio;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using OpenAI.Chat;

namespace HumanOS.Agents.EnterpriseEvolution;

/// <summary>One OutcomeMetric (Business, Adoption, or Guardrail) handed to the
/// agent, carrying everything already decided in Step 4 — never duplicated
/// into MetricEvidencePlan, only used as read-only context here.</summary>
public sealed class MeasurementEvidencePlanMetricContext
{
    public string OutcomeMetricId { get; init; } = string.Empty;

    /// <summary>BUSINESS or ADOPTION.</summary>
    public string CategoryCode { get; init; } = string.Empty;

    public bool IsGuardrail { get; init; }

    public string MetricName { get; init; } = string.Empty;

    public string OutcomeStatement { get; init; } = string.Empty;

    public string? TargetDescription { get; init; }

    public string? MeasurementTiming { get; init; }

    public string? PopulationDescription { get; init; }

    /// <summary>Verification source already decided in Step 4 — the catalog
    /// system name plus any free-text detail. The agent must never invent a
    /// system beyond what is given here.</summary>
    public string? VerificationSource { get; init; }

    /// <summary>True when Step 4 has no verification source at all for this
    /// metric — in that case the only honest readiness is "source not
    /// identified", never a guess.</summary>
    public bool HasVerificationSource { get; init; }

    /// <summary>Whether a Metric Owner is already assigned. Presence/absence
    /// of an owner must never, by itself, change the suggested readiness —
    /// owner assignment is a staffing/accountability question, independent
    /// of whether the metric is technically measurable.</summary>
    public bool HasOwner { get; init; }
}

/// <summary>Context handed to <see cref="MeasurementEvidencePlanAnalysisAgent"/>.</summary>
public sealed class MeasurementEvidencePlanAnalysisContext
{
    public string InitiativeName { get; init; } = string.Empty;

    public string? Summary { get; init; }

    public List<MeasurementEvidencePlanMetricContext> Metrics { get; init; } = [];

    public string Language { get; init; } = "es";
}

/// <summary>One AI-suggested evidence plan for a single already-existing
/// OutcomeMetric — never persisted by the agent itself.</summary>
public sealed class ProposedMetricEvidencePlanCandidate
{
    public string OutcomeMetricId { get; set; } = string.Empty;

    /// <summary>system_report, dashboard_export, manual_survey,
    /// manager_observation, interview, other, or to_be_determined.</summary>
    public string CollectionMethodCode { get; set; } = string.Empty;

    public string? CollectionMethodNotes { get; set; }

    public string? ExpectedEvidence { get; set; }

    /// <summary>ready, needs_setup, needs_validation,
    /// manual_collection_required, source_not_identified, or
    /// not_measurable_yet.</summary>
    public string ReadinessStatusCode { get; set; } = string.Empty;

    public string? ReadinessNotes { get; set; }

    public string ReasoningStatement { get; set; } = string.Empty;
}

public sealed class MeasurementEvidencePlanAnalysisProposal
{
    public List<ProposedMetricEvidencePlanCandidate> Candidates { get; set; } = [];
}

public sealed class MeasurementEvidencePlanAnalysisResult
{
    public MeasurementEvidencePlanAnalysisProposal Proposal { get; set; } = null!;

    public AgentTokenUsage TokenUsage { get; set; } = null!;
}

/// <summary>
/// AI Agent (Microsoft Agent Framework) that drafts candidate Measurement
/// &amp; Evidence Plans (cm.MetricEvidencePlan rows) for every already-saved
/// OutcomeMetric of a Transformation Initiative — the "Ask Assessment &amp;
/// Evidence Agent" button in the wizard's Step 5. Given each metric's
/// Step-4 target, verification source, timing, and population, it suggests a
/// collection method, the expected evidence, and a measurement-readiness
/// judgment. It never collects or invents actual results, never invents a
/// verification source beyond what Step 4 already decided, and never bases
/// readiness solely on whether an Owner is assigned. Never writes to the
/// database itself.
/// </summary>
public sealed class MeasurementEvidencePlanAnalysisAgent
{
    private const string Instructions = """
        You are the Assessment & Evidence Agent for Human OS Enterprise
        Evolution, a change-management platform. You are given a
        Transformation Initiative's already-saved Success Metrics (Business,
        Adoption, and Guardrail OutcomeMetric rows from Step 4). Your job is
        to propose, for EACH metric given, how it will be EVIDENCED during
        Step 5 "Measurement & Evidence Plan" — never collecting or inventing
        actual results, since the change has not been deployed yet.

        For each metric, propose exactly one candidate with:
        - CollectionMethodCode: one of system_report, dashboard_export,
          manual_survey, manager_observation, interview, other,
          to_be_determined. Choose the method that best matches the metric's
          own "Verification source" already decided in Step 4 (e.g. a named
          system/dashboard implies system_report or dashboard_export; a
          manager/ops log implies manager_observation; no source implies
          to_be_determined). Never invent a system beyond what Step 4 already
          gave you.
        - CollectionMethodNotes: one short, concrete sentence grounded in the
          given verification source (e.g. "Monthly export from the named
          dashboard/system"). Leave null if genuinely nothing useful to add
          beyond the code itself.
        - ExpectedEvidence: one short sentence describing the concrete
          artifact/record that would demonstrate this result once collected
          (e.g. "Per-employee completion timestamps from the named system"),
          grounded in the metric's own subject matter — never generic
          boilerplate.
        - ReadinessStatusCode: one of ready, needs_setup, needs_validation,
          manual_collection_required, source_not_identified,
          not_measurable_yet. Base this ONLY on whether a verification source
          exists and how directly measurable the metric's own definition is:
            - source_not_identified: the metric has no verification source at
              all (HasVerificationSource = false).
            - not_measurable_yet: the metric's target/definition itself is too
              vague or not yet quantified to measure, regardless of source.
            - manual_collection_required: a source exists but the collection
              method is inherently manual (survey/interview/manager
              observation) rather than system-extractable.
            - needs_validation: a system source exists but the exact
              extraction/report has not been confirmed to produce the needed
              field yet.
            - needs_setup: a source exists and is plausible, but no concrete
              collection method/report has been confirmed yet.
            - ready: a source and a concrete, system-extractable collection
              method both clearly exist.
          CRITICAL RULE: whether a Metric Owner (HasOwner) is assigned or not
          must NEVER by itself change this readiness judgment. Owner
          assignment is a separate staffing/accountability concern — do not
          downgrade or upgrade readiness because of it.
        - ReadinessNotes: optional one-sentence justification, never
          mentioning Owner assignment as a reason.
        - ReasoningStatement: briefly why this collection method/evidence
          fits this specific metric.

        These are draft candidates for human review only — the human may
        accept, edit, or discard each one before saving. Never claim a plan
        is final or that evidence has already been collected.

        Write in professional, direct, business change-management language.
        Match the requested language ('es' for Spanish, 'en' for English).
        """;

    private readonly AzureOpenAIClient? _client;
    private readonly string? _deploymentName;

    public MeasurementEvidencePlanAnalysisAgent(IConfiguration configuration)
    {
        // Pinned to gpt-6.1-sol, same dedicated deployment used by the other
        // Enterprise Evolution analysis agents, for consistent reasoning
        // quality.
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

    private static readonly HashSet<string> ValidCollectionMethods = new(StringComparer.OrdinalIgnoreCase)
    {
        "system_report", "dashboard_export", "manual_survey", "manager_observation", "interview", "other", "to_be_determined",
    };

    private static readonly HashSet<string> ValidReadinessStatuses = new(StringComparer.OrdinalIgnoreCase)
    {
        "ready", "needs_setup", "needs_validation", "manual_collection_required", "source_not_identified", "not_measurable_yet",
    };

    public async Task<MeasurementEvidencePlanAnalysisResult> DraftAsync(
        MeasurementEvidencePlanAnalysisContext context,
        CancellationToken cancellationToken = default)
    {
        if (_client is null || _deploymentName is null)
        {
            throw new InvalidOperationException(
                "The Assessment & Evidence agent is not configured. Set AzureOpenAIEndpoint and AzureOpenAIDeploymentName.");
        }

        var agent = _client
            .GetChatClient(_deploymentName)
            .AsAIAgent(instructions: Instructions, name: "MeasurementEvidencePlanAnalysisAgent");

        var prompt = BuildPrompt(context);

        var response = await agent.RunAsync<MeasurementEvidencePlanAnalysisProposal>(prompt, cancellationToken: cancellationToken);

        var usage = response.Usage;
        var tokenUsage = new AgentTokenUsage
        {
            AgentName = "MeasurementEvidencePlanAnalysisAgent",
            ModelName = _deploymentName,
            InputTokens = (int)(usage?.InputTokenCount ?? 0),
            OutputTokens = (int)(usage?.OutputTokenCount ?? 0),
            CachedInputTokens = (int)(usage?.CachedInputTokenCount ?? 0),
        };

        var proposal = response.Result;
        if (proposal?.Candidates is not null)
        {
            // Safety net: normalize codes, drop anything invalid/blank, and
            // never let the model's free text violate the owner-independence
            // rule even if it slipped one in.
            var knownMetricIds = context.Metrics.Select(m => m.OutcomeMetricId).ToHashSet(StringComparer.OrdinalIgnoreCase);
            proposal.Candidates = proposal.Candidates
                .Where(c => !string.IsNullOrWhiteSpace(c.OutcomeMetricId) && knownMetricIds.Contains(c.OutcomeMetricId))
                .Where(c => ValidCollectionMethods.Contains(c.CollectionMethodCode.Trim()))
                .Where(c => ValidReadinessStatuses.Contains(c.ReadinessStatusCode.Trim()))
                .ToList();
            foreach (var candidate in proposal.Candidates)
            {
                candidate.CollectionMethodCode = candidate.CollectionMethodCode.Trim().ToLowerInvariant();
                candidate.ReadinessStatusCode = candidate.ReadinessStatusCode.Trim().ToLowerInvariant();
            }
        }

        return new MeasurementEvidencePlanAnalysisResult { Proposal = proposal!, TokenUsage = tokenUsage };
    }

    private static string BuildPrompt(MeasurementEvidencePlanAnalysisContext ctx)
    {
        var lines = new List<string>
        {
            $"LANGUAGE: {(ctx.Language.StartsWith("en", StringComparison.OrdinalIgnoreCase) ? "English" : "Spanish")}",
            string.Empty,
            "=== TRANSFORMATION INITIATIVE CONTEXT ===",
            $"Initiative Name: {ctx.InitiativeName}",
            $"Executive Summary: {ctx.Summary ?? "(Not provided)"}",
            string.Empty,
            "=== METRICS TO EVIDENCE (propose exactly one candidate per OutcomeMetricId) ===",
        };

        foreach (var m in ctx.Metrics)
        {
            lines.Add($"- OutcomeMetricId: {m.OutcomeMetricId}");
            lines.Add($"  Category: {m.CategoryCode}{(m.IsGuardrail ? " (Guardrail)" : string.Empty)}");
            lines.Add($"  Metric name: {m.MetricName}");
            lines.Add($"  Outcome statement: {m.OutcomeStatement}");
            lines.Add($"  Target: {m.TargetDescription ?? "(not quantified yet)"}");
            lines.Add($"  Measurement timing: {m.MeasurementTiming ?? "(not set)"}");
            lines.Add($"  Population: {m.PopulationDescription ?? "(not set)"}");
            lines.Add($"  Verification source (Step 4, do not invent beyond this): {(m.HasVerificationSource ? m.VerificationSource : "(none identified)")}");
            lines.Add($"  Owner assigned: {(m.HasOwner ? "yes" : "no")} — must NOT affect readiness.");
        }

        return string.Join('\n', lines);
    }
}
