namespace HumanOS.EnterpriseEvolution.Evidence.Models;

/// <summary>
/// Catalogs a source artifact and directly links it to one primary MVP target
/// ("evidence.EvidenceItem", Module 1 design doc). The file itself remains in
/// Azure Blob/Data Lake or its authoritative system; only <see cref="BlobUri"/>
/// and metadata are stored here.
///
/// MVP limitation (by design, per doc): one EvidenceItem points to one primary
/// target via <see cref="TargetEntityType"/>/<see cref="TargetEntityId"/>. A
/// future EvidenceLink table will allow many-to-many links without changing
/// artifact identity. Because the target can be any of five different tables,
/// there is no database-level FK for <see cref="TargetEntityId"/> — same-tenant
/// existence must be validated by the application.
///
/// Doc's "ValidatedByTenantUserId" maps to <see cref="HumanOS.Models.People.Person"/>,
/// consistent with the rest of this module.
/// </summary>
public sealed class EvidenceItem
{
    public Guid EvidenceItemId { get; set; }

    public Guid TenantId { get; set; }

    /// <summary>Root change this evidence belongs to.</summary>
    public Guid InitiativeId { get; set; }

    /// <summary>One of <see cref="EvidenceTargetEntityType"/>.</summary>
    public string TargetEntityType { get; set; } = null!;

    /// <summary>Id of the row identified by <see cref="TargetEntityType"/>.
    /// Same-tenant existence is validated by the application, not a database FK,
    /// since the target can be any of five different tables.</summary>
    public Guid TargetEntityId { get; set; }

    public short EvidenceTypeId { get; set; }

    /// <summary>Readable title.</summary>
    public string Title { get; set; } = null!;

    /// <summary>Purpose and context.</summary>
    public string? Description { get; set; }

    public short SourceSystemTypeId { get; set; }

    /// <summary>External or SQL key.</summary>
    public string? SourceRecordKey { get; set; }

    /// <summary>Artifact location in Azure Blob/Data Lake.</summary>
    public string? BlobUri { get; set; }

    /// <summary>Checksum of the artifact content.</summary>
    public string? ContentHash { get; set; }

    public DateTime CapturedAtUtc { get; set; }

    /// <summary>FK to ref.ChangeRoleType. BPMN swimlane role of the contributor who
    /// captured this evidence. Null when not yet known.</summary>
    public short? ContributorRoleTypeId { get; set; }

    public bool IsValidated { get; set; }

    /// <summary>Required when <see cref="IsValidated"/> is true.</summary>
    public Guid? ValidatedByPersonId { get; set; }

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

    public HumanOS.EnterpriseEvolution.Transformation.Models.TransformationInitiative Initiative { get; set; } = null!;

    public EvidenceType EvidenceType { get; set; } = null!;

    public HumanOS.EnterpriseEvolution.Transformation.Models.SourceSystemType SourceSystemType { get; set; } = null!;

    public HumanOS.EnterpriseEvolution.ChangeNarrative.Models.ChangeRoleType? ContributorRoleType { get; set; }

    public HumanOS.Models.People.Person? ValidatedByPerson { get; set; }

    public HumanOS.Models.People.Person CreatedByPerson { get; set; } = null!;

    public HumanOS.Models.People.Person UpdatedByPerson { get; set; } = null!;

    public HumanOS.Models.People.Person? DeletedByPerson { get; set; }
}

/// <summary>Allowed values for <see cref="EvidenceItem.TargetEntityType"/>.</summary>
public static class EvidenceTargetEntityType
{
    public const string NarrativeVersion = "NARRATIVE_VERSION";
    public const string Scope = "SCOPE";
    public const string Behavior = "BEHAVIOR";
    public const string OutcomeMetric = "OUTCOME_METRIC";
    public const string Decision = "DECISION";
}
