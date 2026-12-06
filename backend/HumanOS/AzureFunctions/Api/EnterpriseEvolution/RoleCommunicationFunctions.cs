using System.Net;
using System.Text.Json;
using HumanOS.Contracts.EnterpriseEvolution;
using HumanOS.Services;
using HumanOS.Services.EnterpriseEvolution;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;

namespace HumanOS.AzureFunctions.Api.EnterpriseEvolution;

public sealed class GetRoleCommunicationWorkspaceFunction
{
    private readonly RoleCommunicationService _service;
    private readonly PersonService _personService;
    public GetRoleCommunicationWorkspaceFunction(RoleCommunicationService service, PersonService personService)
        { _service = service; _personService = personService; }

    [Function("GetRoleCommunicationWorkspace")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "enterprise-evolution/initiatives/{initiativeId:guid}/communications")]
        HttpRequestData request, Guid initiativeId, CancellationToken cancellationToken)
    {
        var (_, error) = await ActingPersonResolver.ResolveAsync(request, _personService, cancellationToken);
        if (error is not null) return error;
        var result = await _service.GetWorkspaceAsync(initiativeId, cancellationToken);
        return await FunctionResponseFactory.SuccessResponseAsync(request, result, cancellationToken: cancellationToken);
    }
}

public sealed class PrepareRoleCommunicationsFunction
{
    private readonly RoleCommunicationService _service;
    private readonly PersonService _personService;
    public PrepareRoleCommunicationsFunction(RoleCommunicationService service, PersonService personService)
        { _service = service; _personService = personService; }

    [Function("PrepareRoleCommunications")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "enterprise-evolution/initiatives/{initiativeId:guid}/communications/prepare")]
        HttpRequestData request, Guid initiativeId, CancellationToken cancellationToken)
    {
        var (person, error) = await ActingPersonResolver.ResolveAsync(request, _personService, cancellationToken);
        if (error is not null) return error;
        try
        {
            return await FunctionResponseFactory.SuccessResponseAsync(
                request, await _service.PrepareAsync(initiativeId, person!.PersonId, cancellationToken),
                cancellationToken: cancellationToken);
        }
        catch (InvalidOperationException ex)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "CommunicationPreparationFailed", ex.Message, cancellationToken);
        }
    }
}

public sealed class SendRoleCommunicationFunction
{
    private readonly RoleCommunicationService _service;
    private readonly PersonService _personService;
    public SendRoleCommunicationFunction(RoleCommunicationService service, PersonService personService)
        { _service = service; _personService = personService; }

    [Function("SendRoleCommunication")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "enterprise-evolution/communications/{assignmentId:guid}/send")]
        HttpRequestData request, Guid assignmentId, CancellationToken cancellationToken)
    {
        var (person, error) = await ActingPersonResolver.ResolveAsync(request, _personService, cancellationToken);
        if (error is not null) return error;
        try
        {
            return await FunctionResponseFactory.SuccessResponseAsync(
                request, await _service.SendAsync(assignmentId, person!.PersonId, cancellationToken),
                cancellationToken: cancellationToken);
        }
        catch (InvalidOperationException ex)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "CommunicationSendFailed", ex.Message, cancellationToken);
        }
    }
}

public sealed class GetMyRoleCommunicationsFunction
{
    private readonly RoleCommunicationService _service;
    private readonly PersonService _personService;
    public GetMyRoleCommunicationsFunction(RoleCommunicationService service, PersonService personService)
        { _service = service; _personService = personService; }

    [Function("GetMyRoleCommunications")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "me/role-communications")]
        HttpRequestData request, CancellationToken cancellationToken)
    {
        var (person, error) = await ActingPersonResolver.ResolveAsync(request, _personService, cancellationToken);
        if (error is not null) return error;
        return await FunctionResponseFactory.SuccessResponseAsync(
            request, await _service.GetMineAsync(person!.PersonId, cancellationToken),
            cancellationToken: cancellationToken);
    }
}

public sealed class OpenRoleCommunicationFunction
{
    private readonly RoleCommunicationService _service;
    private readonly PersonService _personService;
    public OpenRoleCommunicationFunction(RoleCommunicationService service, PersonService personService)
        { _service = service; _personService = personService; }

    [Function("OpenRoleCommunication")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "me/role-communications/{assignmentId:guid}/open")]
        HttpRequestData request, Guid assignmentId, CancellationToken cancellationToken)
    {
        var (person, error) = await ActingPersonResolver.ResolveAsync(request, _personService, cancellationToken);
        if (error is not null) return error;
        var audit = request.Headers.TryGetValues("User-Agent", out var agents) ? agents.FirstOrDefault() : null;
        return await FunctionResponseFactory.SuccessResponseAsync(
            request, await _service.OpenAsync(assignmentId, person!.PersonId, audit, cancellationToken),
            cancellationToken: cancellationToken);
    }
}

