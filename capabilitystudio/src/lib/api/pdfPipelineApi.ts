import { apiPost, apiGet, apiPostPdf } from './httpClient';

/** Human OS's only seeded Tenant ("Human OS") — same prototype default used
 * by humanstudio/src/lib/api/studioApi.ts until real auth/tenant context
 * exists. */
export const DEFAULT_STUDIO_TENANT_ID = '81c35f10-60ab-4ca4-b2ec-6c4bee8d0c0b';

export interface StartPdfCapabilityGraphRequest {
  tenantId: string;
  capabilityDomainId: string;
  subjectId?: string | null;
  capabilityName: string;
  /** Optional: the user's own description of what this Capability teaches.
   * Saved directly to the Capability row in the database. */
  capabilityDescription?: string | null;
  fileName: string;
  contentBase64: string;
  enableWebEnrichment?: boolean;
  /** Optional: an existing Program to attach this new Capability to
   * (appended to the end of its sequence) as soon as it's created —
   * top-down flow: Programs are created empty first, Capabilities are
   * connected to them afterward, here or later from the Capability's
   * own detail page. */
  programId?: string | null;
  /** Optional: the designer's own explicit choice of sequence position
   * (1-based, e.g. "#8") within programId's sequence — gaps are allowed,
   * never forced to be contiguous. Ignored when programId is null. */
  programSequenceNumber?: number | null;
  /** Optional: what this Capability is meant to accomplish specifically
   * within programId's sequence. Ignored when programId is null. */
  capabilityObjectives?: string | null;
  /** Optional: prerequisites a learner needs before starting this
   * Capability within programId's sequence. Ignored when programId is
   * null. */
  capabilityRequirements?: string | null;
  /** "es" or "en" — the language ALL generated content for this
   * capability (graph node names/descriptions, blueprint step text,
   * illustration prompts) will be authored in, regardless of what
   * language the uploaded PDF itself is written in. Defaults to "es"
   * when omitted. */
  languageCode?: 'es' | 'en';
  /** Optional tone/persona directive for ALL generated learner-facing
   * content on this capability. Omit/undefined means "Standard" — zero
   * behavior change. The only other supported value today is
   * "YoungLearner" (K-12 early-childhood courses, e.g. a Grade 1
   * phonics/reading course) — appends a warm/playful, direct-to-the-child
   * persona to the generation prompts. */
  pedagogicalAudience?: 'YoungLearner' | null;
  /** Formal/school-track opt-in (2026-07-29 feature): when true, the
   * generated blueprint for every node includes an OPTIONAL 6th step,
   * Examples, with 3+ example cards illustrated with emoji. False/omitted
   * (the default) leaves every generated blueprint identical to before
   * this field existed. */
  includeExamplesStep?: boolean;
  /** Optional (2026-08-01 "cursos de empresa" feature): which employer
   * training track this capability belongs to — "job-skills" |
   * "soft-skills" | "department-processes" | "hr-processes". Omit for
   * capabilities not tied to any employer training track. */
  category?: string | null;
  /** Optional: together with targetSkill, explicitly connects this new
   * Capability to ONE specific required skill/process gap on a JobRole. */
  targetJobRoleId?: string | null;
  /** The exact required-skill/process string (from the target JobRole's
   * list) this capability is meant to satisfy. Ignored when
   * targetJobRoleId is null. */
  targetSkill?: string | null;
  /** Optional: maximum number of Deep Dive example cards the AI may
   * generate per node for this course. Backend hard-caps to 10. */
  maxDeepDiveCardsPerNode?: number | null;
  /** Opt-in (2026-08-03): when true, and the source PDF has a real
   * detected chapter/subsection structure (a formal syllabus with
   * numbered "Unidades"/subsections), forces the graph designer to
   * create EXACTLY one node per detected chapter/subsection, in order,
   * none skipped or merged — for courses that must mirror an
   * externally-mandated curriculum exactly. */
  strictSyllabusMode?: boolean;
  /** Optional (2026-08-04 "Paso 5: Diseño de la Capability"): the
   * designer's reviewed/approved (possibly hand-edited) chapter/node
   * outline, as returned by previewCapabilityOutline. When provided, the
   * backend uses it VERBATIM instead of re-running detection — the
   * generation loop then respects exactly these chapter/node names. */
  approvedOutline?: CapabilityOutlineChapter[] | null;
  /** Opt-out (2026-08-04): when false, every generated node blueprint
   * OMITS the Production ("Aplícalo") step entirely. True/omitted (the
   * default) keeps the existing 5-step Memory Paradox order. */
  includeProductionStep?: boolean;
  /** Optional (2026-08-04): how many successful Recall items a learner
   * must complete before advancing past Recall, for every node in this
   * course. Must be between 1 and 10 when provided; omit/null keeps the
   * runtime default (3). */
  recallItemsRequired?: number | null;
  /** Optional (2026-08-04): how many questions make up one Assessment
   * round, for every node in this course. Must be between 1 and 10 when
   * provided; omit/null keeps the runtime default (5). */
  assessmentQuestionsPerRound?: number | null;
  /** Optional (2026-08-04 "logo en las ilustraciones" feature): the
   * company/brand's real logo image, base64-encoded (no data: URL
   * prefix — see readFileAsBase64), MUST be a PNG file. When provided,
   * it's used as a visual reference for EVERY illustration generated for
   * this capability (at creation time and later, e.g. Assessment/Tutor/
   * BlueprintReview/AddNode illustrations) so the AI can actually see and
   * reuse the real logo instead of guessing/hallucinating one. Omit/null
   * for capabilities with no logo. */
  logoImageBase64?: string | null;

