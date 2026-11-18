import { apiGet, apiPost, API_BASE_URL } from './httpClient';
import { getIdentityHeaders } from '@/auth';
import type { GamificationRewardBundleDto } from '../../gamification/types';

/**
 * Real per-student Structured Learning runtime client —
 * mirrors capabilitystudio/src/lib/api/structuredLearningApi.ts's DTOs,
 * appending the real signed-in student's personId as a query param
 * so answers and progress are saved under their own identity.
 */

function toPascalCaseDeep(value: unknown): unknown {
  if (Array.isArray(value)) {
    return value.map(toPascalCaseDeep);
  }
  if (value !== null && typeof value === 'object') {
    const result: Record<string, unknown> = {};
    for (const [key, val] of Object.entries(value as Record<string, unknown>)) {
      const pascalKey = key.length > 0 ? key[0].toUpperCase() + key.slice(1) : key;
      result[pascalKey] = toPascalCaseDeep(val);
    }
    return result;
  }
  return value;
}

async function rGet<T>(path: string): Promise<T> {
  const data = await apiGet<unknown>(path);
  return toPascalCaseDeep(data) as T;
}

async function rPost<T>(path: string, body?: unknown): Promise<T> {
  const data = await apiPost<unknown>(path, body);
  return toPascalCaseDeep(data) as T;
}

export interface StructuredLearningStepDetail {
  StructuredLearningSectionStepId: string;
  StepType: string;
  SortOrder: number;
  Content: string;
  StepDataJson: string | null;
  TimelineJson?: string | null;
  VideoWizardStateJson?: string | null;
}

export interface StructuredLearningSectionVideo {
  IllustrationId: string;
  Purpose: string;
  CreatedDate: string;
  Prompt: string;
  ImageModel: string;
  IsPublished: boolean;
}

export function listStructuredLearningSectionVideos(sectionId: string): Promise<StructuredLearningSectionVideo[]> {
  return rGet<StructuredLearningSectionVideo[]>(`/studio/structured-learning/sections/${sectionId}/videos`);
}

export interface StructuredLearningSectionDetail {
  StructuredLearningDocumentSectionId: string;
  SortOrder: number;
  ChapterTitle: string;
  SubchapterTitle: string;
  Text?: string;
  KnowledgeGraphRootEntityName?: string | null;
  EstimatedMinutesToComplete?: number;
  Steps: StructuredLearningStepDetail[];
  /** Real images extracted from the section's source material, shown
   * separately from the AI-generated step illustration (ported from
   * capabilitystudio's equivalent field, 2026-11-13). */
  SourceIllustrations?: StructuredLearningSourceIllustration[];
}

export interface StructuredLearningSourceIllustration {
  StructuredLearningIllustrationId: string;
  Caption?: string | null;
  VideoTimestampSeconds?: number | null;
  IsExplainedByAi?: boolean;
  AiExplanationText?: string | null;
  HasExplanationAudio?: boolean;
  AiExplanationCitations?: string[];
}

export interface StructuredLearningDocumentDetail {
  StructuredLearningDocumentId: string;
  DocumentName: string;
  ExecutiveSummary?: string | null;
  /** Azure AI Video Indexer id of the source video this course was
   * generated from (via Engrams) — null for PDF/process-document courses.
   * Non-null => render the video's ExecutiveSummary prominently and show
   * the per-scene image gallery in the Teaching step. */
  SourceVideoId?: string | null;
  AssessmentQuestionType: string;
  Sections: StructuredLearningSectionDetail[];
  ShowQaProfessorStep: boolean;
  ShowDeepDiveAgentChat: boolean;
  EnableQaProfessorVoice: boolean;
  EnableDeepDiveAgentVoice: boolean;
  IncludeWorkplaceApplicationStep: boolean;
}

export interface StructuredLearningDocumentSummary {
  structuredLearningDocumentId: string;
  documentName: string;
  executiveSummary?: string | null;
  sectionCount: number;
  createdDate: string;
  coverIllustrationId?: string | null;
  category?: string | null;
  targetSkill?: string | null;
  /** "es"/"en" — see StructuredLearningLanguageHeuristic (server-side). */
  language?: string;
}

