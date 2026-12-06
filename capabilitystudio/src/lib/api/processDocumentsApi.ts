import { apiGet, apiPost, apiImageUrl } from './httpClient';

/** Mirrors ProcessDocumentFunction.RunGetProcessStudioCourseStatusAsync's
 * response shape (human-os-enterprise/src/api/processDocumentsApi.ts has
 * the same DTO) — used here so the Studio course page can show which
 * Business Process version generated this course and link to its PDF. */
export interface ProcessStudioCourseStatusDto {
  StudioDocumentId?: string | null;
  TotalEngrams: number;
  StaleCount: number;
  PendingCount: number;
  IsComplete: boolean;
  CurrentVersion?: string | null;
  GeneratedFromVersion?: string | null;
  IsOutdated: boolean;
}

export async function getProcessStudioCourseStatus(processDocumentId: string): Promise<ProcessStudioCourseStatusDto> {
  return apiGet<ProcessStudioCourseStatusDto>(`/process-documents/${processDocumentId}/studio-course/status`);
}

/** One line of the AI-proposed Chapter/Engram restructuring returned by
 * GetProcessEngramGapRestructureProposal — mirrors
 * HumanOS.Agents.Studio.EngramGapRestructureItemDto (2026-12-03). */
export interface EngramGapRestructureItemDto {
  Action: 'Unchanged' | 'Modified' | 'Removed' | 'New';
  SectionId?: string | null;
  ChapterTitle: string;
  Title: string;
  ProposedText?: string | null;
  /** The Engram's current stored text (Unchanged/Modified/Removed only) — diff this against
   * ProposedText to show the reviewer exactly what changed instead of the full drafted text. */
  OriginalText?: string | null;
  Rationale: string;
  RelatedChangeTopics: string[];
}

export interface EngramGapRestructureResponse {
  Items: EngramGapRestructureItemDto[];
  Summary: string;
}

export interface GapAnalysisChangeInput {
  StatusCode: string;
  Topic: string;
  ChangeSummary: string;
}

/** Preview-only (2026-12-03): asks the StructuredLearningEngramGapRestructureAgent to classify
 * every current Engram of this process' Studio course against an already-generated Gap Analysis'
 * detected changes, and to propose brand-new Engrams for Added content with no existing match.
 * Nothing is written to the database — this only returns a proposal for human review. */
export async function getProcessEngramGapRestructureProposal(
  processDocumentId: string,
  changes: GapAnalysisChangeInput[],
  languageCode: string,
  gapAnalysisActionItemId?: string | null,
): Promise<EngramGapRestructureResponse> {
  return apiPost<EngramGapRestructureResponse>(
    `/process-documents/${processDocumentId}/studio-course/gap-restructure-proposal`,
    { changes, languageCode, gapAnalysisActionItemId },
  );
}

/** Result of GetCachedProcessEngramGapRestructureProposal (2026-12-04) — checked on page load
 * before showing the "Ejecutar análisis con IA" button, so reloading the review page never
 * re-triggers the expensive LLM classification call unless the reviewer explicitly asks for it. */
export interface CachedEngramGapRestructureProposalDto {
  Cached: boolean;
  GeneratedAtUtc?: string | null;
  Proposal?: EngramGapRestructureResponse | null;
  AlreadyApplied?: boolean;
  AppliedAtUtc?: string | null;
}

export async function getCachedProcessEngramGapRestructureProposal(
  processDocumentId: string,
  gapAnalysisActionItemId: string,
): Promise<CachedEngramGapRestructureProposalDto> {
  return apiGet<CachedEngramGapRestructureProposalDto>(
    `/process-documents/${processDocumentId}/studio-course/gap-restructure-proposal?gapAnalysisActionItemId=${encodeURIComponent(gapAnalysisActionItemId)}`,
  );
}

/** Course generation settings shown to the reviewer right before approving a gap-restructure
 * apply (2026-12-03) — mirrors RunGetProcessStudioCourseConfigSummaryAsync's response. Explicitly
 * has no DeepDive fields: DeepDive was retired and replaced by Apply-Your-Knowledge. */
