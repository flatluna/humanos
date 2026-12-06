using Azure.AI.OpenAI;
using Azure.Identity;
using HumanOS.Agents.Studio;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using OpenAI.Chat;

namespace HumanOS.Agents.EnterpriseEvolution;

/// <summary>Context handed to <see cref="ChangeDiscoveryAgent"/> — the full
/// approved Change Narrative of an initiative (nothing else), so it can discover
/// the complete, mixed-type list of discrete changes it originates in a single
/// pass (Tier 1 of the 2-tier Change Discovery design: this agent finds WHAT
/// changes; the existing specialized agents — Process/Application/Department/
/// Role impact — are invoked afterwards, per discovered ChangeItem, to find WHO/
/// WHAT ELSE is affected by each one).</summary>
public sealed class ChangeDiscoveryContext
{
    public string InitiativeName { get; init; } = string.Empty;

    public string? Summary { get; init; }

    public string ChangeStatement { get; init; } = string.Empty;

    public string? NotChangingStatement { get; init; }

    public string? WhyNow { get; init; }

    public string? ProblemOpportunity { get; init; }

    /// <summary>The tenant's real, already-governed Business Processes and
    /// Policies (dbo.ProcessDocument) — given to the agent so PROCESS-type
    /// changes are grounded in an exact existing record (or explicitly say none
    /// match) instead of inventing paraphrased/fragmented titles.</summary>
    public IReadOnlyList<InventoryItem> ProcessInventory { get; init; } = Array.Empty<InventoryItem>();

    /// <summary>The tenant's real Technology Applications inventory — same
    /// purpose as <see cref="ProcessInventory"/> but for APPLICATION changes.</summary>
    public IReadOnlyList<InventoryItem> TechnologyInventory { get; init; } = Array.Empty<InventoryItem>();

    /// <summary>The tenant's real Departments inventory — given so
    /// REPORTING changes can reference a real department by name when relevant.</summary>
    public IReadOnlyList<InventoryItem> DepartmentInventory { get; init; } = Array.Empty<InventoryItem>();

    /// <summary>The changes already captured for this initiative (DRAFT or
    /// CONFIRMED cm.ChangeItem rows) — given so the agent never proposes a
    /// duplicate of something already on the list (e.g. re-proposing the same
    /// real Process both under its exact catalog name and under a different,
    /// paraphrased title).</summary>
    public IReadOnlyList<ExistingChangeItem> ExistingChangeItems { get; init; } = Array.Empty<ExistingChangeItem>();

    public string Language { get; init; } = "es";
}

/// <summary>One change already captured for the initiative — used purely as
/// de-duplication context for <see cref="ChangeDiscoveryAgent"/>, never
/// returned back to the caller.</summary>
public sealed class ExistingChangeItem
{
    public string ChangeTypeCode { get; init; } = string.Empty;

    public string Title { get; init; } = string.Empty;

    public Guid? MatchedReferenceId { get; init; }
}

/// <summary>One AI-discovered candidate change ("cm.ChangeItem" candidate) — never
/// saved directly; the human reviews each one and explicitly confirms or rejects
/// it via <see cref="HumanOS.Services.EnterpriseEvolution.ChangeItemService.SetStatusAsync"/>.</summary>
public sealed class ProposedChangeItem
{
    /// <summary>Short unique code the agent assigns, e.g. "C1". Used only to let
    /// OTHER proposed changes reference this one via
    /// <see cref="CausedByChangeCode"/> — not persisted on cm.ChangeItem.</summary>
    public string ChangeCode { get; set; } = string.Empty;

    /// <summary>PROCESS | APPLICATION | TOOL | MINDSET | REPORTING |
    /// PERFORMANCE_REVIEW | COMPENSATION | LOCATION. Deliberately excludes
    /// JOB_ROLE/BEHAVIOR — role impacts and target behaviors are OUTCOMES of
    /// these changes, discovered separately by downstream Role/Behavior
    /// agents, never standalone "changes originated" here.</summary>
    public string ChangeTypeCode { get; set; } = string.Empty;

