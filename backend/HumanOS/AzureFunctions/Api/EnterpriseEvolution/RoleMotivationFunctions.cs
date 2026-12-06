using System.Net;
using System.Text.Json;
using HumanOS.Contracts.EnterpriseEvolution;
using HumanOS.Services;
using HumanOS.Services.EnterpriseEvolution;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;

namespace HumanOS.AzureFunctions.Api.EnterpriseEvolution;

public sealed class GetRoleMotivationQuestionnairesFunction
{
    private readonly RoleMotivationService _service;
    private readonly PersonService _people;
    public GetRoleMotivationQuestionnairesFunction(RoleMotivationService service, PersonService people)
        { _service = service; _people = people; }
    [Function("GetRoleMotivationQuestionnaires")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "enterprise-evolution/initiatives/{initiativeId:guid}/motivation-questionnaires")]
        HttpRequestData request, Guid initiativeId, CancellationToken cancellationToken)
    {
        var (_, error) = await ActingPersonResolver.ResolveAsync(request, _people, cancellationToken);
        if (error is not null) return error;
        return await FunctionResponseFactory.SuccessResponseAsync(
            request, await _service.ListAsync(initiativeId, cancellationToken), cancellationToken: cancellationToken);
    }
}

public sealed class GenerateRoleMotivationQuestionnaireFunction
{
    private readonly RoleMotivationService _service;
    private readonly PersonService _people;
    public GenerateRoleMotivationQuestionnaireFunction(RoleMotivationService service, PersonService people)
        { _service = service; _people = people; }
    [Function("GenerateRoleMotivationQuestionnaire")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "enterprise-evolution/role-cards/{roleCardId:guid}/motivation-questionnaire")]
        HttpRequestData request, Guid roleCardId, CancellationToken cancellationToken)
    {
        var (person, error) = await ActingPersonResolver.ResolveAsync(request, _people, cancellationToken);
        if (error is not null) return error;
        var language = request.Query["language"] ?? "en";
        try
        {
            return await FunctionResponseFactory.SuccessResponseAsync(
                request, await _service.GenerateAsync(roleCardId, language!, person!.PersonId, cancellationToken),
                cancellationToken: cancellationToken);
        }
        catch (InvalidOperationException ex)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(request, HttpStatusCode.BadRequest,
                "MotivationQuestionnaireFailed", ex.Message, cancellationToken);
        }
    }
}

public sealed class ApproveRoleMotivationQuestionnaireFunction
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };
    private readonly RoleMotivationService _service;
    private readonly PersonService _people;
    public ApproveRoleMotivationQuestionnaireFunction(RoleMotivationService service, PersonService people)
        { _service = service; _people = people; }
    [Function("ApproveRoleMotivationQuestionnaire")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "enterprise-evolution/motivation-questionnaires/{questionnaireId:guid}/approve")]
        HttpRequestData request, Guid questionnaireId, CancellationToken cancellationToken)
    {
        var (person, error) = await ActingPersonResolver.ResolveAsync(request, _people, cancellationToken);
        if (error is not null) return error;
        var body = await JsonSerializer.DeserializeAsync<ApproveRoleMotivationRequest>(
            request.Body, JsonOptions, cancellationToken) ?? new();
        return await FunctionResponseFactory.SuccessResponseAsync(
            request, await _service.ApproveAsync(questionnaireId, body, person!.PersonId, cancellationToken),
            cancellationToken: cancellationToken);
    }

    public sealed class UpdateRoleMotivationQuestionnaireFunction
    {
        private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };
        private readonly RoleMotivationService _service;
        private readonly PersonService _people;
        public UpdateRoleMotivationQuestionnaireFunction(RoleMotivationService service, PersonService people)
            { _service = service; _people = people; }

        [Function("UpdateRoleMotivationQuestionnaire")]
        public async Task<HttpResponseData> RunAsync(
            [HttpTrigger(AuthorizationLevel.Anonymous, "put", Route = "enterprise-evolution/motivation-questionnaires/{questionnaireId:guid}")]
            HttpRequestData request, Guid questionnaireId, CancellationToken cancellationToken)
        {
            var (person, error) = await ActingPersonResolver.ResolveAsync(request, _people, cancellationToken);
            if (error is not null) return error;
            try
            {
                var body = await JsonSerializer.DeserializeAsync<UpdateRoleMotivationQuestionnaireRequest>(
                    request.Body, JsonOptions, cancellationToken) ?? new();
                return await FunctionResponseFactory.SuccessResponseAsync(
                    request, await _service.UpdateDraftAsync(questionnaireId, body, person!.PersonId, cancellationToken),
                    cancellationToken: cancellationToken);
            }
            catch (InvalidOperationException ex)
            {
                return await FunctionResponseFactory.ErrorResponseAsync(request, HttpStatusCode.BadRequest,
                    "MotivationQuestionnaireUpdateFailed", ex.Message, cancellationToken);
            }
        }
    }
}

