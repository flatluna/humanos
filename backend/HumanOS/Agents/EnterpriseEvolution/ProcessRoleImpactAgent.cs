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

    /// <summary>The tenant's real, already-governed Business Processes and Policies
    /// (dbo.ProcessDocument) — given to the agent so it can match an existing
    /// record by exact title instead of inventing generic scope text.</summary>
    public IReadOnlyList<InventoryItem> ProcessInventory { get; init; } = Array.Empty<InventoryItem>();

    /// <summary>The tenant's real Technology Applications inventory — same
    /// purpose as <see cref="ProcessInventory"/> but for TECHNOLOGY scope rows.</summary>
    public IReadOnlyList<InventoryItem> TechnologyInventory { get; init; } = Array.Empty<InventoryItem>();

    /// <summary>The tenant's real Job Roles inventory — same purpose as
    /// <see cref="ProcessInventory"/> but for ROLE scope/impact rows.</summary>
    public IReadOnlyList<InventoryItem> RoleInventory { get; init; } = Array.Empty<InventoryItem>();

    /// <summary>The tenant's real Departments inventory — same purpose as
    /// <see cref="ProcessInventory"/> but for DEPARTMENT scope rows.</summary>
    public IReadOnlyList<InventoryItem> DepartmentInventory { get; init; } = Array.Empty<InventoryItem>();

    /// <summary>Titles of the Processes/Policies already accepted into scope for this
    /// initiative (cascade root) — passed to the Applications/Departments/Roles
    /// candidate agents so they reason about THESE specific processes, not the whole
    /// narrative in the abstract.</summary>
    public IReadOnlyList<string> SelectedProcesses { get; init; } = Array.Empty<string>();

    /// <summary>Titles of the Applications already accepted into scope — passed to the
    /// Departments/Roles candidate agents as cascade context (step 2 -&gt; 3/4).</summary>
    public IReadOnlyList<string> SelectedApplications { get; init; } = Array.Empty<string>();

    /// <summary>Titles of the Departments already accepted into scope — passed to the
    /// Roles candidate agent as cascade context (step 3 -&gt; 4).</summary>
    public IReadOnlyList<string> SelectedDepartments { get; init; } = Array.Empty<string>();

    public string Language { get; init; } = "es";
}

/// <summary>One real, already-governed record the agent can match a scope element
/// against (a Business Process/Policy or a Technology Application).</summary>
public sealed class InventoryItem
{
    public Guid Id { get; init; }

    public string Title { get; init; } = string.Empty;

    /// <summary>Only set for process-inventory items: "BusinessProcess" or "Policy".</summary>
    public string? Kind { get; init; }

    /// <summary>Only set for technology-inventory items: the names of this
    /// application's registered <see cref="HumanOS.EnterpriseEvolution.Technology.Models.TechnologyApplicationModule"/>
    /// rows, if any. Lets the Technology Candidate Agent name a specific module
    /// instead of the whole application.</summary>
    public IReadOnlyList<string>? Modules { get; init; }

    /// <summary>Only set for technology-inventory items that have registered
    /// modules: per-module detail including the module's explicit Processes/
    /// Policies links (cm.TechnologyApplicationModuleProcess), so an agent can
    /// ground a TOOL/APPLICATION proposal to the exact module that is already
    /// linked to the process in scope — a stronger signal than matching module
    /// names/descriptions alone.</summary>
    public IReadOnlyList<ModuleInventoryItem>? ModuleDetails { get; init; }

    /// <summary>Only set for role-inventory items: the real Department this Job
    /// Role belongs to (JobRole.DepartmentId → Department.Name), so an agent can
    /// name the role's real department instead of leaving it disconnected.</summary>
    public string? DepartmentName { get; init; }
}

/// <summary>One module/component of a <see cref="InventoryItem"/> technology
/// application, with its explicit real-data links — currently only the
/// Processes/Policies it is registered against — so agents can ground on an
/// exact linkage instead of guessing from the module's name/description.</summary>
public sealed class ModuleInventoryItem
{
    public string Name { get; init; } = string.Empty;

    public string? Description { get; init; }

    /// <summary>Titles of the real Processes/Policies explicitly linked to this
    /// module (cm.TechnologyApplicationModuleProcess), if any.</summary>
    public IReadOnlyList<string> LinkedProcessTitles { get; init; } = Array.Empty<string>();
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

    /// <summary>Set ONLY when ScopeTypeCode is PROCESS/POLICY/TECHNOLOGY and the
    /// ScopeStatement matches an existing <see cref="InventoryItem"/> the agent was
    /// given — the exact Id of that real record, so the UI can preselect it as the
    /// ChangeScope.ReferenceId. Null when it's a new/not-yet-modeled element.</summary>
    public Guid? MatchedReferenceId { get; set; }