export function getStructuredLearningDocuments(): Promise<StructuredLearningDocumentSummary[]> {
  return apiGet<StructuredLearningDocumentSummary[]>('/catalog/structured-learning');
}

export interface StructuredLearningSectionSummaryDto {
  StructuredLearningDocumentSectionId: string;
  StructuredLearningDocumentId: string;
  DocumentName?: string | null;
  SectionTitle?: string | null;
  ChapterTitle?: string | null;
  Capability?: string | null;
  AttemptCount: number;
  FirstCompletedDate?: string | null;
  LastCompletedDate?: string | null;
  FinalScore?: number | null;
  Memory?: {
    RecallPercent: number;
    MemoryState: 'Strong' | 'Fading' | 'AlmostForgotten' | string;
    ReviewCount: number;
    LastReviewDate?: string | null;
    IsAutomatic: boolean;
    ReviewsUntilAutomatic: number;
    NextReviewDate?: string | null;
  } | null;
  Reward?: {
    PointsAwarded: number;
    WasSurprise: boolean;
    SurpriseType: 'NONE' | 'BONUS' | 'DOUBLE' | 'JACKPOT' | string;
    PointsBase: number;
    DifficultyMultiplier: number;
    MemoryEffortMultiplier: number;
    SurpriseMultiplier: number;
    EarnedAt?: string | null;
  } | null;
  Impact?: {
    Score: number;
    Tier: 'Critical' | 'Important' | 'Foundational' | 'Refresher' | string;
    PrimarySignal?: string | null;
    Reason?: string | null;
  } | null;
}

export function getStructuredLearningSectionSummary(
  sectionId: string,
  personId?: string
): Promise<StructuredLearningSectionSummaryDto> {
  const query = personId ? `?personId=${encodeURIComponent(personId)}` : '';
  return rGet<StructuredLearningSectionSummaryDto>(
    `/studio/structured-learning/sections/${sectionId}/summary${query}`
  );
}

export function getStructuredLearningDocument(documentId: string): Promise<StructuredLearningDocumentDetail> {
  return rGet<StructuredLearningDocumentDetail>(`/studio/structured-learning/${documentId}`);
}

// ==================== "Ask about this image" per-illustration Q&A ====================
// Ported from capabilitystudio's postStructuredLearningImageQaChat — focused
// Q&A scoped to ONE attached source image's own AI explanation + citations,
// with the full Engram text as secondary context, server-side.

export interface ImageQaChatHistoryEntry {
  Role: 'Student' | 'Professor';
  Text: string;
}

export interface PostStructuredLearningImageQaChatResponse {
  Message: string;
}

export function postStructuredLearningImageQaChat(
  structuredLearningIllustrationId: string,
  message: string,
  history: ImageQaChatHistoryEntry[],
  personId?: string
): Promise<PostStructuredLearningImageQaChatResponse> {
  return rPost<PostStructuredLearningImageQaChatResponse>(
    `/structured-learning/illustrations/${structuredLearningIllustrationId}/qa-chat`,
    { personId: personId || null, message, history }
  );
}

// ==================== Hypothesis pre-check answers ====================

export interface StructuredLearningHypothesisResponseDto {
  QuestionIndex: number;
  SelectedOptionIndex: number;
  IsCorrect: boolean | null;
}

export function getStructuredLearningHypothesisResponses(
  sectionId: string,
  personId: string
): Promise<StructuredLearningHypothesisResponseDto[]> {
  return rGet<StructuredLearningHypothesisResponseDto[]>(
    `/studio/structured-learning/sections/${sectionId}/hypothesis/responses?personId=${personId}`
  );
}

export function submitStructuredLearningHypothesisResponses(
  sectionId: string,
  personId: string,
  answers: { questionIndex: number; selectedOptionIndex: number }[]
): Promise<StructuredLearningHypothesisResponseDto[]> {
  return rPost<StructuredLearningHypothesisResponseDto[]>(
    `/studio/structured-learning/sections/${sectionId}/hypothesis/responses?personId=${personId}`,
    { answers: answers.map((a) => ({ QuestionIndex: a.questionIndex, SelectedOptionIndex: a.selectedOptionIndex })) }
  );
}

