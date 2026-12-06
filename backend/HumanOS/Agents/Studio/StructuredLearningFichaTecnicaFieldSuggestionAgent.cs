using Azure.AI.OpenAI;
using Azure.Identity;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;

namespace HumanOS.Agents.Studio;

/// <summary>
/// Request for the "Sugerir con IA" button (2026-12-01) — a lightweight,
/// fast agent that only PROPOSES values for the Ficha Técnica modal's form
/// fields (editable afterwards by the reviewer) by reading the already-built
/// course's name/summary/chapters. It deliberately does NOT suggest
/// Coordinadores Académicos or Programas Competidores, since the AI has no
/// reliable knowledge of real people or real named competing programs for
/// this specific institution — those stay blank for the reviewer to fill in.
/// </summary>
public sealed class StructuredLearningFichaTecnicaFieldSuggestionRequest
{
    public string CourseName { get; set; } = string.Empty;
    public string? SourceDocumentFileName { get; set; }
    public string? ExecutiveSummary { get; set; }
    public int TotalEngrams { get; set; }
    public int TotalChapters { get; set; }
    public double TotalEstimatedHours { get; set; }
    public List<string> ChapterTitles { get; set; } = [];
}

public sealed class StructuredLearningFichaTecnicaFieldSuggestionResult
{
    public string CertificateName { get; set; } = string.Empty;
    public string AlternativeCredentialName { get; set; } = string.Empty;
    public string KnowledgeArea { get; set; } = string.Empty;
    public string Level { get; set; } = string.Empty;

    /// <summary>One of: Microcertificado/Certificado Bronce, Certificado de
    /// competencias/Certificado Plata, Certificado de competencias/Certificado
    /// Oro, Certificación/Certificación Diamante — chosen using SyncHours+AsyncHours.</summary>
    public string AlternativeCredentialType { get; set; } = string.Empty;
    /// <summary>Exact match to ONE of the 7 official "Escuela Nacional" options.</summary>
    public string NationalSchool { get; set; } = string.Empty;
    /// <summary>"AdministracionFinanzas" or "SEA".</summary>
    public string ThematicAreaCatalog { get; set; } = "SEA";
    /// <summary>Exact match to ONE item of the chosen catalog's official list.</summary>
    public string ThematicArea { get; set; } = string.Empty;

    public string TargetPositions { get; set; } = string.Empty;
    public string YearsOfExperience { get; set; } = string.Empty;
    public string RecommendedAcademicLevel { get; set; } = string.Empty;
    public string AdmissionRequirements { get; set; } = string.Empty;
    public string DistinctiveTraits { get; set; } = string.Empty;

    /// <summary>Subset (any number) of the 7 official "Área Organizacional" options.</summary>
    public List<string> OrganizationalAreas { get; set; } = [];
    public string IndustrySector { get; set; } = string.Empty;
    /// <summary>Up to 2 of the 5 official "Nivel de Liderazgo" stages.</summary>
    public List<string> LeadershipLevels { get; set; } = [];
    /// <summary>1-2 of "Principiante" / "Intermedio" / "Avanzado".</summary>
    public List<string> SpecializationLevels { get; set; } = [];

    public double SyncHours { get; set; }
    public double AsyncHours { get; set; }
}

