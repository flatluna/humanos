using System.Net;
using System.Text.Json;
using HumanOS.AzureFunctions.Api;
using HumanOS.Data;
using HumanOS.EnterpriseEvolution.Technology.Models;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.EntityFrameworkCore;

namespace HumanOS.EnterpriseEvolution.Technology.Functions;

public sealed class CreateTechnologyApplicationRequest
{
    public Guid? TenantId { get; set; }
    public string? Name { get; set; }
    public string? Category { get; set; }
    public string? Vendor { get; set; }
    public bool? IsInternal { get; set; }
    public string? Description { get; set; }
    public Guid? OwnerPersonId { get; set; }
    public string? Criticality { get; set; }
    public bool? IsSystemOfRecord { get; set; }
    public string? Status { get; set; }
    public string? IntegrationNotes { get; set; }
    public string? ReplacementPlanNotes { get; set; }
    public DateOnly? LastReviewedDate { get; set; }
    public Guid? CreatedByPersonId { get; set; }
    public List<Guid>? DepartmentIds { get; set; }
    public List<Guid>? JobRoleIds { get; set; }
    public List<Guid>? ProcessDocumentIds { get; set; }
    public List<Guid>? SkillIds { get; set; }
}

public sealed class UpdateTechnologyApplicationRequest
{
    public string? Name { get; set; }
    public string? Category { get; set; }
    public string? Vendor { get; set; }
    public bool? IsInternal { get; set; }
    public string? Description { get; set; }
    public Guid? OwnerPersonId { get; set; }
    public string? Criticality { get; set; }
    public bool? IsSystemOfRecord { get; set; }
    public string? Status { get; set; }
    public string? IntegrationNotes { get; set; }
    public string? ReplacementPlanNotes { get; set; }
    public DateOnly? LastReviewedDate { get; set; }
    public List<Guid>? DepartmentIds { get; set; }
    public List<Guid>? JobRoleIds { get; set; }
    public List<Guid>? ProcessDocumentIds { get; set; }
    public List<Guid>? SkillIds { get; set; }
    public byte[]? RowVersion { get; set; }
}

