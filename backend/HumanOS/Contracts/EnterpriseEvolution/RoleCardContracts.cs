namespace HumanOS.Contracts.EnterpriseEvolution;

/// <summary>One impacted role's Role Card: change summary + Today/Tomorrow
/// behavior set, with who is assigned to it.</summary>
public sealed class RoleCardResponse
{
    public Guid RoleCardId { get; set; }
    public Guid TenantId { get; set; }
    public Guid NarrativeVersionId { get; set; }
    public Guid JobRoleId { get; set; }
    public string? JobRoleTitle { get; set; }
    public string Status { get; set; } = "Draft";
    public int Version { get; set; } = 1;
    public string? RoleChangeSummary { get; set; }
    public RoleCardAiDraft? AiDraft { get; set; }
    public bool HasApprovedRoleImpacts { get; set; }
    public List<RoleCardApprovedImpactSource> ApprovedImpactSources { get; set; } = [];
    public List<RoleCardBehaviorSummary> TodayBehaviors { get; set; } = [];
    public List<RoleCardBehaviorSummary> TomorrowBehaviors { get; set; } = [];
    /// <summary>Distinct Process/Policy scope elements this role's Tomorrow
    /// behaviors trace back to (via TargetBehavior -&gt; ChangeImpact -&gt;
    /// ChangeScope), each with its Current state (how it works today) and
    /// Future state (how it will work after the change) — the context behind
    /// why this role's behaviors are changing.</summary>
    public List<RoleCardScopeSummary> RelatedScopes { get; set; } = [];
    /// <summary>Generic "what changed" overview across ALL scope types tied to
    /// this role's behaviors (Process, Policy, Technology, Organization,
    /// Department, Role, Location, Population) — answers "what changed?" beyond
    /// just the Process/Policy narrative in <see cref="RelatedScopes"/>.</summary>
    public List<RoleCardWhatChangedItem> WhatChanged { get; set; } = [];
    /// <summary>Accepted ChangeImpact statements (ReviewStatus = Accepted) that
    /// enrich the Tomorrow narrative for this role's related scopes — "how the
    /// work changes", distinct from the observable actions in ExpectedActions.</summary>
    public List<string> AcceptedImpactStatements { get; set; } = [];
    /// <summary>Observable actions the role must adopt (Occurrence = Tomorrow/Both).
    /// Same rows as <see cref="TomorrowBehaviors"/>, kept for backward compatibility;
    /// prefer this field going forward — it is the Prosci "Expected Actions" section.</summary>
    public List<RoleCardBehaviorSummary> ExpectedActions { get; set; } = [];
    /// <summary>Today-only behaviors that do not carry forward (IsLeftBehind = true)
    /// — the "what is left behind" Role Card section.</summary>
    public List<RoleCardBehaviorSummary> LeftBehindBehaviors { get; set; } = [];
    /// <summary>Count of people who currently hold this JobRole in the tenant —
    /// the scope of who is affected by the change, independent of who is being
    /// actively tracked (see <see cref="Assignments"/>).</summary>
    public int PeopleAffectedCount { get; set; }
    /// <summary>All of the initiative's approved Success Metrics, for the
    /// selection combo/list — the reviewer picks which ones apply to this
    /// specific role. Not filtered by selection; see <see cref="SuccessMetrics"/>
    /// for what is actually selected.</summary>
    public List<RoleCardOutcomeMetricOption> AvailableOutcomeMetrics { get; set; } = [];
    /// <summary>Success Metrics the reviewer selected for this specific role —
    /// "what the business expects to get" from this role's change. Each is a
    /// live pointer (OutcomeMetricId) into <see cref="AvailableOutcomeMetrics"/>,
    /// read fresh on every request, never a copied statement.</summary>
    public List<RoleCardOutcomeMetricSummary> SuccessMetrics { get; set; } = [];
    public List<RoleCardAssignmentResponse> Assignments { get; set; } = [];
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}

/// <summary>One approved Success Metric available to select for a Role Card —
/// the combo/list option.</summary>
public sealed class RoleCardOutcomeMetricOption
{
    public Guid OutcomeMetricId { get; set; }
    public string OutcomeCode { get; set; } = string.Empty;
    public string MetricName { get; set; } = string.Empty;
    public string OutcomeStatement { get; set; } = string.Empty;
}

/// <summary>One Success Metric selected for a specific Role Card — the pointer
/// (RoleCardOutcomeMetricId) plus the resolved, live metric text.</summary>
public sealed class RoleCardOutcomeMetricSummary
{
    public Guid RoleCardOutcomeMetricId { get; set; }
    public Guid OutcomeMetricId { get; set; }
    public string OutcomeCode { get; set; } = string.Empty;
    public string MetricName { get; set; } = string.Empty;
    public string OutcomeStatement { get; set; } = string.Empty;
    /// <summary>Resolved live from the metric's RelatedChangeImpactId — the
    /// organizational effect this metric evidences, so the card can show the
    /// full "what changed -&gt; metric" chain. Null when the metric is not
    /// linked to one specific Change Impact.</summary>
    public string? RelatedImpactStatement { get; set; }
    /// <summary>Resolved live from the linked impact's parent Change Scope —
    /// the process/policy/technology/etc. that changed. Null when not linked.</summary>
    public string? RelatedScopeStatement { get; set; }
}

/// <summary>Body for POST .../role-cards/{roleCardId}/outcome-metrics — selects
/// one approved Success Metric for this Role Card.</summary>
public sealed class SelectRoleCardOutcomeMetricRequest
{
    public Guid OutcomeMetricId { get; set; }
}

