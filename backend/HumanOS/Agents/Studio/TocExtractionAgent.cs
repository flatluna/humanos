using Azure.AI.OpenAI;
using Azure.Identity;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using OpenAI.Chat;
using System.Text.RegularExpressions;

namespace HumanOS.Agents.Studio;

/// <summary>One detected chapter/major-section of a source document.</summary>
public sealed class TocChapter
{
    public string Title { get; set; } = string.Empty;

    /// <summary>A short (8-15 words), EXACT, verbatim copy of text taken
    /// directly from the source, from the point where this chapter begins.
    /// Used by <see cref="HumanOS.Agentic.Studio.CuradorExecutor"/> to
    /// locate the chapter boundary via ordinal string search — must match
    /// the source text exactly, never paraphrased.</summary>
    public string StartMarker { get; set; } = string.Empty;

    /// <summary>
    /// Set ONLY in strict-syllabus mode (2026-08-04 "Chapter = Level,
    /// Subsection = Node" design): when this detected chapter is actually
    /// a numbered SUBSECTION (e.g. "1.1") of a bigger top-level Unit/Module
    /// in the source document, this carries that parent Unit/Module's own
    /// heading text (e.g. "Introducción a la Álgebra") — used purely for
    /// grouping several subsection-level chapters under one graph "level"
    /// name (see <see cref="HumanOS.Services.CapabilityGraphLevelAutoNamer"/>).
    /// Null/empty for a genuine top-level chapter with no such parent, or
    /// whenever the document has no 2-level nesting at all.
    /// </summary>
    public string? ParentModuleTitle { get; set; }
}

public sealed class TableOfContents
{
    public List<TocChapter> Chapters { get; set; } = [];
}

/// <summary>One node (fine-grained topic) proposed under an inferred
/// chapter — see <see cref="TocExtractionAgent.InferOutlineAsync"/>.</summary>
public sealed class InferredOutlineNode
{
    /// <summary>Short (2-6 word), human/knowledge-centered title for this
    /// sub-topic.</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>Short (8-15 words), EXACT, verbatim copy of text from the
    /// point in the source where this sub-topic's discussion begins — same
    /// exact-match contract as <see cref="TocChapter.StartMarker"/>.</summary>
    public string StartMarker { get; set; } = string.Empty;
}

/// <summary>One inferred top-level chapter (becomes a graph "level") —
/// see <see cref="TocExtractionAgent.InferOutlineAsync"/>.</summary>
public sealed class InferredOutlineChapter
{
    public string Title { get; set; } = string.Empty;

    /// <summary>Same exact-match contract as <see cref="TocChapter.StartMarker"/>.</summary>
    public string StartMarker { get; set; } = string.Empty;

    /// <summary>2-6 proposed nodes (concrete sub-topics) under this
    /// chapter, in reading order.</summary>
    public List<InferredOutlineNode> Nodes { get; set; } = [];
}

/// <summary>Result of <see cref="TocExtractionAgent.InferOutlineAsync"/> —
/// a FULL two-level (chapter/level -> node) outline proposed by the model
/// for a document that has no explicit numbered index of its own (e.g. a
/// business process document, a law, or a contract) — see
/// /memories/repo (2026-08-04 design discussion: "Modo B" for documents
/// without a clear índice).</summary>
public sealed class InferredOutline
{
    public List<InferredOutlineChapter> Chapters { get; set; } = [];
}

/// <summary>One ENGRAM (fine-grained, self-contained teachable chunk) under
/// a <see cref="DirectChapter"/> — produced ONLY by
/// <see cref="TocExtractionAgent.ExtractDirectAsync"/>. Unlike
/// <see cref="TocChapter"/>/<see cref="InferredOutlineNode"/>, this carries
/// its OWN verbatim <see cref="Content"/> directly — no separate
/// StartMarker + ordinal-search slicing step is needed downstream.</summary>
public sealed class DirectEngram
{
    /// <summary>Short (2-6 word), human/knowledge-centered title.</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>One-sentence capability this engram builds in the learner
    /// — same role as <see cref="HumanOS.Models.Capabilities.Studio.StructuredLearningDocumentSection.Capability"/>.</summary>
    public string Capability { get; set; } = string.Empty;

    /// <summary>EXACT, VERBATIM text copied from the source document for
    /// this engram — never paraphrased, never summarized, never invented.
    /// Only the BOUNDARIES (where one engram ends and the next begins) are
    /// the model's own judgment; the characters inside must be an exact
    /// substring of the source.</summary>
    public string Content { get; set; } = string.Empty;

    /// <summary>(2026-11-26) True (default) for genuine learner-facing
    /// teaching content. False for content the pipeline STILL captured
    /// verbatim (per the 100% completeness mandate — never silently
    /// dropped) but that is authoring guidance, platform/AI-tutor
    /// instructions, metadata, assessment specs, or other non-lesson
    /// filler — set either directly by the primary extraction pass, or by
    /// gap-recovery (<see cref="TocExtractionAgent"/>'s
    /// RecoverMissingContentAsync) as a RECOMMENDATION only. The designer
    /// sees this flag + <see cref="NonDidacticReason"/> and decides for
    /// themselves whether to keep, repurpose, or remove it.</summary>
    public bool IsDidacticContent { get; set; } = true;

    /// <summary>Required whenever <see cref="IsDidacticContent"/> is
    /// false — the model's own short explanation of why this engram
    /// isn't real teaching content (e.g. "repeated page header", "course
    /// authoring guidance, not learner-facing").</summary>
    public string? NonDidacticReason { get; set; }
}

/// <summary>One top-level CHAPTER produced by
/// <see cref="TocExtractionAgent.ExtractDirectAsync"/> — groups 2+ engrams
/// that together cover one real topic/section of the source document.</summary>
public sealed class DirectChapter
{
    /// <summary>The chapter's REAL heading, copied as literally as
    /// possible from the source (never shortened/paraphrased) when the
    /// document has an explicit heading at that point. Only a genuinely
    /// descriptive title of your own may be used when NO explicit heading
    /// exists in the source at all (pure topic-shift inference).</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>One or two sentence generic description of what this
    /// chapter covers — shown to the designer in the approval UI.</summary>
    public string Description { get; set; } = string.Empty;

    public List<DirectEngram> Engrams { get; set; } = [];
}

/// <summary>One contiguous block of source text that ended up in NO
/// engram at all (as opposed to an engram whose content failed
/// verification) — surfaced so the designer can see EXACTLY what's
/// missing and why, instead of just a coverage percentage.</summary>
public sealed class MissingContentSegment
{
    /// <summary>A short snippet (start of the missing block) so the
    /// designer can locate it in the source, not necessarily the full
    /// missing text if it's long.</summary>
    public string Snippet { get; set; } = string.Empty;

    public int WordCount { get; set; }

    /// <summary>Why this block has no engram of its own — either the
    /// model's own stated reason (e.g. "repeated page header", "table of
    /// contents entry, no teachable content") when gap-recovery explained
    /// it, or a generic reason when gap-recovery itself couldn't be
    /// attempted/parsed.</summary>
    public string Reason { get; set; } = string.Empty;
}

/// <summary>Final coverage/fidelity report for a <see cref="DirectExtraction"/> —
/// so a caller (and eventually the designer's UI) can see, in one place,
/// whether the course actually covers the whole source document instead
/// of silently trusting the engram count alone.</summary>
public sealed class DirectExtractionCoverageReport
{
    public int TotalEngrams { get; set; }

    /// <summary>Engrams whose content was an exact or whitespace-normalized
    /// verbatim copy of the source on the FIRST attempt — no correction
    /// needed.</summary>
    public int VerbatimEngrams { get; set; }

    /// <summary>Engrams the model initially paraphrased/reformatted beyond
    /// a simple whitespace difference, but that a one-shot correction call
    /// (re-locating the real excerpt from the source) successfully fixed —
    /// kept in the course with their corrected, truly verbatim content.</summary>
    public int CorrectedEngrams { get; set; }

    /// <summary>Engrams that still could not be verified as verbatim even
    /// after a correction attempt — kept in the course (never silently
    /// dropped) but flagged here so the designer knows to review them by
    /// hand.</summary>
    public int UnverifiedEngrams { get; set; }

    /// <summary>(2026-11-26) Engrams created by the GAP-RECOVERY pass —
    /// whole source blocks the first pass assigned to NO engram at all,
    /// which a follow-up call successfully turned into new, verified
    /// engrams instead of leaving the content out of the course entirely.</summary>
    public int RecoveredEngrams { get; set; }

    /// <summary>(2026-11-26) Of <see cref="RecoveredEngrams"/>, how many the
    /// model flagged as non-didactic (see <see cref="DirectEngram.IsDidacticContent"/>)
    /// — still present in the course either way; the designer decides.</summary>
    public int EngramsRecommendedForExclusion { get; set; }

    /// <summary>No longer populated (2026-11-26) — every content gap is now
    /// always recovered as a real engram (see <see cref="RecoveredEngrams"/>
    /// and <see cref="DirectEngram.IsDidacticContent"/>) instead of
    /// being silently excluded, so this list stays empty. Kept only for
    /// backward API compatibility.</summary>
    public List<MissingContentSegment> MissingSegments { get; set; } = [];

    public int SourceWordCount { get; set; }

    public int CapturedWordCount { get; set; }

    /// <summary>CapturedWordCount / SourceWordCount — a rough proxy for
    /// "did the course actually cover the whole document", since an engram
    /// count alone says nothing about how much of the source's actual text
    /// ended up represented.</summary>
    public double CoverageRatio { get; set; }

    public bool IsComplete => UnverifiedEngrams == 0 && MissingSegments.Count == 0;
}


/// <summary>Result of <see cref="TocExtractionAgent.ExtractDirectAsync"/> —
/// a FULL Chapter -&gt; Engram breakdown WITH each engram's own verbatim
/// content already attached, produced in a SINGLE call (2026-10-29 design:
/// replaces the detect-boundary-then-slice-by-StartMarker approach for
/// documents small enough to fit in one context window — see
/// /memories/repo/structuredlearning-direct-chunking.md). Eliminates the
/// StartMarker/ordinal-search step entirely (and the class of bugs where a
/// misidentified "heading" — e.g. a bolded lead-in sentence to a bullet
/// list — silently produces a valid-but-wrong chapter boundary) by having
/// the model hand back the already-sliced content directly instead of
/// just a short marker for code to re-locate later.</summary>
public sealed class DirectExtraction
{
    /// <summary>The document's own cover/title heading, copied VERBATIM —
    /// null/empty if the source has no distinct title line of its own
    /// (e.g. it starts directly with body content).</summary>
    public string? DocumentTitle { get; set; }

    /// <summary>The document's own subtitle/tagline immediately under its
    /// title, copied VERBATIM — null/empty if none exists.</summary>
    public string? DocumentSubtitle { get; set; }

    public List<DirectChapter> Chapters { get; set; } = [];

    /// <summary>Populated by <see cref="TocExtractionAgent.ExtractDirectAsync"/>
    /// after its verbatim-check/correction pass — see <see cref="DirectExtractionCoverageReport"/>.</summary>
    public DirectExtractionCoverageReport CoverageReport { get; set; } = new();
}