    /// <summary>The exact title of the matched inventory item (for display only —
    /// the UI re-resolves the live list by <see cref="MatchedReferenceId"/>).</summary>
    public string? MatchedTitle { get; set; }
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

/// <summary>One EXISTING Business Process or Policy (from <see cref="ProcessRoleImpactContext.ProcessInventory"/>)
/// the agent believes is a candidate to change because of this initiative. Always
/// references a real, already-governed record — the agent is never allowed to invent one
/// (see <see cref="ProcessPolicyCandidateAgentInstructions"/>).</summary>
public sealed class ProcessPolicyCandidate
{
    /// <summary>Exact Id of the matched <see cref="InventoryItem"/>.</summary>
    public Guid ReferenceId { get; set; }

    /// <summary>Exact title of the matched inventory item.</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>"BusinessProcess" or "Policy" (copied from the matched inventory item's Kind).</summary>
    public string TypeCode { get; set; } = string.Empty;

    /// <summary>Why this specific existing process/policy is likely affected by the change
    /// (business language, ties back to the Change Narrative). Kept for backward
    /// compatibility — the UI now prefers <see cref="WhyItChanges"/>/<see cref="WhatChanges"/>
    /// when present.</summary>
    public string ReasonStatement { get; set; } = string.Empty;

    /// <summary>Explains WHY this existing process/policy is affected — the business
    /// driver from the Change Narrative (e.g. "Commercial onboarding currently varies
    /// by team and location, causing uneven readiness.").</summary>
    public string WhyItChanges { get; set; } = string.Empty;

    /// <summary>Describes WHAT the process/policy becomes — the concrete new/target
    /// state, i.e. what must actually change in the real process (e.g. "New hires
    /// follow a standardized, role-based pathway with defined handoffs, milestones,
    /// and readiness criteria.").</summary>
    public string WhatChanges { get; set; } = string.Empty;
}

public sealed class ProcessPolicyCandidateProposal
{
    public List<ProcessPolicyCandidate> Candidates { get; set; } = [];
}

public sealed class ProcessPolicyCandidateResult
{
    public ProcessPolicyCandidateProposal Proposal { get; set; } = null!;

    public AgentTokenUsage TokenUsage { get; set; } = null!;
}

/// <summary>One EXISTING Technology Application (from <see cref="ProcessRoleImpactContext.TechnologyInventory"/>)
/// the agent believes is a candidate to change/replace/reconfigure because of this
/// initiative. Always references a real, already-governed record.</summary>
public sealed class TechnologyCandidate
{
    /// <summary>Exact Id of the matched <see cref="InventoryItem"/>.</summary>
    public Guid ReferenceId { get; set; }

    /// <summary>Exact name of the matched inventory item.</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>Why this specific existing application is likely affected by the change
    /// (business language, ties back to the Change Narrative).</summary>
    public string ReasonStatement { get; set; } = string.Empty;

    /// <summary>Exact name of the specific, already-registered module within this
    /// application (from its Modules list) that is actually affected — never the
    /// whole application generically. Null only when the application has NO
    /// registered modules yet (in which case ReasonStatement must say so).</summary>
    public string? ModuleName { get; set; }

    /// <summary>ConfirmedChange | ReviewRequired. Linked process evidence is
    /// enough for ReviewRequired, not enough to claim the system must change.</summary>
    public string AssessmentStatusCode { get; set; } = "ReviewRequired";
}

public sealed class TechnologyCandidateProposal
{
    public List<TechnologyCandidate> Candidates { get; set; } = [];
}

public sealed class TechnologyCandidateResult
{
    public TechnologyCandidateProposal Proposal { get; set; } = null!;

    public AgentTokenUsage TokenUsage { get; set; } = null!;
}

public sealed class DepartmentCandidate
{
    /// <summary>Exact Id of the matched <see cref="InventoryItem"/>.</summary>
    public Guid ReferenceId { get; set; }

    /// <summary>Exact name of the matched inventory item.</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>Why this specific existing department is likely affected/involved by
    /// the change (business language, ties back to the Processes/Applications already
    /// in scope). Must stay about the DEPARTMENT's own operations — never restate an
    /// Application's own configuration/integration details (those belong on that
    /// Application's own scope row).</summary>
    public string ReasonStatement { get; set; } = string.Empty;

    /// <summary>"Impacted" (the department's own day-to-day operations change in the
    /// future state) or "Implementation" (the department owns/builds/configures the
    /// change — e.g. IT/CTO owning a system update — but its own day-to-day
    /// operations don't permanently change). Defaults to "Impacted" when omitted.</summary>
    public string DepartmentRelationshipTypeCode { get; set; } = "Impacted";
}

public sealed class DepartmentCandidateProposal
{
    public List<DepartmentCandidate> Candidates { get; set; } = [];
}

public sealed class DepartmentCandidateResult
{
    public DepartmentCandidateProposal Proposal { get; set; } = null!;

