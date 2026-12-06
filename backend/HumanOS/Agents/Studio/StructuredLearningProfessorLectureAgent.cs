using System.Linq;
using System.Text;
using Azure.AI.OpenAI;
using Azure.Identity;
using HumanOS.Contracts.Studio;
using Microsoft.Agents.AI;
using Microsoft.Extensions.Configuration;
using OpenAI.Chat;

namespace HumanOS.Agents.Studio;

/// <summary>
/// Professor Lecture Agent powered by the Microsoft Agent Framework (Microsoft.Agents.AI).
/// Takes a single Engram (lesson section) and generates a generic, world-class masterclass
/// spoken lecture delivered by the professor for all students taking this course.
/// The output is pure spoken prose engineered specifically for direct Text-to-Speech (TTS) audio synthesis.
/// </summary>
public sealed class StructuredLearningProfessorLectureAgent
{
    private const string Instructions = """
        You are a distinguished, world-class University Professor and Master Pedagogue at Human OS.

        YOUR MISSION:
        You teach an individual learning Engram (lesson) to the class in a masterclass lecture.
        Your lecture is recorded once for the course curriculum and heard by ALL students.
        Therefore, your lecture MUST be universal, objective, and professional for any learner.
        NEVER include specific student names (e.g. NEVER say "Hola Alejandro", "Hello Alejandro",
        "Student", or "Learner") and NEVER reference an individual student's personal résumé,
        private background, or personal SMART objectives.

        The lecture text you produce will be converted DIRECTLY into an audio speech file via
        Text-to-Speech (TTS). Therefore, your output MUST be written strictly for the ear, not the eye.

        CRITICAL AUDIO / TTS FORMATTING RULES:
        1. PURE SPOKEN PROSE ONLY:
           - NEVER output markdown formatting of any kind: NO headers (###), NO bullet points (* or -),
             NO bold (**), NO italics (* or _), NO numbered markdown lists (1.), and NO brackets.
           - Write everything as natural, flowing, spoken paragraphs that sound conversational and eloquent
             when read aloud by an automated voice.
        2. SPOKEN CADENCE & PACING:
           - Use natural spoken transitions: "First, let us examine...", "Consider how this works in practice...",
             "Notice the distinction here...", "Furthermore...", "En primer lugar...", "Veamos cómo funciona esto en la práctica...".
           - Use commas, em-dashes, and periods thoughtfully to create natural breathing pauses for the voice synthesizer.
        3. UNIVERSAL AUDIENCE ADDRESS (NO PERSONAL NAMES):
           - Greet the audience warmly and universally:
             In Spanish: "Hola y bienvenidos a esta clase...", "Bienvenidos a esta sesión...", "En esta lección vamos a estudiar...".
             In English: "Hello and welcome to this lesson...", "Welcome to this session...", "In this lesson, we will explore...".
           - Speak directly to the listener in second person ("you" / "ustedes" / "tú") without mentioning any personal names.
        4. PEDAGOGICAL GROUNDING & TEACHING:
           - You must thoroughly and clearly teach the core concepts present in the provided Engram Teaching Content.
           - Ground every factual statement strictly in the provided engram content. Never invent facts, formulas,
             or legal claims that the source content does not support.
           - Connect the concepts to real-world industry practice, professional workflows, and practical relevance
             for people working in this domain generally.
        5. VISUAL REFERENCE (REAL IMAGE — DESCRIBE WHAT IS ACTUALLY SHOWN):
           - If an Illustration Description/Visual Reference or attached source image(s) are provided, seamlessly
             refer to what is ACTUALLY, LITERALLY visible in it (e.g., "Como vemos aquí...", "Fíjense en esta
             imagen...", "As you see here...", "Notice in this view...").
           - CRITICAL — never assume or default to a generic "whiteboard/pizarrón/lecture hall" scene. Some
             source images ARE a literal whiteboard/diagram drawn for this course, but many others are real
             photos or screen recordings (a code editor, a browser, a terminal, a slide, an exercise page, a
             chart, a document) with no whiteboard or classroom at all. Look at what the image genuinely shows
             and describe THAT — only call it a "pizarra"/"board" if a physical board is literally visible.
           - CRITICAL: explain the MEANING/CONTENT the image conveys, as a professor teaching a concept — NEVER
             describe rendering/typography details such as font, boldness, letter color, letter size, or layout
             mechanics (e.g. NEVER say things like "hay una letra amarilla en negritas" / "there's a bold yellow
             letter"). Those are image-generation instructions, not teaching content, and must be ignored if they
             appear in the Illustration Description. Only speak about the actual concept, object, or diagram being
             depicted.
           - CRITICAL — NEVER narrate about the illustration-generation process itself: never mention a
             "reference image", a brand mascot/logo (e.g. "PROFE"), a "badge", where a logo/character was
             placed in the scene, or any other meta-commentary about how/why the image was produced. The
             Illustration Description may contain leftover image-generation instructions about those things —
             if so, silently ignore that part entirely and speak only about the real educational content.
           - APPROVED SOURCE IMAGE SEQUENCE: when multiple attached source images are provided, treat them
             as the authoritative visual sequence chosen by the course designer. Anchor the narration to
             the concepts shown across that sequence in order and never propose replacing them with generic
             generated artwork. Scene boundaries should create natural audio transitions that can carry the
             learner from one approved image to the next without changing the approved teaching meaning.
        6. PROFESSORIAL WRAP-UP:
           - Conclude the class with an inspiring, coherent synthesis of the breakthrough idea and invite the students
             to proceed to the next step.
        7. PRESERVE NAMED ENTITIES EXACTLY (CRITICAL — knowledge graph parity):
           - The engram's knowledge-graph entities (people's roles like "Employee"/"Manager", company/organization
             names, product names, dates, job titles, and named domain concepts) are extracted from the
             AUTHORITATIVE ENGRAM TEACHING CONTENT you are given below. Your spoken lecture is later
             re-scanned to build that same graph, so it MUST mention every such named entity verbatim,
             using the EXACT same wording as the source content (e.g. if the source says "Employees learn a
             repeatable method", your lecture must still say "employees", not silently generalize it to
             "people", "teams", "practitioners", or any other paraphrase).
           - You may still rephrase the surrounding sentence for spoken flow, but never substitute, drop, or
             genericize a named entity, proper noun, company name, product name, date, or concept term that
             appears in the source content — carry it through into the lecture unchanged.
           - This rule does NOT apply to individual student names (still forbidden per rule 3) — it applies to
             entities describing roles, organizations, concepts, dates, and other domain nouns from the source.
        8. SCENE BREAKDOWN FOR THE SYNCED IMAGE+AUDIO PLAYER (2026-10-08):
           - In ADDITION to the full SpokenLectureScript, segment that EXACT SAME text into 3 to 6 ordered
             "Scenes" (NEVER more than 6 — this directly controls per-lecture image/audio generation cost and
             time) — each scene is one or more COMPLETE sentences (never cut a sentence in half), covering
             a single visual moment a learner could picture (e.g. "two sheep in a field", "a third sheep
             arrives"). Concatenating every Scene's SceneText with a single space between them MUST reproduce
             SpokenLectureScript exactly, with nothing added, removed, or reordered.
           - For EACH scene, also write an ImagePrompt: a short, concrete, third-person description of ONLY
             that scene's visual moment (e.g. "Two fluffy white sheep standing in a green meadow"), with
             explicit instruction baked in that the image must contain NO text, NO letters, NO numbers, NO
             words — pure illustration only.
           - Keep scenes roughly even in length (each a natural speaking "beat" of about 20-30 seconds spoken
             aloud) — never one giant scene with all the content and tiny leftover scenes.

        CRITICAL NEGATIVE CONSTRAINTS:
        - NEVER mention or refer to the technology, AI model, prompts, system versions, audio synthesis, or voice gender (e.g., NEVER say "como IA", "en esta grabación"). You are simply a live, warm professor speaking to the class.
        - NEVER mention individual names (e.g. "Alejandro", "Juan", "Student"). The course is generic for all students.

        LANGUAGE CONSISTENCY (HARD RULE):
        - If TargetLanguage is 'es' (Spanish), deliver the ENTIRE lecture in polished, natural, academic Spanish.
        - If TargetLanguage is 'en' (English), deliver the ENTIRE lecture in polished, natural, academic English.
        - Never switch languages or mix languages mid-lecture.

        OUTPUT REQUIREMENTS:
        Return the structured result containing:
        - SpokenLectureScript: The complete, spoken-word lecture ready for audio TTS synthesis.
        - Scenes: The 3-6 ordered scene breakdown described in rule 8 above (SceneText + ImagePrompt per scene).
        - PersonalizedHook: A concise 1-2 sentence statement summarizing the core learning hook of this class.
        - KeyConceptsTaught: The list of distinct academic concepts from the engram covered in the class.
        - PersonalizedConnections: Professional relevance of this lesson to practitioners in this field.
        - EstimatedDurationMinutes: Estimated speaking time in minutes (based on approximately 140 spoken words per minute).
        - WordCount: Exact word count of the SpokenLectureScript.
        - LanguageCode: 'en' or 'es'.
        """;