export interface ProcessStudioCourseConfigSummaryDto {
  CourseTitle: string;
  LanguageCode?: string | null;
  IncludeRecallStep: boolean;
  RecallItemsRequired?: number | null;
  RecallGenerationMode?: string | null;
  IncludeAssessmentStep: boolean;
  AssessmentQuestionType?: string | null;
  AssessmentQuestionsPerRound?: number | null;
  AssessmentGenerationMode?: string | null;
  ImageStyleDescription?: string | null;
  BrandLogoStoragePath?: string | null;
  UseScenedLecture: boolean;
  IncludeKnowledgeGraphEntities: boolean;
  IncludeKnowledgeGraphConnections: boolean;
  ShowKnowledgeGraphToLearners: boolean;
  MaxApplyYourKnowledgeCardsPerNode?: number | null;
  IncludeWorkplaceApplicationStep: boolean;
  IncludeHypothesisStep: boolean;
  ShowQaProfessorStep: boolean;
  EnableQaProfessorVoice: boolean;
}

export async function getProcessStudioCourseConfigSummary(processDocumentId: string): Promise<ProcessStudioCourseConfigSummaryDto> {
  return apiGet<ProcessStudioCourseConfigSummaryDto>(`/process-documents/${processDocumentId}/studio-course/config-summary`);
}

/** Result of applying a reviewer-approved subset of a gap-restructure proposal — mirrors
 * RunApplyProcessEngramGapRestructureAsync's response. `PedagogyRunId` is set whenever at least
 * one Modified or New Engram was touched (use the same run-progress polling as other Studio
 * regeneration flows); null only if every approved item was a Removed-only batch. */
export interface ApplyGapRestructureResultDto {
  ModifiedCount: number;
  NewCount: number;
  RemovedCount: number;
  PedagogyRunId?: string | null;
  IncludeKnowledgeGraphEntities: boolean;
  IncludeKnowledgeGraphConnections: boolean;
}

/** Applies the reviewer-approved subset of items from getProcessEngramGapRestructureProposal:
 * Modified items get their text replaced in place, New items become brand-new Engrams, Removed
 * items are soft-flagged (never hard-deleted — evidence/history stays for recertification), then
 * ONE pedagogy run regenerates Teaching/Recall/Assessment/Knowledge Graph for every touched Engram. */
export async function applyProcessEngramGapRestructure(
  processDocumentId: string,
  approvedItems: EngramGapRestructureItemDto[],
  gapAnalysisActionItemId?: string | null,
): Promise<ApplyGapRestructureResultDto> {
  return apiPost<ApplyGapRestructureResultDto>(
    `/process-documents/${processDocumentId}/studio-course/apply-gap-restructure`,
    { approvedItems, gapAnalysisActionItemId },
  );
}

/** One detected Gap Analysis change — mirrors
 * HumanOS.Contracts.EnterpriseEvolution.GapAnalysisChange (Enterprise Evolution side), fetched
 * read-only from Studio so this process-change review screen can ground its Engram proposal in
 * the SAME diagnosis already shown/approved on the Deploy step. */
export interface EnterpriseGapAnalysisChangeDto {
  StatusCode: string;
  Topic: string;
  ChangeSummary: string;
}

export interface EnterpriseGapAnalysisResponseDto {
  ProjectActionItemGapAnalysisId: string;
  ProjectActionItemId: string;
  BeforeArtifactLabel: string;
  AfterArtifactLabel: string;
  SummaryText: string;
  Changes: EnterpriseGapAnalysisChangeDto[];
  GeneratedAtUtc: string;
}

/** Cross-app read (Studio -> Enterprise Evolution, same backend host) of the Gap Analysis already
 * generated in a milestone's Develop step — avoids re-serializing the full Changes list into the
 * URL when linking from the Deploy step's "Studio course impact" panel. */
export async function getEnterpriseGapAnalysis(projectActionItemId: string): Promise<EnterpriseGapAnalysisResponseDto> {
  return apiGet<EnterpriseGapAnalysisResponseDto>(`/enterprise-evolution/project-plan/action-items/${projectActionItemId}/gap-analysis`);
}

/** "Regenerar curso completo desde PDF nuevo" (2026-12-03): forces GenerateProcessStudioCourse to build
 * a brand-new Studio course from the process' CURRENT structure, ignoring any existing Engrams, and
 * repoints ProcessDocument.StudioDocumentId to it. The old course is left untouched in storage.
 * `languageCode` (2026-12-04) lets the reviewer pick the course's text language explicitly instead of
 * silently defaulting to Spanish regardless of the source document's actual language. */
export async function regenerateProcessStudioCourseFull(processDocumentId: string, languageCode: string): Promise<{ studioDocumentId: string }> {
  return apiPost<{ studioDocumentId: string }>(
    `/process-documents/${processDocumentId}/studio-course/generate?forceFullRegen=true&languageCode=${encodeURIComponent(languageCode)}`,
    {},
  );
}

/** One version row in the course's "old vs new" timeline — mirrors
 * ProcessDocumentFunction.RunGetProcessStudioCourseVersionTimelineAsync's versions[] shape. */