  /** Required (2026-08-06 "disclosure de responsabilidad de contenido"
   * feature): must be true — the creator explicitly accepted Capability
   * Studio's content-liability disclosure in the creation wizard. The
   * backend rejects the request with 400 if this isn't true; the actual
   * acceptance date/identity is stamped server-side, never trusted from
   * this value. */
  acceptedLegalDisclosure: boolean;

  /** Optional (2026-08-06 "cursos globales o personales" feature): when
   * true, forces this capability into the public/official catalog
   * (OwnerPersonId/OwnerTenantId both null), visible to every student,
   * regardless of who created it. False/omitted (the default) keeps
   * today's existing behavior — visible only to the creator (or their
   * whole tenant, for an employer account). See Capability.OwnerPersonId. */
  isGlobal?: boolean;
}

export type PdfCapabilityGraphStage = 'Running' | 'Completed' | 'Failed';

export interface AgentTokenUsage {
  AgentName: string;
  ModuleId: string | null;
  InputTokens: number;
  OutputTokens: number;
  CachedInputTokens: number;
  TotalTokens: number;
}

export interface PdfCapabilityCostEstimate {
  BillableInputTokens: number;
  CachedInputTokens: number;
  OutputTokens: number;
  InputCostUsd: number;
  CachedInputCostUsd: number;
  OutputCostUsd: number;
  ImageCostUsd: number;
  TotalCostUsd: number;
  IsEstimate: boolean;
}

export interface PdfCapabilityGraphResult {
  CapabilityId: string;
  CapabilityGraphId: string;
  ProgramId: string | null;
  GraphName: string;
  PageCount: number;
  ChapterCount: number;
  NodeCount: number;
  EdgeCount: number;
  NodesWithBlueprintCount: number;
  UnreferencedChunkTags: string[];
  TokenUsage: AgentTokenUsage[];
  IllustrationsGeneratedCount: number;
  EstimatedCost: PdfCapabilityCostEstimate | null;
}

export interface PdfCapabilityGraphRunStatus {
  RunId: string;
  Stage: PdfCapabilityGraphStage;
  CurrentStepDescription: string;
  ErrorMessage: string | null;
  Result: PdfCapabilityGraphResult | null;
}