// ==================== Real-time Recall ====================

export interface SubmitStructuredLearningRecallAttemptResult {
  Started: boolean;
  NextQuestion: string;
  Score: number | null;
  AttemptsUsedForItem: number;
  ItemsMastered: number;
  ItemsRequired: number;
  MasteredThisAttempt: boolean;
  Complete: boolean;
  ItemFailed: boolean;
}

export function getStructuredLearningRecallState(
  sectionId: string,
  personId: string,
  engramSessionId?: string
): Promise<SubmitStructuredLearningRecallAttemptResult> {
  const qs = engramSessionId ? `&engramSessionId=${engramSessionId}` : '';
  return rGet<SubmitStructuredLearningRecallAttemptResult>(
    `/studio/structured-learning/sections/${sectionId}/recall/state?personId=${personId}${qs}`
  );
}

export function submitStructuredLearningRecallAttempt(
  sectionId: string,
  personId: string,
  studentResponse?: string,
  engramSessionId?: string
): Promise<SubmitStructuredLearningRecallAttemptResult> {
  const qs = engramSessionId ? `&engramSessionId=${engramSessionId}` : '';
  return rPost<SubmitStructuredLearningRecallAttemptResult>(
    `/studio/structured-learning/sections/${sectionId}/recall/attempt?personId=${personId}${qs}`,
    { studentResponse: studentResponse ?? null }
  );
}

// ==================== Real-time Deep Dive ====================

export interface StructuredLearningDeepDiveStateResult {
  NextQuestion: string;
  CardIndex: number;
  TotalCards: number;
  Complete: boolean;
}

export function getStructuredLearningDeepDiveState(sectionId: string): Promise<StructuredLearningDeepDiveStateResult> {
  return rGet<StructuredLearningDeepDiveStateResult>(`/studio/structured-learning/sections/${sectionId}/deepdive/state`);
}

export interface SubmitStructuredLearningDeepDiveAttemptResult {
  Message: string;
  CardIndex: number;
  TotalCards: number;
  Mastered: boolean;
  NextCardIndex: number;
  Complete: boolean;
}

export function submitStructuredLearningDeepDiveAttempt(
  sectionId: string,
  studentResponse: string,
  tutorPromptShown?: string
): Promise<SubmitStructuredLearningDeepDiveAttemptResult> {
  return rPost<SubmitStructuredLearningDeepDiveAttemptResult>(`/studio/structured-learning/sections/${sectionId}/deepdive/attempt`, {
    studentResponse,
    tutorPromptShown: tutorPromptShown ?? null,
  });
}

// ==================== Real-time Assessment ====================

export interface StructuredLearningAssessmentQuestion {
  StructuredLearningAssessmentQuestionAttemptId: string;
  QuestionIndex: number;
  QuestionText: string;
  Options?: string[] | null;
}

export interface StructuredLearningAssessmentRoundState {
  StructuredLearningAssessmentRoundId: string;
  RoundNumber: number;
  Status: 'InProgress' | 'Passed' | 'Failed';
  FinalScore: number | null;
  TotalQuestions: number;
  /** Set only once the round is Passed/Failed. */
  CompletedDate?: string | null;
  CurrentQuestion: StructuredLearningAssessmentQuestion | null;
}

export function startStructuredLearningAssessmentRound(
  sectionId: string,
  personId: string,
  engramSessionId?: string
): Promise<StructuredLearningAssessmentRoundState> {
  const qs = engramSessionId ? `&engramSessionId=${engramSessionId}` : '';
  return rPost<StructuredLearningAssessmentRoundState>(
    `/studio/structured-learning/sections/${sectionId}/assessment/start-round?personId=${personId}${qs}`
  );
}

export function getActiveStructuredLearningAssessmentRound(
  sectionId: string,
  personId: string
): Promise<StructuredLearningAssessmentRoundState | null> {
  return rGet<StructuredLearningAssessmentRoundState | null>(
    `/studio/structured-learning/sections/${sectionId}/assessment/active-round?personId=${personId}`
  );
}

