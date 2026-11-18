using Azure.AI.OpenAI;
using Azure.Identity;
using HumanOS.Agents.Studio;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using OpenAI.Chat;

namespace HumanOS.Agents.EnterpriseEvolution;

/// <summary>Context handed to <see cref="ScopeImpactAnalysisAgent"/> — one saved
/// Scope element plus the approved Change Narrative, so the agent can propose
/// candidate impacts scoped to that one element instead of the whole initiative.</summary>
public sealed class ScopeImpactAnalysisContext
{
    public string InitiativeName { get; init; } = string.Empty;

    public string? Summary { get; init; }

    public string? RequestingDepartmentName { get; init; }

    public string? ChangeStatement { get; init; }

    public string? NotChangingStatement { get; init; }

    public string? WhyNow { get; init; }

    public string? ProblemOpportunity { get; init; }

    /// <summary>PROCESS | POLICY | TECHNOLOGY | ORGANIZATION | DEPARTMENT | ROLE | LOCATION | POPULATION.</summary>
    public string ScopeTypeCode { get; init; } = string.Empty;

    /// <summary>IN_SCOPE | OUT_OF_SCOPE | TO_BE_CONFIRMED.</summary>
    public string InclusionTypeCode { get; init; } = string.Empty;

    public string ScopeStatement { get; init; } = string.Empty;

    public string Language { get; init; } = "es";
}

/// <summary>One AI-suggested candidate impact of a single Scope element. Mirrors
/// <see cref="HumanOS.Contracts.EnterpriseEvolution.ScopeImpactCandidate"/> — never
/// saved directly; the human reviews, edits freely, discards what doesn't apply,
/// and explicitly adds the ones they keep.</summary>
public sealed class ProposedScopeImpactCandidate
{
    /// <summary>PROCESS | ROLE | CAPABILITY | TECHNOLOGY | POLICY | DEPARTMENT | METRIC | COMMUNICATION | CULTURE.</summary>
    public string ImpactTypeCode { get; set; } = string.Empty;

    public string ImpactStatement { get; set; } = string.Empty;

    /// <summary>HIGH | MEDIUM | LOW.</summary>
    public string ConfidenceLevel { get; set; } = string.Empty;

    /// <summary>Why the AI believes this impact is likely (e.g. which part of the
    /// Narrative or Scope statement implies it).</summary>
    public string ReasoningStatement { get; set; } = string.Empty;

    public string? SourceNarrativeElement { get; set; }
}

public sealed class ScopeImpactAnalysisProposal
{
    public List<ProposedScopeImpactCandidate> Candidates { get; set; } = [];
}

public sealed class ScopeImpactAnalysisResult
{
    public ScopeImpactAnalysisProposal Proposal { get; set; } = null!;

    public AgentTokenUsage TokenUsage { get; set; } = null!;
}

/// <summary>
/// AI Agent (Microsoft Agent Framework) that drafts candidate Impact rows for ONE
/// already-saved Scope element — the "Analyze Impact with AI" button next to each
/// Scope card. Unlike <see cref="ProcessRoleImpactAgent"/> (which drafts the whole
/// Scope -&gt; Impact -&gt; Behavior chain from scratch), this agent is invoked
/// on-demand, per scope row, after the human has already defined (or edited) their
/// own Scope boundaries, and it spans every Impact Type — not just one — because a
/// single scope element (e.g. a redesigned process) commonly touches Roles,
/// Technology, Policy, Metrics, Communication, and Culture at the same time.
/// Never writes to the database itself; the human reviews, edits, discards, and
/// explicitly adds the candidates they want via
/// <see cref="HumanOS.Services.EnterpriseEvolution.ChangeImpactService"/>.
/// </summary>
public sealed class ScopeImpactAnalysisAgent
{
    private const string Instructions = """
        You are the Scope Impact Analysis Agent for Human OS Enterprise Evolution, a
        change-management platform. You are given ONE already-approved Scope boundary
        element (part of a larger Transformation Initiative) plus the Change
        Narrative it comes from. Your job is to propose the most likely organizational
        impacts that this ONE scope element creates — never impacts belonging to
        other, unrelated parts of the initiative.

        Produce a ScopeImpactAnalysisProposal with 3-8 candidate rows, each with:

        - ImpactTypeCode: exactly one of PROCESS, ROLE, CAPABILITY, TECHNOLOGY,
          POLICY, DEPARTMENT, METRIC, COMMUNICATION, CULTURE. Cover as many
          DIFFERENT impact types as the scope statement genuinely implies — do not
          limit yourself to one type; a process redesign commonly creates impacts
          across Role, Technology, Policy, Metric, Communication, and Culture at
          the same time.
        - ImpactStatement: the organizational effect, in business terms (e.g.
          "Hiring managers become responsible for assigning onboarding pathways and
          monitoring milestone completion.").
        - ConfidenceLevel: HIGH when the Narrative or Scope statement explicitly
          implies this impact, MEDIUM when it is a reasonable inference, LOW when
          it is a plausible but speculative secondary effect.
        - ReasoningStatement: one short sentence explaining WHY you propose this
          impact (what in the Narrative/Scope text implies it).
        - SourceNarrativeElement: a short quote or paraphrase of the Change
          Narrative statement this impact traces back to, when one applies.

        If the Scope element is OUT_OF_SCOPE, do not propose impacts for it — instead
        return an empty Candidates list.

        Never invent specific facts, systems, or org units the context does not
        imply — where the context is thin, propose general, clearly reasonable
        language (a credible first DRAFT a human will edit), not fabricated
        specifics. These are candidates for human review; never present them as
        already approved.

        Write in professional, direct, business change-management language. Match
        the requested language ('es' for Spanish, 'en' for English).
        """;

