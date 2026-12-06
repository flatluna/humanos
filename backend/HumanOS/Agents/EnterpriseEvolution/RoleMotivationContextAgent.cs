using Azure.AI.OpenAI;
using Azure.Identity;
using HumanOS.Contracts.EnterpriseEvolution;
using Microsoft.Agents.AI;
using Microsoft.Extensions.Configuration;
using OpenAI.Chat;

namespace HumanOS.Agents.EnterpriseEvolution;

public sealed class RoleMotivationContextAgent
{
    private const string Instructions = """
        You extract a controlled Motivation questionnaire context from an approved
        Organization Role Card. Do not design new factors or questions. Do not
        invent resources, obligations, support, or performance definitions.

        Return only information explicitly present or directly entailed by the
        supplied approved Role Card and change context:
        - change summary
        - unchanged summary
        - expected work changes
        - applicable resources
        - practice context
        - success context

        If information is absent, return an empty value/list. Never claim
        understanding, motivation, capability, willingness, or demonstrated
        readiness. This is questionnaire setup, not a response assessment.
        """;

    private readonly AzureOpenAIClient? _client;
    private readonly string? _deploymentName;

    public RoleMotivationContextAgent(IConfiguration configuration)
    {
        var endpoint = configuration["Gpt61SolEndpoint"] ?? configuration["AzureOpenAIEndpoint"];
        _deploymentName = configuration["Gpt61SolDeploymentName"] ?? "gpt-6.1-sol";
        var apiKey = configuration["Gpt61SolApiKey"] ?? configuration["AzureOpenAIApiKey"];
        _client = string.IsNullOrWhiteSpace(endpoint)
            ? null
            : string.IsNullOrWhiteSpace(apiKey)
                ? new AzureOpenAIClient(new Uri(endpoint), new DefaultAzureCredential())
                : new AzureOpenAIClient(new Uri(endpoint), new System.ClientModel.ApiKeyCredential(apiKey));
    }

    public bool IsConfigured => _client is not null;

    public async Task<RoleMotivationContext> ExtractAsync(
        RoleCardResponse card, string unchangedSummary, string language, CancellationToken cancellationToken)
    {
        if (_client is null || _deploymentName is null)
            throw new InvalidOperationException("The Motivation context agent is not configured.");
        var agent = _client.GetChatClient(_deploymentName).AsAIAgent(
            instructions: Instructions, name: "RoleMotivationContextAgent");
        var approved = new
        {
            card.JobRoleTitle,
            card.RoleChangeSummary,
            card.AiDraft,
            card.ApprovedImpactSources,
            UnchangedSummary = unchangedSummary,
        };
        var response = await agent.RunAsync<RoleMotivationContext>(
            $"Language: {(language.StartsWith("en", StringComparison.OrdinalIgnoreCase) ? "English" : "Spanish")}\n" +
            "Approved source only:\n" + System.Text.Json.JsonSerializer.Serialize(approved),
            cancellationToken: cancellationToken);
        return response.Result ?? new RoleMotivationContext();
    }
}