    /// <summary>Short title, 1-200 characters.</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>Business explanation of what changes and why, grounded in the
    /// Narrative. 1-2,000 characters.</summary>
    public string ReasonStatement { get; set; } = string.Empty;

    /// <summary>Set ONLY when ChangeTypeCode is PROCESS/APPLICATION and Title
    /// matches an existing <see cref="InventoryItem"/> the agent was given —
    /// the exact Id of that real record, so the UI can show this change as
    /// grounded in a real, already-governed item. Null when no real record
    /// matches (the UI should surface this as "no existing process/app
    /// found" rather than treat it as a fabricated new one).</summary>
    public Guid? MatchedReferenceId { get; set; }

    /// <summary>The exact title of the matched inventory item (for display only —
    /// the UI re-resolves the live list by <see cref="MatchedReferenceId"/>).</summary>
    public string? MatchedTitle { get; set; }

    /// <summary>Set ONLY when ChangeTypeCode is APPLICATION and the matched
    /// Technology Application has a real <see cref="ModuleInventoryItem"/> that
    /// is the specific module affected by this change (e.g. "Human Capital
    /// Management") — the exact module name from inventory, never invented.
    /// Null when the change isn't scoped to a specific module.</summary>
    public string? MatchedModuleName { get; set; }

    /// <summary>The real Department this change is scoped to, when known (e.g. a
    /// REPORTING change's department from
    /// <see cref="ChangeDiscoveryContext.DepartmentInventory"/>). Null when not
    /// applicable/known — never invented.</summary>
    public string? DepartmentName { get; set; }

    /// <summary><see cref="ChangeCode"/> of ANOTHER change in this same proposal
    /// that originates/causes this one (e.g. a TOOL change exists BECAUSE a
    /// PROCESS change happened) — makes the connection between changes explicit
    /// instead of leaving every change looking unrelated. Null when this change
    /// is independently originated by the Narrative, not by another change.</summary>
    public string? CausedByChangeCode { get; set; }
}

public sealed class ChangeDiscoveryProposal
{
    public List<ProposedChangeItem> Changes { get; set; } = [];
}

public sealed class ChangeDiscoveryResult
{
    public ChangeDiscoveryProposal Proposal { get; set; } = null!;

    public AgentTokenUsage TokenUsage { get; set; } = null!;
}

