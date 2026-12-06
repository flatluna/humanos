using System.ComponentModel;
using System.Text.Json;
using Azure.AI.OpenAI;
using Azure.Identity;
using HumanOS.Data;
using HumanOS.EnterpriseEvolution.Capabilities.Models;
using HumanOS.EnterpriseEvolution.ChangeNarrative.Models;
using HumanOS.EnterpriseEvolution.ProjectPlanning.Models;
using HumanOS.Models.OrgStructure;
using HumanOS.Models.People;
using HumanOS.Models.Processes;
using Microsoft.Agents.AI;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using OpenAI.Chat;

namespace HumanOS.Agents.EnterpriseEvolution;

public sealed class RoleCardDraftActionProposal
{
    public string ActionStatement { get; set; } = string.Empty;
    public string ExpectedEvidence { get; set; } = string.Empty;
    public List<string> RelatedChangeTopics { get; set; } = [];
    public List<Guid> SuggestedCapabilityIds { get; set; } = [];
    public List<string> SuggestedEngramTitles { get; set; } = [];
    public List<RoleCardLearningUpdateProposal> LearningUpdates { get; set; } = [];
    public string CoverageStatus { get; set; } = "Missing";
}

public sealed class RoleCardLearningUpdateProposal
{
    public Guid MilestoneId { get; set; }
    public string MilestoneName { get; set; } = string.Empty;
    public string SourceType { get; set; } = string.Empty;
    public string SourceName { get; set; } = string.Empty;
    public Guid? StudioDocumentId { get; set; }
    public string Action { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public List<string> RelatedChangeTopics { get; set; } = [];
}

public sealed class RoleCardDraftProposal
{
    public string ChangeSummary { get; set; } = string.Empty;
    public List<RoleCardLearningUpdateProposal> LearningUpdates { get; set; } = [];
    public int NewLearningCount { get; set; }
    public int ModifiedLearningCount { get; set; }
    public int RemovedLearningCount { get; set; }
    public string Today { get; set; } = string.Empty;
    public string Tomorrow { get; set; } = string.Empty;
    public List<RoleCardDraftActionProposal> ExpectedActions { get; set; } = [];
    public List<string> MissingInformation { get; set; } = [];
}

public sealed class RoleCardDraftAgent
{
    private const string Instructions = """
        You are the HumanOS Role Card Draft Agent. Create ONE draft for ONE Job Role.

        Use the registered read-only tools to retrieve the real initiative,
        approved role impacts, role profile, and capabilities/Engrams. Never
        invent roles, impacts, capabilities, Engrams, metrics, evidence rules,
        current-state facts, or future requirements.

        Your output is a human-review draft:
        - ChangeSummary: a concise employee-facing explanation of the operational
          shift represented by the applied Engram restructure.
        - LearningUpdates: the exact New/Modified/Removed course items returned by
          get_published_learning_updates. Copy them exactly; do not synthesize or
          rename them. These rows are the main content of the Role Card.
        - NewLearningCount/ModifiedLearningCount/RemovedLearningCount: exact
          counts from those returned rows.
        - Today: only observable current responsibilities supported by the role
          profile or the before-side of approved impacts. If unsupported, state
          the gap explicitly in MissingInformation.
        - Tomorrow: how this exact role must work after the approved change.
        - ExpectedActions: OPTIONAL supporting evidence of how a learner applies
          the published learning in recurring day-to-day work. They are secondary
          to LearningUpdates and must never replace or contradict the Engram list.
        - Every ExpectedAction must trace to one or more exact RelatedChangeTopics
          returned by the tools.
        - SuggestedCapabilityIds must contain only IDs returned by the capability tool.
        - SuggestedEngramTitles must contain only titles returned by that tool.
        - Call get_published_learning_updates. Match its New/Modified items to
          each action by exact RelatedChangeTopics, copy those matches into
          LearningUpdates, and include their titles in SuggestedEngramTitles.
          These are the employee's actual new or updated learning after Deploy.
        - CoverageStatus is Covered when existing capability and Engram coverage
          supports the action, Partial when only one exists or coverage is incomplete,
          otherwise Missing.
        - Keep Motivation and all other roles out of the output.
        - Prefer a concise missing-information statement over speculation.

        The draft is never approved or published by the agent.
        """;

