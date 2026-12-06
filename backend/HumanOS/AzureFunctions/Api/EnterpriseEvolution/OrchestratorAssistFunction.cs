using System.Net;
using System.Text.Json;
using HumanOS.Agents.EnterpriseEvolution;
using HumanOS.Data;
using HumanOS.Services;
using HumanOS.Services.EnterpriseEvolution;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.EntityFrameworkCore;

namespace HumanOS.AzureFunctions.Api.EnterpriseEvolution;

public sealed class OrchestratorAssistRequest
{
    /// <summary>Wizard step id, e.g. "narrative".</summary>
    public string Step { get; set; } = string.Empty;

    public string Language { get; set; } = "es";

    /// <summary>Used only by the "narrative-field" step.</summary>
    public string? FieldLabel { get; set; }

    /// <summary>Used only by the "narrative-field" step — the user's current,
    /// unsaved text for that one field.</summary>
    public string? CurrentText { get; set; }

    /// <summary>Used only by the "narrative-field" step — the OTHER narrative
    /// fields already written by the user, for AI context.</summary>
    public List<NarrativeFieldSnapshot>? OtherFields { get; set; }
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
    private readonly ChangeScopeService _changeScopeService;
    private readonly IDbContextFactory<HumanOsDbContext>? _dbContextFactory;

    public OrchestratorAssistFunction(
        TransformationOrchestratorAgent orchestratorAgent,
        TransformationInitiativeService initiativeService,
        ChangeNarrativeVersionService narrativeService,
        PersonService personService,
        ChangeScopeService changeScopeService,
        IDbContextFactory<HumanOsDbContext>? dbContextFactory = null)
    {
        _orchestratorAgent = orchestratorAgent;
        _initiativeService = initiativeService;
        _narrativeService = narrativeService;
        _personService = personService;
        _changeScopeService = changeScopeService;
        _dbContextFactory = dbContextFactory;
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
        List<InventoryItem>? processInventory = null;
        List<InventoryItem>? technologyInventory = null;
        List<InventoryItem>? roleInventory = null;
        List<InventoryItem>? departmentInventory = null;
        List<string>? selectedProcesses = null;
        List<string>? selectedApplications = null;
        List<string>? selectedDepartments = null;

        if (stepKey is "scope-behavior" or "scope-processes" or "scope-applications" or "scope-departments" or "scope-roles" or "scope-cascade")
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

            if (_dbContextFactory is not null)
            {
                await using var db = await _dbContextFactory.CreateDbContextAsync(cancellationToken);

                processInventory = await db.ProcessDocuments
                    .AsNoTracking()
                    .Where(p => p.TenantId == initiative.TenantId)
                    .Select(p => new InventoryItem { Id = p.ProcessDocumentId, Title = p.Title, Kind = p.DocumentType })
                    .ToListAsync(cancellationToken);

                technologyInventory = await db.TechnologyApplications
                    .AsNoTracking()
                    .Include(a => a.Modules)
                        .ThenInclude(m => m.ScopedProcesses)
                            .ThenInclude(p => p.ProcessDocument)
                    .Include(a => a.Modules)
                        .ThenInclude(m => m.ScopedJobRoles)
                            .ThenInclude(r => r.JobRole)
                    .Include(a => a.Modules)
                        .ThenInclude(m => m.ScopedDepartments)
                            .ThenInclude(d => d.Department)
                    .Where(a => a.TenantId == initiative.TenantId)
                    .Select(a => new InventoryItem
                    {
                        Id = a.TechnologyApplicationId,
                        Title = a.Name,
                        Modules = a.Modules.Select(m => m.Name).ToList(),
                        ModuleDetails = a.Modules.Select(m => new ModuleInventoryItem
                        {
                            Name = m.Name,
                            Description = m.Description,
                            LinkedProcessTitles = m.ScopedProcesses.Select(p => p.ProcessDocument.Title).ToList(),
                        }).ToList(),
                    })
                    .ToListAsync(cancellationToken);

                roleInventory = await db.JobRoles
                    .AsNoTracking()
                    .Where(r => r.TenantId == initiative.TenantId)
                    .Select(r => new InventoryItem { Id = r.JobRoleId, Title = r.Title })
                    .ToListAsync(cancellationToken);

                departmentInventory = await db.Departments
                    .AsNoTracking()
                    .Where(d => d.TenantId == initiative.TenantId)
                    .Select(d => new InventoryItem { Id = d.DepartmentId, Title = d.Name })
                    .ToListAsync(cancellationToken);
            }

            // Cascade context: Applications/Departments/Roles candidate steps reason
            // about the SPECIFIC Processes/Applications/Departments the human already
            // accepted into scope (the "process is the root" model), not the whole
            // narrative/inventory in the abstract.
            if (stepKey is "scope-applications" or "scope-departments" or "scope-roles")
            {
                var existingScopes = await _changeScopeService.ListByInitiativeAsync(initiativeId, cancellationToken);

                selectedProcesses = existingScopes
                    .Where(s => s.ScopeTypeCode is "PROCESS" or "POLICY")
                    .Select(s => s.ScopeStatement)
                    .ToList();

                if (stepKey is "scope-departments" or "scope-roles")
                {
                    selectedApplications = existingScopes
                        .Where(s => s.ScopeTypeCode == "TECHNOLOGY"
                            && !s.ScopeStatement.Contains("[Review required]", StringComparison.OrdinalIgnoreCase))
                        .Select(s => s.ScopeStatement)
                        .ToList();
                }

                if (stepKey is "scope-roles")
                {
                    selectedDepartments = existingScopes
                        .Where(s => s.ScopeTypeCode == "DEPARTMENT")
                        .Select(s => s.ScopeStatement)
                        .ToList();
                }
            }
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
                    ProcessInventory = processInventory,
                    TechnologyInventory = technologyInventory,
                    RoleInventory = roleInventory,
                    DepartmentInventory = departmentInventory,
                    SelectedProcesses = selectedProcesses,
                    SelectedApplications = selectedApplications,
                    SelectedDepartments = selectedDepartments,
                    FieldLabel = body.FieldLabel,
                    CurrentText = body.CurrentText,
                    OtherFields = body.OtherFields,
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