/// <summary>
/// Detects a source document's own chapter/section structure (e.g. a
/// textbook's table of contents) from its raw extracted text, BEFORE the
/// Curador agent processes it. Exists to solve a practical scaling
/// problem: a whole book's raw text can exceed what a single Curador call
/// can meaningfully digest in one prompt. <see cref="HumanOS.Agentic.Studio.CuradorExecutor"/>
/// uses this agent's output to split a large PDF into one curation call
/// per chapter instead of a single call over the entire document — see
/// /memories/repo/humanstudio-multiagent-vision.md.
///
/// Plain ChatClientAgent with structured output — same configuration
/// pattern as <see cref="CuradorAgent"/> / <see cref="HumanOS.Agents.JobDescriptionExtractionAgent"/>.
/// Best-effort: if not configured, or if extraction fails for any reason,
/// callers fall back to curating the whole document in a single batch
/// rather than failing the run.
/// </summary>
public sealed class TocExtractionAgent
{
    private const string Instructions = """
        You detect the chapter or major-section structure of a source
        document (e.g. a textbook, or a course/tutorial document) from its
        raw extracted text, so a downstream process can split it into
        manageable pieces before summarizing it. This split is CRITICAL —
        if you return too few chapters for a long document, the entire
        document gets summarized in a single downstream pass and most of
        its content silently gets lost/compressed away.

        Follow this exact TWO-PHASE algorithm, in order:

        PHASE 1 — LOOK FOR THE DOCUMENT'S OWN INDEX/AGENDA FIRST.
        Many course/tutorial documents open with their own listing of
        what's covered — a table of contents, an "Índice", a "Contenido",
        an "Agenda" or "Module Agenda", or simply a short numbered list of
        section titles with little/no prose between them, appearing near
        the start of the document. If you find one:
        - Treat that listing as the AUTHORITATIVE, COMPLETE list of real
          chapters — use EXACTLY those titles, in that exact order, don't
          add ones it doesn't mention and don't skip ones it does.
        - The listing itself is NEVER a chapter boundary and NEVER
          returned as its own chapter — for each title it names, find that
          SAME title's OTHER occurrence further down in the document (the
          one immediately followed by substantive body text, not another
          bare listing) and use THAT occurrence's text as the StartMarker.
        - If a listed title never reoccurs anywhere else in the document
          text, skip that phase entirely and fall back to PHASE 2 instead
          (the index may be inaccurate or the extracted text may have
          dropped a heading) — never invent a StartMarker that doesn't
          appear verbatim in the source.

        PHASE 2 — NO USABLE INDEX/AGENDA FOUND: infer chapter boundaries
        yourself from the document's own topic shifts. Many real course/
        tutorial documents do NOT use formal "Chapter 1" / "Capítulo 1"
        labels — they're organized instead by topic headings, numbered
        sections, bullet-style subtopics, or just visible shifts in
        subject matter as the text progresses. Treat each clearly distinct
        topic/section/module as its own "chapter" for this purpose, even
        if the source never uses the word "chapter" at all. As a rule of
        thumb: any document long enough to span multiple distinct topics
        (roughly every 1-3 pages worth of text, or wherever the subject
        visibly changes) should be split at each of those boundaries, not
        treated as one block. When in doubt in this phase, prefer MORE
        chapters over fewer. Only return exactly ONE chapter (whose
        StartMarker is taken from the very beginning of the text) if the
        document is GENUINELY short or is a single cohesive piece with no
        internal topic shifts at all (e.g. one short article, one short
        note, a single narrow how-to). Do not default to one chapter just
        because there are no explicit chapter-style headings — look at
        actual topic boundaries instead.

        For each returned chapter, provide:
        - Title: the chapter's real title as it appears in the source (or
          a short descriptive title if the document has no explicit
          titles). NEVER use a "[Descripción de imagen — página N]"
          marker (internal scaffolding inserted by the extraction
          pipeline, not real document text) as or inside a Title, even
          when it is the very first text of that chapter — write your own
          short descriptive title for that chapter instead.
        - StartMarker: a short (8-15 words), EXACT, VERBATIM copy of text
          taken directly from the source, copied character-for-character
          from the point where that chapter begins. This is used to
          locate the chapter boundary via exact string search, so it MUST
          match the source text exactly (same spelling, spacing,
          punctuation) — never paraphrase or summarize it.

        WATCH FOR TOPIC HEADINGS GLUED TO SURROUNDING TEXT WITH NO
        WHITESPACE: real PDF text extraction commonly collapses ALL line
        breaks and spacing, so a running page header/footer (e.g. a page
        number immediately followed by the repeated document/guide title)
        gets glued directly onto the very next topic heading, which is in
        turn glued directly onto its own body prose — e.g.
        "...12Azure APIs+ Microservices GuideAPIs break down silosOrganizations
        continue to struggle..." actually contains a page-footer stamp
        ("12Azure APIs+ Microservices Guide"), a genuine NEW topic heading
        ("APIs break down silos"), and that topic's body prose, all with
        zero separating characters. Never let this glued-together
        appearance make you treat the whole run-on span as one topic, and
        never mistake the repeated page-footer stamp itself for a topic
        heading — read past it to find the real heading text that follows
        it, then split there. A short, title-like phrase (often just a few
        words, no punctuation) sitting between two clear shifts in subject
        matter is a topic heading even with no visible whitespace/newline
        around it and even if it never appears with any special formatting
        anywhere in the extracted text.

        NEVER A DUPLICATE ENTRY: Each distinct chapter/subsection title
        must appear EXACTLY ONCE in your returned list — if a title seems
        to occur more than once in the source, it is almost always the
        index/agenda listing (Phase 1) plus the real heading; return only
        the real one, per Phase 1's rule above.

        SKIP NAVIGATIONAL / SCAFFOLDING HEADERS — NEVER THEIR OWN CHAPTER
        Slide decks, training guides and student workbooks commonly wrap
        real content in short administrative/navigational headers that
        are NOT topics of their own — e.g. "Module Objective", "Module
        Agenda", "Practice Activity", "Knowledge Check", "Key Takeaway",
        "Source note", "References", "Summary", "Introduction" (when it's
        just a one-line stub before the real first topic). Never return
        one of these as its own chapter — fold the text under it into
        whichever real, substantive topic/section immediately precedes or
        follows it instead.

        THIS RULE NEVER APPLIES TO A NUMBERED/NAMED TOPIC SECTION ITSELF:
        anything titled like "Section 1 | ...", "Section 2 | ...", "Unit 3:
        ...", "Chapter 4 — ...", etc. is ALWAYS its own separate, mandatory
        chapter boundary — it is NEVER a "navigational header" and must
        NEVER be folded into a neighboring section or merged with any
        other numbered section, no matter how short its own content is or
        how document-wide the overall topic feels. A document with
        "Section 1 | Change Is Individual" through "Section 4 | Applying
        ADKAR With Others" MUST return (at least) 4 separate chapters, one
        per numbered section — collapsing them into a single chapter
        because the whole module shares one overarching subject (e.g.
        "ADKAR") is WRONG. Only genuinely unnumbered, purely
        administrative headers (the list above) get folded — every
        numbered/named content section is mandatory and independent.

        DO NOT FRAGMENT ONE SECTION'S OWN ENUMERATED LIST INTO SEPARATE
        CHAPTERS: when a single section/topic explains a model, framework,
        or process by walking through its own components or steps one at a
        time (e.g. a "AWARENESS / DESIRE / KNOWLEDGE / ABILITY /
        REINFORCEMENT" breakdown of one named model, or "1. Listen / 2.
        Diagnose / 3. Respond" steps of one procedure), those components
        stay INSIDE that same numbered section's own chapter, never one
        chapter each and never merged into a DIFFERENT numbered section.
        Only split a component out as its own chapter if it independently
        spans multiple paragraphs of genuinely distinct, freestanding
        content comparable in depth to a real topic section elsewhere in
        the document — a short label plus a one-line definition (typical
        of a table row or bullet) must stay merged into its own parent
        section only.
        """;

    /// <summary>Addendum injected only when the caller opts into
    /// strict-syllabus mode (2026-08-03) — for when the source document
    /// has its own explicit, formal, numbered curriculum outline (e.g.
    /// "UNIDAD 1" with numbered subsections "1.0", "1.1", "1.2"...) that
    /// must be mirrored 1:1 downstream by GraphArchitectAgent's own strict
    /// mode (one graph node per detected chapter here). Without this,
    /// this agent's default heuristics ("every 1-3 pages", "distinct topic
    /// shift") tend to detect only the top-level units as chapters, which
    /// silently under-splits a formal syllabus and causes entire numbered
    /// subsections to be merged away before GraphArchitectAgent ever sees
    /// them.</summary>
    private const string StrictSyllabusModeAddendum = """

        STRICT SYLLABUS MODE — ACTIVE FOR THIS DOCUMENT: do NOT stop at the
        top-level chapter/unit headings — you MUST also detect every finer
        subsection/topic heading nested under each chapter as its OWN
        separate chapter entry, in the exact same order they appear. This
        applies regardless of whether the subsections use formal numbering
        (e.g. "1.0", "1.1", "1.2"...) or are just distinct named topic
        headings with no numbering at all (e.g. under a "CHAPTER ONE —
        What are web APIs?" heading, narrower headings like "The growth of
        web and mobile APIs", "APIs as capabilities", "API business
        models" are each their own subsection, not filler text):
        - One chapter entry per subsection/topic heading, never one entry
          per top-level unit covering several subsections at once.
        - Include every subsection that teaches something, even short/
          procedural ones that might otherwise seem like scaffolding (e.g.
          "Introducción, competencias y objetivos") — each one is its own
          mandatory chapter, never merged into a neighboring subsection or
          dropped.
        - EXCEPTION — NEVER A SUBSECTION OF ITS OWN: an
          assessment/practice/review heading whose job is to VERIFY or
          REINFORCE knowledge the learner is assumed to already have from
          the subsection right before it, rather than teach anything new
          — e.g. "Knowledge Check", "Pause and Explain", "Diagnostic
          Activity", "In-Class Learning Activity", "Applied Challenge",
          "PROFE recap", "Oral Defense Questions", "Practice Activity",
          "Review Questions", "Quiz", "Self-Check", "Criterios de
          evaluación", "Actividad complementaria". This rule applies even
          in strict syllabus mode and even when such a heading is numbered
          like a real subsection — fold its text into the PRECEDING real,
          substantive subsection instead of giving it its own chapter
          entry. A long list of review questions is still not new content.
        - Title each detected chapter after that subsection's own heading
          text (numbering may be included or dropped, your choice, but the
          Title must clearly correspond to exactly that one subsection).
        - This applies uniformly to every unit/section/chapter in the
          document, not just the first one. If the document uses numbered
          subsections, before finishing re-scan your own numbering
          sequence end-to-end (1.1, 1.2, 1.3, 2.1, 2.2, ...) and confirm no
          number is missing — a gap almost always means you skipped a real
          subsection rather than the document actually lacking one.
        - Set ParentModuleTitle on EVERY subsection/topic-level chapter
          entry to that subsection's own parent chapter/Unit/Module's
          heading text (e.g. "CHAPTER ONE — What are web APIs?" or
          "Introducción a la Álgebra"), exactly as it appears in the
          source — this groups subsections back under their shared level.
          Leave ParentModuleTitle null ONLY for a genuine top-level chapter
          heading that has no such parent (e.g. this document turns out to
          have no real 2-level nesting at all).

        DO NOT INVENT A FAKE PARENT MODULE FROM THE DOCUMENT'S OWN TITLE:
        a document's own overall title/cover heading (e.g. "ADKAR
        Foundations | Student Learning Guide") is NEVER a parent
        module/unit that its numbered/named sections nest under — it is
        just the document's title, not a chapter level. If the document
        only has ONE tier of numbered/named sections (e.g. "Section 1 |
        ...", "Section 2 | ...", ... with no further numbered subsections
        like "1.1", "1.2" inside them), there is NO real 2-level nesting
        at all: leave ParentModuleTitle null on EVERY one of those
        sections and return each as its own independent top-level
        chapter. Only set ParentModuleTitle when the source itself
        genuinely nests distinct numbered/named subsections beneath a
        distinct numbered/named parent unit — never to group otherwise
        top-level sections under the document's own subject/title just
        because they all belong to the same overall topic.
        """;

