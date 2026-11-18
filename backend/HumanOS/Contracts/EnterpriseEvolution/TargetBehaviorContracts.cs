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

    public string? ExpectedOutput { get; set; }

    public string? StandardStatement { get; set; }

    public string? AntiBehaviorStatement { get; set; }

    public string EvidenceRule { get; set; } = null!;

    public byte? RequiredProficiencyLevel { get; set; }

    public short? ContributorRoleTypeId { get; set; }

    public string? ContributorRoleTypeCode { get; set; }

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

    public string? ExpectedOutput { get; set; }

    public string? StandardStatement { get; set; }

    public string? AntiBehaviorStatement { get; set; }

    public string EvidenceRule { get; set; } = null!;

    /// <summary>1-5.</summary>
    public byte? RequiredProficiencyLevel { get; set; }

    /// <summary>FK to ref.ChangeRoleType. BPMN swimlane role of whoever defined this behavior.</summary>
    public short? ContributorRoleTypeId { get; set; }
}
