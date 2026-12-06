using System.Net;
using HumanOS.Services;
using HumanOS.Services.EnterpriseEvolution;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;

namespace HumanOS.AzureFunctions.Api.EnterpriseEvolution;

public sealed class DeleteProjectMilestoneFunction
{
    private readonly ProjectPlanningService _service;
    private readonly PersonService _personService;

    public DeleteProjectMilestoneFunction(ProjectPlanningService service, PersonService personService)
    {
        _service = service;
        _personService = personService;
    }

    [Function("DeleteProjectMilestone")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "delete", Route = "enterprise-evolution/project-plan/milestones/{projectMilestoneId:guid}")]
        HttpRequestData request,
        Guid projectMilestoneId,
        CancellationToken cancellationToken)
    {
        var (person, errorResponse) = await ActingPersonResolver.ResolveAsync(request, _personService, cancellationToken);
        if (errorResponse is not null) return errorResponse;
        try
        {
            await _service.DeleteMilestoneAsync(projectMilestoneId, person!.PersonId, cancellationToken);
            return request.CreateResponse(HttpStatusCode.NoContent);
        }
        catch (InvalidOperationException ex)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidProjectMilestone", ex.Message, cancellationToken);
        }
    }
}
