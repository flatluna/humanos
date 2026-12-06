namespace HumanOS.EnterpriseEvolution.ChangeNarrative.Models;

public static class ChangeDecisionItemTypeCode
{
    public const string Condition = "CONDITION";
    public const string RequestedChange = "REQUESTED_CHANGE";
}

public static class ChangeDecisionItemStatusCode
{
    public const string Open = "OPEN";
    public const string Resolved = "RESOLVED";
    public const string Waived = "WAIVED";
    public const string Canceled = "CANCELED";
}

public static class ChangeDecisionResolutionRequirementCode
{
    public const string BeforeActivation = "BEFORE_ACTIVATION";
    public const string BeforeMeasurement = "BEFORE_MEASUREMENT";
    public const string ByDate = "BY_DATE";
    public const string BeforeNextReview = "BEFORE_NEXT_REVIEW";
}

public sealed class ChangeDecisionItem
{
    public Guid ChangeDecisionItemId { get; set; }

    public Guid ChangeDecisionId { get; set; }

    public string ItemTypeCode { get; set; } = null!;

    public string Description { get; set; } = null!;

    public string? SourceStepCode { get; set; }

    public Guid? AssignedOwnerPersonId { get; set; }

    public DateTime? DueAtUtc { get; set; }

    public string? ResolutionRequirementCode { get; set; }

    public string StatusCode { get; set; } = null!;

    public DateTime? ResolvedAtUtc { get; set; }

    public string? ResolutionNotes { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public DateTime UpdatedAtUtc { get; set; }

    public byte[] RowVersion { get; set; } = null!;

    public ChangeDecision ChangeDecision { get; set; } = null!;

    public HumanOS.Models.People.Person? AssignedOwnerPerson { get; set; }
}