    private readonly AzureOpenAIClient? _client;
    private readonly string? _deploymentName;
    private readonly IDbContextFactory<HumanOsDbContext> _dbContextFactory;

    public RoleCardDraftAgent(IConfiguration configuration, IDbContextFactory<HumanOsDbContext> dbContextFactory)
    {
        _dbContextFactory = dbContextFactory;
        var endpoint = configuration["Gpt61SolEndpoint"]
            ?? configuration["Gpt61Sol__Endpoint"]
            ?? configuration["AzureOpenAIEndpoint"];
        _deploymentName = configuration["Gpt61SolDeploymentName"]
            ?? configuration["Gpt61Sol__DeploymentName"]
            ?? configuration["Gpt61SolModel"]
            ?? "gpt-6.1-sol";
        var apiKey = configuration["Gpt61SolApiKey"]
            ?? configuration["Gpt61Sol__ApiKey"]
            ?? configuration["AzureOpenAIApiKey"];
        _client = string.IsNullOrWhiteSpace(endpoint)
            ? null
            : string.IsNullOrWhiteSpace(apiKey)
                ? new AzureOpenAIClient(new Uri(endpoint), new DefaultAzureCredential())
                : new AzureOpenAIClient(new Uri(endpoint), new System.ClientModel.ApiKeyCredential(apiKey));
    }

    public bool IsConfigured => _client is not null;

    public async Task<RoleCardDraftProposal> DraftAsync(
        Guid initiativeId, Guid jobRoleId, string language, CancellationToken cancellationToken)
    {
        if (_client is null || _deploymentName is null)
            throw new InvalidOperationException("The Role Card Draft agent is not configured.");

        var tools = new List<AITool>
        {
            AIFunctionFactory.Create(
                () => GetRoleProfileAsync(jobRoleId, cancellationToken),
                "get_role_profile",
                "Reads the governed Job Role profile. Use for Today context and actor wording."),
            AIFunctionFactory.Create(
                () => GetApprovedImpactsAsync(initiativeId, jobRoleId, cancellationToken),
                "get_approved_role_impacts",
                "Reads only Approved execution-time impacts for this role, including immutable change topics and milestones."),
            AIFunctionFactory.Create(
                () => GetCapabilityCoverageAsync(initiativeId, jobRoleId, cancellationToken),
                "get_role_capability_coverage",
                "Reads active initiative capabilities and their real Engram titles for this role. Reuse IDs and titles exactly."),
            AIFunctionFactory.Create(
                () => GetPublishedLearningUpdatesAsync(initiativeId, jobRoleId, cancellationToken),
                "get_published_learning_updates",
                "Reads the already-applied Engram restructure for approved changes: New/Modified Engram titles and exact related topics. " +
                "These are the learning content created by the Deploy step. Never invent entries."),
            AIFunctionFactory.Create(
                () => GetInitiativeContextAsync(initiativeId, cancellationToken),
                "get_change_narrative",
                "Reads the approved/draft change narrative and scope boundaries. Use for initiative context only."),
        };

        var agent = _client.GetChatClient(_deploymentName).AsAIAgent(new ChatClientAgentOptions
        {
            Name = "RoleCardDraftAgent",
            ChatOptions = new ChatOptions
            {
                Instructions = Instructions,
                Tools = tools,
                Reasoning = new ReasoningOptions { Effort = ReasoningEffort.None },
            },
        });
        var response = await agent.RunAsync<RoleCardDraftProposal>(
            $"Create a Role Card draft for role {jobRoleId} in initiative {initiativeId}. " +
            $"Write in {(language.StartsWith("en", StringComparison.OrdinalIgnoreCase) ? "English" : "Spanish")}. " +
            "Call every relevant read-only tool before drafting.",
            cancellationToken: cancellationToken);
        var proposal = response.Result ?? new RoleCardDraftProposal
        {
            MissingInformation = ["The agent did not return a structured draft."],
        };
        var exactLearningUpdates = await GetPublishedLearningUpdatesAsync(initiativeId, jobRoleId, cancellationToken);
        proposal.LearningUpdates = exactLearningUpdates;
        proposal.NewLearningCount = exactLearningUpdates.Count(x => x.Action == "New");
        proposal.ModifiedLearningCount = exactLearningUpdates.Count(x => x.Action == "Modified");
        proposal.RemovedLearningCount = exactLearningUpdates.Count(x => x.Action == "Removed");
        return proposal;
    }

