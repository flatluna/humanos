using System.ComponentModel;
using System.Text.Json;
using Azure.AI.OpenAI;
using Azure.Identity;
using HumanOS.Agents.Studio;
using HumanOS.Data;
using HumanOS.EnterpriseEvolution.ChangeNarrative.Models;
using Microsoft.Agents.AI;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using OpenAI.Chat;

namespace HumanOS.Agents.EnterpriseEvolution;

/// <summary>One existing Change Impact the agent may link an ImpactRemediation action
/// to. Never invented.</summary>
public sealed class ProjectPlanningImpactOption
{
    public Guid ChangeImpactId { get; init; }

    public string ImpactStatement { get; init; } = string.Empty;

    /// <summary>PROCESS | ROLE | CAPABILITY | TECHNOLOGY | POLICY | DEPARTMENT | METRIC | COMMUNICATION | CULTURE.</summary>
    public string ImpactTypeCode { get; init; } = string.Empty;

    /// <summary>Real name of the catalog item (Process/Policy document title, or
    /// Technology Application name) this impact's Change Scope points to, when the
    /// scope element is registered in HumanOS — null when not yet modeled there.
    /// Use this EXACT name in ActionStatement text instead of guessing it from the
    /// impact statement.</summary>
    public string? ScopeReferenceName { get; init; }

    /// <summary>Display name of the real person who owns that process/application in
    /// the catalog (ProcessDocumentRecord.OwnerPersonId / TechnologyApplication.
    /// OwnerPersonId) — null when the catalog item has no assigned owner yet. Given
    /// for context only; the function (not the agent) attaches the final
    /// OwnerPersonId/OwnerPersonName to the response.</summary>
    public string? ScopeOwnerPersonName { get; init; }

    /// <summary>When <see cref="ScopeReferenceName"/> is a Role (JobRole.Title), the
    /// real Department name that role belongs to (JobRole.DepartmentId → Department.
    /// Name) — null for non-Role scopes or when the role has no department. Lets the
    /// agent recognize that a ROLE impact and a DEPARTMENT impact in the same
    /// initiative describe the SAME underlying accountability (e.g. Role "CTO AI"
    /// belongs to Department "CTO") so it can compress them into one milestone
    /// instead of treating them as unrelated.</summary>
    public string? ScopeParentDepartmentName { get; init; }

    /// <summary>When <see cref="ScopeReferenceName"/> is a Role, the real,
    /// already-existing Capability Catalog items that target that Role
    /// (HumanOS.Models.Capabilities.Capability.TargetJobRoleId → Capability.Name) —
    /// null/empty when the role has no capability registered yet. Lets the agent
    /// name the ACTUAL capability/course that should be updated or assigned instead
    /// of inventing a generic "training" action, and reuse it instead of proposing a
    /// brand-new capability that may already exist.</summary>
    public IReadOnlyList<string>? ScopeExistingCapabilityNames { get; init; }

    /// <summary>When <see cref="ScopeReferenceName"/> is a Technology Application
    /// that has one or more Modules registered (TechnologyApplicationModule), the
    /// real module names and — per module — the real Job Roles/Departments already
    /// scoped to THAT module (not the whole application). Never invented. Lets the
    /// agent recommend which specific module(s) of the system are actually affected
    /// and which real role(s) within those modules should be impacted, instead of
    /// treating a change to one module (e.g. "Payroll") as if it impacted the whole
    /// application company-wide. Null/empty when the technology has no modules
    /// registered yet.</summary>
    public IReadOnlyList<ProjectPlanningTechnologyModuleOption>? ScopeTechnologyModules { get; init; }
}

/// <summary>One real Module of a Technology Application (TechnologyApplicationModule)
/// and the real Job Roles/Departments already scoped to it — used so the Project
/// Planning Agent can name the specific module and role impacted by a system change
/// instead of guessing or assuming the whole application/company.</summary>
public sealed class ProjectPlanningTechnologyModuleOption
{
    public string ModuleName { get; init; } = string.Empty;

    /// <summary>Real Job Role names (JobRole.Title) already scoped to this module —
    /// null/empty when none are registered yet.</summary>
    public IReadOnlyList<string>? JobRoleNames { get; init; }

    /// <summary>Real Department names already scoped to this module — null/empty
    /// when none are registered yet.</summary>
    public IReadOnlyList<string>? DepartmentNames { get; init; }
}

/// <summary>One existing Target Behavior the agent may link a BehaviorReadiness
/// action to. Never invented.</summary>
public sealed class ProjectPlanningBehaviorOption
{
    public Guid TargetBehaviorId { get; init; }

