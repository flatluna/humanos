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

    /// <summary>Used only by the "scope-behavior" step — the tenant's real
    /// Business Process/Policy inventory, so the agent matches existing records
    /// by exact title instead of inventing generic scope text.</summary>
    public IReadOnlyList<InventoryItem>? ProcessInventory { get; init; }

    /// <summary>Used only by the "scope-behavior" step — the tenant's real
    /// Technology Application inventory, same purpose as <see cref="ProcessInventory"/>.</summary>
    public IReadOnlyList<InventoryItem>? TechnologyInventory { get; init; }

    /// <summary>Used only by the "scope-behavior" step — the tenant's real
    /// Job Role inventory, same purpose as <see cref="ProcessInventory"/>.</summary>
    public IReadOnlyList<InventoryItem>? RoleInventory { get; init; }

    /// <summary>Used only by the "scope-departments" step — the tenant's real
    /// Department inventory, same purpose as <see cref="ProcessInventory"/>.</summary>
    public IReadOnlyList<InventoryItem>? DepartmentInventory { get; init; }

    /// <summary>Cascade context: titles of Processes/Policies already accepted into
    /// scope for this initiative — used by the Applications/Departments/Roles
    /// candidate steps so they reason about these specific records.</summary>
    public IReadOnlyList<string>? SelectedProcesses { get; init; }

    /// <summary>Cascade context: titles of Applications already accepted into scope —
    /// used by the Departments/Roles candidate steps.</summary>
    public IReadOnlyList<string>? SelectedApplications { get; init; }

    /// <summary>Cascade context: titles of Departments already accepted into scope —
    /// used by the Roles candidate step.</summary>
    public IReadOnlyList<string>? SelectedDepartments { get; init; }

    /// <summary>Used only by the "narrative-field" step — the human-readable name of
    /// the single field being improved, e.g. "What is changing".</summary>
    public string? FieldLabel { get; init; }

    /// <summary>Used only by the "narrative-field" step — the user's current text
    /// for that one field, to be improved in place (never discarded).</summary>
    public string? CurrentText { get; init; }

    /// <summary>Used only by the "narrative-field" step — the OTHER narrative
    /// fields already written by the user (label + text), so the agent has full
    /// context of the story while improving just the one targeted field.</summary>
    public IReadOnlyList<NarrativeFieldSnapshot>? OtherFields { get; init; }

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

public sealed class ScopeCascadeProposal
{
    public List<ProcessPolicyCandidate> Processes { get; set; } = [];

    public List<TechnologyCandidate> Applications { get; set; } = [];

    public List<DepartmentCandidate> Departments { get; set; } = [];

    public List<RoleCandidate> Roles { get; set; } = [];
}

