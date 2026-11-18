using System.Net;
using HumanOS.Contracts.People;
using HumanOS.Services;
using Microsoft.Azure.Functions.Worker.Http;

namespace HumanOS.AzureFunctions.Api.EnterpriseEvolution;

/// <summary>Resolves the Human OS <see cref="PersonResponse"/> acting on an
/// Enterprise Evolution request, from the same <c>X-Azure-OID</c>/
/// <c>X-Azure-TID</c> headers trusted by <see cref="GetMeFunction"/> (see its
/// TODO re: real bearer-token validation).
///
/// Every Enterprise Evolution write (Create/Update/Delete) needs a resolved
/// Person to stamp CreatedByPersonId/UpdatedByPersonId/ActorTenantUserPersonId
/// — this is a new, module-specific concern (no other HumanOS Service threads
/// an "acting person" through writes today), so it is centralized here instead
/// of being duplicated in every Function.</summary>
public static class ActingPersonResolver
{
    /// <summary>Returns the resolved Person, or an error HttpResponseData ready
    /// to return to the caller when the headers are missing/invalid or no
    /// Person exists for this identity.</summary>
    public static async Task<(PersonResponse? Person, HttpResponseData? ErrorResponse)> ResolveAsync(
        HttpRequestData request,
        PersonService personService,
        CancellationToken cancellationToken)
    {
        if (!request.Headers.TryGetValues("X-Azure-OID", out var oidValues) || string.IsNullOrWhiteSpace(oidValues.FirstOrDefault()))
        {
            var error = await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "MissingAzureOid", "The X-Azure-OID header is required.", cancellationToken);
            return (null, error);
        }

        if (!request.Headers.TryGetValues("X-Azure-TID", out var tidValues) || string.IsNullOrWhiteSpace(tidValues.FirstOrDefault()))
        {
            var error = await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "MissingAzureTid", "The X-Azure-TID header is required.", cancellationToken);
            return (null, error);
        }

        var person = await personService.GetByAzureIdentityAsync(oidValues.First(), tidValues.First(), cancellationToken);

        if (person is null)
        {
            var error = await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.NotFound, "PersonNotFound", "No Human OS account exists yet for this identity.", cancellationToken);
            return (null, error);
        }

        return (person, null);
    }
}
