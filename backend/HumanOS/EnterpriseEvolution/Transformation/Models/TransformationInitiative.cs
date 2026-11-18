using HumanOS.EnterpriseEvolution.ChangeNarrative.Models;
using HumanOS.EnterpriseEvolution.Evidence.Models;
using HumanOS.Models.OrgStructure;
using HumanOS.Models.People;
using HumanOS.Models.Tenancy;

namespace HumanOS.EnterpriseEvolution.Transformation.Models;

/// <summary>
/// An Enterprise Evolution change/transformation initiative ("el cambio") —
/// Paso 1 of the Behavior Adoption Platform (Describe the World: Project &amp;
/// Portfolio). See Enterprise Evolution data dictionary, section 2.
///
/// Notes vs. the original dictionary draft (outdated taxonomy / non-existent
/// tables):
/// - There is no separate "Employee" entity in HumanOS — <see cref="Person"/>
///   is both the tenant member and the org-chart person, so Sponsor/Lead/
///   CreatedBy/UpdatedBy/DeletedBy all reference <see cref="Person"/>.
/// - There is no "TenantUser" table; tenant membership already lives on
///   <see cref="Person"/> (TenantId + AzureOid), so CreatedByOID/UpdatedByOID
///   are not duplicated here.
/// - There is no separate "Organization" table — HumanOS models the whole
///   org chart as a single self-referencing <see cref="Department"/> tree,
///   so RequestingOrganizationId was dropped in favor of just
///   <see cref="RequestingDepartmentId"/>.
/// </summary>
public sealed class TransformationInitiative
{
    public Guid InitiativeId { get; set; }

    public Guid TenantId { get; set; }

    /// <summary>Human-readable number, unique per tenant. Recommended format TR-YYYY-NNNNN.</summary>
    public string InitiativeNumber { get; set; } = null!;

    public string InitiativeName { get; set; } = null!;

    public string? Summary { get; set; }

    /// <summary>FK to ref.TransformationStatusType. Initial: Draft.</summary>
    public short StatusTypeId { get; set; }

    /// <summary>FK to ref.TransformationLifecycleStageType. Initial: Initiate.</summary>
    public short LifecycleStageTypeId { get; set; }

    /// <summary>FK to ref.PriorityType.</summary>
    public short? PriorityTypeId { get; set; }

    /// <summary>Person sponsoring the change. Required (by the application layer)
    /// before the initiative can be submitted for approval.</summary>
    public Guid? SponsorPersonId { get; set; }

    /// <summary>Person coordinating the change. Required before Discovery.</summary>
    public Guid? TransformationLeadPersonId { get; set; }

    /// <summary>Department that originated the change (same tenant).</summary>
    public Guid? RequestingDepartmentId { get; set; }

    public DateOnly? ProposedStartDate { get; set; }

    public DateOnly? TargetEffectiveDate { get; set; }

    public DateOnly? BenefitRealizationDate { get; set; }

    /// <summary>FK to ref.SourceSystemType.</summary>
    public short SourceSystemTypeId { get; set; }

    /// <summary>Identifier in the source system. Required when the source is external.</summary>
    public string? SourceRecordKey { get; set; }

    /// <summary>Current editable narrative version (same initiative/tenant). Nullable
    /// self-referencing-style FK to <see cref="ChangeNarrativeVersion"/> — the version
    /// itself points back to this initiative via <see cref="ChangeNarrativeVersion.InitiativeId"/>.</summary>
    public Guid? CurrentDraftNarrativeVersionId { get; set; }

    /// <summary>Current APPROVED narrative version (same initiative/tenant). Null until
    /// a version reaches StatusTypeId = APPROVED.</summary>
    public Guid? CurrentApprovedNarrativeVersionId { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public Guid CreatedByPersonId { get; set; }

    public DateTime UpdatedAtUtc { get; set; }

    public Guid UpdatedByPersonId { get; set; }

    /// <summary>Connects API, audit, and events for the same operation/flow.</summary>
    public Guid CorrelationId { get; set; }

    public bool IsDeleted { get; set; }

    public DateTime? DeletedAtUtc { get; set; }

    public Guid? DeletedByPersonId { get; set; }

    /// <summary>Optimistic concurrency token.</summary>
    public byte[] RowVersion { get; set; } = null!;

    /*
     * Navigation properties
     */

    public Tenant Tenant { get; set; } = null!;

    public TransformationStatusType StatusType { get; set; } = null!;

    public TransformationLifecycleStageType LifecycleStageType { get; set; } = null!;

    public PriorityType? PriorityType { get; set; }

    public Person? SponsorPerson { get; set; }

    public Person? TransformationLeadPerson { get; set; }

    public Department? RequestingDepartment { get; set; }

    public SourceSystemType SourceSystemType { get; set; } = null!;

    public ChangeNarrativeVersion? CurrentDraftNarrativeVersion { get; set; }

    public ChangeNarrativeVersion? CurrentApprovedNarrativeVersion { get; set; }

    public Person CreatedByPerson { get; set; } = null!;

    public Person UpdatedByPerson { get; set; } = null!;

    public Person? DeletedByPerson { get; set; }

    public ICollection<ChangeNarrativeVersion> NarrativeVersions { get; set; } = [];

    public ICollection<EvidenceItem> EvidenceItems { get; set; } = [];

    public ICollection<ChangeSponsor> ChangeSponsors { get; set; } = [];
}