public sealed class AcknowledgeRoleCommunicationFunction
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };
    private readonly RoleCommunicationService _service;
    private readonly PersonService _personService;
    public AcknowledgeRoleCommunicationFunction(RoleCommunicationService service, PersonService personService)
        { _service = service; _personService = personService; }

    [Function("AcknowledgeRoleCommunication")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "me/role-communications/{assignmentId:guid}/acknowledge")]
        HttpRequestData request, Guid assignmentId, CancellationToken cancellationToken)
    {
        var (person, error) = await ActingPersonResolver.ResolveAsync(request, _personService, cancellationToken);
        if (error is not null) return error;
        var body = await JsonSerializer.DeserializeAsync<AcknowledgeRoleCommunicationRequest>(
            request.Body, JsonOptions, cancellationToken) ?? new();
        var userAgent = request.Headers.TryGetValues("User-Agent", out var agents) ? agents.FirstOrDefault() : null;
        var audit = JsonSerializer.Serialize(new { body.DeviceOrSessionInfo, userAgent });
        return await FunctionResponseFactory.SuccessResponseAsync(
            request, await _service.AcknowledgeAsync(assignmentId, person!.PersonId, audit, cancellationToken),
            cancellationToken: cancellationToken);
    }
}

public sealed class RequestRoleCommunicationClarificationFunction
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };
    private readonly RoleCommunicationService _service;
    private readonly PersonService _personService;
    public RequestRoleCommunicationClarificationFunction(RoleCommunicationService service, PersonService personService)
        { _service = service; _personService = personService; }

    [Function("RequestRoleCommunicationClarification")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "me/role-communications/{assignmentId:guid}/clarification")]
        HttpRequestData request, Guid assignmentId, CancellationToken cancellationToken)
    {
        var (person, error) = await ActingPersonResolver.ResolveAsync(request, _personService, cancellationToken);
        if (error is not null) return error;
        var body = await JsonSerializer.DeserializeAsync<ClarifyRoleCommunicationRequest>(
            request.Body, JsonOptions, cancellationToken) ?? new();
        return await FunctionResponseFactory.SuccessResponseAsync(
            request, await _service.RequestClarificationAsync(assignmentId, person!.PersonId, body.OptionalQuestion, cancellationToken),
            cancellationToken: cancellationToken);
    }
}

public sealed class CompleteRoleCommunicationClarificationFunction
{
    private readonly RoleCommunicationService _service;
    private readonly PersonService _personService;
    public CompleteRoleCommunicationClarificationFunction(RoleCommunicationService service, PersonService personService)
        { _service = service; _personService = personService; }

    [Function("CompleteRoleCommunicationClarification")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "enterprise-evolution/communication-clarifications/{requestId:guid}/complete")]
        HttpRequestData request, Guid requestId, CancellationToken cancellationToken)
    {
        var (person, error) = await ActingPersonResolver.ResolveAsync(request, _personService, cancellationToken);
        if (error is not null) return error;
        try
        {
            return await FunctionResponseFactory.SuccessResponseAsync(
                request, await _service.CompleteClarificationAsync(requestId, person!.PersonId, cancellationToken),
                cancellationToken: cancellationToken);
        }
        catch (InvalidOperationException ex)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "ClarificationCompletionFailed", ex.Message, cancellationToken);
        }
    }
}

public sealed class CancelRoleCommunicationFunction
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };
    private readonly RoleCommunicationService _service;
    private readonly PersonService _personService;
    public CancelRoleCommunicationFunction(RoleCommunicationService service, PersonService personService)
        { _service = service; _personService = personService; }

    [Function("CancelRoleCommunication")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "enterprise-evolution/communications/{assignmentId:guid}/cancel")]
        HttpRequestData request, Guid assignmentId, CancellationToken cancellationToken)
    {
        var (person, error) = await ActingPersonResolver.ResolveAsync(request, _personService, cancellationToken);
        if (error is not null) return error;
        var body = await JsonSerializer.DeserializeAsync<CancelRoleCommunicationRequest>(
            request.Body, JsonOptions, cancellationToken) ?? new();
        return await FunctionResponseFactory.SuccessResponseAsync(
            request, await _service.CancelAsync(assignmentId, body.Reason, person!.PersonId, cancellationToken),
            cancellationToken: cancellationToken);
    }

    public sealed class UpdateRoleCommunicationMessageFunction
    {
        private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };
        private readonly RoleCommunicationService _service;
        private readonly PersonService _personService;
        public UpdateRoleCommunicationMessageFunction(RoleCommunicationService service, PersonService personService)
            { _service = service; _personService = personService; }

        [Function("UpdateRoleCommunicationMessage")]
        public async Task<HttpResponseData> RunAsync(
            [HttpTrigger(AuthorizationLevel.Anonymous, "put", Route = "enterprise-evolution/communications/{assignmentId:guid}/manager-message")]
            HttpRequestData request, Guid assignmentId, CancellationToken cancellationToken)
        {
            var (person, error) = await ActingPersonResolver.ResolveAsync(request, _personService, cancellationToken);
            if (error is not null) return error;
            var body = await JsonSerializer.DeserializeAsync<UpdateRoleCommunicationMessageRequest>(
                request.Body, JsonOptions, cancellationToken) ?? new();
            try
            {
                return await FunctionResponseFactory.SuccessResponseAsync(
                    request, await _service.UpdateManagerMessageAsync(
                        assignmentId, body.ManagerMessage, person!.PersonId, cancellationToken),
                    cancellationToken: cancellationToken);
            }
            catch (InvalidOperationException ex)
            {
                return await FunctionResponseFactory.ErrorResponseAsync(
                    request, HttpStatusCode.BadRequest, "ManagerMessageUpdateFailed", ex.Message, cancellationToken);
            }
        }
    }
}
