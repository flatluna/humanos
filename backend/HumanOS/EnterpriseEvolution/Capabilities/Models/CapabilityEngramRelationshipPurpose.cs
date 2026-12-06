namespace HumanOS.EnterpriseEvolution.Capabilities.Models;

public static class CapabilityEngramRelationshipPurpose
{
    public const string BuildsFoundationalKnowledge = "Builds foundational knowledge";
    public const string DevelopsApplication = "Develops application";
    public const string ProvidesPractice = "Provides practice";
    public const string SupportsAssessment = "Supports assessment";

    public static readonly string[] Allowed =
    [
        BuildsFoundationalKnowledge,
        DevelopsApplication,
        ProvidesPractice,
        SupportsAssessment,
    ];
}