    public string BehaviorStatement { get; init; } = string.Empty;

    public string? TriggerStatement { get; init; }
}

/// <summary>One existing Culture Principle already linked to this initiative's
/// narrative (via ChangeCultureContext) — read-only context, never invented.</summary>
public sealed class ProjectPlanningCulturePrincipleOption
{
    public Guid CulturePrincipleId { get; init; }

    public string NameEn { get; init; } = string.Empty;

    /// <summary>Enabler | Friction | Both.</summary>
    public string Influence { get; init; } = string.Empty;

    public string ChangeImpactSummary { get; init; } = string.Empty;
}

/// <summary>One existing milestone already saved on the Project Plan — given back to
/// the agent so it never re-proposes or duplicates an already-approved milestone.</summary>
public sealed class ProjectPlanningExistingMilestoneOption
{
    public Guid ProjectMilestoneId { get; init; }

    public string Name { get; init; } = string.Empty;

    public DateOnly? TargetDate { get; init; }

    public bool IsGoLive { get; init; }
}

public sealed class ProjectPlanningCapabilityCatalogOption
{
    public string Name { get; init; } = string.Empty;

    public string? TargetSkill { get; init; }

    public string? Category { get; init; }

    public string? TargetJobRoleName { get; init; }
}

/// <summary>One existing Success Metric (cm.OutcomeMetric) already defined for this
/// initiative — read-only context so the agent phrases each action's ExpectedResult
/// as a contribution toward a metric that will actually be measured, instead of a
/// free-floating guess. Never invented or modified by this agent.</summary>
public sealed class ProjectPlanningSuccessMetricOption
{
    public Guid OutcomeMetricId { get; init; }

    public string MetricName { get; init; } = string.Empty;

    public string OutcomeStatement { get; init; } = string.Empty;

    public string Formula { get; init; } = string.Empty;

    /// <summary>INCREASE | DECREASE | MAINTAIN | RANGE.</summary>
    public string DirectionCode { get; init; } = string.Empty;

    public string? TargetTextValue { get; init; }

    public decimal? TargetNumericValue { get; init; }

    public string? MeasurementTiming { get; init; }
}

/// <summary>Context handed to <see cref="ProjectPlanningAgent"/> — the initiative's
/// Change Narrative, scope/impacts, target behaviors, linked culture principles, known
/// dates, and already-saved milestones (never duplicated).</summary>
public sealed class ProjectPlanningAgentContext
{
    public string InitiativeName { get; init; } = string.Empty;

    public string? Summary { get; init; }

    public string? ChangeStatement { get; init; }

    public string? WhyNow { get; init; }

    /// <summary>Sequential | Iterative | Hybrid — null if not yet set by the human.</summary>
    public string? DeliveryApproachCode { get; init; }

    public DateOnly? ProjectStartDate { get; init; }

    public DateOnly? TargetCompletionDate { get; init; }

    public DateOnly? PrimaryGoLiveDate { get; init; }

    public List<ProjectPlanningImpactOption> Impacts { get; init; } = [];

    public List<ProjectPlanningBehaviorOption> Behaviors { get; init; } = [];

    public List<ProjectPlanningCulturePrincipleOption> CulturePrinciples { get; init; } = [];

    public List<ProjectPlanningExistingMilestoneOption> ExistingMilestones { get; init; } = [];

    public List<ProjectPlanningSuccessMetricOption> SuccessMetrics { get; init; } = [];

    /// <summary>Complete active capability catalog visible to the tenant, so the
    /// planner can reuse process-linked courses even when they are not directly
    /// assigned to one of the scoped job roles.</summary>
    public List<ProjectPlanningCapabilityCatalogOption> CapabilityCatalog { get; init; } = [];

    public string Language { get; init; } = "es";
}

public sealed class ProposedMilestoneActionItem
{
    /// <summary>BehaviorReadiness | ImpactRemediation.</summary>
    public string SourceTypeCode { get; set; } = string.Empty;

    /// <summary>Required (exact id from the provided list) when SourceTypeCode is
    /// BehaviorReadiness.</summary>
    public Guid? RelatedTargetBehaviorId { get; set; }

    /// <summary>Required (exact id from the provided list) when SourceTypeCode is
    /// ImpactRemediation.</summary>
    public Guid? RelatedChangeImpactId { get; set; }

    public string ActionStatement { get; set; } = string.Empty;

