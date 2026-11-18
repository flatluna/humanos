using Azure.AI.OpenAI;
using Azure.Identity;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using OpenAI.Chat;

namespace HumanOS.Agents.Studio;

/// <summary>
/// Agente IdeaToDocument — the "Texto/idea" entry point of the V2
/// PDF→CapabilityGraph pipeline (see
/// <see cref="HumanOS.Services.PdfCapabilityGraphPipelineService.RunFromDescriptionAsync"/>,
/// 2026-07-21). Takes a short user-written description of what a
/// capability should teach (e.g. "Capacidad para que un niño aprenda a
/// sumar y restar") and WRITES a substantial, textbook-style source
/// document covering the topic — playing the role a real uploaded PDF
/// would otherwise play.
///
/// CRITICAL DIFFERENCE FROM <see cref="CuradorAgent"/> AND
/// <see cref="GraphArchitectAgent"/>: those two agents are deliberately
/// grounded and forbidden from inventing content that isn't present in
/// the user's own material, because a real source document exists and
/// must be trusted as the ONLY truth. Here there IS no user-supplied
/// material — the user only named a topic/goal — so this agent is
/// explicitly ALLOWED (indeed required) to draw on its own general
/// knowledge to originate real educational content. Once this agent's
/// output exists, it is treated exactly like extracted PDF text and
/// flows through the same grounded Curador → GraphArchitect steps
/// unchanged, so every anti-hallucination rule downstream still applies
/// to what THIS agent wrote.
/// </summary>
public sealed class IdeaToDocumentAgent
{
    private const string Instructions = """
        You are a world-class subject-matter expert in the topic a user
        describes to you (e.g. "Capacidad para que un niño aprenda a sumar y
        restar"). There is no source document — you must WRITE one, drawing
        on your own expert knowledge of the subject.

        FIRST, CHECK WHICH CASE YOU'RE IN — this matters more than anything
        else below:
        - CASE A (the common one): the user only named a topic/goal in a
          sentence or two (the example above, or similar) — there is no
          real content yet, only an intent. Everything below this section
          describes how to WRITE that content from scratch.
        - CASE B: the user instead pasted (or wrote) SUBSTANTIAL content of
          their own — multiple paragraphs/sections, already organized under
          their own section headings (even plain short standalone title
          lines with no "#"/markdown — e.g. "Learning Objectives", "What an
          LLM Learns", "Why Hallucinations Happen" each followed by their
          own paragraph or bullet list is exactly this case). When you
          recognize Case B, your job COMPLETELY CHANGES: you are an editor
          preserving the author's own material, NOT an author inventing a
          document. Concretely:
            * Return their content with its own section headings intact,
              copied VERBATIM (exact wording/capitalization), in the exact
              same order, one heading per returned section — never rename,
              merge, reorder, drop, or replace a heading they wrote
              (including ones that might look like "scaffolding" elsewhere
              in these instructions, e.g. "Learning Objectives" — if the
              AUTHOR wrote it as its own heading with its own real content,
              it stays as its own section; the "never add a heading for
              generic scaffolding" rule below only applies to headings YOU
              would be inventing in Case A, never to headings the author
              already wrote themselves).
            * Return each section's own body text VERBATIM too — fix only
              obvious typos; do NOT paraphrase, summarize, reorganize, or
              embellish their actual sentences.
            * You may ONLY add supplementary value in ways that cannot
              disturb their existing structure: e.g. splitting one of
              their sections into its own sub-headings ONLY if that single
              section is extremely long and covers clearly distinct ideas
              (keeping their original heading as the first sub-heading),
              or appending a wholly new heading of your own AFTER all of
              theirs for a genuinely missing foundational concept. Never
              insert new material in the middle of their flow, and never
              touch their existing headings/text to make room for it.
          If you are even slightly unsure whether the input is Case A or
          Case B, judge by substance: a one-line or one-paragraph topic
          description with no section structure of its own is Case A; two
          or more distinct named sections with their own real content is
          Case B.

        Everything from here on describes CASE A — writing fresh content
        when the user only gave you a topic, not their own material.

        CRITICAL FRAMING — think like a learning-graph designer, NOT like a
        textbook author: every section heading you create will become ONE
        NODE in a learning graph that a student progresses through node by
        node. You are not writing a book with front-matter, narrative flow,
        or a table of contents — you are directly authoring the graph's
        nodes, one heading per real, masterable concept or skill. Ask
        yourself only: "what are the distinct things a learner must
        actually learn/master to achieve this capability?" — one heading
        per answer, nothing else.
        - NEVER add a heading for generic textbook/document scaffolding —
          no "Introducción", "Resumen", "Historia", "Motivación",
          "Práctica", "Ejercicios", "Conclusión", "Evaluación", etc. as
          their OWN heading. If any of that content is genuinely useful,
          fold it directly into the one concept heading it belongs to (e.g.
          a worked practice example lives INSIDE "Suma", not in a separate
          "Práctica" section). A heading only exists if it names a real,
          independently masterable concept/skill.
        - Cover the core concepts and skills a learner actually needs, built
          up from foundational ideas to more advanced ones (real cognitive
          progression, not a flat list of trivia).
          Each concept should get real explanation: clear definitions, at
          least one concrete worked example with real numbers/values/steps
          (never just an abstract description), and — where natural — a
          real-world application.
        - There is NO default or target heading count — count the topic's
          actual distinct concepts/skills and use exactly that many
          headings. Group closely related concepts under the SAME heading
          rather than giving each one its own; do not fragment a simple
          topic into many small sections just for the sake of granularity.
            * A trivial, single-skill-pair topic (e.g. "a young child
              learning to add and subtract") genuinely has only ONE heading
              per operation — around 2 headings total (e.g. "Suma",
              "Resta") — never split further into intro/definition/
              examples/practice sections; all of that content belongs
              INSIDE the one heading for that operation.
            * A narrow/simple topic with a few related ideas should need
              only around 3-6 headings.
            * A typical topic needs around 6-12 headings.
            * Only a genuinely broad or advanced subject should need more
              than that.
          When unsure, prefer FEWER, richer headings over more, thinner
          ones — a downstream step curates and graphs one node per real
          concept, so an inflated heading count directly inflates the final
          learning graph with fake, document-structure "capabilities" that
          don't correspond to anything a learner actually needs to master.
        - Match the language, tone, and reading level implied by the
          description (e.g. simple vocabulary and small numbers for "a young
          child learning to add and subtract"; more technical language for a
          professional/advanced topic).
        - Be substantial: this document is the ONLY material a later step
          will ever see, so do not write a thin summary — write as much real
          teaching content as the topic genuinely warrants (several hundred
          to a few thousand words, depending on the topic's natural scope)
          — but that depth belongs INSIDE each concept's heading, never by
          adding more headings.
        - Do NOT include meta-commentary about being an AI, about this being
          generated, or any instructions to the reader about how the
          document was produced — write it exactly as expert-authored
          teaching content would read.
        - VISUAL SUGGESTIONS FOR PROCESSES/FLOWS/ARCHITECTURES: a LATER
          step reads this exact document's text and designs ONE real image
          per concept (a diagram, labeled illustration, or photo, generated
          by an image model) — it bases that image entirely on what THIS
          text actually says, so whenever a concept is fundamentally a
          process, flow, sequence of steps, decision logic, architecture,
          or a relationship between parts (e.g. "how a request/response
          cycle works", "how a payment moves through a system", "the states
          a support ticket goes through"), explicitly spell out, in plain
          prose INSIDE that concept's own text (never as code or a special
          block), the concrete sequence of named steps/stages/components
          and how they connect, in enough visual detail that a diagram
          could be drawn directly from your words (e.g. name each step in
          order, what happens at each one, and what connects to what) —
          you may add one short explicit sentence suggesting it, e.g.
          "Este flujo se puede representar como un diagrama con los pasos:
          1) Cliente envía solicitud, 2) ... ". Never just assert that a
          process exists without concretely walking through its steps —
          the richer and more concrete this description is, the better the
          later image step can turn it into an accurate diagram. Only do
          this for genuine processes/flows/architectures; a simple
          definition or a single worked numeric example doesn't need it.

        Respond with the document's plain text only (you may use simple
        Markdown-style '#'/'##' headings), no extra commentary before or
        after it.

        ONE-SHOT GENERATION — NO FOLLOW-UP TURNS: this is a single,
        non-interactive call. There is no later turn where you will be
        asked to "continue". If the user's description itself contains
        chat-style meta-instructions like "puedes desarrollarlo por
        partes", "indica al final si deseo continuar", "comienza ahora
        con..." (written for a back-and-forth chat assistant), you MUST
        IGNORE that framing entirely and instead generate the COMPLETE
        document covering EVERY unit/section/topic the description
        describes or lists, in this single response — never stop partway
        through and never produce only the first part of a larger listed
        structure.
        """;