/** Reads a File as a base64 string (no data: URL prefix), for the
 * JSON+base64-body convention the backend expects (no multipart parsing
 * exists anywhere in this codebase). */
export function readFileAsBase64(file: File): Promise<string> {
  return new Promise((resolve, reject) => {
    const reader = new FileReader();
    reader.onload = () => {
      const result = reader.result as string;
      const commaIndex = result.indexOf(',');
      resolve(commaIndex >= 0 ? result.slice(commaIndex + 1) : result);
    };
    reader.onerror = () => reject(reader.error ?? new Error('Failed to read the file.'));
    reader.readAsDataURL(file);
  });
}

/** Starts a V2 "PDF → CapabilityGraph" run. Returns immediately
 * (Stage: 'Running') — poll getPdfCapabilityGraphStatus for progress. */
export function startPdfCapabilityGraph(
  request: StartPdfCapabilityGraphRequest
): Promise<PdfCapabilityGraphRunStatus> {
  return apiPost<PdfCapabilityGraphRunStatus>('/studio/capability-graph/create-from-pdf', request);
}

export function getPdfCapabilityGraphStatus(runId: string): Promise<PdfCapabilityGraphRunStatus> {
  return apiGet<PdfCapabilityGraphRunStatus>(`/studio/capability-graph/${runId}/status`);
}

/** The single currently in-progress run, if any — only one capability
 * generation is allowed at a time (backend enforces this; starting a
 * second one while another is Running fails with a 409). Lets the
 * frontend show/link back to a live run even if the user navigated away
 * from its /runs/:runId page or reloaded. Returns null when nothing is
 * currently running. */
export function getActiveCapabilityGraphRun(): Promise<PdfCapabilityGraphRunStatus | null> {
  return apiGet<PdfCapabilityGraphRunStatus | null>('/studio/capability-graph/active');
}

export interface StartCapabilityGraphFromDescriptionRequest {
  tenantId: string;
  capabilityDomainId: string;
  subjectId?: string | null;
  capabilityName: string;
  description: string;
  /** Optional: the user's own description of what this Capability teaches.
   * Saved directly to the Capability row in the database. If not provided,
   * uses description as both the idea expansion input and the stored description. */
  capabilityDescription?: string | null;
  enableWebEnrichment?: boolean;
  /** See StartPdfCapabilityGraphRequest.programId for the full rationale. */
  programId?: string | null;
  /** See StartPdfCapabilityGraphRequest's identical field. */
  programSequenceNumber?: number | null;
  /** See StartPdfCapabilityGraphRequest's identical field. */
  capabilityObjectives?: string | null;
  /** See StartPdfCapabilityGraphRequest's identical field. */
  capabilityRequirements?: string | null;
  /** See StartPdfCapabilityGraphRequest's identical field. */
  languageCode?: 'es' | 'en';
  /** See StartPdfCapabilityGraphRequest's identical field. */
  pedagogicalAudience?: 'YoungLearner' | null;
  /** See StartPdfCapabilityGraphRequest's identical field. */
  includeExamplesStep?: boolean;
  /** See StartPdfCapabilityGraphRequest's identical field. */
  category?: string | null;
  /** See StartPdfCapabilityGraphRequest's identical field. */
  targetJobRoleId?: string | null;
  /** See StartPdfCapabilityGraphRequest's identical field. */
  targetSkill?: string | null;
  /** See StartPdfCapabilityGraphRequest's identical field. */
  maxDeepDiveCardsPerNode?: number | null;
  /** See StartPdfCapabilityGraphRequest's identical field. */
  strictSyllabusMode?: boolean;
  /** See StartPdfCapabilityGraphRequest's identical field. */
  approvedOutline?: CapabilityOutlineChapter[] | null;
  /** Optional (2026-08-07 "índice para ideas de texto" feature): the exact
   * document IdeaToDocumentAgent expanded `description` into during the
   * outline preview call (previewCapabilityOutline's ExpandedDocumentText),
   * when `approvedOutline` was approved from that preview. Send it back
   * VERBATIM here so the real run reuses this text instead of expanding
   * the idea again — required for approvedOutline's StartMarkers to still
   * resolve, since a second expansion call would produce different
   * (non-deterministic) text. Omit/null when no outline was approved
   * (the normal "skip outline design" path). */
  preExpandedDocumentText?: string | null;
  /** See StartPdfCapabilityGraphRequest's identical field. */
  includeProductionStep?: boolean;
  /** See StartPdfCapabilityGraphRequest's identical field. */
  recallItemsRequired?: number | null;
  /** See StartPdfCapabilityGraphRequest's identical field. */
  assessmentQuestionsPerRound?: number | null;
  /** See StartPdfCapabilityGraphRequest's identical field. */
  logoImageBase64?: string | null;
  /** See StartPdfCapabilityGraphRequest's identical field. */
  acceptedLegalDisclosure: boolean;

