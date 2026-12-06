using HumanOS.EnterpriseEvolution.ChangeNarrative.Models;

namespace HumanOS.EnterpriseEvolution.Organization.Models;

/// <summary>
/// One assigned person's completion state for one <see cref="TargetBehavior"/>
/// (and the Engram it links to) on their Role Card. Kept separate from
/// <see cref="RoleCardPersonAssignment"/> — the assignment row is "this person
/// occupies this role"; this row is "this person has/hasn't closed this one
/// behavior gap" — so progress can change per-behavior without touching, or
/// locking, the assignment itself, and so a card can gain/lose behaviors over
/// time without a schema change here.
/// </summary>
public sealed class RoleCardPersonProgress
{
    public Guid RoleCardPersonProgressId { get; set; }

    public Guid RoleCardPersonAssignmentId { get; set; }

    public Guid TargetBehaviorId { get; set; }

    /// <summary>NotStarted, InProgress, Completed — see
    /// <see cref="RoleCardPersonProgressStatus"/>.</summary>
    public string Status { get; set; } = RoleCardPersonProgressStatus.NotStarted;

    public DateTime? CompletedAtUtc { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    /// <summary>Optimistic concurrency token.</summary>
    public byte[] RowVersion { get; set; } = null!;

    /*
     * Navigation properties
     */

    public RoleCardPersonAssignment RoleCardPersonAssignment { get; set; } = null!;

    public TargetBehavior TargetBehavior { get; set; } = null!;
}