/// <summary>
/// Transformation Orchestrator Agent — the single entry point the wizard calls for
/// "assist me with AI" on any step (per the user's directive that Enterprise Evolution
/// is an agentic application end-to-end, modeled after how a top-level agent delegates
/// to scoped sub-agents). It does not itself generate content: it only decides which
/// specialized sub-agent owns a given wizard step and delegates to it.
///
/// The "scope-cascade" route performs the complete Step 3 impact chain in-memory:
/// Processes → Applications → Departments → Roles. It returns proposals only;
/// the user still decides which candidates to persist.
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
                        ProcessInventory = request.ProcessInventory ?? Array.Empty<InventoryItem>(),
                        TechnologyInventory = request.TechnologyInventory ?? Array.Empty<InventoryItem>(),
                        RoleInventory = request.RoleInventory ?? Array.Empty<InventoryItem>(),
                        Language = request.Language,
                    },
                    cancellationToken);

                return new TransformationOrchestratorResult
                {
                    AgentName = "ProcessRoleImpactAgent",
                    Proposal = scopeBehaviorResult.Proposal,
                    TokenUsage = scopeBehaviorResult.TokenUsage,
                };

            case "scope-processes":
                var processCandidatesResult = await _processRoleImpactAgent.DraftProcessPolicyCandidatesAsync(
                    new ProcessRoleImpactContext
                    {
                        InitiativeName = request.InitiativeName,
                        Summary = request.Summary,
                        RequestingDepartmentName = request.RequestingDepartmentName,
                        ChangeStatement = request.ChangeStatement,
                        NotChangingStatement = request.NotChangingStatement,
                        WhyNow = request.WhyNow,
                        ProblemOpportunity = request.ProblemOpportunity,
                        ProcessInventory = request.ProcessInventory ?? Array.Empty<InventoryItem>(),
                        Language = request.Language,
                    },
                    cancellationToken);

                return new TransformationOrchestratorResult
                {
                    AgentName = "ProcessPolicyCandidateAgent",
                    Proposal = processCandidatesResult.Proposal,
                    TokenUsage = processCandidatesResult.TokenUsage,
                };

            case "scope-applications":
                var technologyCandidatesResult = await _processRoleImpactAgent.DraftTechnologyCandidatesAsync(
                    new ProcessRoleImpactContext
                    {
                        InitiativeName = request.InitiativeName,
                        Summary = request.Summary,
                        RequestingDepartmentName = request.RequestingDepartmentName,
                        ChangeStatement = request.ChangeStatement,
                        NotChangingStatement = request.NotChangingStatement,
                        WhyNow = request.WhyNow,
                        ProblemOpportunity = request.ProblemOpportunity,
                        TechnologyInventory = request.TechnologyInventory ?? Array.Empty<InventoryItem>(),
                        SelectedProcesses = request.SelectedProcesses ?? Array.Empty<string>(),
                        Language = request.Language,
                    },
                    cancellationToken);

                return new TransformationOrchestratorResult
                {
                    AgentName = "TechnologyCandidateAgent",
                    Proposal = technologyCandidatesResult.Proposal,
                    TokenUsage = technologyCandidatesResult.TokenUsage,
                };

            case "scope-departments":
                var departmentCandidatesResult = await _processRoleImpactAgent.DraftDepartmentCandidatesAsync(
                    new ProcessRoleImpactContext
                    {
                        InitiativeName = request.InitiativeName,
                        Summary = request.Summary,
                        RequestingDepartmentName = request.RequestingDepartmentName,
                        ChangeStatement = request.ChangeStatement,
                        NotChangingStatement = request.NotChangingStatement,
                        WhyNow = request.WhyNow,
                        ProblemOpportunity = request.ProblemOpportunity,
                        DepartmentInventory = request.DepartmentInventory ?? Array.Empty<InventoryItem>(),
                        SelectedProcesses = request.SelectedProcesses ?? Array.Empty<string>(),
                        SelectedApplications = request.SelectedApplications ?? Array.Empty<string>(),
                        Language = request.Language,
                    },
                    cancellationToken);

                return new TransformationOrchestratorResult
                {
                    AgentName = "DepartmentCandidateAgent",
                    Proposal = departmentCandidatesResult.Proposal,
                    TokenUsage = departmentCandidatesResult.TokenUsage,
                };

            case "scope-roles":
                var roleCandidatesResult = await _processRoleImpactAgent.DraftRoleCandidatesAsync(
                    new ProcessRoleImpactContext
                    {
                        InitiativeName = request.InitiativeName,
                        Summary = request.Summary,
                        RequestingDepartmentName = request.RequestingDepartmentName,
                        ChangeStatement = request.ChangeStatement,
                        NotChangingStatement = request.NotChangingStatement,
                        WhyNow = request.WhyNow,
                        ProblemOpportunity = request.ProblemOpportunity,
                        RoleInventory = request.RoleInventory ?? Array.Empty<InventoryItem>(),
                        SelectedProcesses = request.SelectedProcesses ?? Array.Empty<string>(),
                        SelectedApplications = request.SelectedApplications ?? Array.Empty<string>(),
                        SelectedDepartments = request.SelectedDepartments ?? Array.Empty<string>(),
                        Language = request.Language,
                    },
                    cancellationToken);

                return new TransformationOrchestratorResult
                {
                    AgentName = "RoleCandidateAgent",
                    Proposal = roleCandidatesResult.Proposal,
                    TokenUsage = roleCandidatesResult.TokenUsage,
                };

            case "scope-cascade":
                var cascadeProcessesResult = await _processRoleImpactAgent.DraftProcessPolicyCandidatesAsync(
                    new ProcessRoleImpactContext
                    {
                        InitiativeName = request.InitiativeName,
                        Summary = request.Summary,
                        RequestingDepartmentName = request.RequestingDepartmentName,
                        ChangeStatement = request.ChangeStatement,
                        NotChangingStatement = request.NotChangingStatement,
                        WhyNow = request.WhyNow,
                        ProblemOpportunity = request.ProblemOpportunity,
                        ProcessInventory = request.ProcessInventory ?? Array.Empty<InventoryItem>(),
                        Language = request.Language,
                    },
                    cancellationToken);

                var cascadeSelectedProcesses = cascadeProcessesResult.Proposal.Candidates
                    .Select(candidate => FormatCascadeSelection(
                        candidate.Title,
                        candidate.WhatChanges,
                        candidate.ReasonStatement))
                    .ToList();

                var cascadeApplicationsResult = await _processRoleImpactAgent.DraftTechnologyCandidatesAsync(
                    new ProcessRoleImpactContext
                    {
                        InitiativeName = request.InitiativeName,
                        Summary = request.Summary,
                        RequestingDepartmentName = request.RequestingDepartmentName,
                        ChangeStatement = request.ChangeStatement,
                        NotChangingStatement = request.NotChangingStatement,
                        WhyNow = request.WhyNow,
                        ProblemOpportunity = request.ProblemOpportunity,
                        TechnologyInventory = request.TechnologyInventory ?? Array.Empty<InventoryItem>(),
                        SelectedProcesses = cascadeSelectedProcesses,
                        Language = request.Language,
                    },
                    cancellationToken);

                var cascadeSelectedApplications = cascadeApplicationsResult.Proposal.Candidates
                    .Select(candidate => FormatCascadeSelection(
                        candidate.Title,
                        candidate.ModuleName is null
                            ? candidate.ReasonStatement
                            : $"[Module: {candidate.ModuleName}] {candidate.ReasonStatement}",
                        candidate.ReasonStatement))
                    .ToList();

                var cascadeDepartmentsResult = await _processRoleImpactAgent.DraftDepartmentCandidatesAsync(
                    new ProcessRoleImpactContext
                    {
                        InitiativeName = request.InitiativeName,
                        Summary = request.Summary,
                        RequestingDepartmentName = request.RequestingDepartmentName,
                        ChangeStatement = request.ChangeStatement,
                        NotChangingStatement = request.NotChangingStatement,
                        WhyNow = request.WhyNow,
                        ProblemOpportunity = request.ProblemOpportunity,
                        DepartmentInventory = request.DepartmentInventory ?? Array.Empty<InventoryItem>(),
                        SelectedProcesses = cascadeSelectedProcesses,
                        SelectedApplications = cascadeSelectedApplications,
                        Language = request.Language,
                    },
                    cancellationToken);

                var cascadeSelectedDepartments = cascadeDepartmentsResult.Proposal.Candidates
                    .Select(candidate => FormatCascadeSelection(
                        candidate.Title,
                        candidate.ReasonStatement,
                        candidate.ReasonStatement))
                    .ToList();

                var cascadeRolesResult = await _processRoleImpactAgent.DraftRoleCandidatesAsync(
                    new ProcessRoleImpactContext
                    {
                        InitiativeName = request.InitiativeName,
                        Summary = request.Summary,
                        RequestingDepartmentName = request.RequestingDepartmentName,
                        ChangeStatement = request.ChangeStatement,
                        NotChangingStatement = request.NotChangingStatement,
                        WhyNow = request.WhyNow,
                        ProblemOpportunity = request.ProblemOpportunity,
                        RoleInventory = request.RoleInventory ?? Array.Empty<InventoryItem>(),
                        SelectedProcesses = cascadeSelectedProcesses,
                        SelectedApplications = cascadeSelectedApplications,
                        SelectedDepartments = cascadeSelectedDepartments,
                        Language = request.Language,
                    },
                    cancellationToken);

                var cascadeUsages = new[]
                {
                    cascadeProcessesResult.TokenUsage,
                    cascadeApplicationsResult.TokenUsage,
                    cascadeDepartmentsResult.TokenUsage,
                    cascadeRolesResult.TokenUsage,
                };

                return new TransformationOrchestratorResult
                {
                    AgentName = "ScopeCascadeOrchestrator",
                    Proposal = new ScopeCascadeProposal
                    {
                        Processes = cascadeProcessesResult.Proposal.Candidates,
                        Applications = cascadeApplicationsResult.Proposal.Candidates,
                        Departments = cascadeDepartmentsResult.Proposal.Candidates,
                        Roles = cascadeRolesResult.Proposal.Candidates,
                    },
                    TokenUsage = new AgentTokenUsage
                    {
                        AgentName = "ScopeCascadeOrchestrator",
                        ModelName = cascadeUsages.Select(x => x.ModelName).FirstOrDefault(x => !string.IsNullOrWhiteSpace(x)) ?? string.Empty,
                        InputTokens = cascadeUsages.Sum(x => x.InputTokens),
                        OutputTokens = cascadeUsages.Sum(x => x.OutputTokens),
                        CachedInputTokens = cascadeUsages.Sum(x => x.CachedInputTokens),
                    },
                };

            case "narrative-field":
                var improveResult = await _narrativeArchitectAgent.ImproveFieldAsync(
                    new ImproveNarrativeFieldContext
                    {
                        InitiativeName = request.InitiativeName,
                        Summary = request.Summary,
                        FieldLabel = request.FieldLabel ?? string.Empty,
                        CurrentText = request.CurrentText ?? string.Empty,
                        OtherFields = request.OtherFields ?? Array.Empty<NarrativeFieldSnapshot>(),
                        Language = request.Language,
                    },
                    cancellationToken);

                return new TransformationOrchestratorResult
                {
                    AgentName = "NarrativeArchitectAgent",
                    Proposal = improveResult.Proposal,
                    TokenUsage = improveResult.TokenUsage,
                };

            default:
                throw new InvalidOperationException(
                    $"No agent is registered for wizard step '{request.Step}' yet.");
        }
    }

    private static string FormatCascadeSelection(string title, string? primaryReason, string fallbackReason)
    {
        var reason = string.IsNullOrWhiteSpace(primaryReason) ? fallbackReason : primaryReason;
        return string.IsNullOrWhiteSpace(reason) ? title : $"{title}: {reason}";
    }
}
