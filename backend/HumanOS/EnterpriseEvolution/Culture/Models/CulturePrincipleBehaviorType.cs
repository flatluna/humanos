namespace HumanOS.EnterpriseEvolution.Culture.Models;

public static class CulturePrincipleBehaviorType
{
    public const string ExpectedBehavior = "ExpectedBehavior";
    public const string BehaviorToAvoid = "BehaviorToAvoid";

    /// <summary>Superseded for new records by <see cref="LeadershipBehavior"/> — kept for
    /// existing rows (taxonomy simplification; "Employee expectation" and
    /// "Leadership expectation" overlapped with "Expected behavior").</summary>
    public const string LeadershipExpectation = "LeadershipExpectation";

    /// <summary>Superseded for new records by <see cref="ExpectedBehavior"/> — kept for
    /// existing rows.</summary>
    public const string EmployeeExpectation = "EmployeeExpectation";

    /// <summary>Superseded for new records by <see cref="AIImplication"/> — kept for
    /// existing rows.</summary>
    public const string AITransformationImplication = "AITransformationImplication";

    /// <summary>Simplified taxonomy (current): a leadership-specific expected behavior.</summary>
    public const string LeadershipBehavior = "LeadershipBehavior";

    /// <summary>Simplified taxonomy (current): how the principle plays out under AI adoption.</summary>
    public const string AIImplication = "AIImplication";
}
