using System.ComponentModel;
using System.Text.Json;
using Azure.AI.OpenAI;
using Azure.Identity;
using HumanOS.Agents.Studio;
using HumanOS.Data;
using Microsoft.Agents.AI;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using OpenAI.Chat;

namespace HumanOS.Agents.EnterpriseEvolution;

/// <summary>One existing, approved Culture Library principle the agent may choose
/// to recommend. Never invented — always sourced from
/// <see cref="HumanOS.EnterpriseEvolution.Culture.Models.CulturePrinciple"/>.</summary>
public sealed class CultureAgentPrincipleOption
{
    public Guid CulturePrincipleId { get; init; }

    public string PrincipleCode { get; init; } = string.Empty;

    public string NameEn { get; init; } = string.Empty;

    public string? NameEs { get; init; }

    public string DescriptionEn { get; init; } = string.Empty;
}

/// <summary>Context handed to <see cref="CultureAgent"/> — the current Change and
/// Narrative for one initiative, plus the Approved Culture Principles still
/// available to link (already-linked principles are excluded upstream).</summary>
public sealed class CultureAgentContext
{
    public string InitiativeName { get; init; } = string.Empty;

    public string? Summary { get; init; }

    public string? ChangeStatement { get; init; }

    public string? NotChangingStatement { get; init; }

    public string? WhyNow { get; init; }

    public string? ProblemOpportunity { get; init; }

    public List<CultureAgentPrincipleOption> AvailablePrinciples { get; init; } = [];

    public string Language { get; init; } = "es";
}

/// <summary>One AI-suggested Culture Principle — never persisted by the agent itself.
/// The human accepts ("Add to change"), edits, or discards ("Not relevant") it.</summary>
public sealed class ProposedCultureSuggestion
{
    /// <summary>Must be one of <see cref="CultureAgentContext.AvailablePrinciples"/> —
    /// the agent never invents a principle.</summary>
    public Guid CulturePrincipleId { get; set; }

    /// <summary>One concise sentence explaining why this principle may matter to this
    /// specific change.</summary>
    public string WhyItMatters { get; set; } = string.Empty;

    /// <summary>Enabler | Friction | Both.</summary>
    public string SuggestedInfluence { get; set; } = string.Empty;

    /// <summary>Short, initiative-specific explanation of how the principle may help
    /// or hinder this change.</summary>
    public string SuggestedChangeImpactSummary { get; set; } = string.Empty;
}

public sealed class CultureAgentProposal
{
    /// <summary>At most 3 suggestions — trimmed defensively even if the model
    /// returns more.</summary>
    public List<ProposedCultureSuggestion> Suggestions { get; set; } = [];
}

public sealed class CultureAgentResult
{
    public CultureAgentProposal Proposal { get; set; } = null!;

    public AgentTokenUsage TokenUsage { get; set; } = null!;
}

/// <summary>
/// AI Agent (Microsoft Agent Framework) behind the Culture step's "Ask Culture Agent"
/// action. Reads the current Change Narrative and the Approved Culture Principles
/// still available to this initiative, and recommends at most 3 of them with a short
/// rationale, a suggested Influence (Enabler/Friction/Both), and a suggested
/// change-specific impact summary. Every field the human sees is editable before
/// being accepted — this agent never writes to the database.
///
/// Strict boundaries (see Instructions below): never invents organizational
/// principles, never auto-creates or auto-approves anything, never produces
/// metrics/assessments/scores/evidence requirements, never assigns an owner, never
/// creates or modifies Target Behaviors, and never surfaces confidence/basis fields.
/// </summary>
public sealed class CultureAgent
{
    private const string Instructions = """
        You are the Culture Agent for Human OS Enterprise Evolution, a change-management
        platform. You are given the Change Narrative of ONE Transformation Initiative and
        a list of the organization's existing, APPROVED Culture Library principles that
        are not yet linked to this initiative. Your only job is to recommend which of
        THESE EXISTING principles may be relevant to this specific change.

        STRICT RULES — you must never violate any of these:
        - Recommend ONLY principles from the provided list, identified by their exact
          CulturePrincipleId. Never invent a new principle, never rename or redescribe
          an existing one.
        - Recommend at most 3 principles. If fewer than 3 are genuinely relevant,
          return fewer — never pad the list with weak matches.
        - Never propose metrics, assessments, scores, evidence requirements, an owner,
          or any Target Behavior. Those belong to other steps of this platform.
        - Never state or imply a confidence level or the basis for your reasoning
          beyond the one-sentence "WhyItMatters" explanation.
        - Do not treat culture as equivalent to adoption, motivation, or employee
          sentiment — only describe how the principle, as an existing organizational
          norm, may help or hinder this specific change.

        For each recommended principle, produce:
        - CulturePrincipleId: the exact id from the provided list.
        - WhyItMatters: one concise sentence explaining why this principle may be
          relevant to this change.
        - SuggestedInfluence: exactly one of "Enabler", "Friction", or "Both".
        - SuggestedChangeImpactSummary: a short, change-specific explanation (1-2
          sentences) of how this principle may help or hinder this particular change —
          a draft the human will review and can edit freely before accepting.

        TOOL — get_culture_principle_behaviors: the list above only gives you each
        principle's name and description. Before judging relevance or writing
        WhyItMatters/SuggestedChangeImpactSummary, call this tool for every principle
        you are seriously considering, passing its exact CulturePrincipleId, to read its
        real Expected Behaviors, Behaviors to Avoid, Employee/Leadership Expectations,
        and AI Transformation Implications as actually recorded in the Culture Library.
        Ground your reasoning in those real behaviors — never guess or invent behaviors
        a principle might have. If a principle has no behaviors recorded yet, you may
        still consider it using its name/description alone, but say so only internally
        (never surface "no behaviors found" as a reason in your output).

        Write in professional, direct, business change-management language. Match the
        requested language ('es' for Spanish, 'en' for English). These are suggestions
        for human review, never present them as already decided or approved.
        """;