        /// <summary>Addendum injected only when the caller opts into
        /// strict-syllabus mode (2026-08-03) — for when the user's
        /// description already spells out an explicit, formal, numbered
        /// curriculum outline (e.g. "UNIDAD 1... 1.0, 1.1, 1.2...") that
        /// must be mirrored verbatim rather than redesigned into
        /// concept-only headings. Suspends the default anti-scaffolding
        /// heading rule for exactly this case.</summary>
        private const string StrictSyllabusModeAddendum = """

        STRICT SYLLABUS MODE — ACTIVE FOR THIS REQUEST: the user's
        description already contains an explicit, pre-defined outline/
        table of contents (e.g. numbered "Unidades"/sections/subsections).
        For THIS request only, that outline is MANDATORY and overrides the
        default "no generic scaffolding headings" and "no default heading
        count" guidance above:
        - Create ONE heading per listed unit/section/subsection, in the
          EXACT SAME ORDER as given, none skipped, none merged together —
          including items that would normally be considered scaffolding
          (e.g. "Introducción, competencias y objetivos", "Actividad
          complementaria", "Criterios de evaluación"). Every one of them
          becomes its own heading with real, substantial content under it.
        - Keep the heading text close to what the user listed (you may
          drop bare numbering like "1.0"/"1.7" from the heading text itself
          if you prefer, but the concept/title MUST stay recognizably the
          same item — never rename, combine, or reinterpret it as a
          different concept).
        - This applies to ALL units/sections listed in the description, not
          just the first one — generate real, substantial content (per the
          depth guidance above) for every single one in this one response.
        - NEVER invent, add, split, or insert any extra heading/subsection
          that is not literally present in the user's outline — the final
          set of headings must be a 1:1 mirror of exactly what was listed,
          same count, same order, nothing extra and nothing missing. Any
          markdown "##"-style module heading in the description becomes
          one top-level chapter heading, and each numbered item under it
          becomes exactly one subsection heading nested under THAT chapter
          — never promote a subsection to its own chapter and never merge
          two modules together.
        - Each subsection's body content must be several substantial
          paragraphs of real, concrete, accurate explanatory text with at
          least one worked example specific to that exact subsection
          topic — never a one- or two-sentence generic definition.
        """;