export interface StructuredLearningAssessmentAnswerGrade {
  Correctness: 'Pending' | 'Correct' | 'PartiallyCorrect' | 'Incorrect';
  Score: number;
  Feedback: string;
}

export interface SubmitStructuredLearningAssessmentAnswerResult {
  Grade: StructuredLearningAssessmentAnswerGrade;
  RoundComplete: boolean;
  Passed: boolean | null;
  FinalScore: number | null;
  NextQuestion: StructuredLearningAssessmentQuestion | null;
  NewRoundNumber: number | null;
  NewStructuredLearningAssessmentRoundId: string | null;
  Gamification?: GamificationRewardBundleDto | null;
  gamification?: GamificationRewardBundleDto | null;
}

export function submitStructuredLearningAssessmentAnswer(
  questionAttemptId: string,
  studentAnswer: string,
  engramSessionId?: string
): Promise<SubmitStructuredLearningAssessmentAnswerResult> {
  return rPost<SubmitStructuredLearningAssessmentAnswerResult>(
    `/studio/structured-learning/assessment/questions/${questionAttemptId}/answer`,
    { studentAnswer, engramSessionId }
  );
}

// ==================== Knowledge Graph & Entities ====================

export interface StructuredLearningEntityOccurrence {
  EngramId: string;
  SourceText: string;
}

export interface StructuredLearningDocumentEntity {
  EntityId: string;
  CanonicalName: string;
  EntityType: string;
  Description: string | null;
  OntologicalClass: string | null;
  Aliases: string[];
  Occurrences: StructuredLearningEntityOccurrence[];
}

export function getStructuredLearningDocumentEntities(documentId: string): Promise<StructuredLearningDocumentEntity[]> {
  return rGet<StructuredLearningDocumentEntity[]>(`/studio/structured-learning/${documentId}/entities`);
}

export type StructuredLearningConnectionCategory = 'Sequence' | 'Requires' | 'PartOf' | 'IsRoleOf' | 'Generic';

export interface StructuredLearningConnection {
  ConnectionId: string;
  SourceEntityId: string;
  SourceEntityName: string;
  TargetEntityId: string;
  TargetEntityName: string;
  RelationshipCategory: StructuredLearningConnectionCategory;
  RelationshipLabel: string;
  Evidence: string | null;
  SourceSectionId: string | null;
  EpistemicStatus: 'explicit' | 'inferred' | 'referenced' | 'attributed' | 'hypothetical';
  Confidence: number | null;
}

export function getStructuredLearningDocumentConnections(documentId: string): Promise<StructuredLearningConnection[]> {
  return rGet<StructuredLearningConnection[]>(`/studio/structured-learning/${documentId}/connections`);
}

export interface StructuredLearningKnowledgeFactPath {
  ConnectionId: string;
  StepOrder: number;
  SourceEntityId: string;
  SourceEntityName: string;
  RelationshipCategory: string;
  RelationshipLabel: string;
  TargetEntityId: string;
  TargetEntityName: string;
  Evidence: string | null;
  EpistemicStatus: string;
  Confidence: number | null;
}

export interface StructuredLearningKnowledgeFact {
  KnowledgeFactId: string;
  Statement: string;
  FactType: string;
  Importance: string;
  DerivationType: string;
  EpistemicStatus: string;
  Confidence: number;
  GraphPath: StructuredLearningKnowledgeFactPath[];
}

export interface StructuredLearningKnowledgeFactsResponse {
  EngramId: string;
  TotalFacts: number;
  CoreFacts: number;
  SupportingFacts: number;
  AtomicFacts: number;
  CompositeFacts: number;
  KnowledgeFacts: StructuredLearningKnowledgeFact[];
}

export function getStructuredLearningKnowledgeFacts(sectionId: string): Promise<StructuredLearningKnowledgeFactsResponse> {
  return rGet<StructuredLearningKnowledgeFactsResponse>(`/studio/structured-learning/sections/${sectionId}/knowledge-facts`);
}

