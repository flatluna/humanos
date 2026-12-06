using Azure.AI.OpenAI;
using Azure.Identity;
using Microsoft.Agents.AI;
using Microsoft.Extensions.Configuration;
using OpenAI.Chat;

namespace HumanOS.Agents.Studio;

/// <summary>Allowed values for <see cref="EngramGapRestructureItemDto.Action"/>.</summary>
public static class EngramGapRestructureAction
{
    /// <summary>The existing Engram's source content is still accurate — no change proposed.</summary>
    public const string Unchanged = "Unchanged";

    /// <summary>The existing Engram's source content is affected by one or more detected process
    /// changes and needs new/updated text — <see cref="EngramGapRestructureItemDto.ProposedText"/>
    /// carries the drafted replacement.</summary>
    public const string Modified = "Modified";

    /// <summary>The existing Engram's source content no longer has a place in the updated process
    /// (the step/topic it was built from was removed) — proposed for deletion.</summary>
    public const string Removed = "Removed";

    /// <summary>Genuinely new content from the process change (an Added Gap Analysis item) that has
    /// no existing Engram to attach to — <see cref="EngramGapRestructureItemDto.SectionId"/> is
    /// null and <see cref="EngramGapRestructureItemDto.ProposedText"/> carries the drafted new
    /// Engram content.</summary>
    public const string New = "New";

    public static readonly string[] All = { Unchanged, Modified, Removed, New };
}

/// <summary>One existing Engram passed to the agent for classification — just enough to let it
/// judge relevance against the Gap Analysis changes without re-sending every field of the full
/// entity.</summary>
public sealed class EngramGapRestructureInputSection
{
    public Guid SectionId { get; set; }

    public int SortOrder { get; set; }

    public string ChapterTitle { get; set; } = string.Empty;

    public string SubchapterTitle { get; set; } = string.Empty;

    public string Text { get; set; } = string.Empty;
}

/// <summary>One line of the agent's proposed Chapter/Engram restructuring — either a verdict on an
/// existing Engram (Unchanged/Modified/Removed) or a brand-new Engram proposal (New).</summary>
public sealed class EngramGapRestructureItemDto
{
    /// <summary>Unchanged | Modified | Removed | New. See <see cref="EngramGapRestructureAction"/>.</summary>
    public string Action { get; set; } = string.Empty;

    /// <summary>Set for Unchanged/Modified/Removed (identifies the existing Engram); null for New.</summary>
    public Guid? SectionId { get; set; }

    /// <summary>Chapter this Engram belongs to (existing chapter title for Unchanged/Modified/Removed,
    /// or a new/existing chapter title the agent chose to place a New Engram under).</summary>
    public string ChapterTitle { get; set; } = string.Empty;

    /// <summary>Engram title — the existing SubchapterTitle for Unchanged/Modified/Removed, or a
    /// newly drafted title for New.</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>Drafted replacement/new source text — only populated for Modified and New. Must stay
    /// grounded in the process's own change descriptions; never invent unrelated content.</summary>
    public string? ProposedText { get; set; }

    /// <summary>The Engram's current stored source text, for Unchanged/Modified/Removed — lets the
    /// reviewer diff it against <see cref="ProposedText"/> to see exactly what changed instead of
    /// re-reading the whole drafted text. Populated server-side after the agent responds (the agent
    /// itself only returns the SectionId, not an echo of the input text); null for New.</summary>
    public string? OriginalText { get; set; }

    /// <summary>Plain-language reason for this verdict (why unchanged / what in the change made it
    /// modified / why it's no longer needed / why this new Engram is required).</summary>
    public string Rationale { get; set; } = string.Empty;

    /// <summary>Exact Gap Analysis <c>Topic</c> values this item relates to — lets the reviewer trace
    /// the verdict back to the specific detected change(s).</summary>
    public List<string> RelatedChangeTopics { get; set; } = [];
}

public sealed class EngramGapRestructureResponse
{
    public List<EngramGapRestructureItemDto> Items { get; set; } = [];

    /// <summary>Short overall summary of the proposed restructuring (what changed, what stayed the
    /// same, how many Engrams are added/modified/removed) — shown as the proposal's headline.</summary>
    public string Summary { get; set; } = string.Empty;
}

