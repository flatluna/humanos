using System.Net;
using System.Text.Json;
using HumanOS.Contracts.EnterpriseEvolution;
using HumanOS.Services;
using HumanOS.Services.EnterpriseEvolution;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;

namespace HumanOS.AzureFunctions.Api.EnterpriseEvolution;

/// <summary>PUT /enterprise-evolution/initiatives/{initiativeId} — updates
/// the mutable fields of a Transformation Initiative. Status/lifecycle stage
/// are not editable here (see MVP-WORKFLOW.md).</summary>
public sealed class UpdateTransformationInitiativeFunction
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    private readonly TransformationInitiativeService _initiativeService;
    private readonly PersonService _personService;

    public UpdateTransformationInitiativeFunction(
        TransformationInitiativeService initiativeService,
        PersonService personService)
    {
        _initiativeService = initiativeService;
        _personService = personService;
    }

    [Function("UpdateTransformationInitiative")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "put", Route = "enterprise-evolution/initiatives/{initiativeId:guid}")]
        HttpRequestData request,
        Guid initiativeId,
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
            var initiative = await _initiativeService.UpdateAsync(initiativeId, body, person!.PersonId, cancellationToken);

            if (initiative is null)
            {
                return await FunctionResponseFactory.ErrorResponseAsync(
                    request, HttpStatusCode.NotFound, "TransformationInitiativeNotFound", "The requested initiative was not found.", cancellationToken);
            }

            return await FunctionResponseFactory.SuccessResponseAsync(request, initiative, cancellationToken: cancellationToken);
        }
        catch (InvalidOperationException ex)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidTransformationInitiative", ex.Message, cancellationToken);
        }
    }
}
