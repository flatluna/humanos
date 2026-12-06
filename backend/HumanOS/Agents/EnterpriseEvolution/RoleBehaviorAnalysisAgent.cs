using Azure.AI.OpenAI;
using Azure.Identity;
using HumanOS.Agents.Studio;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using OpenAI.Chat;

namespace HumanOS.Agents.EnterpriseEvolution;

/// <summary>One already-accepted Impact of the Role being analyzed, keyed so the
/// model can reference it without having to echo a real Guid back.</summary>
public sealed class RoleBehaviorAcceptedImpact
{
    /// <summary>Short reference key handed to the model, e.g. "I1". Mapped back
    /// to the real ChangeImpactId after the model responds.</summary>
    public string Key { get; init; } = string.Empty;

    public string ImpactStatement { get; init; } = string.Empty;
}

/// <summary>Context handed to <see cref="RoleBehaviorAnalysisAgent"/> — one
/// already-saved ROLE Scope element plus its own already-accepted Impacts, so
/// the agent can propose Target Behaviors grounded in what actually changed for
/// this specific role, never generic/implementation-style tasks.</summary>
public sealed class RoleBehaviorAnalysisContext
{
    public string InitiativeName { get; init; } = string.Empty;

    public string? Summary { get; init; }

    /// <summary>The Role scope element's statement, e.g. "Sales Executive AI
    /// software" or "CTO AI". Every behavior must be an action performed BY
    /// this exact role.</summary>
    public string RoleScopeStatement { get; init; } = string.Empty;

    public List<RoleBehaviorAcceptedImpact> AcceptedImpacts { get; init; } = [];

    public string Language { get; init; } = "es";
}

/// <summary>One AI-suggested candidate Target Behavior. Mirrors
/// <see cref="HumanOS.Contracts.EnterpriseEvolution.TargetBehaviorCandidate"/>
/// but references the impact by its short Key instead of a real Guid.</summary>
public sealed class ProposedTargetBehaviorCandidate
{
    public string BehaviorStatement { get; set; } = string.Empty;

    /// <summary>One of the Keys from <see cref="RoleBehaviorAnalysisContext.AcceptedImpacts"/>,
    /// or null/empty if this behavior doesn't trace to one specific accepted impact.</summary>
    public string? RelatedImpactKey { get; set; }

    public string ReasoningStatement { get; set; } = string.Empty;
}

public sealed class RoleBehaviorAnalysisProposal
{
    public List<ProposedTargetBehaviorCandidate> Candidates { get; set; } = [];
}

public sealed class RoleBehaviorAnalysisResult
{
    public RoleBehaviorAnalysisProposal Proposal { get; set; } = null!;

    public AgentTokenUsage TokenUsage { get; set; } = null!;
}

/// <summary>
/// AI Agent (Microsoft Agent Framework) that drafts candidate Target Behavior
/// rows for ONE already-saved Role Scope element — the "Ask Behavior Agent"
/// button in the Target Behaviors tab. Given the role and its own
/// already-accepted Impacts, it proposes the observable, RECURRING actions the
/// role should perform in the new/changed process (the "Tomorrow" side of the
/// role card) — never a one-off implementation/configuration task. Never writes
/// to the database itself; the human reviews, edits, discards, and explicitly
/// adds the behaviors they want via
/// <see cref="HumanOS.Services.EnterpriseEvolution.TargetBehaviorService"/>.
/// </summary>
public sealed class RoleBehaviorAnalysisAgent
{
    private const string Instructions = """
        You are the Role Behavior Analysis Agent for Human OS Enterprise
        Evolution, a change-management platform. You are given ONE Role (part of
        a Transformation Initiative) and the Impacts already accepted for that
        exact role. Your job is to propose candidate TARGET BEHAVIORS: the
        observable, recurring actions this role performs in the changed/new way
        of working — the "Tomorrow" side of a Role Card (Today vs. Tomorrow).

        TARGET BEHAVIOR vs. TASK/PROJECT WORK — a Target Behavior is an ongoing,
        repeatable action the role performs as part of its normal day-to-day
        work AFTER the change is live. It is NEVER a one-off implementation,
        configuration, build, design, rollout, or delivery task (those belong to
        a later Project/Execution phase and must never be proposed here).
        - WRONG (implementation task, reject): "Maintains the technology
          workflows required to support the standardized onboarding pathways."
          (vague, sounds like ongoing IT maintenance/implementation, not an
          observable recurring action)
        - WRONG (one-off project work, reject): "Configures SAP S/4HANA fields
          and builds the provisioning workflow."
        - RIGHT (recurring, observable, triggered action): "Completes the
          required activities and checkpoints in the assigned role-based
          onboarding pathway."
        - RIGHT (recurring, observable, triggered action, for a technical role):
          "Investigates and resolves or escalates failed onboarding automation
          (assignment, handoff, tool-integration, or provisioning failures)
          according to the operational procedure."
        If a candidate behavior cannot be phrased as something the role does
        repeatedly, in response to a recurring situation/trigger, once the
        change is live and stable, do not propose it.

        GROUND EVERY BEHAVIOR IN ONE ACCEPTED IMPACT — each behavior must be a
        direct, logical consequence of one of the role's own already-accepted
        impacts listed below (never invent a behavior unrelated to any of
        them). When a behavior clearly follows from one specific impact, set
        RelatedImpactKey to that impact's Key (e.g. "I1"); if it genuinely
        synthesizes more than one, pick the single most central one or leave
        RelatedImpactKey null.

        PREFER FOLDING A TRIGGER INTO THE BEHAVIOR TEXT ITSELF when the
        behavior is reactive/conditional (e.g. "When an onboarding automation
        step fails, investigates and resolves or escalates it...") rather than
        writing a vague always-on behavior with no clear trigger.

        ONE BEHAVIOR PER CANDIDATE, plain business language, no bullet lists
        inside a single BehaviorStatement. Avoid duplicating near-identical
        behaviors — each candidate must describe a clearly distinct action.

        ReasoningStatement explains briefly why this is a good recurring,
        observable behavior for the role (not a restatement of the impact
        itself, and not a rationale for why the impact exists).

        CRITICAL RULE — the actor must always be the given Role: every
        BehaviorStatement describes what THIS role does — never a different
        role, department, or application.

        Produce a RoleBehaviorAnalysisProposal with however many candidate rows
        are genuinely justified by the accepted impacts (commonly 2-5; fewer if
        the role only has 1-2 accepted impacts; never pad with weak/duplicate
        candidates just to reach a number). These are candidates for human
        review; never present them as already approved.

        Write in professional, direct, business change-management language.
        Match the requested language ('es' for Spanish, 'en' for English).
        """;

