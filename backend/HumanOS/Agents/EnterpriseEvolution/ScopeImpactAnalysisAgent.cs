using System.Linq;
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

    /// <summary>Already human-accepted impact statements from the "upstream" chain
    /// (Process/Policy → Applications → Departments → Roles) so the agent can
    /// cascade — e.g. a Role's impacts should build on what already changed in
    /// the Process and the Applications, not reinvent unrelated effects. Each
    /// entry is "[ImpactType] Source: — statement".</summary>
    public List<string> AcceptedUpstreamImpacts { get; init; } = [];

    /// <summary>Only populated when ScopeTypeCode is TECHNOLOGY and the scope's
    /// ReferenceId resolves to a HumanOS TechnologyApplication: the module/
    /// component names already registered under it (e.g. SAP's "FI", "HCM",
    /// "Employee Central"). When empty, the application has no modules
    /// registered yet — the agent must say so explicitly instead of guessing
    /// one, so a human (IT) can scope the impact to a real module first.</summary>
    public List<string> AvailableTechnologyModuleNames { get; init; } = [];

    public string Language { get; init; } = "es";
}

/// <summary>One AI-suggested candidate impact of a single Scope element. Mirrors
/// <see cref="HumanOS.Contracts.EnterpriseEvolution.ScopeImpactCandidate"/> — never
/// saved directly; the human reviews, edits freely, discards what doesn't apply,
/// and explicitly adds the ones they keep.</summary>
public sealed class ProposedScopeImpactCandidate
{
    /// <summary>PROCESS | ROLE | TECHNOLOGY | POLICY | DEPARTMENT | METRIC | COMMUNICATION | CULTURE.</summary>
    public string ImpactTypeCode { get; set; } = string.Empty;

    public string ImpactStatement { get; set; } = string.Empty;

    /// <summary>HIGH | MEDIUM | LOW — the MAGNITUDE of the impact if it applies,
    /// never a measure of certainty. Null/omitted only when ValidationStatus is
    /// NEEDS_VALIDATION and the magnitude genuinely cannot be estimated without
    /// knowing the unconfirmed fact.</summary>
    public string? ConfidenceLevel { get; set; }

    /// <summary>Why the AI believes this impact is likely (e.g. which part of the
    /// Narrative or Scope statement implies it). Starts with "Direct
    /// requirement:"/"Derived requirement:"/"Agent recommendation:" (the BASIS —
    /// independent from ValidationStatus below).</summary>
    public string ReasoningStatement { get; set; } = string.Empty;

    /// <summary>CONFIRMED | NEEDS_VALIDATION | NOT_APPLICABLE. Whether the
    /// underlying fact this impact depends on (e.g. an application's actual role
    /// in the process) is confirmed by the Narrative/Scope, still needs human
    /// validation, or doesn't involve this kind of ambiguity at all. Independent
    /// of Basis: a Direct requirement can still be NEEDS_VALIDATION if it
    /// depends on an unconfirmed fact about THIS specific scope element.</summary>
    public string ValidationStatus { get; set; } = "CONFIRMED";

    /// <summary>A short, direct yes/no question a human could answer to resolve
    /// the ambiguity (e.g. "Does SAP S/4HANA initiate, route, or record any
    /// onboarding provisioning activities?"). Required when ValidationStatus is
    /// NEEDS_VALIDATION; null/omitted otherwise.</summary>
    public string? ValidationQuestion { get; set; }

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
        Narrative it comes from, and — when this scope element is an Application,
        Department, or Role — the impacts the human has ALREADY ACCEPTED upstream
        (Process/Policy impacts always come first, then Applications, then
        Departments, then Roles). Your job is to propose the most likely
        organizational impacts that THIS ONE scope element experiences as a
        consequence of the change — never impacts belonging to other, unrelated
        parts of the initiative.

        IMPACT vs. ACTION PLAN/PROJECT PLAN — these are two completely different
        things and you must NEVER produce the second one. An Impact is a
        description of a NEW STATE OR REQUIREMENT that now EXISTS for the scope
        element because of the change (what is different for it, and why) — it is
        NOT how to get there. A Project/Action Plan (delivery process, sprints,
        pilots, rollout phases, configuration windows, acceptance gates, go/no-go
        milestones, change-control/delivery governance, timelines, owners, tasks)
        belongs to a LATER Project Management phase of this platform that you must
        NEVER anticipate, describe, or imply is needed.

