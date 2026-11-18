namespace HumanOS.Contracts.EnterpriseEvolution;

/// <summary>Response for the TransformationInitiative CRUD endpoints.</summary>
public sealed class TransformationInitiativeResponse
{
    public Guid InitiativeId { get; set; }

    public Guid TenantId { get; set; }

    public string InitiativeNumber { get; set; } = null!;

    public string InitiativeName { get; set; } = null!;

    public string? Summary { get; set; }

    public short StatusTypeId { get; set; }

    public string StatusCode { get; set; } = null!;

    public string StatusName { get; set; } = null!;

    public short LifecycleStageTypeId { get; set; }

    public string LifecycleStageCode { get; set; } = null!;

    public string LifecycleStageName { get; set; } = null!;

    public short? PriorityTypeId { get; set; }

    public string? PriorityCode { get; set; }

    public Guid? SponsorPersonId { get; set; }

    public string? SponsorDisplayName { get; set; }

    public Guid? TransformationLeadPersonId { get; set; }

    public string? TransformationLeadDisplayName { get; set; }

    public Guid? RequestingDepartmentId { get; set; }

    public string? RequestingDepartmentName { get; set; }

    public DateOnly? ProposedStartDate { get; set; }

    public DateOnly? TargetEffectiveDate { get; set; }

    public DateOnly? BenefitRealizationDate { get; set; }

    public short SourceSystemTypeId { get; set; }

    public string? SourceRecordKey { get; set; }

    public Guid? CurrentDraftNarrativeVersionId { get; set; }

    public Guid? CurrentApprovedNarrativeVersionId { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public DateTime UpdatedAtUtc { get; set; }
}