  /** See StartPdfCapabilityGraphRequest's identical field. */
  isGlobal?: boolean;
}

/** Starts a V2 run from a short idea/goal description instead of a PDF —
 * IdeaToDocumentAgent expands it into source material first, then the
 * same Curador → GraphArchitect pipeline runs. Same run store as
 * startPdfCapabilityGraph — poll with getPdfCapabilityGraphStatus. */
export function startCapabilityGraphFromDescription(
  request: StartCapabilityGraphFromDescriptionRequest
): Promise<PdfCapabilityGraphRunStatus> {
  return apiPost<PdfCapabilityGraphRunStatus>('/studio/capability-graph/create-from-description', request);
}

/** One proposed NODE (fine-grained topic) under a chapter/level — see
 * {@link CapabilityOutlinePreviewResult}. `startMarker` is round-tripped
 * back to the backend unchanged (even if the designer edits `title`) so a
 * subsequent real run can locate this node's text without re-running
 * detection — never shown in the UI. */
export interface CapabilityOutlineNode {
  Title: string;
  StartMarker: string;
  /** Size estimate (2026-08-17) — verbatim character count of this node's
   * own slice of the source text. */
  TotalCharacters: number;
  /** Real token count (same tokenizer used for actual generation) — lets
   * you gauge cost/scope before approving. */
  TotalTokens: number;
  /** True when this node is a bare outline/index entry with no real
   * developed content (2026-08-17) — offer AI content expansion for it. */
  HasSparseContent: boolean;
  /** Verbatim source text for this node (2026-11-02 "reused process index"
   * feature) — only populated when the outline was seeded directly from an
   * already-extracted ProcessDocument (HumanOS Enterprise "Save as
   * Capability"), never when detected/inferred from a fresh PDF scan.
   * Shown read/write in the Learning path design review step so the
   * designer can verify and correct the real text before approving,
   * instead of relying solely on StartMarker + a raw PDF re-scan. */
  Content?: string;
  /** Real images (base64 data URLs) embedded in the source document's page(s)
   * covering this node — only populated when the outline was seeded from an
   * already-extracted ProcessDocument's step images (HumanOS Enterprise
   * "Save as Capability" flow, 2026-11-03). Round-tripped back to the
   * backend unchanged inside `approvedOutline` so the generation agent can
   * actually see what the real figure shows (see
   * StructuredLearningExtractionService + PdfImageDescriptionAgent). Name
   * matches the backend DTO's PascalCase `ImageDataUrls` exactly (same
   * convention as every other field on this interface — no camelCase
   * naming policy is applied to this JSON contract). */
  ImageDataUrls?: string[];
  /** (2026-11-26) True (default) for genuine learner-facing teaching
   * content. False for content the pipeline still captured verbatim (per
   * its 100% completeness mandate — never silently dropped) but that the
   * model flagged as authoring guidance, metadata, or other non-lesson
   * filler; shown to the designer alongside `NonDidacticReason` so THEY
   * decide whether to keep, repurpose, or remove it. */
  IsDidacticContent?: boolean;
  /** Required whenever `IsDidacticContent` is false — the model's own
   * short explanation for why this node isn't real teaching content. */
  NonDidacticReason?: string | null;
}