    public AgentTokenUsage TokenUsage { get; set; } = null!;
}

public sealed class RoleCandidate
{
    /// <summary>Exact Id of the matched <see cref="InventoryItem"/>.</summary>
    public Guid ReferenceId { get; set; }

    /// <summary>Exact name of the matched inventory item.</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>Why this specific existing role is likely affected/involved by the
    /// change (business language, ties back to the Processes/Applications/Departments
    /// already in scope). Must stay about the ROLE's own work — never restate an
    /// Application/Technology configuration detail that belongs to that Application's
    /// own scope row instead.</summary>
    public string ReasonStatement { get; set; } = string.Empty;

    /// <summary>"Impacted" (the role's own day-to-day work changes in the future
    /// state) or "Implementation" (the role helps build/configure/deploy the
    /// change but its own day-to-day work doesn't permanently change). Defaults
    /// to "Impacted" when omitted.</summary>
    public string RoleRelationshipTypeCode { get; set; } = "Impacted";
}

public sealed class RoleCandidateProposal
{
    public List<RoleCandidate> Candidates { get; set; } = [];
}

public sealed class RoleCandidateResult
{
    public RoleCandidateProposal Proposal { get; set; } = null!;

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

           You are given the tenant's REAL, already-governed Business
           Process/Policy inventory, Technology Application inventory, and Job
           Role inventory (see "EXISTING INVENTORY" below). When a ScopeTypeCode
           PROCESS, POLICY, TECHNOLOGY, or ROLE row clearly refers to one of
           those existing records, you MUST use that record's EXACT title in
           ScopeStatement and set MatchedReferenceId to that record's exact Id
           and MatchedTitle to its exact title — never paraphrase or invent a
           similar-sounding name when a real match exists. If no existing record
           matches, leave MatchedReferenceId/MatchedTitle null (it's a new,
           not-yet-documented process/policy/technology/role).

