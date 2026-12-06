using HumanOS.Models.People;

namespace HumanOS.EnterpriseEvolution.ProjectPlanning.Models;

/// <summary>
/// One evidence file ("artifact") attached to a <see cref="ProjectMilestone"/> —
/// e.g. the updated process PDF from the Design step, or a configuration
/// screenshot from the Develop step. Deliberately a list rather than a single
/// milestone-level document: different steps of the same milestone can each
/// produce their own, differently-typed evidence (a process document, a
/// screenshot, a published manual, etc.), and all of it must stay visible
/// across every step. Nothing is replaced in place — a new upload is a new row;
/// removing one only soft-deletes it. The full, non-deleted list is the
/// evidence basis used to create the Capability at the end of the milestone's
/// execution.
/// </summary>
public sealed class ProjectMilestoneArtifact
{
    public Guid ProjectMilestoneArtifactId { get; set; }

    public Guid TenantId { get; set; }

    public Guid ProjectMilestoneId { get; set; }

    /// <summary>Short, human label describing what this file is (e.g. "Diseño
    /// actualizado", "Captura configuración SAP") — required so the list is
    /// scannable without opening every file.</summary>
    public string Label { get; set; } = null!;

    /// <summary>ProcessDocument | SystemChangeEvidence | RoleDescription |
    /// OrgChart | PolicyDocument | Other — what KIND of evidence this file is.</summary>
    public string ArtifactTypeCode { get; set; } = null!;

    /// <summary>Full free-text description of exactly what the file contains
    /// (e.g. "Proceso de onboarding comercial actualizado con los nuevos
    /// checkpoints y handoffs de manager") — required so reviewers never have to
    /// open the file just to know what it is.</summary>
    public string Description { get; set; } = null!;

    public string FileName { get; set; } = null!;

    public string ContentType { get; set; } = null!;

    public string StoragePath { get; set; } = null!;

    public Guid UploadedByPersonId { get; set; }

    public DateTime UploadedAtUtc { get; set; }

    public bool IsDeleted { get; set; }

    public DateTime? DeletedAtUtc { get; set; }

    public Guid? DeletedByPersonId { get; set; }

    /*
     * Navigation properties
     */

    public ProjectMilestone ProjectMilestone { get; set; } = null!;

    public Person UploadedByPerson { get; set; } = null!;

    public Person? DeletedByPerson { get; set; }
}

/// <summary>Allowed values for <see cref="ProjectMilestoneArtifact.ArtifactTypeCode"/>.</summary>
public static class ProjectMilestoneArtifactTypeCode
{
    public const string ProcessDocument = "ProcessDocument";
    public const string SystemChangeEvidence = "SystemChangeEvidence";
    public const string RoleDescription = "RoleDescription";
    public const string OrgChart = "OrgChart";
    public const string PolicyDocument = "PolicyDocument";
    public const string Other = "Other";

    public static readonly string[] All =
    {
        ProcessDocument, SystemChangeEvidence, RoleDescription, OrgChart, PolicyDocument, Other,
    };
}