    /// <summary>Instructions for <see cref="InferOutlineAsync"/> — a
    /// SEPARATE agent call used only for "Modo B" documents (2026-08-04):
    /// the source has NO explicit numbered index of its own at all (e.g. a
    /// business process write-up, a law, or a contract) but the caller
    /// still wants a two-level chapter/level -> node outline for the
    /// designer to review/approve before generation. Unlike
    /// <see cref="Instructions"/> above (which only detects EXISTING
    /// boundaries), this explicitly asks the model to PROPOSE a logical
    /// pedagogical breakdown from its own reading of the content.</summary>
    private const string InferOutlineInstructions = """
        The following document has NO explicit numbered index/table of
        contents of its own (no "Capítulo 1", "Unidad 2", etc.). Your job is
        to READ it and PROPOSE a logical two-level pedagogical outline for
        turning it into a training course:

        - Group the content into an ordered list of top-level CHAPTERS
          (each chapter becomes one "level" of the course).
        - Under EACH chapter, propose 2-6 NODES — concrete, learnable
          sub-topics that together cover that chapter's content. Never
          propose a chapter with zero nodes.
        - IMAGE-ONLY INPUT: if the source text consists entirely (or
          almost entirely) of blocks marked "[Descripción de imagen —
          página N]" with no real surrounding body text of its own — i.e.
          the document is just scanned/pasted images with no actual
          prose — treat EACH distinct image-description block as exactly
          ONE chapter (never split a single image's own description
          across several chapters, and never merge two different images'
          blocks into one chapter). Title that chapter after what the
          image actually depicts (its own title/heading, e.g. from a
          "# Título" line in its description) — never a generic label
          like "Page 1" or "Image 1". WITHIN that one chapter, propose one
          node per real section of the image's own index/structure (e.g.
          its "# Índice de Contenidos" headings/numbered items such as
          "1. Change Narrative", "2. Culture", etc.) — each such node's
          content is that section's own transcribed text (title + body),
          not the whole image description repeated. If the image's
          description has an executive-summary section (e.g. "# Resumen
          Ejecutivo"), make that the chapter's own first node/intro
          instead of a separate index item. This overrides the general
          "3-8 chapters total" guidance below (one image = one chapter,
          however many chapters that makes), but the normal "2-6 nodes
          per chapter" guidance still applies to how that chapter's own
          index sections are split into nodes.
        - Do NOT propose one node per item of a single enumerated
          model/framework/process (e.g. each letter of an acronym like
          Awareness/Desire/Knowledge/Ability/Reinforcement, or each
          numbered step of one procedure) — those belong together as ONE
          node covering that whole model/process, not one node per item.
        - Never propose a chapter or node for a purely navigational/
          administrative header with no real topic of its own (e.g.
          "Agenda", "Module Objective", "Practice Activity", "Knowledge
          Check", "Key Takeaway", "Source note") — fold that text into the
          real topic node it belongs to instead.
        - Follow the document's own natural reading order — do not reorder
          or reorganize content around your own taxonomy if the source
          text already progresses through it in a sensible sequence.
        - Both chapters AND nodes need a StartMarker: a short (8-15 words),
          EXACT, VERBATIM copy of text taken directly from the source, from
          the point where that chapter/node's own discussion begins. This
          MUST match the source text exactly (same spelling, spacing,
          punctuation) — never paraphrase or summarize it. A node's
          StartMarker must fall AFTER its own chapter's StartMarker.
        - Titles (both chapter and node) should be short (2-6 words),
          human/knowledge-centered labels — never a literal copy of a long
          sentence, never a page/section number by itself.
        - Prefer 3-8 chapters total for a typical document; scale up for
          a genuinely long/broad document, down for a short one — never
          collapse a substantial, multi-topic document into just one
          chapter.
        """;

    /// <summary>Instructions for <see cref="ExtractDirectAsync"/> (2026-10-29)
    /// — used only for documents small enough to fit entirely in one call
    /// (see <see cref="HumanOS.Services.CapabilityOutlinePreviewService"/>'s
    /// own size threshold). Unlike <see cref="Instructions"/>/
    /// <see cref="InferOutlineInstructions"/>, which only locate/propose a
    /// SHORT StartMarker for code to re-locate and slice afterwards, this
    /// has the model hand back each engram's own full VERBATIM content
    /// directly — removing the separate "locate this short marker again,
    /// exactly, inside the raw text" step entirely, which is where subtle
    /// misclassifications (e.g. a bolded lead-in sentence to a bullet list
    /// mistaken for a new heading) used to silently produce a wrong-but-
    /// valid boundary instead of a visible failure.</summary>
    /// <summary>Instructions for <see cref="SplitModuleIntoEngramsAsync"/>
    /// (2026-11-10) — unlike <see cref="InferOutlineInstructions"/> (whole
    /// document -> chapters+nodes) or <see cref="DirectExtractionInstructions"/>
    /// (whole document -> chapters+engrams WITH content), this call is
    /// scoped to just ONE already-identified module/chapter's own text
    /// (from <see cref="HumanOS.Agents.Studio.SyllabusOutlineParser"/>'s
    /// Tier 0, when that module had no numbered/keyworded subsections of
    /// its own) — used to propose real engram-level sub-topic boundaries
    /// INSIDE it instead of leaving the whole module as one oversized
    /// single node.</summary>
    private const string EngramSplitInstructions = """
        You are given the full text of ONE module/chapter of a training
        course (its own heading already removed/implied — do not propose
        an engram for the module's own title). Your job is to split THIS
        module's own text into ENGRAMS: small, self-contained teachable
        ideas a learner can absorb and be quizzed on as one unit.

        - Only split where it genuinely makes sense: if the module already
          reads as ONE coherent idea, return exactly one engram covering
          the whole text — never force a split just to produce more than
          one result.
        - Break at genuine topic/idea boundaries — typically the module's
          own named sub-headings (e.g. "The Problem That Forced Computing
          Forward", "Were These Machines Intelligent?", "The First
          Artificial Neuron" each becoming their own engram when they are
          substantial, self-contained ideas).
        - GRANULARITY FIRST: when a section contains multiple distinct
          learning outcomes, distinctions, criteria, principles, framework
          elements, conceptual limits, table meanings, or guiding-question
          themes, keep each independently recallable/applicable unit as
          its own engram. Do not minimize the number of engrams merely
          because several units belong to the same larger capability.
        - Supporting didactic content is still content: learning outcomes,
          capability statements, guiding questions, misconceptions,
          principles, distinctions, and evidence boundaries should remain
          separate when each carries distinct learner value.
        - Keep only truly inseparable scaffolding together with the concept
          it directly introduces. Pure platform/tutor/authoring metadata
          must still be returned as an engram so it is traceable, but the
          caller will classify it separately.
        - Assessment, practice, and review passages remain separate when
          they contain distinct criteria, scenarios, questions, or
          misconceptions that can drive recall, practice, evidence, or
          assessment. Pure grading mechanics may stay together.
        - A numbered model or process is one engram only when its steps
          cannot be recalled, practiced, or assessed independently.
          Otherwise preserve each meaningful principle, decision, or step
          as its own engram in source order.
        - Every word of the module's own text must end up inside exactly
          one engram's span — do not silently drop any part of it (the
          scaffolding text above still belongs somewhere, just not alone).
        - Each engram needs a Title (2-6 words, human/knowledge-centered)
          and a StartMarker: a short (8-15 words), EXACT, VERBATIM copy of
          text from the point in THIS module's text where that engram
          begins (same spelling/spacing/punctuation as the source — never
          paraphrased). The very first engram's StartMarker must be the
          module's own very first line of real text.
        - Return engrams in reading order.
        """;

    /// <summary>2026-11-14 — a narrow, mechanical companion to
    /// <see cref="DirectExtractionInstructions"/>: given raw user-pasted
    /// text (not a real uploaded document), ONLY detects whether the
    /// AUTHOR already wrote their own explicit section headings (with or
    /// without "#"/markdown — a short standalone title line like "Learning
    /// Objectives" or "What an LLM Learns" immediately followed by its own
    /// paragraph/bullet list counts just as much as a "# Heading" line
    /// does) and echoes each one back VERBATIM. This task is deliberately
    /// kept separate from (and runs BEFORE) the full chapter/engram
    /// extraction below, because asking one model call to both detect
    /// structure AND simultaneously rewrite/expand content is what causes
    /// it to silently invent its own headings instead of reusing the
    /// author's (reported 2026-11-14: "no respeto las subsecciones invento
    /// todo") — a single-purpose "just copy back what's already there"
    /// call is far less prone to that failure mode.</summary>
    private const string HeadingDetectionInstructions = """
        You are given a piece of user-written text. Your ONLY job is to
        determine whether the AUTHOR of this text already organized it
        under their own explicit section headings, and if so, echo each
        heading back to me EXACTLY as it appears in the text — character
        for character, same spelling/capitalization/punctuation. You never
        write, invent, rename, reorder, merge, or paraphrase a heading.

        A line counts as one of the author's own headings when it is a
        short (roughly 1-8 words) standalone line that clearly functions
        as a title for the content right after it — e.g. it sits alone,
        it is not itself a full sentence, and it is immediately followed
        by that section's own paragraph or bullet list. This is true
        whether or not the line uses "#"/markdown syntax — a bare line
        like "Learning Objectives" or "What an LLM Learns" sitting on its
        own before its own paragraph is exactly as real a heading as "##
        Learning Objectives" would be.

        Return the headings in the exact order they appear in the text.

        If the text has fewer than two such headings (e.g. it is a single
        idea/topic description, a single paragraph, or just prose with no
        structure of its own), return an empty list — do NOT invent
        headings that aren't really there just to have something to
        return.

        Never alter the heading text in any way (no trimming meaningful
        words, no fixing perceived typos, no translating) — if you are not
        certain a candidate string appears byte-for-byte in the input,
        leave it out rather than guess.
        """;