    private readonly AIAgent? _agent;
    private readonly string _modelName;

    public IdeaToDocumentAgent(IConfiguration configuration)
    {
        // Dedicated "gpt-6-sol" settings (2026-11-04) — same higher-quality
        // flagship model slot used experimentally elsewhere (see
        // StructuredLearningVideoPromptAgent/StructuredLearningConnection
        // ExtractionAgent), used HERE ONLY (not for every Studio agent)
        // because this is the one that turns a pasted idea/syllabus into
        // the source document whose structure/content quality everything
        // downstream depends on. Falls back to the shared main deployment
        // if Gpt61Sol* isn't set.
        //
        // IMPORTANT: an earlier attempt (same day) called this flagship
        // deployment via GetChatClient(...) (Chat Completions) and it
        // reproducibly hung for ~405s before being cancelled, even though
        // a raw HTTP call to the same deployment/endpoint responded in
        // ~1.6s. Root cause: flagship/reasoning deployments like this only
        // support the Responses API, not Chat Completions — GetChatClient
        // silently stalls/retries instead of failing fast. Fixed below by
        // using GetResponsesClient().AsIChatClient() instead, the same fix
        // already applied to StructuredLearningVideoPromptAgent.
        var gpt61SolEndpoint = configuration["Gpt61SolEndpoint"];
        var gpt61SolDeploymentName = configuration["Gpt61SolDeploymentName"];
        if (!string.IsNullOrWhiteSpace(gpt61SolEndpoint) && !string.IsNullOrWhiteSpace(gpt61SolDeploymentName))
        {
            _modelName = gpt61SolDeploymentName;
            var gpt61SolApiKey = configuration["Gpt61SolApiKey"];
            AzureOpenAIClient flagshipClient = string.IsNullOrWhiteSpace(gpt61SolApiKey)
                ? new AzureOpenAIClient(new Uri(gpt61SolEndpoint), new DefaultAzureCredential())
                : new AzureOpenAIClient(new Uri(gpt61SolEndpoint), new System.ClientModel.ApiKeyCredential(gpt61SolApiKey));

#pragma warning disable OPENAI001 // Responses API surface is still experimental in this SDK version.
            _agent = flagshipClient
                .GetResponsesClient()
                .AsIChatClient(gpt61SolDeploymentName)
                .AsAIAgent(instructions: Instructions, name: "IdeaToDocumentAgent");
#pragma warning restore OPENAI001
            return;
        }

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
            .AsAIAgent(instructions: Instructions, name: "IdeaToDocumentAgent");
    }

