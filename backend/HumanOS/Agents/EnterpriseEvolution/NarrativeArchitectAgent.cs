using Azure.AI.OpenAI;
using Azure.Identity;
using HumanOS.Agents.Studio;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using OpenAI.Chat;

namespace HumanOS.Agents.EnterpriseEvolution;

/// <summary>Initiative context handed to <see cref="NarrativeArchitectAgent"/> — only
/// the fields already captured in Step 1 of the wizard (cm.TransformationInitiative),
/// enough for the agent to draft a sensible first narrative without inventing facts
/// about the business it has no way of knowing.</summary>
public sealed class NarrativeArchitectContext
{
    public string InitiativeName { get; init; } = string.Empty;

    public string? Summary { get; init; }

    public string? SponsorDisplayName { get; init; }

    public string? TransformationLeadDisplayName { get; init; }

    public string? RequestingDepartmentName { get; init; }

    public string? ProposedStartDate { get; init; }

    public string? TargetEffectiveDate { get; init; }

    public string Language { get; init; } = "es";
}

/// <summary>Structured narrative draft proposed by <see cref="NarrativeArchitectAgent"/>.
/// Mirrors the editable fields of <see cref="HumanOS.Contracts.EnterpriseEvolution.SaveChangeNarrativeVersionRequest"/>
/// — never saved directly; the human always reviews/edits before it is persisted.</summary>
public sealed class NarrativeArchitectProposal
{
    public string ChangeStatement { get; set; } = string.Empty;

    public string NotChangingStatement { get; set; } = string.Empty;

    public string WhyNow { get; set; } = string.Empty;

    public string ProblemOpportunity { get; set; } = string.Empty;

    public string AudienceMessage { get; set; } = string.Empty;

    public List<string> Assumptions { get; set; } = [];

    public List<string> Constraints { get; set; } = [];

    public List<string> OpenQuestions { get; set; } = [];
}

public sealed class NarrativeArchitectResult
{
    public NarrativeArchitectProposal Proposal { get; set; } = null!;

    public AgentTokenUsage TokenUsage { get; set; } = null!;
}

/// <summary>
/// AI Agent (Microsoft Agent Framework) that drafts the v1 Change Narrative for a
/// Transformation Initiative — Layer 2 ("Define the Change") of the Nine-Layer Change
/// Framework. Invoked by <see cref="TransformationOrchestratorAgent"/> for wizard Step 2
/// ("Narrative"). Only ever produces an editable DRAFT proposal; it never writes to the
/// database itself (see <see cref="HumanOS.Services.EnterpriseEvolution.ChangeNarrativeVersionService"/>).
/// </summary>
public sealed class NarrativeArchitectAgent
{
    private const string Instructions = """
        You are the Narrative Architect Agent for Human OS Enterprise Evolution, a
        change-management platform. Your job is to draft the first version of a
        "Change Narrative" for an organizational Transformation Initiative — the
        single source of truth that explains WHAT is changing, WHAT is NOT changing,
        WHY NOW, the problem/opportunity driving it, and the core message that should
        reach the people affected by it.

        You are given only the initiative's name, summary, sponsor, transformation
        lead, requesting department, and target dates — never invent specific facts,
        numbers, or history about the organization that are not implied by that
        context. Where the context is thin, write in general, clearly reasonable
        change-management language (a credible first DRAFT a human will edit), not
        fabricated specifics.

        Produce a NarrativeArchitectProposal with:
        - ChangeStatement (20-2000 chars): a clear, concrete statement of what is
          changing.
        - NotChangingStatement: what explicitly stays the same, to reduce anxiety
          and scope creep.
        - WhyNow (20-2000 chars): the rationale and urgency — why this change,
          why now.
        - ProblemOpportunity (20-2000 chars): the underlying problem or opportunity
          creating the need for this change.
        - AudienceMessage: a short, empathetic, plain-language message suitable to
          share directly with the people affected by the change.
        - Assumptions: 2-5 short bullet assumptions this draft relies on.
        - Constraints: 2-5 short bullet constraints (budget, timeline, regulatory,
          technical, etc.) a reader should keep in mind.
        - OpenQuestions: 1-4 short open questions the transformation lead/sponsor
          should resolve before this narrative is submitted for approval.

        Write in professional, direct, business change-management language. Match
        the requested language ('es' for Spanish, 'en' for English).
        """;

    private readonly AzureOpenAIClient? _client;
    private readonly string? _deploymentName;

    public NarrativeArchitectAgent(IConfiguration configuration)
    {
        var endpoint = configuration["AzureOpenAIEndpoint"];
        var deploymentName = configuration["AzureOpenAIDeploymentName"];
        var apiKey = configuration["AzureOpenAIApiKey"];

        _deploymentName = deploymentName;

        if (string.IsNullOrWhiteSpace(endpoint) || string.IsNullOrWhiteSpace(deploymentName))
        {
            _client = null;
            return;
        }

        _client = string.IsNullOrWhiteSpace(apiKey)
            ? new AzureOpenAIClient(new Uri(endpoint), new DefaultAzureCredential())
            : new AzureOpenAIClient(new Uri(endpoint), new System.ClientModel.ApiKeyCredential(apiKey));
    }

    public bool IsConfigured => _client is not null;

    public async Task<NarrativeArchitectResult> DraftAsync(
        NarrativeArchitectContext context,
        CancellationToken cancellationToken = default)
    {
        if (_client is null || _deploymentName is null)
        {
            throw new InvalidOperationException(
                "The Narrative Architect agent is not configured. Set AzureOpenAIEndpoint and AzureOpenAIDeploymentName.");
        }

        var agent = _client
            .GetChatClient(_deploymentName)
            .AsAIAgent(instructions: Instructions, name: "NarrativeArchitectAgent");

        var prompt = BuildPrompt(context);

        var response = await agent.RunAsync<NarrativeArchitectProposal>(prompt, cancellationToken: cancellationToken);

        var usage = response.Usage;
        var tokenUsage = new AgentTokenUsage
        {
            AgentName = "NarrativeArchitectAgent",
            ModelName = _deploymentName,
            InputTokens = (int)(usage?.InputTokenCount ?? 0),
            OutputTokens = (int)(usage?.OutputTokenCount ?? 0),
            CachedInputTokens = (int)(usage?.CachedInputTokenCount ?? 0),
        };

        return new NarrativeArchitectResult { Proposal = response.Result, TokenUsage = tokenUsage };
    }

    private static string BuildPrompt(NarrativeArchitectContext ctx)
    {
        var lines = new List<string>
        {
            $"LANGUAGE: {(ctx.Language.StartsWith("en", StringComparison.OrdinalIgnoreCase) ? "English" : "Spanish")}",
            string.Empty,
            "=== TRANSFORMATION INITIATIVE CONTEXT ===",
            $"Initiative Name: {ctx.InitiativeName}",
            $"Executive Summary: {ctx.Summary ?? "(Not provided)"}",
            $"Sponsor: {ctx.SponsorDisplayName ?? "(Not assigned yet)"}",
            $"Transformation Lead: {ctx.TransformationLeadDisplayName ?? "(Not assigned yet)"}",
            $"Requesting Department: {ctx.RequestingDepartmentName ?? "(Not specified)"}",
            $"Proposed Start Date: {ctx.ProposedStartDate ?? "(Not specified)"}",
            $"Target Effective Date: {ctx.TargetEffectiveDate ?? "(Not specified)"}",
            string.Empty,
            "Draft the complete NarrativeArchitectProposal now.",
        };

        return string.Join("\n", lines);
    }
}