export interface ProcessVersionTimelineRowDto {
  VersionLabel: string;
  ArchivedAtUtc?: string | null;
  IsCreationVersion: boolean;
  IsIncorporated: boolean;
  IsGap: boolean;
  SourcePdfUrl: string;
}

/** Mirrors ProcessDocumentFunction.RunGetProcessStudioCourseVersionTimelineAsync's response shape —
 * the full per-version "created with X, gap at Y, incorporated at Z" timeline for a course. */
export interface ProcessVersionTimelineDto {
  StudioDocumentId?: string | null;
  CourseCreatedAtUtc?: string | null;
  CreationVersion: string;
  BuiltFromVersion: string;
  CurrentVersion?: string | null;
  Versions: ProcessVersionTimelineRowDto[];
}

export async function getProcessStudioCourseVersionTimeline(processDocumentId: string): Promise<ProcessVersionTimelineDto> {
  return apiGet<ProcessVersionTimelineDto>(`/process-documents/${processDocumentId}/studio-course/version-timeline`);
}

/** Builds a link to a SPECIFIC past version's original source PDF (not just the latest), via
 * GetProcessDocumentVersionSourcePdf — used by the version-timeline UI so each row can open its own PDF. */
export function getProcessDocumentVersionPdfUrl(processDocumentId: string, versionLabel: string, tenantId: string): string {
  return apiImageUrl(`/process-documents/${processDocumentId}/versions/${encodeURIComponent(versionLabel)}/source-pdf?organizationId=${encodeURIComponent(tenantId)}`);
}

/** Mirrors ProcessVersionStepChange on the backend — one step-level change (added/modified/removed)
 * between two process versions. (Response bodies are auto camelCase→PascalCase converted — see
 * httpClient.ts's doc comment — so these fields match the rest of this file's PascalCase convention.) */
export interface ProcessVersionStepChangeDto {
  Status: 'added' | 'removed' | 'modified' | 'unchanged';
  ChapterTitle: string;
  OldStepName?: string | null;
  OldSourceContent?: string | null;
  NewStepName?: string | null;
  NewSourceContent?: string | null;
  ChangeSummary?: string | null;
}

/** One Engram (course section) flagged as affected by a process change — mirrors the
 * affectedEngrams[] shape returned by GetProcessEngramUpdateImpact. */
export interface AffectedEngramDto {
  SectionId: string;
  ChapterTitle: string;
  SubchapterTitle?: string | null;
  Capability?: string | null;
  PedagogyStatus: string;
}

/** Mirrors ProcessDocumentFunction.RunGetProcessEngramUpdateImpactAsync's response shape — the full
 * "old process vs new process" picture for the Engram-update review page: what changed and which
 * Engrams need regenerating as a result. */
export interface ProcessEngramUpdateImpactDto {
  OldVersion?: string | null;
  NewVersion?: string | null;
  Changes: ProcessVersionStepChangeDto[];
  AffectedEngrams: AffectedEngramDto[];
  StaleCount: number;
  TotalEngrams: number;
}

export async function getProcessEngramUpdateImpact(processDocumentId: string): Promise<ProcessEngramUpdateImpactDto> {
  return apiGet<ProcessEngramUpdateImpactDto>(`/process-documents/${processDocumentId}/studio-course/update-impact`);
}

export async function regenerateStaleProcessEngrams(processDocumentId: string): Promise<{ RegeneratedCount: number }> {
  return apiPost<{ RegeneratedCount: number }>(`/process-documents/${processDocumentId}/studio-course/regenerate-stale`);
}

/** Flags the given Engram sections as stale using the Fase 1 (vector + LLM) classification instead of
 * the legacy archived version-diff — needed so "Actualizar curso" works even when no formal new PDF
 * version was ever archived (2026-11-18). Call this right before regenerateStaleProcessEngrams. */
export async function markProcessEngramSectionsStale(
  processDocumentId: string,
  sectionIds: string[],
): Promise<{ MarkedCount: number }> {
  return apiPost<{ MarkedCount: number }>(`/process-documents/${processDocumentId}/studio-course/mark-stale`, {
    sectionIds,
  });
}

/** One Fase 1 approved update to apply — the EXACT text/images already shown in the Antes/Después
 * preview, sent back verbatim (never re-extracted server-side) so what gets applied is guaranteed to
 * be what the reviewer approved. */
export interface ApplyFase1UpdateItem {
  sectionId: string;
  newText: string;
  newStepImages?: EngramUpdateImpactStepImageDto[];
}