/** One proposed CHAPTER (becomes a graph "level") — see
 * {@link CapabilityOutlinePreviewResult}. */
export interface CapabilityOutlineChapter {
  Title: string;
  Description?: string;
  StartMarker: string;
  Nodes: CapabilityOutlineNode[];
  /** Sum of every node's TotalCharacters under this chapter. */
  TotalCharacters: number;
  /** Sum of every node's TotalTokens under this chapter. */
  TotalTokens: number;
}

/** How the outline was obtained (2026-08-04 "Modo A" vs "Modo B"):
 * - 'Detected': the document already has its own explicit chapter/section
 *   structure and it was located — low risk of inventing content.
 * - 'InferredByAI': the document has NO explicit index of its own — the
 *   model read the whole document and proposed a breakdown from scratch.
 *   Higher cost; review more carefully before approving.
 * - 'None': no usable structure could be detected or inferred at all. */
export type CapabilityOutlineSource = 'Detected' | 'InferredByAI' | 'None';

export interface CapabilityOutlinePreviewResult {
  Source: CapabilityOutlineSource;
  Chapters: CapabilityOutlineChapter[];
  RejectionReason: string | null;
  /** Set only for the "Texto/idea" preview path (capabilityName + text) —
   * the full document IdeaToDocumentAgent expanded the idea into, which
   * this outline's StartMarkers were located against. Must be resent
   * unchanged as preExpandedDocumentText on
   * startCapabilityGraphFromDescription when submitting approvedOutline. */
  ExpandedDocumentText: string | null;
  /** Document Type Detection Engine (2026-08-17) — the engine's
   * recommendation, e.g. "Law"/"Procedure"/"Unknown". Null only if the
   * caller passed an explicit documentType override (see below). */
  DetectedDocumentType: DocumentTypeName | null;
  /** The winning classifier's score (0-1). Null when documentType was
   * passed explicitly (no re-classification happened). */
  DetectedDocumentTypeConfidence: number | null;
  /** Document-wide sum of every node's TotalCharacters (2026-08-17) — lets
   * the wizard show "~N characters / ~M tokens total" before approving. */
  TotalCharacters: number;
  /** Document-wide sum of every node's TotalTokens. */
  TotalTokens: number;
  /** (2026-11-26) Set only when Source is "DirectGenerated" — the
   * verbatim-fidelity/coverage guardrail report: shows whether every
   * engram's content was verified as a real verbatim excerpt of the
   * source (never silently dropped — corrected when possible, flagged
   * when not), plus an overall source-word-coverage ratio. Null for the
   * marker-based tiers, which fill engram Content in later. */
  CoverageReport: CapabilityOutlineCoverageReport | null;
}

/** See CapabilityOutlinePreviewResult.CoverageReport's own doc comment. */
export interface CapabilityOutlineCoverageReport {
  TotalEngrams: number;
  /** Verified as an exact/whitespace-normalized verbatim copy on the first try. */
  VerbatimEngrams: number;
  /** Initially failed verification but a correction attempt fixed it — kept with corrected content. */
  CorrectedEngrams: number;
  /** Still unverified even after a correction attempt — kept (never dropped), needs manual review. */
  UnverifiedEngrams: number;
  /** (2026-11-26) Whole source blocks the model originally assigned to NO engram at all,
   * successfully turned into new, verified engrams by a follow-up gap-recovery pass. */
  RecoveredEngrams: number;
  /** (2026-11-26) Of RecoveredEngrams, how many the model recommended EXCLUDING (see
   * CapabilityOutlineNode.IsDidacticContent) — still present in the course
   * either way; the designer decides. */
  EngramsRecommendedForExclusion: number;
  /** No longer populated (2026-11-26) — every content gap is now always recovered as a
   * real engram instead of being silently excluded, so this stays empty. Kept only for
   * backward API compatibility. */
  MissingSegments: CapabilityOutlineMissingSegment[];
  SourceWordCount: number;
  CapturedWordCount: number;
  /** CapturedWordCount / SourceWordCount. */
  CoverageRatio: number;
  /** true only when UnverifiedEngrams === 0 AND MissingSegments is empty. */
  IsComplete: boolean;
}

