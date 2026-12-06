using System.Net;
using System.Text.Json;
using HumanOS.AzureFunctions.Api;
using HumanOS.Data;
using HumanOS.EnterpriseEvolution.Technology.Models;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.EntityFrameworkCore;

namespace HumanOS.EnterpriseEvolution.Technology.Functions;

public sealed class CreateTechnologyApplicationModuleRequest
{
    public string? Name { get; set; }
    public string? Description { get; set; }
    public Guid? OwnerPersonId { get; set; }
    public string? Criticality { get; set; }
    public string? Status { get; set; }
    public string? AdoptionStatus { get; set; }
    public Guid? CreatedByPersonId { get; set; }
    public List<Guid>? DepartmentIds { get; set; }
    public List<Guid>? JobRoleIds { get; set; }
    public List<Guid>? ProcessDocumentIds { get; set; }
    public List<Guid>? SkillIds { get; set; }
}

public sealed class UpdateTechnologyApplicationModuleRequest
{
    public string? Name { get; set; }
    public string? Description { get; set; }
    public Guid? OwnerPersonId { get; set; }
    public string? Criticality { get; set; }
    public string? Status { get; set; }
    public string? AdoptionStatus { get; set; }
    public List<Guid>? DepartmentIds { get; set; }
    public List<Guid>? JobRoleIds { get; set; }
    public List<Guid>? ProcessDocumentIds { get; set; }
    public List<Guid>? SkillIds { get; set; }
}

