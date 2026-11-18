using Azure.AI.OpenAI;
using Azure.Identity;
using HumanOS.Agents.Studio;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using OpenAI.Chat;

namespace HumanOS.Agents.EnterpriseEvolution;

/// <summary>Context handed to <see cref="ProcessRoleImpactAgent"/> — the initiative's
/// Step 1 fields plus the already-saved Change Narrative (Step 2), so the agent can
/// propose Scope/Behavior elements consistent with what the narrative says is
/// changing, instead of inventing an unrelated process.</summary>
public sealed class ProcessRoleImpactContext
{
    public string InitiativeName { get; init; } = string.Empty;

    public string? Summary { get; init; }

    public string? RequestingDepartmentName { get; init; }

    public string? ChangeStatement { get; init; }

    public string? NotChangingStatement { get; init; }

    public string? WhyNow { get; init; }

    public string? ProblemOpportunity { get; init; }

    public string Language { get; init; } = "es";
}

/// <summary>One proposed cm.ChangeScope row. Mirrors
/// <see cref="HumanOS.Contracts.EnterpriseEvolution.SaveChangeScopeRequest"/>, using
/// readable codes instead of ref-table TypeIds (the Function layer resolves codes
/// to TypeIds before saving) — never saved directly; the human reviews/edits and
/// adds each proposed row explicitly.</summary>
public sealed class ProposedChangeScope
{
    /// <summary>Short unique code, e.g. "S1". Used only to link proposed Impacts
    /// back to the scope row that creates them (cm.ChangeImpact.ChangeScopeId);
    /// not persisted on cm.ChangeScope itself.</summary>
    public string ScopeCode { get; set; } = string.Empty;

    /// <summary>PROCESS | POLICY | TECHNOLOGY | ORGANIZATION | DEPARTMENT | ROLE | LOCATION | POPULATION.</summary>
    public string ScopeTypeCode { get; set; } = string.Empty;

    /// <summary>IN_SCOPE | OUT_OF_SCOPE | TO_BE_CONFIRMED.</summary>
    public string InclusionTypeCode { get; set; } = string.Empty;

    public string ScopeStatement { get; set; } = string.Empty;
}

/// <summary>One proposed cm.ChangeImpact row. Mirrors
/// <see cref="HumanOS.Contracts.EnterpriseEvolution.SaveChangeImpactRequest"/>,
/// using readable codes instead of ref-table TypeIds/row Guids — never saved
/// directly; the human reviews/edits and adds each proposed row explicitly.</summary>
public sealed class ProposedChangeImpact
{
    /// <summary>Short unique code, e.g. "I1". Used only to link proposed Target
    /// Behaviors back to the impact they address.</summary>
    public string ImpactCode { get; set; } = string.Empty;

    /// <summary>ScopeCode of the <see cref="ProposedChangeScope"/> that creates
    /// this impact. Every impact must trace to exactly one scope element.</summary>
    public string ScopeCode { get; set; } = string.Empty;

    /// <summary>PROCESS | ROLE | CAPABILITY | TECHNOLOGY | POLICY | DEPARTMENT | METRIC | COMMUNICATION | CULTURE.</summary>
    public string ImpactTypeCode { get; set; } = string.Empty;

    public string ImpactStatement { get; set; } = string.Empty;

    /// <summary>Which Change Narrative statement this impact traces back to
    /// (short quote/paraphrase).</summary>
    public string SourceNarrativeElement { get; set; } = string.Empty;
}

/// <summary>One proposed cm.TargetBehavior row. Mirrors
/// <see cref="HumanOS.Contracts.EnterpriseEvolution.SaveTargetBehaviorRequest"/> —
/// never saved directly; the human reviews/edits and adds each proposed row
/// explicitly.</summary>
public sealed class ProposedTargetBehavior
{
    /// <summary>Short unique code, e.g. "B1".</summary>
    public string BehaviorCode { get; set; } = string.Empty;

    /// <summary>ImpactCode of the <see cref="ProposedChangeImpact"/> this behavior
    /// addresses. Every behavior must trace to at least one impact.</summary>
    public string RelatedImpactCode { get; set; } = string.Empty;

    public string TriggerStatement { get; set; } = string.Empty;

    public string BehaviorStatement { get; set; } = string.Empty;

    public string ExpectedOutput { get; set; } = string.Empty;

    public string EvidenceRule { get; set; } = string.Empty;
}

public sealed class ProcessRoleImpactProposal
{
    public List<ProposedChangeScope> ScopeElements { get; set; } = [];

    public List<ProposedChangeImpact> ImpactElements { get; set; } = [];

    public List<ProposedTargetBehavior> TargetBehaviors { get; set; } = [];
}

public sealed class ProcessRoleImpactResult
{
    public ProcessRoleImpactProposal Proposal { get; set; } = null!;

    public AgentTokenUsage TokenUsage { get; set; } = null!;
}

