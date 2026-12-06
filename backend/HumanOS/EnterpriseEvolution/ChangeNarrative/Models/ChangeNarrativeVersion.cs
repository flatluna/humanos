using HumanOS.EnterpriseEvolution.Transformation.Models;
using HumanOS.Models.People;

namespace HumanOS.EnterpriseEvolution.ChangeNarrative.Models;

/// <summary>
/// Immutable, versioned narrative content and machine-usable definition of
/// the change ("cm.ChangeNarrativeVersion", Module 1 design doc section 5.2,
/// revised MVP spec). Once a version reaches APPROVED it is not edited again;
/// a new version is created instead and may reference this one via
/// <see cref="SupersedesVersionId"/>.
///
/// MVP scope decision: the standalone "cm.ChangeNarrative" identity/header
/// table was dropped. This table now references <see cref="TransformationInitiative"/>
/// directly (one initiative -&gt; many narrative versions), instead of going
/// through an intermediate narrative row. "NarrativeNumber"/"NarrativeName"/
/// "OwnerPersonId" from the dropped table are already covered by
/// <see cref="TransformationInitiative.InitiativeNumber"/>/
/// <see cref="TransformationInitiative.InitiativeName"/>/
/// <see cref="TransformationInitiative.SponsorPersonId"/>.
///
/// Revised MVP spec also: dropped ScopeSummary/TargetBehaviorSummary/
/// OutcomeSummary (not in the revised field list); renamed Assumptions/
/// Constraints to AssumptionsJson/ConstraintsJson (now strictly JSON, no
/// longer "JSON or governed free text"); added OpenQuestionsJson (MVP
/// substitute for the dropped cm.DiscoveryItem table); added the
/// CONDITIONALLY_APPROVED status code.
///
/// Doc's "SubmittedByTenantUserId"/"ApprovedByTenantUserId" are modeled as
/// <see cref="SubmittedByPersonId"/>/<see cref="ApprovedByPersonId"/> — same
/// Person-as-TenantUser convention used throughout Enterprise Evolution.
///
/// Application-layer rules NOT enforced by single-table CHECK constraints
/// (documented here, not in SQL):
/// - SubmittedAtUtc/SubmittedByPersonId required when StatusTypeId = IN_REVIEW.
/// - ApprovedAtUtc/ApprovedByPersonId required when StatusTypeId = APPROVED.
/// - Rows with StatusTypeId = APPROVED must not be edited (a new version is
///   created instead).
/// </summary>
public sealed class ChangeNarrativeVersion
{
    public Guid ChangeNarrativeVersionId { get; set; }

    public Guid TenantId { get; set; }

    /// <summary>Parent initiative. Replaces the dropped cm.ChangeNarrative FK.</summary>
    public Guid InitiativeId { get; set; }

    /// <summary>Starts at 1; unique per initiative.</summary>
    public int VersionNumber { get; set; }

    /// <summary>FK to ref.ChangeNarrativeStatusType. Initial: Draft.</summary>
    public short StatusTypeId { get; set; }

    /// <summary>What is changing. 20-2,000 characters.</summary>
    public string ChangeStatement { get; set; } = null!;

    /// <summary>What explicitly remains unchanged.</summary>
    public string? NotChangingStatement { get; set; }

    /// <summary>Rationale and urgency. 20-2,000 characters.</summary>
    public string WhyNow { get; set; } = null!;

    /// <summary>Current problem or opportunity creating urgency.</summary>
    public string ProblemOpportunity { get; set; } = null!;

    /// <summary>Approved core person-facing wording.</summary>
    public string? AudienceMessage { get; set; }

    /// <summary>JSON array. Validated with ISJSON().
    /// (Doc: "AssumptionsJson".)</summary>
    public string? AssumptionsJson { get; set; }

    /// <summary>JSON array. Validated with ISJSON().
    /// (Doc: "ConstraintsJson".)</summary>
    public string? ConstraintsJson { get; set; }

    /// <summary>JSON array of MVP open questions (owner, due date, status). Validated
    /// with ISJSON(). Replaces the standalone cm.DiscoveryItem table, dropped from
    /// MVP scope.</summary>
    public string? OpenQuestionsJson { get; set; }

    /// <summary>FK to ref.InformationConfidenceType. Default: Preliminary.</summary>
    public short InformationConfidenceTypeId { get; set; }

    /// <summary>Required (application layer) when StatusTypeId = IN_REVIEW.</summary>
    public DateTime? SubmittedAtUtc { get; set; }

    /// <summary>Required (application layer) when StatusTypeId = IN_REVIEW.
    /// (Doc: "SubmittedByTenantUserId" — modeled as Person, see type remarks.)</summary>
    public Guid? SubmittedByPersonId { get; set; }

    /// <summary>Required (application layer) when StatusTypeId = APPROVED.</summary>
    public DateTime? ApprovedAtUtc { get; set; }

    /// <summary>Required (application layer) when StatusTypeId = APPROVED.
    /// (Doc: "ApprovedByTenantUserId" — modeled as Person, see type remarks.)</summary>
    public Guid? ApprovedByPersonId { get; set; }

    /// <summary>Prior version of the same narrative that this version supersedes.</summary>
    public Guid? SupersedesVersionId { get; set; }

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

    public TransformationInitiative Initiative { get; set; } = null!;

    public ChangeNarrativeStatusType StatusType { get; set; } = null!;

    public InformationConfidenceType InformationConfidenceType { get; set; } = null!;

    public Person? SubmittedByPerson { get; set; }

    public Person? ApprovedByPerson { get; set; }

    public ChangeNarrativeVersion? SupersedesVersion { get; set; }

    public Person CreatedByPerson { get; set; } = null!;

    public Person UpdatedByPerson { get; set; } = null!;

    public Person? DeletedByPerson { get; set; }

    public ICollection<ChangeScope> ScopeRows { get; set; } = [];

    public ICollection<ChangeImpact> ImpactRows { get; set; } = [];

    public ICollection<TargetBehavior> TargetBehaviors { get; set; } = [];

    public ICollection<OutcomeMetric> OutcomeMetrics { get; set; } = [];

    public ICollection<AdoptionPlan> AdoptionPlans { get; set; } = [];

    public ICollection<MetricEvidencePlan> MetricEvidencePlans { get; set; } = [];

    public ICollection<ChangeDecision> ChangeDecisions { get; set; } = [];

    public ICollection<ChangeCultureContext> CultureContexts { get; set; } = [];
}
