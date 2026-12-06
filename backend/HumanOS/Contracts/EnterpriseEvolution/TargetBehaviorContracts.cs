namespace HumanOS.Contracts.EnterpriseEvolution;

/// <summary>Response row for a cm.TargetBehavior.</summary>
public sealed class TargetBehaviorResponse
{
    public Guid TargetBehaviorId { get; set; }

    public Guid TenantId { get; set; }

    public Guid NarrativeVersionId { get; set; }

    public string BehaviorCode { get; set; } = null!;

    public Guid? ActorRoleId { get; set; }

    public string? ActorRoleName { get; set; }

    /// <summary>cm.ChangeImpact this behavior addresses. Closes the Narrative ->
    /// Scope -> Impact -> Behavior traceability chain.</summary>
    public Guid? RelatedImpactId { get; set; }

    public string? RelatedImpactStatement { get; set; }

    public string TriggerStatement { get; set; } = null!;

    public string BehaviorStatement { get; set; } = null!;

    /// <summary>How the actor performs this today, before the change. Only
    /// meaningful when Occurrence is Tomorrow or Both.</summary>
    public string? CurrentStateStatement { get; set; }

    public string? ExpectedOutput { get; set; }

    public string? StandardStatement { get; set; }

    public string? AntiBehaviorStatement { get; set; }

    public string EvidenceRule { get; set; } = null!;

    public byte? RequiredProficiencyLevel { get; set; }

    public short? ContributorRoleTypeId { get; set; }

    public string? ContributorRoleTypeCode { get; set; }

    /// <summary>Today, Tomorrow, or Both.</summary>
    public string? Occurrence { get; set; }

    /// <summary>Discriminates which Role Card dimension this row represents
    /// (DAY_TO_DAY, BEHAVIOR, MINDSET, REPORTING, PERFORMANCE_REVIEW,
    /// COMPENSATION, LOCATION). Null for legacy/other rows.</summary>
    public string? DimensionTypeCode { get; set; }

    public string? SoundsLike { get; set; }

    /// <summary>Evolve, Redeploy, or Emerge. Only meaningful when Occurrence is
    /// Tomorrow or Both.</summary>
    public string? TransitionType { get; set; }

    /// <summary>True when a Today-only behavior does not carry forward.</summary>
    public bool IsLeftBehind { get; set; }

    public Guid? ReleaseMilestoneId { get; set; }

    public string? ReleaseMilestoneName { get; set; }

    public Guid? RelatedOutcomeMetricId { get; set; }

    public string? RelatedOutcomeMetricName { get; set; }

    /// <summary>The Studio Engram that teaches/builds this behavior.</summary>
    public Guid? RelatedEngramSectionId { get; set; }

    public string? RelatedEngramSectionTitle { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public DateTime UpdatedAtUtc { get; set; }
}

/// <summary>Body for POST (create, TargetBehaviorId omitted) and PUT (update, from
/// route) .../behavior. One row at a time; the wizard list manages add/edit/remove.</summary>
public sealed class SaveTargetBehaviorRequest
{
    /// <summary>Unique per narrative version. E.g. "B4".</summary>
    public string BehaviorCode { get; set; } = null!;

    /// <summary>Existing JobRole in the same tenant. Optional.</summary>
    public Guid? ActorRoleId { get; set; }

    /// <summary>cm.ChangeImpact this behavior addresses. Required (application
    /// layer) — a behavior must trace to at least one Impact.</summary>
    public Guid? RelatedImpactId { get; set; }

    public string TriggerStatement { get; set; } = null!;

    public string BehaviorStatement { get; set; } = null!;

    /// <summary>How the actor performs this today, before the change. Only
    /// meaningful when Occurrence is Tomorrow or Both.</summary>
    public string? CurrentStateStatement { get; set; }

    public string? ExpectedOutput { get; set; }

    public string? StandardStatement { get; set; }

    public string? AntiBehaviorStatement { get; set; }

    public string EvidenceRule { get; set; } = null!;

    /// <summary>1-5.</summary>
    public byte? RequiredProficiencyLevel { get; set; }

    /// <summary>FK to ref.ChangeRoleType. BPMN swimlane role of whoever defined this behavior.</summary>
    public short? ContributorRoleTypeId { get; set; }

    /// <summary>Today, Tomorrow, or Both — see
    /// HumanOS.EnterpriseEvolution.ChangeNarrative.Models.TargetBehaviorOccurrenceType.
    /// Required (application layer) for the behavior to appear on the actor's Role Card.</summary>
    public string? Occurrence { get; set; }

    /// <summary>Discriminates which Role Card dimension this row represents when
    /// created via the Roles step's 7-dimension checklist: DAY_TO_DAY, BEHAVIOR,
    /// MINDSET, REPORTING, PERFORMANCE_REVIEW, COMPENSATION, LOCATION. Null for
    /// legacy/other rows not tied to a specific dimension.</summary>
    public string? DimensionTypeCode { get; set; }

    /// <summary>The language/vocabulary/reasoning the person uses while performing it.</summary>
    public string? SoundsLike { get; set; }

    /// <summary>Evolve, Redeploy, or Emerge. Only meaningful when Occurrence is
    /// Tomorrow or Both.</summary>
    public string? TransitionType { get; set; }

    /// <summary>True when a Today-only behavior does not carry forward. Only
    /// meaningful when Occurrence = Today.</summary>
    public bool IsLeftBehind { get; set; }

    /// <summary>Which release/milestone needs this behavior.</summary>
    public Guid? ReleaseMilestoneId { get; set; }

    /// <summary>The business benefit (OutcomeMetric) this behavior supports.</summary>
    public Guid? RelatedOutcomeMetricId { get; set; }

    /// <summary>The Studio Engram that teaches/builds this behavior.</summary>
    public Guid? RelatedEngramSectionId { get; set; }
}

/// <summary>One AI-suggested candidate Target Behavior for a single Role scope
/// element — never saved directly; the human reviews, edits, discards, or adds
/// it via the normal POST .../behavior endpoint.</summary>
public sealed class TargetBehaviorCandidate
{
    public string BehaviorStatement { get; set; } = string.Empty;

    /// <summary>How the actor performs this today, before the change, if the
    /// agent could infer it from the impact/narrative context.</summary>
    public string? CurrentStateStatement { get; set; }

    /// <summary>cm.ChangeImpact this behavior addresses, if the agent could
    /// confidently tie it to one of the role's accepted impacts.</summary>
    public Guid? RelatedImpactId { get; set; }

    public string? RelatedImpactStatement { get; set; }

    /// <summary>Why the agent believes this is a good recurring, observable
    /// behavior for the role (not a rationale for the underlying impact).</summary>
    public string ReasoningStatement { get; set; } = string.Empty;
}

/// <summary>Response for POST .../scope/{changeScopeId}/analyze-behavior.</summary>
public sealed class AnalyzeRoleBehaviorResponse
{
    public Guid ChangeScopeId { get; set; }

    public List<TargetBehaviorCandidate> Candidates { get; set; } = [];
}