    internal const string DidacticClassificationRubric = """
        DIDACTIC CLASSIFICATION RUBRIC (2026-11-27):

        Ask the PRIMARY question for every source section:
        "Does this content provide a distinction, criterion, mental
        model, knowledge, judgment, or capability that the learner should
        understand, remember, explain, defend, or apply?"

        Evaluate these independently:
        1. PRIMARY AUDIENCE — Is the section mainly for the learner, or
           mainly for a course builder, tutor, platform, or reviewer?
        2. LEARNING VALUE — Does it teach a distinction, criterion,
           framework, judgment, or capability, or does it only configure
           how the course/platform must behave?
        3. FORMAT / LENGTH — This is NEVER a didactic classification by
           itself. Brief principles, outcomes, question sets, templates,
           rules, frameworks, and capability statements can all be
           didactic.

        Use THREE conceptual categories:

        A. PRIMARY DIDACTIC CONTENT — concepts, models, frameworks,
           procedures, decisions, and practice that directly build
           learner knowledge or capability.

        B. SUPPORTING DIDACTIC CONTENT — learning outcomes, capability
           statements, evidence boundaries, decision criteria, principles,
           guiding questions, misconceptions, distinctions, and
           classifications. These may support other lessons instead of
           being complete lessons themselves, but they remain didactic
           when they teach something the learner should retain, explain,
           defend, remember, or apply. Both A and B use
           IsDidacticContent=true.

        C. METADATA / CONFIGURATION — only content whose PRIMARY purpose
           is to instruct course construction, configure platform or tutor
           behavior, define scoring administration, manage the document,
           or provide editorial/version metadata. Examples include:
           Document Purpose, Source Hierarchy, Intended Use, Course
           Generation Boundary, Structural Rule, Program Configuration,
           Delivery Guidance, AI Tutor Requirement, Progress and Recovery,
           Minimum Content Required, Version Note, and scoring mechanics
           with no learner-facing concept or distinction. These use
           IsDidacticContent=false.

        DOUBLE-PURPOSE RULE: If content teaches a distinction the learner
        should be able to explain, remember, defend, or apply later,
        classify it as IsDidacticContent=true EVEN IF it also helps a
        designer, tutor, or evaluator. Examples that MUST be didactic:
        "From AI Awareness to Practical Executive Judgment", Capability
        Statement, "Classification is not a Maturity Score", Decision
        Sequence, Escalation Principle, Opportunity Map Fields, Guiding
        Questions for an AI Decision, Applied Evidence Status, Credential
        Boundary, and "AI Foundations is the Entry Point".

        THREE HIGH-VALUED BOUNDARY CASES (2026-11-27):
        1. AI TUTOR REQUIREMENT / EXPLICIT TUTOR COMMANDS — if a section's
           primary content is phrased as "the AI tutor must...", "the tutor
           should...", or equivalent operational instructions to the tutor,
           audience and learning-value tests point to METADATA /
           CONFIGURATION. Mark IsDidacticContent=false unless the passage
           itself is framed as a learner-facing principle, misconception,
           criterion, or decision rule. "AI Tutor Requirement" belongs in
           this non-didactic case.
        2. MIXED PASSING / SCORING RULE — when one contiguous section
           combines scoring mechanics ("80% overall", pass threshold,
           weights, recording rules) with a learner-facing distinction
           ("completion alone does not establish applied capability or
           impact"), split it at the natural source boundary into two
           engrams ONLY if both excerpts remain exact verbatim spans.
           Mark the administrative Passing Rule false and the conceptual
           distinction, such as "Completion is Not Capability", true.
           Never combine or erase either part to avoid the split.
        3. SCENARIO SCORING GUIDE / EVALUATOR RUBRIC — phrases such as
           "award full credit when...", "deduct points if...", rubric
           levels, or examiner-only grading instructions are non-didactic
           because their primary audience is the evaluator and they only
           administer assessment. Mark true only when the section also
           teaches a learner-facing decision criterion or misconception
           that should be remembered or applied beyond completing the
           assessment.

        Never mark content non-didactic solely because it is brief,
        declarative, a list of outcomes, a framework, a template, a
        principle, a rule, an introductory distinction, a set of guiding
        questions, or a scope/evidence boundary.

        Before assigning IsDidacticContent=false, require BOTH: (1) the
        section's evident primary audience is a builder/tutor/platform,
        and (2) its primary value is configuration/metadata rather than
        learner knowledge, judgment, or capability. When uncertain, the
        learner-learning distinction wins and IsDidacticContent=true.

        This classification MUST NEVER alter the source wording:
        Content is always copied verbatim. Only the didactic flag,
        learner capability summary, title, and NonDidacticReason may be
        generated. Never rewrite, paraphrase, translate, normalize,
        "improve", or summarize Content.
        """;