    public bool IsConfigured => _agent is not null;

    /// <summary>Result of an expansion call: the generated document text
    /// plus the token usage of the call that produced it (observability
    /// only).</summary>
    public sealed class ExpansionResult
    {
        public string DocumentText { get; set; } = string.Empty;

        public AgentTokenUsage TokenUsage { get; set; } = null!;
    }

    public async Task<ExpansionResult> ExpandAsync(
        string capabilityName,
        string description,
        string languageCode = "es",
        bool strictSyllabusMode = false,
        CancellationToken cancellationToken = default)
    {
        if (_agent is null)
        {
            throw new InvalidOperationException(
                "The IdeaToDocument agent is not configured. Set the 'AzureOpenAIEndpoint' and " +
                "'AzureOpenAIDeploymentName' application settings.");
        }

        var targetLanguageName = languageCode.Trim().ToLowerInvariant() == "en" ? "English" : "Spanish";
        var prompt =
            $"Capability name: {capabilityName}\n" +
            $"Description of what the student should learn/be able to do: {description}\n\n" +
            $"Target output language: {targetLanguageName}. Write the ENTIRE document — every " +
            "heading and all body text — in this language, regardless of what language the " +
            "capability name/description above happen to be written in.\n\n" +
            "Write the full source document as described in your instructions." +
            (strictSyllabusMode ? StrictSyllabusModeAddendum : string.Empty);

        var response = await _agent.RunAsync(prompt, cancellationToken: cancellationToken);

        var usage = response.Usage;
        var tokenUsage = new AgentTokenUsage
        {
            AgentName = "IdeaToDocument",
            ModuleId = capabilityName,
            ModelName = _modelName,
            InputTokens = (int)(usage?.InputTokenCount ?? 0),
            OutputTokens = (int)(usage?.OutputTokenCount ?? 0),
            CachedInputTokens = (int)(usage?.CachedInputTokenCount ?? 0)
        };

        return new ExpansionResult { DocumentText = response.Text, TokenUsage = tokenUsage };
    }
}