public sealed class SyncRoleCardsFromImpactsResponse
{
    public int CreatedCount { get; set; }
    public int UpdatedCount { get; set; }
    public List<RoleCardResponse> RoleCards { get; set; } = [];
}

public sealed class RoleCardAiDraftAction
{
    public string ActionStatement { get; set; } = string.Empty;
    public string ExpectedEvidence { get; set; } = string.Empty;
    public List<string> RelatedChangeTopics { get; set; } = [];
    public List<Guid> SuggestedCapabilityIds { get; set; } = [];
    public List<string> SuggestedEngramTitles { get; set; } = [];
    public List<RoleCardLearningUpdate> LearningUpdates { get; set; } = [];
    public string CoverageStatus { get; set; } = "Missing";
}

public sealed class RoleCardApprovedImpactSource
{
    public Guid ProjectRoleImpactId { get; set; }
    public Guid MilestoneId { get; set; }
    public string MilestoneName { get; set; } = string.Empty;
    public string SourceType { get; set; } = string.Empty;
    public string SourceName { get; set; } = string.Empty;
}

public sealed class RoleCardLearningUpdate
{
    public Guid MilestoneId { get; set; }
    public string MilestoneName { get; set; } = string.Empty;
    public string SourceType { get; set; } = string.Empty;
    public string SourceName { get; set; } = string.Empty;
    public Guid? StudioDocumentId { get; set; }
    public string Action { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public List<string> RelatedChangeTopics { get; set; } = [];
}

public sealed class RoleCardAiDraft
{
    public string ChangeSummary { get; set; } = string.Empty;
    public List<RoleCardLearningUpdate> LearningUpdates { get; set; } = [];
    public int NewLearningCount { get; set; }
    public int ModifiedLearningCount { get; set; }
    public int RemovedLearningCount { get; set; }
    public string Today { get; set; } = string.Empty;
    public string Tomorrow { get; set; } = string.Empty;
    public List<RoleCardAiDraftAction> ExpectedActions { get; set; } = [];
    public List<string> MissingInformation { get; set; } = [];
    public DateTime? GeneratedAtUtc { get; set; }
    public Guid? GeneratedByPersonId { get; set; }
    public string? GeneratedByPersonName { get; set; }
}

/// <summary>A TargetBehavior row as it reads on a Role Card — includes the
/// Engram that teaches it, since Engrams are the mechanism that actually
/// changes the behavior.</summary>
public sealed class RoleCardBehaviorSummary
{
    public Guid TargetBehaviorId { get; set; }
    public string BehaviorCode { get; set; } = string.Empty;
    public string BehaviorStatement { get; set; } = string.Empty;
    /// <summary>How the actor performs this today, before the change. Only
    /// meaningful when Occurrence is Tomorrow or Both.</summary>
    public string? CurrentStateStatement { get; set; }
    public string? Occurrence { get; set; }
    public string? TransitionType { get; set; }
    public bool IsLeftBehind { get; set; }
    public int ActiveCapabilityCount { get; set; }
}

/// <summary>A Process/Policy scope element behind one or more of this role's
/// Tomorrow behaviors, with its before/after state.</summary>
public sealed class RoleCardScopeSummary
{
    public Guid ChangeScopeId { get; set; }
    public string ScopeTypeCode { get; set; } = string.Empty;
    public string ScopeTypeName { get; set; } = string.Empty;
    /// <summary>How this process/policy works today, before the change.</summary>
    public string? CurrentStateStatement { get; set; }
    /// <summary>How this process/policy will work after the change.</summary>
    public string FutureStateStatement { get; set; } = string.Empty;
    /// <summary>Resolved title of the governed Process/Policy document this
    /// scope points at (via ChangeScope.ReferenceId -&gt; ProcessDocumentRecord),
    /// read live — null when not registered in HumanOS.</summary>
    public string? ProcessName { get; set; }
}

/// <summary>One distinct scope element changed for this role (Process, Policy,
/// Technology, Organization, Department, Role, Location, Population, Other),
/// used to answer "what changed?" generically in the Role Card, beyond just
/// the Process/Policy narrative.</summary>
public sealed class RoleCardWhatChangedItem
{
    public string ScopeTypeCode { get; set; } = string.Empty;
    public string ScopeTypeName { get; set; } = string.Empty;
    /// <summary>Name of the governed item this scope points at (e.g. Process
    /// title, Technology name, Department name, Role title), when resolved.
    /// Null when not registered in HumanOS or the type has no name lookup.</summary>
    public string? ReferenceName { get; set; }
}

public sealed class RoleCardAssignmentResponse
{
    public Guid RoleCardPersonAssignmentId { get; set; }
    public Guid PersonId { get; set; }
    public string? PersonDisplayName { get; set; }
    public DateTime TenureStartUtc { get; set; }
    public DateTime? EndedAtUtc { get; set; }
    public bool IsActive { get; set; }
    public List<RoleCardPersonProgressResponse> Progress { get; set; } = [];
}

public sealed class RoleCardPersonProgressResponse
{
    public Guid RoleCardPersonProgressId { get; set; }
    public Guid TargetBehaviorId { get; set; }
    public string Status { get; set; } = "NotStarted";
    public DateTime? CompletedAtUtc { get; set; }
}

public sealed class SaveRoleCardRequest
{
    public Guid JobRoleId { get; set; }
    public string? RoleChangeSummary { get; set; }
    public string? Status { get; set; }
}

public sealed class AssignPersonToRoleCardRequest
{
    public Guid PersonId { get; set; }
    public DateTime? TenureStartUtc { get; set; }
}

public sealed class UpdateRoleCardPersonProgressRequest
{
    public Guid TargetBehaviorId { get; set; }
    public string Status { get; set; } = "NotStarted";
}
