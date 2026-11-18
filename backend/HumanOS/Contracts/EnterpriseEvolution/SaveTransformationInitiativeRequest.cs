namespace HumanOS.Contracts.EnterpriseEvolution;

/// <summary>Body for POST /tenants/{tenantId}/enterprise-evolution/initiatives
/// and PUT /enterprise-evolution/initiatives/{initiativeId}.
///
/// <see cref="InitiativeNumber"/> is generated server-side on create (format
/// TR-YYYY-NNNNN) and ignored on update. Status/lifecycle stage are also
/// system-managed (see <see cref="Services.EnterpriseEvolution.TransformationInitiativeService"/>
/// for the workflow transitions) and are not part of this request.</summary>
public sealed class SaveTransformationInitiativeRequest
{
    public string InitiativeName { get; set; } = null!;

    public string? Summary { get; set; }

    public short? PriorityTypeId { get; set; }

    /// <summary>Same-tenant Person sponsoring the change.</summary>
    public Guid? SponsorPersonId { get; set; }

    /// <summary>Same-tenant Person coordinating the change.</summary>
    public Guid? TransformationLeadPersonId { get; set; }

    /// <summary>Same-tenant Department that originated the change.</summary>
    public Guid? RequestingDepartmentId { get; set; }

    public DateOnly? ProposedStartDate { get; set; }

    public DateOnly? TargetEffectiveDate { get; set; }

    public DateOnly? BenefitRealizationDate { get; set; }

    /// <summary>FK to ref.SourceSystemType. Defaults to ENGRAMSIQ when omitted.</summary>
    public short? SourceSystemTypeId { get; set; }

    /// <summary>Required when SourceSystemTypeId refers to an external system.</summary>
    public string? SourceRecordKey { get; set; }
}