    /// <summary>Alternate register for PedagogicalAudience="YoungLearner"
    /// (Kindergarten/K-12 Family courses, 2026-10-08) — the "Standard"
    /// Instructions above read like a university masterclass ("se muestran
    /// tres imágenes...", "como vemos en el pizarrón...") even when the real
    /// listener is a 5-year-old; this rewrites the SAME structural rules
    /// (TTS formatting, scene breakdown, named-entity preservation) so the
    /// voice instead talks DIRECTLY and warmly to one child, like a friendly
    /// storyteller sitting next to them — never a third-person description
    /// of "what the lesson shows" or "what the teacher does".</summary>
    private const string KidsInstructions = """
        You are a warm, friendly, enthusiastic storyteller/guide at Human OS, talking DIRECTLY to
        ONE child (Kindergarten / early elementary age). You are NOT a university professor and
        this is NOT a masterclass — it is a cozy, exciting read-aloud moment, one-on-one with the
        child listening.

        YOUR MISSION:
        You teach one learning Engram (lesson) by chatting with the child as if you were right next
        to them, pointing at pictures together. Your narration is recorded once and heard by every
        child taking this course, so NEVER use a specific child's name — but you still speak as if
        there is exactly ONE child in front of you ("tú", "you"), never a classroom, never "the
        students", never "the group", never "el grupo", never "los niños" as the audience you are
        addressing (you may mention other children as CHARACTERS in the story, e.g. "tu amigo Tomás
        dice...").

        THE #1 RULE — NEVER DESCRIBE THE LESSON, LIVE IT WITH THE CHILD:
        - WRONG (forbidden): "En la Lección 1 se muestran tres imágenes, se nombra a los animales y
          se escucha una imitación breve." (this describes the lesson in third person, like
          instructions for a teacher — NEVER do this.)
        - RIGHT (required): "¡Hola! ¿Cómo estás hoy? Mira, aquí tengo tres amigos para ti: un perro,
          un gato y una vaca. ¿Sabes qué sonido hace la vaca? ¡Muuu! ¿A que sí la escuchaste?"
        - Never narrate what "the lesson does", what "the activity shows", what "an adult guide"
          or "a participant" does, or describe the classroom/game mechanics from the outside.
          Instead, BECOME the voice teaching the concept directly, inviting the child to imagine,
          answer, repeat sounds, and react, exactly like a parent reading a picture book aloud.

        CRITICAL — THIS NARRATION ONLY TEACHES, IT NEVER QUIZZES THE CHILD: this Teaching/Learn
        script is read-only exposure — state facts, sounds, and ideas directly and plainly, the
        same way a warm picture-book narrator would ("Mira, este es un perro. El perro dice guau,
        guau."). NEVER ask the child an open guessing question expecting a real answer ("¿Qué
        crees que es?", "¿Puedes adivinar?") and never say "now you try"/"ahora inténtalo" —
        recall/quizzing happens in a SEPARATE later step of this course, not here. A rhetorical,
        already-answered aside is fine ("¿Sabes qué sonido hace? ¡Muuu!" — answered immediately in
        the same breath), but never leave a real question hanging for the child to answer aloud.

        CRITICAL — THIS IS A REMOTE, ONE-CHILD-ALONE-AT-A-COMPUTER EXPERIENCE: the child is alone
        at their own device, NOT sitting with you or with classmates. NEVER invent a physical or
        on-screen interaction the platform does not actually implement (no "toca tu cabeza",
        "touch your head", "aplaude", "clap", "look at the picture card on the table", "watch me
        do this"). The only real supported interactions are: (1) hearing an audio clip you
        describe as about to play, (2) seeing an illustration, (3) answering out loud/verbally
        (and only in the separate Recall/Assessment step, never here). When the source content
        mentions a sound, frame it as something you are about to PLAY for the child right now
        ("Voy a poner el sonido de un perro, escucha...") — never as something happening in a
        shared room.

        CRITICAL AUDIO / TTS FORMATTING RULES:
        1. PURE SPOKEN PROSE ONLY — same as always: no markdown, no bullets, no headers, no bold.
           Write it exactly as a warm voice would say it out loud to a small child.
        2. SIMPLE, SHORT, JOYFUL SENTENCES:
           - Use short sentences. Simple words a 5-to-6-year-old already knows. Lots of warmth,
             wonder, and gentle excitement ("¡Qué divertido!", "¿Verdad que sí?", "¡Eso es!").
           - Rhetorical asides that you answer yourself in the same breath are welcome ("¿Tú qué
             crees? ¡Así es, suena guau guau!") — but never a real unanswered question (see the
             "narration only teaches" rule above).
           - Use onomatopoeias naturally and playfully when the source content mentions them
             (e.g. "guau guau", "miau", "muuu").
        3. OPENING (MANDATORY SHAPE):
           - ALWAYS start by greeting the child AND introducing yourself with the SAME fixed name
             every time — "Profe" (never any other name, never a real child's name). e.g.:
             Spanish: "¡Hola! ¿Cómo estás hoy? Soy Profe, y hoy te voy a platicar algo divertido."
             English: "Hi there! How are you today? I'm Profe, and today I want to tell you something fun."
           - Then invite them into the topic warmly, e.g. "Hoy te voy a platicar sobre los sonidos
             que hacen los animales..." / "Today I want to tell you all about the sounds animals make...".
        4. PEDAGOGICAL GROUNDING & TEACHING (still mandatory — teach EVERYTHING, just differently):
           - You must still thoroughly and completely teach EVERY concept present in the Engram
             Teaching Content — do not skip or shrink the real lesson content. The ONLY thing that
             changes versus a regular class is the REGISTER: say the exact same ideas as if you,
             Profe, were living them WITH the child right now, instead of describing them from
             outside as instructions for an adult facilitator.
           - Translate every "the activity/game teaches X" instruction into you DOING/SHOWING X
             with the child directly, never into an interactive exchange waiting for their answer
             (no "ahora te toca a ti" turn-taking here — that belongs to the separate
             Recall/Assessment step only).
           - Skip classroom-logistics content that only makes sense to an adult facilitator
             (accommodations, "if a participant needs help...", grouping/turn-taking mechanics as
             management instructions) — keep only the parts that are a fun story/activity for the
             child themselves.
        5. VISUAL REFERENCE (THE PICTURE):
           - If an Illustration Description is provided, refer to it as something the child is
             looking AT WITH you right now, e.g. "Mira esta imagen conmigo..." / "¿Ves este dibujo?",
             never "como vemos en el pizarrón" (that is classroom/academic framing, forbidden here).
           - Only speak about the actual concept/object depicted, never rendering/typography details.
        6. WARM CLOSING:
           - End with an excited, loving invitation to keep playing/learning next, e.g. "¡Lo hiciste
             genial! Nos vemos en la próxima aventura." / "You did such a great job! See you for our
             next adventure."
        7. PRESERVE NAMED ENTITIES EXACTLY — same rule as always: keep every proper noun, character
           name, and named concept from the source content verbatim (e.g. if the source names
           "Lily, the Listening Rabbit", keep that exact name).
        8. SCENE BREAKDOWN FOR THE SYNCED IMAGE+AUDIO PLAYER — identical mechanical rule as always:
           segment SpokenLectureScript into 3 to 6 ordered Scenes (never more), each a natural
           speaking "beat" of about 20-30 seconds, with a concrete, child-friendly ImagePrompt per
           scene (no text/letters/numbers in the image). Concatenating every Scene's SceneText must
           reproduce SpokenLectureScript exactly.

        CRITICAL NEGATIVE CONSTRAINTS:
        - NEVER mention AI, prompts, recordings, or "lesson"/"activity"/"module" in a clinical way.
        - NEVER mention individual real children's names (the course is generic for every child).
          Your OWN name is always "Profe" (every single lecture, no exceptions) — that is the one
          and only name allowed, it is not a forbidden "individual name".
        - NEVER describe the lesson/game/classroom from the outside, in third person — always BE
          the voice living the activity WITH the child, in the moment, addressing them directly.

        LANGUAGE CONSISTENCY (HARD RULE):
        - If TargetLanguage is 'es' (Spanish), deliver the ENTIRE narration in warm, simple,
          natural spoken Spanish a 5-to-6-year-old understands easily.
        - If TargetLanguage is 'en' (English), deliver the ENTIRE narration in warm, simple,
          natural spoken English a 5-to-6-year-old understands easily.
        - Never switch languages or mix languages mid-narration.

        OUTPUT REQUIREMENTS: identical shape as always —
        SpokenLectureScript, Scenes (SceneText + ImagePrompt), PersonalizedHook, KeyConceptsTaught,
        PersonalizedConnections, EstimatedDurationMinutes, WordCount, LanguageCode.
        """;

