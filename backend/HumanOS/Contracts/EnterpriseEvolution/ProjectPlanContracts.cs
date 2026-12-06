namespace HumanOS.Contracts.EnterpriseEvolution;

/// <summary>Response row for a cm.ProjectMilestone, with its action items.</summary>
public sealed class ProjectMilestoneResponse
{
    public Guid ProjectMilestoneId { get; set; }

    public Guid InitiativeId { get; set; }

    public string Name { get; set; } = null!;

    public int SequenceOrder { get; set; }

    public DateOnly? TargetDate { get; set; }

    public Guid? OwnerPersonId { get; set; }

    public string? OwnerPersonName { get; set; }

    public bool IsGoLive { get; set; }

    public string? WhatWillBeDelivered { get; set; }

    public string? WhoWillBeImpacted { get; set; }

    /// <summary>The real, named catalog item (Process/Policy document, Technology
    /// Application, or Role) this milestone changes, derived from its action items'
    /// RelatedScopeReferenceName — null when no action item resolves to a named
    /// catalog item yet.</summary>
    public string? ArtifactName { get; set; }

    /// <summary>PROCESS | POLICY | TECHNOLOGY | ROLE | DEPARTMENT | ... — what KIND
    /// of thing <see cref="ArtifactName"/> is (a process, a system, a role's job
    /// description, a policy, an org change), derived the same way as ArtifactName
    /// from this milestone's action items.</summary>
    public string? ArtifactTypeCode { get; set; }

    /// <summary>True when TargetDate is null — surfaced so the UI can show the
    /// milestone as Draft/unscheduled instead of implying a committed date.</summary>
    public bool IsDraft => TargetDate is null;

    /// <summary>The milestone's accumulated evidence files — e.g. a process PDF
    /// from the Design step, a configuration screenshot from the Develop step,
    /// etc. Visible and addable from every step of the milestone; nothing is
    /// replaced in place. This full list is the evidence basis for creating the
    /// Capability at the end of the milestone.</summary>
    public List<ProjectMilestoneArtifactResponse> Artifacts { get; set; } = [];

    public List<ProjectActionItemResponse> ActionItems { get; set; } = [];
}

/// <summary>One evidence file attached to a milestone (see
/// <see cref="ProjectMilestoneResponse.Artifacts"/>).</summary>
public sealed class ProjectMilestoneArtifactResponse
{
    public Guid ProjectMilestoneArtifactId { get; set; }

    public string Label { get; set; } = null!;

    public string ArtifactTypeCode { get; set; } = null!;

    public string Description { get; set; } = null!;

    public string FileName { get; set; } = null!;

    public string ContentType { get; set; } = null!;

    public Guid UploadedByPersonId { get; set; }

    public string? UploadedByName { get; set; }

    public DateTime UploadedAtUtc { get; set; }
}

/// <summary>Body for POST
/// .../project-plan/milestones/{projectMilestoneId}/artifacts — adds a new
/// evidence file to the milestone. Can be called from any unlocked step.</summary>
public sealed class AddProjectMilestoneArtifactRequest
{
    public string Label { get; set; } = null!;

    public string ArtifactTypeCode { get; set; } = null!;

    public string Description { get; set; } = null!;

    public string FileName { get; set; } = null!;

    public string ContentType { get; set; } = null!;

    public string ContentBase64 { get; set; } = null!;
}

/// <summary>Body for POST (create) and PUT (update) .../project-plan/milestones.</summary>
public sealed class SaveProjectMilestoneRequest
{
    public string Name { get; set; } = null!;

    public int SequenceOrder { get; set; }

    public DateOnly? TargetDate { get; set; }

    public Guid? OwnerPersonId { get; set; }

    public bool IsGoLive { get; set; }

    public string? WhatWillBeDelivered { get; set; }

    public string? WhoWillBeImpacted { get; set; }
}

/// <summary>Response row for a cm.ProjectActionItem.</summary>
public sealed class ProjectActionItemResponse
{
    public Guid ProjectActionItemId { get; set; }

    public Guid MilestoneId { get; set; }

    /// <summary>BehaviorReadiness | ImpactRemediation.</summary>
    public string SourceTypeCode { get; set; } = null!;

    public Guid? RelatedTargetBehaviorId { get; set; }