/** One contiguous source-text block with no engram of its own, and why. */
export interface CapabilityOutlineMissingSegment {
  Snippet: string;
  WordCount: number;
  Reason: string;
}

export interface EngramImprovementChapterEngram {
  Index: number;
  Title: string;
  Content: string;
  IsDidacticContent: boolean;
  NonDidacticReason?: string | null;
}

export interface EngramImprovementCitation {
  Title: string;
  Url: string;
}

export interface EngramImprovementSuggestedImage {
  Caption: string;
  Prompt: string;
  ImageDataUrl: string;
  ImageModel?: string | null;
}

export interface EngramImprovementProposal {
  IsRejected: boolean;
  RejectionReason?: string | null;
  ProposedContent: string;
  ChangeSummary: string[];
  Citations: EngramImprovementCitation[];
  SuggestedImages: EngramImprovementSuggestedImage[];
}

export function proposeEngramImprovement(request: {
  CourseName: string;
  CourseSummary: string;
  ChapterTitle: string;
  ChapterDescription?: string;
  ChapterEngrams: EngramImprovementChapterEngram[];
  SelectedEngramIndex: number;
  UserInstruction: string;
  LanguageCode: 'es' | 'en';
  UseBingSearch: boolean;
  GenerateImages: boolean;
  ImageCount: number;
}): Promise<EngramImprovementProposal> {
  return apiPost<EngramImprovementProposal>('/studio/engram-improvement/propose', request);
}

/** Mirrors HumanOS.Services.DocumentClassification.DocumentType's names. */
export type DocumentTypeName =
  | 'Unknown'
  | 'Contract'
  | 'Law'
  | 'Policy'
  | 'Procedure'
  | 'AcademicWithIndex'
  | 'AcademicNarrative'
  | 'ResearchPaper';

/** Cheap, detection-only preview of a document's chapter/node structure —
 * runs ONLY text extraction + detection, WITHOUT the expensive
 * Curador/GraphArchitect/illustrations pipeline, so the designer can
 * review/approve the plan (Paso 5) before any real generation happens.
 * Pass either a PDF (fileName + contentBase64), an idea/text description
 * (text + capabilityName — expanded via IdeaToDocumentAgent first, see
 * ExpandedDocumentText above, so detection runs against the real
 * generated document instead of the raw one-sentence idea), or an
 * already-complete document (alreadyExpandedText — e.g. the Academic
 * Course Generator's ProfesorExpert output) that must be used VERBATIM,
 * with only chapter/node detection run against it and NO rewriting.
 * Optional `documentType` (2026-08-17): when the designer already
 * confirmed a type in the wizard, pass it to skip re-classification and
 * use its dedicated chapter-splitting strategy (Law/Contract/Procedure/
 * ResearchPaper). */
export function previewCapabilityOutline(
  request:
    | { fileName: string; contentBase64: string; languageCode?: 'es' | 'en'; documentType?: DocumentTypeName }
    | { text: string; capabilityName: string; languageCode?: 'es' | 'en'; strictSyllabusMode?: boolean; documentType?: DocumentTypeName }
    | { alreadyExpandedText: string; documentType?: DocumentTypeName }
): Promise<CapabilityOutlinePreviewResult> {
  return apiPost<CapabilityOutlinePreviewResult>('/studio/capability-graph/preview-outline', request);
}

/** (2026-11-26) Generates a single reviewable PDF with the FULL outline —
 * every chapter + every engram's complete verbatim content, with
 * non-didactic flags called out — exactly as currently shown in Step 6 of
 * the wizard, so the designer can read 100% of the extracted content
 * end-to-end before approving it. Returns a Blob; caller triggers the
 * browser download (see downloadBlob helper in NewStructuredLearningPage). */