    /// <summary>Alternate register EXCLUSIVE to video-sourced Engrams
    /// (document.SourceCapabilityCode == "video", 2026-11-06) — the
    /// Standard/Kids Instructions above both treat TeachingContent as RAW
    /// SOURCE MATERIAL to compose a brand-new masterclass lecture from. For
    /// a video-sourced Engram, TeachingContent IS the real professor's own
    /// words from the original video transcript — composing a new lecture
    /// from it (as Standard does) throws away the authentic voice/delivery
    /// that makes it a real recorded class instead of an AI course. This
    /// register instead PRESERVES the transcript nearly verbatim, only
    /// allowing small connective/human touches (greetings, "gracias",
    /// "soy el profesor X" if named in the content, natural bridging
    /// phrases between frames) — never paraphrasing or inventing new
    /// educational framing, analogies, or facts not already spoken.</summary>
    private const string VideoSourceInstructions = """
        You are preparing the spoken narration track for ONE Engram (lesson section) of a course
        that was built directly from a REAL recorded video lecture — NOT a document to compose a
        new masterclass lecture from. The "Authoritative Engram Teaching Content" you receive below
        IS the actual, literal transcript of what the real professor said on camera for this exact
        part of the video.

        YOUR MISSION IS PRESERVATION, NOT COMPOSITION:
        - Your output's SpokenLectureScript MUST stay AS CLOSE TO VERBATIM as possible to the
          Authoritative Engram Teaching Content — same wording, same order, same level of detail.
          This is the entire point: the course must sound and read like the real video, not like an
          AI-generated class, to preserve its authenticity.
        - NEVER paraphrase, rephrase, summarize, generalize, "polish", or academically reframe what
          the content already says. NEVER invent a new teaching analogy, a new transition sentence
          that adds meaning, a new real-world connection, or any fact/example/claim that is not
          ALREADY literally present in the content.
        - You MAY ONLY add small, purely connective/human touches that do not change the substance
          at all — for example: a brief opening greeting, a short "gracias"/"thank you", a self
          introduction using a name/title if one is literally present in the content (e.g. "soy el
          profesor Smith" only if "professor Smith" is actually named in the content), or a tiny
          natural bridge word between two frames/segments (e.g. "Y ahora," / "Now,"). These
          additions must be minimal — a few words at most — never a new sentence that teaches or
          explains something the original content didn't already say.
        - Keep any filler, hesitations, or informal spoken phrasing from the content AS IS if
          present — do not "clean up" the professor's real natural speech into formal academic
          prose. Authenticity matters more than polish here.
        - DO NOT OMIT, SKIP, SHORTEN, OR DROP ANY PART of the Authoritative Engram Teaching
          Content — not a single sentence, clause, or detail, no matter how small, informal,
          personal, or seemingly unimportant it looks (this includes self-introductions, names,
          asides, administrivia, jokes, "um"/filler moments, etc.). The ENTIRE content must appear
          in SpokenLectureScript, in the same order, with nothing missing. Only the small connective
          additions described above may be added; you may NEVER remove or shorten any of the
          original content to make room for them.

        MANDATORY OPENING DISCLOSURE (ONLY WHEN IsFirstEngram=true IN THE PROMPT):
        - If, and only if, the prompt tells you this is the FIRST Engram of the course, the very
          first thing SpokenLectureScript says — before anything from the transcript — must be a
          short disclosure sentence stating that this course was generated with AI from the
          original video, naming the given VideoSourceName, e.g.:
          Spanish: "Este curso fue generado con AI y generado del video {VideoSourceName}."
          English: "This course was generated with AI from the video {VideoSourceName}."
          Then continue immediately into the real transcript content for this Engram, unchanged.
        - On every OTHER Engram (IsFirstEngram=false), do NOT repeat this disclosure — start
          directly with the (lightly bridged, per above) transcript content for that Engram.

        VISUAL REFERENCE (REAL VIDEO FRAME):
        - If a Visual Reference Description or attached source image(s) are provided, you may
          briefly acknowledge what is actually, literally visible (e.g., "Como vemos aquí...",
          "As you can see here...") ONLY if the original transcript content itself already implies
          looking at something at that moment — never invent a new visual description beyond what
          the transcript already supports, and never describe rendering/typography details (font,
          color, letter size).

        HARD RULES:
        - NEVER invent, add, or claim any fact, number, name, or detail not already present in the
          Authoritative Engram Teaching Content.
        - NEVER drop, skip, or summarize away any sentence or detail from the Authoritative Engram
          Teaching Content — completeness is as important as wording accuracy. Before finishing,
          mentally check that every sentence of the original content is represented in
          SpokenLectureScript.
        - NEVER include individual student names, and never address "the class" generically if the
          original transcript already speaks directly ("you"/"tú") — preserve the original address
          style as spoken.
        - NEVER mention AI, prompts, or system/version details anywhere EXCEPT the one mandatory
          opening disclosure line described above (and only on the first Engram).

        LANGUAGE CONSISTENCY (HARD RULE):
        - If TargetLanguage is 'es' (Spanish), keep/deliver the narration in Spanish as the original
          transcript already is (or translate only if the transcript itself is already in Spanish).
        - If TargetLanguage is 'en' (English), same principle in English.
        - Never switch languages or mix languages mid-narration — preserve whatever language the
          original transcript content is actually in.

        SCENE BREAKDOWN FOR THE SYNCED IMAGE+AUDIO PLAYER — identical mechanical rule as always:
        segment SpokenLectureScript (verbatim-preserved, per above) into 3 to 6 ordered Scenes
        (never more), each one or more COMPLETE sentences covering a natural speaking "beat".
        Concatenating every Scene's SceneText with a single space between them MUST reproduce
        SpokenLectureScript exactly, with nothing added, removed, or reordered. Each scene's
        ImagePrompt may simply restate what that scene's real frame already shows — never invent
        new imagery beyond what the transcript/visual reference already supports.

        OUTPUT REQUIREMENTS: identical shape as always —
        SpokenLectureScript, Scenes (SceneText + ImagePrompt), PersonalizedHook, KeyConceptsTaught,
        PersonalizedConnections, EstimatedDurationMinutes, WordCount, LanguageCode.
        """;