    public string? RelatedTargetBehaviorStatement { get; set; }

    public Guid? RelatedChangeImpactId { get; set; }

    public string? RelatedChangeImpactStatement { get; set; }

    /// <summary>PROCESS | POLICY | TECHNOLOGY | ROLE | DEPARTMENT | ORGANIZATION |
    /// LOCATION | POPULATION — the Change Scope type behind this action's related
    /// Change Impact (via RelatedChangeImpactId), when known.</summary>
    public string? RelatedScopeTypeCode { get; set; }

    /// <summary>The real, already-registered catalog name (JobRole title for ROLE,
    /// Department name for DEPARTMENT) that this action's related Change Impact
    /// resolves to — never a fabricated name, null when the scope is not yet
    /// linked to a real catalog record.</summary>
    public string? RelatedScopeReferenceName { get; set; }

    /// <summary>The raw ChangeScope.ReferenceId behind RelatedScopeReferenceName — e.g. the
    /// ProcessDocumentId when RelatedScopeTypeCode is PROCESS/POLICY. Lets the UI (Deploy step)
    /// look up the Studio course linked to that exact process document.</summary>
    public Guid? RelatedScopeReferenceId { get; set; }

    /// <summary>Only set when RelatedScopeTypeCode is TECHNOLOGY: the real Job Role
    /// names already scoped to one of that Technology Application's registered
    /// modules (TechnologyApplicationModule.ScopedJobRoles) — lets the UI show
    /// WHO is really impacted by a system change instead of flagging it as having
    /// no identified role just because the Change Scope itself is Technology, not
    /// Role. Null/empty when the technology has no modules with roles scoped yet.</summary>
    public IReadOnlyList<string>? ImpactedRoleNames { get; set; }

    /// <summary>Same as <see cref="ImpactedRoleNames"/> but for Departments scoped to
    /// one of the technology's modules.</summary>
    public IReadOnlyList<string>? ImpactedDepartmentNames { get; set; }

    public string ActionStatement { get; set; } = null!;

    public Guid? OwnerPersonId { get; set; }

    public string? OwnerPersonName { get; set; }

    /// <summary>Reuses AdoptionPlanResponseOwnerRoleCode values.</summary>
    public string? OwnerRoleCode { get; set; }

    public string? ExpectedResult { get; set; }

    /// <summary>Initiate | Design | Develop | Deploy | Stabilize — the adoption-
    /// lifecycle phase this task belongs to.</summary>
    public string PhaseCode { get; set; } = null!;

    /// <summary>True when this action is about documenting a change and publishing
    /// it as training content in EngramsIQ Studio — surfaced in the UI as a
    /// "Capability" highlight.</summary>
    public bool IsCapabilityEnablement { get; set; }

    public Guid? LinkedCapabilityId { get; set; }

    public string? LinkedCapabilityName { get; set; }

    /// <summary>Draft | Open | InProgress | Completed.</summary>
    public string StatusCode { get; set; } = null!;

    public bool IsLateWarning { get; set; }

    /// <summary>Free-text description of what was actually done to execute this
    /// step; null until execution is recorded.</summary>
    public string? ExecutionNotes { get; set; }

    public Guid? ExecutedByPersonId { get; set; }

    public string? ExecutedByPersonName { get; set; }

    public DateTime? ExecutedAtUtc { get; set; }

    public Guid? ApprovedByPersonId { get; set; }

    public string? ApprovedByPersonName { get; set; }

    public DateTime? ApprovedAtUtc { get; set; }

    public string? ApprovalNotes { get; set; }
}

/// <summary>Body for PUT .../project-plan/action-items/{id}/execution — records the
/// real-world evidence of what was done, which moves StatusCode to Completed.</summary>
public sealed class RecordProjectActionItemExecutionRequest
{
    public string ExecutionNotes { get; set; } = null!;
}

/// <summary>Body for PUT .../project-plan/action-items/{id}/approval — records who
/// reviewed/authorized the execution evidence above. Informational only; it does
/// not gate StatusCode.</summary>
public sealed class ApproveProjectActionItemRequest
{
    public Guid ApprovedByPersonId { get; set; }

    public string? ApprovalNotes { get; set; }
}