export function generateOutlinePreviewPdf(
  courseName: string,
  chapters: CapabilityOutlineChapter[],
  languageCode: 'es' | 'en' = 'es',
): Promise<Blob> {
  return apiPostPdf('/studio/capability-outline/generate-preview-pdf', { courseName, chapters, languageCode });
}

/** Opt-in "Mejorar títulos con IA" (2026-08-17) — the ONLY LLM call in the
 * otherwise-free outline-preview flow, and only when the designer
 * explicitly requests it. ALWAYS one batched call regardless of chapter/
 * node count — never one call per article. StartMarker/TotalCharacters/
 * TotalTokens are preserved unchanged; only Title fields are replaced.
 * Best-effort: returns the original chapters unchanged on any failure. */
export function refineOutlineTitles(
  documentType: DocumentTypeName | null,
  chapters: CapabilityOutlineChapter[],
  customInstruction?: string,
  languageCode: 'es' | 'en' = 'es',
): Promise<CapabilityOutlineChapter[]> {
  return apiPost<CapabilityOutlineChapter[]>('/studio/capability-graph/preview-outline/refine-titles', {
    documentType: documentType ?? undefined,
    customInstruction: customInstruction?.trim() || undefined,
    languageCode,
    chapters,
  });
}

/** "Optimize Course Structure" / "Optimize Chapter" (2026-12-01) —
 * proposes a reorganization of Paso 6's outline into merged/split
 * Chapters/Engrams WITHOUT ever rewriting, shortening, expanding,
 * summarizing, or inventing content: the agent only decides groupings and
 * verbatim split points; a deterministic (non-LLM) resolver then
 * slices/concatenates the ORIGINAL text and proves 100% coverage. Returns
 * a proposal only — nothing is applied until the caller replaces its own
 * outline state with `ProposedChapters` (e.g. after the designer reviews
 * and clicks "Aplicar"). `scope: 'Chapter'` requires `chapterIndex`. */
export interface OptimizeOutlineRequest {
  scope: 'Course' | 'Chapter';
  chapterIndex?: number;
  targetEngramCount: number;
  preserveChapters?: boolean;
  allowChapterConsolidation?: boolean;
  allowChapterExpansion?: boolean;
  granularity?: 'Detailed' | 'Balanced' | 'Condensed';
  languageCode?: 'es' | 'en';
  chapters: CapabilityOutlineChapter[];
}

export interface OptimizeOutlineResponse {
  Decision: 'Approved' | 'Alternative' | 'Rejected' | string;
  Rationale: string;
  CurrentChapterCount: number;
  CurrentEngramCount: number;
  ProposedChapterCount: number;
  ProposedEngramCount: number;
  /** The agent's own pedagogically-recommended minimum/ideal Engram count
   * for this content — always set, independent of the requested target. */
  RecommendedEngramCount: number;
  CoveragePercent: number;
  ContentModified: boolean;
  ContentRemoved: boolean;
  ContentAdded: boolean;
  ValidationErrors: string[];
  /** Null when rejected or validation failed — only apply when set. */
  ProposedChapters: CapabilityOutlineChapter[] | null;
}

export function optimizeOutline(request: OptimizeOutlineRequest): Promise<OptimizeOutlineResponse> {
  return apiPost<OptimizeOutlineResponse>('/studio/capability-graph/preview-outline/optimize', {
    scope: request.scope,
    chapterIndex: request.chapterIndex,
    targetEngramCount: request.targetEngramCount,
    preserveChapters: request.preserveChapters ?? true,
    allowChapterConsolidation: request.allowChapterConsolidation ?? false,
    allowChapterExpansion: request.allowChapterExpansion ?? false,
    granularity: request.granularity ?? 'Balanced',
    languageCode: request.languageCode ?? 'es',
    chapters: request.chapters,
  });
}
