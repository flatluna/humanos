using System.Diagnostics;
using System.Text;
using Azure.AI.OpenAI;
using Azure.Identity;
using HumanOS.Contracts.ProcessDocuments;
using Microsoft.Agents.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using OpenAI.Chat;

namespace HumanOS.Services.ProcessDocuments;

public interface IProcessEngramUpdateArbiterService
{
    bool IsConfigured { get; }

    Task<List<EngramUpdateArbiterResult>> ClassifyAsync(
        List<EngramUpdateArbiterPair> pairs,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Third and final layer of the Engram update-impact wizard's classification pipeline (2026-11-18,
/// "mega challenge"): title-string matching and embedding cosine-similarity (layers 1 and 2, cheap and
/// deterministic) already resolve the vast majority of sections — only the genuinely AMBIGUOUS cases
/// (title doesn't match cleanly, or similarity falls in the gray zone where unrelated process steps and
/// genuinely-reworded ones scored almost the same) are sent here. The LLM reads the actual OLD Engram
/// section text next to the NEW candidate text and decides, by MEANING, whether it's the same step
/// unchanged, the same step reworded ("modified"), or no longer represented ("removed") — this is also
/// the mechanism re-used when a reviewer flags a rule/vector decision as wrong and asks for a recheck.
/// </summary>
public sealed class ProcessEngramUpdateArbiterService : IProcessEngramUpdateArbiterService
{
    private const string Instructions = """
        You are an expert business-process analyst. You will be given a list of pairs. Each pair has an
        OLD section (the text of an existing training Engram, built from a previous version of a business
        process) and its best-matching NEW candidate (text re-extracted from the CURRENT version of the
        same process, found by vector similarity — it may or may not actually be the same step).

        For EACH pair, decide, by MEANING (not wording), exactly one classification:
        - "unchanged": the NEW candidate describes the exact same action/instructions/rules as the OLD
          section, only cosmetic wording differences if any.
        - "modified": the NEW candidate is clearly the evolution of the SAME step/topic as the OLD
          section, but with a meaningful change in instructions, responsible role, systems, or business
          rules.
        - "removed": the NEW candidate is NOT actually the same step as the OLD section at all (it only
          scored high on vector similarity because both describe a similar business domain) — the OLD
          section's content is no longer represented anywhere in the new version.

        Always include a one-sentence "reason" explaining your decision. Return exactly one decision per
        pair, using the given sectionId.
        """;

    private readonly AIAgent? _agent;
    private readonly ILogger<ProcessEngramUpdateArbiterService>? _logger;

    public ProcessEngramUpdateArbiterService(
        IConfiguration configuration,
        ILogger<ProcessEngramUpdateArbiterService>? logger = null)
    {
        _logger = logger;

        var endpoint = configuration["AzureOpenAIEndpoint"];
        var deploymentName = configuration["AzureOpenAIEconomyDeploymentName"] ?? configuration["AzureOpenAIDeploymentName"];
        var apiKey = configuration["AzureOpenAIApiKey"];

        DeploymentName = deploymentName;

        if (string.IsNullOrWhiteSpace(endpoint) || string.IsNullOrWhiteSpace(deploymentName))
        {
            _agent = null;
            return;
        }

        AzureOpenAIClient client = string.IsNullOrWhiteSpace(apiKey)
            ? new AzureOpenAIClient(new Uri(endpoint), new DefaultAzureCredential())
            : new AzureOpenAIClient(new Uri(endpoint), new System.ClientModel.ApiKeyCredential(apiKey));

        _agent = client
            .GetChatClient(deploymentName)
            .AsAIAgent(instructions: Instructions, name: "ProcessEngramUpdateArbiterService");
    }

    public bool IsConfigured => _agent is not null;

    public string? DeploymentName { get; }

    public async Task<List<EngramUpdateArbiterResult>> ClassifyAsync(
        List<EngramUpdateArbiterPair> pairs,
        CancellationToken cancellationToken = default)
    {
        if (pairs.Count == 0) return [];

        if (_agent is null)
        {
            throw new InvalidOperationException(
                "ProcessEngramUpdateArbiterService is not configured. Set 'AzureOpenAIEndpoint' and 'AzureOpenAIDeploymentName'/'AzureOpenAIEconomyDeploymentName' configuration keys.");
        }

        var stopwatch = Stopwatch.StartNew();

        var sb = new StringBuilder();
        foreach (var pair in pairs)
        {
            sb.AppendLine($"=== Pair sectionId={pair.SectionId} (vectorSimilarity={pair.VectorSimilarity:F3}) ===");
            sb.AppendLine($"OLD section \"{pair.SectionTitle}\":");
            sb.AppendLine(Truncate(pair.SectionText));
            sb.AppendLine($"NEW candidate \"{pair.CandidateTitle}\":");
            sb.AppendLine(Truncate(pair.CandidateText));
            sb.AppendLine();
        }

        var agentResult = await _agent.RunAsync<EngramUpdateArbiterAgentResult>(
            sb.ToString(),
            cancellationToken: cancellationToken);

        var raw = agentResult.Result ?? throw new InvalidOperationException("The arbiter agent returned a null result.");

        stopwatch.Stop();
        _logger?.LogInformation(
            "Engram update-impact LLM arbiter: {Count} pairs classified in {DurationMs}ms (Deployment: {Model})",
            raw.Decisions.Count, stopwatch.Elapsed.TotalMilliseconds, DeploymentName ?? "unknown");

        return raw.Decisions;
    }

    private static string Truncate(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return "(empty)";
        return text.Length > 800 ? text[..800] + "..." : text;
    }
}