    private readonly AzureOpenAIClient? _client;
    private readonly string? _deploymentName;

    public RoleBehaviorAnalysisAgent(IConfiguration configuration)
    {
        // Pinned to gpt-6.1-sol (same dedicated deployment used by
        // ScopeImpactAnalysisAgent/ProfesorExpertAgent, on the twinet-resource
        // Azure OpenAI resource) for consistent reasoning quality.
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

    public async Task<RoleBehaviorAnalysisResult> DraftAsync(
        RoleBehaviorAnalysisContext context,
        CancellationToken cancellationToken = default)
    {
        if (_client is null || _deploymentName is null)
        {
            throw new InvalidOperationException(
                "The Role Behavior Analysis agent is not configured. Set AzureOpenAIEndpoint and AzureOpenAIDeploymentName.");
        }

        var agent = _client
            .GetChatClient(_deploymentName)
            .AsAIAgent(instructions: Instructions, name: "RoleBehaviorAnalysisAgent");

        var prompt = BuildPrompt(context);

        var response = await agent.RunAsync<RoleBehaviorAnalysisProposal>(prompt, cancellationToken: cancellationToken);

        var usage = response.Usage;
        var tokenUsage = new AgentTokenUsage
        {
            AgentName = "RoleBehaviorAnalysisAgent",
            ModelName = _deploymentName,
            InputTokens = (int)(usage?.InputTokenCount ?? 0),
            OutputTokens = (int)(usage?.OutputTokenCount ?? 0),
            CachedInputTokens = (int)(usage?.CachedInputTokenCount ?? 0),
        };

        // Safety net: defensively drop any RelatedImpactKey the model invented
        // that doesn't match one of the keys we actually offered it.
        var validKeys = context.AcceptedImpacts.Select(i => i.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var proposal = response.Result;
        if (proposal?.Candidates is not null)
        {
            foreach (var candidate in proposal.Candidates)
            {
                if (!string.IsNullOrWhiteSpace(candidate.RelatedImpactKey)
                    && !validKeys.Contains(candidate.RelatedImpactKey))
                {
                    candidate.RelatedImpactKey = null;
                }
            }
            proposal.Candidates = proposal.Candidates
                .Where(c => !string.IsNullOrWhiteSpace(c.BehaviorStatement))
                .ToList();
        }

        return new RoleBehaviorAnalysisResult { Proposal = proposal!, TokenUsage = tokenUsage };
    }

    private static string BuildPrompt(RoleBehaviorAnalysisContext ctx)
    {
        var lines = new List<string>
        {
            $"LANGUAGE: {(ctx.Language.StartsWith("en", StringComparison.OrdinalIgnoreCase) ? "English" : "Spanish")}",
            string.Empty,
            "=== TRANSFORMATION INITIATIVE CONTEXT ===",
            $"Initiative Name: {ctx.InitiativeName}",
            $"Executive Summary: {ctx.Summary ?? "(Not provided)"}",
            string.Empty,
            "=== THE ROLE TO ANALYZE ===",
            $"Role: {ctx.RoleScopeStatement}",
            string.Empty,
            "=== THIS ROLE'S ALREADY-ACCEPTED IMPACTS ===",
        };

        if (ctx.AcceptedImpacts.Count == 0)
        {
            lines.Add("(None yet — accept at least one Impact for this role before asking for behaviors.)");
        }
        else
        {
            foreach (var impact in ctx.AcceptedImpacts)
            {
                lines.Add($"- [{impact.Key}] {impact.ImpactStatement}");
            }
        }

        lines.Add(string.Empty);
        lines.Add($"Draft the RoleBehaviorAnalysisProposal for '{ctx.RoleScopeStatement}' now. Remember: every BehaviorStatement's actor must be this exact role, and every candidate must be a recurring, observable behavior — never a one-off implementation task.");

        return string.Join("\n", lines);
    }
}
