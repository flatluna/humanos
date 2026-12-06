namespace HumanOS.Contracts.EnterpriseEvolution;

/// <summary>Response row for a cm.ChangeImpact element.</summary>
public sealed class ChangeImpactResponse
{
    public Guid ChangeImpactId { get; set; }

    public Guid TenantId { get; set; }

    public Guid NarrativeVersionId { get; set; }

    public Guid ChangeScopeId { get; set; }

    public short ImpactTypeId { get; set; }

    public string ImpactTypeCode { get; set; } = null!;

    public string ImpactStatement { get; set; } = null!;

    public string? SourceNarrativeElement { get; set; }

    public short? ContributorRoleTypeId { get; set; }

    public string? ContributorRoleTypeCode { get; set; }

    /// <summary>HIGH | MEDIUM | LOW — set only when this row originated from the
    /// AI "Analyze Impact" assistant.</summary>
    public string? ConfidenceLevel { get; set; }

    public string? ReasoningStatement { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public DateTime UpdatedAtUtc { get; set; }
}

/// <summary>Body for POST (create, ChangeImpactId omitted) and PUT (update, from route)
/// .../impact. One row at a time; the wizard list manages add/edit/remove.</summary>
public sealed class SaveChangeImpactRequest
{
    /// <summary>Scope element that creates this impact. Must belong to the same
    /// narrative version.</summary>
    public Guid ChangeScopeId { get; set; }

    /// <summary>FK to ref.ImpactType (Process/Role/Capability/Technology/Policy/
    /// Department/Metric/Communication/Culture).</summary>
    public short ImpactTypeId { get; set; }

    /// <summary>1-1,000 characters.</summary>
    public string ImpactStatement { get; set; } = null!;

    /// <summary>Which narrative statement this impact traces back to. Optional,
    /// max 1,000 characters.</summary>
    public string? SourceNarrativeElement { get; set; }

    /// <summary>FK to ref.ChangeRoleType. BPMN swimlane role of whoever authored this row.</summary>
    public short? ContributorRoleTypeId { get; set; }

    /// <summary>HIGH | MEDIUM | LOW. Pass through unchanged when adding a row that
    /// came from the AI "Analyze Impact" assistant; omit for manually authored rows.</summary>
    public string? ConfidenceLevel { get; set; }

    /// <summary>Why the AI suggested this impact. Pass through unchanged when
    /// adding an AI-suggested row; omit for manually authored rows.</summary>
    public string? ReasoningStatement { get; set; }
}

/// <summary>One AI-suggested candidate impact for a single Scope element, returned
/// by POST .../scope/{changeScopeId}/analyze-impact. Never persisted by the agent —
/// the human reviews, edits freely, and explicitly adds the ones they keep via the
/// normal SaveChangeImpactRequest/POST .../impact endpoint.</summary>
public sealed class ScopeImpactCandidate
{
    /// <summary>PROCESS | ROLE | CAPABILITY | TECHNOLOGY | POLICY | DEPARTMENT | METRIC | COMMUNICATION | CULTURE.</summary>
    public string ImpactTypeCode { get; set; } = null!;

    public string ImpactStatement { get; set; } = null!;

    /// <summary>HIGH | MEDIUM | LOW, or null ("TBD") when the magnitude can't be
    /// assessed yet because ValidationStatus is NEEDS_VALIDATION.</summary>
    public string? ConfidenceLevel { get; set; }

    /// <summary>Short explanation of why the AI suggested this impact. Prefixed
    /// with "Direct requirement:"/"Derived requirement:"/"Agent
    /// recommendation:" (the Basis).</summary>
    public string ReasoningStatement { get; set; } = null!;

    /// <summary>CONFIRMED | NEEDS_VALIDATION | NOT_APPLICABLE — independent from
    /// the Basis above. NEEDS_VALIDATION means this impact depends on a fact
    /// (e.g. an application's actual role in the process) that is not yet
    /// confirmed by the Narrative/Scope.</summary>
    public string? ValidationStatus { get; set; }

    /// <summary>A short yes/no question a human could answer to resolve the
    /// ambiguity. Present only when ValidationStatus is NEEDS_VALIDATION.</summary>
    public string? ValidationQuestion { get; set; }

    public string? SourceNarrativeElement { get; set; }
}

/// <summary>Response for POST .../scope/{changeScopeId}/analyze-impact.</summary>
public sealed class AnalyzeScopeImpactResponse
{
    public Guid ChangeScopeId { get; set; }

    public List<ScopeImpactCandidate> Candidates { get; set; } = [];
}
