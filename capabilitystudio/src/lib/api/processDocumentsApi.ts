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
