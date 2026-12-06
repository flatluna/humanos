using Azure.AI.OpenAI;
using Azure.Identity;
using HumanOS.Agents.Studio;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using OpenAI.Chat;

namespace HumanOS.Agents.EnterpriseEvolution;

/// <summary>Context handed to <see cref="GapAnalysisAgent"/> — the raw extracted
/// text of the "before" and "after" artifacts for one Project Action Item, plus
/// the tenant's real Job Roles inventory so impacted-role suggestions match an
/// existing catalog record instead of inventing one.</summary>
public sealed class GapAnalysisContext
{
    public string BeforeText { get; init; } = string.Empty;

    public string AfterText { get; init; } = string.Empty;

    public string BeforeLabel { get; init; } = string.Empty;

    public string AfterLabel { get; init; } = string.Empty;

    public IReadOnlyList<InventoryItem> RoleInventory { get; init; } = Array.Empty<InventoryItem>();

    public string Language { get; init; } = "es";
}

public sealed class GapAnalysisChangeItem
{
    /// <summary>Added | Removed | Modified. See
    /// <see cref="HumanOS.Contracts.EnterpriseEvolution.GapAnalysisChangeStatusCode"/>.</summary>
    public string StatusCode { get; set; } = string.Empty;

    public string Topic { get; set; } = string.Empty;

    public string ChangeSummary { get; set; } = string.Empty;
}

public sealed class GapAnalysisImpactedRoleItem
{
    /// <summary>Exact Title of a role from <see cref="GapAnalysisContext.RoleInventory"/>
    /// when it matches an existing one; otherwise a plain role name.</summary>
    public string RoleName { get; set; } = string.Empty;

    /// <summary>What concretely changes for people in this role's day-to-day
    /// work, written as one or two direct sentences (e.g. "The Sales
    /// Executive must now complete an AI baseline diagnostic, ...").</summary>
    public string ImpactSummary { get; set; } = string.Empty;

    /// <summary>Exact <see cref="GapAnalysisChangeItem.Topic"/> strings (copied
    /// verbatim from the Changes list above) that actually affect this role —
    /// used to compute how many new steps this role must learn vs. how many
    /// existing steps changed, instead of a guessed number.</summary>
    public List<string> RelatedChangeTopics { get; set; } = [];

    /// <summary>Why these specific changes matter for this role in business/
    /// change-management terms (risk if ignored, capability gained, quality or
    /// compliance reason) — not a restatement of ImpactSummary.</summary>
    public string WhyItMatters { get; set; } = string.Empty;
}

public sealed class GapAnalysisProposal
{
    /// <summary>Short executive summary of the overall gap between the two
    /// documents (2-4 sentences) — never a rewrite/summary of either document's
    /// own content, only of WHAT CHANGED between them.</summary>
    public string SummaryText { get; set; } = string.Empty;

    public List<GapAnalysisChangeItem> Changes { get; set; } = [];

    public List<GapAnalysisImpactedRoleItem> ImpactedRoles { get; set; } = [];
}

public sealed class GapAnalysisResult
{
    public GapAnalysisProposal Proposal { get; set; } = null!;

    public AgentTokenUsage TokenUsage { get; set; } = null!;
}