    private async Task<List<RoleCardLearningUpdateProposal>> GetPublishedLearningUpdatesAsync(
        Guid initiativeId, Guid jobRoleId, CancellationToken cancellationToken)
    {
        await using var db = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        var gapActionIds = await db.Set<ProjectRoleImpact>().AsNoTracking()
            .Where(x => x.JobRoleId == jobRoleId
                && x.StatusCode == ProjectRoleImpactStatusCode.Approved
                && !x.GapAnalysis.IsDeleted
                && x.GapAnalysis.ProjectActionItem.Milestone.InitiativeId == initiativeId)
            .Select(x => x.GapAnalysis.ProjectActionItemId)
            .Distinct()
            .ToListAsync(cancellationToken);

        var processIds = await db.Set<ProjectActionItem>().AsNoTracking()
            .Where(x => gapActionIds.Contains(x.ProjectActionItemId)
                && x.RelatedChangeImpact != null
                && (x.RelatedChangeImpact.ChangeScope.ScopeType.Code == "PROCESS"
                    || x.RelatedChangeImpact.ChangeScope.ScopeType.Code == "POLICY")
                && x.RelatedChangeImpact.ChangeScope.ReferenceId != null)
            .Select(x => new
            {
                ProcessDocumentId = x.RelatedChangeImpact!.ChangeScope.ReferenceId!.Value,
                x.MilestoneId,
                MilestoneName = x.Milestone.Name,
                SourceType = x.RelatedChangeImpact.ChangeScope.ScopeType.Code,
            })
            .ToListAsync(cancellationToken);

        var records = await db.Set<ProcessDocumentRecord>().AsNoTracking()
            .Where(x => processIds.Select(p => p.ProcessDocumentId).Contains(x.ProcessDocumentId))
            .Select(x => new
            {
                x.ProcessDocumentId, x.Title, x.GapRestructureProposalJson,
                x.StudioDocumentId,
                x.GapRestructureAppliedAtUtc, x.GapRestructureAppliedGapAnalysisActionItemId,
            }).ToListAsync(cancellationToken);

        var updates = new List<RoleCardLearningUpdateProposal>();
        foreach (var record in records)
        {
            if (string.IsNullOrWhiteSpace(record.GapRestructureProposalJson)
                || record.GapRestructureAppliedAtUtc is null)
                continue;
            var proposal = JsonSerializer.Deserialize<HumanOS.Agents.Studio.EngramGapRestructureResponse>(
                record.GapRestructureProposalJson);
            if (proposal is null) continue;
            foreach (var item in proposal.Items.Where(x =>
                         x.Action is HumanOS.Agents.Studio.EngramGapRestructureAction.New
                             or HumanOS.Agents.Studio.EngramGapRestructureAction.Modified
                             or HumanOS.Agents.Studio.EngramGapRestructureAction.Removed))
            {
                var source = processIds.First(p => p.ProcessDocumentId == record.ProcessDocumentId);
                updates.Add(new RoleCardLearningUpdateProposal
                {
                    MilestoneId = source.MilestoneId,
                    MilestoneName = source.MilestoneName,
                    SourceType = source.SourceType,
                    SourceName = record.Title,
                    StudioDocumentId = record.StudioDocumentId,
                    Action = item.Action,
                    Title = item.Title,
                    RelatedChangeTopics = item.RelatedChangeTopics,
                });
            }
        }
        return updates;
    }

