using Azure.AI.OpenAI;
using Azure.Identity;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using OpenAI.Chat;

namespace HumanOS.Agents.EnterpriseEvolution;

/// <summary>One existing Target Behavior ("Expected Action") the agent may group
/// into a proposed Capability. Never invented — always one of the initiative's
/// real recorded behaviors, loaded the same way the Capability Building
/// workspace loads them (see CapabilityBuildingService.GetWorkspaceAsync).</summary>
public sealed class CapabilityMapperBehaviorOption
{
    public Guid TargetBehaviorId { get; init; }

    public string BehaviorCode { get; init; } = string.Empty;

    public string BehaviorStatement { get; init; } = string.Empty;

    public Guid JobRoleId { get; init; }

    public string JobRoleTitle { get; init; } = string.Empty;

    public bool IsCovered { get; init; }
}

/// <summary>One already-saved Capability, so the agent never proposes a
/// near-duplicate of something the designer already built.</summary>
public sealed class CapabilityMapperExistingCapabilityOption
{
    public string Name { get; init; } = string.Empty;

    public string? Description { get; init; }

    public List<Guid> CoveredTargetBehaviorIds { get; init; } = [];
}

public sealed class CapabilityMapperAgentContext
{
    public string InitiativeName { get; init; } = string.Empty;

    public string? Summary { get; init; }

    public string? ChangeStatement { get; init; }

    public string? WhyNow { get; init; }

    /// <summary>Every Expected Action (Target Behavior) recorded for this
    /// initiative's Roles step — both already-covered and uncovered. The
    /// full change history the agent reasons over.</summary>
    public List<CapabilityMapperBehaviorOption> Behaviors { get; init; } = [];

    public List<CapabilityMapperExistingCapabilityOption> ExistingCapabilities { get; init; } = [];

    public string Language { get; init; } = "es";
}

public sealed class ProposedCapability
{
    public string Name { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    /// <summary>The exact TargetBehaviorIds (from the context's Behaviors list)
    /// this capability is meant to cover. Every id must come from the provided
    /// list — never invented.</summary>
    public List<Guid> TargetBehaviorIds { get; set; } = [];

    /// <summary>Short explanation of why these behaviors were grouped together,
    /// shown to the reviewer — not persisted on the Capability itself.</summary>
    public string Rationale { get; set; } = string.Empty;
}

public sealed class CapabilityMapperAgentProposal
{
    public List<ProposedCapability> Capabilities { get; set; } = [];
}

public sealed class CapabilityMapperAgentResult
{
    public CapabilityMapperAgentProposal Proposal { get; set; } = null!;
}

/// <summary>Suggests Capabilities for an Enterprise Evolution initiative by
/// grouping its real recorded Expected Actions (Target Behaviors) — derived
/// from the initiative's full Change Narrative / Scope / Impact / Role history
/// — into pedagogically coherent capability units. Mirrors the
/// <see cref="ProjectPlanningAgent"/> pattern: proposal-only, the human reviews
/// and saves each accepted capability through the normal Capability Building
/// endpoints. Never invents a behavior id or role not present in the context.</summary>
public sealed class CapabilityMapperAgent
{
    private const string Instructions = """
        You are the Capability Mapper agent for HumanOS Enterprise Evolution.

        Your job: given the FULL recorded change history of one organizational
        change initiative — its change statement, why-now rationale, and every
        Expected Action (Target Behavior) recorded for the affected roles — group
        those Expected Actions into a small number of well-scoped "Capabilities".

        A Capability is a named, teachable unit of skill/knowledge that a Studio
        course (Engram) can be built to develop. Capabilities later get linked to
        one or more Engrams so people can learn them.

        HARD RULES:
        - Every TargetBehaviorId you reference in TargetBehaviorIds MUST be copied
          EXACTLY from the provided Behaviors list. Never invent, guess, or alter
          an id.
        - Every Expected Action you reference must appear in at most one proposed
          Capability — never split one behavior across two capabilities.
        - Do not propose a Capability that only duplicates an existing Capability
          already listed in ExistingCapabilities (same behaviors, same intent) —
          skip behaviors that are already fully covered by an existing capability
          unless grouping them into a NEW, clearly different capability adds real
          value (rare).
        - Prefer covering UNCOVERED Expected Actions first — these represent real
          gaps where nobody can yet learn the required behavior.
        - Group behaviors that belong to the same role AND the same underlying
          skill/topic area. Do not merge unrelated skills just to reduce the
          capability count, and do not create a separate capability per single
          behavior unless that behavior is genuinely a distinct, substantial skill
          on its own.
        - Each Capability needs a short, clear Name (a skill/competency, not a
          sentence) and a 1-3 sentence Description explaining what someone who has
          this capability can now do, grounded only in the referenced behaviors —
          never invent requirements the behaviors don't support.
        - Write a brief Rationale per capability: why these behaviors were grouped,
          and whether this closes a gap or extends/refines an existing capability.
        - It is completely acceptable to propose zero capabilities if the existing
          capabilities already cover everything reasonably — do not propose
          capabilities just to have output.
        - LANGUAGE: write Name/Description/Rationale in the requested language.
        """;

