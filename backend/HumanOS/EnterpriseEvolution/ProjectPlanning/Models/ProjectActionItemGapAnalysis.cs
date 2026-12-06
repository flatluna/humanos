using HumanOS.Models.People;

namespace HumanOS.EnterpriseEvolution.ProjectPlanning.Models;

/// <summary>
/// AI-generated "before vs. after" comparison between two already-uploaded
/// <see cref="ProjectMilestoneArtifact"/> rows (e.g. the original process
/// document vs. the newly drafted one) for one <see cref="ProjectActionItem"/>.
/// Generic across every step/phase — never tied to a specific artifact type.
/// Captures exactly what changed (added/removed/modified) and which Job Roles
/// are impacted by those changes, so the Gap Analysis can be reviewed before
/// the Capability is built. Regenerating replaces the previous non-deleted row
/// for the same action item — only the latest analysis is kept "active", but
/// older ones are soft-deleted rather than hard-deleted for traceability.
/// </summary>
public sealed class ProjectActionItemGapAnalysis
{
    public Guid ProjectActionItemGapAnalysisId { get; set; }

    public Guid TenantId { get; set; }

    public Guid ProjectActionItemId { get; set; }

    public Guid BeforeArtifactId { get; set; }

    public Guid AfterArtifactId { get; set; }

    /// <summary>Short executive summary of the overall gap between the two
    /// documents, written by the agent.</summary>
    public string SummaryText { get; set; } = null!;

    /// <summary>Serialized JSON array of
    /// <see cref="HumanOS.Contracts.EnterpriseEvolution.GapAnalysisChange"/> —
    /// the per-topic added/removed/modified/unchanged breakdown.</summary>
    public string ChangesJson { get; set; } = null!;

    /// <summary>Serialized JSON array of
    /// <see cref="HumanOS.Contracts.EnterpriseEvolution.GapAnalysisImpactedRole"/> —
    /// the Job Roles the agent determined are impacted by the detected changes.
    /// User-editable after generation (people can add/remove rows here).</summary>
    public string ImpactedRolesJson { get; set; } = null!;

    public DateTime GeneratedAtUtc { get; set; }

    public Guid GeneratedByPersonId { get; set; }

    public bool IsDeleted { get; set; }

    public DateTime? DeletedAtUtc { get; set; }

    public Guid? DeletedByPersonId { get; set; }

    /*
     * Navigation properties
     */

    public ProjectActionItem ProjectActionItem { get; set; } = null!;

    public ProjectMilestoneArtifact BeforeArtifact { get; set; } = null!;

    public ProjectMilestoneArtifact AfterArtifact { get; set; } = null!;

    public Person GeneratedByPerson { get; set; } = null!;

    public Person? DeletedByPerson { get; set; }
}