    private readonly AzureOpenAIClient? _client;
    private readonly string? _deploymentName;

    public ScopeImpactAnalysisAgent(IConfiguration configuration)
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

    public async Task<ScopeImpactAnalysisResult> DraftAsync(
        ScopeImpactAnalysisContext context,
        CancellationToken cancellationToken = default)
    {
        if (_client is null || _deploymentName is null)
        {
            throw new InvalidOperationException(
                "The Scope Impact Analysis agent is not configured. Set AzureOpenAIEndpoint and AzureOpenAIDeploymentName.");
        }

        var agent = _client
            .GetChatClient(_deploymentName)
            .AsAIAgent(instructions: Instructions, name: "ScopeImpactAnalysisAgent");

        var prompt = BuildPrompt(context);

        var response = await agent.RunAsync<ScopeImpactAnalysisProposal>(prompt, cancellationToken: cancellationToken);

        var usage = response.Usage;
        var tokenUsage = new AgentTokenUsage
        {
            AgentName = "ScopeImpactAnalysisAgent",
            ModelName = _deploymentName,
            InputTokens = (int)(usage?.InputTokenCount ?? 0),
            OutputTokens = (int)(usage?.OutputTokenCount ?? 0),
            CachedInputTokens = (int)(usage?.CachedInputTokenCount ?? 0),
        };

        return new ScopeImpactAnalysisResult { Proposal = response.Result, TokenUsage = tokenUsage };
    }

    private static string BuildPrompt(ScopeImpactAnalysisContext ctx)
    {
        var lines = new List<string>
        {
            $"LANGUAGE: {(ctx.Language.StartsWith("en", StringComparison.OrdinalIgnoreCase) ? "English" : "Spanish")}",
            string.Empty,
            "=== TRANSFORMATION INITIATIVE CONTEXT ===",
            $"Initiative Name: {ctx.InitiativeName}",
            $"Executive Summary: {ctx.Summary ?? "(Not provided)"}",
            $"Requesting Department: {ctx.RequestingDepartmentName ?? "(Not specified)"}",
            string.Empty,
            "=== CHANGE NARRATIVE (approved draft) ===",
            $"What is changing: {ctx.ChangeStatement ?? "(Not provided)"}",
            $"What is NOT changing: {ctx.NotChangingStatement ?? "(Not specified)"}",
            $"Why now: {ctx.WhyNow ?? "(Not provided)"}",
            $"Problem/Opportunity: {ctx.ProblemOpportunity ?? "(Not provided)"}",
            string.Empty,
            "=== THE ONE SCOPE ELEMENT TO ANALYZE ===",
            $"Scope Type: {ctx.ScopeTypeCode}",
            $"Inclusion: {ctx.InclusionTypeCode}",
            $"Scope Statement: {ctx.ScopeStatement}",
            string.Empty,
            "Draft the ScopeImpactAnalysisProposal for this one scope element now.",
        };

        return string.Join("\n", lines);
    }
}
