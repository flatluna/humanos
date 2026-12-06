using HumanOS.Models.People;

namespace HumanOS.EnterpriseEvolution.Organization.Models;

/// <summary>
/// Links one Person to the <see cref="RoleCard"/> they are assessed against.
/// Carries <see cref="TenureStartUtc"/> because tenure, combined with the
/// person's Today behaviors that are <see cref="RoleCardBehavior.IsLeftBehind"/>
/// and their Motivation Questionnaire I1 (meaningfulness) score, is what the
/// identity flag ("not a skills gap — a loss of standing") is computed from.
/// The flag itself is never stored here: it is derived at read time in service
/// code so it never goes stale as I1 answers change.
/// </summary>
public sealed class RoleCardPersonAssignment
{
    public Guid RoleCardPersonAssignmentId { get; set; }

    public Guid RoleCardId { get; set; }

    public Guid PersonId { get; set; }

    /// <summary>When this person started performing the Today side of this role
    /// (not necessarily their hire date — e.g. an internal transfer). Core
    /// <see cref="Person"/> has no tenure/hire-date field, so this is tracked
    /// here rather than on the shared People domain.</summary>
    public DateTime TenureStartUtc { get; set; }

    /// <summary>When this assignment stopped being current (reassigned, left the
    /// role). Null while active.</summary>
    public DateTime? EndedAtUtc { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; }

    public Guid? CreatedByPersonId { get; set; }

    public DateTime UpdatedAt { get; set; }

    /// <summary>Optimistic concurrency token.</summary>
    public byte[] RowVersion { get; set; } = null!;

    /*
     * Navigation properties
     */

    public RoleCard RoleCard { get; set; } = null!;

    public Person Person { get; set; } = null!;

    public Person? CreatedByPerson { get; set; }
}