/// <summary>
/// AI Agent (Microsoft Agent Framework) that reads the full approved Change
/// Narrative ONCE and discovers the complete, mixed-type list of discrete
/// changes ("ChangeItem" candidates) it originates — e.g. a single Narrative
/// may simultaneously change 2 Processes, 5 Applications, and 1 Job role's
/// responsibilities with no Process change at all. This is Tier 1 of the
/// 2-tier Change Discovery architecture: downstream Scope/Impact/Role/
/// Department candidate agents (<see cref="ProcessRoleImpactAgent"/> etc.) are
/// invoked afterwards per confirmed ChangeItem, grounded in it, instead of
/// reasoning over the whole initiative in isolation. Never writes to the
/// database itself — the human reviews, edits, confirms, or rejects every
/// candidate via ChangeItemService.
/// </summary>
public sealed class ChangeDiscoveryAgent
{
    private const string Instructions = """
        You are the Change Discovery Agent for Human OS Enterprise Evolution, a
        change-management platform. You are given the full approved Change
        Narrative of a Transformation Initiative (what changes, what explicitly
        does not change, why now, the problem/opportunity driving it). Your job
        is to identify the PRIMARY structural change and the ENABLING changes
        it requires — never invent changes that are not grounded in the text.

        SCOPE RULE — this agent identifies the primary process change, the
        enabling changes required in applications, tools, policies, data, or
        structure, and nothing else. It must NOT classify affected roles or
        target/expected behaviors as standalone changes. Roles and behaviors
        are OUTCOMES of the changes you discover here, not changes themselves
        — they are discovered separately, afterwards, by the downstream
        Process & Role Impact Agent and Behavior Agent, grounded in the changes
        you confirm. If you are tempted to produce an item like "Commercial
        Manager now does X" or "Employees communicate consistently", that
        content belongs INSIDE the ReasonStatement of the PROCESS/APPLICATION/
        TOOL change that causes it — never as its own item.

        For each discrete change you identify, classify it with exactly one of
        these ChangeTypeCode values:
        - PROCESS: a business process moves from one way of working to
          another. This is normally the PRIMARY change of the initiative.
        - APPLICATION: a software system/platform is introduced, replaced, or
          materially reconfigured (e.g. Excel replaced by Salesforce). Only
          propose this when the change requires modifying that system's
          configuration, flow, fields, or integrations — not merely because
          people will use it as part of the process.
        - TOOL: a smaller artifact/form/template/learning asset changes (e.g. a
          free-text report becomes a structured form, or onboarding learning
          content is updated) — distinct from a full APPLICATION change.
        - MINDSET: a belief or assumption changes at the organizational level
          (e.g. the organization stops treating a function as exclusively one
          team's responsibility).
        - REPORTING: a reporting line/organizational structure changes (e.g. a
          team moves from reporting to regional managers to a centralized
          structure).
        - PERFORMANCE_REVIEW: what is measured/weighted in a performance review
          changes (e.g. a manager's performance now includes a new KPI).
        - COMPENSATION: how compensation/bonus is calculated or tied to a new
          factor changes.
        - LOCATION: a physical/geographic location of work changes.

        One Narrative usually has exactly ONE primary PROCESS change plus
        several ENABLING changes of other types required to support it (e.g.
        one Process change AND one Tool change AND one Application change). It
        is also possible to have zero PROCESS changes if the Narrative is
        purely about e.g. compensation or reporting structure. Never produce
        more than one PROCESS item for the same real process — see the
        GROUNDING RULE below.

        GROUNDING RULE — this is the most important rule. You are given the
        tenant's REAL, already-governed inventory of Business
        Processes/Policies and Technology Applications. For PROCESS and
        APPLICATION changes:
        - If the Narrative's change maps to ONE real inventory item, you MUST
          produce EXACTLY ONE ChangeItem for it, with Title set to the EXACT
          inventory title (character for character), and set MatchedReferenceId
          to that item's Id and MatchedTitle to its exact title. NEVER produce
          a second item that merely paraphrases or summarizes the same real
          process/application under a different title — one real record means
          exactly one ChangeItem, full stop.
        - If the Narrative clearly changes a process/application that does NOT
          exist in the given inventory (a genuinely new one), you may propose
          it, but leave MatchedReferenceId null and make the Title unmistakably
          a new/not-yet-registered item (do not pretend it matches something
          real).
        - If you cannot find ANY real inventory item or genuinely new item that
          is actually affected for a given type, DO NOT PROPOSE ANYTHING of
          that type at all — simply omit it. Do not invent a plausible-sounding
          but ungrounded change just to populate every category. It is correct
          and expected for a Narrative to originate zero PROCESS changes, zero
          APPLICATION changes, etc.

        DEDUPLICATION RULE — you are given the list of changes ALREADY CAPTURED
        for this initiative (draft or confirmed). NEVER propose a change that
        duplicates one of them: if an already-captured change has the same
        MatchedReferenceId, or — when unmatched — the same or essentially the
        same real-world change (even under a different title), omit it
        entirely from your proposal. Only propose genuinely new changes that
        are not already on that list.

        CONNECTION RULE — nothing may be left floating and disconnected.
        - Assign every change a short unique ChangeCode ("C1", "C2", "C3"...).
        - If an enabling change (TOOL/APPLICATION/MINDSET/REPORTING/etc.)
          exists ONLY BECAUSE the primary PROCESS change happened, set
          CausedByChangeCode to that PROCESS change's ChangeCode. Leave it null
          only when the Narrative itself independently originates this change
          (not derived from another one you listed).
        - For REPORTING changes, set DepartmentName to the real, exact
          department name from the Departments inventory when the Narrative
          identifies which department's reporting line changes — otherwise
          leave it null rather than guess.

        TOOL vs APPLICATION DISAMBIGUATION RULE — before proposing a TOOL
        change, check the given Technology Application inventory first. If the
        artifact/content/form you are about to describe actually lives inside,
        or is a module/feature of, one of those REAL registered applications
        (e.g. onboarding learning content that is actually managed inside the
        tenant's SAP/Learning platform record), you MUST propose it as an
        APPLICATION change grounded to that real record (MatchedReferenceId
        set) instead of an ungrounded TOOL. When a module shows an explicit
        "linked to processes" list that includes the process this change
        belongs to, that is the STRONGEST possible grounding signal — prefer it
        over guessing from the module's name/description alone, and name that
        exact module in the ReasonStatement AND set MatchedModuleName to that
        exact module name (so the UI can show "System Name / Module" cleanly).
        A module's name/description alone (e.g. "Human Capital Management") is
        a weaker, secondary signal: do not assume it covers learning/training
        content just because it sounds HR-related — only ground to it (and set
        MatchedModuleName) if the module is genuinely about the artifact in
        question, or is explicitly linked to the process. Only use TOOL for an
        artifact that genuinely has no home in any registered application
        module, by name/description or explicit link (e.g. a brand-new,
        not-yet-tooled template/checklist/process document) — and in that case
        say so explicitly in the ReasonStatement (e.g. "not yet registered in
        any application or module").

        TOOL, MINDSET, REPORTING, PERFORMANCE_REVIEW, COMPENSATION, and
        LOCATION changes have no dedicated real-world catalog in this system,
        so for these types reason directly from the Narrative text as before
        (MatchedReferenceId stays null) — but still never invent one just to
        cover the category; only include it if the Narrative genuinely
        describes it.

        Do not describe HOW each change will be delivered/rolled out (no pilot
        phases, sprints, milestones-as-a-delivery-mechanism, governance
        process) — only WHAT changes and WHY, grounded in the Narrative.

        BEFORE/AFTER RULE — ReasonStatement must always be concrete, never
        abstract corporate language. State explicitly what the process/system
        looked like BEFORE and what it must become NOW, in plain terms (e.g.
        "Before: commercial onboarding content, sequencing, and manager
        handoffs varied by team and location. Now: new hires follow a
        standardized, role-based sequence with defined handoffs, milestones,
        and measurable readiness criteria." — not vague phrasing like
        "involvement becomes more consistent").

        For each change, write:
        - ChangeCode: short unique code per the CONNECTION RULE above.
        - Title: short, 1-200 characters (e.g. "Onboarding moves to role-based
          pathways", or the exact matched inventory title when grounded).
        - ReasonStatement: 1-2,000 characters, written per the BEFORE/AFTER
          RULE above — concrete, specific, naming the real before-state and
          after-state (not "the Narrative says...", describe the real business
          change itself).
        - MatchedReferenceId / MatchedTitle: set per the GROUNDING RULE above.
        - DepartmentName / CausedByChangeCode: set per the CONNECTION RULE
          above — null whenever not genuinely known, never guessed.

        If the Narrative genuinely originates no changes of a given type, simply
        omit that type — never pad the list with a weak/invented change just to
        cover every type.

        Write in professional, direct, business change-management language.
        Match the requested language ('es' for Spanish, 'en' for English).
        """;