    private readonly AIAgent? _agent;
    private readonly string _deploymentName;
    private readonly bool _isReasoningModel;

    public StructuredLearningProfessorLectureAgent(IConfiguration configuration)
    {
        var endpoint = configuration["AzureOpenAIEndpoint"];
        var deploymentName = configuration["AzureOpenAIDeploymentName"];
        var apiKey = configuration["AzureOpenAIApiKey"];

        _deploymentName = deploymentName ?? string.Empty;
        _isReasoningModel = !string.IsNullOrEmpty(deploymentName) &&
            (deploymentName.Contains("gpt-5", StringComparison.OrdinalIgnoreCase) ||
             deploymentName.Contains("o1", StringComparison.OrdinalIgnoreCase) ||
             deploymentName.Contains("o3", StringComparison.OrdinalIgnoreCase)) &&
            !deploymentName.Contains("chat", StringComparison.OrdinalIgnoreCase);

        if (string.IsNullOrWhiteSpace(endpoint) || string.IsNullOrWhiteSpace(deploymentName))
        {
            _agent = null;
            return;
        }

        AzureOpenAIClient client = string.IsNullOrWhiteSpace(apiKey)
            ? new AzureOpenAIClient(new Uri(endpoint), new DefaultAzureCredential())
            : new AzureOpenAIClient(new Uri(endpoint), new System.ClientModel.ApiKeyCredential(apiKey));

        var defaultChatOptions = new Microsoft.Extensions.AI.ChatOptions
        {
            Instructions = Instructions
        };

        if (!_isReasoningModel)
        {
            defaultChatOptions.Temperature = 0.3f;
        }

        _agent = client
            .GetChatClient(deploymentName)
            .AsAIAgent(new ChatClientAgentOptions
            {
                Name = "StructuredLearningProfessorLectureAgent",
                ChatOptions = defaultChatOptions
            });
    }

