using System.Net;
using System.Text.Json;
using HumanOS.Contracts.EnterpriseEvolution;
using HumanOS.Services;
using HumanOS.Services.EnterpriseEvolution;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;

namespace HumanOS.AzureFunctions.Api.EnterpriseEvolution;

/// <summary>POST /tenants/{tenantId}/enterprise-evolution/initiatives —
/// MVP Workflow Step 1 ("Create change").</summary>
public sealed class CreateTransformationInitiativeFunction
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    private readonly TransformationInitiativeService _initiativeService;
    private readonly PersonService _personService;

    public CreateTransformationInitiativeFunction(
        TransformationInitiativeService initiativeService,
        PersonService personService)
    {
        _initiativeService = initiativeService;
        _personService = personService;
    }

    [Function("CreateTransformationInitiative")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "tenants/{tenantId:guid}/enterprise-evolution/initiatives")]
        HttpRequestData request,
        Guid tenantId,
        CancellationToken cancellationToken)
    {
        var (person, errorResponse) = await ActingPersonResolver.ResolveAsync(request, _personService, cancellationToken);
        if (errorResponse is not null) return errorResponse;

        SaveTransformationInitiativeRequest? body;
        try
        {
            body = await JsonSerializer.DeserializeAsync<SaveTransformationInitiativeRequest>(request.Body, JsonOptions, cancellationToken);
        }
        catch (JsonException)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidJson", "The request body contains invalid JSON.", cancellationToken);
        }

        if (body is null || string.IsNullOrWhiteSpace(body.InitiativeName))
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InitiativeNameRequired", "The initiative name is required.", cancellationToken);
        }

        try
        {
            var initiative = await _initiativeService.CreateAsync(tenantId, body, person!.PersonId, cancellationToken);
            return await FunctionResponseFactory.CreatedResponseAsync(request, initiative, cancellationToken);
        }
        catch (InvalidOperationException ex)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidTransformationInitiative", ex.Message, cancellationToken);
        }
    }
}