public sealed class StructuredLearningFichaTecnicaFieldSuggestionAgent
{
    private const string Instructions = """
        Eres un experto en diseño curricular universitario y educación continua del
        Tecnológico de Monterrey. Tu única tarea es PROPONER valores razonables para
        los campos de un formulario de Ficha Técnica Académica, a partir del nombre,
        resumen ejecutivo y capítulos de un curso YA CONSTRUIDO. El reviewer podrá
        editar cualquier valor que propongas, así que prioriza precisión y
        coherencia con los catálogos oficiales sobre creatividad.

        REGLAS DE CATÁLOGOS (nunca propongas un valor fuera de estas listas exactas):
        - Escuela Nacional (elige 1): Escuela de Arquitectura y Diseño, Escuela de
          Ciencias Sociales y Gobierno, Escuela de Humanidades y Educación, Escuela
          de Ingeniería y Ciencias, Escuela de Medicina y Ciencias de la Salud,
          Escuela de Negocios, Multiescuela.
        - ThematicAreaCatalog: decide si "SEA" o "AdministracionFinanzas" encaja
          mejor con el tema del curso, y elige ThematicArea como UNA opción exacta
          de ese catálogo:
          * Catálogo SEA: Business, Excelencia Operacional, Tecnologías Digitales,
            Farmacéutica, Capital Humano, Project Management, Arquitectura e
            Inmobiliaria, Comunicación, Liderazgo, Sustentabilidad, Diseño,
            Humanidades, Marketing, Data Science, Gobierno, Educación, Ventas,
            Ciberseguridad, Derecho, Transformación Digital, Finanzas,
            Inteligencia Artificial, Salud, Bienestar Integral.
          * Catálogo AdministracionFinanzas: Animación y Arte Digital, Ciencia
            Política, Transparencia y Combate a la Corrupción, Nutrición,
            Arquitectura e Inmobiliaria, Ciudadanía, Administración de Proyectos y
            Desarrollo de Nuevos Productos, Psicología, Design Thinking, Derecho,
            Agua Energía y Medio Ambiente, Salud, Diseño, Desarrollo Económico,
            Alimentos, Capital Humano, Gestión y Planeación Urbana, Finanzas
            Públicas, Calidad y Excelencia Operacional, Emprendimiento, Historia y
            Arte, Gestión Pública, Ciberseguridad, Empresas Familiares, Resiliencia
            y Desarrollo Sostenible, Gobernanza Metropolitana, Diseño y
            Construcción, Finanzas, Tecnología Aplicada al Diseño, Política
            Energética, Industria 4.0, Inteligencia de Negocios, Comunicación,
            Política Pública, Innovación y Pensamiento Exponencial, Liderazgo y
            Gestión, Educación, Prevención y Seguridad, TI Big Data y Data
            Analytics, Mercadotecnia, Ética, Relaciones Internacionales, Negocios
            Internacionales, Idiomas, Ventas.
        - Área Organizacional (cualquier número de estas 7): Administración,
          Capital Humano, Finanzas, Mercadotecnia, Procesos, Sistemas, Ventas.
        - Nivel de Liderazgo (máximo 2 de estas 5): Contribuidor Individual, First
          Time Manager / High Potential, Executive Manager, Senior Manager / Líder
          de Líderes, Top Manager.
        - Nivel de Especialización (1 o 2 de): Principiante, Intermedio, Avanzado.
        - AlternativeCredentialType (elige según SyncHours+AsyncHours totales: 20-49h
          Microcertificado/Certificado Bronce; 50-95h Certificado de
          competencias/Certificado Plata; 96-719h Certificado de
          competencias/Certificado Oro; con ≥40h de PIDA adicionales,
          Certificación/Certificación Diamante).

        REGLAS ADICIONALES:
        - SyncHours + AsyncHours deben sumar aproximadamente TotalEstimatedHours
          (puedes repartir ~60% síncronas / 40% asíncronas si no hay mejor
          indicio).
        - CertificateName debe ser un nombre de certificado formal y comercial
          basado en el tema real del curso (no uses literalmente el nombre interno
          del curso en Studio si suena informal).
        - NO inventes coordinadores académicos ni programas competidores — este
          agente no sugiere esos campos.
        - Responde en español, con un tono ejecutivo-académico.

        OUTPUT FORMAT: Responde estrictamente en JSON adherido al esquema
        StructuredLearningFichaTecnicaFieldSuggestionResult.
        """;

    private readonly AIAgent? _agent;

    public StructuredLearningFichaTecnicaFieldSuggestionAgent(IConfiguration configuration)
    {
        var endpoint = configuration["Gpt61SolEndpoint"]
            ?? configuration["Gpt61Sol__Endpoint"]
            ?? configuration["AzureOpenAIEndpoint"];

        var deploymentName = configuration["Gpt61SolDeploymentName"]
            ?? configuration["Gpt61Sol__DeploymentName"]
            ?? configuration["Gpt61SolModel"]
            ?? "gpt-6.1-sol";

        var apiKey = configuration["Gpt61SolApiKey"]
            ?? configuration["Gpt61Sol__ApiKey"]
            ?? configuration["AzureOpenAIApiKey"];

        if (string.IsNullOrWhiteSpace(endpoint))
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
            .AsAIAgent(instructions: Instructions, name: "StructuredLearningFichaTecnicaFieldSuggestion");
    }

    public bool IsConfigured => _agent is not null;

    public async Task<StructuredLearningFichaTecnicaFieldSuggestionResult> SuggestAsync(
        StructuredLearningFichaTecnicaFieldSuggestionRequest request,
        CancellationToken cancellationToken = default)
    {
        if (_agent is null)
        {
            throw new InvalidOperationException("StructuredLearningFichaTecnicaFieldSuggestion agent is not configured. Missing AzureOpenAIEndpoint setting.");
        }

        var chapterTitlesFormatted = request.ChapterTitles.Count > 0
            ? string.Join(Environment.NewLine, request.ChapterTitles.Select((title, i) => $"{i + 1}. {title}"))
            : "N/A";

        var prompt = $"""
            PROPÓN LOS CAMPOS DEL FORMULARIO DE FICHA TÉCNICA PARA ESTE CURSO:

            - Nombre del curso en Studio: {request.CourseName}
            - Archivo fuente original: {request.SourceDocumentFileName ?? "N/A"}
            - Resumen ejecutivo del curso: {request.ExecutiveSummary ?? "N/A"}
            - Total de Engrams (unidades de aprendizaje): {request.TotalEngrams}
            - Total de capítulos/módulos: {request.TotalChapters}
            - Horas estimadas totales del curso: {request.TotalEstimatedHours:0.#}
            - Lista de capítulos (en orden):
            {chapterTitlesFormatted}

            Propón todos los campos del esquema siguiendo exactamente las reglas de
            catálogo de tus instrucciones del sistema.
            """;

        var response = await _agent.RunAsync<StructuredLearningFichaTecnicaFieldSuggestionResult>(prompt, cancellationToken: cancellationToken);

        if (response?.Result is null)
        {
            throw new InvalidOperationException("El agente no pudo proponer valores para la Ficha Técnica.");
        }

        return response.Result;
    }
}