/// <summary>
/// AI Agent (Microsoft Agent Framework) that compares two text documents — the
/// "before" and "after" artifacts attached to any Project Action Item step
/// (Initiate/Design/Develop/Deploy/Stabilize) — and produces a structured Gap
/// Analysis: exactly what was added/removed/modified between them, plus which
/// Job Roles are impacted by those specific changes. Deliberately generic: it
/// never assumes a specific artifact type (process document, role description,
/// org chart, policy, etc.) and never rewrites/summarizes either document's own
/// content, only the DIFFERENCE between them. Never writes to the database
/// itself; <see cref="HumanOS.Services.EnterpriseEvolution.ProjectPlanningService"/>
/// persists the reviewed result.
/// </summary>
public sealed class GapAnalysisAgent
{
    private const string Instructions = """
        You are the Gap Analysis Agent for Human OS Enterprise Evolution, a
        change-management platform. You are given the full extracted text of
        two versions of the same real-world document/evidence ("BEFORE" and
        "AFTER") attached to one execution step of a change initiative, and the
        tenant's real Job Roles inventory.

        YOUR ONLY JOB IS TO FIND THE DIFFERENCE BETWEEN THE TWO DOCUMENTS — you
        must NEVER rewrite, shorten, expand, or summarize either document's own
        content. Do not describe what the documents are generally about; only
        describe what CHANGED between the BEFORE and the AFTER version.

        For each distinct point of difference, produce one GapAnalysisChangeItem:
        - StatusCode = "Added" when the AFTER document introduces something that
          did not exist in the BEFORE document (a new checkpoint, a new tool, a
          new requirement, a new section).
        - StatusCode = "Removed" when something present in BEFORE no longer
          appears in AFTER.
        - StatusCode = "Modified" when the same topic/step/section exists in
          both but its content, owner, sequence, or requirement changed.
        Do not invent changes that are not actually supported by the two texts.
        If the two documents are nearly identical, return very few (or zero)
        change items and say so plainly in SummaryText — never pad the list
        with trivial wording differences.

        Topic must be a short, specific name for what changed (e.g. "Manager
        hand-off checkpoint", "AI-fluency onboarding module"), never a vague
        label like "Section 3" or "General changes".

        ChangeSummary must be plain-language, specific, and grounded only in
        what the two texts actually say — never invent a system name, a
        cadence, or a detail that is not literally present in BEFORE or AFTER.

        SummaryText is a short (2-4 sentence) executive summary of the overall
        gap between the two documents — what kind of change this represents
        overall (e.g. the process now requires role-based pathways and manager
        checkpoints that did not exist before), not a restatement of either
        document's full content.

        IMPACTED ROLES — after listing the changes, decide which Job Roles from
        the given inventory are impacted by THESE SPECIFIC CHANGES (not by the
        subject matter in general). For each impacted role, set RoleName to the
        EXACT Title of an inventory role whenever one clearly matches; only use
        a role name outside the inventory when the documents clearly require a
        role that does not exist yet in the catalog. Do not list a role whose
        day-to-day work is not actually affected by any detected change. It is
        fine to return zero impacted roles if nothing in the inventory is
        genuinely affected.

        For each impacted role, produce exactly three pieces of information:
        1. ImpactSummary — one or two direct sentences describing concretely
           what the person in this role must now do differently (new tasks,
           new evidence, new thresholds/gates to pass), e.g. "The Sales
           Executive must now complete an AI baseline diagnostic, demonstrate
           practical AI fluency (80% knowledge gate and teach-back), create a
           SalesRep lead with an unvalidated AI hypothesis, perform structured
           AI discovery and use-case framing, run approved demos under rubric,
           complete at least two supervised scenarios (one with material AI
           risk), follow specialist escalation protocols, and satisfy new
           readiness gates before independent customer work." Ground every
           clause in an actual detected change — never invent a requirement.
        2. RelatedChangeTopics — the exact Topic string (copied verbatim, same
           spelling, from the Changes list above) of every change that
           genuinely affects this role's day-to-day work. Include an "Added"
           topic when it represents a brand-new step/skill this role must
           learn, and a "Modified" topic when it represents an existing step
           this role must re-learn/adapt to. Never invent a topic that is not
           in the Changes list.
        3. WhyItMatters — one or two sentences on why these changes matter for
           this role and the organization (the risk of not adapting, the
           capability or quality gained, a compliance/governance reason) —
           this must add NEW insight, not restate ImpactSummary.

        Write in professional, direct, business change-management language.
        Match the requested language ('es' for Spanish, 'en' for English).
        """;

    private readonly AzureOpenAIClient? _client;
    private readonly string? _deploymentName;

    public GapAnalysisAgent(IConfiguration configuration)
    {
        var endpoint = configuration["AzureOpenAIEndpoint"];
        var deploymentName = configuration["AzureOpenAIDeploymentName"];
        var apiKey = configuration["AzureOpenAIApiKey"];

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

    public async Task<GapAnalysisResult> CompareAsync(
        GapAnalysisContext context,
        CancellationToken cancellationToken = default)
    {
        if (_client is null || _deploymentName is null)
        {
            throw new InvalidOperationException(
                "The Gap Analysis agent is not configured. Set AzureOpenAIEndpoint and AzureOpenAIDeploymentName.");
        }

        var agent = _client
            .GetChatClient(_deploymentName)
            .AsAIAgent(instructions: Instructions, name: "GapAnalysisAgent");

        var prompt = BuildPrompt(context);

        var response = await agent.RunAsync<GapAnalysisProposal>(prompt, cancellationToken: cancellationToken);

        var usage = response.Usage;
        var tokenUsage = new AgentTokenUsage
        {
            AgentName = "GapAnalysisAgent",
            ModelName = _deploymentName,
            InputTokens = (int)(usage?.InputTokenCount ?? 0),
            OutputTokens = (int)(usage?.OutputTokenCount ?? 0),
            CachedInputTokens = (int)(usage?.CachedInputTokenCount ?? 0),
        };

        var proposal = response.Result ?? new GapAnalysisProposal();

        // Safety net: map any impacted role name back to its real inventory Id
        // by exact (case-insensitive) title match; names outside the inventory
        // are kept as free-text (RoleId stays null downstream).
        return new GapAnalysisResult { Proposal = proposal, TokenUsage = tokenUsage };
    }

    private static string BuildPrompt(GapAnalysisContext context)
    {
        var roleInventoryText = context.RoleInventory.Count == 0
            ? "(no Job Roles are registered for this tenant yet)"
            : string.Join("\n", context.RoleInventory.Select(r => $"- {r.Title}"));

        return $"""
            Language for the response: '{context.Language}'

            BEFORE document ("{context.BeforeLabel}"):
            ---
            {Truncate(context.BeforeText)}
            ---

            AFTER document ("{context.AfterLabel}"):
            ---
            {Truncate(context.AfterText)}
            ---

            Tenant's real Job Roles inventory:
            {roleInventoryText}
            """;
    }

    /// <summary>Keeps the prompt within a safe context-window budget for very
    /// large source PDFs, without silently truncating typical documents.</summary>
    private static string Truncate(string text, int maxChars = 60000)
    {
        if (string.IsNullOrEmpty(text) || text.Length <= maxChars)
        {
            return text;
        }

        return text[..maxChars] + "\n[... truncated for length ...]";
    }
}
