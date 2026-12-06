using System.Net;
using System.Text.Json;
using HumanOS.Contracts.EnterpriseEvolution;
using HumanOS.Services;
using HumanOS.Services.EnterpriseEvolution;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;

namespace HumanOS.AzureFunctions.Api.EnterpriseEvolution;

/// <summary>Clean, top-level replacement for the legacy GetGapAnalysis endpoint.
/// Kept in a dedicated file because the old monolithic metadata entry was
/// generated with an invalid nested-class entry point.</summary>
public sealed class GetGapAnalysisReadFunction
{
    private readonly ProjectPlanningService _service;

    public GetGapAnalysisReadFunction(ProjectPlanningService service)
    {
        _service = service;
    }

    public sealed class GenerateGapAnalysisFunction
    {
        private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };
        private readonly ProjectPlanningService _service;
        private readonly PersonService _personService;

        public GenerateGapAnalysisFunction(ProjectPlanningService service, PersonService personService)
        {
            _service = service;
            _personService = personService;
        }

        [Function("GenerateGapAnalysis")]
        public async Task<HttpResponseData> RunAsync(
            [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "enterprise-evolution/project-plan/action-items/{projectActionItemId:guid}/gap-analysis")]
            HttpRequestData request,
            Guid projectActionItemId,
            CancellationToken cancellationToken)
        {
            var (person, errorResponse) = await ActingPersonResolver.ResolveAsync(request, _personService, cancellationToken);
            if (errorResponse is not null) return errorResponse;
            GenerateGapAnalysisRequest? body;
            try
            {
                body = await JsonSerializer.DeserializeAsync<GenerateGapAnalysisRequest>(request.Body, JsonOptions, cancellationToken);
            }
            catch (JsonException)
            {
                return await FunctionResponseFactory.ErrorResponseAsync(
                    request, HttpStatusCode.BadRequest, "InvalidJson", "The request body contains invalid JSON.", cancellationToken);
            }
            if (body is null || body.BeforeArtifactId == Guid.Empty || body.AfterArtifactId == Guid.Empty)
            {
                return await FunctionResponseFactory.ErrorResponseAsync(
                    request, HttpStatusCode.BadRequest, "BodyRequired", "BeforeArtifactId and AfterArtifactId are required.", cancellationToken);
            }
            try
            {
                var language = request.Query["language"] ?? "es";
                var result = await _service.GenerateGapAnalysisAsync(
                    projectActionItemId, body, person!.PersonId, language!, cancellationToken);
                return await FunctionResponseFactory.SuccessResponseAsync(request, result, cancellationToken: cancellationToken);
            }
            catch (InvalidOperationException ex)
            {
                return await FunctionResponseFactory.ErrorResponseAsync(
                    request, HttpStatusCode.BadRequest, "InvalidGapAnalysis", ex.Message, cancellationToken);
            }
        }
    }

    public sealed class UpdateGapAnalysisImpactedRolesFunction
    {
        private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };
        private readonly ProjectPlanningService _service;
        private readonly PersonService _personService;

        public UpdateGapAnalysisImpactedRolesFunction(ProjectPlanningService service, PersonService personService)
        {
            _service = service;
            _personService = personService;
        }

        [Function("UpdateGapAnalysisImpactedRoles")]
        public async Task<HttpResponseData> RunAsync(
            [HttpTrigger(AuthorizationLevel.Anonymous, "put", Route = "enterprise-evolution/project-plan/gap-analysis/{projectActionItemGapAnalysisId:guid}/impacted-roles")]
            HttpRequestData request,
            Guid projectActionItemGapAnalysisId,
            CancellationToken cancellationToken)
        {
            var (person, errorResponse) = await ActingPersonResolver.ResolveAsync(request, _personService, cancellationToken);
            if (errorResponse is not null) return errorResponse;
            UpdateGapAnalysisImpactedRolesRequest? body;
            try
            {
                body = await JsonSerializer.DeserializeAsync<UpdateGapAnalysisImpactedRolesRequest>(
                    request.Body, JsonOptions, cancellationToken);
            }
            catch (JsonException)
            {
                return await FunctionResponseFactory.ErrorResponseAsync(
                    request, HttpStatusCode.BadRequest, "InvalidJson", "The request body contains invalid JSON.", cancellationToken);
            }
            if (body is null)
            {
                return await FunctionResponseFactory.ErrorResponseAsync(
                    request, HttpStatusCode.BadRequest, "BodyRequired", "ImpactedRoles is required.", cancellationToken);
            }
            try
            {
                var result = await _service.UpdateGapAnalysisImpactedRolesAsync(
                    projectActionItemGapAnalysisId, body, person!.PersonId, cancellationToken);
                return await FunctionResponseFactory.SuccessResponseAsync(request, result, cancellationToken: cancellationToken);
            }
            catch (InvalidOperationException ex)
            {
                return await FunctionResponseFactory.ErrorResponseAsync(
                    request, HttpStatusCode.BadRequest, "InvalidGapAnalysis", ex.Message, cancellationToken);
            }
        }
    }

    [Function("GetGapAnalysis")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "enterprise-evolution/project-plan/action-items/{projectActionItemId:guid}/gap-analysis")]
        HttpRequestData request,
        Guid projectActionItemId,
        CancellationToken cancellationToken)
    {
        var result = await _service.GetGapAnalysisAsync(projectActionItemId, cancellationToken);
        if (result is null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request,
                HttpStatusCode.NotFound,
                "GapAnalysisNotFound",
                $"No Gap Analysis has been generated yet for ProjectActionItem {projectActionItemId}.",
                cancellationToken);
        }

        return await FunctionResponseFactory.SuccessResponseAsync(request, result, cancellationToken: cancellationToken);
    }
}
