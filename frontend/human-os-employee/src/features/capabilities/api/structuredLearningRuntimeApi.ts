import { apiGet, apiPost, apiDelete, API_BASE_URL } from './httpClient';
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
  WebSearchCitations?: string[] | null;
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
  /** True when this course was generated from a video (Engrams/Video pipeline)
   * rather than a PDF/process document (see GetStudentStructuredLearningDocumentsFunction). */
  isVideoSourced?: boolean;
}

export interface StructuredLearningCourseUsageSummary {
  StructuredLearningDocumentId: string;
  EngramsCount: number;
  ChaptersCount: number;
  FactsCount: number;
  EngramUsage: Array<{
    StructuredLearningDocumentSectionId: string;
    ChapterTitle: string;
    SubchapterTitle: string;
    SortOrder: number;
    SessionsCount: number;
    TextCalls: number;
    VoiceSessions: number;
    TextToSpeechCalls: number;
    TextInputTokens: number;
    CachedTextInputTokens: number;
    TextOutputTokens: number;
    AudioInputTokens: number;
    CachedAudioInputTokens: number;
    AudioOutputTokens: number;
    VoiceContextTextInputTokens: number;
    VoiceContextTextOutputTokens: number;
    AudioCharacters: number;
    VoiceDurationSeconds: number;
    EstimatedCostUsd: number;
  }>;
  UsageTotals: {
    SessionsCount: number;
    TextCalls: number;
    VoiceSessions: number;
    TextToSpeechCalls: number;
    TextInputTokens: number;
    CachedTextInputTokens: number;
    TextOutputTokens: number;
    AudioInputTokens: number;
    CachedAudioInputTokens: number;
    AudioOutputTokens: number;
    VoiceContextTextInputTokens: number;
    VoiceContextTextOutputTokens: number;
    AudioCharacters: number;
    VoiceDurationSeconds: number;
    EstimatedCostUsd: number;
  };
}

