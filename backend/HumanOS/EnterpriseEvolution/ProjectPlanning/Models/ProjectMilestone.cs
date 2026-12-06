using HumanOS.EnterpriseEvolution.Transformation.Models;
using HumanOS.Models.People;

namespace HumanOS.EnterpriseEvolution.ProjectPlanning.Models;

/// <summary>
/// One phase, release, or go-live point on an initiative's Project Plan timeline
/// ("cm.ProjectMilestone"). The Project Plan establishes WHEN the change is
/// delivered; Change Management, Culture, and Adoption activities are organized
/// against these milestones — this table never duplicates narrative, behavior, or
/// culture data, only the timeline itself.
/// </summary>
public sealed class ProjectMilestone
{
    public Guid ProjectMilestoneId { get; set; }

    public Guid TenantId { get; set; }

    public Guid InitiativeId { get; set; }

    public string Name { get; set; } = null!;

    /// <summary>Display/timeline order, 10/20/30... so rows can be inserted between
    /// existing ones without renumbering everything.</summary>
    public int SequenceOrder { get; set; }

    /// <summary>Null when not yet known — the agent never invents a date; the
    /// milestone (and anything depending on it) simply stays Draft.</summary>
    public DateOnly? TargetDate { get; set; }

    public Guid? OwnerPersonId { get; set; }

    public bool IsGoLive { get; set; }

    public string? WhatWillBeDelivered { get; set; }

    public string? WhoWillBeImpacted { get; set; }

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

    public TransformationInitiative Initiative { get; set; } = null!;

    public Person? OwnerPerson { get; set; }

    public Person CreatedByPerson { get; set; } = null!;

    public Person UpdatedByPerson { get; set; } = null!;

    public Person? DeletedByPerson { get; set; }

    public ICollection<ProjectActionItem> ActionItems { get; set; } = [];

    /// <summary>The milestone's accumulated "artifacts" — evidence files (process
    /// PDFs, screenshots, etc.) added from any unlocked step. Never replaced in
    /// place; each upload is its own row so a step-1 design doc and a step-2
    /// configuration screenshot can coexist. This full list is the evidence basis
    /// used to create the Capability at the end of the milestone's execution.</summary>
    public ICollection<ProjectMilestoneArtifact> Artifacts { get; set; } = [];
}
