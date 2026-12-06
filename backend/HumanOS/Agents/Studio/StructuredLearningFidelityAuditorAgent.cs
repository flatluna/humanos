using Azure.AI.OpenAI;
using Azure.Identity;
using Microsoft.Agents.AI;
using Microsoft.Extensions.Configuration;
using OpenAI.Chat;

namespace HumanOS.Agents.Studio;

/// <summary>One omission/alteration found by the fidelity auditor.</summary>
public sealed class StructuredLearningFidelityFindingDto
{
    /// <summary>"Critical" (an essential concept/rule/sequence/example was omitted, changed, or
    /// contradicted) or "Minor" (a nuance/detail is thinner than the source but not misleading).</summary>
    public string Severity { get; set; } = string.Empty;

    /// <summary>The exact (or closely paraphrased) sentence/fragment from the SOURCE TEXT that was
    /// omitted, altered, or contradicted — lets the reviewer jump straight to it without rereading
    /// the whole section.</summary>
    public string SourceQuote { get; set; } = string.Empty;

    /// <summary>What's wrong: omitted / contradicted / reordered / invented / etc., in plain language.</summary>
    public string Issue { get; set; } = string.Empty;

    /// <summary>Concrete instruction for how to fix this specific finding when the Engram is
    /// regenerated (e.g. "Add the three Economic Drivers back into the Learn step's table").</summary>
    public string Recommendation { get; set; } = string.Empty;
}

public sealed class StructuredLearningFidelityAuditResponse
{
    /// <summary>True only when there are zero Critical findings — Minor findings alone do not fail
    /// the audit, since the Engram may still legitimately summarize/contextualize minor details.</summary>
    public bool Passed { get; set; }

    public List<StructuredLearningFidelityFindingDto> Findings { get; set; } = [];
}

/// <summary>
/// Post-generation guardrail (2026-11-25): after
/// <see cref="StructuredLearningSectionDesignerAgent"/> produces an Engram's full pedagogical
/// sequence, this agent compares the approved SOURCE TEXT against every generated step's content
/// to catch omissions, contradictions, reordered sequences, or invented facts that the mechanical
/// <see cref="StructuredLearningSectionEvaluator"/> checks (structure/length/overlap) cannot
/// detect — a step can be long and well-formed and still silently drop a decision rule or an
/// alternative the source listed. Used by StructuredLearningPedagogyService to auto-regenerate a
/// section ONCE (feeding these findings back into the designer as an additional instruction) when
/// a Critical finding is reported, instead of silently shipping an incomplete Engram.
/// </summary>
public sealed class StructuredLearningFidelityAuditorAgent
{
    private const string Instructions = """
        Actúa como un auditor de cobertura pedagógica y fidelidad de contenido.

        Tu tarea es comparar:
        1. El TEXTO FUENTE aprobado para esta sección (nunca otras secciones).
        2. El ENGRAM GENERADO completo a partir de ese texto fuente — todos sus pasos
           (Hypothesis/Before you start, Teaching/Learn, DeepDive, Recall, Production/Practice,
           Assessment, etc.), tal como se te entreguen.

        OBJETIVO
        Determinar si el Engram generado cubre de forma completa, correcta y pedagógicamente útil
        el texto fuente. NO evalúes la cobertura por el número de tokens/palabras — un Engram puede
        ser largo y aun así omitir elementos importantes. Verifica cada concepto, criterio,
        alternativa, ejemplo, secuencia, límite y regla de decisión de la fuente.

        REGLAS DE FIDELIDAD
        El Engram SÍ puede:
        - Explicar, desarrollar y contextualizar el contenido fuente.
        - Adaptar ejemplos y preguntas al rol del participante.
        - Crear Recall, Assessment, Practice y "My Workplace Application" fundamentados en la fuente.

        El Engram NO puede:
        - Omitir conceptos esenciales de la fuente.
        - Cambiar el significado de la fuente.
        - Contradecir una regla de decisión de la fuente.
        - Reordenar una secuencia cuando el orden original sea significativo (p. ej. un flujo de
          decisión paso a paso).
        - Presentar como hecho algo que la fuente no afirma.
        - Introducir una nueva metodología/framework como si perteneciera a la fuente.
        - Sustituir un ejemplo original sin conservar la idea que demuestra.
        - Convertir "usar IA" en la respuesta/recomendación predeterminada cuando la fuente no lo
          plantea así.

        SALIDA
        Devuelve SIEMPRE una lista de hallazgos (puede estar vacía si no hay ninguno). Para cada
        hallazgo da:
        - Severity: "Critical" (se omitió/alteró/contradijo algo esencial de la fuente) o "Minor"
          (un detalle/matiz quedó más delgado que la fuente pero no es engañoso ni esencial).
        - SourceQuote: cita exacta o muy cercana a la frase/fragmento del TEXTO FUENTE afectado —
          para que el revisor pueda ubicarlo sin releer toda la sección.
        - Issue: qué está mal, en una frase clara (omitido / contradicho / reordenado / inventado /
          ejemplo sustituido sin preservar la idea / etc.).
        - Recommendation: instrucción concreta y accionable de cómo corregirlo si se regenera el
          Engram (p. ej. "Agrega de vuelta los tres Economic Drivers a la tabla del paso Learn").

        Passed debe ser `true` únicamente cuando NO haya ningún hallazgo Critical. Hallazgos Minor
        por sí solos no reprueban la auditoría, pero igual repórtalos.

        Sé estricto pero justo: no inventes problemas que no existen solo para tener algo que
        reportar. Si el Engram cubre fielmente la fuente, devuelve Passed=true y Findings=[].
        """;

    private readonly AIAgent? _agent;
    private readonly string _modelName;

    public StructuredLearningFidelityAuditorAgent(IConfiguration configuration)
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
            .AsAIAgent(instructions: Instructions, name: "StructuredLearningFidelityAuditorAgent");
    }

    public bool IsConfigured => _agent is not null;

    public sealed class AuditResult
    {
        public StructuredLearningFidelityAuditResponse Response { get; set; } = null!;

        public AgentTokenUsage TokenUsage { get; set; } = null!;
    }

    public async Task<AuditResult> AuditAsync(
        string sourceText,
        string generatedEngramContent,
        string languageCode,
        CancellationToken cancellationToken = default)
    {
        if (_agent is null)
        {
            throw new InvalidOperationException(
                "The StructuredLearningFidelityAuditorAgent is not configured. Set the 'AzureOpenAIEndpoint' and " +
                "'AzureOpenAIDeploymentName' application settings.");
        }

        var prompt = $"""
            Language of both the source text and the generated Engram: {languageCode}

            TEXTO FUENTE:
            ---
            {sourceText}
            ---

            ENGRAM GENERADO:
            ---
            {generatedEngramContent}
            ---
            """;

        var response = await _agent.RunAsync<StructuredLearningFidelityAuditResponse>(prompt, cancellationToken: cancellationToken);

        var usage = response.Usage;
        var tokenUsage = new AgentTokenUsage
        {
            AgentName = "StructuredLearningFidelityAuditor",
            ModelName = _modelName,
            InputTokens = (int)(usage?.InputTokenCount ?? 0),
            OutputTokens = (int)(usage?.OutputTokenCount ?? 0),
            CachedInputTokens = (int)(usage?.CachedInputTokenCount ?? 0)
        };

        return new AuditResult { Response = response.Result, TokenUsage = tokenUsage };
    }
}