    private readonly AzureOpenAIClient? _client;
    private readonly string? _deploymentName;

    public CapabilityMapperAgent(IConfiguration configuration)
    {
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

        if (string.IsNullOrWhiteSpace(endpoint))
        {
            _client = null;
            return;
        }

        _client = string.IsNullOrWhiteSpace(apiKey)
            ? new AzureOpenAIClient(new Uri(endpoint), new DefaultAzureCredential())
            : new AzureOpenAIClient(new Uri(endpoint), new System.ClientModel.ApiKeyCredential(apiKey));
    }

    public bool IsConfigured => _client is not null;

    public async Task<CapabilityMapperAgentResult> SuggestAsync(
        CapabilityMapperAgentContext context,
        CancellationToken cancellationToken = default)
    {
        if (_client is null || _deploymentName is null)
        {
            throw new InvalidOperationException(
                "The Capability Mapper agent is not configured. Set Gpt61SolEndpoint and Gpt61SolDeploymentName.");
        }

        // gpt-6.1-sol (reasoning model) rejects function tools over /v1/chat/completions
        // unless reasoning_effort is explicitly "none".
        var agent = _client
            .GetChatClient(_deploymentName)
            .AsAIAgent(new ChatClientAgentOptions
            {
                Name = "CapabilityMapperAgent",
                ChatOptions = new ChatOptions
                {
                    Instructions = Instructions,
                    Reasoning = new ReasoningOptions { Effort = ReasoningEffort.None },
                },
            });

        var prompt = BuildPrompt(context);
        var response = await agent.RunAsync<CapabilityMapperAgentProposal>(prompt, cancellationToken: cancellationToken);
        var proposal = response.Result ?? new CapabilityMapperAgentProposal();

        // Safety net: only accept TargetBehaviorIds that actually came from the
        // provided context, drop a proposed capability that ends up empty, and
        // never let the same behavior appear in two different capabilities.
        var validIds = context.Behaviors.Select(b => b.TargetBehaviorId).ToHashSet();
        var usedIds = new HashSet<Guid>();

        var filtered = new List<ProposedCapability>();
        foreach (var capability in proposal.Capabilities)
        {
            capability.TargetBehaviorIds = capability.TargetBehaviorIds
                .Where(id => validIds.Contains(id) && usedIds.Add(id))
                .ToList();

            if (capability.TargetBehaviorIds.Count == 0 || string.IsNullOrWhiteSpace(capability.Name))
            {
                continue;
            }

            filtered.Add(capability);
        }

        proposal.Capabilities = filtered;
        return new CapabilityMapperAgentResult { Proposal = proposal };
    }

    private static string BuildPrompt(CapabilityMapperAgentContext ctx)
    {
        var lines = new List<string>
        {
            $"Initiative: {ctx.InitiativeName}",
        };

        if (!string.IsNullOrWhiteSpace(ctx.Summary)) lines.Add($"Summary: {ctx.Summary}");
        if (!string.IsNullOrWhiteSpace(ctx.ChangeStatement)) lines.Add($"Change statement: {ctx.ChangeStatement}");
        if (!string.IsNullOrWhiteSpace(ctx.WhyNow)) lines.Add($"Why now: {ctx.WhyNow}");

        lines.Add("");
        lines.Add("Expected Actions (Target Behaviors) — group these into capabilities:");
        foreach (var b in ctx.Behaviors)
        {
            lines.Add(
                $"- TargetBehaviorId={b.TargetBehaviorId} | Role={b.JobRoleTitle} | Code={b.BehaviorCode} | " +
                $"Covered={(b.IsCovered ? "yes" : "NO (gap)")} | Behavior: {b.BehaviorStatement}");
        }

        lines.Add("");
        lines.Add(ctx.ExistingCapabilities.Count == 0
            ? "Existing capabilities: none yet."
            : "Existing capabilities (avoid near-duplicates):");
        foreach (var c in ctx.ExistingCapabilities)
        {
            lines.Add($"- {c.Name}: {c.Description} (covers {c.CoveredTargetBehaviorIds.Count} behavior(s))");
        }

        lines.Add("");
        lines.Add($"Respond in language: {ctx.Language}");

        return string.Join("\n", lines);
    }
}
