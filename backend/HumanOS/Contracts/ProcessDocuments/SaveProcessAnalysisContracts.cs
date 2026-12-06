using System.Text.Json.Serialization;

namespace HumanOS.Contracts.ProcessDocuments;

public sealed class SaveProcessAnalysisRequest
{
    [JsonPropertyName("title")]
    public string? Title { get; set; }

    [JsonPropertyName("code")]
    public string? Code { get; set; }

    [JsonPropertyName("description")]
    public string? Description { get; set; }

    [JsonPropertyName("departmentId")]
    public Guid? DepartmentId { get; set; }

    [JsonPropertyName("jobRoleId")]
    public Guid? JobRoleId { get; set; }

    /// <summary>When true, the process applies to the whole organization —
    /// <see cref="DepartmentIds"/>/<see cref="JobRoleIds"/> are ignored.
    /// Normally sourced from <c>Structure.AppliesToAllDepartments</c> but can be
    /// overridden explicitly here.</summary>
    [JsonPropertyName("appliesToAllDepartments")]
    public bool? AppliesToAllDepartments { get; set; }

    /// <summary>Departments this process must be followed by. Normally sourced
    /// from <c>Structure.DepartmentIds</c> but can be overridden explicitly here.</summary>
    [JsonPropertyName("departmentIds")]
    public List<Guid>? DepartmentIds { get; set; }

    /// <summary>Job Roles this process must be followed by. Normally sourced
    /// from <c>Structure.JobRoleIds</c> but can be overridden explicitly here.</summary>
    [JsonPropertyName("jobRoleIds")]
    public List<Guid>? JobRoleIds { get; set; }

    [JsonPropertyName("structure")]
    public ProcessDocumentStructure? Structure { get; set; }

    [JsonPropertyName("stepCoverages")]
    public Dictionary<string, LearningContentCoverageResponse>? StepCoverages { get; set; }

    [JsonPropertyName("stepRequirements")]
    public Dictionary<string, WorkStepRequirementsAnalysisResult>? StepRequirements { get; set; }
}

/// <summary>Request body for setting/clearing the business owner of a process document,
/// independent from the save-analysis flow (same pattern as CulturePrinciple.OwnerPersonId).</summary>
public sealed class SetProcessDocumentOwnerRequest
{
    [JsonPropertyName("ownerPersonId")]
    public string? OwnerPersonId { get; set; }
}

/// <summary>Request body for correcting a process document's Document Type / Author / Department
/// after it has already been uploaded (e.g. legacy records saved before these fields existed),
/// independent from the heavy save-analysis flow. Same inline-edit pattern as
/// <see cref="SetProcessDocumentOwnerRequest"/>. Any omitted (null) property is left unchanged.</summary>
public sealed class SetProcessDocumentMetadataRequest
{
    [JsonPropertyName("documentType")]
    public string? DocumentType { get; set; }

    [JsonPropertyName("authorPersonId")]
    public string? AuthorPersonId { get; set; }

    [JsonPropertyName("departmentId")]
    public string? DepartmentId { get; set; }

    /// <summary>When true, clears AuthorPersonId instead of leaving it unchanged (since
    /// AuthorPersonId being null already means "don't change" otherwise).</summary>
    [JsonPropertyName("clearAuthor")]
    public bool ClearAuthor { get; set; }

    /// <summary>When true, clears DepartmentId instead of leaving it unchanged.</summary>
    [JsonPropertyName("clearDepartment")]
    public bool ClearDepartment { get; set; }
}

/// <summary>Request body for persisting who must follow a process ("Who must follow this process?"),
/// independent from the heavy save-analysis flow so Step 2 can save this immediately on toggle
/// instead of requiring the user to reach the final "Finalizar y guardar" step.</summary>
public sealed class SetProcessDocumentScopeRequest
{
    [JsonPropertyName("appliesToAllDepartments")]
    public bool AppliesToAllDepartments { get; set; }

    [JsonPropertyName("departmentIds")]
    public List<Guid> DepartmentIds { get; set; } = [];

    [JsonPropertyName("jobRoleIds")]
    public List<Guid> JobRoleIds { get; set; } = [];
}

public sealed class SaveProcessAnalysisResponse
{
    [JsonPropertyName("success")]
    public bool Success { get; set; }

    [JsonPropertyName("processDocumentId")]
    public Guid ProcessDocumentId { get; set; }

    [JsonPropertyName("title")]
    public string Title { get; set; } = string.Empty;

    [JsonPropertyName("totalSteps")]
    public int TotalSteps { get; set; }

    [JsonPropertyName("totalSkills")]
    public int TotalSkills { get; set; }

    [JsonPropertyName("storageContainer")]
    public string StorageContainer { get; set; } = string.Empty;

    [JsonPropertyName("storageBlobPath")]
    public string StorageBlobPath { get; set; } = string.Empty;

    [JsonPropertyName("message")]
    public string Message { get; set; } = string.Empty;
}
