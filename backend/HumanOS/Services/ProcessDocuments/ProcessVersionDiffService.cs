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

public interface IProcessVersionDiffService
{
    bool IsConfigured { get; }

    Task<List<ProcessVersionStepChange>> CompareAsync(
        ProcessDocumentStructure oldStructure,
        ProcessDocumentStructure newStructure,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Compares a newly re-extracted process structure (from an updated source PDF) against the current
/// approved structure, matching steps across chapters by MEANING rather than step number — numbering
/// commonly shifts when steps are added/removed in a revised document. Used by the "upload new version"
/// (mega reto) edit-mode feature: the heavy lifting of merging the final structure happens on the
/// frontend/caller using this compact match list, since the agent only needs to return step ids +
/// status + a short change summary, not full verbatim text (kept small/fast for documents with many steps).
/// </summary>
public sealed class ProcessVersionDiffService : IProcessVersionDiffService
{
    private const string Instructions = """
        You are an expert business-process analyst comparing two versions of the same business process
        document: an OLD (currently approved) version and a NEW (just re-extracted from an updated source
        PDF) version. Both are given as a list of chapters, each containing steps with a step id, step
        number, step name, and a short excerpt of source content.

        Your job is to match steps between the two versions by MEANING (what the step actually describes
        a person/system doing), not by step number or position — numbering commonly shifts when steps are
        inserted, removed, or chapters are reorganized.

        For EVERY old step and EVERY new step, produce exactly one entry in "matches" so each step is
        accounted for:
        - "unchanged": an old step and a new step describe the same action with no meaningful difference
          in instructions, responsible role, or business rules (minor wording/formatting differences only).
        - "modified": an old step and a new step describe the same action/topic, but the instructions,
          responsible role, systems, business rules, or exceptions meaningfully changed. Set changeSummary
          to a short (one sentence) description of what changed.
        - "added": a new step has no reasonable counterpart in the old version (oldStepId must be null).
        - "removed": an old step has no reasonable counterpart in the new version (newStepId must be null).

        Never invent a match that isn't actually supported by the content. Prefer "modified" over separate
        "removed" + "added" entries whenever the step clearly represents an evolution of the same action.
        """;

    private readonly AIAgent? _agent;
    private readonly ILogger<ProcessVersionDiffService>? _logger;

    public ProcessVersionDiffService(
        IConfiguration configuration,
        ILogger<ProcessVersionDiffService>? logger = null)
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
            .AsAIAgent(instructions: Instructions, name: "ProcessVersionDiffService");
    }

    public bool IsConfigured => _agent is not null;

    public string? DeploymentName { get; }

    public async Task<List<ProcessVersionStepChange>> CompareAsync(
        ProcessDocumentStructure oldStructure,
        ProcessDocumentStructure newStructure,
        CancellationToken cancellationToken = default)
    {
        if (_agent is null)
        {
            throw new InvalidOperationException(
                "ProcessVersionDiffService is not configured. Set 'AzureOpenAIEndpoint' and 'AzureOpenAIDeploymentName'/'AzureOpenAIEconomyDeploymentName' configuration keys.");
        }

        var stopwatch = Stopwatch.StartNew();

        var oldLookup = new Dictionary<string, (ProcessStep Step, string ChapterTitle)>();
        var newLookup = new Dictionary<string, (ProcessStep Step, string ChapterTitle)>();

        var sb = new StringBuilder();
        sb.AppendLine("=== OLD VERSION (currently approved) ===");
        AppendChapters(sb, oldStructure, oldLookup);
        sb.AppendLine();
        sb.AppendLine("=== NEW VERSION (re-extracted from updated PDF) ===");
        AppendChapters(sb, newStructure, newLookup);

        var agentResult = await _agent.RunAsync<ProcessVersionDiffAgentResult>(
            sb.ToString(),
            cancellationToken: cancellationToken);

        var raw = agentResult.Result ?? throw new InvalidOperationException("The diff agent returned a null result.");

        // De-duplicate: the matching agent occasionally emits the same new step twice — once correctly
        // matched as "modified" against its old counterpart, and once again as a spurious "added" entry
        // (most often when a step's heading gets re-processed without its own "Step N" marker during
        // extraction and looks like a fresh fragment). A step id can only be the "new" side of ONE entry,
        // so prefer modified/unchanged/removed matches over "added" ones, and drop exact repeats.
        var seenOldStepIds = new HashSet<string>();
        var seenNewStepIds = new HashSet<string>();
        var dedupedMatches = new List<ProcessVersionDiffAgentMatch>();
        foreach (var match in raw.Matches.OrderBy(m => string.Equals(m.Status, "added", StringComparison.OrdinalIgnoreCase) ? 1 : 0))
        {
            var oldDup = match.OldStepId != null && !seenOldStepIds.Add(match.OldStepId);
            var newDup = match.NewStepId != null && !seenNewStepIds.Add(match.NewStepId);
            if (oldDup || newDup)
            {
                continue;
            }
            dedupedMatches.Add(match);
        }

        var changes = new List<ProcessVersionStepChange>();
        foreach (var match in dedupedMatches)
        {
            var oldEntry = match.OldStepId != null && oldLookup.TryGetValue(match.OldStepId, out var o) ? o : ((ProcessStep?)null, string.Empty);
            var newEntry = match.NewStepId != null && newLookup.TryGetValue(match.NewStepId, out var n) ? n : ((ProcessStep?)null, string.Empty);

            var status = match.Status?.Trim().ToLowerInvariant() switch
            {
                "added" => "added",
                "removed" => "removed",
                "modified" => "modified",
                _ => "unchanged",
            };

            changes.Add(new ProcessVersionStepChange
            {
                Status = status,
                ChapterTitle = !string.IsNullOrWhiteSpace(newEntry.Item2) ? newEntry.Item2 : oldEntry.Item2,
                OldStepId = oldEntry.Item1?.StepId,
                OldStepNumber = oldEntry.Item1?.StepNumber,
                OldStepName = oldEntry.Item1?.StepName,
                OldSourceContent = oldEntry.Item1?.SourceContent,
                NewStepId = newEntry.Item1?.StepId,
                NewStepNumber = newEntry.Item1?.StepNumber,
                NewStepName = newEntry.Item1?.StepName,
                NewSourceContent = newEntry.Item1?.SourceContent,
                OldStepImages = oldEntry.Item1?.StepImages ?? [],
                NewStepImages = newEntry.Item1?.StepImages ?? [],
                ChangeSummary = match.ChangeSummary,
                Accepted = true,
            });
        }

        stopwatch.Stop();
        _logger?.LogInformation(
            "Compared process versions: {Count} change entries in {DurationMs}ms (Deployment: {Model})",
            changes.Count, stopwatch.Elapsed.TotalMilliseconds, DeploymentName ?? "unknown");

        return changes;
    }

    private static void AppendChapters(
        StringBuilder sb,
        ProcessDocumentStructure structure,
        Dictionary<string, (ProcessStep Step, string ChapterTitle)> lookup)
    {
        foreach (var chapter in structure.Chapters)
        {
            sb.AppendLine($"Chapter {chapter.ChapterNumber}: {chapter.Title}");
            foreach (var step in chapter.Steps)
            {
                lookup[step.StepId] = (step, chapter.Title);
                var excerpt = step.SourceContent;
                if (!string.IsNullOrEmpty(excerpt) && excerpt.Length > 500)
                {
                    excerpt = excerpt[..500] + "...";
                }
                sb.AppendLine($"  - stepId={step.StepId} | stepNumber={step.StepNumber} | name={step.StepName}");
                if (!string.IsNullOrWhiteSpace(excerpt))
                {
                    sb.AppendLine($"    excerpt: {excerpt}");
                }
            }
        }
    }
}