export function getStructuredLearningCourseUsageSummary(
  documentId: string
): Promise<StructuredLearningCourseUsageSummary> {
  return rGet<StructuredLearningCourseUsageSummary>(
    `/studio/structured-learning/${documentId}/summary`
  );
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

export interface StructuredLearningTextProfessorUsage {
  StructuredLearningDocumentSectionId: string;
  SessionCount: number;
  TurnCount: number;
  TeachingTurnCount: number;
  DeepDiveTurnCount: number;
  ModelsUsed: string[];
  InputTokens: number;
  CachedInputTokens: number;
  BillableInputTokens: number;
  OutputTokens: number;
  VisibleOutputTokens: number;
  InternalOutputTokens: number;
  InputCostUsd: number;
  CachedInputCostUsd: number;
  OutputCostUsd: number;
  TotalCostUsd: number;
  VoiceSessionCount: number;
  TeachingVoiceSessionCount: number;
  DeepDiveVoiceSessionCount: number;
  VoiceSessionsWithDetailedTokens: number;
  VoiceDurationSeconds: number;
  VoiceModel: string;
  TranscriptionModel: string;
  AudioInputTokens: number;
  CachedAudioInputTokens: number;
  AudioOutputTokens: number;
  TextInputTokens: number;
  CachedTextInputTokens: number;
  TextOutputTokens: number;
  RealtimeModelCostUsd: number;
  WhisperCostUsd: number;
  TotalVoiceCostUsd: number;
  PracticeCaseCount: number;
  PracticeAttemptCount: number;
  PracticeImageCount: number;
  GrandTotalCostUsd: number;
  PracticePhases: Array<{
    Phase: string;
    Count: number;
    InputTokens: number;
    CachedInputTokens: number;
    OutputTokens: number;
    VoiceDurationSeconds: number;
    ImagesGenerated: number;
    EstimatedCostUsd: number;
  }>;
  ModuleUsage: Array<{
    StepType: string;
    TextCalls: number;
    VoiceSessions: number;
    TextToSpeechCalls: number;
    ImagesGenerated: number;
    PracticeCases: number;
    PracticeAttempts: number;
    InputTokens: number;
    CachedInputTokens: number;
    OutputTokens: number;
    VisibleOutputTokens: number;
    InternalOutputTokens: number;
    AudioCharacters: number;
    DurationSeconds: number;
    EstimatedCostUsd: number;
    EstimatedCostUsd: number;
    Calls: Array<{
      CreatedDate: string;
      SessionId?: string | null;
      Channel: string;
      ModelName: string;
      InputTokens: number;
      CachedInputTokens: number;
      OutputTokens: number;
      VisibleOutputTokens: number;
      InternalOutputTokens: number;
      DurationSeconds: number;
      QuestionText?: string | null;
      ResponseText?: string | null;
    }>;
  }>;
}

export function getStructuredLearningTextProfessorUsage(
  sectionId: string
): Promise<StructuredLearningTextProfessorUsage> {
  return rGet<StructuredLearningTextProfessorUsage>(
    `/structured-learning/sections/${sectionId}/text-professor-usage`
  );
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

// ==================== Entity glossary ("¿Qué estás aprendiendo?", 2026-11-28) ====================
// On-demand term definitions for the Learn/Real experience — reuses the same entities already
// loaded via getStructuredLearningDocumentEntities. The backend returns the entity's cached
// Description immediately if present; otherwise it generates one, persists it (tenant-wide,
// reused by every Engram afterward), and returns it.

export interface GetOrGenerateStructuredLearningEntityDefinitionResponse {
  EntityId: string;
  Definition: string;
  WasGenerated: boolean;
  Citations: string[];
}

export function getOrGenerateStructuredLearningEntityDefinition(
  entityId: string,
  sectionId: string,
  useWebSearch: boolean
): Promise<GetOrGenerateStructuredLearningEntityDefinitionResponse> {
  return rPost<GetOrGenerateStructuredLearningEntityDefinitionResponse>(
    `/studio/structured-learning/entities/${entityId}/definition`,
    { sectionId, useWebSearch }
  );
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
  /** One sentence connecting the application to a real Active SMART Objective — empty
   *  when the student has no SMART objective on file (never invented, see backend agent). */
  SmartObjectiveConnection?: string;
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

/** Summary row of a past "In your role" case — every case ever generated is kept (never
 * overwritten), so students can review old cases without losing them (2026-11-24). */
export interface WorkplaceApplicationHistorySummary {
  HistoryId: string;
  AttemptNumber: number;
  ScenarioTitle: string;
  UserInstructions: string;
  CreatedDate: string;
}

export function listStructuredLearningWorkplaceApplicationHistory(
  sectionId: string,
  personId: string
): Promise<WorkplaceApplicationHistorySummary[]> {
  const query = new URLSearchParams({ personId });
  return rGet<WorkplaceApplicationHistorySummary[]>(
    `/studio/structured-learning/sections/${sectionId}/workplace-application/history?${query.toString()}`
  );
}

export function getStructuredLearningWorkplaceApplicationHistoryItem(
  sectionId: string,
  personId: string,
  historyId: string
): Promise<WorkplaceApplicationDto> {
  const query = new URLSearchParams({ personId });
  return rGet<WorkplaceApplicationDto>(
    `/studio/structured-learning/sections/${sectionId}/workplace-application/history/${historyId}?${query.toString()}`
  );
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
  languageCode?: string,
  engramSessionId?: string
): Promise<WorkplaceMentorChatResponse> {
  return rPost<WorkplaceMentorChatResponse>(
    `/studio/structured-learning/sections/${sectionId}/workplace-application/chat`,
    {
      personId: personId || null,
      message,
      sessionId: sessionId || null,
      languageCode: languageCode || null,
      engramSessionId: engramSessionId || null,
    }
  );
}

// ==================== Workplace Application Practice ("Practice My Workplace Application") ====================
// Practice with AI feedback — NOT a formal assessment, NOT mastery. Builds on the already-generated
// Workplace Scenario above; this feature does not generate a new scenario of its own.

export type WorkplacePracticeCriterionStatus =
  | 'Demonstrated'
  | 'PartiallyDemonstrated'
  | 'NotDemonstrated'
  | 'InsufficientEvidence';

/** How this practice case was generated (2026-11-24): WorkplaceArtifact uses the learner's "In Your Role"
 *  scenario; CommunicationScenario is an AI-invented situation for foundational/conceptual Engrams with no
 *  natural workplace artifact; UserDefined comes from the learner's own "Create your own scenario" input. */
export type WorkplacePracticeMode = 'WorkplaceArtifact' | 'CommunicationScenario' | 'UserDefined';

export interface WorkplacePracticeCriterion {
  CriterionId: string;
  Name: string;
  Description: string;
  WhatToLookFor: string;
  IsCritical: boolean;
  SourceReference: string;
}

export interface WorkplacePracticeDto {
  PracticeId: string;
  SectionId: string;
  PersonId: string;
  PracticeTitle: string;
  Instructions: string;
  ExpectedArtifact: string;
  EvidenceModality: string;
  Criteria: WorkplacePracticeCriterion[];
  Constraints: string[];
  CompletionGuidance: string;
  CriteriaVersion: number;
  PracticeMode: WorkplacePracticeMode;
  VisualAidCaption: string;
  VisualAidImageUrl: string;
  CreatedDate: string;
}

/** Summary row of a past practice case — every case ever generated is kept (never overwritten),
 *  so students can review old cases without losing them (2026-11-24). */
export interface WorkplacePracticeHistorySummary {
  PracticeId: string;
  PracticeTitle: string;
  CreatedDate: string;
  AttemptCount: number;
  PracticeMode: WorkplacePracticeMode;
}

export interface WorkplacePracticeCriterionResult {
  CriterionId: string;
  Status: WorkplacePracticeCriterionStatus;
  /** 1-10 learning-feedback score for this criterion (2026-11-24). */
  Score: number;
  Observation: string;
  EvidenceExcerpt: string;
  ImprovementFeedback: string;
  Confidence: string;
}

export interface WorkplacePracticeAttemptDto {
  AttemptId: string;
  PracticeId: string;
  AttemptNumber: number;
  SubmittedEvidenceText: string;
  CriteriaResults: WorkplacePracticeCriterionResult[];
  OverallFeedback: string;
  Strengths: string[];
  ImprovementAreas: string[];
  SuggestedNextAttempt: string;
  RequiresHumanReview: boolean;
  HumanReviewReason?: string | null;
  SubmittedAt: string;
}

/** Thrown when the Workplace Scenario ("In Your Role") was never generated for this section/person —
 *  the practice cannot be built without it as grounding. */
export class WorkplacePracticeScenarioRequiredError extends Error {
  constructor() {
    super('WorkplaceScenarioNotGenerated');
    this.name = 'WorkplacePracticeScenarioRequiredError';
  }
}

/** Idempotent: returns the existing practice for this section/person if one was already generated,
 *  otherwise generates a new one from the existing Workplace Scenario. */
export async function getOrCreateStructuredLearningWorkplacePractice(
  sectionId: string,
  personId: string,
  evidenceModality?: 'Text' | 'Code' | 'Voice' | 'Audio' | 'Video',
  forceNewCase?: boolean,
  userScenarioContext?: string
): Promise<WorkplacePracticeDto> {
  const query = new URLSearchParams({ personId });
  if (evidenceModality) query.set('evidenceModality', evidenceModality);
  if (forceNewCase) query.set('forceNewCase', 'true');
  if (userScenarioContext) query.set('userScenarioContext', userScenarioContext);
  const response = await fetch(
    `${API_BASE_URL}/studio/structured-learning/sections/${sectionId}/workplace-application/practice?${query.toString()}`,
    { headers: { Accept: 'application/json', ...getIdentityHeaders() } }
  );

  if (!response.ok) {
    let errorBody: { error?: string; message?: string } | null = null;
    try { errorBody = await response.json(); } catch { /* not JSON */ }
    if (response.status === 404 && errorBody?.error === 'WorkplaceScenarioNotGenerated') {
      throw new WorkplacePracticeScenarioRequiredError();
    }
    throw new Error(errorBody?.message ?? `Request failed with status ${response.status}`);
  }

  return toPascalCaseDeep(await response.json()) as WorkplacePracticeDto;
}

export function submitStructuredLearningWorkplacePracticeAttempt(
  practiceId: string,
  personId: string,
  evidenceText: string
): Promise<WorkplacePracticeAttemptDto> {
  return rPost<WorkplacePracticeAttemptDto>(
    `/studio/structured-learning/workplace-application/practice/${practiceId}/attempts`,
    { personId, evidenceText }
  );
}

export interface WorkplacePracticeVoiceSessionDto {
  ClientSecret: string;
  RealtimeCallsUrl: string;
  Model: string;
  Voice: string;
  ExpiresAtUnixSeconds: number;
  /** Full system instructions minted for this call — re-sent via `session.update` after each
   *  learner turn to keep the model from drifting out of its counterpart role (2026-11-24). */
  Instructions?: string;
}

/** Mints an ephemeral Azure OpenAI Realtime session scoped to this Practice (Voice/Audio modality
 *  only). The client negotiates WebRTC directly against RealtimeCallsUrl using ClientSecret. */
export function requestStructuredLearningWorkplacePracticeVoiceSession(
  practiceId: string,
  personId: string
): Promise<WorkplacePracticeVoiceSessionDto> {
  return rPost<WorkplacePracticeVoiceSessionDto>(
    `/studio/structured-learning/workplace-application/practice/${practiceId}/voice-session`,
    { personId }
  );
}

export function negotiateStructuredLearningWorkplacePracticeVoiceSdp(
  practiceId: string,
  personId: string,
  clientSecret: string,
  sdp: string
): Promise<{ Sdp: string; CallId?: string | null }> {
  return rPost<{ Sdp: string; CallId?: string | null }>(
    `/studio/structured-learning/workplace-application/practice/${practiceId}/voice-session/sdp`,
    { personId, clientSecret, sdp }
  );
}

export function reportStructuredLearningWorkplacePracticeVoiceUsage(
  practiceId: string,
  personId: string,
  durationSeconds: number,
  voiceCallId?: string
): Promise<unknown> {
  return rPost(
    `/studio/structured-learning/workplace-application/practice/${practiceId}/voice-usage`,
    { personId, durationSeconds, voiceCallId }
  );
}

export function listStructuredLearningWorkplacePracticeAttempts(
  practiceId: string,
  personId: string
): Promise<WorkplacePracticeAttemptDto[]> {
  return rGet<WorkplacePracticeAttemptDto[]>(
    `/studio/structured-learning/workplace-application/practice/${practiceId}/attempts?personId=${personId}`
  );
}

export interface WorkplacePracticeImprovedDraftDto {
  ImprovedDraftText: string;
  ChangesMade: string[];
}

/** "Improve with AI" (2026-11-24) — rewrites the person's LAST attempt into a stronger, editable
 *  draft using that attempt's own feedback. Never auto-submitted. */
export function improveStructuredLearningWorkplacePracticeAttempt(
  practiceId: string,
  personId: string
): Promise<WorkplacePracticeImprovedDraftDto> {
  return rPost<WorkplacePracticeImprovedDraftDto>(
    `/studio/structured-learning/workplace-application/practice/${practiceId}/improve`,
    { personId }
  );
}

export function listStructuredLearningWorkplacePracticeHistory(
  sectionId: string,
  personId: string
): Promise<WorkplacePracticeHistorySummary[]> {
  return rGet<WorkplacePracticeHistorySummary[]>(
    `/studio/structured-learning/sections/${sectionId}/workplace-application/practice/history?personId=${personId}`
  );
}

export function getStructuredLearningWorkplacePracticeHistoryItem(
  sectionId: string,
  personId: string,
  practiceId: string
): Promise<WorkplacePracticeDto> {
  return rGet<WorkplacePracticeDto>(
    `/studio/structured-learning/sections/${sectionId}/workplace-application/practice/history/${practiceId}?personId=${personId}`
  );
}

/** Deletes one past practice case and all of its attempts (2026-11-25). */
export function deleteStructuredLearningWorkplacePracticeHistoryItem(
  sectionId: string,
  personId: string,
  practiceId: string
): Promise<void> {
  return apiDelete(
    `/studio/structured-learning/sections/${sectionId}/workplace-application/practice/history/${practiceId}?personId=${personId}`
  );
}

/** Deletes one individual attempt within a practice case (2026-11-25) — the case and its other
 *  attempts are kept. */
export function deleteStructuredLearningWorkplacePracticeAttempt(
  practiceId: string,
  personId: string,
  attemptId: string
): Promise<void> {
  return apiDelete(
    `/studio/structured-learning/workplace-application/practice/${practiceId}/attempts/${attemptId}?personId=${personId}`
  );
}
