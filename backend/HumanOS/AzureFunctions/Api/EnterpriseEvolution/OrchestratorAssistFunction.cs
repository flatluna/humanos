using System.Net;
using System.Text.Json;
using HumanOS.Agents.EnterpriseEvolution;
using HumanOS.Services;
using HumanOS.Services.EnterpriseEvolution;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;

namespace HumanOS.AzureFunctions.Api.EnterpriseEvolution;

public sealed class OrchestratorAssistRequest
{
    /// <summary>Wizard step id, e.g. "narrative".</summary>
    public string Step { get; set; } = string.Empty;

    public string Language { get; set; } = "es";
}

/// <summary>POST /enterprise-evolution/initiatives/{initiativeId}/orchestrator/assist —
/// the single entry point the wizard calls to ask the agentic layer for help on any
/// step. Loads the initiative, delegates to <see cref="TransformationOrchestratorAgent"/>,
/// and returns its sub-agent's proposal. Never writes anything — the human reviews and
/// explicitly saves via the step's own CRUD endpoint afterwards.</summary>
public sealed class OrchestratorAssistFunction
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    private readonly TransformationOrchestratorAgent _orchestratorAgent;
    private readonly TransformationInitiativeService _initiativeService;
    private readonly ChangeNarrativeVersionService _narrativeService;
    private readonly PersonService _personService;

    public OrchestratorAssistFunction(
        TransformationOrchestratorAgent orchestratorAgent,
        TransformationInitiativeService initiativeService,
        ChangeNarrativeVersionService narrativeService,
        PersonService personService)
    {
        _orchestratorAgent = orchestratorAgent;
        _initiativeService = initiativeService;
        _narrativeService = narrativeService;
        _personService = personService;
    }

    [Function("OrchestratorAssist")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "enterprise-evolution/initiatives/{initiativeId:guid}/orchestrator/assist")]
        HttpRequestData request,
        Guid initiativeId,
        CancellationToken cancellationToken)
    {
        var (person, errorResponse) = await ActingPersonResolver.ResolveAsync(request, _personService, cancellationToken);
        if (errorResponse is not null) return errorResponse;

        if (!_orchestratorAgent.IsConfigured)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.ServiceUnavailable, "AgentNotConfigured",
                "The Transformation Orchestrator agent is not configured (missing Azure OpenAI settings).", cancellationToken);
        }

        OrchestratorAssistRequest? body;
        try
        {
            body = await JsonSerializer.DeserializeAsync<OrchestratorAssistRequest>(request.Body, JsonOptions, cancellationToken);
        }
        catch (JsonException)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "InvalidJson", "The request body contains invalid JSON.", cancellationToken);
        }

        if (body is null || string.IsNullOrWhiteSpace(body.Step))
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "StepRequired", "The 'step' field is required.", cancellationToken);
        }

        var initiative = await _initiativeService.GetByIdAsync(initiativeId, cancellationToken);
        if (initiative is null)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.NotFound, "TransformationInitiativeNotFound", "The requested initiative was not found.", cancellationToken);
        }

        var stepKey = body.Step.Trim().ToLowerInvariant();

        string? changeStatement = null;
        string? notChangingStatement = null;
        string? whyNow = null;
        string? problemOpportunity = null;

        if (stepKey == "scope-behavior")
        {
            var draftNarrative = await _narrativeService.GetDraftByInitiativeIdAsync(initiativeId, cancellationToken);
            if (draftNarrative is null)
            {
                return await FunctionResponseFactory.ErrorResponseAsync(
                    request, HttpStatusCode.BadRequest, "NarrativeRequired",
                    "Save the Narrative step before asking for Scope & Behavior assistance.", cancellationToken);
            }

            changeStatement = draftNarrative.ChangeStatement;
            notChangingStatement = draftNarrative.NotChangingStatement;
            whyNow = draftNarrative.WhyNow;
            problemOpportunity = draftNarrative.ProblemOpportunity;
        }

        try
        {
            var result = await _orchestratorAgent.AssistAsync(
                new TransformationOrchestratorRequest
                {
                    Step = body.Step,
                    InitiativeName = initiative.InitiativeName,
                    Summary = initiative.Summary,
                    SponsorDisplayName = initiative.SponsorDisplayName,
                    TransformationLeadDisplayName = initiative.TransformationLeadDisplayName,
                    RequestingDepartmentName = initiative.RequestingDepartmentName,
                    ProposedStartDate = initiative.ProposedStartDate?.ToString("yyyy-MM-dd"),
                    TargetEffectiveDate = initiative.TargetEffectiveDate?.ToString("yyyy-MM-dd"),
                    ChangeStatement = changeStatement,
                    NotChangingStatement = notChangingStatement,
                    WhyNow = whyNow,
                    ProblemOpportunity = problemOpportunity,
                    Language = body.Language,
                },
                cancellationToken);

            return await FunctionResponseFactory.SuccessResponseAsync(request, result, cancellationToken: cancellationToken);
        }
        catch (InvalidOperationException ex)
        {
            return await FunctionResponseFactory.ErrorResponseAsync(
                request, HttpStatusCode.BadRequest, "OrchestratorStepNotSupported", ex.Message, cancellationToken);
        }
    }
}