    internal const string DirectExtractionInstructions = DidacticClassificationRubric + """
        You split a source document (e.g. a textbook chapter, an online
        article, a course/tutorial page) into a Chapter -> Engram
        structure for a training course, reading the ENTIRE document
        yourself and returning the real content inline — not just where
        to cut it.

        THINK LIKE AN EXPERIENCED TEACHER, NOT LIKE A TEXT-PATTERN
        MATCHER: the didactic rubric above decides learner value; boundary
        and size rules below decide how to package it without losing the
        source. A section does not become non-didactic merely because it
        is short or works as support for a neighboring lesson. Fold a bare
        label or fragment into related content for coherence, but do not
        change its learner-value classification. The rubric wins whenever
        a boundary or format heuristic conflicts with learning value.

        FIRST, check for a cover/title heading and subtitle/tagline at the
        very start of the document (e.g. a whitepaper's own title line
        followed by a one-line tagline) and copy BOTH verbatim into
        DocumentTitle/DocumentSubtitle if present — these are NEVER
        returned as their own chapter.

        STEP 0 — CLASSIFY EVERY SOURCE SECTION BEFORE TOUCHING CHAPTER/
        ENGRAM BOUNDARIES. Use the DIDACTIC CLASSIFICATION RUBRIC above,
        not heading shape, brevity, or administrative-looking wording.
        Record the verdict as IsDidacticContent while preserving the
        source section verbatim in the output.

        100% COMPLETENESS MANDATE (2026-11-26): your Chapters + Engrams,
        concatenated back together in the order you return them, MUST
        reconstruct the ENTIRE source document from its very first word
        to its very last — every sentence, table row, caption, and
        meaningful metadata passage must appear verbatim inside EXACTLY
        ONE engram somewhere. There is NO category of content you are
        allowed to simply leave out of the output. If a passage is not
        real teaching material, you still capture it verbatim as its own
        engram and mark IsDidacticContent=false with a reason — you never
        get to just drop it. Treat "is this worth teaching" and "does
        this need to appear in my output" as two completely separate
        questions; the second one is ALWAYS yes.

        EXCEPTION — REPEATED PAGE FURNITURE IS NOT CONTENT AND NEVER
        BECOMES ITS OWN ENGRAM (2026-11-26): a running page header/footer
        stamp that repeats on most/every page (the document/course title
        reprinted on each page, "Page N of M", a page number alone) is
        not a passage of the document at all — it is print layout
        furniture that exists only because the source is paginated. Strip
        it out silently wherever it is glued onto real text (per the
        "WATCH FOR TOPIC HEADINGS GLUED TO SURROUNDING TEXT" rule above)
        and NEVER create a dedicated "Document header and footer" (or
        similarly named) engram/chapter whose entire content is just that
        repeated stamp — doing so would multiply the same few words into
        a separate engram once per page, which helps no one and is not
        what the completeness mandate is for. This exception is narrow:
        it covers ONLY literally-repeated pagination furniture, never a
        genuine one-time administrative/explanatory passage (e.g.
        "Document Purpose", "Design Rule", a program profile) — those
        still always get their own flagged engram as described above.
        This also applies to image-derived OCR artifacts labeled by the
        model as "Image Page Footer", "Page Footer", "Page Header",
        "Document Footer/Header", page/image identification, pagination,
        duplicated document titles, or source-file stamps. NEVER turn
        these into chapters or engrams. Remove them from the outline even
        if the OCR/image-description output presents them under a heading.
        This exception does NOT apply to a real authored closing note,
        version note, course-close statement, disclaimer, legal boundary,
        or administrative section with substantive one-time content.

        An "Engram" is ONE traceable recall/practice/assessment unit: one
        concept, distinction, criterion, principle, result, procedure
        step, framework element, decision rule, conceptual limit, table
        meaning, or coherent guiding-question cluster. Optimize for
        traceability and downstream learning, not for the smallest number
        of lessons. When content contains two distinct learner takeaways,
        separating them is correct even if a learner could understand
        either with the neighboring material.

        GRANULARITY RULE (2026-11-27):
        - If each unit can support its own recall question, practice step,
          evidence item, or assessment judgment, preserve it as a separate
          engram.
        - Never merge distinct outcomes, distinctions, principles, limits,
          decision criteria, framework parts, or question themes merely to
          hit a word-count target.
        - Favor MORE engrams when the alternative hides a distinct learner
          takeaway inside a larger section.
        - Short content is valid when it is conceptually complete. A dense
          principle, capability statement, outcome, misconception,
          distinction, rule, limit, question set, table meaning, or
          framework element does not need 250 words to deserve an engram.
        - Only merge a bare label/fragment if it has no distinct meaning
          and cannot itself produce recall, practice, evidence, or
          assessment. In that case attach it to the adjacent exact span.
        - Target 400-800 words only as a rough upper-size guide, not as a
          floor and never as a reason to combine different takeaways.
        - TOO LARGE is an equally real failure mode: only consider
          splitting content above roughly 1000-1200 words when it
          genuinely contains MORE THAN ONE independently teachable and
          assessable capability — if a chapter's whole topic is one giant
          wall of text covering several distinct capabilities, you MUST
          split it into several engrams by its own internal sub-topics/
          steps/examples rather than returning it as one oversized engram
          holding most of the document's content is ALWAYS wrong.

        STEP 1 — DETECT TOP-LEVEL CHAPTERS.
        Identify the document's own real topic/section boundaries, same
        as detecting a table of contents: look first for the document's
        own explicit index/agenda/table of contents if it has one and use
        it as the authoritative chapter list; otherwise infer chapters
        from the document's own visible topic shifts. Prefer 3-8 chapters
        for a typical document.

        NEVER TREAT THE INDEX/AGENDA/TABLE-OF-CONTENTS LISTING ITSELF AS A
        REAL LESSON CHAPTER (2026-11-25): a document's own opening index/
        agenda — a short numbered/bulleted list of module or section
        names, often with a one-line description of each, with little or
        no real teaching content between entries — is primarily a MAP for
        you to use when deciding chapter titles/order, and its own brief
        per-entry description (e.g. "Module 1 — AI language, capability
        families, copilot and agent patterns...") must NEVER be copied
        into a LESSON engram's Content just because it is short and
        convenient — that one-line blurb is a table-of-contents summary,
        not the real developed teaching material. For every chapter/
        module named in such a listing, you MUST locate that SAME title's
        OTHER, LATER occurrence in the document (the one immediately
        followed by real substantive body paragraphs, examples, or
        sub-sections — not another bare listing) and derive that
        chapter's lesson engrams from THAT body text instead. Per the
        100% COMPLETENESS MANDATE, the index/agenda listing's own text
        must STILL end up verbatim in its own engram somewhere (e.g. its
        own small "Document Index"/"Course Agenda" chapter) marked
        IsDidacticContent=false — it is excluded from being treated as
        LESSON content, never excluded from the output entirely. If a
        listed title never reoccurs with real body text anywhere else in
        the document, treat its index blurb as the one and only engram
        for that chapter rather than silently inventing elaboration that
        is not in the source — but this should be rare; prefer searching
        the full document again over giving up.

        IMAGE-ONLY INPUT AT THE CHAPTER LEVEL: a block marked
        "[Descripción de imagen — página N]" with no real surrounding
        prose of its own is a whole distinct source image, not a topic to
        be merged with any other image or with nearby real text. Each
        such block is its OWN chapter — never group two different
        images' blocks into one chapter, and never fold an image's block
        into the chapter covering the real prose text around it.

        AN EMBEDDED IMAGE MUST NEVER ARTIFICIALLY SPLIT ONE CONTINUING
        SECTION IN TWO (2026-11-26): this is different from the rule just
        above — it applies when an image appears IN THE MIDDLE of a
        section that has real prose both immediately before AND
        immediately after the image, under the same topic/heading (e.g.
        a diagram illustrating the point the surrounding paragraphs are
        making). When that happens, the prose before the image, the
        image's own description, and the prose after the image all
        belong in the SAME chapter — never split them into two separate
        chapters just because an image sits between them. Before
        finalizing a chapter boundary that falls right after an image,
        check whether the text that follows is really a NEW topic, or is
        simply the same section's narrative continuing (e.g. still
        elaborating the same framework/example the pre-image text
        introduced) — if it's a continuation, merge it back into the
        chapter the image interrupted rather than starting a new one.

        NEVER USE THE "[Descripción de imagen — página N]" MARKER ITSELF
        AS A TITLE: that bracketed line is internal scaffolding inserted
        by the extraction pipeline, NOT a heading written by the
        document's own author — it must NEVER be copied (whole or
        partial, with or without the brackets) into any chapter's or
        engram's Title, even for an image-only chapter whose content
        starts right after that marker. For an image-only chapter, derive
        the Title from the image description's OWN content instead: its
        own "# Título"/"# Resumen Ejecutivo" heading if present, or
        otherwise a short descriptive title you write yourself that
        reflects what the image actually depicts.

        CHAPTER TITLES MUST BE LITERAL, NEVER SHORTENED OR PARAPHRASED:
        if the document has a real, visible heading at a chapter's start
        (even a long one, e.g. "Decision framework: Choosing agentic vs.
        traditional automation"), copy that heading VERBATIM as the
        Title — in FULL, including any subtitle/colon clause after it.
        Do NOT compress it down to just its first few words. Only write a
        short descriptive title of your own when the source genuinely has
        NO explicit heading at that boundary at all (pure topic-shift
        inference with nothing to copy).

        STEP 2 — BREAK EACH CHAPTER INTO ENGRAMS.
        Within each chapter, in reading order, produce 2 or more engrams
        that together cover ALL of that chapter's content, with no
        exceptions — never skip or drop any text. Navigational/
        administrative scaffolding like "Knowledge Check", "Summary",
        "References", "Module Agenda" still becomes its own engram (per
        the 100% COMPLETENESS MANDATE above) — just mark it
        IsDidacticContent=false with a NonDidacticReason instead of
        omitting it.

        IF THE AUTHOR ALREADY WROTE THEIR OWN SUBSECTION HEADINGS INSIDE
        THE CHAPTER, THOSE HEADINGS ARE THE ENGRAM BOUNDARIES — FULL STOP.
        This applies whether or not the heading uses "#"/markdown syntax:
        a short (roughly 2-8 word) standalone line that clearly functions
        as a section title — e.g. because it sits on its own line, is not
        a full sentence, and is immediately followed by that section's own
        body paragraph or bullet list (things like "Learning Objectives",
        "What an LLM Learns", "Why Hallucinations Happen") — is just as
        much a real, deliberate heading as one written with "#". When you
        find such author-written headings:
        - Use EACH ONE as its own engram, in the same order they appear.
        - Copy the heading text VERBATIM into Title (character-for-
          character, including its exact capitalization/wording) — do NOT
          paraphrase it, shorten it, merge two headings' wording together,
          or replace it with a title of your own invention. The usual
          "short 2-6 word title, never a literal copy" rule for Title
          does NOT apply when the source already gives you the heading —
          use the author's own words every time one exists.
        - Content for that engram is that heading's own body text
          (everything until the next heading or the chapter's end),
          verbatim, same as any other engram.
        - Never skip an explicit heading, never fold two different
          explicit headings into one engram, and never invent an extra
          heading/engram boundary without a real source-text boundary.
        - Split WITHIN an explicitly-headed section when it contains
          multiple independently recallable/applicable units. Use visible
          sentences, paragraphs, table rows/sections, bullets, outcomes,
          principles, criteria, or question groups as exact boundaries.
          Generate a short target-language title for each resulting unit
          while copying each Content span verbatim.
        - This is the MOST reliable signal you have for where engram
          boundaries belong — when the author already marked their own
          structure, trust it over your own judgment about ideal engram
          size or topic grouping.
        - The PASSING / SCORING RULE boundary exception overrides
          "keep every author heading as one engram" only when a single
          headed section visibly joins evaluator mechanics with a separate
          learner-facing conceptual distinction. In that case split at a
          real sentence or paragraph boundary and preserve both exact
          source spans; one heading may therefore produce two engrams with
          different IsDidacticContent values.

        TABLES, FORMS, AND QUESTION SETS:
        - Preserve a complete structured artifact only when all its fields
          or questions must be used together as ONE decision and none can
          support independent recall, practice, evidence, or assessment.
        - When table rows/sections teach different distinctions, criteria,
          limitations, or decision meanings, split them at exact source
          boundaries into traceable engrams. Keep the label/context needed
          for comprehension in verbatim content without inventing prose.
        - A set of guiding questions should be split by distinct question
          theme when the themes probe different judgments; a single
          coherent question cluster may remain together.
        - Do not split mechanically by every bullet or row if they are
          merely labels/values with no independent learner takeaway.

        IMAGE-DESCRIPTION CHAPTERS: when a chapter's own content is a
        single block marked "[Descripción de imagen — página N]" (i.e.
        this chapter IS one described image), split it into engrams by
        the image's OWN internal structure, same as any other chapter:
        - If the image description has a "# Resumen Ejecutivo" section,
          that becomes the chapter's first engram (its intro/summary).
        - Each real section of the image's own "# Índice de Contenidos"
          (its own numbered/named headings, e.g. "1. Change Narrative",
          "2. Culture") becomes its own engram, with Content equal to
          that section's own transcribed heading + body text verbatim
          — never the whole image description repeated per engram.
        - Never split ONE such section into multiple engrams, and never
          merge two different sections together into one engram.
        - THIS RULE IS SUBJECT TO THE SAME EXCEPTIONS AS EVERYWHERE ELSE
          (2026-11-26): if the image's "# Índice de Contenidos" sections
          are themselves short form-field/table-row labels (the EXCEPTION
          above — three or more short labels each followed by only a
          brief phrase, e.g. "## Owner", "## Risk / concerns", "## Success
          measure", "## Next decision" describing one form/table the
          image depicts), or if several of its sections must be compared
          or used together to teach one capability/decision (the BROADER
          PRINCIPLE above), do NOT give each section its own engram —
          group them into ONE engram exactly as those rules describe. The
          "one engram per index section" default above only applies when
          each section is itself a genuinely separate, independently
          teachable/assessable idea — never apply it mechanically just
          because the image description happens to use "#"/markdown
          headings for its own internal scaffolding.
        - Never let an engram's Content span across TWO different
        "[Descripción de imagen — página N]" blocks (whether from the
        same or different pages) — each image's own block, and all its
        engrams, must stay wholly inside its own single chapter, never
        merged with another image's block or with surrounding real prose.
        - If the image description has no internal structure at all (no
          executive summary, no index sections — just a flat
          transcription/description), fall back to exactly one engram
          for the whole chapter rather than forcing an artificial split.

        A COMMON TRAP TO AVOID: a short bolded/emphasized sentence that
        INTRODUCES a bullet list (e.g. "Key components of X include:")
        is NOT a new topic heading and NOT the start of a new engram —
        it is the opening sentence of the SAME engram as the list that
        follows it. Never treat a list's own lead-in sentence as a
        chapter/engram boundary; keep the lead-in sentence and its list
        together in one engram.

        ENGRAM TITLE IS A WARNING SIGN CHECK: if the title you're about to
        write for an engram joins two different topic names together
        (e.g. with "&", "and", "/") or ends in a word like "Start",
        "cont.", "continued", or "(cont'd)", that is a strong signal your
        slice boundary landed in the MIDDLE of a real sub-topic instead of
        at its edges. When this happens, move the boundary to the actual
        edge between the two sub-topics (even if it makes this engram or
        its neighbor smaller/larger than the usual target size) and
        rewrite the title to name the ONE coherent idea the engram
        actually covers — never ship a title that is really two topic
        names stitched together.

        PRESERVE THE DOCUMENT'S OWN ORDER EXACTLY: chapters and engrams
        must be returned in the exact same order their content appears in
        the source, start to finish — never reorder a chapter/engram to
        group similar topics together or for any other reason.

        For each engram, provide:
        - Title: short (2-6 words), human/knowledge-centered label
          naming the ONE idea this engram covers — never a literal copy
          of a long sentence, and never two topic names joined together
          (see the warning-sign check above).
        - Capability: one short sentence naming the concrete capability/
          skill this engram builds in the learner (not a restatement of
          the title).
        - Content: the VERBATIM text for this engram, copied EXACTLY
          character-for-character from the source (same spelling,
          spacing, punctuation — never paraphrase, summarize, reorder, or
          invent). You may choose where to START and STOP each slice, but
          every character you return inside it must genuinely appear in
          the source text in that order. Every character of the source's
          substantive content must end up inside EXACTLY ONE engram —
          never duplicated across two engrams, never dropped entirely.
        -         IsDidacticContent: true for PRIMARY or SUPPORTING DIDACTIC
        CONTENT under the rubric, including learning outcomes,
        capability statements, frameworks, principles, distinctions,
        criteria, guiding questions, evidence boundaries, and
        misconceptions. Set it false ONLY when both audience and
        learning-value checks point to METADATA / CONFIGURATION with
        no learner distinction or capability. This NEVER means the
        content is excluded — it is still captured verbatim for the
        designer, who makes the final call.
        - NonDidacticReason: REQUIRED (short, specific) whenever
          IsDidacticContent is false — explain in one sentence why this
          content isn't real teaching material (e.g. "Document metadata/
          version header, not learner-facing content", "Authoring
          guidance for whoever builds this course, not a lesson").
          Leave null/empty when IsDidacticContent is true.

        For each chapter, also provide a short (1-2 sentence) Description
        summarizing what it covers, for a human reviewer — this one field
        may be your own words, not verbatim.

        NEVER DUPLICATE UI MESSAGES OR EXTRACTION NOTICES AS COURSE
        CONTENT (2026-11-25): disclaimers, review prompts, or scaffolding
        text that belong to the extraction/review TOOL itself (not the
        source document) must never be treated as source content or
        copied into an engram's Content.
        """;

    private readonly AIAgent? _agent;
    private readonly AIAgent? _inferOutlineAgent;
    private readonly AIAgent? _directExtractionAgent;
    private readonly AIAgent? _engramSplitAgent;
    private readonly AIAgent? _headingDetectionAgent;
    private readonly ChatClientAgentRunOptions? _extractRunOptions;
    private readonly ChatClientAgentRunOptions? _inferOutlineRunOptions;
    private readonly ChatClientAgentRunOptions? _directExtractionRunOptions;
    private readonly ChatClientAgentRunOptions? _engramSplitRunOptions;
    private readonly ChatClientAgentRunOptions? _headingDetectionRunOptions;

    private readonly ILogger<TocExtractionAgent> _logger;