public sealed class StartRoleMotivationParticipationFunction
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };
    private readonly RoleMotivationService _service;
    private readonly PersonService _people;
    public StartRoleMotivationParticipationFunction(RoleMotivationService service, PersonService people)
        { _service = service; _people = people; }

    [Function("StartRoleMotivationParticipation")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "me/motivation-questionnaires/{questionnaireId:guid}/start")]
        HttpRequestData request, Guid questionnaireId, CancellationToken cancellationToken)
    {
        var (person, error) = await ActingPersonResolver.ResolveAsync(request, _people, cancellationToken);
        if (error is not null) return error;
        try
        {
            var body = await JsonSerializer.DeserializeAsync<StartRoleMotivationRequest>(
                request.Body, JsonOptions, cancellationToken) ?? new();
            return await FunctionResponseFactory.SuccessResponseAsync(
                request, await _service.StartParticipationAsync(questionnaireId, body, person!.PersonId, cancellationToken),
                cancellationToken: cancellationToken);
        }

        catch (InvalidOperationException ex)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(request, HttpStatusCode.BadRequest,
                "MotivationStartFailed", ex.Message, cancellationToken);
        }
    }
}

public sealed class GetRoleMotivationResultsFunction
{
    private readonly RoleMotivationService _service;
    private readonly PersonService _people;
    public GetRoleMotivationResultsFunction(RoleMotivationService service, PersonService people)
        { _service = service; _people = people; }

    [Function("GetRoleMotivationResults")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "enterprise-evolution/initiatives/{initiativeId:guid}/motivation-results")]
        HttpRequestData request, Guid initiativeId, CancellationToken cancellationToken)
    {
        var (_, error) = await ActingPersonResolver.ResolveAsync(request, _people, cancellationToken);
        if (error is not null) return error;
        return await FunctionResponseFactory.SuccessResponseAsync(
            request, await _service.ListResultsAsync(initiativeId, cancellationToken), cancellationToken: cancellationToken);
    }
}

public sealed class GetRoleMotivationParticipationFunction
{
    private readonly RoleMotivationService _service;
    private readonly PersonService _people;
    public GetRoleMotivationParticipationFunction(RoleMotivationService service, PersonService people)
        { _service = service; _people = people; }

    [Function("GetRoleMotivationParticipation")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "me/motivation-questionnaires/{questionnaireId:guid}/participation")]
        HttpRequestData request, Guid questionnaireId, CancellationToken cancellationToken)
    {
        var (person, error) = await ActingPersonResolver.ResolveAsync(request, _people, cancellationToken);
        if (error is not null) return error;
        var assignmentText = request.Query["communicationAssignmentId"];
        if (!Guid.TryParse(assignmentText, out var assignmentId))
            return await FunctionResponseFactory.ErrorResponseAsync(request, HttpStatusCode.BadRequest,
                "InvalidCommunicationAssignment", "communicationAssignmentId is required.", cancellationToken);
        return await FunctionResponseFactory.SuccessResponseAsync(
            request, await _service.GetParticipationAsync(questionnaireId, assignmentId, person!.PersonId, cancellationToken),
            cancellationToken: cancellationToken);
    }
}

public sealed class SubmitRoleMotivationAnswersFunction
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };
    private readonly RoleMotivationService _service;
    private readonly PersonService _people;
    public SubmitRoleMotivationAnswersFunction(RoleMotivationService service, PersonService people)
        { _service = service; _people = people; }

    [Function("SubmitRoleMotivationAnswers")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "me/motivation-responses/{responseId:guid}/answers")]
        HttpRequestData request, Guid responseId, CancellationToken cancellationToken)
    {
        var (person, error) = await ActingPersonResolver.ResolveAsync(request, _people, cancellationToken);
        if (error is not null) return error;
        try
        {
            var body = await JsonSerializer.DeserializeAsync<SubmitRoleMotivationRequest>(
                request.Body, JsonOptions, cancellationToken) ?? new();
            return await FunctionResponseFactory.SuccessResponseAsync(
                request, await _service.SubmitAnswersAsync(responseId, body, person!.PersonId, cancellationToken),
                cancellationToken: cancellationToken);
        }
        catch (InvalidOperationException ex)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(request, HttpStatusCode.BadRequest,
                "MotivationSubmissionFailed", ex.Message, cancellationToken);
        }
    }
}