export interface GenerateStructuredLearningKnowledgeFactsResponse {
  EngramId: string;
  KnowledgeFactsCreated: number;
  MissingGraphFactsCount: number;
}

export function generateStructuredLearningKnowledgeFacts(sectionId: string): Promise<GenerateStructuredLearningKnowledgeFactsResponse> {
  return rPost<GenerateStructuredLearningKnowledgeFactsResponse>(`/studio/structured-learning/sections/${sectionId}/knowledge-facts/generate`, {});
}

export interface GenerateStructuredLearningConnectionsResponse {
  SectionId: string;
  ConnectionsCreated: number;
}

export function generateStructuredLearningConnections(sectionId: string): Promise<GenerateStructuredLearningConnectionsResponse> {
  return rPost<GenerateStructuredLearningConnectionsResponse>(`/studio/structured-learning/sections/${sectionId}/knowledge-graph/generate`, {});
}

// ==================== Workplace Application (Production / "In your role") ====================

export interface WorkplaceWorkedExample {
  Title: string;
  Situation: string;
  InputsAndAssumptions: string;
  Steps: string[];
  Artifact: string;
  ArtifactLanguage: string;
  ExpectedResult: string;
  Validation: string;
}

export interface WorkplaceApplicationDto {
  SectionId: string;
  PersonId: string;
  StudentName: string;
  RoleTitle: string;
  Tools: string[];
  TargetObjective?: string | null;
  ScenarioTitle: string;
  ScenarioText: string;
  PracticalActions: string[];
  AudioUrl: string;
  LanguageCode: string;
  WhyThisMatters?: string;
  UserInstructions: string;
  WorkedExamples: WorkplaceWorkedExample[];
  KnowledgeConnections?: string[];
}

export function generateStructuredLearningWorkplaceApplication(
  sectionId: string,
  userInstructions: string,
  personId?: string,
  languageCode?: string,
  engramSessionId?: string
): Promise<WorkplaceApplicationDto> {
  return rPost<WorkplaceApplicationDto>(
    `/studio/structured-learning/sections/${sectionId}/workplace-application`,
    { personId, userInstructions, languageCode, engramSessionId }
  );
}

export async function getStructuredLearningWorkplaceApplication(
  sectionId: string,
  personId?: string,
  languageCode?: string,
  force = false,
  engramSessionId?: string
): Promise<WorkplaceApplicationDto | null> {
  const query = new URLSearchParams();
  if (personId) query.set('personId', personId);
  if (languageCode) query.set('languageCode', languageCode);
  if (force) query.set('force', 'true');
  if (engramSessionId) query.set('engramSessionId', engramSessionId);
  const qs = query.toString() ? `?${query.toString()}` : '';
  const response = await fetch(`${API_BASE_URL}/studio/structured-learning/sections/${sectionId}/workplace-application${qs}`, {
    headers: { Accept: 'application/json', ...getIdentityHeaders() },
  });

  if (!response.ok) {
    let errorBody: { error?: string; message?: string } | null = null;
    try { errorBody = await response.json(); } catch { /* not JSON */ }
    if (response.status === 404 && errorBody?.error === 'WorkplaceApplicationNotGenerated') return null;
    throw new Error(errorBody?.message ?? `Request failed with status ${response.status}`);
  }

  const text = await response.text();
  if (!text.trim()) return null;
  return toPascalCaseDeep(JSON.parse(text)) as WorkplaceApplicationDto;
}

export interface WorkplaceMentorChatResponse {
  Reply: string;
  SessionId: string;
}

export function postStructuredLearningWorkplaceChat(
  sectionId: string,
  message: string,
  sessionId?: string,
  personId?: string,
  languageCode?: string
): Promise<WorkplaceMentorChatResponse> {
  return rPost<WorkplaceMentorChatResponse>(
    `/studio/structured-learning/sections/${sectionId}/workplace-application/chat`,
    {
      personId: personId || null,
      message,
      sessionId: sessionId || null,
      languageCode: languageCode || null,
    }
  );
}
