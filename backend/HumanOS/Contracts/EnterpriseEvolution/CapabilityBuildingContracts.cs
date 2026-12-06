namespace HumanOS.Contracts.EnterpriseEvolution;

public sealed class CapabilityBuildingWorkspaceResponse
{
    public Guid InitiativeId { get; set; }
    public CapabilityBuildingMetrics Metrics { get; set; } = new();
    public List<CapabilityExpectedActionOption> ExpectedActions { get; set; } = [];
    public List<CapabilityEngramOption> Engrams { get; set; } = [];
    public List<InitiativeCapabilityResponse> Capabilities { get; set; } = [];
}

public sealed class CapabilityBuildingMetrics
{
    public int ExpectedActionCount { get; set; }
    public int CoveredExpectedActionCount { get; set; }
    public int UncoveredExpectedActionCount { get; set; }
    public decimal? ConfiguredCoveragePercentage { get; set; }
    public int CapabilityCount { get; set; }
    public int CapabilitiesWithEngram { get; set; }
    public int CapabilitiesWithoutEngram { get; set; }
    public int RoleCount { get; set; }
    public int PartiallyCoveredRoleCount { get; set; }
    public int FullyCoveredRoleCount { get; set; }
    public int UncoveredRoleCount { get; set; }
}

public sealed class InitiativeCapabilityResponse
{
    public Guid InitiativeCapabilityId { get; set; }
    public Guid InitiativeId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public List<CapabilityRoleSummary> Roles { get; set; } = [];
    public List<CapabilityExpectedActionSummary> ExpectedActions { get; set; } = [];
    public List<CapabilityEngramSummary> Engrams { get; set; } = [];
    public DateTime CreatedAtUtc { get; set; }
    public Guid CreatedByPersonId { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
    public Guid UpdatedByPersonId { get; set; }
    public DateTime? ArchivedAtUtc { get; set; }
    public Guid? ArchivedByPersonId { get; set; }
}

public sealed class CapabilityRoleSummary
{
    public Guid JobRoleId { get; set; }
    public string Title { get; set; } = string.Empty;
}

public sealed class CapabilityExpectedActionSummary
{
    public Guid CapabilityExpectedActionId { get; set; }
    public Guid TargetBehaviorId { get; set; }
    public string BehaviorCode { get; set; } = string.Empty;
    public string BehaviorStatement { get; set; } = string.Empty;
    public Guid JobRoleId { get; set; }
    public string JobRoleTitle { get; set; } = string.Empty;
    public bool IsAvailable { get; set; }
}

public sealed class CapabilityExpectedActionOption
{
    public Guid TargetBehaviorId { get; set; }
    public string BehaviorCode { get; set; } = string.Empty;
    public string BehaviorStatement { get; set; } = string.Empty;
    public Guid JobRoleId { get; set; }
    public string JobRoleTitle { get; set; } = string.Empty;
    public bool IsCovered { get; set; }
    public int ActiveCapabilityCount { get; set; }
}

public sealed class CapabilityEngramSummary
{
    public Guid CapabilityEngramId { get; set; }
    public Guid EngramId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string SourceCourseTitle { get; set; } = string.Empty;
    public Guid SourceCourseId { get; set; }
    public List<string> AvailableLearningExperiences { get; set; } = [];
    public string RelationshipPurpose { get; set; } = string.Empty;
    public bool IsAvailable { get; set; }
}

public sealed class CapabilityEngramOption
{
    public Guid EngramId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string SourceCourseTitle { get; set; } = string.Empty;
    public Guid SourceCourseId { get; set; }
    public List<string> AvailableLearningExperiences { get; set; } = [];
    public bool IsAvailable { get; set; }
}

public sealed class SaveInitiativeCapabilityRequest
{
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Status { get; set; } = "Draft";
    public List<Guid> ExpectedActionIds { get; set; } = [];
    public List<SaveCapabilityEngramLinkRequest> Engrams { get; set; } = [];
}

public sealed class SaveCapabilityEngramLinkRequest
{
    public Guid EngramId { get; set; }
    public string RelationshipPurpose { get; set; } = string.Empty;
}

public sealed class SuggestInitiativeCapabilitiesResponse
{
    public List<ProposedCapabilityDto> Capabilities { get; set; } = [];
}

public sealed class ProposedCapabilityDto
{
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Rationale { get; set; } = string.Empty;
    public List<CapabilityExpectedActionOption> ExpectedActions { get; set; } = [];
}