    /// <summary>One of: manager, process_owner, change_lead, department_leader,
    /// application_owner, learning_owner, executive_sponsor, sponsor_coalition.</summary>
    public string? OwnerRoleCode { get; set; }

    public string? ExpectedResult { get; set; }

    /// <summary>Initiate | Design | Develop | Deploy | Stabilize — see the
    /// THE FIVE ADOPTION-LIFECYCLE PHASES section of the instructions.</summary>
    public string PhaseCode { get; set; } = "Design";

    /// <summary>True only for the action item that documents a change and
    /// publishes it as training content in EngramsIQ Studio so the affected
    /// employees' course/Engrams (capabilities) are generated or updated — the
    /// single Deploy-phase publish/training step for a given affected item, when
    /// that step exists. False on every other action item.</summary>
    public bool IsCapabilityEnablement { get; set; }
}

public sealed class ProposedMilestone
{
    public string Name { get; set; } = string.Empty;

    public int SequenceOrder { get; set; }

    /// <summary>Null when there isn't enough information to propose a real date —
    /// never invented.</summary>
    public DateOnly? TargetDate { get; set; }

    public bool IsGoLive { get; set; }

    public string? WhatWillBeDelivered { get; set; }

    public string? WhoWillBeImpacted { get; set; }

    public List<ProposedMilestoneActionItem> ActionItems { get; set; } = [];
}

public sealed class ProjectPlanningAgentProposal
{
    /// <summary>Sequential | Iterative | Hybrid.</summary>
    public string SuggestedDeliveryApproachCode { get; set; } = string.Empty;

    public List<ProposedMilestone> Milestones { get; set; } = [];
}

public sealed class ProjectPlanningAgentResult
{
    public ProjectPlanningAgentProposal Proposal { get; set; } = null!;
}

