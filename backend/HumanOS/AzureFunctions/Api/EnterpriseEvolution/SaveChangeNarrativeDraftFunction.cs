using System.Net;
using System.Text.Json;
using HumanOS.Contracts.EnterpriseEvolution;
using HumanOS.Services;
using HumanOS.Services.EnterpriseEvolution;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;

namespace HumanOS.AzureFunctions.Api.EnterpriseEvolution;

/// <summary>PUT /enterprise-evolution/initiatives/{initiativeId}/narrative-draft —
/// creates the v1 draft if none exists yet, otherwise updates the existing DRAFT
/// version in place. See <see cref="ChangeNarrativeVersionService.SaveDraftAsync"/>.</summary>
public sealed class SaveChangeNarrativeDraftFunction
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    private readonly ChangeNarrativeVersionService _narrativeService;
    private readonly PersonService _personService;

    public SaveChangeNarrativeDraftFunction(
        ChangeNarrativeVersionService narrativeService,
        PersonService personService)
    {
        _narrativeService = narrativeService;
        _personService = personService;
    }

    [Function("SaveChangeNarrativeDraft")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "put", Route = "enterprise-evolution/initiatives/{initiativeId:guid}/narrative-draft")]
        HttpRequestData request,
        Guid initiativeId,
        CancellationToken cancellationToken)
    {
        var (person, errorResponse) = await ActingPersonResolver.ResolveAsync(request, _personService, cancellationToken);
        if (errorResponse is not null) return errorResponse;

        SaveChangeNarrativeVersionRequest? body;
        try
        {
            body = await JsonSerializer.DeserializeAsync<SaveChangeNarrativeVersionRequest>(request.Body, JsonOptions, cancellationToken);
        }
        catch (JsonException)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidJson", "The request body contains invalid JSON.", cancellationToken);
        }

        if (body is null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "BodyRequired", "Request body is required.", cancellationToken);
        }

        try
        {
            var draft = await _narrativeService.SaveDraftAsync(initiativeId, body, person!.PersonId, cancellationToken);
            return await FunctionResponseFactory.SuccessResponseAsync(request, draft, cancellationToken: cancellationToken);
        }
        catch (InvalidOperationException ex)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidChangeNarrativeVersion", ex.Message, cancellationToken);
        }
    }
}
