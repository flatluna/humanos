namespace HumanOS.Contracts.EnterpriseEvolution;

/// <summary>Response for the ChangeNarrativeVersion draft CRUD endpoints.</summary>
public sealed class ChangeNarrativeVersionResponse
{
    public Guid ChangeNarrativeVersionId { get; set; }

    public Guid TenantId { get; set; }

    public Guid InitiativeId { get; set; }

    public int VersionNumber { get; set; }

    public short StatusTypeId { get; set; }

    public string StatusCode { get; set; } = null!;

    public string StatusName { get; set; } = null!;

    public string ChangeStatement { get; set; } = null!;

    public string? NotChangingStatement { get; set; }

    public string WhyNow { get; set; } = null!;

    public string ProblemOpportunity { get; set; } = null!;

    public string? AudienceMessage { get; set; }

    public string? AssumptionsJson { get; set; }

    public string? ConstraintsJson { get; set; }

    public string? OpenQuestionsJson { get; set; }

    public short InformationConfidenceTypeId { get; set; }

    public string InformationConfidenceCode { get; set; } = null!;

    public DateTime CreatedAtUtc { get; set; }

    public DateTime UpdatedAtUtc { get; set; }
}