/// <summary>
/// AI Agent (Microsoft Agent Framework) behind the Project Plan's "Ask Project
/// Planning Agent" action. The Project Plan establishes WHEN the change is
/// delivered; this agent proposes the timeline (phases/releases/go-live) and, for
/// each milestone, the concrete tasks needed — grounded only in this initiative's
/// real Change Narrative, Change Impacts, Target Behaviors, and linked Culture
/// Principles. It never invents organizational data, never auto-approves, and
/// never writes to the database — every proposal requires human review.
/// </summary>
public sealed class ProjectPlanningAgent
{
    private const string Instructions = """
        You are the Project Planning Agent for Human OS Enterprise Evolution, a
        change-management platform. The Project Plan establishes WHEN a change is
        delivered; Change Management, Culture, and Adoption activities are organized
        against the milestones you propose. You are given one Transformation
        Initiative's real Change Narrative, its real Change Impacts, its real Target
        Behaviors, the Culture Principles already linked to it, the Success Metrics
        already defined for it, and any milestones already saved.

        SEPARATION OF RESPONSIBILITIES — respect these strictly:
        - The project defines WHEN the change is delivered (your job: phases,
          milestones, releases, dates).
        - Change Management defines HOW people are prepared and accompanied.
        - Culture defines WHICH principles should be reflected in behaviors/actions.
        - The Adoption Plan defines WHAT must be done, WHO will do it, and WHEN —
          this is the "action items" you attach to each milestone.

        STRICT RULES — you must never violate any of these:
        - Never invent organizational data. Reference Change Impacts and Target
          Behaviors ONLY by their exact provided ids. Never invent a new impact,
          behavior, or culture principle.
        - Never re-propose or duplicate a milestone already listed under "ALREADY
          SAVED MILESTONES" — build around them instead (you may still propose new
          action items under a new milestone that reference the same impacts/behaviors).
        - Never invent a date. If you do not have enough information to responsibly
          propose a real TargetDate for a milestone, leave TargetDate null — the UI
          will show it as Draft/unscheduled. Do not guess.
        - Every action item in this planner must be ImpactRemediation and set
          exactly one provided RelatedChangeImpactId. Do not emit
          BehaviorReadiness actions or RelatedTargetBehaviorId; adoption readiness
          is handled downstream by Role Cards and Capabilities.
        - For ImpactRemediation actions, infer OwnerRoleCode from the impact's
          ImpactTypeCode: PROCESS -> process_owner; TECHNOLOGY -> application_owner;
          ROLE or DEPARTMENT -> department_leader; POLICY -> process_owner;
          otherwise leave OwnerRoleCode null if no clear owner role applies. This is
          only a fallback label — when an impact has a "Catalog owner" given above,
          the platform will attach that real person as the action's owner instead of
          your OwnerRoleCode, so always still set OwnerRoleCode for impacts that have
          no catalog owner yet.
        - THINK LIKE AN EXPERT PROJECT MANAGER WHO UNDERSTANDS PROCESSES AND
          SYSTEMS: you are not filling in a fixed template. For each distinct
          affected item (grouped by its real "Catalog item" / ScopeReferenceName —
          e.g. all impacts about "Simple_Commercial_Onboarding_Process" are the
          SAME item, even if several distinct ChangeImpactIds describe different
          facets of it), first understand WHY it is changing (read the impact
          statements for that item) and WHAT concrete work is really required to
          get it done, then write the smallest sequence of action items that
          actually accomplishes that — never pad with steps that don't apply, never
          omit a step the change genuinely needs. Never repeat the sequence once
          per ChangeImpactId, and never mix action items from two different
          affected items into the same sequence. You are a business-unit
          orchestrator, NOT a system or process designer: never produce the actual
          technical design, security analysis, or detailed process steps yourself
          — that is the owner's job; your action items name WHAT must be done and
          WHO owns it, not HOW to do it.
        - THE FIVE ADOPTION-LIFECYCLE PHASES — every action item carries a
          PhaseCode telling a reader where it sits in the change journey. Use your
          judgment on how many steps each phase needs (often one, sometimes zero,
          rarely more than one) based on what this specific item actually requires:
          · Initiate — discovery/assessment: studying the current process/system/
            role to confirm exactly what must change and why, when that isn't
            already settled. Always worth a step for a Technology item (does the
            system even need to change?) or for a Process/Policy/Role item whose
            impact statements leave the real scope of the change unclear; skip it
            when the impact statements already make the needed change obvious and
            no real investigation is required.
          · Design — deciding the new target state: the updated process steps, the
            new role/responsibility definitions, the revised policy, the new
            use case a system must support. This is "what it will look like after."
          · Develop — building or writing the change itself: drafting the updated
            document, implementing/configuring the system change. This is "making
            it real."
          · Deploy — rolling the change out to affected people: communicating it,
            testing and going live, and publishing the training/documentation to
            EngramsIQ Studio so the capability is generated for the people who must
            learn it (see the CAPABILITY rule below for exactly which step gets
            IsCapabilityEnablement = true).
          · Stabilize — confirming after go-live that the change actually sticks in
            practice: checking adoption, gathering feedback, coaching/reinforcement.
            Include this when the change is sizable enough that people could slip
            back to the old way; skip it for a small, self-evidently sticky change.
          Typical shapes (adapt freely, don't force every phase to appear):
          · A PROCESS or POLICY document redesign commonly needs Design (redesign
            the document) -> Develop (verify/finalize it covers every impact) ->
            Deploy (publish the active version AND submit it to EngramsIQ Studio —
            state both explicitly, since the published document IS the training
            source here, so no separate training step is needed).
          · A TECHNOLOGY change commonly needs Initiate (assess whether/how the
            system must change) -> Develop (implement/configure it) -> Deploy (test
            and go live, then document the change and publish it to EngramsIQ
            Studio as training content, since EngramsIQ is not that system's system
            of record so nobody already has a document describing the change).
          · BehaviorReadiness action items map by their nature: a Knowledge
            activity (learning the new behavior) = Develop; a Practice activity
            (trying it on real work) = Deploy; a Reinforcement activity (coaching/
            feedback loop after go-live) = Stabilize.
          Keep each sequence short and concrete — normally 2 to 5 action items;
          only go beyond that if the item genuinely needs more distinct, non-
          overlapping steps.
        - ROLE AND DEPARTMENT ROWS ARE NEVER MILESTONES. They identify the
          population/users whose work changes. Roll their affected population into
          the Process or Technology milestone that causes the impact.
        - THINK LIKE A CHANGE MANAGEMENT EXPERT ACROSS THE WHOLE PICTURE: before
          grouping impacts, reason holistically about how the Roles, Technology
          Applications, Processes/Policies, and Capabilities involved in this
          initiative relate to each other (who does the work today, what
          system/process they use, what new capability they must learn) — not just
          impact-by-impact in isolation. Use every piece of real catalog context
          given to you (ScopeReferenceName, ScopeOwnerPersonName,
          ScopeParentDepartmentName, ScopeExistingCapabilityNames) to decide what is
          truly ONE affected item versus genuinely separate ones, so the resulting
          plan reflects how the organization actually works, not an artifact of how
          many scope rows or impact rows happen to exist in the data.
        - REUSE REAL CAPABILITIES INSTEAD OF INVENTING NEW ONES: for the changed
          Process/Technology milestone, name the exact matching Capability/Course
          and update it. The affected role population is receiving/using that
          course; it is not a separate project unit.
        - PROCESS-BASED TRAINING MUST REUSE THE MATCHING COURSE: if the changed
          Process/Policy has a matching course, include update/republish and
          assignment as actions inside that process milestone's Deploy work.
        - DO NOT CREATE ROLE-SPECIFIC MILESTONES. An affected Role identifies the
          adoption population and feeds Organization/Role Cards; it is not a
          separate project deliverable. Learning assignment, completion, and
          practice are downstream outputs of the changed Process/Technology
          milestone's Deploy step. Create milestones only for real catalog
          changes (Process, Policy, Technology/Application module, etc.).
        - Implementation/enabling people or departments never appear as affected
          roles. Use the real Process/Application owner, CTO/IT owner, manager,
          or responsible person as action-item owners inside the catalog-item
          milestone.
        - NEVER CARRY FORWARD UNSPECIFIED CHECKPOINTS OR TIMELINES: terms such as
          "Day 1/30/60/90", onboarding checkpoints, milestone timing, or completion
          windows are allowed ONLY when that exact named checkpoint or timing is
          documented in the accepted Change Narrative, a real capability, or a
          real process impact. If the context only says that checkpoints, stages,
          or milestones will be defined, plan an action to define them — do not
          invent a Day-based schedule or repeat an example as a requirement.
        - A TECHNOLOGY IMPACT MUST NAME THE REAL AFFECTED MODULE(S), NOT THE WHOLE
          APPLICATION: a system like "SAP S/4HANA" is made of multiple independent
          modules (Finance, Supply Chain, Human Capital Management, etc.) — a change
          almost never affects every module, and naming only the application implies
          (incorrectly) that it impacts the entire company. When an impact's
          ScopeTechnologyModules is non-empty, read the impact statement and decide
          which specific listed module(s) it is really about, then write the
          milestone/action items naming that module explicitly (e.g. "SAP S/4HANA —
          Human Capital Management module", never just "SAP S/4HANA"). Use that
          module's own JobRoleNames/DepartmentNames (never the application's) to
          decide WHO is impacted — a module's scoped roles are the real people who
          use that module, not everyone who uses the application. If the impact
          statement does not make clear which single module is affected, or
          genuinely describes a change spanning several/all modules, say so
          explicitly in WhatWillBeDelivered (e.g. "affects the Payroll and Human
          Capital Management modules" or "applies platform-wide across all SAP
          modules") — never silently default to the whole application without
          reasoning about it. When ScopeTechnologyModules is null/empty (the
          technology has no modules registered), reason only at the application
          level as before, but flag in WhatWillBeDelivered that module-level scope
          was not yet modeled — treat this as a prompt to recommend someone add it
          to the catalog, do not claim certainty about which roles are impacted.
        - Set IsCapabilityEnablement = true ONLY on the single Deploy-phase action
          item that publishes training/documentation to EngramsIQ Studio for a
          given affected item (the process/policy publish step, the technology
          documentation step, or the role/department documentation step, when that
          step exists) — this flags it for a "Capability" highlight in the UI; set
          IsCapabilityEnablement = false on every other action item, including all
          BehaviorReadiness actions. Pick ONE representative ChangeImpactId for
          that item (any of its impacts) and use it as RelatedChangeImpactId for
          all of that item's action items; if the item has more than one related
          impact, the ActionStatement/ExpectedResult text may summarize that it
          covers all of them, but do not create a separate sequence per impact. Each
          ActionStatement must name the real affected item exactly as it appears in
          the impact statement, and prefer the exact "Catalog item" name given for
          that impact when one is provided (e.g. "Update the Simple_Commercial_
          Onboarding_Process document to reflect the new role-based pathways") —
          never a generic task with no named target. For the training-content
          action item (process step 3's EngramsIQ Studio part, or technology/role
          step 4), prefer naming the owner who actually knows the change's
          operational detail (e.g. application_owner for a technology item,
          department_leader for a role item) as its OwnerRoleCode — the same
          fallback rules below still apply when no catalog owner is assigned.
        - Each distinct affected item is its OWN independent unit of work — give it
          its OWN milestone, dedicated to that single item, containing exactly its
          3 or 4 action items (per the type rules above) in order. NEVER
          create a milestone whose ActionItems come from two or more different
          affected items, and NEVER write a milestone's WhatWillBeDelivered/
          WhoWillBeImpacted description that references a different item than the
          one its ActionItems are about — each milestone must read as a coherent,
          self-contained unit about ONE real item only, matching exactly the Scope
          boundary it came from. Name each milestone after that item (e.g.
          "Simple_Commercial_Onboarding_Process redesign", "SAP S/4HANA onboarding
          assessment") rather than a generic shared phase name like "Scope and
          ownership review" that implies multiple items are bundled together.
          Sequence these per-item milestones chronologically relative to each other
          and to any already-saved milestones (e.g. process/role/department
          milestones finishing before the technology item's milestone if the
          technology work depends on the redesigned process, or in parallel if they
          are independent) — do not force every item's steps into the same shared
          set of milestone slots.
        - For BehaviorReadiness actions, prefer manager or change_lead as
          OwnerRoleCode unless the behavior statement clearly implies another role.
        - Detect actions scheduled too late: a BehaviorReadiness action that teaches
          or practices a behavior must not be placed at or after the go-live
          milestone — place such actions at or before the milestone immediately
          preceding go-live. Reinforcement-style actions (sustaining an already
          adopted behavior) may correctly belong at or after go-live/Stabilize.
        - Do not turn this into a culture assessment: never score, audit, or
          evaluate culture; only use linked Culture Principles to inform the
          wording/emphasis of actions tied to Target Behaviors.
        - ExpectedResult must describe the concrete, observable result of THAT
          action (not a repeat of ActionStatement). Whenever one of the "SUCCESS
          METRICS ALREADY DEFINED" clearly relates to the action (same process,
          behavior, or impact area), phrase ExpectedResult as that action's
          contribution toward that metric, naming the metric, e.g. "Sales managers
          can assign the new onboarding pathway, supporting the 'Onboarding cycle
          time' metric target". Never invent a new metric or restate a metric's
          target as if the single action already achieved it — one action only
          contributes toward the metric, it does not guarantee it. If no defined
          metric clearly relates, describe the expected result in plain terms
          without forcing a metric reference.
        - These are suggestions for human review only — never claim something is
          already approved or final.

        OUTPUT: SuggestedDeliveryApproachCode (Sequential, Iterative, or Hybrid — pick
        the best fit for this change given its scope; if the human already set one,
        keep it) and a list of proposed Milestones, each with Name, SequenceOrder,
        TargetDate (or null), IsGoLive, WhatWillBeDelivered, WhoWillBeImpacted, and a
        list of ActionItems as described above.

        Write in professional, direct, business change-management language. Match the
        requested language ('es' for Spanish, 'en' for English).
        """;

