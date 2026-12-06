namespace HumanOS.Contracts.EnterpriseEvolution;

/// <summary>Response row for a cm.ChangeScope element.</summary>
public sealed class ChangeScopeResponse
{
    public Guid ChangeScopeId { get; set; }

    public Guid TenantId { get; set; }

    public Guid NarrativeVersionId { get; set; }

    public short ScopeTypeId { get; set; }

    public string ScopeTypeCode { get; set; } = null!;

    public Guid? ReferenceId { get; set; }

    public short InclusionTypeId { get; set; }

    public string InclusionTypeCode { get; set; } = null!;

    public short? ChangeTypeId { get; set; }

    public string? ChangeTypeCode { get; set; }

    public string ScopeStatement { get; set; } = null!;

    /// <summary>How this process/policy works today, before the change. Only
    /// meaningful when ScopeTypeCode is PROCESS or POLICY; always human-authored.</summary>
    public string? CurrentStateStatement { get; set; }

    public short InformationConfidenceTypeId { get; set; }

    public string InformationConfidenceCode { get; set; } = null!;

    public short? ContributorRoleTypeId { get; set; }

    public string? ContributorRoleTypeCode { get; set; }

    /// <summary>Optional traceability link to the ChangeItem (Process/Application/
    /// Tool/Job role/etc.) this scope row stems from. Null when not yet attributed.</summary>
    public Guid? ChangeItemId { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public DateTime UpdatedAtUtc { get; set; }
}

/// <summary>Body for POST (create, ChangeScopeId omitted) and PUT (update, from route)
/// .../scope. One row at a time; the wizard list manages add/edit/remove.</summary>
public sealed class SaveChangeScopeRequest
{
    /// <summary>FK to ref.ScopeType (Process/Policy/Technology/Organization/Department/Role/Location/Population).</summary>
    public short ScopeTypeId { get; set; }

    /// <summary>Polymorphic pointer — see ChangeScope model remarks. Optional.</summary>
    public Guid? ReferenceId { get; set; }

    /// <summary>FK to ref.InclusionType. Defaults to TO_BE_CONFIRMED when omitted.</summary>
    public short? InclusionTypeId { get; set; }

    /// <summary>FK to ref.ScopeChangeType. Optional.</summary>
    public short? ChangeTypeId { get; set; }

    /// <summary>1-1,000 characters. Doubles as the "future state" for Process/
    /// Policy scope elements.</summary>
    public string ScopeStatement { get; set; } = null!;

    /// <summary>How this process/policy works today, before the change. Only
    /// valid when ScopeTypeId is Process or Policy; max 2,000 characters;
    /// always human-authored, never AI-suggested.</summary>
    public string? CurrentStateStatement { get; set; }

    /// <summary>FK to ref.InformationConfidenceType. Defaults to PRELIMINARY when omitted.</summary>
    public short? InformationConfidenceTypeId { get; set; }

    /// <summary>FK to ref.ChangeRoleType. BPMN swimlane role of whoever authored this row.</summary>
    public short? ContributorRoleTypeId { get; set; }

    /// <summary>Optional traceability link to the ChangeItem this row stems from.</summary>
    public Guid? ChangeItemId { get; set; }
}