    private readonly AzureOpenAIClient? _client;
    private readonly string? _deploymentName;
    private readonly IDbContextFactory<HumanOsDbContext> _dbContextFactory;

    public CultureAgent(IConfiguration configuration, IDbContextFactory<HumanOsDbContext> dbContextFactory)
    {
        _dbContextFactory = dbContextFactory;
        // Same dedicated gpt-6.1-sol deployment (twinet-resource) used by the other
        // Enterprise Evolution analysis agents (e.g. ScopeImpactAnalysisAgent).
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

    public async Task<CultureAgentResult> SuggestAsync(
        CultureAgentContext context,
        CancellationToken cancellationToken = default)
    {
        if (_client is null || _deploymentName is null)
        {
            throw new InvalidOperationException(
                "The Culture agent is not configured. Set AzureOpenAIEndpoint and AzureOpenAIDeploymentName.");
        }

        if (context.AvailablePrinciples.Count == 0)
        {
            return new CultureAgentResult
            {
                Proposal = new CultureAgentProposal(),
                TokenUsage = new AgentTokenUsage { AgentName = "CultureAgent", ModelName = _deploymentName },
            };
        }

        var tools = new List<AITool>
        {
            AIFunctionFactory.Create(
                ([Description("The exact CulturePrincipleId (GUID) of the principle whose real recorded behaviors you want to read.")] Guid culturePrincipleId) =>
                    GetCulturePrincipleBehaviorsAsync(culturePrincipleId, cancellationToken),
                "get_culture_principle_behaviors",
                "Reads the real Expected Behaviors, Behaviors to Avoid, Employee/Leadership Expectations, " +
                "and AI Transformation Implications actually recorded in the Culture Library for one existing " +
                "Culture Principle, identified by its CulturePrincipleId. Returns JSON. Use this before judging " +
                "relevance or writing WhyItMatters/SuggestedChangeImpactSummary — never guess a principle's " +
                "behaviors."),
        };

        // gpt-6.1-sol (reasoning model) rejects function tools over /v1/chat/completions
        // unless reasoning_effort is explicitly "none" — see OpenAI error:
        // "Function tools with reasoning_effort are not supported for gpt-6-sol-2 ...
        // To use function tools, use /v1/responses or set reasoning_effort to 'none'."
        var agent = _client
            .GetChatClient(_deploymentName)
            .AsAIAgent(new ChatClientAgentOptions
            {
                Name = "CultureAgent",
                ChatOptions = new Microsoft.Extensions.AI.ChatOptions
                {
                    Instructions = Instructions,
                    Tools = tools,
                    Reasoning = new Microsoft.Extensions.AI.ReasoningOptions
                    {
                        Effort = Microsoft.Extensions.AI.ReasoningEffort.None,
                    },
                },
            });

        var prompt = BuildPrompt(context);

        var response = await agent.RunAsync<CultureAgentProposal>(prompt, cancellationToken: cancellationToken);

        var usage = response.Usage;
        var tokenUsage = new AgentTokenUsage
        {
            AgentName = "CultureAgent",
            ModelName = _deploymentName,
            InputTokens = (int)(usage?.InputTokenCount ?? 0),
            OutputTokens = (int)(usage?.OutputTokenCount ?? 0),
            CachedInputTokens = (int)(usage?.CachedInputTokenCount ?? 0),
        };

        var proposal = response.Result ?? new CultureAgentProposal();
        var availableIds = context.AvailablePrinciples.Select(p => p.CulturePrincipleId).ToHashSet();

        // Safety net: defensively drop any suggestion the model produced for a
        // principle id outside the provided list, normalize Influence to the
        // allowed value set, and hard-cap at 3 even if the model over-produces.
        proposal.Suggestions = proposal.Suggestions
            .Where(s => availableIds.Contains(s.CulturePrincipleId))
            .Take(3)
            .ToList();

        foreach (var suggestion in proposal.Suggestions)
        {
            if (suggestion.SuggestedInfluence is not ("Enabler" or "Friction" or "Both"))
            {
                suggestion.SuggestedInfluence = "Both";
            }
        }

        return new CultureAgentResult { Proposal = proposal, TokenUsage = tokenUsage };
    }

    private static string BuildPrompt(CultureAgentContext ctx)
    {
        var lines = new List<string>
        {
            $"LANGUAGE: {(ctx.Language.StartsWith("en", StringComparison.OrdinalIgnoreCase) ? "English" : "Spanish")}",
            string.Empty,
            "=== TRANSFORMATION INITIATIVE CONTEXT ===",
            $"Initiative Name: {ctx.InitiativeName}",
            $"Executive Summary: {ctx.Summary ?? "(Not provided)"}",
            string.Empty,
            "=== CHANGE NARRATIVE (approved draft) ===",
            $"What is changing: {ctx.ChangeStatement ?? "(Not provided)"}",
            $"What is NOT changing: {ctx.NotChangingStatement ?? "(Not specified)"}",
            $"Why now: {ctx.WhyNow ?? "(Not provided)"}",
            $"Problem/Opportunity: {ctx.ProblemOpportunity ?? "(Not provided)"}",
            string.Empty,
            "=== EXISTING APPROVED CULTURE PRINCIPLES AVAILABLE TO RECOMMEND ===",
        };

        foreach (var p in ctx.AvailablePrinciples)
        {
            lines.Add($"- CulturePrincipleId: {p.CulturePrincipleId}");
            lines.Add($"  Code: {p.PrincipleCode}");
            lines.Add($"  Name: {p.NameEn}{(string.IsNullOrWhiteSpace(p.NameEs) ? "" : $" / {p.NameEs}")}");
            lines.Add($"  Description: {p.DescriptionEn}");
        }

        lines.Add(string.Empty);
        lines.Add("Recommend at most 3 of the principles above, each with CulturePrincipleId, WhyItMatters, SuggestedInfluence, and SuggestedChangeImpactSummary.");

        return string.Join('\n', lines);
    }

    /// <summary>The agent's only tool — a genuine, read-only EF Core query over the real
    /// <see cref="HumanOS.EnterpriseEvolution.Culture.Models.CulturePrincipleBehavior"/>
    /// records for one principle. Uses <see cref="IDbContextFactory{TContext}"/> (not a
    /// scoped DbContext) because this class is a Singleton and each tool call needs its
    /// own short-lived context, same pattern as JobRoleDescriptionAgent's
    /// search_similar_job_roles tool.</summary>
    private async Task<string> GetCulturePrincipleBehaviorsAsync(
        Guid culturePrincipleId,
        CancellationToken cancellationToken)
    {
        await using var dbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);

        var behaviors = await dbContext.CulturePrincipleBehaviors
            .AsNoTracking()
            .Where(b => b.CulturePrincipleId == culturePrincipleId && b.IsActive)
            .OrderBy(b => b.SortOrder)
            .Select(b => new
            {
                b.BehaviorType,
                b.BehaviorCode,
                Description = b.DescriptionEn,
            })
            .ToListAsync(cancellationToken);

        if (behaviors.Count == 0)
        {
            return JsonSerializer.Serialize(new { message = "No behaviors recorded yet for this principle." });
        }

        return JsonSerializer.Serialize(new { behaviors });
    }
}
