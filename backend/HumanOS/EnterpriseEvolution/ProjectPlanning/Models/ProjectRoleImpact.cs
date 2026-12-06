using HumanOS.Models.OrgStructure;
using HumanOS.Models.People;

namespace HumanOS.EnterpriseEvolution.ProjectPlanning.Models;

/// <summary>
/// Reviewable, normalized impact for one Job Role produced from a Gap Analysis.
/// The JSON payload on the analysis remains the AI-generated diagnostic snapshot;
/// this row is the governance bridge consumed by Role Cards.
/// </summary>
public sealed class ProjectRoleImpact
{
    public Guid ProjectRoleImpactId { get; set; }

    public Guid TenantId { get; set; }

    public Guid ProjectActionItemGapAnalysisId { get; set; }

    public Guid? JobRoleId { get; set; }

    public string RoleName { get; set; } = null!;

    public string ImpactSummary { get; set; } = null!;

    public string RelatedChangeTopicsJson { get; set; } = "[]";

    public string WhyItMatters { get; set; } = null!;

    public int NewStepsCount { get; set; }

    public int ModifiedStepsCount { get; set; }

    public string StatusCode { get; set; } = ProjectRoleImpactStatusCode.Proposed;

    public Guid? ConsolidatedByPersonId { get; set; }

    public DateTime? ConsolidatedAtUtc { get; set; }

    public Guid? ValidatedByPersonId { get; set; }

    public DateTime? ValidatedAtUtc { get; set; }

    public string? ValidationNotes { get; set; }

    public Guid? ApprovedByPersonId { get; set; }

    public DateTime? ApprovedAtUtc { get; set; }

    public string? ApprovalNotes { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public Guid CreatedByPersonId { get; set; }

    public DateTime UpdatedAtUtc { get; set; }

    public Guid UpdatedByPersonId { get; set; }

    public ProjectActionItemGapAnalysis GapAnalysis { get; set; } = null!;

    public JobRole? JobRole { get; set; }

    public Person CreatedByPerson { get; set; } = null!;

    public Person UpdatedByPerson { get; set; } = null!;

    public Person? ConsolidatedByPerson { get; set; }

    public Person? ValidatedByPerson { get; set; }

    public Person? ApprovedByPerson { get; set; }
}

public static class ProjectRoleImpactStatusCode
{
    public const string Proposed = "Proposed";
    public const string UnderReview = "UnderReview";
    public const string Validated = "Validated";
    public const string Approved = "Approved";
    public const string Rejected = "Rejected";

    public static readonly string[] All = [Proposed, UnderReview, Validated, Approved, Rejected];
}