    private async Task<object> GetRoleProfileAsync(Guid jobRoleId, CancellationToken cancellationToken)
    {
        await using var db = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        return await db.Set<JobRole>().AsNoTracking()
            .Where(x => x.JobRoleId == jobRoleId)
            .Select(x => new
            {
                x.JobRoleId, x.Title, x.Purpose, x.Summary, x.DailyActivitiesJson,
                x.ResponsibilitiesJson, x.ExpectedOutcomesJson, x.PerformanceIndicatorsJson,
            }).SingleAsync(cancellationToken);
    }

    private async Task<object> GetApprovedImpactsAsync(
        Guid initiativeId, Guid jobRoleId, CancellationToken cancellationToken)
    {
        await using var db = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        return await db.Set<ProjectRoleImpact>().AsNoTracking()
            .Where(x => x.JobRoleId == jobRoleId
                && x.StatusCode == ProjectRoleImpactStatusCode.Approved
                && !x.GapAnalysis.IsDeleted
                && x.GapAnalysis.ProjectActionItem.Milestone.InitiativeId == initiativeId)
            .Select(x => new
            {
                x.ImpactSummary, x.WhyItMatters, x.RelatedChangeTopicsJson,
                MilestoneId = x.GapAnalysis.ProjectActionItem.MilestoneId,
                MilestoneName = x.GapAnalysis.ProjectActionItem.Milestone.Name,
                GapAnalysisSummary = x.GapAnalysis.SummaryText,
                x.GapAnalysis.ChangesJson,
            }).ToListAsync(cancellationToken);
    }

    private async Task<object> GetCapabilityCoverageAsync(
        Guid initiativeId, Guid jobRoleId, CancellationToken cancellationToken)
    {
        await using var db = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        var rows = await db.Set<InitiativeCapability>().AsNoTracking()
            .Where(x => x.InitiativeId == initiativeId && x.Status == CapabilityStatus.Active)
            .Select(x => new
            {
                x.InitiativeCapabilityId, x.Name, x.Description,
                Actions = x.ExpectedActions
                    .Where(a => a.ExpectedAction.ActorRoleId == jobRoleId && !a.ExpectedAction.IsDeleted)
                    .Select(a => new { a.TargetBehaviorId, a.ExpectedAction.BehaviorStatement }),
                Engrams = x.Engrams.Where(e => !e.Engram.IsRemovedAfterProcessUpdate)
                    .Select(e => e.Engram.SubchapterTitle + " (" + e.Engram.ChapterTitle + ")"),
            }).ToListAsync(cancellationToken);
        return rows;
    }

    private async Task<object?> GetInitiativeContextAsync(
        Guid initiativeId, CancellationToken cancellationToken)
    {
        await using var db = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        var initiative = await db.TransformationInitiatives.AsNoTracking()
            .Where(x => x.InitiativeId == initiativeId)
            .Select(x => new
            {
                x.InitiativeName, x.Summary,
                NarrativeVersionId = x.CurrentDraftNarrativeVersionId ?? x.CurrentApprovedNarrativeVersionId,
            }).SingleOrDefaultAsync(cancellationToken);
        if (initiative?.NarrativeVersionId is null) return initiative;
        var narrative = await db.ChangeNarrativeVersions.AsNoTracking()
            .Where(x => x.ChangeNarrativeVersionId == initiative.NarrativeVersionId)
            .Select(x => new { x.ChangeStatement, x.NotChangingStatement, x.WhyNow, x.ProblemOpportunity })
            .SingleOrDefaultAsync(cancellationToken);
        return new { initiative.InitiativeName, initiative.Summary, narrative };
    }
}