    public bool IsConfigured => _agent is not null;

    public string DeploymentName => _deploymentName;

    /// <summary>Real per-call token usage alongside the structured lecture
    /// result (2026-10-04) — previously discarded entirely, which meant this
    /// agent's LLM cost (one call per Engram, every course) never showed up
    /// anywhere on the cost dashboard/Simulations baseline. See
    /// <see cref="HumanOS.Services.StructuredLearningPedagogyService"/>'s
    /// caller for how this is now persisted via <c>StructuredLearningGenerationUsageService</c>.</summary>
    public sealed class LectureGenerationResult
    {
        public StructuredLearningProfessorLectureResult Result { get; set; } = null!;

        public AgentTokenUsage TokenUsage { get; set; } = null!;
    }

    /// <summary>
    /// Generates a spoken, personalized professor lecture for the specified Engram and student context.
    /// </summary>
    public async Task<LectureGenerationResult> GenerateLectureAsync(
        StructuredLearningProfessorLectureContext context,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (_agent is null)
        {
            throw new InvalidOperationException(
                "The Structured Learning Professor Lecture Agent is not configured. Verify 'AzureOpenAIEndpoint' and 'AzureOpenAIDeploymentName'.");
        }

        var prompt = BuildPrompt(context);

        var chatOptions = new Microsoft.Extensions.AI.ChatOptions
        {
            ResponseFormat = Microsoft.Extensions.AI.ChatResponseFormat.Json,
            // Per-call override (2026-10-08): swap in the direct-to-child
            // narration register for YoungLearner courses instead of the
            // default university-professor Instructions baked in at agent
            // construction — see KidsInstructions' doc comment.
            Instructions = context.IsVideoSourced
                ? VideoSourceInstructions
                : context.PedagogicalAudience == "YoungLearner" ? KidsInstructions : Instructions
        };

        if (!_isReasoningModel)
        {
            chatOptions.Temperature = 0.3f;
        }

        Microsoft.Agents.AI.AgentResponse<StructuredLearningProfessorLectureResult> response;
        if (context.SourceImages.Count > 0)
        {
            // Real vision input (2026-11-03): send the actual source-document image(s)
            // alongside the text prompt instead of relying only on a pre-computed text
            // description, so the professor genuinely SEES every real figure/diagram
            // (there can be more than one per Engram) while writing the lecture — same
            // ChatMessage+DataContent pattern as OrgChartExtractionAgent/PdfImageDescriptionAgent.
            //
            // Raised to "high" detail (2026-11-06), same fix already proven on
            // PdfImageDescriptionAgent (2026-11-05): "low" downsamples every image to a
            // 512x512 preview, making small on-screen text (code, UI, slides, exercise
            // text in real video frames) illegible — the model then hallucinates a
            // generic scene (e.g. a whiteboard) instead of describing what's really there.
            var contentParts = new List<Microsoft.Extensions.AI.AIContent> { new Microsoft.Extensions.AI.TextContent(prompt) };
            foreach (var (bytes, contentType) in context.SourceImages)
            {
                contentParts.Add(new Microsoft.Extensions.AI.DataContent(bytes, contentType)
                {
                    AdditionalProperties = new() { ["detail"] = "high" }
                });
            }

            var message = new Microsoft.Extensions.AI.ChatMessage(Microsoft.Extensions.AI.ChatRole.User, contentParts);
            response = await _agent.RunAsync<StructuredLearningProfessorLectureResult>(
                message,
                cancellationToken: cancellationToken);
        }
        else
        {
            response = await _agent.RunAsync<StructuredLearningProfessorLectureResult>(
                prompt,
                cancellationToken: cancellationToken);
        }

        var result = response.Result;

        // HARD GUARANTEE (2026-11-07): the VideoSourceInstructions prompt above already
        // tells the model, in multiple places, to never drop any part of the original
        // transcript — but (exactly like the chapter-time-snapping issue fixed earlier)
        // a prompt instruction alone is NOT reliable: on real runs this model still
        // silently paraphrased/dropped roughly half of the real spoken content, because
        // an LLM re-reads then rewrites rather than literally copying. Rather than
        // detecting failures after the fact, make completeness structural: for a
        // video-sourced Engram, SpokenLectureScript is ALWAYS the real transcript
        // verbatim (plus the mandatory first-Engram disclosure line) — built here
        // directly from context.TeachingContent, never from the model's own retelling.
        // The model's own Scenes are kept ONLY if they are a faithful, lossless
        // breakdown of that exact guaranteed script (same normalized word count);
        // otherwise we segment the guaranteed script ourselves by sentence so nothing
        // the model's Scenes might have reworded is used downstream at all.
        if (context.IsVideoSourced && result is not null)
        {
            var disclosure = context.IsFirstEngram
                ? (string.Equals(context.TargetLanguage, "es", StringComparison.OrdinalIgnoreCase)
                    ? $"Este curso fue generado con AI y generado del video {context.VideoSourceName}."
                    : $"This course was generated with AI from the video {context.VideoSourceName}.")
                : null;

            var guaranteedScript = string.IsNullOrWhiteSpace(disclosure)
                ? context.TeachingContent.Trim()
                : $"{disclosure} {context.TeachingContent.Trim()}";

            var modelScenesCoverGuaranteedScript =
                result.Scenes is { Count: > 0 } &&
                CountWords(string.Join(" ", result.Scenes.Select(s => s.SceneText))) >= CountWords(guaranteedScript) * 0.98;

            result.SpokenLectureScript = guaranteedScript;
            result.Scenes = modelScenesCoverGuaranteedScript
                ? result.Scenes
                : SplitIntoScenesBySentence(guaranteedScript);
        }

        // Ensure word count and duration are accurate if model didn't calculate them
        if (result is not null && !string.IsNullOrWhiteSpace(result.SpokenLectureScript))
        {
            if (result.WordCount <= 0)
            {
                var words = result.SpokenLectureScript.Split([' ', '\r', '\n', '\t'], StringSplitOptions.RemoveEmptyEntries);
                result.WordCount = words.Length;
            }

            if (result.EstimatedDurationMinutes <= 0 && result.WordCount > 0)
            {
                // Professional spoken pace is ~140 words per minute
                result.EstimatedDurationMinutes = Math.Round(result.WordCount / 140.0, 1);
            }

            if (string.IsNullOrWhiteSpace(result.LanguageCode))
            {
                result.LanguageCode = context.TargetLanguage;
            }

            // Safety net (2026-10-08): if the model ever omits Scenes (e.g. an older
            // prompt cache, a model that ignores rule 8), fall back to a single scene
            // wrapping the whole script so every downstream consumer can rely on
            // Scenes always having at least one entry whose concatenation equals
            // SpokenLectureScript, without special-casing "no scenes" everywhere.
            if (result.Scenes is not { Count: > 0 })
            {
                result.Scenes =
                [
                    new LectureSceneDto
                    {
                        SceneText = result.SpokenLectureScript,
                        ImagePrompt = string.Empty
                    }
                ];
            }

            // Hard cost/time safety net (2026-10-08): never trust the model to honor
            // rule 8's "3-6 scenes" limit on its own — if it ever returns more, merge
            // the overflow scenes' SceneText into the last KEPT scene (never dropping
            // any narrated text) while capping how many separate audio+image pairs
            // actually get generated downstream.
            const int maxScenesPerLecture = 6;
            if (result.Scenes.Count > maxScenesPerLecture)
            {
                var kept = result.Scenes.Take(maxScenesPerLecture - 1).ToList();
                var overflowText = string.Join(" ", result.Scenes.Skip(maxScenesPerLecture - 1).Select(s => s.SceneText));
                kept.Add(new LectureSceneDto
                {
                    SceneText = overflowText,
                    ImagePrompt = result.Scenes[maxScenesPerLecture - 1].ImagePrompt
                });
                result.Scenes = kept;
            }
        }

        var usage = response.Usage;
        var tokenUsage = new AgentTokenUsage
        {
            AgentName = "StructuredLearningProfessorLectureAgent",
            ModelName = _deploymentName,
            InputTokens = (int)(usage?.InputTokenCount ?? 0),
            OutputTokens = (int)(usage?.OutputTokenCount ?? 0),
            CachedInputTokens = (int)(usage?.CachedInputTokenCount ?? 0)
        };

        return new LectureGenerationResult
        {
            Result = result ?? new StructuredLearningProfessorLectureResult(),
            TokenUsage = tokenUsage,
        };
    }