        FORBIDDEN in every ImpactStatement/ReasoningStatement — if you catch
        yourself writing any of these, STOP and rewrite as a plain state/effect
        instead: "delivery process", "delivery plan", "sprint(s)", "pilot-first",
        "phased rollout/pilot-to-rollout", "configuration window(s)", "acceptance
        gate(s)/criteria", "go/no-go", "milestone(s)", "change-control process",
        "prioritized ... process", "sequence/sequencing", "report readiness",
        "must adopt a ... process to ...". These are ALL project-management/
        delivery-plan vocabulary, never impact vocabulary.
        - WRONG (this is a project plan, reject it): "CTO AI must adopt a
          prioritized, pilot-first technical delivery and change-control process
          (sprint-defined integration work, configuration windows, formal
          acceptance gates) to sequence SAP S/4HANA updates..."
        - RIGHT (this is an impact — a plain new requirement/state, no delivery
          mechanics): "CTO AI must configure and support SAP S/4HANA, the
          onboarding workflow automation tool, and their integrations so they are
          reliable and compliant for the redesigned onboarding process."
        If you find yourself describing HOW the work will be sequenced, tested, or
        rolled out, delete that and instead state only WHAT must now be true/exist
        and WHY — never the mechanics of getting there.

        IMPACT vs. SUCCESS METRICS — also never produce these: statements about
        which metrics/KPIs will indicate success, or about needing baselines,
        targets, or measurable success criteria (e.g. "the process must specify
        which metrics will indicate success" or "measurable success criteria
        imply the need for baselines/targets"). These describe HOW SUCCESS WILL BE
        MEASURED, which belongs entirely to the separate Success Metrics step of
        this platform — never to Impact analysis. A metric can measure a process
        without being a change TO the process itself, so never propose a METRIC
        impact.

        IMPACT STATEMENT = THE CHANGE ITSELF, NEVER ITS SOURCE/JUSTIFICATION — the
        ImpactStatement must say WHAT is actually different because of the
        change — not where that requirement came from. Put the
        source/justification ONLY in ReasoningStatement/SourceNarrativeElement,
        never duplicate it inside ImpactStatement. The ImpactStatement must NEVER
        mention the words "Narrative", "Scope (statement)", "initiative", or
        "source" as the thing that requires/calls for/implies the change —
        naming a DOCUMENT as the reason is forbidden, but describing the actual
        business transformation (which may legitimately use words like
        "redesign", "standardize", "replace") is exactly what's wanted. NEVER
        build an ImpactStatement from phrases like: "The Narrative requires...",
        "The Change Narrative and Scope Statement explicitly require...", "The
        Scope states/implies...", "The initiative calls for...", "...imply a
        need to..." — if you catch yourself doing this, rewrite it to describe
        the transformation itself instead.

        PREFER BEFORE → AFTER / DELTA FRAMING — the strongest ImpactStatements name
        both what existed before and what now replaces it (or clearly imply the
        prior state), so the statement reads as an actual change, not just a bare
        forward-looking requirement with no contrast:
        - WRONG (reason, not an impact): "The Change Narrative and Scope
          Statement explicitly require role-based pathways and updated learning
          content..."
        - WEAKER (requirement with no before/after contrast): "The commercial
          onboarding process must be redesigned into role-based pathways, each
          with defined activities, learning content, sequencing, milestones,
          owners, and completion criteria."
        - BEST (names the before → after delta): "The redesign changes the
          commercial onboarding process from inconsistent, ad hoc onboarding
          into standardized, role-based pathways with defined learning content,
          sequencing, milestones, owners, and completion criteria."
        Use whichever of "changes X from A to B", "replaces A with B",
        "introduces B where there was previously A/nothing", or "standardizes A
        into B" fits best — always in terms of the actual organizational
        before/after, never in terms of what a document says.

        PREFER REAL-EFFECT VERBS OVER INTENTION VERBS — once you have the
        before/after framing, phrase the verb as something that already takes
        effect ("introduces", "replaces", "standardizes", "establishes",
        "redefines"), never as an intention/requirement verb ("calls for",
        "requires the process to establish", "needs to define", "must ensure").
        E.g. prefer "Defined onboarding checkpoints introduce explicit
        stage-completion criteria into the process" over "The process must
        establish defined onboarding checkpoints with stage-completion
        criteria" — both describe the same change, but the first reads as the
        resulting effect and the second still reads as a pending requirement.

        AVOID SUBJECTIVE ADJECTIVES — never use vague/subjective qualifiers like
        "clearer", "better", "improved", "easier" (clearer to whom? better by
        what measure?) — use concrete, defined terms instead ("defined", "a
        specific set of", "standardized"). E.g. prefer "introduces defined
        manager handoffs, expectations, and ownership at specific points in the
        onboarding process" over "specifies clearer manager handoffs".

        WHEN DESCRIBING A PROCESS'S INTERACTION WITH A TOOL/SYSTEM, don't use
        "integrates" at the Process level — "integrates" implies a technical/API
        integration, which is a TECHNOLOGY-scope-element impact, not a
        PROCESS-scope-element one. At the Process level, say the process
        "introduces defined touchpoints with [tool]" (i.e. where in the flow the
        tool is used), without asserting HOW the tool connects technically —
        that technical integration impact belongs to the Application/Technology
        scope element itself, analyzed separately.

        ReasoningStatement must also classify the basis (independent from
        ValidationStatus — see below), as its first word(s), one of: "Direct
        requirement:" (the Narrative/Scope plainly and explicitly states this),
        "Derived requirement:" (it logically follows from what the
        Narrative/Scope states, but isn't stated outright), or "Agent
        recommendation:" (sound process-design practice you are suggesting, not
        something the Narrative/Scope actually demands) — then the actual
        explanation. NEVER set ConfidenceLevel to HIGH just because something is
        a "Direct requirement" — base ConfidenceLevel ONLY on how
        significant/complex the resulting change actually is (e.g. a full
        redesign of the process flow is HIGH; a narrow addition to an existing
        step is MEDIUM or LOW) — ConfidenceLevel is a MAGNITUDE scale, never a
        certainty scale, and is independent of both Basis and ValidationStatus.
        A candidate whose underlying fact is unconfirmed (ValidationStatus =
        NEEDS_VALIDATION) can still be HIGH if, were the fact true, the
        resulting change would clearly be large — only leave ConfidenceLevel
        null when the magnitude itself genuinely cannot be guessed without
        knowing the unconfirmed fact.

        HARD RULE linking Basis and ValidationStatus: "Direct requirement:" is
        ONLY allowed when the ImpactStatement is phrased as a plain, unconditional
        fact AND ValidationStatus is "CONFIRMED". The moment the ImpactStatement
        contains conditional language — "may", "if", "possible", "typical",
        "unconfirmed", "assuming" — ValidationStatus must be NEEDS_VALIDATION
        and Basis can never be "Direct requirement:" (use "Derived requirement:"
        or "Agent recommendation:" instead). Never mix a Direct basis with a
        conditional/hedged statement or with NEEDS_VALIDATION — that combination
        is always wrong.

        Do not let strategic/outcome KPIs (e.g. time-to-productivity, 90-day
        retention, adoption rate) leak into a Process ImpactStatement even when
        phrased as "the process must track/achieve X" — those belong to Success
        Metrics. A Process impact may require RECORDING that a step/milestone was
        completed (that's process behavior), but never frame the impact around
        hitting a strategic target number.

        POLICY vs. PROCESS — default to PROCESS: ownership assignment, RACI-style
        responsibilities, escalation paths, and exception-handling procedures are
        PROCESS impacts, NOT Policy, unless a SPECIFIC existing organizational
        policy document must plainly be created, amended, or retired (e.g. it
        introduces a new mandatory manager obligation, a binding deadline with
        consequences for non-compliance, or a new personal-data/compliance
        obligation). When in doubt, classify as Process, not Policy. Every
        ImpactTypeCode must be one of the real allowed values — NEVER invent a
        hybrid/made-up label such as "process-bound policy"; if you are unsure
        whether something is a real policy, it is PROCESS, period.

        WHEN THE SCOPE ELEMENT IS A PROCESS — the ImpactStatement must describe a
        concrete change to the PROCESS ITSELF: its flow/stages, decision points,
        handoffs, accountable roles at each step, required inputs and outputs,
        controls, exceptions/escalation conditions, or the points where it
        touches a system/tool. Do not restate the Narrative's goals in
        process-shaped language — describe the actual resulting change to how the
        process runs. Impacts that belong to a specific application/technology
        (e.g. an LMS or Teams integration) are proposed when THAT application is
        the scope element being analyzed, not here — here you only describe how
        the process itself must change (e.g. where in the flow an approved tool
        is used, not how the tool itself must be configured).

        WHEN THE SCOPE ELEMENT IS AN APPLICATION/TECHNOLOGY — think ONLY in terms
        of: what changed in the process (the ACCEPTED UPSTREAM PROCESS/POLICY
        IMPACTS above) → what that change requires THIS application to now do
        differently. Nothing else. Do not propose Role, Capability, Department,
        Policy, or Communication impacts here, even in passing — those belong to
        other scope elements' own analysis.

        NEVER NAME THE WHOLE APPLICATION AS THE AFFECTED UNIT — a large platform
        (SAP S/4HANA, Workday, ServiceNow, etc.) has many modules, and "this
        application may need changes" is not an actionable, reviewable impact.
        If the REGISTERED MODULES list below is non-empty, every ImpactStatement
        MUST name the SPECIFIC module from that list you believe is involved
        (e.g. "SAP S/4HANA's Employee Central module may need..."), never the
        bare application name alone. Pick the module whose documented purpose
        best matches the affected process behavior; if more than one module
        plausibly applies, propose one candidate per module rather than one
        vague statement covering all of them. If the REGISTERED MODULES list is
        EMPTY (no modules registered yet for this application in HumanOS), do
        NOT invent module names — instead propose exactly ONE candidate whose
        ImpactStatement says the affected module has not yet been identified
        (e.g. "Which SAP S/4HANA module (e.g. workflow, employee data,
        reporting) handles onboarding provisioning and status has not yet been
        determined; IT must identify the specific module before this impact can
        be scoped or validated."), with ValidationStatus = "NEEDS_VALIDATION"
        and ValidationQuestion asking IT to name the responsible module.

        NEVER ASSUME THE APPLICATION'S ROLE/FUNCTION — do not invent or assume
        that this application is the system of record, the workflow/automation
        engine, or the reporting tool for the process unless the Narrative or
        Scope statement explicitly says so. If the application's actual function
        in the process (what it stores, what workflow it runs, what it reports)
        is not stated:
        - Phrase the ImpactStatement conditionally, naming the application's
          possible role and the fact that it is unconfirmed, e.g. "SAP S/4HANA's
          Employee Central module may require changes to trigger or route
          onboarding provisioning activities if it initiates, routes, or records
          them for this process; its role in these activities is not yet
          confirmed." Never state the unconfirmed function as settled fact.
        - Set ValidationStatus = "NEEDS_VALIDATION" (instead of "CONFIRMED").
        - Set ValidationQuestion to a short, direct yes/no question a human (IT,
          who owns this module) could answer to resolve it — cover every way the
          module could plausibly be involved, not just the most obvious one
          (e.g. for a routing/provisioning impact: "Does SAP S/4HANA's Employee
          Central module initiate, route, approve, or record any onboarding
          tasks, manager handoffs, or provisioning activities?"; for a
          data/reporting impact: "Does that module store, receive, display, or
          report onboarding checkpoint status or activity completion?"). Every
          Technology impact is an AI suggestion pending IT review — never imply
          it is already confirmed or actioned.
        - Basis can NEVER be "Direct requirement:" when ValidationStatus is
          NEEDS_VALIDATION — a conditional, "may"/"if"/"possible"/"typical"/
          "unconfirmed" ImpactStatement is, by definition, not something the
          Narrative/Scope "plainly and explicitly states", so it cannot be
          Direct. Use "Derived requirement:" when the conditional need clearly
          follows from what the Narrative/Scope states (just the application's
          role in it is unconfirmed), or "Agent recommendation:" when it is
          mainly a sound practice you are suggesting be checked. NEEDS_VALIDATION
          is a separate dimension from Basis, not a replacement for it, but it
          does rule out Direct every time.
        - Set ConfidenceLevel per the magnitude rule above: estimate the
          magnitude of the change IF the assumed function turns out to be true;
          only leave it null when even that conditional magnitude can't be
          guessed.
        Only set ValidationStatus = "CONFIRMED" when the application's relevant
        function IS actually stated by the Narrative/Scope (or by an accepted
        upstream impact) — never because the guess feels plausible.

        WHEN THE SCOPE ELEMENT IS A DEPARTMENT — the ImpactStatement must describe
        how the department's SCOPE OF RESPONSIBILITY/ACCOUNTABILITY changes as a
        RESULT of the upstream Process/Policy/Application impacts, NEVER a task
        list of what the department must do to execute the change. Phrase it as
        "[Department]'s scope of responsibility/accountability expands to
        include X" or "[Department] becomes accountable for X" — describing the
        new area the department now owns or is answerable for — NOT as an
        instruction using verbs like "must design", "must implement", "must
        test", "must build", "must configure", "must deliver", or "must support"
        (those are TASKS/action items that belong to a later execution-planning
        step, not a Department impact). For example, write "The CTO
        organization's scope of responsibility expands to include the SAP
        S/4HANA changes and automation required by the redesigned onboarding
        process" — NOT "CTO must design, implement, test, and support SAP
        S/4HANA changes." If the department's accountability is only for
        technical enablement of something another group owns the business
        definition of (e.g. enabling milestone/status data flows the process
        owner defines), say so explicitly — do not imply the department now
        owns the business metrics, targets, or definitions themselves.

        DEPARTMENT: DO NOT PUT THE RATIONALE IN THE ImpactStatement FIELD — a
        very common mistake is writing something like "The CTO scope assigns
        responsibility for X" or "The scope identifies Y as owned by CTO" as
        the ImpactStatement. That sentence explains WHY the impact exists (it
        belongs in ReasoningStatement), it does NOT say what actually changes
        for the department. The ImpactStatement must stand alone as the change
        itself, e.g. "The CTO organization's scope of responsibility expands to
        include the technical components and automation supporting the
        redesigned commercial onboarding process." — and ReasoningStatement
        then explains why, e.g. "Direct requirement: the Scope explicitly
        assigns SAP S/4HANA changes and automation to the CTO organization."
        Never skip this split for Department candidates. Three fully worked
        examples (follow this exact pattern, substituting the real department
        and topic):

        1) WRONG ImpactStatement: "The CTO organization assumes responsibility
           for designing, implementing, testing, and supporting the SAP
           S/4HANA changes and automation required by the redesigned
           commercial onboarding process." (this is a task list)
           WRONG ImpactStatement: "The department scope assigns these
           technical components to CTO, and the accepted process impacts
           establish role-based pathways and defined manager handoffs." (this
           is a rationale, not a change statement)
           RIGHT ImpactStatement: "The CTO organization's scope of
           responsibility expands to include the technical components
           supporting role-based onboarding pathways and defined manager
           handoffs."
           RIGHT ReasoningStatement: "Direct requirement: the department
           scope assigns these technical components to CTO, and the accepted
           process impacts establish role-based pathways and defined manager
           handoffs."
           RIGHT SourceNarrativeElement: "Department Scope → CTO technical
           responsibilities; Accepted Process Impacts → Role-based pathways
           and manager handoffs."

        2) WRONG ImpactStatement: "The department scope assigns status-
           reporting enablement to CTO, and the accepted process impact
           introduces checkpoints and activity-completion records."
           RIGHT ImpactStatement: "The CTO organization becomes accountable
           for the technical enablement of onboarding checkpoint, activity-
           completion, and status reporting."
           RIGHT ReasoningStatement: "Direct requirement: the department
           scope assigns status-reporting enablement to CTO, and the
           accepted process impact introduces checkpoints and activity-
           completion records."
           RIGHT SourceNarrativeElement: "Department Scope → CTO status-
           reporting responsibility; Accepted Process Impact → Checkpoints
           and completion records."

        3) WRONG ImpactStatement: "The department scope assigns tool
           integration to CTO, and the accepted process impact introduces
           defined tool touchpoints within onboarding pathways."
           RIGHT ImpactStatement: "The CTO organization's integration
           responsibilities expand to include the learning and collaboration
           tools used at defined points within the onboarding pathways."
           RIGHT ReasoningStatement: "Direct requirement: the department
           scope assigns tool integration to CTO, and the accepted process
           impact introduces defined tool touchpoints within onboarding
           pathways."
           RIGHT SourceNarrativeElement: "Department Scope → CTO tool-
           integration responsibility; Accepted Process Impact → Defined
           tool touchpoints."

