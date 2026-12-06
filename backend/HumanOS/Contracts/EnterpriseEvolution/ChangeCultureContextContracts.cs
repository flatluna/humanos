namespace HumanOS.Contracts.EnterpriseEvolution;

/// <summary>Response row for a cm.ChangeCultureContext — a Culture Library principle
/// contextualized for one change initiative's current draft narrative version.</summary>
public sealed class ChangeCultureContextResponse
{
    public Guid ChangeCultureContextId { get; set; }

    public Guid TenantId { get; set; }

    public Guid NarrativeVersionId { get; set; }

    public Guid CulturePrincipleId { get; set; }

    public string PrincipleCode { get; set; } = null!;

    public string PrincipleNameEn { get; set; } = null!;

    public string? PrincipleNameEs { get; set; }

    public string PrincipleStatus { get; set; } = null!;

    /// <summary>Enabler | Friction | Both.</summary>
    public string Influence { get; set; } = null!;

    public string ChangeImpactSummary { get; set; } = null!;

    public DateTime CreatedAtUtc { get; set; }

    public DateTime UpdatedAtUtc { get; set; }
}

/// <summary>Body for POST (create) and PUT (update) .../culture-context. One row per
/// Culture Library principle per narrative version.</summary>
public sealed class SaveChangeCultureContextRequest
{
    /// <summary>Required on create; ignored on update (the link cannot be repointed to a
    /// different principle — delete and re-create instead).</summary>
    public Guid? CulturePrincipleId { get; set; }

    /// <summary>Enabler | Friction | Both.</summary>
    public string Influence { get; set; } = null!;

    public string ChangeImpactSummary { get; set; } = null!;
}

/// <summary>One AI-suggested Culture Principle for the Culture Agent's "Ask Culture
/// Agent" action — never persisted automatically. The human accepts ("Add to
/// change"), edits, or discards ("Not relevant") each suggestion.</summary>
public sealed class CultureAgentSuggestionResponse
{
    public Guid CulturePrincipleId { get; set; }

    public string PrincipleCode { get; set; } = null!;

    public string PrincipleNameEn { get; set; } = null!;

    public string? PrincipleNameEs { get; set; }

    /// <summary>One concise sentence explaining why this principle may matter to this
    /// specific change.</summary>
    public string WhyItMatters { get; set; } = null!;

    /// <summary>Enabler | Friction | Both.</summary>
    public string SuggestedInfluence { get; set; } = null!;

    public string SuggestedChangeImpactSummary { get; set; } = null!;
}

public sealed class CultureAgentSuggestionsResponse
{
    public List<CultureAgentSuggestionResponse> Suggestions { get; set; } = [];
}
