using System.Net;
using HumanOS.Services;
using HumanOS.Services.EnterpriseEvolution;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;

namespace HumanOS.AzureFunctions.Api.EnterpriseEvolution;

/// <summary>DELETE /enterprise-evolution/initiatives/{initiativeId} —
/// soft-deletes a Transformation Initiative.</summary>
public sealed class DeleteTransformationInitiativeFunction
{
    private readonly TransformationInitiativeService _initiativeService;
    private readonly PersonService _personService;

    public DeleteTransformationInitiativeFunction(
        TransformationInitiativeService initiativeService,
        PersonService personService)
    {
        _initiativeService = initiativeService;
        _personService = personService;
    }

    [Function("DeleteTransformationInitiative")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "delete", Route = "enterprise-evolution/initiatives/{initiativeId:guid}")]
        HttpRequestData request,
        Guid initiativeId,
        CancellationToken cancellationToken)
    {
        var (person, errorResponse) = await ActingPersonResolver.ResolveAsync(request, _personService, cancellationToken);
        if (errorResponse is not null) return errorResponse;

        var deactivated = await _initiativeService.DeactivateAsync(initiativeId, person!.PersonId, cancellationToken);

        if (!deactivated)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.NotFound, "TransformationInitiativeNotFound", "The requested initiative was not found.", cancellationToken);
        }

        return request.CreateResponse(HttpStatusCode.NoContent);
    }
}