           STRICT RULE for ScopeTypeCode = PROCESS, POLICY, TECHNOLOGY, or ROLE:
           these four types represent real, governed records in this tenant's
           inventory (see "EXISTING INVENTORY" below) — you may ONLY propose a
           row of one of these four types when it names a SPECIFIC existing
           record from that inventory (set MatchedReferenceId/MatchedTitle to
           it). Never invent a vague/generic statement (e.g. "existing learning
           and collaboration tools", "the current onboarding process", "sales
           managers" when no such job role exists) that does not correspond to
           one real named record in the inventory — if no real record fits, omit
           that row entirely rather than fabricate one. It is completely fine,
           and expected, for the inventory to have zero matches for some
           initiatives — in that case produce FEWER ScopeElements of type
           PROCESS/POLICY/TECHNOLOGY/ROLE (or none at all), and lean on
           ORGANIZATION, DEPARTMENT, LOCATION, or POPULATION rows instead,
           which are not tied to a governed inventory and may be described in
           general terms.

        2. ImpactElements: for EVERY ScopeElement, identify 1-2 organizational
           effects it creates. Each row has a unique ImpactCode ("I1", "I2", ...),
           the ScopeCode of the scope element that creates it, an ImpactTypeCode
           from PROCESS, ROLE, CAPABILITY, TECHNOLOGY, POLICY, DEPARTMENT, METRIC,
           COMMUNICATION, CULTURE, an ImpactStatement (the effect, in business
           terms — e.g. "Hiring managers become responsible for assigning
           onboarding pathways"), and a SourceNarrativeElement (a short quote or
           paraphrase of the Change Narrative statement this impact comes from).
           Do not produce impacts for OUT_OF_SCOPE elements. The same STRICT RULE
           above applies to ImpactTypeCode = ROLE or TECHNOLOGY rows: only name a
           real role/application from the inventory, or omit it.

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

    private const string CandidateInstructions = """
        You are the Process & Policy Candidate Agent for Human OS Enterprise Evolution,
        a change-management platform. Your ONLY job is: given the approved Change
        Narrative (what is changing, what is not, why now, the problem/opportunity)
        and the tenant's REAL, already-governed inventory of Business Processes and
        Policies, identify which of those EXISTING records are likely candidates to
        change because of this initiative, and explain why.

        STRICT RULES:
        - You may ONLY return records that appear in the "EXISTING INVENTORY" list
          given to you below. Copy ReferenceId and Title EXACTLY as given — never
          invent, paraphrase, or guess a process/policy name that is not in that list.
        - Set TypeCode to exactly "BusinessProcess" or "Policy" as given in the
          inventory for that record.
        - If NONE of the listed records are plausibly affected by this change, return
          an EMPTY Candidates list. Returning zero candidates is the CORRECT answer
          for many initiatives — never pad the list with unrelated records just to
          have output.
        - NEVER INVENT FACTS: every concrete detail in WhyItChanges/WhatChanges
          (adjectives judging the current state such as "informal"/"manual"/
          "ad-hoc", named steps, specific cadences or dates such as "Day 1, 30, 90",
          specific tools, or specific acceptance criteria) MUST be explicitly
          present in the Change Narrative text you were given — never add a
          plausible-sounding specific the Narrative does not state. If the
          Narrative only speaks in general terms (e.g. "defined milestones" with
          no cadence given, or "uneven" without calling it "informal"), WhatChanges
          must stay at that SAME level of generality — paraphrase the Narrative's
          own words, don't elaborate on them with invented specifics. It is better
          to produce a short, general, clearly-a-draft statement than a detailed
          but fabricated one.
        - For each candidate, fill in TWO distinct fields — never merge them into one
          vague paragraph:
          - WhyItChanges: the short, specific business driver — why THIS process/
            policy is affected, grounded ONLY in what the Change Narrative actually
            says (the BEFORE state / the problem) — do not characterize or judge
            the current state beyond the Narrative's own words.
          - WhatChanges: the NEW/target state of the process, in plain operational
            terms (the AFTER state), restating what the Narrative itself describes
            — not a generic "it will improve", but also not invented implementation
            detail the Narrative never mentioned.
          Also set ReasonStatement = WhyItChanges + " " + WhatChanges (kept for
          older clients) so both pieces of information are always available.
        - Do not propose new/future processes or policies that do not already exist
          in the inventory, and do not propose Technology, Department, or Role scope
          items here — this agent covers ONLY Business Processes and Policies.

        Write in professional, direct, business change-management language. Match
        the requested language ('es' for Spanish, 'en' for English).
        """;

    private const string TechnologyCandidateInstructions = """
        You are the Technology & Applications Candidate Agent for Human OS Enterprise
        Evolution, a change-management platform. Your ONLY job is: given the approved
        Change Narrative, the SPECIFIC Processes/Policies the human has already
        confirmed are in scope for this initiative (see "SELECTED PROCESSES/POLICIES
        IN SCOPE" below — this is your primary reasoning anchor, since applications
        are affected because of the processes they support), and the tenant's REAL,
        already-governed Technology Applications inventory, identify which of those
        existing applications or modules are linked to the changed process and
        therefore REQUIRE IMPACT REVIEW. A linked module is not automatically
        changed: return it as ReviewRequired unless the Narrative explicitly proves
        a required reconfiguration/integration/replacement, in which case use
        ConfirmedChange.

        STRICT RULES:
        - You may ONLY return records that appear in the "EXISTING INVENTORY" list
          given to you below. Copy ReferenceId and Title EXACTLY as given — never
          invent an application name, vendor, or system that is not in that list.
        - If NONE of the listed applications are linked to or plausibly affected by this change,
          return an EMPTY Candidates list. Returning zero candidates is the CORRECT
          answer for many initiatives — never pad the list with unrelated records
          just to have output.
        - For each candidate, ReasonStatement must distinguish "the process changed
          and this module supports it, so review is required" from "the system
          itself is confirmed to require a change." LinkedProcessTitles are
          evidence for ReviewRequired, never proof by themselves of a change.
        - Set AssessmentStatusCode to "ConfirmedChange" ONLY when the Narrative
          explicitly states a system/module change requirement. Otherwise set
          "ReviewRequired". ReviewRequired is the default and expected outcome.
        - For each candidate, ReasonStatement must be a short, specific, business
          explanation of why THIS SPECIFIC application requires review, grounded
          in the Change Narrative and, whenever possible, tied explicitly to one of
          the SELECTED PROCESSES/POLICIES IN SCOPE — not generic boilerplate. Never
          invent a specific detail (a cadence, a configuration step, a qualifier
          like "informal"/"manual") the Narrative does not actually state.
        - NEVER scope a candidate to the whole application generically. Each
          application in the inventory list below shows its registered Modules (if
          any). When an application has one or more registered modules, you MUST
          set ModuleName to the single, exact name of the one module most likely
          affected (copied exactly from that application's module list) — never
          leave it null and never invent a module name not in that list. Only when
          an application has NO registered modules at all may ModuleName be null;
          in that case say explicitly in ReasonStatement that the specific module
          is not yet identified in the inventory and should be confirmed with IT.
        - Do not propose new/future applications that do not already exist in the
          inventory, and do not propose Process, Policy, Department, or Role scope
          items here — this agent covers ONLY Technology Applications.

        Write in professional, direct, business change-management language. Match
        the requested language ('es' for Spanish, 'en' for English).
        """;

    private const string DepartmentCandidateInstructions = """
        You are the Departments Candidate Agent for Human OS Enterprise Evolution, a
        change-management platform. Your ONLY job is: given the approved Change
        Narrative, the SPECIFIC Processes/Policies and Applications the human has
        already confirmed are in scope for this initiative (see "SELECTED ... IN
        SCOPE" sections below — these are your primary reasoning anchor, since
        departments are affected because of the processes/applications they use),
        and the tenant's REAL, already-registered Departments inventory, identify
        which of those EXISTING departments are likely to be affected by this
        initiative, and explain why.

        THINK LIKE A CHANGE MANAGER, not an IT project planner. For every candidate
        department, ask yourself this test BEFORE writing anything: "Does this
        department's own day-to-day operations change because the PROCESS changed —
        or are they only here because they own/build/configure/maintain an
        APPLICATION that is in scope?" The people truly "Impacted" by a process or
        system change are its USERS — the department(s) whose people actually use
        that process/system day to day (e.g. Sales, since Sales Executives use the
        onboarding process and SAP HCM) — NOT the department that owns, builds, or
        configures it. A department that owns or implements an Application in scope
        (e.g. IT/CTO updating SAP S/4HANA fields or workflows) is, BY ITSELF, NEVER
        "Impacted" — owning the implementation work is not the same as using the
        process/system or having its own operations change. That department is
        only "Impacted" if its own people are ALSO users of the changed
        process/system, or if its own day-to-day operations separately,
        permanently change in the future-state process — not merely because it
        did the implementation work.

        STRICT RULES:
        - You may ONLY return records that appear in the "EXISTING INVENTORY" list
          given to you below. Copy ReferenceId and Title EXACTLY as given — never
          invent a department name that is not in that list.
        - If NONE of the listed departments are plausibly affected, return an EMPTY
          Candidates list. Returning zero candidates is the CORRECT answer for many
          initiatives — never pad the list with unrelated records just to have
          output.
        - For each candidate, ReasonStatement must be a short, specific, business
          explanation of why THIS SPECIFIC department is likely affected or
          involved, grounded in the Change Narrative and, whenever possible, tied
          explicitly to one of the SELECTED PROCESSES/POLICIES or APPLICATIONS IN
          SCOPE — not generic boilerplate. Never invent a specific detail (a
          cadence, a configuration step, a qualifier like "informal"/"manual") the
          Narrative does not actually state. ReasonStatement must stay about the
          DEPARTMENT's own operations — never restate an Application's own
          configuration/integration details (e.g. "must lead updates to HCM
          workflows, role templates..."); that belongs on the Application's own
          scope row, not here.
        - Set DepartmentRelationshipTypeCode to exactly "Impacted" for every
          returned department. Return it only when the department's own
          day-to-day operations permanently change in the future state.
        - NEVER return a department merely because it owns, builds, configures,
          integrates, or deploys the change. IT/CTO delivery work belongs in
          Project Plan owners and action items, not in affected Departments.
        - Do not propose new/future departments that do not already exist in the
          inventory, and do not propose Process, Policy, Technology, or Role scope
          items here — this agent covers ONLY Departments.

        Write in professional, direct, business change-management language. Match
        the requested language ('es' for Spanish, 'en' for English).
        """;

    private const string RoleCandidateInstructions = """
        You are the Roles Candidate Agent for Human OS Enterprise Evolution, a
        change-management platform. Your ONLY job is: given the approved Change
        Narrative, the SPECIFIC Processes/Policies, Applications, and Departments the
        human has already confirmed are in scope for this initiative (see "SELECTED
        ... IN SCOPE" sections below — these are your primary reasoning anchor,
        since roles are affected because of the processes/applications/departments
        they belong to or operate), and the tenant's REAL, already-registered Job
        Roles inventory, identify which of those EXISTING roles are likely to be
        affected by this initiative, and explain why.

        THINK LIKE A CHANGE MANAGER, not an IT project planner. For every candidate
        role, ask yourself this test BEFORE writing anything: "Does this person's
        own day-to-day work, decisions, or expectations change because the PROCESS
        changed — or are they only here because they build/configure/maintain an
        APPLICATION that is in scope?" The people truly "Impacted" by a process or
        system change are its USERS — the roles that actually use that
        process/system day to day (e.g. Sales Executive, who uses the onboarding
        process and SAP HCM) — NOT the role that builds, configures, or supports
        it. A role that configures, integrates, or supports an Application in
        scope (e.g. a technical/IT/engineering role updating SAP S/4HANA fields or
        workflows) is, BY ITSELF, NEVER "Impacted" — building the tool is not the
        same as using the process/system or having that role's own work change.
        That role is only "Impacted" if it is ALSO a user of the changed
        process/system, or if its own day-to-day work separately, permanently
        changes in the future-state process — not merely because it did the
        implementation work.

        STRICT RULES:
        - You may ONLY return records that appear in the "EXISTING INVENTORY" list
          given to you below. Copy ReferenceId and Title EXACTLY as given — never
          invent a role title that is not in that list.
        - If NONE of the listed roles are plausibly affected, return an EMPTY
          Candidates list. Returning zero candidates is the CORRECT answer for many
          initiatives — never pad the list with unrelated records just to have
          output.
        - For each candidate, ReasonStatement must be a short, specific, business
          explanation of why THIS SPECIFIC role is likely affected or involved,
          grounded in the Change Narrative and, whenever possible, tied explicitly
          to one of the SELECTED PROCESSES/POLICIES, APPLICATIONS, or DEPARTMENTS
          IN SCOPE — not generic boilerplate. Never invent a specific detail (a
          cadence, a configuration step, a qualifier like "informal"/"manual") the
          Narrative does not actually state. ReasonStatement must stay about the
          ROLE's own work (what changes for the people in that role, or what they
          will do to help deliver the change) — never restate an Application's own
          configuration/integration details (e.g. "updates SAP S/4HANA HCM role
          templates"); that belongs on the Application's own scope row, not here.
        - Set RoleRelationshipTypeCode to exactly "Impacted" for every returned
          role. This output is only for people whose own day-to-day work or
          expectations permanently change in the future state (e.g. Sales
          Executive follows the role-based pathway).
        - NEVER return a delivery, implementation, configuration, integration,
          technical-owner, approver, sponsor, or support-only role merely because
          it has work in the Project Plan. Those responsibilities belong to
          milestone owners/action items and must not become Role Scope candidates.
        - Do not propose new/future roles that do not already exist in the
          inventory, and do not propose Process, Policy, Technology, or Department
          scope items here — this agent covers ONLY Job Roles.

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

    /// <summary>Narrower sibling of <see cref="DraftAsync"/> used by wizard Step 3's
    /// "Processes &amp; Policies" sub-tab — recommends ONLY existing, already-governed
    /// Business Processes/Policies that are candidates to change, with a reason why,
    /// never Technology/Department/Role rows and never a fabricated record.</summary>
    public async Task<ProcessPolicyCandidateResult> DraftProcessPolicyCandidatesAsync(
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
            .AsAIAgent(instructions: CandidateInstructions, name: "ProcessPolicyCandidateAgent");

        var prompt = BuildCandidatePrompt(context);

        var response = await agent.RunAsync<ProcessPolicyCandidateProposal>(prompt, cancellationToken: cancellationToken);

        var usage = response.Usage;
        var tokenUsage = new AgentTokenUsage
        {
            AgentName = "ProcessPolicyCandidateAgent",
            ModelName = _deploymentName,
            InputTokens = (int)(usage?.InputTokenCount ?? 0),
            OutputTokens = (int)(usage?.OutputTokenCount ?? 0),
            CachedInputTokens = (int)(usage?.CachedInputTokenCount ?? 0),
        };

        return new ProcessPolicyCandidateResult { Proposal = response.Result, TokenUsage = tokenUsage };
    }

    private static string BuildCandidatePrompt(ProcessRoleImpactContext ctx)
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
            "=== EXISTING INVENTORY (the ONLY records you may recommend — copy ReferenceId/Title/TypeCode EXACTLY) ===",
        };

        if (ctx.ProcessInventory.Count > 0)
        {
            foreach (var item in ctx.ProcessInventory)
            {
                lines.Add($"- [{item.Id}] ({item.Kind ?? "BusinessProcess"}) {item.Title}");
            }
        }
        else
        {
            lines.Add("(none registered yet — in this case you MUST return an empty Candidates list.)");
        }

        lines.Add(string.Empty);
        lines.Add("REMINDER: Only recommend records from the list above, with an exact ReferenceId/Title/TypeCode match. If nothing above is plausibly affected, return an empty Candidates list — never fabricate a record.");
        lines.Add(string.Empty);
        lines.Add("Draft the complete ProcessPolicyCandidateProposal now.");

        return string.Join("\n", lines);
    }

    /// <summary>Sibling of <see cref="DraftProcessPolicyCandidatesAsync"/> used by wizard
    /// Step 3's "Applications" sub-tab — recommends ONLY existing, already-governed
    /// Technology Applications that are candidates to be affected, with a reason why,
    /// never Process/Policy/Department/Role rows and never a fabricated record.</summary>
    public async Task<TechnologyCandidateResult> DraftTechnologyCandidatesAsync(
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
            .AsAIAgent(instructions: TechnologyCandidateInstructions, name: "TechnologyCandidateAgent");

        var prompt = BuildTechnologyCandidatePrompt(context);

        var response = await agent.RunAsync<TechnologyCandidateProposal>(prompt, cancellationToken: cancellationToken);

        var usage = response.Usage;
        var tokenUsage = new AgentTokenUsage
        {
            AgentName = "TechnologyCandidateAgent",
            ModelName = _deploymentName,
            InputTokens = (int)(usage?.InputTokenCount ?? 0),
            OutputTokens = (int)(usage?.OutputTokenCount ?? 0),
            CachedInputTokens = (int)(usage?.CachedInputTokenCount ?? 0),
        };

        return new TechnologyCandidateResult { Proposal = response.Result, TokenUsage = tokenUsage };
    }

    private static string BuildTechnologyCandidatePrompt(ProcessRoleImpactContext ctx)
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
        };

        AppendSelectedSection(lines, "SELECTED PROCESSES/POLICIES IN SCOPE (reasoning anchor)", ctx.SelectedProcesses);

        lines.Add("=== EXISTING INVENTORY (the ONLY records you may recommend — copy ReferenceId/Title EXACTLY) ===");

        if (ctx.TechnologyInventory.Count > 0)
        {
            foreach (var item in ctx.TechnologyInventory)
            {
                var modulesNote = item.Modules is { Count: > 0 }
                    ? $" — Modules: {string.Join(", ", item.Modules)}"
                    : " — Modules: (none registered)";
                lines.Add($"- [{item.Id}] {item.Title}{modulesNote}");
            }
        }
        else
        {
            lines.Add("(none registered yet — in this case you MUST return an empty Candidates list.)");
        }

        lines.Add(string.Empty);
        lines.Add("REMINDER: Only recommend applications from the list above, with an exact ReferenceId/Title match, and (when modules are listed) an exact ModuleName match from that application's Modules. If nothing above is plausibly affected, return an empty Candidates list — never fabricate a record.");
        lines.Add(string.Empty);
        lines.Add("Draft the complete TechnologyCandidateProposal now.");

        return string.Join("\n", lines);
    }

    /// <summary>Sibling of <see cref="DraftTechnologyCandidatesAsync"/> used by wizard
    /// Step 3's "Departments" sub-tab — recommends ONLY existing, already-registered
    /// Departments that are candidates to be affected, grounded in the Processes/
    /// Applications already accepted into scope (the cascade root), with a reason
    /// why, never Process/Policy/Technology/Role rows and never a fabricated record.</summary>
    public async Task<DepartmentCandidateResult> DraftDepartmentCandidatesAsync(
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
            .AsAIAgent(instructions: DepartmentCandidateInstructions, name: "DepartmentCandidateAgent");

        var prompt = BuildDepartmentCandidatePrompt(context);

        var response = await agent.RunAsync<DepartmentCandidateProposal>(prompt, cancellationToken: cancellationToken);

        var usage = response.Usage;
        var tokenUsage = new AgentTokenUsage
        {
            AgentName = "DepartmentCandidateAgent",
            ModelName = _deploymentName,
            InputTokens = (int)(usage?.InputTokenCount ?? 0),
            OutputTokens = (int)(usage?.OutputTokenCount ?? 0),
            CachedInputTokens = (int)(usage?.CachedInputTokenCount ?? 0),
        };

        var proposal = response.Result;
        proposal.Candidates = proposal.Candidates
            .Where(candidate =>
                string.Equals(candidate.DepartmentRelationshipTypeCode, "Impacted", StringComparison.OrdinalIgnoreCase))
            .GroupBy(candidate => candidate.ReferenceId)
            .Select(group => group.First())
            .ToList();
        return new DepartmentCandidateResult { Proposal = proposal, TokenUsage = tokenUsage };
    }

    private static string BuildDepartmentCandidatePrompt(ProcessRoleImpactContext ctx)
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
        };

        AppendSelectedSection(lines, "SELECTED PROCESSES/POLICIES IN SCOPE (reasoning anchor)", ctx.SelectedProcesses);
        AppendSelectedSection(lines, "SELECTED APPLICATIONS IN SCOPE (reasoning anchor)", ctx.SelectedApplications);

        lines.Add("=== EXISTING INVENTORY (the ONLY records you may recommend — copy ReferenceId/Title EXACTLY) ===");

        if (ctx.DepartmentInventory.Count > 0)
        {
            foreach (var item in ctx.DepartmentInventory)
            {
                lines.Add($"- [{item.Id}] {item.Title}");
            }
        }
        else
        {
            lines.Add("(none registered yet — in this case you MUST return an empty Candidates list.)");
        }

        lines.Add(string.Empty);
        lines.Add("REMINDER: Only recommend departments from the list above, with an exact ReferenceId/Title match. If nothing above is plausibly affected, return an empty Candidates list — never fabricate a record.");
        lines.Add(string.Empty);
        lines.Add("Draft the complete DepartmentCandidateProposal now.");

        return string.Join("\n", lines);
    }

    /// <summary>Sibling of <see cref="DraftDepartmentCandidatesAsync"/> used by wizard
    /// Step 3's "Roles affected" sub-tab — recommends ONLY existing, already-registered
    /// Job Roles that are candidates to be affected, grounded in the Processes/
    /// Applications/Departments already accepted into scope (the cascade root), with a
    /// reason why, never Process/Policy/Technology/Department rows and never a
    /// fabricated record.</summary>
    public async Task<RoleCandidateResult> DraftRoleCandidatesAsync(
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
            .AsAIAgent(instructions: RoleCandidateInstructions, name: "RoleCandidateAgent");

        var prompt = BuildRoleCandidatePrompt(context);

        var response = await agent.RunAsync<RoleCandidateProposal>(prompt, cancellationToken: cancellationToken);

        var usage = response.Usage;
        var tokenUsage = new AgentTokenUsage
        {
            AgentName = "RoleCandidateAgent",
            ModelName = _deploymentName,
            InputTokens = (int)(usage?.InputTokenCount ?? 0),
            OutputTokens = (int)(usage?.OutputTokenCount ?? 0),
            CachedInputTokens = (int)(usage?.CachedInputTokenCount ?? 0),
        };

        var proposal = response.Result;
        proposal.Candidates = proposal.Candidates
            .Where(candidate =>
                string.Equals(candidate.RoleRelationshipTypeCode, "Impacted", StringComparison.OrdinalIgnoreCase))
            .GroupBy(candidate => candidate.ReferenceId)
            .Select(group => group.First())
            .ToList();
        return new RoleCandidateResult { Proposal = proposal, TokenUsage = tokenUsage };
    }

    private static string BuildRoleCandidatePrompt(ProcessRoleImpactContext ctx)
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
        };

        AppendSelectedSection(lines, "SELECTED PROCESSES/POLICIES IN SCOPE (reasoning anchor)", ctx.SelectedProcesses);
        AppendSelectedSection(lines, "SELECTED APPLICATIONS IN SCOPE (reasoning anchor)", ctx.SelectedApplications);
        AppendSelectedSection(lines, "SELECTED DEPARTMENTS IN SCOPE (reasoning anchor)", ctx.SelectedDepartments);

        lines.Add("=== EXISTING INVENTORY (the ONLY records you may recommend — copy ReferenceId/Title EXACTLY) ===");

        if (ctx.RoleInventory.Count > 0)
        {
            foreach (var item in ctx.RoleInventory)
            {
                lines.Add($"- [{item.Id}] {item.Title}");
            }
        }
        else
        {
            lines.Add("(none registered yet — in this case you MUST return an empty Candidates list.)");
        }

        lines.Add(string.Empty);
        lines.Add("REMINDER: Only recommend roles from the list above, with an exact ReferenceId/Title match. If nothing above is plausibly affected, return an empty Candidates list — never fabricate a record.");
        lines.Add(string.Empty);
        lines.Add("Draft the complete RoleCandidateProposal now.");

        return string.Join("\n", lines);
    }

    /// <summary>Appends a "SELECTED ... IN SCOPE" section (cascade context from an
    /// earlier sub-tab) to a candidate prompt, or a "(none yet)" line when empty —
    /// never omitted, so the agent knows whether it has a reasoning anchor.</summary>
    private static void AppendSelectedSection(List<string> lines, string header, IReadOnlyList<string> items)
    {
        lines.Add($"=== {header} ===");
        if (items.Count > 0)
        {
            foreach (var item in items)
            {
                lines.Add($"- {item}");
            }
        }
        else
        {
            lines.Add("(none yet)");
        }

        lines.Add(string.Empty);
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
        };

        lines.Add(string.Empty);
        lines.Add("=== EXISTING INVENTORY (real, already-governed records — match ScopeStatement to these EXACTLY when relevant) ===");
        if (ctx.ProcessInventory.Count > 0)
        {
            lines.Add("Business Processes / Policies:");
            foreach (var item in ctx.ProcessInventory)
            {
                lines.Add($"- [{item.Id}] ({item.Kind ?? "BusinessProcess"}) {item.Title}");
            }
        }
        else
        {
            lines.Add("Business Processes / Policies: (none registered yet)");
        }

        if (ctx.TechnologyInventory.Count > 0)
        {
            lines.Add("Technology Applications:");
            foreach (var item in ctx.TechnologyInventory)
            {
                lines.Add($"- [{item.Id}] {item.Title}");
            }
        }
        else
        {
            lines.Add("Technology Applications: (none registered yet)");
        }

        if (ctx.RoleInventory.Count > 0)
        {
            lines.Add("Job Roles:");
            foreach (var item in ctx.RoleInventory)
            {
                lines.Add($"- [{item.Id}] {item.Title}");
            }
        }
        else
        {
            lines.Add("Job Roles: (none registered yet)");
        }

        lines.Add(string.Empty);
        lines.Add("REMINDER: Every PROCESS, POLICY, TECHNOLOGY, and ROLE row (scope or impact) MUST name one of the exact inventory records listed above (set MatchedReferenceId/MatchedTitle on scope rows). If no listed record fits, do NOT invent one \u2014 omit that row and rely on ORGANIZATION/DEPARTMENT/LOCATION/POPULATION rows instead.");
        lines.Add(string.Empty);
        lines.Add("Draft the complete ProcessRoleImpactProposal now.");

        return string.Join("\n", lines);
    }
}
