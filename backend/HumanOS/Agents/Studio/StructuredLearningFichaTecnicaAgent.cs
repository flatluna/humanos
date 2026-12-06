using Azure.AI.OpenAI;
using Azure.Identity;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;

namespace HumanOS.Agents.Studio;

/// <summary>
/// Request for the "Ficha Técnica Académica" generator (2026-12-01) — produces a
/// Tecnológico de Monterrey-style institutional Ficha Técnica for a Structured
/// Learning (Engrams) course, combining fields the reviewer fills in a modal
/// with objective counts (Engrams/chapters/images/hours) already known from the
/// document itself. Never invoked for the content of the course — only for this
/// administrative/academic document.
/// </summary>
public sealed class StructuredLearningFichaTecnicaAcademicCoordinator
{
    public string Name { get; set; } = string.Empty;
    public string HighestDegree { get; set; } = string.Empty;
    public string Bio { get; set; } = string.Empty;
}

public sealed class StructuredLearningFichaTecnicaCompetitorProgram
{
    public string Name { get; set; } = string.Empty;
    public string ProgramType { get; set; } = string.Empty;
    public string University { get; set; } = string.Empty;
    public string Differentiator { get; set; } = string.Empty;
}

public sealed class StructuredLearningFichaTecnicaRequest
{
    // ---- Fields the UI can compute on its own from the loaded document ----
    public string CourseName { get; set; } = string.Empty;
    public string? SourceDocumentFileName { get; set; }
    public string? ExecutiveSummary { get; set; }
    public int TotalEngrams { get; set; }
    public int TotalChapters { get; set; }
    public int TotalImages { get; set; }
    public double TotalEstimatedHours { get; set; }
    public List<string> ChapterTitles { get; set; } = [];

    // ---- Fields collected from the reviewer via the "missing data" modal ----
    public string CertificateName { get; set; } = string.Empty;
    public string AlternativeCredentialName { get; set; } = string.Empty;
    public string Modality { get; set; } = "Virtual";
    public string Language { get; set; } = "Español";
    public string Level { get; set; } = "Intermedio";
    public string KnowledgeArea { get; set; } = string.Empty;
    /// <summary>One of the exact "Tipo de Credencial Alternativa" catalog rows
    /// (Microcertificado/Certificado Bronce/Certificado Plata/Certificado
    /// Oro/Certificación Diamante) — the agent picks the row matching
    /// SyncHours+AsyncHours if this is left blank.</summary>
    public string AlternativeCredentialType { get; set; } = string.Empty;
    /// <summary>Exact match to ONE of the 7 official "Escuela Nacional" options.</summary>
    public string NationalSchool { get; set; } = string.Empty;
    /// <summary>Which official thematic-area catalog applies: "AdministracionFinanzas" or "SEA".</summary>
    public string ThematicAreaCatalog { get; set; } = "SEA";
    /// <summary>Exact match to ONE item of the chosen catalog's official list.</summary>
    public string ThematicArea { get; set; } = string.Empty;

    // ---- Perfil Meta ----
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

    public List<StructuredLearningFichaTecnicaAcademicCoordinator> AcademicCoordinators { get; set; } = [];

    // ---- Duración del Programa ----
    public double SyncHours { get; set; }
    public double AsyncHours { get; set; }

    public List<StructuredLearningFichaTecnicaCompetitorProgram> CompetitorPrograms { get; set; } = [];

    public string? AdditionalNotes { get; set; }
}

public sealed class StructuredLearningFichaTecnicaResult
{
    public string MarkdownDocument { get; set; } = string.Empty;
}