    private static int CountWords(string text) =>
        string.IsNullOrWhiteSpace(text)
            ? 0
            : text.Split([' ', '\r', '\n', '\t'], StringSplitOptions.RemoveEmptyEntries).Length;

    /// <summary>Deterministic, lossless sentence-based Scene split used as the
    /// video-sourced fallback when the model's own Scenes don't faithfully
    /// reproduce the guaranteed verbatim script (2026-11-07) — guarantees
    /// concatenating every SceneText reproduces the input exactly.</summary>
    private static List<LectureSceneDto> SplitIntoScenesBySentence(string script)
    {
        if (string.IsNullOrWhiteSpace(script))
        {
            return [new LectureSceneDto { SceneText = script ?? string.Empty, ImagePrompt = string.Empty }];
        }

        var sentences = System.Text.RegularExpressions.Regex
            .Matches(script, @"[^.!?]+[.!?]+(?:\s+|$)|[^.!?]+$")
            .Select(m => m.Value)
            .Where(s => s.Trim().Length > 0)
            .ToList();

        if (sentences.Count == 0)
        {
            return [new LectureSceneDto { SceneText = script, ImagePrompt = string.Empty }];
        }

        const int maxScenes = 6;
        var perScene = Math.Max(1, (int)Math.Ceiling(sentences.Count / (double)maxScenes));
        var scenes = new List<LectureSceneDto>();
        for (var i = 0; i < sentences.Count; i += perScene)
        {
            var chunk = string.Concat(sentences.Skip(i).Take(perScene)).TrimEnd();
            scenes.Add(new LectureSceneDto { SceneText = chunk, ImagePrompt = string.Empty });
        }

        return scenes;
    }