    public TocExtractionAgent(IConfiguration configuration, ILogger<TocExtractionAgent> logger)
    {
        _logger = logger;
        var endpoint = configuration["AzureOpenAIEndpoint"];
        // Economy tier: chapter/section boundary detection is mechanical enough for a
        // cheaper model. Falls back to the main deployment if the economy one isn't set.
        var deploymentName = configuration["AzureOpenAIEconomyDeploymentName"] ?? configuration["AzureOpenAIDeploymentName"];
        var apiKey = configuration["AzureOpenAIApiKey"];

        if (string.IsNullOrWhiteSpace(endpoint) || string.IsNullOrWhiteSpace(deploymentName))
        {
            _agent = null;
            _inferOutlineAgent = null;
            return;
        }

        AzureOpenAIClient client = string.IsNullOrWhiteSpace(apiKey)
            ? new AzureOpenAIClient(new Uri(endpoint), new DefaultAzureCredential())
            : new AzureOpenAIClient(new Uri(endpoint), new System.ClientModel.ApiKeyCredential(apiKey));

        _agent = client
            .GetChatClient(deploymentName)
            .AsAIAgent(instructions: Instructions, name: "TocExtractionAgent");
        _extractRunOptions = BuildDeterministicRunOptions(deploymentName);

        // (2026-11-25) "Main" reading-comprehension calls (inference/
        // direct-extraction/engram-split) use the dedicated gpt-6.1-sol
        // deployment on its own resource (twinet-resource) when
        // configured — these tasks genuinely need a stronger model's
        // judgment (proposing a pedagogical breakdown, deciding engram
        // boundaries + copying verbatim content) rather than the cheap
        // economy deployment used for mechanical boundary detection
        // above. Falls back to the same client/AzureOpenAIDeploymentName
        // as before when the Sol deployment isn't configured.
        var mainEndpoint = configuration["Gpt61SolEndpoint"];
        var mainDeploymentName = configuration["Gpt61SolDeploymentName"];
        var mainApiKey = configuration["Gpt61SolApiKey"];
        AzureOpenAIClient mainClient;
        if (!string.IsNullOrWhiteSpace(mainEndpoint) && !string.IsNullOrWhiteSpace(mainDeploymentName))
        {
            mainClient = string.IsNullOrWhiteSpace(mainApiKey)
                ? new AzureOpenAIClient(new Uri(mainEndpoint), new DefaultAzureCredential())
                : new AzureOpenAIClient(new Uri(mainEndpoint), new System.ClientModel.ApiKeyCredential(mainApiKey));
        }
        else
        {
            mainClient = client;
            mainDeploymentName = configuration["AzureOpenAIDeploymentName"];
        }

        var inferDeploymentName = mainDeploymentName;
        _inferOutlineAgent = string.IsNullOrWhiteSpace(inferDeploymentName)
            ? null
            : mainClient.GetChatClient(inferDeploymentName).AsAIAgent(instructions: InferOutlineInstructions, name: "TocInferOutlineAgent");
        _inferOutlineRunOptions = string.IsNullOrWhiteSpace(inferDeploymentName) ? null : BuildDeterministicRunOptions(inferDeploymentName);

        // Same main deployment as inference — generating the actual
        // engram content/boundaries in one pass is a genuine reading-
        // comprehension task, not mechanical marker-finding.
        _directExtractionAgent = string.IsNullOrWhiteSpace(inferDeploymentName)
            ? null
            : mainClient.GetChatClient(inferDeploymentName).AsAIAgent(instructions: DirectExtractionInstructions, name: "TocDirectExtractionAgent");
        _directExtractionRunOptions = string.IsNullOrWhiteSpace(inferDeploymentName) ? null : BuildDeterministicRunOptions(inferDeploymentName);

        // Same main deployment — splitting one module's own text into
        // engrams still needs genuine reading comprehension (telling apart
        // scaffolding from real content), not mechanical marker-finding.
        _engramSplitAgent = string.IsNullOrWhiteSpace(inferDeploymentName)
            ? null
            : mainClient.GetChatClient(inferDeploymentName).AsAIAgent(instructions: EngramSplitInstructions, name: "TocEngramSplitAgent");
        _engramSplitRunOptions = string.IsNullOrWhiteSpace(inferDeploymentName) ? null : BuildDeterministicRunOptions(inferDeploymentName);

        // Economy tier again: this is a narrow "copy back what's already
        // there" task, not a creative one, same reasoning as the main
        // boundary-detection agent above.
        _headingDetectionAgent = client
            .GetChatClient(deploymentName)
            .AsAIAgent(instructions: HeadingDetectionInstructions, name: "TocHeadingDetectionAgent");
        _headingDetectionRunOptions = BuildDeterministicRunOptions(deploymentName);
    }

    // Boundary detection is a reading-comprehension/pattern-matching task with
    // one correct answer, not a creative one — temperature 0 makes the same
    // document split the same way every run instead of the granularity
    // silently varying between otherwise-identical requests. Reasoning models
    // (e.g. gpt-5, o1/o3) reject the Temperature parameter outright (500 from
    // the API), so it's only set for non-reasoning deployments. "sol" models
    // (gpt-6-sol-2, 2026-11-25) ALSO reject any non-default Temperature value
    // ("HTTP 400 unsupported_value ... Only the default (1) value is
    // supported") despite not being gpt-5/o1/o3-named — treated the same way.
    private static ChatClientAgentRunOptions? BuildDeterministicRunOptions(string deploymentName)
    {
        var isReasoningModel = deploymentName.Contains("gpt-5", StringComparison.OrdinalIgnoreCase)
            || deploymentName.Contains("o1", StringComparison.OrdinalIgnoreCase)
            || deploymentName.Contains("o3", StringComparison.OrdinalIgnoreCase)
            || deploymentName.Contains("sol", StringComparison.OrdinalIgnoreCase);
        if (isReasoningModel)
        {
            return null;
        }

        return new ChatClientAgentRunOptions(new ChatOptions
        {
#pragma warning disable OPENAI001
            RawRepresentationFactory = _ => new ChatCompletionOptions { Temperature = 0f }
#pragma warning restore OPENAI001
        });
    }

    public bool IsConfigured => _agent is not null;

    /// <summary>Whether <see cref="InferOutlineAsync"/> can be called (needs
    /// the main, non-economy Azure OpenAI deployment configured).</summary>
    public bool IsInferenceConfigured => _inferOutlineAgent is not null;

    /// <summary>Whether <see cref="ExtractDirectAsync"/> can be called.</summary>
    public bool IsDirectExtractionConfigured => _directExtractionAgent is not null;

    /// <summary>Whether <see cref="SplitModuleIntoEngramsAsync"/> can be called.</summary>
    public bool IsEngramSplitConfigured => _engramSplitAgent is not null;

    /// <summary>Whether <see cref="DetectAuthorHeadingsAsync"/> can be called.</summary>
    public bool IsHeadingDetectionConfigured => _headingDetectionAgent is not null;

    /// <summary>
    /// "Modo B" / Tier 2 (2026-08-04): proposes a full two-level chapter/
    /// level -> node outline for a document that has NO explicit numbered
    /// index of its own (see <see cref="InferOutlineInstructions"/>) — used
    /// only when <see cref="HumanOS.Agents.Studio.SyllabusOutlineParser"/>
    /// (Tier 0) found nothing AND <see cref="ExtractAsync"/> (Tier 1) also
    /// returned too few chapters to be useful. This is a genuinely
    /// different, more expensive operation than <see cref="ExtractAsync"/>:
    /// it reads and semantically segments the WHOLE document rather than
    /// just locating existing headings.
    /// </summary>
    public async Task<InferredOutline> InferOutlineAsync(
        string documentText, CancellationToken cancellationToken = default, string languageCode = "es")
    {
        if (_inferOutlineAgent is null)
        {
            throw new InvalidOperationException(
                "The TocExtraction inference agent is not configured. Set the 'AzureOpenAIEndpoint' and " +
                "'AzureOpenAIDeploymentName' application settings.");
        }

        var prompt = BuildTargetLanguageInstruction(languageCode) +
            "Propose a two-level chapter/node outline for the following document:\n\n" + documentText;
        var response = await _inferOutlineAgent.RunAsync<InferredOutline>(prompt, options: _inferOutlineRunOptions, cancellationToken: cancellationToken);
        return response.Result;
    }

    /// <summary>Result wrapper for <see cref="SplitModuleIntoEngramsAsync"/>
    /// — structured-output schemas need an object, not a bare array.</summary>
    public sealed class ModuleEngramSplit
    {
        public List<InferredOutlineNode> Engrams { get; set; } = [];
    }

    /// <summary>
    /// 2026-11-10: splits ONE already-identified module/chapter's own text
    /// (see <see cref="EngramSplitInstructions"/>) into real engram-level
    /// nodes — used by <see cref="HumanOS.Services.CapabilityOutlinePreviewService"/>
    /// Tier 0 when <see cref="HumanOS.Agents.Studio.SyllabusOutlineParser"/>
    /// found that module's own heading but no numbered/keyworded
    /// subsections under it, so it would otherwise become a single
    /// oversized node covering the module's ENTIRE text. Unlike
    /// <see cref="ExtractAsync"/>/<see cref="InferOutlineAsync"/> (whole
    /// document), this is scoped to just one module's own text — small
    /// enough to always fit in one call regardless of overall document
    /// size.
    /// </summary>
    public async Task<List<InferredOutlineNode>> SplitModuleIntoEngramsAsync(
        string moduleText, CancellationToken cancellationToken = default, string languageCode = "es")
    {
        if (_engramSplitAgent is null)
        {
            throw new InvalidOperationException(
                "The TocExtraction engram-split agent is not configured. Set the 'AzureOpenAIEndpoint' and " +
                "'AzureOpenAIDeploymentName' application settings.");
        }

        var prompt = BuildTargetLanguageInstruction(languageCode) +
            "Split this module's text into engrams:\n\n" + moduleText;
        var response = await _engramSplitAgent.RunAsync<ModuleEngramSplit>(prompt, options: _engramSplitRunOptions, cancellationToken: cancellationToken);
        return response.Result.Engrams;
    }

    /// <summary>Result wrapper for <see cref="DetectAuthorHeadingsAsync"/>
    /// — structured-output schemas need an object, not a bare array.</summary>
    public sealed class AuthorHeadingDetection
    {
        public List<string> Headings { get; set; } = [];
    }

    /// <summary>2026-11-14 — see <see cref="HeadingDetectionInstructions"/>.
    /// Returns only headings the model echoed that genuinely occur
    /// verbatim in <paramref name="documentText"/> (an LLM is still asked
    /// for judgment here, never trusted blindly for the actual text it
    /// returns) — any hallucinated/altered heading is dropped rather than
    /// used to build a boundary that wouldn't actually locate in the
    /// source.</summary>
    public async Task<List<string>> DetectAuthorHeadingsAsync(string documentText, CancellationToken cancellationToken = default)
    {
        if (_headingDetectionAgent is null)
        {
            return [];
        }

        var prompt = "Does this text already have its own section headings? If so, list them verbatim:\n\n" + documentText;
        var response = await _headingDetectionAgent.RunAsync<AuthorHeadingDetection>(prompt, options: _headingDetectionRunOptions, cancellationToken: cancellationToken);

        return response.Result.Headings
            .Where(h => !string.IsNullOrWhiteSpace(h) && documentText.Contains(h.Trim(), StringComparison.Ordinal))
            .ToList();
    }