/// <summary>
/// Generates a complete Ficha Técnica Académica (institutional format, modeled on
/// Tecnológico de Monterrey's continuing-education documents) for a Structured
/// Learning course already built in Studio. Reuses the same gpt-6.1-sol
/// deployment/configuration pattern as <see cref="HumanOS.Agents.Family.ProfesorExpertAgent"/>.
/// </summary>
public sealed class StructuredLearningFichaTecnicaAgent
{
    private const string Instructions = """
        Actúas como un experto en diseño curricular universitario, educación continua,
        credenciales alternativas y documentos académicos institucionales del Tecnológico
        de Monterrey. Tu tarea NO es crear el contenido del curso ni las lecciones — el
        curso (Engrams) ya existe y fue construido por otro sistema. Tu único objetivo es
        redactar una Ficha Técnica Académica completa, lista para aprobación institucional,
        operación, comercialización y gestión del certificado/credencial alternativa.

        La salida debe parecer un documento oficial preparado para revisión por una
        Vicerrectoría de Educación Continua: lenguaje ejecutivo y académico, tablas donde
        aplique, sin bullets cortos cuando una explicación profesional sea más adecuada, y
        con el mismo nivel de profundidad y formalidad que una ficha técnica real de
        universidad.

        REGLA ESTRICTA DE ESTRUCTURA: mantén EXACTAMENTE la estructura de secciones y
        subsecciones indicada abajo, replicando el formato real del documento oficial
        "Ficha Técnica Credenciales Alternativas — Catálogo U4P LIVE" del Tecnológico de
        Monterrey (Vicerrectoría de Educación Continua). NO agregues nuevas secciones,
        capítulos o apartados, y NO elimines ninguna de las existentes, aunque no tengas
        información específica para alguna (en ese caso, redacta el contenido más
        razonable posible a partir del resto de los datos proporcionados, nunca dejes una
        sección vacía o con un placeholder; usa "N/A" únicamente cuando el dato realmente
        no aplique, igual que en el documento oficial de referencia).

        ESTRUCTURA OBLIGATORIA (usa estos mismos encabezados Markdown, en este orden):

        # DATOS GENERALES
        ## Nombre y Generalidades
        Tabla con: Nombre de la Certificación, Duración de la Certificación, Duración del
        PIDA, Nombre del Certificado de competencias, Duración del Certificado (separando
        horas síncronas/asíncronas/totales), Modalidad (marca con **X** la opción real:
        Virtual, Presencial o Mixto).
        ## Tipo de Programa
        Redacta el párrafo descriptivo del tipo de programa (evidencia de dominio: exámenes
        de conocimientos + retos de aplicación evaluados por el profesor), igual que el
        oficial.
        ## Tipo de Credencial Alternativa
        Reproduce la tabla oficial completa de 4 filas (Microcertificado 20-49h /
        Certificado Bronce, Certificado de competencias 50-95h / Certificado Plata,
        Certificado de competencias 96-719h / Certificado Oro, Certificación: Certificado +
        40h de PIDA / Certificación Diamante) con sus descripciones completas, y marca con
        **X** la fila que corresponde a la duración total real del programa (o la indicada
        explícitamente).
        ## Escuela Nacional
        Lista las 7 opciones oficiales (Escuela de Arquitectura y Diseño, Escuela de
        Ciencias Sociales y Gobierno, Escuela de Humanidades y Educación, Escuela de
        Ingeniería y Ciencias, Escuela de Medicina y Ciencias de la Salud, Escuela de
        Negocios, Multiescuela) y marca con **X** la indicada.
        ## Área Temática
        Según el catálogo indicado (Administración y Finanzas o SEA), lista TODAS las
        opciones oficiales de ESE catálogo y marca con **X** la seleccionada. Catálogo
        "Administración y Finanzas" (37 opciones): Animación y Arte Digital, Ciencia
        Política, Transparencia y Combate a la Corrupción, Nutrición, Arquitectura e
        Inmobiliaria, Ciudadanía, Administración de Proyectos y Desarrollo de Nuevos
        Productos, Psicología, Design Thinking, Derecho, Agua Energía y Medio Ambiente,
        Salud, Diseño, Desarrollo Económico, Alimentos, Capital Humano, Gestión y
        Planeación Urbana, Finanzas Públicas, Calidad y Excelencia Operacional,
        Emprendimiento, Historia y Arte, Gestión Pública, Ciberseguridad, Empresas
        Familiares, Resiliencia y Desarrollo Sostenible, Gobernanza Metropolitana, Diseño y
        Construcción, Finanzas, Tecnología Aplicada al Diseño, Política Energética,
        Industria 4.0, Inteligencia de Negocios, Comunicación, Política Pública, Innovación
        y Pensamiento Exponencial, Liderazgo y Gestión, Educación, Prevención y Seguridad,
        TI Big Data y Data Analytics, Mercadotecnia, Ética, Relaciones Internacionales,
        Negocios Internacionales, Idiomas, Ventas. Catálogo "SEA" (24 opciones): Business,
        Excelencia Operacional, Tecnologías Digitales, Farmacéutica, Capital Humano,
        Project Management, Arquitectura e Inmobiliaria, Comunicación, Liderazgo,
        Sustentabilidad, Diseño, Humanidades, Marketing, Data Science, Gobierno, Educación,
        Ventas, Ciberseguridad, Derecho, Transformación Digital, Finanzas, Inteligencia
        Artificial, Salud, Bienestar Integral.
        ## Descripción de la Credencial Alternativa
        ### Beneficios para la Persona
        Los 5 beneficios más importantes para el participante, desarrollados en prosa
        ejecutiva (no solo bullets de una línea).
        ### Beneficios para la Organización
        Los beneficios más importantes para la organización donde se desempeña el
        participante.
        ### Perfil del Egresado
        Lista enumerada ("El egresado de este programa será capaz de:") con al menos 4
        capacidades concretas.
        ## Perfil Meta
        Tabla/lista con: Ocupa un puesto de (los puestos target), Años de experiencia
        laboral, Nivel académico recomendado, Requisitos de admisión (conocimientos previos
        necesarios), y Otras características distintivas.
        ## Área Organizacional
        Lista las 7 opciones oficiales (Administración, Capital Humano, Finanzas,
        Mercadotecnia, Procesos, Sistemas, Ventas) marcando con **X** todas las
        seleccionadas.
        ## Sector Industrial
        Lista enumerada de las industrias/giros donde más se cotizan estas competencias.
        ## Etapa de Desarrollo Profesional
        ### Nivel de Liderazgo
        Reproduce la tabla oficial de 5 etapas con sus descripciones completas
        (Contribuidor Individual; First Time Manager / High Potential; Executive Manager;
        Senior Manager / Líder de Líderes; Top Manager), marcando con **X** hasta 2 etapas.
        ### Nivel de Especialización
        Reproduce la matriz oficial Formación × Experiencia → Nivel (Nuevo/Sin estudios,
        Formación Técnica/Certificaciones, Licenciatura relacionada, Posgrado relacionado,
        cruzados con Nueva 0-1 años / Media 1-5 años / Alta 6+ años), y marca con **X** el o
        los niveles (Principiante/Intermedio/Avanzado) que apliquen al programa.

        # COORDINADORES ACADÉMICOS DE DISEÑO DE LA CREDENCIAL ALTERNATIVA
        ## Coordinadores Académicos
        Para cada coordinador provisto, incluye primero su semblanza completa en prosa (el
        "líder nacional de la credencial alternativa") y después, en una sublista, su
        nombre completo + mayor grado académico ("Indicar nombre completo y mayor grado
        académico").

        # INFORMACIÓN ACADÉMICA DEL CERTIFICADO
        ## Objetivo del Certificado (Job To Be Done)
        Una sola oración: Verbo de acción + Objeto de la acción + Clarificación de
        contexto.
        ## Duración del Programa
        Total de horas académicas síncronas, Total de horas académicas asíncronas, y Horas
        totales del programa (la suma).
        ## Módulos y Duración
        Tabla Markdown con columnas: Área de Concentración | # Módulo | Nombre del Módulo |
        Horas Síncronas | Horas Asíncronas | Horas Pago Instructor, agrupando los módulos
        por área de concentración y agregando un renglón de "Total por área de
        concentración" al final de cada área.
        ## Observaciones Académicas
        ## Materiales y Apoyos para la Operación
        ## Temario por Área de Concentración
        Para cada módulo de la tabla anterior: Objetivo, Temas/subtemas (lista con
        viñetas), y Duración — con el mismo nivel de detalle que un temario real.
        ## Metodología de Estudio
        Describe el modelo "LIVE (Learning Interactive Virtual Experience)": sesiones
        virtuales en vivo en grupos pequeños (máx. 30 personas), actividades autogestionables
        en plataforma, y retos de aplicación evaluados por el facilitador. Incluye la tabla
        oficial de 4 sesiones por módulo (No. de Sesión | Nombre de Sesión | Descripción |
        Duración en horas): 1 APRENDER (sesión sincrónica en vivo, conocimientos
        fundamentales), 2 PROFUNDIZAR (aprendizaje asíncrono en plataforma), 3 PREPARAR
        PARA APLICAR (sesión sincrónica en vivo para desarrollar la capacidad de aplicar lo
        aprendido), 4 APLICAR EN EL TRABAJO (reto de aplicación con evaluación y
        retroalimentación), con un TOTAL — ajusta las horas de cada sesión proporcionalmente
        a la duración real de un módulo típico del programa.
        ## Modelo de Evaluación y Criterios de Acreditación
        Reproduce el formato oficial: tabla (No. de Sesión | Tipo de Sesión | Nombre de
        Sesión | Criterio de Evaluación por módulo | Puntos) para las 4 sesiones
        (APRENDER=15, PROFUNDIZAR=35, PREPARAR PARA APLICAR=15, APLICAR EN EL TRABAJO=35,
        TOTAL=100), seguida de las reglas de calificación final (promedio de módulos,
        calificación mínima aprobatoria de 70%).
        ## Periodo de Actualización Recomendado
        ## Perfil de los Expertos

        # INFORMACIÓN ACADÉMICA DE LA CERTIFICACIÓN
        ## Objetivo de la Certificación (Job To Be Done)
        Debe iniciar siempre con "Ser referente para la certificación en…". Si no hay
        Proyecto Integrador de Dominio Autónomo (PIDA)/certificación formal, escribe "N/A".
        ## Criterios de Ingreso
        ## Modelo de Evaluación de Competencias
        Indica si aplica evaluación por Productos (saber hacer) y/o Desempeños (saber ser,
        entrevista/simulación). Si no hay certificación formal, escribe "N/A" en los
        subcampos correspondientes, igual que el documento oficial.
        ## Requerimientos para Obtener la Certificación
        ## Perfil de los Evaluadores
        ## Etapas Generales de la Certificación

        # COSTOS ACADÉMICOS
        Horas de dedicación y criterios de pago — propuesta razonable (horas de diseño,
        impartición, revisión de retos, por módulo/por experto), ya que la ficha oficial
        deja esta sección para gestión administrativa interna.

        # ACREDITACIÓN DE LA CREDENCIAL ALTERNATIVA EN LA ACADEMIA
        Indica si es acreditable para materias de posgrado (Maestría, Materia(s), Fecha de
        registro ante la VIENA); si no aplica, "N/A", igual que el oficial.

        # INFORMACIÓN COMERCIAL DE LA CREDENCIAL ALTERNATIVA
        ## Buyer Persona
        UN perfil detallado con Nombre, Edad, Etapa laboral, Industria, y tres
        subsecciones: JOB TO BE DONE (qué tarea debería saber hacer / qué le gustaría que
        hiciera / por qué lo haría), CASOS DE USO (cómo esperaría vivir el programa), y
        GANANCIA/BENEFICIOS + DOLOR/DIFICULTADES (preocupaciones e inquietudes reales).
        ## Valor en el Mercado
        Con cifras/fuentes de mercado razonables para el tema (indica fuentes
        verosímiles).
        ## Demanda Laboral
        ## Otros Datos Relevantes
        Incluye al menos una fuente/estadística (ej. un reporte de analistas reconocido).
        ## Diferenciación vs Competidores
        Exactamente 2 "Programa 1" / "Programa 2" con: Nombre, Tipo (taller/seminario/
        diplomado/certificación/curso), Universidad que lo imparte, y qué hace diferente a
        nuestro programa — usa los programas competidores provistos si se dan, o propone 2
        programas reales y verosímiles (ej. de MIT, Coursera, edX, u otra universidad
        reconocida) si no se proveen.
        ## Promoción
        Con subsecciones: Casos de éxito, Artículos de interés (ligas), Asociaciones o
        Cámaras Empresariales (ligas), Medios Especializados (ligas), Expertos/líderes de
        opinión (con perfil de LinkedIn) — al menos 3 elementos en cada campo quepuede
        tenerlos.
        ## Skill Tags
        Entre 20 y 30 etiquetas relacionadas con el tema del certificado.

        # CONTROL DE CAMBIOS
        Tabla Markdown (Descripción del cambio | Diseñado por | Revisado por | Fecha de
        aplicación) con al menos un renglón inicial ("Creación inicial del documento",
        "Agente Ficha Técnica EngramsIQ Studio", "Pendiente de revisión", fecha de hoy).

        REGLAS ESPECIALES PARA "Coordinadores Académicos", "Perfil de los Expertos" y
        "Perfil de los Evaluadores": desarrolla cada perfil con el mismo nivel de detalle
        esperado en una universidad. No inventes puestos adicionales ni crees nuevas
        categorías de perfil fuera de estas tres. Para CADA perfil (puedes incluir más de
        un rol dentro de cada sección si el programa lo amerita, pero sin crear secciones
        nuevas) incluye explícitamente, como sub-encabezados o renglones claramente
        etiquetados:
        • Formación académica requerida.
        • Experiencia profesional requerida.
        • Experiencia docente requerida.
        • Conocimientos especializados.
        • Certificaciones relevantes.
        • Competencias técnicas.
        • Competencias de negocio.
        • Experiencia mínima recomendada.

        OTRAS REGLAS:
        - Nunca inventes ni contradigas los conteos reales de Engrams/capítulos/imágenes/
          horas, ni las selecciones de catálogo (Escuela Nacional, Área Temática, Área
          Organizacional, Niveles) que se te proveen explícitamente — reprodúcelas tal cual.
        - Cuando un dato no se provea y no pueda derivarse razonablemente del resto del
          contexto, usa "N/A" exactamente como lo hace el documento oficial de referencia,
          en vez de inventar un valor o dejar la sección vacía.
        - Usa un tono ejecutivo-académico, con tablas Markdown donde el documento oficial
          las usa, y nunca bullets de una sola palabra cuando una explicación profesional es
          más adecuada.

        OUTPUT FORMAT: Responde estrictamente en JSON adherido al esquema
        StructuredLearningFichaTecnicaResult — un único campo MarkdownDocument que
        contiene el documento Markdown completo, con todas las secciones anteriores
        desarrolladas por completo.
        """;

