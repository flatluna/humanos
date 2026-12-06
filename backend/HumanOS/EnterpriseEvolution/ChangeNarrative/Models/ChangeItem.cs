using HumanOS.Models.People;

namespace HumanOS.EnterpriseEvolution.ChangeNarrative.Models;

/// <summary>
/// One discrete change originated by an approved Change Narrative
/// ("cm.ChangeItem"). A single Narrative can originate several changes of
/// different natures at once (e.g. two Processes change AND five
/// Applications change AND one Job role's responsibilities change) — this is
/// the traceability anchor that lets the platform say "this Role/Department/
/// Application/Success Metric exists in scope BECAUSE of this specific
/// change", independent of whether a Process is involved at all (a change
/// can be purely a Job role/Mindset/Reporting/Performance review/Compensation
/// update with no process or application impact).
///
/// <see cref="ChangeScope"/> and <see cref="OutcomeMetric"/> rows may
/// optionally carry a <c>ChangeItemId</c> back-reference to say which
/// Change(s) they stem from; a Scope/Metric row with no ChangeItemId is
/// simply not yet attributed to a specific change (legacy/manually-added
/// rows keep working unchanged).
/// </summary>
public sealed class ChangeItem
{
    public Guid ChangeItemId { get; set; }

    public Guid TenantId { get; set; }

    /// <summary>Parent narrative version this change was discovered from/belongs to.</summary>
    public Guid NarrativeVersionId { get; set; }

    /// <summary>What kind of change this is — see <see cref="ChangeItemTypeCode"/>.
    /// Plain code column (not a ref-table FK) to keep this lightweight, matching
    /// the free-text "Code" columns used elsewhere (e.g. TargetBehavior.BehaviorCode).</summary>
    public string ChangeTypeCode { get; set; } = null!;

    /// <summary>Short title, e.g. "Onboarding moves to role-based pathways".
    /// 1-200 characters.</summary>
    public string Title { get; set; } = null!;

    /// <summary>Business explanation of what changes and why, grounded in the
    /// Change Narrative. 1-2,000 characters.</summary>
    public string ReasonStatement { get; set; } = null!;

    /// <summary>Draft (AI-suggested, not yet reviewed) or Confirmed (human
    /// reviewed/approved this change exists) — see <see cref="ChangeItemStatusCode"/>.</summary>
    public string StatusCode { get; set; } = ChangeItemStatusCode.Draft;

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

    public Person CreatedByPerson { get; set; } = null!;

    public Person UpdatedByPerson { get; set; } = null!;

    public Person? DeletedByPerson { get; set; }
}

/// <summary>Seeded <see cref="ChangeItem.ChangeTypeCode"/> codes — mirrors the
/// "Tipo de cambio" taxonomy used across the Enterprise Evolution wizard.</summary>
public static class ChangeItemTypeCode
{
    public const string Process = "PROCESS";
    public const string Application = "APPLICATION";
    public const string Tool = "TOOL";
    public const string JobRole = "JOB_ROLE";
    public const string Behavior = "BEHAVIOR";
    public const string Mindset = "MINDSET";
    public const string Reporting = "REPORTING";
    public const string PerformanceReview = "PERFORMANCE_REVIEW";
    public const string Compensation = "COMPENSATION";
    public const string Location = "LOCATION";
}

/// <summary>Seeded <see cref="ChangeItem.StatusCode"/> codes.</summary>
public static class ChangeItemStatusCode
{
    /// <summary>AI-suggested, not yet reviewed by a human.</summary>
    public const string Draft = "DRAFT";

    /// <summary>Human reviewed and confirmed this change is real/in scope.</summary>
    public const string Confirmed = "CONFIRMED";

    /// <summary>Human reviewed and rejected this suggested change.</summary>
    public const string Rejected = "REJECTED";
}