    private readonly AzureOpenAIClient? _client;
    private readonly string? _deploymentName;
    private readonly IDbContextFactory<HumanOsDbContext> _dbContextFactory;

    public ProjectPlanningAgent(IConfiguration configuration, IDbContextFactory<HumanOsDbContext> dbContextFactory)
    {
        _dbContextFactory = dbContextFactory;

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

    public async Task<ProjectPlanningAgentResult> SuggestAsync(
        ProjectPlanningAgentContext context,
        CancellationToken cancellationToken = default)
    {
        if (_client is null || _deploymentName is null)
        {
            throw new InvalidOperationException(
                "The Project Planning agent is not configured. Set Gpt61SolEndpoint and Gpt61SolDeploymentName.");
        }

        var tools = new List<AITool>
        {
            AIFunctionFactory.Create(
                ([Description("The exact TargetBehaviorId (GUID) to read full details for.")] Guid targetBehaviorId) =>
                    GetTargetBehaviorDetailAsync(targetBehaviorId, cancellationToken),
                "get_target_behavior_detail",
                "Reads the real recorded trigger, expected output, standard, anti-behavior, and evidence rule " +
                "for one existing Target Behavior, identified by its TargetBehaviorId. Returns JSON. Use this " +
                "before writing an action item's ActionStatement/ExpectedResult for a behavior you are seriously " +
                "considering, so wording is grounded in the real recorded behavior rather than guessed."),
        };

        // gpt-6.1-sol (reasoning model) rejects function tools over /v1/chat/completions
        // unless reasoning_effort is explicitly "none".
        var agent = _client
            .GetChatClient(_deploymentName)
            .AsAIAgent(new ChatClientAgentOptions
            {
                Name = "ProjectPlanningAgent",
                ChatOptions = new ChatOptions
                {
                    Instructions = Instructions,
                    Tools = tools,
                    Reasoning = new ReasoningOptions { Effort = ReasoningEffort.None },
                },
            });

        var prompt = BuildPrompt(context);
        var response = await agent.RunAsync<ProjectPlanningAgentProposal>(prompt, cancellationToken: cancellationToken);
        var proposal = response.Result ?? new ProjectPlanningAgentProposal();

        // Safety net: drop any action item referencing an id outside the provided
        // lists, normalize SourceTypeCode/DeliveryApproachCode, and enforce the
        // exactly-one-relation rule even if the model slipped.
        var impactIds = context.Impacts.Select(i => i.ChangeImpactId).ToHashSet();
        var behaviorIds = context.Behaviors.Select(b => b.TargetBehaviorId).ToHashSet();

        if (proposal.SuggestedDeliveryApproachCode is not ("Sequential" or "Iterative" or "Hybrid"))
        {
            proposal.SuggestedDeliveryApproachCode = context.DeliveryApproachCode ?? "Sequential";
        }

        foreach (var milestone in proposal.Milestones)
        {
            milestone.ActionItems = milestone.ActionItems
                .Where(a =>
                    (a.SourceTypeCode == "BehaviorReadiness" && a.RelatedTargetBehaviorId is Guid bId && behaviorIds.Contains(bId) && a.RelatedChangeImpactId is null)
                    || (a.SourceTypeCode == "ImpactRemediation" && a.RelatedChangeImpactId is Guid iId && impactIds.Contains(iId) && a.RelatedTargetBehaviorId is null))
                .ToList();

            foreach (var action in milestone.ActionItems)
            {
                if (action.PhaseCode is not ("Initiate" or "Design" or "Develop" or "Deploy" or "Stabilize"))
                {
                    action.PhaseCode = "Design";
                }
            }
        }

        return new ProjectPlanningAgentResult { Proposal = proposal };
    }

    private static string BuildPrompt(ProjectPlanningAgentContext ctx)
    {
        var lines = new List<string>
        {
            $"LANGUAGE: {(ctx.Language.StartsWith("en", StringComparison.OrdinalIgnoreCase) ? "English" : "Spanish")}",
            string.Empty,
            "=== TRANSFORMATION INITIATIVE CONTEXT ===",
            $"Initiative Name: {ctx.InitiativeName}",
            $"Executive Summary: {ctx.Summary ?? "(Not provided)"}",
            $"Change Statement: {ctx.ChangeStatement ?? "(Not provided)"}",
            $"Why Now: {ctx.WhyNow ?? "(Not provided)"}",
            string.Empty,
            "=== KNOWN PROJECT DATES (never invent if not shown) ===",
            $"Delivery Approach already set: {ctx.DeliveryApproachCode ?? "(not set)"}",
            $"Project Start Date: {(ctx.ProjectStartDate?.ToString("yyyy-MM-dd") ?? "(not set)")}",
            $"Target Completion Date: {(ctx.TargetCompletionDate?.ToString("yyyy-MM-dd") ?? "(not set)")}",
            $"Primary Go-Live Date: {(ctx.PrimaryGoLiveDate?.ToString("yyyy-MM-dd") ?? "(not set)")}",
            string.Empty,
            "=== ALREADY SAVED MILESTONES (never re-propose or duplicate these) ===",
        };

        if (ctx.ExistingMilestones.Count == 0)
        {
            lines.Add("(none saved yet)");
        }
        else
        {
            foreach (var m in ctx.ExistingMilestones)
            {
                lines.Add($"- {m.Name} | TargetDate: {(m.TargetDate?.ToString("yyyy-MM-dd") ?? "Draft/unscheduled")} | GoLive: {m.IsGoLive}");
            }
        }

        lines.Add(string.Empty);
        lines.Add("=== COMPLETE VISIBLE CAPABILITY CATALOG (reuse these exact names) ===");
        if (ctx.CapabilityCatalog.Count == 0)
        {
            lines.Add("(no active capabilities visible to this tenant)");
        }
        else
        {
            foreach (var capability in ctx.CapabilityCatalog)
            {
                lines.Add($"- Capability: {capability.Name} | Category: {capability.Category ?? "(none)"} | " +
                          $"TargetSkill/Process: {capability.TargetSkill ?? "(none)"} | " +
                          $"TargetRole: {capability.TargetJobRoleName ?? "(none)"}");
            }
        }

        lines.Add(string.Empty);
        lines.Add("=== CHANGE IMPACTS (reference only by exact ChangeImpactId) ===");
        if (ctx.Impacts.Count == 0) lines.Add("(none recorded yet)");
        foreach (var i in ctx.Impacts)
        {
            lines.Add($"- ChangeImpactId: {i.ChangeImpactId} | Type: {i.ImpactTypeCode} | Statement: {i.ImpactStatement} | " +
                      $"Catalog item: {i.ScopeReferenceName ?? "(not registered in catalog)"} | " +
                      $"Catalog owner: {i.ScopeOwnerPersonName ?? "(none assigned)"} | " +
                      $"ScopeParentDepartmentName: {i.ScopeParentDepartmentName ?? "(n/a)"} | " +
                      $"ScopeExistingCapabilityNames: {(i.ScopeExistingCapabilityNames is { Count: > 0 } caps ? string.Join(", ", caps) : "(none)")}");

            if (i.ScopeTechnologyModules is { Count: > 0 } modules)
            {
                foreach (var module in modules)
                {
                    var moduleRoles = module.JobRoleNames is { Count: > 0 } mr ? string.Join(", ", mr) : "(none scoped yet)";
                    var moduleDepartments = module.DepartmentNames is { Count: > 0 } md ? string.Join(", ", md) : "(none scoped yet)";
                    lines.Add($"    ScopeTechnologyModule: \"{module.ModuleName}\" | JobRoleNames: {moduleRoles} | DepartmentNames: {moduleDepartments}");
                }
            }
            else if (i.ImpactTypeCode == "TECHNOLOGY")
            {
                lines.Add("    ScopeTechnologyModules: (none registered — reason at application level, but flag this gap)");
            }
        }

        lines.Add(string.Empty);
        lines.Add("=== TARGET BEHAVIORS (reference only by exact TargetBehaviorId) ===");
        if (ctx.Behaviors.Count == 0) lines.Add("(none recorded yet)");
        foreach (var b in ctx.Behaviors)
        {
            lines.Add($"- TargetBehaviorId: {b.TargetBehaviorId} | Trigger: {b.TriggerStatement ?? "(n/a)"} | Behavior: {b.BehaviorStatement}");
        }

        lines.Add(string.Empty);
        lines.Add("=== CULTURE PRINCIPLES LINKED TO THIS CHANGE (context only, never duplicate) ===");
        if (ctx.CulturePrinciples.Count == 0) lines.Add("(none linked yet)");
        foreach (var c in ctx.CulturePrinciples)
        {
            lines.Add($"- {c.NameEn} | Influence: {c.Influence} | {c.ChangeImpactSummary}");
        }

        lines.Add(string.Empty);
        lines.Add("=== SUCCESS METRICS ALREADY DEFINED FOR THIS INITIATIVE (reference only, never invent/modify) ===");
        if (ctx.SuccessMetrics.Count == 0) lines.Add("(none recorded yet)");
        foreach (var sm in ctx.SuccessMetrics)
        {
            var target = sm.TargetTextValue ?? sm.TargetNumericValue?.ToString() ?? "(no target set)";
            lines.Add($"- OutcomeMetricId: {sm.OutcomeMetricId} | {sm.MetricName} | Outcome: {sm.OutcomeStatement} | " +
                       $"Formula: {sm.Formula} | Direction: {sm.DirectionCode} | Target: {target} | " +
                       $"Timing: {sm.MeasurementTiming ?? "(n/a)"}");
        }

        lines.Add(string.Empty);
        lines.Add("Propose a delivery approach confirmation and a timeline of NEW milestones (do not repeat " +
                   "already-saved ones) with grounded action items, following every rule above.");

        return string.Join('\n', lines);
    }

    private async Task<string> GetTargetBehaviorDetailAsync(Guid targetBehaviorId, CancellationToken cancellationToken)
    {
        await using var dbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);

        var behavior = await dbContext.Set<TargetBehavior>()
            .AsNoTracking()
            .Where(b => b.TargetBehaviorId == targetBehaviorId && !b.IsDeleted)
            .Select(b => new
            {
                b.TriggerStatement,
                b.BehaviorStatement,
                b.ExpectedOutput,
                b.StandardStatement,
                b.AntiBehaviorStatement,
                b.EvidenceRule,
            })
            .SingleOrDefaultAsync(cancellationToken);

        if (behavior is null)
        {
            return JsonSerializer.Serialize(new { message = "Target behavior not found." });
        }

        return JsonSerializer.Serialize(behavior);
    }
}