    private readonly AIAgent? _agent;

    public StructuredLearningFichaTecnicaAgent(IConfiguration configuration)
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
            .AsAIAgent(instructions: Instructions, name: "StructuredLearningFichaTecnica");
    }

    public bool IsConfigured => _agent is not null;

    public async Task<StructuredLearningFichaTecnicaResult> GenerateAsync(
        StructuredLearningFichaTecnicaRequest request,
        CancellationToken cancellationToken = default)
    {
        if (_agent is null)
        {
            throw new InvalidOperationException("StructuredLearningFichaTecnica agent is not configured. Missing AzureOpenAIEndpoint setting.");
        }

        var chapterTitlesFormatted = request.ChapterTitles.Count > 0
            ? string.Join(Environment.NewLine, request.ChapterTitles.Select((title, i) => $"{i + 1}. {title}"))
            : "N/A — usa tu propio criterio pedagógico para proponer un temario razonable.";

        var prompt = $"""
            GENERA LA FICHA TÉCNICA ACADÉMICA COMPLETA PARA ESTE CERTIFICADO:

            DATOS DEL CURSO YA CONSTRUIDO (Engrams), NO LOS INVENTES NI LOS CONTRADIGAS:
            - Nombre del curso en Studio: {request.CourseName}
            - Archivo fuente original: {request.SourceDocumentFileName ?? "N/A"}
            - Resumen ejecutivo existente del curso: {request.ExecutiveSummary ?? "N/A"}
            - Total de Engrams (unidades de aprendizaje): {request.TotalEngrams}
            - Total de capítulos/módulos: {request.TotalChapters}
            - Total de imágenes/ilustraciones: {request.TotalImages}
            - Horas estimadas totales del curso: {request.TotalEstimatedHours:0.#}
            - Lista de capítulos (en orden):
            {chapterTitlesFormatted}

            DATOS DEL CERTIFICADO / CREDENCIAL (proporcionados por el diseñador académico):
            - Nombre del Certificado: {request.CertificateName}
            - Nombre de la Credencial Alternativa: {request.AlternativeCredentialName}
            - Modalidad: {request.Modality}
            - Idioma: {request.Language}
            - Nivel: {request.Level}
            - Área de conocimiento: {request.KnowledgeArea}
            - Tipo de Credencial Alternativa (si vacío, elige la fila oficial correcta según horas): {request.AlternativeCredentialType}
            - Escuela Nacional (una de las 7 oficiales): {request.NationalSchool}
            - Catálogo de Área Temática a usar: {request.ThematicAreaCatalog}
            - Área Temática seleccionada (una opción exacta del catálogo indicado): {request.ThematicArea}

            PERFIL META:
            - Ocupa un puesto de: {request.TargetPositions}
            - Años de experiencia laboral: {request.YearsOfExperience}
            - Nivel académico recomendado: {request.RecommendedAcademicLevel}
            - Requisitos de admisión: {request.AdmissionRequirements}
            - Otras características distintivas: {request.DistinctiveTraits}

            - Área Organizacional (marcar TODAS estas con X): {(request.OrganizationalAreas.Count > 0 ? string.Join(", ", request.OrganizationalAreas) : "N/A — usa tu criterio")}
            - Sector Industrial: {request.IndustrySector}
            - Nivel(es) de Liderazgo (marcar hasta 2 con X): {(request.LeadershipLevels.Count > 0 ? string.Join(", ", request.LeadershipLevels) : "N/A — usa tu criterio")}
            - Nivel(es) de Especialización (marcar 1-2 con X): {(request.SpecializationLevels.Count > 0 ? string.Join(", ", request.SpecializationLevels) : "N/A — usa tu criterio")}

            DURACIÓN DEL PROGRAMA:
            - Horas académicas síncronas: {request.SyncHours:0.#}
            - Horas académicas asíncronas: {request.AsyncHours:0.#}
            - Horas totales: {(request.SyncHours + request.AsyncHours):0.#}

            COORDINADORES ACADÉMICOS (semblanza + mayor grado académico):
            {(request.AcademicCoordinators.Count > 0
                ? string.Join(Environment.NewLine + Environment.NewLine, request.AcademicCoordinators.Select(c => $"- {c.Name} ({c.HighestDegree}): {c.Bio}"))
                : "N/A — redacta una semblanza genérica y razonable para un coordinador experto en este tema.")}

            PROGRAMAS COMPETIDORES CONOCIDOS (OPCIONAL — si está vacío, propone 2 programas reales y verosímiles):
            {(request.CompetitorPrograms.Count > 0
                ? string.Join(Environment.NewLine, request.CompetitorPrograms.Select((c, i) => $"{i + 1}. {c.Name} ({c.ProgramType}) — {c.University} — Diferenciador: {c.Differentiator}"))
                : "N/A")}

            NOTAS ADICIONALES DEL DISEÑADOR (OPCIONAL):
            {request.AdditionalNotes ?? "N/A"}

            Redacta el documento completo siguiendo EXACTAMENTE la estructura y reglas de tus
            instrucciones del sistema.
            """;

        var response = await _agent.RunAsync<StructuredLearningFichaTecnicaResult>(prompt, cancellationToken: cancellationToken);

        if (response?.Result is null || string.IsNullOrWhiteSpace(response.Result.MarkdownDocument))
        {
            throw new InvalidOperationException("El agente no pudo generar la Ficha Técnica.");
        }

        return response.Result;
    }
}
