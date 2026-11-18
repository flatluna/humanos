namespace HumanOS.EnterpriseEvolution.Transformation.Models;

/// <summary>
/// Global reference table (schema "ref") for <see cref="TransformationInitiative.StatusTypeId"/>.
/// Administrative status of a transformation initiative ("What is the
/// administrative condition of the initiative?") — deliberately separate
/// from <see cref="TransformationLifecycleStageType"/> ("At which stage of
/// the change lifecycle is the initiative?"). See the
/// ref.TransformationStatusType design doc, Nov 2026.
///
/// Transition validity (e.g. DRAFT → SPONSORSHIP_REVIEW but not directly to
/// CLOSED) is intentionally NOT encoded here — it belongs to a future
/// ref.TransformationStatusTransition table.
/// </summary>
public sealed class TransformationStatusType
{
    public short TransformationStatusTypeId { get; set; }

    /// <summary>Stable code for APIs, rules, and reports. Uppercase A-Z,
    /// digits, and underscore only (e.g. SPONSORSHIP_REVIEW).</summary>
    public string Code { get; set; } = null!;

    public string Name { get; set; } = null!;

    public string? Description { get; set; }

    /// <summary>Default display order. Unique for active values in this table.</summary>
    public short SortOrder { get; set; }

    /// <summary>Allows the status to be selected in new operations.
    /// Deactivating a status does not change existing initiatives that
    /// already use it; it only prevents new assignments.</summary>
    public bool IsActive { get; set; } = true;

    /// <summary>Whether the value is managed by the platform. System values
    /// cannot be deleted from the UI.</summary>
    public bool IsSystem { get; set; } = true;

    /// <summary>The default status assigned when an initiative is created.
    /// Exactly one active status must have this set to true.</summary>
    public bool IsInitial { get; set; }

    /// <summary>The status closes the administrative lifecycle (e.g. CLOSED,
    /// CANCELLED). Mutually exclusive with <see cref="IsInitial"/>.</summary>
    public bool IsTerminal { get; set; }

    /// <summary>Entering this status requires a non-empty reason (max 1,000
    /// characters), enforced by the application/transition layer.</summary>
    public bool RequiresReason { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    /// <summary>OID of the administrator or process that created the value.
    /// Null for the initial system seed; required for later administrative values.</summary>
    public Guid? CreatedByOID { get; set; }

    public DateTime UpdatedAtUtc { get; set; }

    /// <summary>OID of the most recent administrator to modify the value.</summary>
    public Guid? UpdatedByOID { get; set; }

    /// <summary>Optimistic concurrency token.</summary>
    public byte[] RowVersion { get; set; } = null!;

    /*
     * Navigation properties
     */

    public ICollection<TransformationInitiative> Initiatives { get; set; } = [];
}

/// <summary>Seeded <see cref="TransformationStatusType"/> codes (section 3.1).</summary>
public static class TransformationStatusTypeCode
{
    public const string Draft = "DRAFT";
    public const string SponsorshipReview = "SPONSORSHIP_REVIEW";
    public const string DiscoveryAuthorized = "DISCOVERY_AUTHORIZED";
    public const string Active = "ACTIVE";
    public const string OnHold = "ON_HOLD";
    public const string Closed = "CLOSED";
    public const string Cancelled = "CANCELLED";
}