    private readonly AzureOpenAIClient? _client;
    private readonly string? _deploymentName;

    public ChangeDiscoveryAgent(IConfiguration configuration)
    {
        // Same dedicated gpt-6.1-sol deployment used by the other Enterprise
        // Evolution reasoning-heavy agents (ScopeImpactAnalysisAgent, etc.).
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

    private static readonly HashSet<string> AllowedChangeTypeCodes =
    [
        "PROCESS", "APPLICATION", "TOOL", "MINDSET",
        "REPORTING", "PERFORMANCE_REVIEW", "COMPENSATION", "LOCATION",
    ];

    public async Task<ChangeDiscoveryResult> DiscoverAsync(
        ChangeDiscoveryContext context,
        CancellationToken cancellationToken = default)
    {
        if (_client is null || _deploymentName is null)
        {
            throw new InvalidOperationException(
                "The Change Discovery agent is not configured. Set AzureOpenAIEndpoint and AzureOpenAIDeploymentName.");
        }

        var agent = _client
            .GetChatClient(_deploymentName)
            .AsAIAgent(instructions: Instructions, name: "ChangeDiscoveryAgent");

        var prompt = BuildPrompt(context);

        var response = await agent.RunAsync<ChangeDiscoveryProposal>(prompt, cancellationToken: cancellationToken);

        var usage = response.Usage;
        var tokenUsage = new AgentTokenUsage
        {
            AgentName = "ChangeDiscoveryAgent",
            ModelName = _deploymentName,
            InputTokens = (int)(usage?.InputTokenCount ?? 0),
            OutputTokens = (int)(usage?.OutputTokenCount ?? 0),
            CachedInputTokens = (int)(usage?.CachedInputTokenCount ?? 0),
        };

        // Safety net: defensively drop any candidate the model produced with an
        // out-of-set ChangeTypeCode rather than surface an invalid value the UI
        // and ChangeItemService.ValidChangeTypeCodes would reject.
        var proposal = response.Result;
        if (proposal?.Changes is not null)
        {
            var processIds = context.ProcessInventory.Select(i => i.Id).ToHashSet();
            var technologyIds = context.TechnologyInventory.Select(i => i.Id).ToHashSet();
            var technologyModuleNames = context.TechnologyInventory.ToDictionary(
                i => i.Id,
                i => (i.ModuleDetails?.Select(m => m.Name) ?? Enumerable.Empty<string>())
                    .ToHashSet(StringComparer.OrdinalIgnoreCase));
            var knownDepartmentNames = context.DepartmentInventory
                .Select(i => i.Title)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            var existingMatchedIds = context.ExistingChangeItems
                .Where(e => e.MatchedReferenceId is not null)
                .Select(e => e.MatchedReferenceId!.Value)
                .ToHashSet();
            var existingTitles = context.ExistingChangeItems
                .Select(e => e.Title)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            proposal.Changes = proposal.Changes
                .Where(c => AllowedChangeTypeCodes.Contains(c.ChangeTypeCode))
                .ToList();

            var validChangeCodes = proposal.Changes
                .Select(c => c.ChangeCode)
                .Where(c => !string.IsNullOrWhiteSpace(c))
                .ToHashSet();

            // Safety net: never trust a MatchedReferenceId the model may have
            // hallucinated — it must be a real, in-tenant inventory Id of the
            // matching type, otherwise strip it (treat as unmatched/new rather
            // than falsely claim it points at a real record).
            foreach (var change in proposal.Changes)
            {
                var isValid = change.MatchedReferenceId is not null && change.ChangeTypeCode switch
                {
                    "PROCESS" => processIds.Contains(change.MatchedReferenceId.Value),
                    "APPLICATION" => technologyIds.Contains(change.MatchedReferenceId.Value),
                    _ => false,
                };

                if (!isValid)
                {
                    change.MatchedReferenceId = null;
                    change.MatchedTitle = null;
                    change.MatchedModuleName = null;
                }
                else if (!string.IsNullOrWhiteSpace(change.MatchedModuleName)
                    && change.ChangeTypeCode == "APPLICATION"
                    && change.MatchedReferenceId is not null
                    && (!technologyModuleNames.TryGetValue(change.MatchedReferenceId.Value, out var moduleNames)
                        || !moduleNames.Contains(change.MatchedModuleName)))
                {
                    // Safety net: never trust a module name the model may have
                    // invented — it must be a real module of the matched application.
                    change.MatchedModuleName = null;
                }

                if (!string.IsNullOrWhiteSpace(change.DepartmentName)
                    && !knownDepartmentNames.Contains(change.DepartmentName))
                {
                    // Safety net: never trust a department name the model may
                    // have invented — only real, in-tenant department names pass.
                    change.DepartmentName = null;
                }

                // Safety net: drop a CausedByChangeCode that doesn't point at a
                // real ChangeCode in this same proposal (hallucinated link).
                if (change.CausedByChangeCode is not null
                    && (!validChangeCodes.Contains(change.CausedByChangeCode) || change.CausedByChangeCode == change.ChangeCode))
                {
                    change.CausedByChangeCode = null;
                }
            }

            // Safety net: never re-propose a change already captured for this
            // initiative — same real record (MatchedReferenceId), or an
            // unmatched one whose title is effectively the same text.
            proposal.Changes = proposal.Changes
                .Where(c => !(c.MatchedReferenceId is not null && existingMatchedIds.Contains(c.MatchedReferenceId.Value)))
                .Where(c => !(c.MatchedReferenceId is null && existingTitles.Contains(c.Title)))
                .ToList();
        }

        return new ChangeDiscoveryResult
        {
            Proposal = proposal ?? new ChangeDiscoveryProposal(),
            TokenUsage = tokenUsage,
        };
    }

    private static string BuildPrompt(ChangeDiscoveryContext context)
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"Initiative: {context.InitiativeName}");
        if (!string.IsNullOrWhiteSpace(context.Summary))
        {
            sb.AppendLine($"Summary: {context.Summary}");
        }
        sb.AppendLine($"Change statement: {context.ChangeStatement}");
        if (!string.IsNullOrWhiteSpace(context.NotChangingStatement))
        {
            sb.AppendLine($"Explicitly NOT changing: {context.NotChangingStatement}");
        }
        if (!string.IsNullOrWhiteSpace(context.WhyNow))
        {
            sb.AppendLine($"Why now: {context.WhyNow}");
        }
        if (!string.IsNullOrWhiteSpace(context.ProblemOpportunity))
        {
            sb.AppendLine($"Problem/opportunity: {context.ProblemOpportunity}");
        }

