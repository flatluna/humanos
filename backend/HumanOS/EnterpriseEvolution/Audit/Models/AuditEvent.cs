namespace HumanOS.EnterpriseEvolution.Audit.Models;

/// <summary>
/// Shared, append-only audit table for all Enterprise Evolution modules
/// ("audit.AuditEvent", Module 1 design doc). Records business operations
/// (SUBMIT/APPROVE/REJECT/SUPERSEDE, etc.), not merely raw SQL row changes.
///
/// This table is intentionally generic across every module's entities via
/// <see cref="EntityType"/>/<see cref="EntityId"/> — unlike
/// <see cref="HumanOS.EnterpriseEvolution.Evidence.Models.EvidenceItem"/>,
/// which targets 5 specific Enterprise Evolution tables, this must be able to
/// audit any entity added by any future module, so there is no database FK for
/// <see cref="EntityId"/>.
///
/// Append-only by design: no soft-delete, no "UpdatedAtUtc"/"UpdatedBy", and no
/// <c>RowVersion</c> — an audit row is written once and never changed. The
/// standard created/updated audit columns used elsewhere in this module do not
/// apply here, since this table *is* the audit trail itself; "who did it" is
/// captured instead via <see cref="ActorTenantUserPersonId"/>/<see cref="ActorOID"/>.
///
/// Doc's "ActorTenantUserId" maps to <see cref="HumanOS.Models.People.Person"/>,
/// consistent with the rest of this module.
/// </summary>
public sealed class AuditEvent
{
    public Guid AuditEventId { get; set; }

    public Guid TenantId { get; set; }

    /// <summary>Connects this event to the API request/workflow that caused it.</summary>
    public Guid CorrelationId { get; set; }

    /// <summary>One of <see cref="AuditActorType"/>.</summary>
    public string ActorType { get; set; } = null!;

    /// <summary>Human membership when applicable (null for SYSTEM/AGENT/INTEGRATION
    /// events with no human actor).</summary>
    public Guid? ActorTenantUserPersonId { get; set; }

    /// <summary>Microsoft Entra OID snapshot from the authenticated token.</summary>
    public Guid? ActorOID { get; set; }

    /// <summary>Affected business entity, e.g. "ChangeNarrativeVersion".</summary>
    public string EntityType { get; set; } = null!;

    /// <summary>Id of the affected row. Same-tenant existence is validated by the
    /// application, not a database FK, since this table is generic across every
    /// module's entities.</summary>
    public Guid EntityId { get; set; }

    /// <summary>One of <see cref="AuditOperationCode"/>.</summary>
    public string OperationCode { get; set; } = null!;

    /// <summary>JSON snapshot of relevant values before the operation.</summary>
    public string? BeforeValuesJson { get; set; }

    /// <summary>JSON snapshot of relevant values after the operation.</summary>
    public string? AfterValuesJson { get; set; }

    /// <summary>Human/business reason for the operation.</summary>
    public string? ChangeReason { get; set; }

    public DateTime OccurredAtUtc { get; set; }

    /// <summary>Optional integrity checksum of the payload.</summary>
    public string? PayloadHash { get; set; }

    /*
     * Navigation properties
     */

    public HumanOS.Models.People.Person? ActorTenantUserPerson { get; set; }
}

/// <summary>Allowed values for <see cref="AuditEvent.ActorType"/>.</summary>
public static class AuditActorType
{
    public const string User = "USER";
    public const string System = "SYSTEM";
    public const string Agent = "AGENT";
    public const string Integration = "INTEGRATION";
}

/// <summary>Allowed values for <see cref="AuditEvent.OperationCode"/>.</summary>
public static class AuditOperationCode
{
    public const string Create = "CREATE";
    public const string Update = "UPDATE";
    public const string Submit = "SUBMIT";
    public const string Approve = "APPROVE";
    public const string Reject = "REJECT";
    public const string Supersede = "SUPERSEDE";
    public const string Delete = "DELETE";
}