/** Applies one, several, or every pending Fase 1 Engram update through the SAME pipeline used
 * everywhere else in Studio (pedagogy orchestrator with the course's own language/config) —
 * replaces regenerateStaleProcessEngrams for the Fase 1 flow (2026-11-18). Throws (via httpClient's
 * handleResponse) with a 409 status when a generation is already running for this course. */
export async function applyProcessEngramFase1Updates(
  processDocumentId: string,
  updates: ApplyFase1UpdateItem[],
): Promise<{ UpdatedCount: number; PedagogyRunId?: string | null; IncludeKnowledgeGraphEntities?: boolean; IncludeKnowledgeGraphConnections?: boolean }> {
  return apiPost<{ UpdatedCount: number; PedagogyRunId?: string | null; IncludeKnowledgeGraphEntities?: boolean; IncludeKnowledgeGraphConnections?: boolean }>(
    `/process-documents/${processDocumentId}/studio-course/apply-fase1-updates`,
    { updates },
  );
}

/** A real image embedded in the source document for a process step — same shape the backend
 * projects from ProcessStep.StepImages (2026-11-18, so the reviewer can see exactly which image the
 * updated Engram would use before approving). */
export interface EngramUpdateImpactStepImageDto {
  SourcePage: number;
  ContentType: string;
  DataUrl: string;
}

/** One existing Engram (course section), classified against the CURRENT process version by the
 * 3-layer update-impact wizard (title match -> vector similarity -> LLM arbiter for ambiguous cases) —
 * mirrors GetProcessEngramUpdateImpactV2's sections[] shape. */
export interface EngramUpdateImpactSectionDto {
  SectionId: string;
  ChapterTitle: string;
  SubchapterTitle?: string | null;
  Capability?: string | null;
  PedagogyStatus: string;
  Classification: 'unchanged' | 'modified' | 'removed';
  ClassificationSource: 'rule' | 'llm' | 'rule-fallback' | 'rule-stepnumber' | 'rule-stepnumber+llm';
  Similarity: number;
  BestMatchTitle?: string | null;
  BestMatchKind?: 'chapter' | 'step' | null;
  Reason?: string | null;
  /** Verbatim text this Engram currently has (what the learner sees today). */
  OldText?: string | null;
  /** Text the Engram would get after applying this update — null when Classification is "removed". */
  NewText?: string | null;
  /** Real images the updated Engram would use, if the matched new content has any. */
  NewStepImages?: EngramUpdateImpactStepImageDto[];
}

/** A candidate extracted from the CURRENT process structure with no decent existing-Engram match —
 * genuinely new content that will need a brand-new Engram in Fase 2. */
export interface EngramUpdateImpactNewCandidateDto {
  Kind: 'chapter' | 'step';
  ChapterId: string;
  StepId?: string | null;
  Title: string;
  Classification: 'new';
  BestExistingSimilarity: number;
  NewText?: string | null;
  NewStepImages?: EngramUpdateImpactStepImageDto[];
}

/** Mirrors GetProcessEngramUpdateImpactV2's response shape — Fase 1 of the Engram-update wizard: a
 * read-only, vector+LLM based preview of exactly which Engrams changed, were removed, or are missing,
 * with no destructive changes applied yet. */
export interface ProcessEngramUpdateImpactV2Dto {
  OldVersion?: string | null;
  NewVersion?: string | null;
  Sections: EngramUpdateImpactSectionDto[];
  NewCandidates: EngramUpdateImpactNewCandidateDto[];
  UnchangedCount: number;
  ModifiedCount: number;
  RemovedCount: number;
  NewCount: number;
  LlmReviewedCount: number;
}

export async function getProcessEngramUpdateImpactV2(
  processDocumentId: string,
  forceLlmSectionIds?: string[],
): Promise<ProcessEngramUpdateImpactV2Dto> {
  const query = forceLlmSectionIds?.length
    ? `?forceLlmSectionIds=${encodeURIComponent(forceLlmSectionIds.join(','))}`
    : '';
  return apiGet<ProcessEngramUpdateImpactV2Dto>(`/process-documents/${processDocumentId}/studio-course/update-impact-v2${query}`);
}

/** Builds a link to the process document's original/enriched source PDF
 * (always the LATEST version on file — see GetProcessDocumentEnrichedPdf's
 * own doc comment) so a Studio course page can offer "View original PDF". */
export function getProcessDocumentPdfUrl(processDocumentId: string, tenantId: string): string {
  return apiImageUrl(`/process-documents/${processDocumentId}/enriched-pdf?organizationId=${encodeURIComponent(tenantId)}`);
}