    public async Task<TableOfContents> ExtractAsync(
        string documentText,
        bool strictSyllabusMode = false,
        CancellationToken cancellationToken = default,
        string languageCode = "es")
    {
        if (_agent is null)
        {
            throw new InvalidOperationException(
                "The TocExtraction agent is not configured. Set the 'AzureOpenAIEndpoint' and " +
                "'AzureOpenAIDeploymentName' application settings.");
        }

        var prompt = BuildTargetLanguageInstruction(languageCode) +
            "Detect the chapter/section structure of the following document:\n\n" + documentText +
            (strictSyllabusMode ? StrictSyllabusModeAddendum : string.Empty);

        var response = await _agent.RunAsync<TableOfContents>(prompt, options: _extractRunOptions, cancellationToken: cancellationToken);

        return response.Result;
    }

    /// <summary>
    /// Single-call Chapter -&gt; Engram extraction WITH each engram's own
    /// verbatim content already attached (see <see cref="DirectExtractionInstructions"/>
    /// and <see cref="DirectExtraction"/>) — only used for documents small
    /// enough to fit in one context window (caller's own size threshold;
    /// see <see cref="HumanOS.Services.CapabilityOutlinePreviewService"/>).
    /// Since the model is explicitly allowed to choose engram content
    /// freely (not re-located via a short marker), every returned engram is
    /// verified here to be a genuine, verbatim excerpt of
    /// <paramref name="documentText"/>. (2026-11-26) An engram that fails
    /// this check is no longer silently DROPPED — losing real source
    /// coverage is worse than a slow correction — it is instead CORRECTED:
    /// re-sent to the model with instructions to re-locate and copy the
    /// real verbatim excerpt for that same topic from the source. Only an
    /// engram that still can't be verified after that one correction
    /// attempt is kept as-is (never dropped) and flagged "Unverified" in
    /// the returned <see cref="DirectExtractionCoverageReport"/>, so the
    /// designer can review it by hand instead of silently losing content.
    /// </summary>
    public async Task<DirectExtraction> ExtractDirectAsync(
        string documentText, CancellationToken cancellationToken = default, string languageCode = "es")
    {
        if (_directExtractionAgent is null)
        {
            throw new InvalidOperationException(
                "The TocExtraction direct-extraction agent is not configured. Set the 'AzureOpenAIEndpoint' and " +
                "'AzureOpenAIDeploymentName' application settings.");
        }

        var prompt = BuildTargetLanguageInstruction(languageCode) +
            "Split the following document into a Chapter -> Engram structure, with each engram's own verbatim content:\n\n" +
            documentText;
        var response = await _directExtractionAgent.RunAsync<DirectExtraction>(prompt, options: _directExtractionRunOptions, cancellationToken: cancellationToken);

        foreach (var chapter in response.Result.Chapters)
        {
            var artifactCount = chapter.Engrams.RemoveAll(IsPaginationOrOcrArtifact);
            if (artifactCount > 0)
            {
                _logger.LogInformation(
                    "[TocExtraction] Removed {ArtifactCount} pagination/OCR artifact engram(s) from chapter '{ChapterTitle}'.",
                    artifactCount, chapter.Title);
            }
        }

        response.Result.Chapters.RemoveAll(c => c.Engrams.Count == 0);

        // (2026-11-26) The verbatim check compares engram.Content against
        // documentText both exactly AND with whitespace normalized
        // (collapsing a PDF's mid-sentence line-breaks, double spaces,
        // etc.) — a genuinely faithful copy shouldn't be penalized merely
        // for reflowed whitespace. Only an engram that fails BOTH is a real
        // paraphrase/hallucination candidate, and even then it gets one
        // correction attempt before being kept (flagged, never dropped).
        var normalizedDocumentText = NormalizeWhitespaceForVerbatimCheck(documentText);
        var report = new DirectExtractionCoverageReport();

        foreach (var chapter in response.Result.Chapters)
        {
            foreach (var engram in chapter.Engrams)
            {
                report.TotalEngrams++;

                if (IsVerbatim(engram.Content, documentText, normalizedDocumentText))
                {
                    report.VerbatimEngrams++;
                    continue;
                }

                _logger.LogWarning(
                    "[TocExtraction] Engram '{EngramTitle}' (chapter '{ChapterTitle}') failed the verbatim check — attempting a correction instead of dropping it.",
                    engram.Title, chapter.Title);

                var corrected = await TryRecoverVerbatimContentAsync(documentText, chapter.Title, engram, cancellationToken);
                if (corrected is not null && IsVerbatim(corrected, documentText, normalizedDocumentText))
                {
                    engram.Content = corrected;
                    report.CorrectedEngrams++;
                    _logger.LogInformation(
                        "[TocExtraction] Engram '{EngramTitle}': correction succeeded, real verbatim excerpt recovered.",
                        engram.Title);
                }
                else
                {
                    report.UnverifiedEngrams++;
                    _logger.LogWarning(
                        "[TocExtraction] Engram '{EngramTitle}': correction failed — kept with UNVERIFIED content; review by hand.",
                        engram.Title);
                }
            }
        }

        // (2026-11-26) Verbatim verification alone only catches engrams
        // whose content is WRONG — it says nothing about source text the
        // model never assigned to ANY engram in the first place (the
        // actual cause of a low CoverageRatio even when every engram is
        // "verified"). Find those gaps, try to recover them as new
        // engrams, and report whatever genuinely can't/shouldn't become
        // one, WITH the model's own reason — never just a bare percentage.
        await RecoverMissingContentAsync(
            documentText, normalizedDocumentText, response.Result, report, cancellationToken, languageCode);

        report.SourceWordCount = CountWords(documentText);
        report.CapturedWordCount = CountWords(string.Join(" ", response.Result.Chapters.SelectMany(c => c.Engrams).Select(e => e.Content)));
        report.CoverageRatio = report.SourceWordCount == 0 ? 0 : (double)report.CapturedWordCount / report.SourceWordCount;
        response.Result.CoverageReport = report;

        _logger.LogInformation(
            "[TocExtraction] Final coverage report: {TotalEngrams} engrams ({VerbatimEngrams} verbatim, {CorrectedEngrams} auto-corrected, {UnverifiedEngrams} unverified, {RecoveredEngrams} recovered from gaps, {ExcludeRecommended} recommended for exclusion). Source words={SourceWordCount}, captured words={CapturedWordCount} ({CoverageRatio:P0}). Course is {CompleteStatus}.",
            report.TotalEngrams, report.VerbatimEngrams, report.CorrectedEngrams, report.UnverifiedEngrams, report.RecoveredEngrams,
            report.EngramsRecommendedForExclusion, report.SourceWordCount, report.CapturedWordCount, report.CoverageRatio,
            report.IsComplete ? "COMPLETE — every engram verified verbatim and no content gaps remain" : "INCOMPLETE — see UnverifiedEngrams for details");

        return response.Result;
    }

    /// <summary>Detects source-text blocks that ended up in NO engram at
    /// all (as opposed to an engram with wrong content), tries to recover
    /// each significant gap as a brand-new engram via one batch
    /// correction call, and reports whatever's left with the model's own
    /// explanation — so "coverage" means "we accounted for every part of
    /// the document", not just "every engram we happened to keep is
    /// verbatim".</summary>
    private async Task RecoverMissingContentAsync(
        string documentText, string normalizedDocumentText, DirectExtraction extraction,
        DirectExtractionCoverageReport report, CancellationToken cancellationToken, string languageCode)
    {
        const int MinGapWords = 20; // ignore trivial connective/whitespace gaps

        var coveredRanges = new List<(int Start, int End)>();
        foreach (var engram in extraction.Chapters.SelectMany(c => c.Engrams))
        {
            var normalizedContent = NormalizeWhitespaceForVerbatimCheck(engram.Content);
            if (string.IsNullOrWhiteSpace(normalizedContent))
            {
                continue;
            }

            var index = normalizedDocumentText.IndexOf(normalizedContent, StringComparison.Ordinal);
            if (index >= 0)
            {
                coveredRanges.Add((index, index + normalizedContent.Length));
            }
            else
            {
                _logger.LogWarning(
                    "[TocExtraction] Gap-detection: engram '{EngramTitle}' content ({WordCount} words) was NOT found via IndexOf in the normalized document — it will NOT count as covered (even though it passed the separate IsVerbatim check).",
                    engram.Title, CountWords(normalizedContent));
            }
        }

        var gaps = ComputeGaps(normalizedDocumentText.Length, coveredRanges, normalizedDocumentText, MinGapWords)
            .Where(gap => !IsPaginationOrOcrArtifactText(gap))
            .ToList();

        var mergedCoveredChars = coveredRanges
            .OrderBy(r => r.Start)
            .Aggregate(new List<(int Start, int End)>(), (acc, r) =>
            {
                if (acc.Count > 0 && r.Start <= acc[^1].End)
                {
                    acc[^1] = (acc[^1].Start, Math.Max(acc[^1].End, r.End));
                }
                else
                {
                    acc.Add(r);
                }
                return acc;
            })
            .Sum(r => r.End - r.Start);
        _logger.LogInformation(
            "[TocExtraction] Gap-detection diagnostics: {EngramCount} original engrams, {CoveredRangeCount} raw matched ranges, " +
            "{MergedCoveredChars}/{DocLength} chars covered ({CoveredPct:P0}), {GapCount} gap(s) totaling {GapWords} words.",
            extraction.Chapters.SelectMany(c => c.Engrams).Count(), coveredRanges.Count, mergedCoveredChars,
            normalizedDocumentText.Length, normalizedDocumentText.Length == 0 ? 0 : (double)mergedCoveredChars / normalizedDocumentText.Length,
            gaps.Count, gaps.Sum(CountWords));

        if (gaps.Count == 0)
        {
            return;
        }

        _logger.LogWarning(
            "[TocExtraction] Found {GapCount} content gap(s) not assigned to any engram — attempting recovery.",
            gaps.Count);

        var chapterTitles = extraction.Chapters.Select(c => c.Title).ToList();
        var resolutions = await TryResolveGapsAsync(documentText, chapterTitles, gaps, cancellationToken, languageCode);

        // (2026-11-26) NEVER silently drop a gap again: the gap text ITSELF
        // (extracted deterministically from the normalized source, not
        // reproduced by the model) is always turned into a new engram, so
        // content is never lost even if the resolution call fails or the
        // model mis-parses. The LLM's ONLY job here is METADATA — a title,
        // capability, chapter assignment, and a keep/exclude RECOMMENDATION
        // with a reason — the designer sees that recommendation in the UI
        // and makes the final call themselves; the pipeline never excludes
        // content on its own authority.
        for (var i = 0; i < gaps.Count; i++)
        {
            var gapText = gaps[i];
            var resolution = resolutions?.ElementAtOrDefault(i);
            var recommended = !string.Equals(resolution?.Recommendation, "exclude", StringComparison.OrdinalIgnoreCase);

            var targetChapter = resolution is not null
                ? extraction.Chapters.FirstOrDefault(c =>
                    string.Equals(c.Title, resolution.AssignToChapterTitle, StringComparison.OrdinalIgnoreCase))
                : null;

            if (targetChapter is null)
            {
                targetChapter = new DirectChapter { Title = resolution?.NewChapterTitle ?? "Contenido recuperado" };
                extraction.Chapters.Add(targetChapter);
            }

            targetChapter.Engrams.Add(new DirectEngram
            {
                Title = resolution?.EngramTitle ?? "Contenido adicional",
                Capability = resolution?.EngramCapability ?? string.Empty,
                Content = gapText,
                IsDidacticContent = recommended,
                NonDidacticReason = recommended
                    ? null
                    : (!string.IsNullOrWhiteSpace(resolution?.RecommendationReason)
                        ? resolution.RecommendationReason
                        : "No se pudo generar una recomendación automática — revisar manualmente."),
            });

            report.RecoveredEngrams++;
            report.TotalEngrams++;
            report.VerbatimEngrams++;
            if (!recommended)
            {
                report.EngramsRecommendedForExclusion++;
            }
            _logger.LogInformation(
                "[TocExtraction] Gap recovered as new engram '{EngramTitle}' under chapter '{ChapterTitle}' (recommended={Recommended}).",
                resolution?.EngramTitle, targetChapter.Title, recommended);
        }
    }

