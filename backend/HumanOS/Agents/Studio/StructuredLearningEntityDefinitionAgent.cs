using Azure.AI.OpenAI;
using Azure.Identity;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;

namespace HumanOS.Agents.Studio;

/// <summary>
/// StructuredLearningEntityDefinitionAgent (2026-11-28) — powers the student-facing
/// "¿Qué estás aprendiendo?" entity glossary in the Learn/Real experience. Writes a SHORT,
/// GENERAL, standalone glossary-style definition for one Knowledge Graph entity
/// (<see cref="HumanOS.Models.Capabilities.Studio.StructuredLearningEntity"/>), persisted
/// once on that entity's own <c>Description</c> and reused forever after (and by every other
/// Engram/document that shares the same tenant-wide entity row) — never regenerated.
///
/// Deliberately NOT a per-Engram explanation: the entity's Description is shared catalog data,
/// so this agent is given the Engram's own text ONLY to pick the right SENSE of the term (e.g.
/// "Peso" as a neural network parameter vs. a unit of weight or a currency) — it must still
/// write a definition that stands on its own, never referencing "this lesson" or "the text
/// above". That is what keeps the cached Description valid for any other Engram that reuses
/// the same entity with the same sense.
/// </summary>
public sealed class StructuredLearningEntityDefinitionAgent
{
    private const string Instructions = """
        You write SHORT, CLEAR, STANDALONE glossary definitions of academic/technical terms for
        students, in the style of a good textbook glossary entry — never a narration of a
        particular lesson.

        You will receive: the term's canonical name, its type/category, optional alternate
        names, a snippet of CONTEXT TEXT where the term appears (used ONLY to figure out which
        specific MEANING/SENSE of the term applies — e.g. "weight" as a neural-network parameter
        vs. a physical weight vs. a unit of currency), the target output LANGUAGE, and
        (optionally) verified live web research findings you may use for extra accuracy.

        Rules:
        - Write 2-4 sentences, in plain accessible language a student can understand without
          already knowing the subject — but technically accurate, never oversimplified to the
          point of being wrong.
        - NEVER reference "this lesson", "this text", "the image", "according to the context", or
          similar — the definition must read exactly like a standalone glossary/dictionary entry
          that would be correct and useful in ANY course that uses this same term in the same
          sense, not just this one.
        - Use the context ONLY to disambiguate which sense of the term applies if it has more
          than one common meaning. Never describe the specific example/scenario from the context.
        - If web research findings are provided, you may use concrete facts from them, but never
          invent facts beyond what's given.
        - Written entirely in the target LANGUAGE.
        - Return ONLY the definition text — no title, no markdown, no bullet points, no quotation
          marks.
        """;

    private readonly AIAgent? _agent;

    public StructuredLearningEntityDefinitionAgent(IConfiguration configuration)
    {
        var endpoint = configuration["Gpt61SolEndpoint"] ?? configuration["AzureOpenAIEndpoint"];
        var deploymentName = configuration["Gpt61SolDeploymentName"] ?? configuration["AzureOpenAIDeploymentName"];
        var apiKey = configuration["Gpt61SolApiKey"] ?? configuration["AzureOpenAIApiKey"];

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
            .AsIChatClient()
            .AsAIAgent(instructions: Instructions, name: "StructuredLearningEntityDefinitionAgent");
    }

    public bool IsConfigured => _agent is not null;

    public sealed class DefinitionResult
    {
        public string Definition { get; set; } = string.Empty;
    }

    public async Task<string> DefineAsync(
        string canonicalName,
        string entityType,
        IReadOnlyList<string> aliases,
        string disambiguationContext,
        string languageCode,
        string? webResearchFindings,
        CancellationToken cancellationToken = default)
    {
        if (_agent is null)
        {
            throw new InvalidOperationException(
                "The StructuredLearningEntityDefinition agent is not configured. Set the 'AzureOpenAIEndpoint' " +
                "and 'AzureOpenAIDeploymentName' application settings.");
        }

        var languageName = languageCode.StartsWith("es", StringComparison.OrdinalIgnoreCase) ? "Spanish" : "English";
        var aliasesText = aliases.Count > 0 ? string.Join(", ", aliases) : "(none)";
        var prompt =
            $"Target output LANGUAGE: {languageName}.\n\n" +
            $"TERM: {canonicalName}\n" +
            $"TYPE/CATEGORY: {entityType}\n" +
            $"ALTERNATE NAMES: {aliasesText}\n\n" +
            $"CONTEXT TEXT (use ONLY to disambiguate the sense of the term — never describe this specific example):\n{disambiguationContext}\n\n" +
            (string.IsNullOrWhiteSpace(webResearchFindings)
                ? string.Empty
                : $"VERIFIED WEB RESEARCH FINDINGS (optional, may use for extra accuracy):\n{webResearchFindings}\n\n") +
            "Now write the glossary definition following the instructions.";

        var response = await _agent.RunAsync<DefinitionResult>(prompt, cancellationToken: cancellationToken);
        return response.Result.Definition;
    }
}