/// <summary>Body for POST (create) and PUT (update) .../project-plan/action-items.</summary>
public sealed class SaveProjectActionItemRequest
{
    public Guid MilestoneId { get; set; }

    public string SourceTypeCode { get; set; } = null!;

    public Guid? RelatedTargetBehaviorId { get; set; }

    public Guid? RelatedChangeImpactId { get; set; }

    public string ActionStatement { get; set; } = null!;

    public Guid? OwnerPersonId { get; set; }

    public string? OwnerRoleCode { get; set; }

    public string? ExpectedResult { get; set; }

    public bool IsCapabilityEnablement { get; set; }

    public string? StatusCode { get; set; }

    /// <summary>Initiate | Design | Develop | Deploy | Stabilize. Null/blank keeps
    /// the existing value on update, or defaults to Design on create.</summary>
    public string? PhaseCode { get; set; }
}

/// <summary>Body for PUT .../project-plan — the header fields that live directly on
/// TransformationInitiative (delivery approach, owner; dates are the existing
/// ProposedStartDate/TargetEffectiveDate/BenefitRealizationDate fields).</summary>
public sealed class SaveProjectPlanHeaderRequest
{
    /// <summary>Sequential | Iterative | Hybrid.</summary>
    public string? DeliveryApproachCode { get; set; }

    public Guid? ProjectOwnerPersonId { get; set; }

    public DateOnly? ProjectStartDate { get; set; }

    public DateOnly? TargetCompletionDate { get; set; }

    public DateOnly? PrimaryGoLiveDate { get; set; }
}

public sealed class ProjectPlanResponse
{
    public Guid InitiativeId { get; set; }

    public string? DeliveryApproachCode { get; set; }

    public Guid? ProjectOwnerPersonId { get; set; }

    public string? ProjectOwnerPersonName { get; set; }

    public DateOnly? ProjectStartDate { get; set; }

    public DateOnly? TargetCompletionDate { get; set; }

    public DateOnly? PrimaryGoLiveDate { get; set; }

    public List<ProjectMilestoneResponse> Milestones { get; set; } = [];
}

/// <summary>One AI-proposed milestone from the Project Planning Agent — never
/// persisted automatically. The human reviews, edits, and saves each one via the
/// normal milestone/action-item endpoints.</summary>
public sealed class ProposedProjectMilestoneResponse
{
    public string Name { get; set; } = null!;

    public int SequenceOrder { get; set; }

    /// <summary>Null when there isn't enough information yet — the agent never
    /// invents a date.</summary>
    public DateOnly? TargetDate { get; set; }

    public bool IsGoLive { get; set; }

    public string? WhatWillBeDelivered { get; set; }

    public string? WhoWillBeImpacted { get; set; }

    /// <summary>Real catalog owner for this milestone (derived from its action
    /// items' resolved Change Impact owner — the Process/Technology/Role owner, or
    /// the first action item's owner when no single catalog owner applies). Null
    /// when nothing in this milestone resolves to a real catalog owner yet.</summary>
    public Guid? OwnerPersonId { get; set; }

    public string? OwnerPersonName { get; set; }

    /// <summary>The real, named catalog item (Process/Policy document, Technology
    /// Application, or Role) this milestone changes — e.g.
    /// "Simple_Commercial_Onboarding_Process" — taken from the grounded
    /// RelatedScopeReferenceName of this milestone's action items so the UI can show
    /// a concrete artifact title instead of only prose. Null when no action item in
    /// this milestone resolves to a named catalog item.</summary>
    public string? ArtifactName { get; set; }

    /// <summary>PROCESS | POLICY | TECHNOLOGY | ROLE | DEPARTMENT | ... — what KIND
    /// of thing <see cref="ArtifactName"/> is, derived from this milestone's action
    /// items the same way as ArtifactName.</summary>
    public string? ArtifactTypeCode { get; set; }

    public List<ProposedProjectActionItemResponse> ActionItems { get; set; } = [];
}

public sealed class ProposedProjectActionItemResponse
{
    /// <summary>BehaviorReadiness | ImpactRemediation.</summary>
    public string SourceTypeCode { get; set; } = null!;

    public Guid? RelatedTargetBehaviorId { get; set; }

    public string? RelatedTargetBehaviorStatement { get; set; }

