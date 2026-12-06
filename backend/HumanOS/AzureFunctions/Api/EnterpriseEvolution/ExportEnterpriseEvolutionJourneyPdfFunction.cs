using System.Net;
using HumanOS.Services;
using HumanOS.Services.EnterpriseEvolution;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;

namespace HumanOS.AzureFunctions.Api.EnterpriseEvolution;

public sealed class ExportEnterpriseEvolutionJourneyPdfFunction
{
    private readonly EnterpriseEvolutionJourneyPdfService _pdfService;
    private readonly PersonService _personService;

    public ExportEnterpriseEvolutionJourneyPdfFunction(
        EnterpriseEvolutionJourneyPdfService pdfService,
        PersonService personService)
    {
        _pdfService = pdfService;
        _personService = personService;
    }

    [Function("ExportEnterpriseEvolutionJourneyPdf")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "enterprise-evolution/initiatives/{initiativeId:guid}/journey-pdf")]
        HttpRequestData request,
        Guid initiativeId,
        CancellationToken cancellationToken)
    {
        var (_, errorResponse) = await ActingPersonResolver.ResolveAsync(request, _personService, cancellationToken);
        if (errorResponse is not null) return errorResponse;

        try
        {
            var (bytes, fileName) = await _pdfService.GenerateAsync(initiativeId, cancellationToken);
            var response = request.CreateResponse(HttpStatusCode.OK);
            response.Headers.Add("Content-Type", "application/pdf");
            response.Headers.Add("Content-Disposition", $"attachment; filename=\"{fileName}\"");
            await response.WriteBytesAsync(bytes, cancellationToken);
            return response;
        }
        catch (InvalidOperationException ex)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "JourneyPdfError", ex.Message, cancellationToken);
        }
    }
}
