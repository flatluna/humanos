using System.Net;
using HumanOS.Services;
using HumanOS.Services.EnterpriseEvolution;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;

namespace HumanOS.AzureFunctions.Api.EnterpriseEvolution;

/// <summary>GET /enterprise-evolution/initiatives/{initiativeId}/narrative-draft —
/// returns the current DRAFT ChangeNarrativeVersion, or 404 if none exists yet
/// (MVP Workflow Step 2, before the user has saved anything).</summary>
public sealed class GetChangeNarrativeDraftFunction
{
    private readonly ChangeNarrativeVersionService _narrativeService;
    private readonly PersonService _personService;

    public GetChangeNarrativeDraftFunction(
        ChangeNarrativeVersionService narrativeService,
        PersonService personService)
    {
        _narrativeService = narrativeService;
        _personService = personService;
    }

    [Function("GetChangeNarrativeDraft")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "enterprise-evolution/initiatives/{initiativeId:guid}/narrative-draft")]
        HttpRequestData request,
        Guid initiativeId,
        CancellationToken cancellationToken)
    {
        var (person, errorResponse) = await ActingPersonResolver.ResolveAsync(request, _personService, cancellationToken);
        if (errorResponse is not null) return errorResponse;

        var draft = await _narrativeService.GetDraftByInitiativeIdAsync(initiativeId, cancellationToken);

        if (draft is null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.NotFound, "ChangeNarrativeDraftNotFound", "No narrative draft exists yet for this initiative.", cancellationToken);
        }

        return await FunctionResponseFactory.SuccessResponseAsync(request, draft, cancellationToken: cancellationToken);
    }
}