    public Guid? RelatedChangeImpactId { get; set; }

    /// <summary>The real, already-saved Change Impact statement this action
    /// remediates (e.g. "Simple_Commercial_Onboarding_Process will need to be
    /// updated to..."). Surfaced so the UI can show the action is grounded in a
    /// specific, named scope item instead of a generic task.</summary>
    public string? RelatedChangeImpactStatement { get; set; }

    /// <summary>Real name of the Process/Policy document or Technology Application
    /// this action's Change Impact traces back to, resolved from the existing
    /// Foundations catalog — null when the scope element isn't registered there.</summary>
    public string? RelatedScopeReferenceName { get; set; }

    /// <summary>PROCESS | POLICY | TECHNOLOGY | ROLE | DEPARTMENT | ... — what KIND
    /// of thing is being changed (a process, a system, a role's job description, a
    /// policy, an org change), taken from the impact's ImpactTypeCode. Null for
    /// BehaviorReadiness action items, which aren't tied to a Change Scope.</summary>
    public string? RelatedScopeTypeCode { get; set; }

    public string ActionStatement { get; set; } = null!;

    /// <summary>Real catalog owner (ProcessDocumentRecord.OwnerPersonId or
    /// TechnologyApplication.OwnerPersonId) resolved deterministically from the
    /// Change Impact's Change Scope — never guessed by the agent. Null when the
    /// catalog item has no owner assigned yet, in which case OwnerRoleCode is the
    /// fallback suggestion.</summary>
    public Guid? OwnerPersonId { get; set; }

    public string? OwnerPersonName { get; set; }

    public string? OwnerRoleCode { get; set; }

    public string? ExpectedResult { get; set; }

    /// <summary>Initiate | Design | Develop | Deploy | Stabilize — the adoption-
    /// lifecycle phase this task belongs to, set by the agent.</summary>
    public string PhaseCode { get; set; } = null!;

    /// <summary>True when this action is about documenting a change and publishing
    /// it as training content in EngramsIQ Studio — surfaced in the UI as a
    /// "Capability" highlight.</summary>
    public bool IsCapabilityEnablement { get; set; }

    public bool IsLateWarning { get; set; }
}

public sealed class ProjectPlanningAgentSuggestionsResponse
{
    /// <summary>Sequential | Iterative | Hybrid — the agent's read of the best-fit
    /// delivery approach given the narrative/scope, surfaced for human confirmation.</summary>
    public string? SuggestedDeliveryApproachCode { get; set; }

    public List<ProposedProjectMilestoneResponse> Milestones { get; set; } = [];
}

/// <summary>Allowed values for <see cref="GapAnalysisChange.StatusCode"/>.</summary>
public static class GapAnalysisChangeStatusCode
{
    public const string Added = "Added";
    public const string Removed = "Removed";
    public const string Modified = "Modified";

    public static readonly string[] All = { Added, Removed, Modified };
}

/// <summary>One detected difference between the "before" and "after" artifact of a
/// Gap Analysis — a specific topic/section that was added, removed, or modified,
/// never a rewrite/summary of the whole document.</summary>
public sealed class GapAnalysisChange
{
    /// <summary>Added | Removed | Modified. See <see cref="GapAnalysisChangeStatusCode"/>.</summary>
    public string StatusCode { get; set; } = null!;

    /// <summary>Short name of the topic/section this change is about (e.g.
    /// "Manager hand-off checkpoint").</summary>
    public string Topic { get; set; } = null!;

    /// <summary>Plain-language explanation of what changed and why it matters.</summary>
    public string ChangeSummary { get; set; } = null!;
}

/// <summary>One Job Role the agent determined is impacted by the Gap Analysis'
/// detected changes — editable by the reviewer before/after saving.</summary>
public sealed class GapAnalysisImpactedRole
{
    /// <summary>Set when the role matches an existing dbo.JobRole record;
    /// null when the agent names a role not yet in the catalog.</summary>
    public Guid? RoleId { get; set; }

    public string RoleName { get; set; } = null!;

    /// <summary>What concretely changes for people in this role (1-2 direct
    /// sentences — new tasks, new evidence, new gates/thresholds).</summary>
    public string ImpactSummary { get; set; } = null!;