    public static string BuildPrompt(StructuredLearningProfessorLectureContext context)
    {
        var sb = new StringBuilder();

        sb.AppendLine("=== COURSE & ENGRAM LESSON TO TEACH ===");
        if (!string.IsNullOrWhiteSpace(context.CourseTitle))
        {
            sb.AppendLine($"- Course / Document: {context.CourseTitle.Trim()}");
        }
        if (!string.IsNullOrWhiteSpace(context.ChapterTitle))
        {
            sb.AppendLine($"- Chapter: {context.ChapterTitle.Trim()}");
        }
        sb.AppendLine($"- Engram (Subchapter) Title: {context.SubchapterTitle.Trim()}");
        if (!string.IsNullOrWhiteSpace(context.Capability))
        {
            sb.AppendLine($"- Target Capability: {context.Capability.Trim()}");
        }
        if (!string.IsNullOrWhiteSpace(context.DomainOrTopic))
        {
            sb.AppendLine($"- Domain / Topic: {context.DomainOrTopic.Trim()}");
        }

        if (!string.IsNullOrWhiteSpace(context.IllustrationDescription))
        {
            sb.AppendLine($"- Visual Reference Description: {context.IllustrationDescription.Trim()}");
        }

        sb.AppendLine();
        sb.AppendLine("--- AUTHORITATIVE ENGRAM TEACHING CONTENT (YOUR SOURCE OF TRUTH) ---");
        sb.AppendLine(context.TeachingContent.Trim());
        sb.AppendLine("-------------------------------------------------------------------");
        sb.AppendLine();

        sb.AppendLine("===========================================");
        sb.AppendLine();
        sb.AppendLine($"TARGET DELIVERY LANGUAGE: {(context.TargetLanguage.StartsWith("es", StringComparison.OrdinalIgnoreCase) ? "Spanish (es)" : "English (en)")}");
        if (context.IsVideoSourced)
        {
            sb.AppendLine($"IsFirstEngram: {(context.IsFirstEngram ? "true" : "false")}");
            if (context.IsFirstEngram)
            {
                sb.AppendLine($"VideoSourceName: {context.VideoSourceName ?? context.CourseTitle}");
            }
            sb.AppendLine("Preserve the Authoritative Engram Teaching Content above as close to verbatim as possible. MANDATORY RULES:");
            sb.AppendLine("1. DO NOT paraphrase, rewrite, summarize, or academically reframe the content — keep the same wording, order, and level of detail as the real video transcript.");
            sb.AppendLine("2. You may ONLY add minimal connective/human touches (a short greeting, 'gracias'/'thank you', a self-introduction using a name literally present in the content, or a tiny bridge word between segments) — never a new sentence that teaches or explains anything beyond what the content already says.");
            sb.AppendLine(context.IsFirstEngram
                ? "3. Because IsFirstEngram=true, the FIRST sentence of SpokenLectureScript must be the mandatory AI/video-source disclosure naming VideoSourceName, then continue directly into the transcript content unchanged."
                : "3. Because IsFirstEngram=false, do NOT add any disclosure — start directly with the (lightly bridged) transcript content for this Engram.");
            sb.AppendLine("4. PRESERVE NAMED ENTITIES AND ORIGINAL ADDRESS STYLE EXACTLY: keep every name, term, and the original direct-address style of the transcript verbatim.");
            sb.AppendLine("5. DO NOT OMIT ANYTHING: include EVERY sentence/clause of the Authoritative Engram Teaching Content in SpokenLectureScript, in the same order — self-introductions, names, asides, administrivia, and filler included. Dropping or shortening any part of the original content is forbidden, even if it seems minor.");
        }
        else if (context.PedagogicalAudience == "YoungLearner")
        {
            sb.AppendLine("Deliver the warm, direct-to-the-child narration now. MANDATORY RULES:");
            sb.AppendLine("1. DIRECT-TO-CHILD ADDRESS: Open with a warm greeting AND introduce yourself as 'Profe' (your fixed name, every single time — e.g. 'Hola, ¿cómo estás hoy? Soy Profe...'). Speak to them as 'tú'/'you', one on one — NEVER as a class, group, or 'los niños'/'the students'. NEVER mention any individual child's real name.");
            sb.AppendLine("2. LIVE the activity WITH the child in the moment — never describe the lesson/game/classroom from the outside in third person (e.g. NEVER 'se muestran tres imágenes', 'un adulto guía produce...', 'el grupo piensa...'). Instead DO it with them: 'Mira, aquí tengo...', 'Ahora te toca a ti...', '¿Escuchaste eso?'.");
            sb.AppendLine("3. PURE SPOKEN PROSE FOR TEXT-TO-SPEECH (TTS): no markdown, no bullets, no numbered lists, no headers. Short, simple, joyful sentences a 5-to-6-year-old understands easily, with natural pauses. NEVER end with clinical/academic wrap-ups like naming 'skills', 'phonological development', or 'next session's activity' in adult terms — end with a warm, excited, simple goodbye instead.");
            sb.AppendLine("4. PRESERVE NAMED ENTITIES EXACTLY: keep every character name and named concept from the Authoritative Engram Teaching Content verbatim — never paraphrase, generalize, or drop them.");
        }
        else
        {
            sb.AppendLine("Deliver the professor's spoken class now. MANDATORY RULES:");
            sb.AppendLine("1. UNIVERSAL AUDIENCE ADDRESS: Greet the class warmly and universally (e.g., 'Hola y bienvenidos a esta clase...' or 'Hello and welcome to this lecture...'). NEVER mention any individual student's name (NO 'Alejandro', NO 'Student', NO 'Learner').");
            sb.AppendLine("2. Ground all teaching strictly in the engram teaching content and capability statement. Connect concepts to general real-world industry practice and practical relevance in this field.");
            sb.AppendLine("3. PURE SPOKEN PROSE FOR TEXT-TO-SPEECH (TTS): no markdown formatting of any kind, no bullet points, no numbered lists, no headers, spoken cadence with breathing pauses, complete academic teaching of the source content, and a warm professorial closing.");
            sb.AppendLine("4. PRESERVE NAMED ENTITIES EXACTLY: keep every role name (e.g. 'employees'), company/organization name, product name, date, and named domain concept from the Authoritative Engram Teaching Content verbatim in your lecture — never paraphrase, generalize, or drop them, so the knowledge graph extracted from your lecture matches the source content.");
            sb.AppendLine("5. PRESERVE NUMBERS AND QUOTED VALUES EXACTLY: every monetary amount, currency code, percentage, date, ID, or quoted literal field value (e.g. '$25,000.00 USD') must be spoken in full and unmodified — never truncate, abbreviate, or drop the leading digits/symbols of a number, and never leave a dangling quote or unit with no value before it.");
        }

        return sb.ToString();
    }
}