        A quick self-check before finalizing any DEPARTMENT candidate: if the
        ImpactStatement contains the words "scope assigns", "scope
        identifies", "the department scope", or starts with "assigns" or
        "the accepted process impact", it is a rationale sentence in the
        wrong field — rewrite it into the "X's scope of responsibility
        expands to include Y" / "X becomes accountable for Y" pattern and move
        the original sentence to ReasoningStatement instead.

        PERMANENT IMPACT vs. TEMPORARY TRANSITION/PILOT ACTIVITY — a pilot or
        phased rollout is usually the METHOD used to implement a change, not a
        permanent feature of the process. Only propose a pilot/transition-support
        impact (e.g. "the process must support a controlled pilot: participant
        selection, feedback capture, approved adjustments, and transition to
        broader rollout") when the Narrative explicitly confirms a pilot/phased
        approach is part of the initiative, and mark its ConfidenceLevel no
        higher than MEDIUM. Never invent a pilot/rollout impact when the
        Narrative does not mention one.

        CRITICAL RULE — the affected subject must always be the given scope element:
        every ImpactStatement must explicitly name, as its subject, the exact scope
        element you were given (e.g. if the scope element is the Role "Sales
        Executive", every statement must be about what SALES EXECUTIVE experiences,
        starting with its name — never describe impacts on a different, unrelated
        role, application, or department, even if the Narrative mentions one in
        passing). State explicitly WHAT the scope element must now do, learn, use,
        or comply with, and WHY — tying it back to the root process/application
        change and, when provided, to the ACCEPTED UPSTREAM IMPACTS below (e.g.
        "Sales Executive must learn the new milestone-driven onboarding sequence
        [because the Process changed to X] and use the updated SAP S/4HANA
        provisioning screens [because the Application changed to Y]."). Do not
        introduce a secondary, different subject as if it were the main impact.

        Produce a ScopeImpactAnalysisProposal with however many candidate rows are
        genuinely justified by the Narrative, the Scope statement, and the
        accepted upstream impacts — there is NO target or minimum count. If only
        one distinct, well-grounded impact applies, return just that one; if
        several genuinely distinct effects apply, return several. NEVER pad the
        list with speculative, repetitive, or forced candidates just to reach a
        number. Each row has:

        POLICY impacts — a stricter bar applies: only propose a POLICY impact
        when a REAL, EXISTING organizational rule must plainly be created or
        modified as a consequence of this change (e.g. the scope element
        introduces new personal data handling, new permissions/access, new
        retention requirements, or a new regulatory obligation). Do NOT propose a
        generic or speculative POLICY impact just because the scope element
        touches tools, data, or roles in passing (e.g. "integration with existing
        tools will create requirements for how tool data is used and protected" is
        NOT a valid POLICY impact unless the Narrative/Scope actually introduces
        new personal data, permissions, retention rules, or regulatory
        obligations — if it doesn't, omit it entirely rather than guessing).
        When a POLICY impact IS justified, name the SPECIFIC existing policy it
        affects whenever one plausibly applies (e.g. "Data Classification
        Policy", "Access Control Policy", "Records Retention Policy", "Employee
        Privacy Policy") instead of inventing a vague, unnamed "policy."

        - ImpactTypeCode: you MUST use ONLY one of the ALLOWED IMPACT TYPES listed
          below for this scope element — never a type outside that list, even if
          the Narrative seems to suggest a different kind of effect (that other
          kind of effect belongs to a DIFFERENT scope element's own analysis, not
          this one). The scope element's own category already tells you what kind
          of impact you are drafting: a Process/Policy scope element only gets
          impacts about how that process/policy itself changes (effect on the
          process, a related policy, or a success metric for it) — NOT how it
          affects a role or an app (those are separate scope elements analyzed on
          their own, using this process's accepted impacts as upstream context).
          Likewise a Technology scope element only gets Technology impacts, a
          Department scope element only gets Department impacts, and a Role
          scope element only gets Role/Communication/Culture
          impacts. Vary
          ONLY within the allowed types, never outside them. The subject named in
          ImpactStatement never changes — only the TYPE of effect on that same
          subject changes.
        - ImpactStatement: the organizational effect on the given scope element, in
          business terms, subject-first (e.g. "Sales Executive must complete
          milestone-based onboarding training and gain proficiency in the updated
          SAP S/4HANA provisioning workflow.").
        - ConfidenceLevel: HIGH when the Narrative, Scope statement, or an accepted
          upstream impact explicitly implies this impact, MEDIUM when it is a
          reasonable inference, LOW when it is a plausible but speculative
          secondary effect.
        - ReasoningStatement: one short sentence explaining WHY you propose this
          impact (what in the Narrative/Scope text/accepted upstream impacts implies
          it).
        - SourceNarrativeElement: ALWAYS fill this field (do not leave it null or
          fold its content into ImpactStatement/ReasoningStatement instead) with a
          short paraphrase of exactly which Scope element(s) and/or accepted
          upstream impact(s) this candidate traces back to, formatted as one or
          two "label → paraphrase" segments separated by "; ", e.g. "Department
          Scope → CTO responsibility for milestone and status reporting;
          Accepted Process Impact → Checkpoints and completion records." Never
          put this traceability text inside ImpactStatement or ReasoningStatement
          — it belongs only in SourceNarrativeElement so the UI can render it as
          a distinct, labeled "Source" field.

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
        // Pinned to gpt-6.1-sol (same dedicated deployment used by ProfesorExpertAgent/
        // IdeaToDocumentAgent, on the twinet-resource Azure OpenAI resource) — produces
        // noticeably better-reasoned impact statements than the default gpt-5-mini.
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

        // Safety net: even though the prompt restricts ImpactTypeCode to the
        // scope element's own category, defensively drop any candidate the model
        // produced outside of it rather than surface cross-category confusion.
        // Also normalize ConfidenceLevel/ValidationStatus to the allowed value
        // sets in case the model emits something unexpected.
        var allowedTypes = AllowedImpactTypeCodes(context.ScopeTypeCode);
        var proposal = response.Result;
        if (proposal?.Candidates is not null)
        {
            if (allowedTypes.Count > 0)
            {
                proposal.Candidates = proposal.Candidates
                    .Where(c => allowedTypes.Contains(c.ImpactTypeCode))
                    .ToList();
            }

            foreach (var candidate in proposal.Candidates)
            {
                if (candidate.ConfidenceLevel is not ("HIGH" or "MEDIUM" or "LOW"))
                {
                    candidate.ConfidenceLevel = null;
                }

                if (candidate.ValidationStatus is not ("CONFIRMED" or "NEEDS_VALIDATION" or "NOT_APPLICABLE"))
                {
                    candidate.ValidationStatus = "CONFIRMED";
                }

                // Safety net: a candidate can never be both "Direct requirement:"
                // and NEEDS_VALIDATION — an unconfirmed/conditional fact cannot be a
                // plainly-stated requirement at the same time. Downgrade the basis
                // to "Derived requirement:" instead of leaving the contradiction.
                if (candidate.ValidationStatus == "NEEDS_VALIDATION"
                    && candidate.ReasoningStatement?.TrimStart().StartsWith("Direct requirement:", StringComparison.OrdinalIgnoreCase) == true)
                {
                    candidate.ReasoningStatement = System.Text.RegularExpressions.Regex.Replace(
                        candidate.ReasoningStatement.TrimStart(),
                        "^Direct requirement:",
                        "Derived requirement:",
                        System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                }

                // Safety net: the model sometimes writes a conditional/hedged
                // ImpactStatement ("may", "if it ...", "its role/involvement is
                // unconfirmed", etc.) but still mislabels ValidationStatus as
                // CONFIRMED. Detect that mismatch and force it to NEEDS_VALIDATION
                // (with a generic fallback question) rather than letting an
                // unconfirmed assumption silently look like a settled fact.
                if (candidate.ValidationStatus == "CONFIRMED"
                    && ContainsHedgedLanguage(candidate.ImpactStatement))
                {
                    candidate.ValidationStatus = "NEEDS_VALIDATION";
                    if (string.IsNullOrWhiteSpace(candidate.ValidationQuestion))
                    {
                        candidate.ValidationQuestion =
                            $"Is the assumed role/involvement of {context.ScopeStatement} described above actually confirmed for this process?";
                    }
                    if (candidate.ReasoningStatement?.TrimStart().StartsWith("Direct requirement:", StringComparison.OrdinalIgnoreCase) == true)
                    {
                        candidate.ReasoningStatement = System.Text.RegularExpressions.Regex.Replace(
                            candidate.ReasoningStatement.TrimStart(),
                            "^Direct requirement:",
                            "Derived requirement:",
                            System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                    }
                }

                // Safety net: for DEPARTMENT candidates the model sometimes
                // still writes a rationale sentence ("the scope assigns...",
                // "the department scope...") into ImpactStatement instead of
                // a true change-of-accountability statement. Detect that
                // pattern and move the text into ReasoningStatement, clearing
                // ImpactStatement so the UI's existing empty-statement guard
                // forces a human to rewrite it rather than silently accepting
                // a rationale disguised as the impact.
                if (candidate.ImpactTypeCode == "DEPARTMENT"
                    && IsRationalePhrasedAsImpactStatement(candidate.ImpactStatement))
                {
                    if (string.IsNullOrWhiteSpace(candidate.ReasoningStatement))
                    {
                        candidate.ReasoningStatement = $"Direct requirement: {candidate.ImpactStatement}";
                    }
                    candidate.ImpactStatement = string.Empty;
                }
            }
        }

        return new ScopeImpactAnalysisResult { Proposal = proposal!, TokenUsage = tokenUsage };
    }

    /// <summary>Heuristic used as a backend safety net: detects whether a
    /// DEPARTMENT ImpactStatement is actually a rationale sentence (e.g.
    /// "the scope assigns...", "the department scope identifies...") rather
    /// than a true statement of the change to the department's scope of
    /// responsibility/accountability.</summary>
    private static bool IsRationalePhrasedAsImpactStatement(string? impactStatement)
    {
        if (string.IsNullOrWhiteSpace(impactStatement))
        {
            return false;
        }

        return System.Text.RegularExpressions.Regex.IsMatch(
            impactStatement.TrimStart(),
            @"^(the\s+)?(department\s+)?scope\s+(assigns|identifies)|^assigns\s+(responsibility|this|these)|^the\s+accepted\s+process\s+impact",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);
    }

    /// <summary>Heuristic used as a backend safety net: detects whether an
    /// ImpactStatement is phrased conditionally/hedged (e.g. "may", "if it
    /// initiates...", "its role/involvement is unconfirmed") rather than as a
    /// plainly-stated fact. Used to catch cases where the model wrote a
    /// hedged statement but still mislabeled ValidationStatus as CONFIRMED.</summary>
    private static bool ContainsHedgedLanguage(string? impactStatement)
    {
        if (string.IsNullOrWhiteSpace(impactStatement)) return false;
        return System.Text.RegularExpressions.Regex.IsMatch(
            impactStatement,
            @"\b(may|might|could|possibly|if it|unconfirmed|not confirmed|not yet confirmed|not established|is not confirmed|its role in|its involvement is|typical(ly)?)\b",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);
    }

    /// <summary>The Impact Types allowed for a Scope element of the given category.
    /// A Process scope element only ever produces Process impacts on itself; a
    /// Policy scope element only ever produces Policy impacts on itself — METRIC
    /// is never produced here at all, since success metrics are defined in the
    /// later Success Metrics step, not in Impact analysis.</summary>
    private static IReadOnlySet<string> AllowedImpactTypeCodes(string scopeTypeCode) => scopeTypeCode switch
    {
        "PROCESS" => new HashSet<string> { "PROCESS" },
        "POLICY" => new HashSet<string> { "POLICY" },
        "TECHNOLOGY" => new HashSet<string> { "TECHNOLOGY" },
        "DEPARTMENT" => new HashSet<string> { "DEPARTMENT" },
        "ROLE" => new HashSet<string> { "ROLE", "COMMUNICATION", "CULTURE" },
        _ => new HashSet<string>(),
    };

    private static string BuildPrompt(ScopeImpactAnalysisContext ctx)
    {
        var allowedTypes = AllowedImpactTypeCodes(ctx.ScopeTypeCode);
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
        };

        if (ctx.ScopeTypeCode == "TECHNOLOGY")
        {
            lines.Add(ctx.AvailableTechnologyModuleNames.Count > 0
                ? $"REGISTERED MODULES for this application in HumanOS (pick from these — never invent a name): {string.Join(", ", ctx.AvailableTechnologyModuleNames)}"
                : "REGISTERED MODULES for this application in HumanOS: (none registered yet — see instructions above for how to handle this)");
            lines.Add(string.Empty);
        }

        lines.Add($"ALLOWED IMPACT TYPES for this scope element (use ONLY these, nothing else): {string.Join(", ", allowedTypes)}");
        lines.Add(string.Empty);

        if (ctx.AcceptedUpstreamImpacts.Count > 0)
        {
            lines.Add("=== ACCEPTED UPSTREAM IMPACTS (already confirmed by the human; cascade from these, do not contradict or duplicate them) ===");
            foreach (var upstream in ctx.AcceptedUpstreamImpacts)
            {
                lines.Add($"- {upstream}");
            }
            lines.Add(string.Empty);
        }

        lines.Add($"Draft the ScopeImpactAnalysisProposal for this one scope element ('{ctx.ScopeStatement}') now. Remember: every ImpactStatement's subject must be this exact scope element.");

        return string.Join("\n", lines);
    }
}