/// <summary>
/// CRUD endpoints for dbo.TechnologyApplication, the Foundations "Technologies &amp; Applications"
/// inventory under Enterprise Evolution. Supports the impact-analysis scoping links (departments,
/// job roles, business processes/policies, skills) as replace-all collections on create/update so
/// the UI can manage a professional detail page per application without separate link endpoints.
/// </summary>
public sealed class TechnologyApplicationFunctions
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };
    private static readonly string[] AllowedCategories =
    [
        TechnologyCategory.Erp,
        TechnologyCategory.Crm,
        TechnologyCategory.Hris,
        TechnologyCategory.Communication,
        TechnologyCategory.Finance,
        TechnologyCategory.Productivity,
        TechnologyCategory.CustomInHouse,
        TechnologyCategory.Infrastructure,
        TechnologyCategory.Other,
    ];
    private static readonly string[] AllowedCriticalities =
    [
        TechnologyCriticality.Low,
        TechnologyCriticality.Medium,
        TechnologyCriticality.High,
        TechnologyCriticality.Critical,
    ];
    private static readonly string[] AllowedStatuses =
    [
        TechnologyStatus.Active,
        TechnologyStatus.Deprecated,
        TechnologyStatus.PlannedReplacement,
        TechnologyStatus.UnderEvaluation,
    ];

    private readonly IDbContextFactory<HumanOsDbContext> _dbContextFactory;

    public TechnologyApplicationFunctions(IDbContextFactory<HumanOsDbContext> dbContextFactory)
    {
        _dbContextFactory = dbContextFactory;
    }

    [Function("GetTechnologyApplications")]
    public async Task<HttpResponseData> GetTechnologyApplicationsAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "enterprise-evolution/technology/applications")]
        HttpRequestData request,
        CancellationToken cancellationToken)
    {
        await using var dbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);

        var query = System.Web.HttpUtility.ParseQueryString(request.Url.Query);
        var tenantIdRaw = query["tenantId"];
        var category = query["category"];
        var status = query["status"];

        var applicationsQuery = dbContext.TechnologyApplications.AsNoTracking();

        if (Guid.TryParse(tenantIdRaw, out var tenantId))
        {
            applicationsQuery = applicationsQuery.Where(a => a.TenantId == tenantId);
        }

        if (!string.IsNullOrWhiteSpace(category))
        {
            applicationsQuery = applicationsQuery.Where(a => a.Category == category);
        }

        if (!string.IsNullOrWhiteSpace(status))
        {
            applicationsQuery = applicationsQuery.Where(a => a.Status == status);
        }

        var applications = await applicationsQuery
            .Include(a => a.Modules)
            .OrderBy(a => a.Name)
            .Select(a => ToSummaryDto(a))
            .ToListAsync(cancellationToken);

        return await FunctionResponseFactory.SuccessResponseAsync(request, new { applications }, cancellationToken: cancellationToken);
    }

    [Function("GetTechnologyApplicationById")]
    public async Task<HttpResponseData> GetTechnologyApplicationByIdAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "enterprise-evolution/technology/applications/{applicationId:guid}")]
        HttpRequestData request,
        Guid applicationId,
        CancellationToken cancellationToken)
    {
        await using var dbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);

        var application = await dbContext.TechnologyApplications
            .AsNoTracking()
            .Include(a => a.Modules).ThenInclude(m => m.ScopedDepartments)
            .Include(a => a.Modules).ThenInclude(m => m.ScopedJobRoles)
            .Include(a => a.Modules).ThenInclude(m => m.ScopedProcesses)
            .Include(a => a.Modules).ThenInclude(m => m.RequiredSkills)
            .Include(a => a.ScopedDepartments)
            .Include(a => a.ScopedJobRoles)
            .Include(a => a.ScopedProcesses)
            .Include(a => a.RequiredSkills)
            .FirstOrDefaultAsync(a => a.TechnologyApplicationId == applicationId, cancellationToken);

        if (application is null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.NotFound, "ApplicationNotFound", "Technology application was not found.", cancellationToken);
        }

        return await FunctionResponseFactory.SuccessResponseAsync(request, ToDetailDto(application), cancellationToken: cancellationToken);
    }

    [Function("CreateTechnologyApplication")]
    public async Task<HttpResponseData> CreateTechnologyApplicationAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "enterprise-evolution/technology/applications")]
        HttpRequestData request,
        CancellationToken cancellationToken)
    {
        CreateTechnologyApplicationRequest? body;
        try
        {
            body = await DeserializeBodyAsync<CreateTechnologyApplicationRequest>(request, cancellationToken);
        }
        catch (JsonException)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidJson", "The request body contains invalid JSON.", cancellationToken);
        }

        if (body is null || !body.TenantId.HasValue || string.IsNullOrWhiteSpace(body.Name))
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidBody", "TenantId and Name are required.", cancellationToken);
        }

        var category = string.IsNullOrWhiteSpace(body.Category) ? TechnologyCategory.Other : body.Category.Trim();
        var criticality = string.IsNullOrWhiteSpace(body.Criticality) ? TechnologyCriticality.Medium : body.Criticality.Trim();
        var status = string.IsNullOrWhiteSpace(body.Status) ? TechnologyStatus.Active : body.Status.Trim();

        var validationError = ValidateApplicationRules(category, criticality, status);
        if (validationError is not null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidBody", validationError, cancellationToken);
        }

        await using var dbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);

        var application = new TechnologyApplication
        {
            TechnologyApplicationId = Guid.NewGuid(),
            TenantId = body.TenantId.Value,
            Name = body.Name.Trim(),
            Category = category,
            Vendor = string.IsNullOrWhiteSpace(body.Vendor) ? null : body.Vendor.Trim(),
            IsInternal = body.IsInternal ?? false,
            Description = string.IsNullOrWhiteSpace(body.Description) ? null : body.Description.Trim(),
            OwnerPersonId = body.OwnerPersonId,
            Criticality = criticality,
            IsSystemOfRecord = body.IsSystemOfRecord ?? false,
            Status = status,
            IntegrationNotes = string.IsNullOrWhiteSpace(body.IntegrationNotes) ? null : body.IntegrationNotes.Trim(),
            ReplacementPlanNotes = string.IsNullOrWhiteSpace(body.ReplacementPlanNotes) ? null : body.ReplacementPlanNotes.Trim(),
            LastReviewedDate = body.LastReviewedDate,
            CreatedAt = DateTime.UtcNow,
            CreatedByPersonId = body.CreatedByPersonId,
            UpdatedAt = DateTime.UtcNow,
        };

        ApplyScopeLinks(application, body.DepartmentIds, body.JobRoleIds, body.ProcessDocumentIds, body.SkillIds);

        dbContext.TechnologyApplications.Add(application);

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.Conflict, "SaveFailed",
                "The technology application could not be saved. Check that referenced department/role/process/skill ids exist.",
                cancellationToken);
        }

        return await FunctionResponseFactory.CreatedResponseAsync(request, ToDetailDto(application), cancellationToken);
    }

    [Function("UpdateTechnologyApplication")]
    public async Task<HttpResponseData> UpdateTechnologyApplicationAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "put", Route = "enterprise-evolution/technology/applications/{applicationId:guid}")]
        HttpRequestData request,
        Guid applicationId,
        CancellationToken cancellationToken)
    {
        UpdateTechnologyApplicationRequest? body;
        try
        {
            body = await DeserializeBodyAsync<UpdateTechnologyApplicationRequest>(request, cancellationToken);
        }
        catch (JsonException)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidJson", "The request body contains invalid JSON.", cancellationToken);
        }

        if (body is null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidBody", "A request body is required.", cancellationToken);
        }

        await using var dbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);

        var application = await dbContext.TechnologyApplications
            .Include(a => a.Modules).ThenInclude(m => m.ScopedDepartments)
            .Include(a => a.Modules).ThenInclude(m => m.ScopedJobRoles)
            .Include(a => a.Modules).ThenInclude(m => m.ScopedProcesses)
            .Include(a => a.Modules).ThenInclude(m => m.RequiredSkills)
            .Include(a => a.ScopedDepartments)
            .Include(a => a.ScopedJobRoles)
            .Include(a => a.ScopedProcesses)
            .Include(a => a.RequiredSkills)
            .FirstOrDefaultAsync(a => a.TechnologyApplicationId == applicationId, cancellationToken);

        if (application is null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.NotFound, "ApplicationNotFound", "Technology application was not found to update.", cancellationToken);
        }

        var category = string.IsNullOrWhiteSpace(body.Category) ? application.Category : body.Category.Trim();
        var criticality = string.IsNullOrWhiteSpace(body.Criticality) ? application.Criticality : body.Criticality.Trim();
        var status = string.IsNullOrWhiteSpace(body.Status) ? application.Status : body.Status.Trim();

        var validationError = ValidateApplicationRules(category, criticality, status);
        if (validationError is not null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidBody", validationError, cancellationToken);
        }

        if (!string.IsNullOrWhiteSpace(body.Name)) application.Name = body.Name.Trim();
        application.Category = category;
        if (body.Vendor != null) application.Vendor = string.IsNullOrWhiteSpace(body.Vendor) ? null : body.Vendor.Trim();
        if (body.IsInternal.HasValue) application.IsInternal = body.IsInternal.Value;
        if (body.Description != null) application.Description = string.IsNullOrWhiteSpace(body.Description) ? null : body.Description.Trim();
        if (body.OwnerPersonId.HasValue) application.OwnerPersonId = body.OwnerPersonId;
        application.Criticality = criticality;
        if (body.IsSystemOfRecord.HasValue) application.IsSystemOfRecord = body.IsSystemOfRecord.Value;
        application.Status = status;
        if (body.IntegrationNotes != null) application.IntegrationNotes = string.IsNullOrWhiteSpace(body.IntegrationNotes) ? null : body.IntegrationNotes.Trim();
        if (body.ReplacementPlanNotes != null) application.ReplacementPlanNotes = string.IsNullOrWhiteSpace(body.ReplacementPlanNotes) ? null : body.ReplacementPlanNotes.Trim();
        if (body.LastReviewedDate.HasValue) application.LastReviewedDate = body.LastReviewedDate;
        application.UpdatedAt = DateTime.UtcNow;

        if (body.DepartmentIds is not null || body.JobRoleIds is not null || body.ProcessDocumentIds is not null || body.SkillIds is not null)
        {
            ApplyScopeLinks(application, body.DepartmentIds, body.JobRoleIds, body.ProcessDocumentIds, body.SkillIds, replaceOnlyProvided: true);
        }

        if (body.RowVersion is not null)
        {
            dbContext.Entry(application).Property(a => a.RowVersion).OriginalValue = body.RowVersion;
        }

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.Conflict, "ConcurrencyConflict",
                "This application was modified by someone else. Reload and try again.", cancellationToken);
        }
        catch (DbUpdateException)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.Conflict, "SaveFailed",
                "The technology application could not be saved. Check that referenced department/role/process/skill ids exist.",
                cancellationToken);
        }

        return await FunctionResponseFactory.SuccessResponseAsync(request, ToDetailDto(application), cancellationToken: cancellationToken);
    }

    [Function("DeleteTechnologyApplication")]
    public async Task<HttpResponseData> DeleteTechnologyApplicationAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "delete", Route = "enterprise-evolution/technology/applications/{applicationId:guid}")]
        HttpRequestData request,
        Guid applicationId,
        CancellationToken cancellationToken)
    {
        await using var dbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);

        var application = await dbContext.TechnologyApplications
            .FirstOrDefaultAsync(a => a.TechnologyApplicationId == applicationId, cancellationToken);

        if (application is null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.NotFound, "ApplicationNotFound", "Technology application was not found to delete.", cancellationToken);
        }

        dbContext.TechnologyApplications.Remove(application);

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.Conflict, "ApplicationNotDeletable",
                "This application cannot be deleted because other records still reference it.", cancellationToken);
        }

        return await FunctionResponseFactory.SuccessResponseAsync(
            request, new { application.TechnologyApplicationId, deleted = true }, cancellationToken: cancellationToken);
    }

    private static string? ValidateApplicationRules(string category, string criticality, string status)
    {
        if (!AllowedCategories.Contains(category))
        {
            return $"Category must be one of: {string.Join(", ", AllowedCategories)} (or a custom free-text value).";
        }

        if (!AllowedCriticalities.Contains(criticality))
        {
            return $"Criticality must be one of: {string.Join(", ", AllowedCriticalities)}.";
        }

        if (!AllowedStatuses.Contains(status))
        {
            return $"Status must be one of: {string.Join(", ", AllowedStatuses)}.";
        }

        return null;
    }

    private static void ApplyScopeLinks(
        TechnologyApplication application,
        List<Guid>? departmentIds,
        List<Guid>? jobRoleIds,
        List<Guid>? processDocumentIds,
        List<Guid>? skillIds,
        bool replaceOnlyProvided = false)
    {
        if (departmentIds is not null || !replaceOnlyProvided)
        {
            application.ScopedDepartments.Clear();
            foreach (var id in (departmentIds ?? []).Distinct())
            {
                application.ScopedDepartments.Add(new TechnologyApplicationDepartment
                {
                    TechnologyApplicationId = application.TechnologyApplicationId,
                    DepartmentId = id,
                });
            }
        }

        if (jobRoleIds is not null || !replaceOnlyProvided)
        {
            application.ScopedJobRoles.Clear();
            foreach (var id in (jobRoleIds ?? []).Distinct())
            {
                application.ScopedJobRoles.Add(new TechnologyApplicationJobRole
                {
                    TechnologyApplicationId = application.TechnologyApplicationId,
                    JobRoleId = id,
                });
            }
        }

        if (processDocumentIds is not null || !replaceOnlyProvided)
        {
            application.ScopedProcesses.Clear();
            foreach (var id in (processDocumentIds ?? []).Distinct())
            {
                application.ScopedProcesses.Add(new TechnologyApplicationProcess
                {
                    TechnologyApplicationId = application.TechnologyApplicationId,
                    ProcessDocumentId = id,
                });
            }
        }

        if (skillIds is not null || !replaceOnlyProvided)
        {
            application.RequiredSkills.Clear();
            foreach (var id in (skillIds ?? []).Distinct())
            {
                application.RequiredSkills.Add(new TechnologyApplicationSkill
                {
                    TechnologyApplicationId = application.TechnologyApplicationId,
                    SkillId = id,
                });
            }
        }
    }

    private static object ToSummaryDto(TechnologyApplication a) => new
    {
        a.TechnologyApplicationId,
        a.TenantId,
        a.Name,
        a.Category,
        a.Vendor,
        a.IsInternal,
        a.OwnerPersonId,
        a.Criticality,
        a.IsSystemOfRecord,
        a.Status,
        a.LastReviewedDate,
        ModuleCount = a.Modules.Count,
        Modules = a.Modules.Select(m => new { m.TechnologyApplicationModuleId, m.Name }),
        a.UpdatedAt,
    };

    private static object ToDetailDto(TechnologyApplication a) => new
    {
        a.TechnologyApplicationId,
        a.TenantId,
        a.Name,
        a.Category,
        a.Vendor,
        a.IsInternal,
        a.Description,
        a.OwnerPersonId,
        a.Criticality,
        a.IsSystemOfRecord,
        a.Status,
        a.IntegrationNotes,
        a.ReplacementPlanNotes,
        a.LastReviewedDate,
        a.CreatedAt,
        a.CreatedByPersonId,
        a.UpdatedAt,
        a.RowVersion,
        Modules = a.Modules.Select(m => new
        {
            m.TechnologyApplicationModuleId,
            m.Name,
            m.Description,
            m.OwnerPersonId,
            m.Criticality,
            m.Status,
            m.AdoptionStatus,
            m.UpdatedAt,
            DepartmentIds = m.ScopedDepartments.Select(d => d.DepartmentId),
            JobRoleIds = m.ScopedJobRoles.Select(r => r.JobRoleId),
            ProcessDocumentIds = m.ScopedProcesses.Select(p => p.ProcessDocumentId),
            SkillIds = m.RequiredSkills.Select(s => s.SkillId),
        }),
        DepartmentIds = a.ScopedDepartments.Select(d => d.DepartmentId),
        JobRoleIds = a.ScopedJobRoles.Select(r => r.JobRoleId),
        ProcessDocumentIds = a.ScopedProcesses.Select(p => p.ProcessDocumentId),
        SkillIds = a.RequiredSkills.Select(s => s.SkillId),
    };

    private static async Task<T?> DeserializeBodyAsync<T>(HttpRequestData request, CancellationToken cancellationToken)
    {
        using var reader = new StreamReader(request.Body, System.Text.Encoding.UTF8, leaveOpen: true);
        var text = await reader.ReadToEndAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(text)) return default;
        return JsonSerializer.Deserialize<T>(text, JsonOptions);
    }
}