/// <summary>
/// CRUD endpoints for dbo.TechnologyApplicationModule, nested under a
/// <see cref="TechnologyApplication"/> so impact analysis can be scoped to one module (e.g.
/// SAP's "Payroll" module) instead of the whole application.
/// </summary>
public sealed class TechnologyApplicationModuleFunctions
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };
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
    private static readonly string[] AllowedAdoptionStatuses =
    [
        TechnologyModuleAdoptionStatus.LicensedNotUsed,
        TechnologyModuleAdoptionStatus.InUse,
        TechnologyModuleAdoptionStatus.Planned,
    ];

    private readonly IDbContextFactory<HumanOsDbContext> _dbContextFactory;

    public TechnologyApplicationModuleFunctions(IDbContextFactory<HumanOsDbContext> dbContextFactory)
    {
        _dbContextFactory = dbContextFactory;
    }

    [Function("CreateTechnologyApplicationModule")]
    public async Task<HttpResponseData> CreateTechnologyApplicationModuleAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "enterprise-evolution/technology/applications/{applicationId:guid}/modules")]
        HttpRequestData request,
        Guid applicationId,
        CancellationToken cancellationToken)
    {
        CreateTechnologyApplicationModuleRequest? body;
        try
        {
            body = await DeserializeBodyAsync<CreateTechnologyApplicationModuleRequest>(request, cancellationToken);
        }
        catch (JsonException)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidJson", "The request body contains invalid JSON.", cancellationToken);
        }

        if (body is null || string.IsNullOrWhiteSpace(body.Name))
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidBody", "Name is required.", cancellationToken);
        }

        var criticality = string.IsNullOrWhiteSpace(body.Criticality) ? TechnologyCriticality.Medium : body.Criticality.Trim();
        var status = string.IsNullOrWhiteSpace(body.Status) ? TechnologyStatus.Active : body.Status.Trim();
        var adoptionStatus = string.IsNullOrWhiteSpace(body.AdoptionStatus) ? TechnologyModuleAdoptionStatus.InUse : body.AdoptionStatus.Trim();

        var validationError = ValidateModuleRules(criticality, status, adoptionStatus);
        if (validationError is not null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidBody", validationError, cancellationToken);
        }

        await using var dbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);

        var applicationExists = await dbContext.TechnologyApplications
            .AsNoTracking()
            .AnyAsync(a => a.TechnologyApplicationId == applicationId, cancellationToken);

        if (!applicationExists)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.NotFound, "ApplicationNotFound", "Technology application was not found.", cancellationToken);
        }

        var module = new TechnologyApplicationModule
        {
            TechnologyApplicationModuleId = Guid.NewGuid(),
            TechnologyApplicationId = applicationId,
            Name = body.Name.Trim(),
            Description = string.IsNullOrWhiteSpace(body.Description) ? null : body.Description.Trim(),
            OwnerPersonId = body.OwnerPersonId,
            Criticality = criticality,
            Status = status,
            AdoptionStatus = adoptionStatus,
            CreatedAt = DateTime.UtcNow,
            CreatedByPersonId = body.CreatedByPersonId,
            UpdatedAt = DateTime.UtcNow,
        };

        ApplyScopeLinks(module, body.DepartmentIds, body.JobRoleIds, body.ProcessDocumentIds, body.SkillIds);

        dbContext.TechnologyApplicationModules.Add(module);

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.Conflict, "SaveFailed",
                "The module could not be saved. Check that referenced department/role/process/skill ids exist.", cancellationToken);
        }

        return await FunctionResponseFactory.CreatedResponseAsync(request, ToDto(module), cancellationToken);
    }

    [Function("UpdateTechnologyApplicationModule")]
    public async Task<HttpResponseData> UpdateTechnologyApplicationModuleAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "put", Route = "enterprise-evolution/technology/applications/{applicationId:guid}/modules/{moduleId:guid}")]
        HttpRequestData request,
        Guid applicationId,
        Guid moduleId,
        CancellationToken cancellationToken)
    {
        UpdateTechnologyApplicationModuleRequest? body;
        try
        {
            body = await DeserializeBodyAsync<UpdateTechnologyApplicationModuleRequest>(request, cancellationToken);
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

        var module = await dbContext.TechnologyApplicationModules
            .Include(m => m.ScopedDepartments)
            .Include(m => m.ScopedJobRoles)
            .Include(m => m.ScopedProcesses)
            .Include(m => m.RequiredSkills)
            .FirstOrDefaultAsync(m => m.TechnologyApplicationModuleId == moduleId && m.TechnologyApplicationId == applicationId, cancellationToken);

        if (module is null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.NotFound, "ModuleNotFound", "Module was not found to update.", cancellationToken);
        }

        var criticality = string.IsNullOrWhiteSpace(body.Criticality) ? module.Criticality : body.Criticality.Trim();
        var status = string.IsNullOrWhiteSpace(body.Status) ? module.Status : body.Status.Trim();
        var adoptionStatus = string.IsNullOrWhiteSpace(body.AdoptionStatus) ? module.AdoptionStatus : body.AdoptionStatus.Trim();

        var validationError = ValidateModuleRules(criticality, status, adoptionStatus);
        if (validationError is not null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidBody", validationError, cancellationToken);
        }

        if (!string.IsNullOrWhiteSpace(body.Name)) module.Name = body.Name.Trim();
        if (body.Description != null) module.Description = string.IsNullOrWhiteSpace(body.Description) ? null : body.Description.Trim();
        if (body.OwnerPersonId.HasValue) module.OwnerPersonId = body.OwnerPersonId;
        module.Criticality = criticality;
        module.Status = status;
        module.AdoptionStatus = adoptionStatus;
        module.UpdatedAt = DateTime.UtcNow;

        if (body.DepartmentIds is not null || body.JobRoleIds is not null || body.ProcessDocumentIds is not null || body.SkillIds is not null)
        {
            ApplyScopeLinks(module, body.DepartmentIds, body.JobRoleIds, body.ProcessDocumentIds, body.SkillIds, replaceOnlyProvided: true);
        }

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.Conflict, "SaveFailed",
                "The module could not be saved. Check that referenced department/role/process/skill ids exist.", cancellationToken);
        }

        return await FunctionResponseFactory.SuccessResponseAsync(request, ToDto(module), cancellationToken: cancellationToken);
    }

    [Function("DeleteTechnologyApplicationModule")]
    public async Task<HttpResponseData> DeleteTechnologyApplicationModuleAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "delete", Route = "enterprise-evolution/technology/applications/{applicationId:guid}/modules/{moduleId:guid}")]
        HttpRequestData request,
        Guid applicationId,
        Guid moduleId,
        CancellationToken cancellationToken)
    {
        await using var dbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);

        var module = await dbContext.TechnologyApplicationModules
            .FirstOrDefaultAsync(m => m.TechnologyApplicationModuleId == moduleId && m.TechnologyApplicationId == applicationId, cancellationToken);

        if (module is null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.NotFound, "ModuleNotFound", "Module was not found to delete.", cancellationToken);
        }

        dbContext.TechnologyApplicationModules.Remove(module);

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.Conflict, "ModuleNotDeletable",
                "This module cannot be deleted because other records still reference it.", cancellationToken);
        }

        return await FunctionResponseFactory.SuccessResponseAsync(
            request, new { module.TechnologyApplicationModuleId, deleted = true }, cancellationToken: cancellationToken);
    }

    private static string? ValidateModuleRules(string criticality, string status, string adoptionStatus)
    {
        if (!AllowedCriticalities.Contains(criticality))
        {
            return $"Criticality must be one of: {string.Join(", ", AllowedCriticalities)}.";
        }

        if (!AllowedStatuses.Contains(status))
        {
            return $"Status must be one of: {string.Join(", ", AllowedStatuses)}.";
        }

        if (!AllowedAdoptionStatuses.Contains(adoptionStatus))
        {
            return $"AdoptionStatus must be one of: {string.Join(", ", AllowedAdoptionStatuses)}.";
        }

        return null;
    }

    private static void ApplyScopeLinks(
        TechnologyApplicationModule module,
        List<Guid>? departmentIds,
        List<Guid>? jobRoleIds,
        List<Guid>? processDocumentIds,
        List<Guid>? skillIds,
        bool replaceOnlyProvided = false)
    {
        if (departmentIds is not null || !replaceOnlyProvided)
        {
            module.ScopedDepartments.Clear();
            foreach (var id in (departmentIds ?? []).Distinct())
            {
                module.ScopedDepartments.Add(new TechnologyApplicationModuleDepartment
                {
                    TechnologyApplicationModuleId = module.TechnologyApplicationModuleId,
                    DepartmentId = id,
                });
            }
        }

        if (jobRoleIds is not null || !replaceOnlyProvided)
        {
            module.ScopedJobRoles.Clear();
            foreach (var id in (jobRoleIds ?? []).Distinct())
            {
                module.ScopedJobRoles.Add(new TechnologyApplicationModuleJobRole
                {
                    TechnologyApplicationModuleId = module.TechnologyApplicationModuleId,
                    JobRoleId = id,
                });
            }
        }

        if (processDocumentIds is not null || !replaceOnlyProvided)
        {
            module.ScopedProcesses.Clear();
            foreach (var id in (processDocumentIds ?? []).Distinct())
            {
                module.ScopedProcesses.Add(new TechnologyApplicationModuleProcess
                {
                    TechnologyApplicationModuleId = module.TechnologyApplicationModuleId,
                    ProcessDocumentId = id,
                });
            }
        }

        if (skillIds is not null || !replaceOnlyProvided)
        {
            module.RequiredSkills.Clear();
            foreach (var id in (skillIds ?? []).Distinct())
            {
                module.RequiredSkills.Add(new TechnologyApplicationModuleSkill
                {
                    TechnologyApplicationModuleId = module.TechnologyApplicationModuleId,
                    SkillId = id,
                });
            }
        }
    }

    private static object ToDto(TechnologyApplicationModule m) => new
    {
        m.TechnologyApplicationModuleId,
        m.TechnologyApplicationId,
        m.Name,
        m.Description,
        m.OwnerPersonId,
        m.Criticality,
        m.Status,
        m.AdoptionStatus,
        m.CreatedAt,
        m.CreatedByPersonId,
        m.UpdatedAt,
        DepartmentIds = m.ScopedDepartments.Select(d => d.DepartmentId),
        JobRoleIds = m.ScopedJobRoles.Select(r => r.JobRoleId),
        ProcessDocumentIds = m.ScopedProcesses.Select(p => p.ProcessDocumentId),
        SkillIds = m.RequiredSkills.Select(s => s.SkillId),
    };

    private static async Task<T?> DeserializeBodyAsync<T>(HttpRequestData request, CancellationToken cancellationToken)
    {
        using var reader = new StreamReader(request.Body, System.Text.Encoding.UTF8, leaveOpen: true);
        var text = await reader.ReadToEndAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(text)) return default;
        return JsonSerializer.Deserialize<T>(text, JsonOptions);
    }
}