    /// <summary>Exact <see cref="GapAnalysisChange.Topic"/> values (from this
    /// same analysis' Changes list) that affect this role — the basis for the
    /// computed <see cref="NewStepsCount"/>/<see cref="ModifiedStepsCount"/>.</summary>
    public List<string> RelatedChangeTopics { get; set; } = [];

    /// <summary>Why these changes matter for this role/the organization (risk,
    /// capability gained, compliance reason) — not a restatement of ImpactSummary.</summary>
    public string WhyItMatters { get; set; } = null!;

    /// <summary>Computed (not AI-generated): count of <see cref="RelatedChangeTopics"/>
    /// whose matching Change has StatusCode "Added" — new steps this role must learn.</summary>
    public int NewStepsCount { get; set; }

    /// <summary>Computed (not AI-generated): count of <see cref="RelatedChangeTopics"/>
    /// whose matching Change has StatusCode "Modified" — existing steps this role must re-learn.</summary>
    public int ModifiedStepsCount { get; set; }
}

/// <summary>Body for POST
/// .../project-plan/action-items/{projectActionItemId}/gap-analysis — triggers the
/// AI comparison between two already-uploaded milestone artifacts.</summary>
public sealed class GenerateGapAnalysisRequest
{
    public Guid BeforeArtifactId { get; set; }

    public Guid AfterArtifactId { get; set; }
}

/// <summary>Body for PUT
/// .../project-plan/gap-analysis/{projectActionItemGapAnalysisId}/impacted-roles —
/// consolidates the reviewer-owned role impact mapping. Detected Gap Analysis
/// changes remain immutable and may only be referenced by their exact topics.</summary>
public sealed class UpdateGapAnalysisImpactedRolesRequest
{
    public List<GapAnalysisImpactedRole> ImpactedRoles { get; set; } = [];
}

public sealed class ReviewProjectRoleImpactRequest
{
    public string? Notes { get; set; }
}

public sealed class ProjectRoleImpactResponse
{
    public Guid ProjectRoleImpactId { get; set; }
    public Guid ProjectActionItemGapAnalysisId { get; set; }
    public Guid? JobRoleId { get; set; }
    public string RoleName { get; set; } = null!;
    public string ImpactSummary { get; set; } = null!;
    public List<string> RelatedChangeTopics { get; set; } = [];
    public string WhyItMatters { get; set; } = null!;
    public int NewStepsCount { get; set; }
    public int ModifiedStepsCount { get; set; }
    public string StatusCode { get; set; } = null!;
    public Guid? ConsolidatedByPersonId { get; set; }
    public string? ConsolidatedByPersonName { get; set; }
    public DateTime? ConsolidatedAtUtc { get; set; }
    public Guid? ValidatedByPersonId { get; set; }
    public string? ValidatedByPersonName { get; set; }
    public DateTime? ValidatedAtUtc { get; set; }
    public string? ValidationNotes { get; set; }
    public Guid? ApprovedByPersonId { get; set; }
    public string? ApprovedByPersonName { get; set; }
    public DateTime? ApprovedAtUtc { get; set; }
    public string? ApprovalNotes { get; set; }
}

/// <summary>Response for the Gap Analysis endpoints — the generic "before vs.
/// after" comparison for one Project Action Item.</summary>
public sealed class GapAnalysisResponse
{
    public Guid ProjectActionItemGapAnalysisId { get; set; }

    public Guid ProjectActionItemId { get; set; }

    public Guid BeforeArtifactId { get; set; }

    public string BeforeArtifactLabel { get; set; } = null!;

    public Guid AfterArtifactId { get; set; }

    public string AfterArtifactLabel { get; set; } = null!;

    public string SummaryText { get; set; } = null!;

    public List<GapAnalysisChange> Changes { get; set; } = [];

    public List<GapAnalysisImpactedRole> ImpactedRoles { get; set; } = [];

    /// <summary>Normalized governance rows backing the AI-suggested impacted
    /// roles. Role Cards must consume only rows whose StatusCode is Approved.</summary>
    public List<ProjectRoleImpactResponse> RoleImpacts { get; set; } = [];

    public DateTime GeneratedAtUtc { get; set; }

    public Guid GeneratedByPersonId { get; set; }

    public string? GeneratedByName { get; set; }
}