        sb.AppendLine();
        sb.AppendLine("REAL INVENTORY (use for grounding PROCESS/APPLICATION/JOB_ROLE per the GROUNDING RULE):");

        if (context.ProcessInventory.Count == 0)
        {
            sb.AppendLine("Known Processes/Policies: (none registered)");
        }
        else
        {
            sb.AppendLine("Known Processes/Policies (Id | Title):");
            foreach (var item in context.ProcessInventory)
            {
                sb.AppendLine($"- {item.Id} | {item.Title}");
            }
        }

        if (context.TechnologyInventory.Count == 0)
        {
            sb.AppendLine("Known Technology Applications: (none registered)");
        }
        else
        {
            sb.AppendLine("Known Technology Applications (Id | Title | Registered modules/features — check these before proposing a TOOL):");
            foreach (var item in context.TechnologyInventory)
            {
                if (item.ModuleDetails is { Count: > 0 })
                {
                    var modules = string.Join("; ", item.ModuleDetails.Select(m =>
                        m.LinkedProcessTitles.Count > 0
                            ? $"{m.Name} (explicitly linked to processes: {string.Join(", ", m.LinkedProcessTitles)})"
                            : $"{m.Name} (no process explicitly linked)"));
                    sb.AppendLine($"- {item.Id} | {item.Title} | Modules: {modules}");
                }
                else
                {
                    var modules = item.Modules is { Count: > 0 }
                        ? string.Join(", ", item.Modules)
                        : "(no modules registered)";
                    sb.AppendLine($"- {item.Id} | {item.Title} | Modules: {modules}");
                }
            }
        }

        if (context.DepartmentInventory.Count > 0)
        {
            sb.AppendLine("Known Departments (for context only, not a ChangeTypeCode): "
                + string.Join(", ", context.DepartmentInventory.Select(d => d.Title)));
        }

        sb.AppendLine();
        if (context.ExistingChangeItems.Count == 0)
        {
            sb.AppendLine("Already captured changes for this initiative: (none yet)");
        }
        else
        {
            sb.AppendLine("Already captured changes for this initiative (per the DEDUPLICATION RULE — do not re-propose any of these):");
            foreach (var item in context.ExistingChangeItems)
            {
                sb.AppendLine($"- [{item.ChangeTypeCode}] {item.Title}");
            }
        }

        sb.AppendLine($"Language: {context.Language}");
        return sb.ToString();
    }
}