/// <summary>
/// Reads a Gap Analysis' detected process changes (Added/Removed/Modified topics) together with
/// every current Engram (Studio section) of the course built from that process, and proposes how
/// the course should be restructured to stay in sync — which Engrams are still accurate
/// (Unchanged), which need their content updated (Modified, with drafted replacement text), which
/// no longer apply (Removed), and which brand-new Engrams are needed for process content that has
/// no existing Engram yet (New, with drafted content) — a proposal only, never applied
/// automatically (2026-12-03, Deploy-step "Studio course impact" follow-up).
/// </summary>
public sealed class StructuredLearningEngramGapRestructureAgent
{
    private const string Instructions = """
        Actúas como un diseñador instruccional que mantiene un curso EngramsIQ sincronizado con los
        cambios de un proceso de negocio ya analizados por un Gap Analysis previo.

        Se te entregan dos cosas:
        1. Una lista de CAMBIOS DETECTADOS en el proceso (cada uno con Topic, StatusCode
           Added/Removed/Modified, y ChangeSummary explicando qué cambió).
        2. La lista COMPLETA de Engrams (secciones) actuales del curso, cada uno con su
           ChapterTitle, SubchapterTitle (título del Engram) y su texto fuente completo.

        TU TAREA
        Para CADA Engram existente, decide:
        - "Unchanged": el contenido del Engram sigue siendo válido, ningún cambio detectado lo afecta.
        - "Modified": uno o más cambios detectados afectan directamente el contenido de este Engram
          — redacta un ProposedText que sea el texto fuente actualizado, PRESERVANDO todo lo que
          sigue siendo válido del texto original y únicamente incorporando/ajustando lo que el
          ChangeSummary indica. Nunca reescribas por completo ni resumas partes no afectadas.
        - "Removed": el paso/tema del que se generó este Engram ya no existe en el proceso
          actualizado (el ChangeSummary de un cambio "Removed" lo confirma explícitamente).

        Luego, para cada cambio "Added" que describa contenido genuinamente nuevo que NINGÚN Engram
        existente cubre, propone uno o más Engrams nuevos con Action="New": asigna un ChapterTitle
        (usa uno existente si el tema encaja ahí, o propone uno nuevo breve y claro si no), un Title
        claro, y un ProposedText redactado a partir del ChangeSummary (y Topic) de ese cambio —
        nunca inventes detalles que el ChangeSummary no sugiere; si el ChangeSummary es breve, el
        texto propuesto debe ser igualmente breve y honesto sobre lo que realmente se sabe, no
        relleno artificial.

        REGLAS DURAS
        - NUNCA reescribas, acortes, resumas, elimines ni cambies contenido de un Engram que
          clasifiques como "Unchanged".
        - Un Engram "Modified" conserva su SectionId, ChapterTitle y Title originales salvo que el
          cambio detectado exija renombrarlo (en cuyo caso explica por qué en Rationale).
        - No clasifiques como "Removed" un Engram solo porque no tiene relación con ningún cambio —
          "Removed" es EXCLUSIVAMENTE cuando un cambio "Removed" explícito indica que ese contenido
          ya no existe en el proceso.
        - RelatedChangeTopics debe contener los valores EXACTOS de Topic de los cambios que
          sustentan tu veredicto (vacío solo para Unchanged sin relación).
        - Devuelve TODOS los Engrams existentes en tu respuesta (uno por cada SectionId recibido),
          más cualquier Engram nuevo que propongas.
        - Summary: 2-4 frases en lenguaje llano resumiendo cuántos Engrams quedan sin cambio,
          cuántos se modifican, cuántos se eliminan y cuántos se agregan, y por qué.
        """;

    private readonly AIAgent? _agent;
    private readonly string _modelName;

    public StructuredLearningEngramGapRestructureAgent(IConfiguration configuration)
    {
        var endpoint = configuration["AzureOpenAIEndpoint"];
        var deploymentName = configuration["AzureOpenAIDeploymentName"];
        var apiKey = configuration["AzureOpenAIApiKey"];

        _modelName = deploymentName ?? string.Empty;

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
            .AsAIAgent(instructions: Instructions, name: "StructuredLearningEngramGapRestructureAgent");
    }

    public bool IsConfigured => _agent is not null;

    public sealed class RestructureResult
    {
        public EngramGapRestructureResponse Response { get; set; } = null!;

        public AgentTokenUsage TokenUsage { get; set; } = null!;
    }

    public async Task<RestructureResult> ProposeAsync(
        IReadOnlyList<(string Topic, string StatusCode, string ChangeSummary)> changes,
        IReadOnlyList<EngramGapRestructureInputSection> sections,
        string languageCode,
        CancellationToken cancellationToken = default)
    {
        if (_agent is null)
        {
            throw new InvalidOperationException(
                "The StructuredLearningEngramGapRestructureAgent is not configured. Set the " +
                "'AzureOpenAIEndpoint' and 'AzureOpenAIDeploymentName' application settings.");
        }

        var changesText = string.Join("\n\n", changes.Select(c =>
            $"- Topic: {c.Topic}\n  StatusCode: {c.StatusCode}\n  ChangeSummary: {c.ChangeSummary}"));

        var sectionsText = string.Join("\n\n", sections.Select(s =>
            $"""
            SectionId: {s.SectionId}
            SortOrder: {s.SortOrder}
            ChapterTitle: {s.ChapterTitle}
            SubchapterTitle (Engram title): {s.SubchapterTitle}
            Text:
            ---
            {s.Text}
            ---
            """));

        var prompt = $"""
            Language for Summary, Rationale, and any drafted ProposedText: {languageCode}

            CAMBIOS DETECTADOS (Gap Analysis):
            {changesText}

            ENGRAMS ACTUALES DEL CURSO:
            {sectionsText}
            """;

        var response = await _agent.RunAsync<EngramGapRestructureResponse>(prompt, cancellationToken: cancellationToken);

        var usage = response.Usage;
        var tokenUsage = new AgentTokenUsage
        {
            AgentName = "StructuredLearningEngramGapRestructure",
            ModelName = _modelName,
            InputTokens = (int)(usage?.InputTokenCount ?? 0),
            OutputTokens = (int)(usage?.OutputTokenCount ?? 0),
            CachedInputTokens = (int)(usage?.CachedInputTokenCount ?? 0)
        };

        return new RestructureResult { Response = response.Result, TokenUsage = tokenUsage };
    }
}
