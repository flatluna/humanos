using HumanOS.EnterpriseEvolution.Organization.Models;
using HumanOS.EnterpriseEvolution.Transformation.Models;
using HumanOS.Models.People;

namespace HumanOS.EnterpriseEvolution.Motivation.Models;

public sealed class RoleMotivationQuestionnaire
{
    public Guid QuestionnaireId { get; set; }
    public Guid TenantId { get; set; }
    public Guid InitiativeId { get; set; }
    public Guid RoleCardId { get; set; }
    public int RoleCardVersion { get; set; }
    public string Status { get; set; } = RoleMotivationQuestionnaireStatus.Draft;
    public int TemplateVersion { get; set; } = 1;
    public string LanguageCode { get; set; } = "en";
    public string ContextJson { get; set; } = "{}";
    public string QuestionnaireJson { get; set; } = "{}";
    public DateTime GeneratedAtUtc { get; set; }
    public Guid GeneratedByPersonId { get; set; }
    public DateTime? ApprovedAtUtc { get; set; }
    public Guid? ApprovedByPersonId { get; set; }
    public string? ApprovalNotes { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }

    public TransformationInitiative Initiative { get; set; } = null!;
    public RoleCard RoleCard { get; set; } = null!;
    public Person GeneratedByPerson { get; set; } = null!;
    public Person? ApprovedByPerson { get; set; }
}

public static class RoleMotivationQuestionnaireStatus
{
    public const string Draft = "Draft";
    public const string Approved = "Approved";
    public const string Retired = "Retired";
}