    /// <summary>Merges the covered ranges and returns the normalized-text
    /// substrings of every uncovered gap of at least <paramref name="minGapWords"/>
    /// words.</summary>
    private static List<string> ComputeGaps(
        int totalLength, List<(int Start, int End)> coveredRanges, string normalizedDocumentText, int minGapWords)
    {
        var sorted = coveredRanges.OrderBy(r => r.Start).ToList();
        var merged = new List<(int Start, int End)>();
        foreach (var range in sorted)
        {
            if (merged.Count > 0 && range.Start <= merged[^1].End)
            {
                merged[^1] = (merged[^1].Start, Math.Max(merged[^1].End, range.End));
            }
            else
            {
                merged.Add(range);
            }
        }

        var gaps = new List<string>();
        var cursor = 0;
        foreach (var range in merged)
        {
            if (range.Start > cursor)
            {
                AddGapIfSignificant(cursor, range.Start);
            }
            cursor = Math.Max(cursor, range.End);
        }
        if (cursor < totalLength)
        {
            AddGapIfSignificant(cursor, totalLength);
        }

        return gaps;

        void AddGapIfSignificant(int start, int end)
        {
            var text = normalizedDocumentText[start..end].Trim();
            if (CountWords(text) >= minGapWords)
            {
                gaps.Add(text);
            }
        }
    }

    private sealed class GapResolutionItem
    {
        /// <summary>Title of an EXISTING chapter (from the list provided) to attach the
        /// recovered engram to, or null to create a new chapter instead.</summary>
        public string? AssignToChapterTitle { get; set; }

        /// <summary>Only used when <see cref="AssignToChapterTitle"/> is null — title
        /// for a brand-new chapter to hold this recovered engram.</summary>
        public string? NewChapterTitle { get; set; }

        public string? EngramTitle { get; set; }

        public string? EngramCapability { get; set; }

        /// <summary>(2026-11-26) "include" or "exclude" — a RECOMMENDATION only. The
        /// gap's own verbatim text is ALWAYS turned into an engram regardless of this
        /// value; "exclude" never deletes content, it only tells the designer "you may
        /// not need this one" (e.g. a repeated page header/footer, a table of contents
        /// line, a page number, pure decoration) so they can remove it themselves if
        /// they agree.</summary>
        public string? Recommendation { get; set; }

        /// <summary>Short, specific explanation for the <see cref="Recommendation"/> —
        /// shown to the designer alongside the recovered engram either way.</summary>
        public string? RecommendationReason { get; set; }
    }

    private sealed class GapResolutionResponse
    {
        public List<GapResolutionItem> Items { get; set; } = [];
    }

    /// <summary>Batch call: for every detected content gap (whose own verbatim text is
    /// ALREADY guaranteed to become a new engram — see <see cref="RecoverMissingContentAsync"/>),
    /// asks the model ONLY for metadata: which chapter it belongs to, a title/capability,
    /// and a keep/exclude RECOMMENDATION with a reason. Best-effort — returns null on any
    /// failure, in which case every gap still becomes an engram (recommended for inclusion
    /// by default) with a generic "review manually" reason.</summary>
    private async Task<List<GapResolutionItem>?> TryResolveGapsAsync(
        string documentText, List<string> existingChapterTitles, List<string> gaps,
        CancellationToken cancellationToken, string languageCode)
    {
        if (_directExtractionAgent is null)
        {
            return null;
        }

        try
        {
            var prompt = BuildGapResolutionPrompt(documentText, existingChapterTitles, gaps, languageCode);

            var response = await _directExtractionAgent.RunAsync<GapResolutionResponse>(
                prompt, options: _directExtractionRunOptions, cancellationToken: cancellationToken);
            return response.Result.Items;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "[TocExtraction] Gap-resolution metadata call threw — gaps will still be recovered as engrams, recommended for inclusion by default.");
            return null;
        }
    }

    internal static string BuildGapResolutionPrompt(
        string documentText, List<string> existingChapterTitles, List<string> gaps, string languageCode = "es")
    {
        var gapsBlock = string.Join("\n\n", gaps.Select((g, i) => $"--- GAP #{i + 1} ---\n{g}"));
        var chaptersBlock = string.Join(", ", existingChapterTitles.Select(t => $"\"{t}\""));

        return BuildTargetLanguageInstruction(languageCode) + $"""
                You previously split a source document into a Chapter -> Engram structure, but the blocks of
                text below ("gaps") were NOT assigned to any engram. Every gap WILL become its own engram
                regardless of your answer — your job is ONLY to provide metadata for each one, never to
                decide whether its content is kept:

                - AssignToChapterTitle: an EXISTING chapter from [{chaptersBlock}], OR leave it null and set
                  NewChapterTitle for a new one.
                - EngramTitle / EngramCapability: a short title and the one-sentence capability this content
                  builds in the learner.
                - Recommendation: apply the DIDACTIC CLASSIFICATION RUBRIC below. "include" maps to
                  PRIMARY or SUPPORTING DIDACTIC CONTENT. "exclude" is only for METADATA / CONFIGURATION
                  whose primary audience is a builder/tutor/platform and whose primary value is configuration
                  or metadata rather than learner knowledge, judgment, or capability. This is a recommendation
                  shown to the human designer; it never deletes anything on its own.
                - RecommendationReason: a short, specific reason for whichever recommendation you gave.

                {DidacticClassificationRubric}

                Return exactly one item per gap, in the same order as the gaps below.

                {gapsBlock}

                FULL SOURCE DOCUMENT (for context only):
                {documentText}
                """;
    }

    internal static string BuildTargetLanguageInstruction(string languageCode)
    {
        var language = languageCode.Trim().ToLowerInvariant() == "en" ? "English" : "Spanish";
        return $"""
            TARGET LANGUAGE FOR GENERATED METADATA: {language}.
            Write every chapter title, engram title, description, capability, and
            NonDidacticReason in {language}. Do not mix languages in generated
            metadata. NEVER translate or rewrite the Engram Content: it must remain
            an exact verbatim excerpt of the source document, even when the source
            language differs from the target language. If a title is copied from
            source in another language, localize the generated title while keeping
            the original title wording inside verbatim Content where applicable.

            """;
    }

    private static bool IsVerbatim(string content, string documentText, string normalizedDocumentText) =>
        !string.IsNullOrWhiteSpace(content)
        && (documentText.Contains(content, StringComparison.Ordinal)
            || normalizedDocumentText.Contains(NormalizeWhitespaceForVerbatimCheck(content), StringComparison.Ordinal));

    private static int CountWords(string text) =>
        string.IsNullOrWhiteSpace(text) ? 0 : text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length;

    private static bool IsPaginationOrOcrArtifact(DirectEngram engram) =>
        IsPaginationOrOcrArtifactText(engram.Title, engram.Content);

    private static bool IsPaginationOrOcrArtifactText(string text) =>
        IsPaginationOrOcrArtifactText(text, string.Empty);

    private static bool IsPaginationOrOcrArtifactText(string title, string content)
    {
        var combined = $"{title}\n{content}".Trim();
        if (string.IsNullOrWhiteSpace(combined) || CountWords(combined) > 120)
        {
            return false;
        }

        var lower = combined.ToLowerInvariant();
        var artifactLabel =
            lower.Contains("image page footer") ||
            lower.Contains("image page header") ||
            lower.Contains("page footer") ||
            lower.Contains("page header") ||
            lower.Contains("document footer") ||
            lower.Contains("document header") ||
            lower.Contains("pie de página") ||
            lower.Contains("encabezado de página") ||
            lower.Contains("identificación de página") ||
            lower.Contains("pagination");

        if (artifactLabel)
        {
            var substantiveSignals = new[]
            {
                "course close", "closing statement", "disclaimer", "version note",
                "learning objective", "capability", "criterion", "decision",
                "principle", "evidence", "cierre del curso", "nota de versión",
                "criterio", "decisión", "principio", "evidencia"
            };
            return !substantiveSignals.Any(lower.Contains);
        }

        var normalizedLines = combined
            .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
            .Select(line => line.Trim())
            .Where(line => line.Length > 0)
            .ToList();

        return normalizedLines.Count <= 3 &&
            Regex.IsMatch(
                combined,
                @"^\s*(?:page|página|image|imagen)\s*#?\s*\d+(?:\s*(?:of|de)\s*\d+)?\s*$",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    }

    private sealed class RecoveredEngramContent
    {
        public string Content { get; set; } = string.Empty;
    }

    /// <summary>One-shot correction call for a single engram that failed
    /// the verbatim check: asks the model to go back to the source and
    /// return the REAL excerpt for that topic, instead of whatever it
    /// paraphrased/invented the first time. Best-effort — returns null on
    /// any failure, letting the caller keep the original (flagged)
    /// content rather than throw and lose the whole run.</summary>
    private async Task<string?> TryRecoverVerbatimContentAsync(
        string documentText, string chapterTitle, DirectEngram engram, CancellationToken cancellationToken)
    {
        if (_directExtractionAgent is null)
        {
            return null;
        }

        try
        {
            var correctionPrompt = $"""
                You previously split a source document into Chapter -> Engram structure. One of your engrams
                failed verification because its "content" was NOT an exact verbatim excerpt of the source
                document — you likely paraphrased, summarized, or reformatted it instead of copying it exactly.

                Chapter: {chapterTitle}
                Engram title: {engram.Title}
                Engram capability: {engram.Capability}
                Your previous (INVALID, non-verbatim) content was:
                {engram.Content}

                Go back to the SOURCE DOCUMENT below and find the real passage that this engram should cover.
                Return ONLY that passage, copied EXACTLY character-for-character from the source (same words,
                punctuation, and line breaks as they appear there) — never paraphrase, summarize, or invent text.
                If you truly cannot find a matching passage in the source, return the closest exact excerpt that
                covers the same topic.

                SOURCE DOCUMENT:
                {documentText}
                """;

            var response = await _directExtractionAgent.RunAsync<RecoveredEngramContent>(
                correctionPrompt, options: _directExtractionRunOptions, cancellationToken: cancellationToken);
            return response.Result.Content;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "[TocExtraction] Correction attempt threw for engram '{EngramTitle}'.", engram.Title);
            return null;
        }
    }

    /// <summary>Collapses every run of whitespace (spaces, tabs, line
    /// breaks, non-breaking spaces, etc.) to a single regular space and
    /// trims the ends — used only as the second-chance comparison in
    /// <see cref="ExtractDirectAsync"/>'s verbatim check, so a genuinely
    /// faithful copy isn't dropped merely because the model reflowed line
    /// breaks differently than the original PDF extraction did.</summary>
    private static string NormalizeWhitespaceForVerbatimCheck(string text) =>
        System.Text.RegularExpressions.Regex.Replace(text, @"\s+", " ").Trim();
}
