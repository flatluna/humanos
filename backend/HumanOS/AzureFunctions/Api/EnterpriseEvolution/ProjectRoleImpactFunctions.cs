using System.Net;
using System.Text.Json;
using HumanOS.Contracts.EnterpriseEvolution;
using HumanOS.Services;
using HumanOS.Services.EnterpriseEvolution;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;

namespace HumanOS.AzureFunctions.Api.EnterpriseEvolution;

public sealed class ValidateProjectRoleImpactFunction
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };
    private readonly ProjectPlanningService _service;
    private readonly PersonService _personService;

    public ValidateProjectRoleImpactFunction(ProjectPlanningService service, PersonService personService)
    {
        _service = service;
        _personService = personService;
    }

    [Function("ValidateProjectRoleImpact")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "enterprise-evolution/project-plan/role-impacts/{projectRoleImpactId:guid}/validate")]
        HttpRequestData request,
        Guid projectRoleImpactId,
        CancellationToken cancellationToken)
    {
        var (person, errorResponse) = await ActingPersonResolver.ResolveAsync(request, _personService, cancellationToken);
        if (errorResponse is not null) return errorResponse;
        var body = await JsonSerializer.DeserializeAsync<ReviewProjectRoleImpactRequest>(
            request.Body, JsonOptions, cancellationToken) ?? new ReviewProjectRoleImpactRequest();
        try
        {
            var result = await _service.ValidateProjectRoleImpactAsync(
                projectRoleImpactId, body, person!.PersonId, cancellationToken);
            return await FunctionResponseFactory.SuccessResponseAsync(request, result, cancellationToken: cancellationToken);
        }
        catch (InvalidOperationException ex)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidRoleImpactValidation", ex.Message, cancellationToken);
        }
    }
}

public sealed class ApproveProjectRoleImpactFunction
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };
    private readonly ProjectPlanningService _service;
    private readonly PersonService _personService;

    public ApproveProjectRoleImpactFunction(ProjectPlanningService service, PersonService personService)
    {
        _service = service;
        _personService = personService;
    }

    [Function("ApproveProjectRoleImpact")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "enterprise-evolution/project-plan/role-impacts/{projectRoleImpactId:guid}/approve")]
        HttpRequestData request,
        Guid projectRoleImpactId,
        CancellationToken cancellationToken)
    {
        var (person, errorResponse) = await ActingPersonResolver.ResolveAsync(request, _personService, cancellationToken);
        if (errorResponse is not null) return errorResponse;
        var body = await JsonSerializer.DeserializeAsync<ReviewProjectRoleImpactRequest>(
            request.Body, JsonOptions, cancellationToken) ?? new ReviewProjectRoleImpactRequest();
        try
        {
            var result = await _service.ApproveProjectRoleImpactAsync(
                projectRoleImpactId, body, person!.PersonId, cancellationToken);
            return await FunctionResponseFactory.SuccessResponseAsync(request, result, cancellationToken: cancellationToken);
        }
        catch (InvalidOperationException ex)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidRoleImpactApproval", ex.Message, cancellationToken);
        }
    }
}

public sealed class RejectProjectRoleImpactFunction
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };
    private readonly ProjectPlanningService _service;
    private readonly PersonService _personService;

    public RejectProjectRoleImpactFunction(ProjectPlanningService service, PersonService personService)
    {
        _service = service;
        _personService = personService;
    }

    [Function("RejectProjectRoleImpact")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "enterprise-evolution/project-plan/role-impacts/{projectRoleImpactId:guid}/reject")]
        HttpRequestData request,
        Guid projectRoleImpactId,
        CancellationToken cancellationToken)
    {
        var (person, errorResponse) = await ActingPersonResolver.ResolveAsync(request, _personService, cancellationToken);
        if (errorResponse is not null) return errorResponse;
        var body = await JsonSerializer.DeserializeAsync<ReviewProjectRoleImpactRequest>(
            request.Body, JsonOptions, cancellationToken) ?? new ReviewProjectRoleImpactRequest();
        try
        {
            var result = await _service.RejectProjectRoleImpactAsync(
                projectRoleImpactId, body, person!.PersonId, cancellationToken);
            return await FunctionResponseFactory.SuccessResponseAsync(request, result, cancellationToken: cancellationToken);
        }
        catch (InvalidOperationException ex)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidRoleImpactRejection", ex.Message, cancellationToken);
        }
    }
}
