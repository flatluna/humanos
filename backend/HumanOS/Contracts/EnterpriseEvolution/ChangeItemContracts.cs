namespace HumanOS.Contracts.EnterpriseEvolution;

/// <summary>Response row for a cm.ChangeItem (one discrete change originated by a
/// narrative version — Process/Application/Tool/Job role/Mindset/Reporting/
/// Performance review/Compensation/Location).</summary>
public sealed class ChangeItemResponse
{
    public Guid ChangeItemId { get; set; }

    public Guid TenantId { get; set; }

    public Guid NarrativeVersionId { get; set; }

    public string ChangeTypeCode { get; set; } = null!;

    public string Title { get; set; } = null!;

    public string ReasonStatement { get; set; } = null!;

    public string StatusCode { get; set; } = null!;

    public DateTime CreatedAtUtc { get; set; }

    public DateTime UpdatedAtUtc { get; set; }
}

/// <summary>Body for POST (create, ChangeItemId omitted) and PUT (update, from
/// route) .../change-items.</summary>
public sealed class SaveChangeItemRequest
{
    /// <summary>See <see cref="HumanOS.EnterpriseEvolution.ChangeNarrative.Models.ChangeItemTypeCode"/>.</summary>
    public string ChangeTypeCode { get; set; } = null!;

    /// <summary>1-200 characters.</summary>
    public string Title { get; set; } = null!;

    /// <summary>1-2,000 characters.</summary>
    public string ReasonStatement { get; set; } = null!;

    /// <summary>Defaults to DRAFT when omitted. See
    /// <see cref="HumanOS.EnterpriseEvolution.ChangeNarrative.Models.ChangeItemStatusCode"/>.</summary>
    public string? StatusCode { get; set; }
}

/// <summary>Body for PUT .../change-items/{changeItemId}/status — human review
/// decision on an AI-discovered change candidate.</summary>
public sealed class SetChangeItemStatusRequest
{
    public string StatusCode { get; set; } = null!;
}
