using HumanOS.Agents.Studio;

namespace HumanOS.Agents.EnterpriseEvolution;

/// <summary>Request to the orchestrator: which wizard step needs AI assistance, plus
/// the initiative context needed to assist it (currently only Step 1's fields — more
/// context fields are added as later steps gain their own sub-agents).</summary>
public sealed class TransformationOrchestratorRequest
{
    /// <summary>Wizard step id — see <c>STEPS</c> in <c>InitiativeWizardPage.tsx</c>.
    /// Only <c>"narrative"</c> is routed today.</summary>
    public string Step { get; init; } = string.Empty;

    public string InitiativeName { get; init; } = string.Empty;

    public string? Summary { get; init; }

    public string? SponsorDisplayName { get; init; }

    public string? TransformationLeadDisplayName { get; init; }

    public string? RequestingDepartmentName { get; init; }

    public string? ProposedStartDate { get; init; }

    public string? TargetEffectiveDate { get; init; }

    /// <summary>Step 2 Change Narrative fields — only populated/needed for steps
    /// that build on the narrative (e.g. "scope-behavior").</summary>
    public string? ChangeStatement { get; init; }

    public string? NotChangingStatement { get; init; }

    public string? WhyNow { get; init; }

    public string? ProblemOpportunity { get; init; }

    public string Language { get; init; } = "es";
}

public sealed class TransformationOrchestratorResult
{
    /// <summary>Name of the sub-agent that actually produced <see cref="Proposal"/>
    /// (e.g. "NarrativeArchitectAgent"), surfaced to the UI/audit trail so the user
    /// always knows which agent assisted them.</summary>
    public string AgentName { get; set; } = string.Empty;

    /// <summary>The sub-agent's proposal, serialized as a loosely-typed object —
    /// callers deserialize it against the shape their step expects (e.g.
    /// <see cref="NarrativeArchitectProposal"/> for the "narrative" step).</summary>
    public object Proposal { get; set; } = null!;

    public AgentTokenUsage TokenUsage { get; set; } = null!;
}

/// <summary>
/// Transformation Orchestrator Agent — the single entry point the wizard calls for
/// "assist me with AI" on any step (per the user's directive that Enterprise Evolution
/// is an agentic application end-to-end, modeled after how a top-level agent delegates
/// to scoped sub-agents). It does not itself generate content: it only decides which
/// specialized sub-agent owns a given wizard step and delegates to it.
///
/// Today it routes exactly one step ("narrative" -&gt; <see cref="NarrativeArchitectAgent"/>).
/// Future wizard steps (Scope &amp; Behavior, Success Metrics, Evidence, Decision) will
/// each register their own sub-agent here (ProcessAgent, RoleImpactAgent,
/// AssessmentEvidenceAgent, GovernanceAgent, per the Nine-Layer Change Framework's
/// Agent Orchestration Layer) without changing the wizard's call site.
/// </summary>
public sealed class TransformationOrchestratorAgent
{
    private readonly NarrativeArchitectAgent _narrativeArchitectAgent;
    private readonly ProcessRoleImpactAgent _processRoleImpactAgent;

    public TransformationOrchestratorAgent(
        NarrativeArchitectAgent narrativeArchitectAgent,
        ProcessRoleImpactAgent processRoleImpactAgent)
    {
        _narrativeArchitectAgent = narrativeArchitectAgent;
        _processRoleImpactAgent = processRoleImpactAgent;
    }

    public bool IsConfigured => _narrativeArchitectAgent.IsConfigured;

    public async Task<TransformationOrchestratorResult> AssistAsync(
        TransformationOrchestratorRequest request,
        CancellationToken cancellationToken = default)
    {
        switch (request.Step.Trim().ToLowerInvariant())
        {
            case "narrative":
                var narrativeResult = await _narrativeArchitectAgent.DraftAsync(
                    new NarrativeArchitectContext
                    {
                        InitiativeName = request.InitiativeName,
                        Summary = request.Summary,
                        SponsorDisplayName = request.SponsorDisplayName,
                        TransformationLeadDisplayName = request.TransformationLeadDisplayName,
                        RequestingDepartmentName = request.RequestingDepartmentName,
                        ProposedStartDate = request.ProposedStartDate,
                        TargetEffectiveDate = request.TargetEffectiveDate,
                        Language = request.Language,
                    },
                    cancellationToken);

                return new TransformationOrchestratorResult
                {
                    AgentName = "NarrativeArchitectAgent",
                    Proposal = narrativeResult.Proposal,
                    TokenUsage = narrativeResult.TokenUsage,
                };

            case "scope-behavior":
                var scopeBehaviorResult = await _processRoleImpactAgent.DraftAsync(
                    new ProcessRoleImpactContext
                    {
                        InitiativeName = request.InitiativeName,
                        Summary = request.Summary,
                        RequestingDepartmentName = request.RequestingDepartmentName,
                        ChangeStatement = request.ChangeStatement,
                        NotChangingStatement = request.NotChangingStatement,
                        WhyNow = request.WhyNow,
                        ProblemOpportunity = request.ProblemOpportunity,
                        Language = request.Language,
                    },
                    cancellationToken);

                return new TransformationOrchestratorResult
                {
                    AgentName = "ProcessRoleImpactAgent",
                    Proposal = scopeBehaviorResult.Proposal,
                    TokenUsage = scopeBehaviorResult.TokenUsage,
                };

            default:
                throw new InvalidOperationException(
                    $"No agent is registered for wizard step '{request.Step}' yet.");
        }
    }
}
