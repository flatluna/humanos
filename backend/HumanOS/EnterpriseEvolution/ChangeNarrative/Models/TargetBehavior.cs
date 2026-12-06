namespace HumanOS.EnterpriseEvolution.ChangeNarrative.Models;

/// <summary>
/// Defines one observable behavior expected from an actor and the evidence
/// required to demonstrate readiness ("cm.TargetBehavior", Module 1 design doc).
///
/// Doc's "ActorRoleId / existing JobRole" maps directly to HumanOS's existing
/// <see cref="HumanOS.Models.OrgStructure.JobRole"/> table — unlike other
/// Enterprise Evolution fields, no substitution was needed here.
/// </summary>
public sealed class TargetBehavior
{
    public Guid TargetBehaviorId { get; set; }

    public Guid TenantId { get; set; }

    /// <summary>Parent narrative version this behavior belongs to.</summary>
    public Guid NarrativeVersionId { get; set; }

    /// <summary>Unique per initiative. E.g. "B4".</summary>
    public string BehaviorCode { get; set; } = null!;

    /// <summary>Existing JobRole in the same tenant. Null when the behavior applies
    /// broadly / role not yet determined.</summary>
    public Guid? ActorRoleId { get; set; }

    /// <summary>cm.ChangeImpact this behavior addresses. Closes the Narrative -&gt;
    /// Scope -&gt; Impact -&gt; Behavior traceability chain. Nullable for rows created
    /// before Impact Analysis existed; required (application layer) for new rows.</summary>
    public Guid? RelatedImpactId { get; set; }

    /// <summary>When the behavior is required.</summary>
    public string TriggerStatement { get; set; } = null!;

    /// <summary>The observable action itself — when Occurrence is Tomorrow or Both,
    /// this is the future/target action; when Occurrence is Today, this is the
    /// current action that stays unchanged.</summary>
    public string BehaviorStatement { get; set; } = null!;

    /// <summary>How the actor performs this today, before the change — the "Antes"
    /// half of the Role Card's before/after pair. Only meaningful when Occurrence
    /// is Tomorrow or Both (there is a prior state to contrast against); null when
    /// Occurrence is Today-only, since <see cref="BehaviorStatement"/> already is
    /// today's state and there is nothing to change from.</summary>
    public string? CurrentStateStatement { get; set; }

    /// <summary>Inspectable result of performing the behavior.</summary>
    public string? ExpectedOutput { get; set; }

    /// <summary>Quality, safety, timing, or policy standard the behavior must meet.</summary>
    public string? StandardStatement { get; set; }

    /// <summary>What must not happen.</summary>
    public string? AntiBehaviorStatement { get; set; }

    /// <summary>Evidence proving performance of this behavior.</summary>
    public string EvidenceRule { get; set; } = null!;

    /// <summary>1-5.</summary>
    public byte? RequiredProficiencyLevel { get; set; }

    /// <summary>FK to ref.ChangeRoleType. BPMN swimlane role of the contributor who
    /// defined this behavior (e.g. Process Owner/SME, Manager). Null when not yet known.</summary>
    public short? ContributorRoleTypeId { get; set; }

    /// <summary>Today, Tomorrow, or Both — see <see cref="TargetBehaviorOccurrenceType"/>.
    /// Null for legacy rows created before the Role Card model existed; required
    /// (application layer) for new rows so this behavior can appear on the
    /// actor's Role Card.</summary>
    public string? Occurrence { get; set; }

    /// <summary>Discriminates which Role Card dimension this row represents when
    /// the row was created via the Roles step's 7-dimension checklist: DAY_TO_DAY,
    /// BEHAVIOR, MINDSET, REPORTING, PERFORMANCE_REVIEW, COMPENSATION, LOCATION.
    /// Each checked dimension on a Role Card produces its own Today/Tomorrow
    /// statement pair, stored as its own TargetBehavior row discriminated by this
    /// code. Null for legacy/other rows not tied to a specific dimension
    /// (defaults to being treated as BEHAVIOR/critical-behaviors semantics for
    /// backward compatibility).</summary>
    public string? DimensionTypeCode { get; set; }

    /// <summary>The language, vocabulary and reasoning the person uses while
    /// performing the behavior — half of the Role Card's "two-observer test"
    /// alongside <see cref="BehaviorStatement"/>/<see cref="ExpectedOutput"/>.</summary>
    public string? SoundsLike { get; set; }

    /// <summary>Evolve, Redeploy, or Emerge — see
    /// <see cref="TargetBehaviorTransitionType"/>. Only meaningful when
    /// Occurrence is Tomorrow or Both; null for Today-only rows.</summary>
    public string? TransitionType { get; set; }

    /// <summary>True when a Today-only behavior does not carry forward — "the
    /// behaviors that do not survive". Where a left-behind behavior is one the
    /// person was known for, the loss is standing, not a task; the Motivation
    /// instrument's identity flag is computed in part from this set. Only
    /// meaningful when Occurrence = Today.</summary>
    public bool IsLeftBehind { get; set; }

    /// <summary>Which release/milestone needs this behavior — "every behavior the
    /// new role requires, grouped by the release that needs it". Null when the
    /// card has not yet been sequenced into the Project Plan, or for a
    /// waterfall initiative with a single release.</summary>
    public Guid? ReleaseMilestoneId { get; set; }

    /// <summary>The business benefit this behavior supports — closes the
    /// behavior -&gt; benefit traceability chain ("Five benefits, every one
    /// traceable to one of them"). Null until the card is linked to the
    /// initiative's Outcome Metrics.</summary>
    public Guid? RelatedOutcomeMetricId { get; set; }

    /// <summary>The Studio Engram (<see cref="HumanOS.Models.Capabilities.Studio.StructuredLearningDocumentSection"/>)
    /// that teaches/builds this behavior — Engrams are the core mechanism that
    /// actually changes conduct, so this closes the last gap on the Role Card:
    /// not just "what the person must be able to do" but "where they learn it".
    /// Null until a matching Engram has been authored or linked in Studio.</summary>
    public Guid? RelatedEngramSectionId { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public Guid CreatedByPersonId { get; set; }

    public DateTime UpdatedAtUtc { get; set; }

    public Guid UpdatedByPersonId { get; set; }

    public Guid CorrelationId { get; set; }

    public bool IsDeleted { get; set; }

    public DateTime? DeletedAtUtc { get; set; }

    public Guid? DeletedByPersonId { get; set; }

    /// <summary>Optimistic concurrency token.</summary>
    public byte[] RowVersion { get; set; } = null!;

    /*
     * Navigation properties
     */

    public ChangeNarrativeVersion NarrativeVersion { get; set; } = null!;

    public HumanOS.Models.OrgStructure.JobRole? ActorRole { get; set; }

    public ChangeImpact? RelatedImpact { get; set; }

    public ChangeRoleType? ContributorRoleType { get; set; }

    public ProjectPlanning.Models.ProjectMilestone? ReleaseMilestone { get; set; }

    public OutcomeMetric? RelatedOutcomeMetric { get; set; }

    public HumanOS.Models.Capabilities.Studio.StructuredLearningDocumentSection? RelatedEngramSection { get; set; }

    public HumanOS.Models.People.Person CreatedByPerson { get; set; } = null!;

    public HumanOS.Models.People.Person UpdatedByPerson { get; set; } = null!;

    public HumanOS.Models.People.Person? DeletedByPerson { get; set; }
}