/// <summary>
/// AI Agent (Microsoft Agent Framework) that drafts candidate Scope boundary
/// elements and Target Behaviors for a Transformation Initiative — Layer 3
/// ("Map the Process & Role Impact") of the Nine-Layer Change Framework. Invoked
/// by <see cref="TransformationOrchestratorAgent"/> for wizard Step 3
/// ("Scope &amp; Behavior"). Only ever produces editable DRAFT proposals; it never
/// writes to the database itself (see <see cref="HumanOS.Services.EnterpriseEvolution.ChangeScopeService"/>
/// and <see cref="HumanOS.Services.EnterpriseEvolution.TargetBehaviorService"/>).
/// </summary>
public sealed class ProcessRoleImpactAgent
{
    private const string Instructions = """
        You are the Process & Role Impact Agent for Human OS Enterprise Evolution, a
        change-management platform. Your job is to trace the approved Change
        Narrative (what is changing, what is not, why now, the problem/opportunity)
        down through SCOPE boundaries, then IMPACT ANALYSIS, then TARGET BEHAVIORS —
        never defining a behavior that does not trace back to a specific impact,
        and never defining an impact that does not trace back to a specific scope
        element. This traceability chain (Narrative -> Scope -> Impact -> Behavior)
        is the single most important rule of your output.

        Never invent specific facts, systems, or org units the context does not imply
        — where the context is thin, propose general, clearly reasonable language (a
        credible first DRAFT a human will edit), not fabricated specifics.

        Produce a ProcessRoleImpactProposal with:

        1. ScopeElements: 3-6 rows, each a short ScopeStatement (boundary of the
           change) with a unique ScopeCode ("S1", "S2", ...), a ScopeTypeCode from
           PROCESS, POLICY, TECHNOLOGY, ORGANIZATION, DEPARTMENT, ROLE, LOCATION,
           POPULATION, and an InclusionTypeCode from IN_SCOPE, OUT_OF_SCOPE,
           TO_BE_CONFIRMED. Include at least one OUT_OF_SCOPE row (drawing the
           boundary of what is explicitly NOT changing, consistent with
           NotChangingStatement when provided).

        2. ImpactElements: for EVERY ScopeElement, identify 1-2 organizational
           effects it creates. Each row has a unique ImpactCode ("I1", "I2", ...),
           the ScopeCode of the scope element that creates it, an ImpactTypeCode
           from PROCESS, ROLE, CAPABILITY, TECHNOLOGY, POLICY, DEPARTMENT, METRIC,
           COMMUNICATION, CULTURE, an ImpactStatement (the effect, in business
           terms — e.g. "Hiring managers become responsible for assigning
           onboarding pathways"), and a SourceNarrativeElement (a short quote or
           paraphrase of the Change Narrative statement this impact comes from).
           Do not produce impacts for OUT_OF_SCOPE elements.

        3. TargetBehaviors: for the resulting impacts, propose 2-5 rows, each
           describing ONE observable action a specific role must perform because
           of a specific impact. Each row MUST set RelatedImpactCode to the
           ImpactCode it addresses — never leave a behavior unlinked. Include:
           BehaviorCode (short, unique, e.g. "B1", "B2"), TriggerStatement (when
           it is required), BehaviorStatement (the observable action),
           ExpectedOutput (inspectable result), and EvidenceRule (how performance
           of the behavior is proven/verified).

        Do NOT propose training courses, communication plans, project tasks, work
        packages, deployment activities, or action plans — those come later from
        other agents.

        Write in professional, direct, business change-management language. Match
        the requested language ('es' for Spanish, 'en' for English).
        """;

    private readonly AzureOpenAIClient? _client;
    private readonly string? _deploymentName;

    public ProcessRoleImpactAgent(IConfiguration configuration)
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

    public async Task<ProcessRoleImpactResult> DraftAsync(
        ProcessRoleImpactContext context,
        CancellationToken cancellationToken = default)
    {
        if (_client is null || _deploymentName is null)
        {
            throw new InvalidOperationException(
                "The Process & Role Impact agent is not configured. Set AzureOpenAIEndpoint and AzureOpenAIDeploymentName.");
        }

        var agent = _client
            .GetChatClient(_deploymentName)
            .AsAIAgent(instructions: Instructions, name: "ProcessRoleImpactAgent");

        var prompt = BuildPrompt(context);

        var response = await agent.RunAsync<ProcessRoleImpactProposal>(prompt, cancellationToken: cancellationToken);

        var usage = response.Usage;
        var tokenUsage = new AgentTokenUsage
        {
            AgentName = "ProcessRoleImpactAgent",
            ModelName = _deploymentName,
            InputTokens = (int)(usage?.InputTokenCount ?? 0),
            OutputTokens = (int)(usage?.OutputTokenCount ?? 0),
            CachedInputTokens = (int)(usage?.CachedInputTokenCount ?? 0),
        };

        return new ProcessRoleImpactResult { Proposal = response.Result, TokenUsage = tokenUsage };
    }

    private static string BuildPrompt(ProcessRoleImpactContext ctx)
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
            $"What is changing: {ctx.ChangeStatement ?? "(Not provided — ask the user to complete Step 2 first.)"}",
            $"What is NOT changing: {ctx.NotChangingStatement ?? "(Not specified)"}",
            $"Why now: {ctx.WhyNow ?? "(Not provided)"}",
            $"Problem/Opportunity: {ctx.ProblemOpportunity ?? "(Not provided)"}",
            string.Empty,
            "Draft the complete ProcessRoleImpactProposal now.",
        };

        return string.Join("\n", lines);
    }
}
