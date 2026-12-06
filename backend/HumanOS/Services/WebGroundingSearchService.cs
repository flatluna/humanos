using Azure.AI.Agents.Persistent;
using Azure.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace HumanOS.Services;

public sealed class WebGroundingSearchResult
{
    public string Answer { get; set; } = string.Empty;

    public List<string> Citations { get; set; } = [];
}

/// <summary>
/// Service to perform real-time web searches, grounded via Azure AI Foundry's
/// Bing Grounding tool (the "Web IQ" / Grounding with Bing Search offering —
/// see https://learn.microsoft.com/azure/foundry/agents/how-to/tools/web-search
/// and https://learn.microsoft.com/web-iq/resources/pricing). Replaces the
/// previous direct Perplexity API integration (2026-11) — same public
/// contract (SearchAsync -> answer + citations) so every caller (Buddy,
/// Studio content enrichment, Structured Learning generation/review) kept
/// working unchanged.
///
/// Uses a single Foundry Agent (created lazily, reused across calls) with a
/// <see cref="BingGroundingToolDefinition"/> wired to the project's Bing
/// grounding connection; each query runs on its own disposable thread so
/// concurrent searches never share conversation state.
/// </summary>
public sealed class WebGroundingSearchService
{
    private readonly string? _projectEndpoint;
    private readonly string? _modelDeploymentName;
    private readonly string? _bingConnectionId;
    private readonly ILogger<WebGroundingSearchService> _logger;

    private PersistentAgentsClient? _client;
    private PersistentAgent? _agent;
    private readonly SemaphoreSlim _agentInitLock = new(1, 1);

    public WebGroundingSearchService(IConfiguration configuration, ILogger<WebGroundingSearchService> logger)
    {
        _projectEndpoint = configuration["AzureAIFoundryProjectEndpoint"];
        _modelDeploymentName = configuration["WebGroundingDeploymentName"];
        _bingConnectionId = configuration["BingGroundingConnectionId"];
        _logger = logger;
    }

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(_projectEndpoint) &&
        !string.IsNullOrWhiteSpace(_modelDeploymentName) &&
        !string.IsNullOrWhiteSpace(_bingConnectionId);

    /// <summary>
    /// Executes a search query grounded in live Bing results via the Azure AI
    /// Foundry Agent Service.
    /// </summary>
    public async Task<WebGroundingSearchResult> SearchAsync(string query, CancellationToken cancellationToken = default)
    {
        if (!IsConfigured)
        {
            throw new InvalidOperationException(
                "WebGroundingSearchService is not configured. Missing 'AzureAIFoundryProjectEndpoint', " +
                "'WebGroundingDeploymentName' or 'BingGroundingConnectionId' in settings.");
        }

        var (client, agent) = await GetOrCreateAgentAsync(cancellationToken);

        PersistentAgentThread thread = await client.Threads.CreateThreadAsync(cancellationToken: cancellationToken);
        try
        {
            await client.Messages.CreateMessageAsync(
                thread.Id,
                MessageRole.User,
                query,
                cancellationToken: cancellationToken);

            ThreadRun run = await client.Runs.CreateRunAsync(thread.Id, agent.Id, cancellationToken: cancellationToken);
            while (run.Status == RunStatus.Queued || run.Status == RunStatus.InProgress)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(500), cancellationToken);
                run = await client.Runs.GetRunAsync(thread.Id, run.Id, cancellationToken);
            }

            if (run.Status != RunStatus.Completed)
            {
                _logger.LogError("Web grounding search run failed ({Status}): {Error}", run.Status, run.LastError?.Message);
                throw new InvalidOperationException($"Web grounding search run failed with status {run.Status}: {run.LastError?.Message}");
            }

            var answer = string.Empty;
            var citations = new List<string>();

            await foreach (PersistentThreadMessage message in client.Messages.GetMessagesAsync(
                thread.Id, order: ListSortOrder.Descending, cancellationToken: cancellationToken))
            {
                if (message.Role != MessageRole.Agent) continue;

                foreach (MessageContent contentItem in message.ContentItems)
                {
                    if (contentItem is not MessageTextContent textItem) continue;

                    answer = textItem.Text;
                    if (textItem.Annotations is not null)
                    {
                        foreach (MessageTextAnnotation annotation in textItem.Annotations)
                        {
                            if (annotation is MessageTextUriCitationAnnotation uriAnnotation)
                            {
                                citations.Add(uriAnnotation.UriCitation.Uri);
                            }
                        }
                    }
                }

                if (!string.IsNullOrWhiteSpace(answer)) break;
            }

            return new WebGroundingSearchResult
            {
                Answer = answer,
                Citations = citations
            };
        }
        finally
        {
            try
            {
                await client.Threads.DeleteThreadAsync(thread.Id, cancellationToken);
            }
            catch (Exception ex)
            {
                // Best-effort cleanup — an orphaned thread must never fail the search itself.
                _logger.LogWarning(ex, "Failed to delete Web grounding search thread {ThreadId}.", thread.Id);
            }
        }
    }

    private async Task<(PersistentAgentsClient Client, PersistentAgent Agent)> GetOrCreateAgentAsync(CancellationToken cancellationToken)
    {
        if (_client is not null && _agent is not null)
        {
            return (_client, _agent);
        }

        await _agentInitLock.WaitAsync(cancellationToken);
        try
        {
            if (_client is not null && _agent is not null)
            {
                return (_client, _agent);
            }

            var client = new PersistentAgentsClient(_projectEndpoint, new DefaultAzureCredential());
            var bingGroundingTool = new BingGroundingToolDefinition(
                new BingGroundingSearchToolParameters([new BingGroundingSearchConfiguration(_bingConnectionId)]));

            var agent = await client.Administration.CreateAgentAsync(
                model: _modelDeploymentName,
                name: "humanos-web-grounding-search",
                instructions: "You are a concise academic and educational research assistant. Provide clear, " +
                    "accurate, fact-grounded pedagogical explanations and real-world application examples based " +
                    "on live search results. Always cite your sources.",
                tools: [bingGroundingTool],
                cancellationToken: cancellationToken);

            _client = client;
            _agent = agent;
            return (_client, _agent);
        }
        finally
        {
            _agentInitLock.Release();
        }
    }
}
