namespace HumanOS.Contracts.EnterpriseEvolution;

/// <summary>Body for PUT /enterprise-evolution/initiatives/{initiativeId}/narrative-draft.
/// Creates the initiative's v1 narrative draft if none exists yet, or updates the
/// existing DRAFT version in place (MVP Workflow Step 2: "Create draft narrative").
/// Submitting for review / approval are separate, later endpoints — not part of MVP
/// wizard Step 2.</summary>
public sealed class SaveChangeNarrativeVersionRequest
{
    /// <summary>What is changing. 20-2,000 characters.</summary>
    public string ChangeStatement { get; set; } = null!;

    /// <summary>What explicitly remains unchanged.</summary>
    public string? NotChangingStatement { get; set; }

    /// <summary>Rationale and urgency. 20-2,000 characters.</summary>
    public string WhyNow { get; set; } = null!;

    /// <summary>Current problem or opportunity creating urgency.</summary>
    public string ProblemOpportunity { get; set; } = null!;

    /// <summary>Approved core person-facing wording.</summary>
    public string? AudienceMessage { get; set; }

    /// <summary>JSON array of strings.</summary>
    public string? AssumptionsJson { get; set; }

    /// <summary>JSON array of strings.</summary>
    public string? ConstraintsJson { get; set; }

    /// <summary>JSON array of open questions (owner, due date, status).</summary>
    public string? OpenQuestionsJson { get; set; }

    /// <summary>FK to ref.InformationConfidenceType. Defaults to PRELIMINARY when omitted.</summary>
    public short? InformationConfidenceTypeId { get; set; }
}
