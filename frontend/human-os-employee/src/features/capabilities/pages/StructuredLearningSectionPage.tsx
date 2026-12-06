import { useCallback, useEffect, useMemo, useRef, useState, type ReactNode } from 'react';
import { Link, useNavigate, useParams } from 'react-router';
import {
  ArrowLeft,
  Check,
  Lightbulb,
  BookOpenText,
  Layers,
  Brain,
  ClipboardCheck,
  CheckCircle2,
  Loader2,
  Send,
  X,
  Video,
  Flame,
  Zap,
  RefreshCw,
  Target,
  Info,
  Sparkles,
  Download,
  Headphones,
  Volume2,
  Bot,
  Lock,
  MessageSquareText,
  ArrowRight,
  PlayCircle,
  Camera,
  Play,
  Pause,
  Dumbbell,
  Globe,
  ChevronDown,
  ChevronUp,
} from 'lucide-react';
import { useAuth } from '@/auth/AuthContext';
import { useI18n } from '@/features/capabilities/i18n/useI18n';
import {
  getStructuredLearningDocument,
  getStructuredLearningHypothesisResponses,
  submitStructuredLearningHypothesisResponses,
  submitStructuredLearningRecallAttempt,
  getStructuredLearningRecallState,
  startStructuredLearningAssessmentRound,
  getActiveStructuredLearningAssessmentRound,
  submitStructuredLearningAssessmentAnswer,
  listStructuredLearningSectionVideos,
  getStructuredLearningSectionSummary,
  getStructuredLearningTextProfessorUsage,
  type StructuredLearningDocumentDetail,
  type StructuredLearningStepDetail,
  type StructuredLearningAssessmentRoundState,
  type StructuredLearningSectionVideo,
  type StructuredLearningSourceIllustration,
  type StructuredLearningTextProfessorUsage,
} from '../api/structuredLearningRuntimeApi';
import {
  getEngramImpactScores,
  getLearnerProfile,
  type EngramImpactScoreDto,
  type LearnerProfileSummaryDto,
} from '../api/engramImpactApi';
import { apiImageUrl } from '../api/httpClient';
import {
  startStructuredLearningCourseSession,
} from '../api/runtimeSessionApi';
import { formatStructuredLearningLocalTime } from '../utils/structuredLearningDateTime';
import { useStructuredLearningStepTiming } from '../hooks/useStructuredLearningStepTiming';
import VoiceTutorAgent from '../components/VoiceTutorAgent';
import ProfessorTextChat from '../components/ProfessorTextChat';
import TeachingQaModal from '../components/TeachingQaModal';
import ImageQaModal from '../components/ImageQaModal';
import KnowledgeGraphSection from '../components/KnowledgeGraphSection';
import { EntityGlossaryModal } from '../components/EntityGlossaryModal';
import { KeyIdeasModal } from '../components/KeyIdeasModal';
import { WorkplaceApplicationStep } from '../components/WorkplaceApplicationPanel';
import { WorkplacePracticeStep } from '../components/WorkplacePracticePanel';
import { useCourseFocusModeStore } from '@/store/useCourseFocusModeStore';
import { RewardCelebration } from '@/features/gamification/components/RewardCelebration';
import { ReflectionPause } from '@/features/gamification/components/ReflectionPause';
import type { GamificationRewardBundleDto } from '@/features/gamification/types';

// DeepDive was replaced by ApplyYourKnowledge (2026-11-30) — removed from the
// visible order but its render branch/component (DeepDiveQuiz) is kept as-is
// (not deleted) per product decision, in case any legacy section still has a
// DeepDive step row.
const STEP_ORDER = ['Hypothesis', 'Teaching', 'ApplyYourKnowledge', 'DeepDive', 'Production', 'Recall', 'Assessment', 'Practice'];
const GATED_STEP_TYPES = new Set(['ApplyYourKnowledge', 'DeepDive', 'Recall', 'Assessment']);
const RECALL_MAX_ATTEMPTS = 3;

const STEP_META: Record<string, { labelEn: string; labelEs: string; Icon: typeof Lightbulb }> = {
  Hypothesis: { labelEn: 'Before you start', labelEs: 'Antes de iniciar', Icon: Lightbulb },
  Teaching: { labelEn: 'Learn', labelEs: 'Enseñanza', Icon: BookOpenText },
  ApplyYourKnowledge: { labelEn: 'Apply Your Knowledge', labelEs: 'Aplica tu conocimiento', Icon: Target },
  DeepDive: { labelEn: 'Deep dive', labelEs: 'Profundización', Icon: Layers },
  Production: { labelEn: 'In your role', labelEs: 'En tu puesto', Icon: Sparkles },
  Recall: { labelEn: 'Recall', labelEs: 'Evocación', Icon: Brain },
  Assessment: { labelEn: 'Assessment', labelEs: 'Evaluación', Icon: ClipboardCheck },
  Practice: { labelEn: 'Practice', labelEs: 'Practicar', Icon: Dumbbell },
};

type HypothesisQuestion = {
  question: string;
  options: string[];
  correctIndex: number | null;
};

/** Minimal play/pause + progress bar for a source image's own explanation audio
 * (mirrors Studio's attached-images gallery CompactAudioPlayer). */
function CompactAudioPlayer({ src, className }: { src: string; className?: string }) {
  const audioRef = useRef<HTMLAudioElement | null>(null);
  const [isPlaying, setIsPlaying] = useState(false);
  const [progress, setProgress] = useState(0);

  return (
    <div className={`flex items-center gap-2 ${className ?? ''}`}>
      <audio
        ref={audioRef}
        src={src}
        preload="none"
        onEnded={() => {
          setIsPlaying(false);
          setProgress(0);
        }}
        onTimeUpdate={(e) => {
          const el = e.currentTarget;
          if (el.duration > 0) setProgress(el.currentTime / el.duration);
        }}
        className="hidden"
      />
      <button
        type="button"
        onClick={() => {
          const el = audioRef.current;
          if (!el) return;
          if (isPlaying) {
            el.pause();
            setIsPlaying(false);
          } else {
            void el.play();
            setIsPlaying(true);
          }
        }}
        className="flex h-5 w-5 flex-shrink-0 items-center justify-center rounded-full bg-emerald-500/30 text-emerald-200 hover:bg-emerald-500/50"
      >
        {isPlaying ? <Pause className="h-2.5 w-2.5" /> : <Play className="h-2.5 w-2.5 translate-x-px" />}
      </button>
      <div className="h-1 flex-1 overflow-hidden rounded-full bg-emerald-900/40">
        <div className="h-full bg-emerald-400" style={{ width: `${Math.round(progress * 100)}%` }} />
      </div>
    </div>
  );
}

function parseHypothesisQuestions(step: StructuredLearningStepDetail): HypothesisQuestion[] | null {
  if (!step || !step.StepDataJson) return null;

  try {
    const parsed = JSON.parse(step.StepDataJson) as unknown;
    const questionList = Array.isArray(parsed)
      ? parsed
      : Array.isArray((parsed as { questions?: unknown })?.questions)
        ? (parsed as { questions: unknown[] }).questions
        : Array.isArray((parsed as { Questions?: unknown })?.Questions)
          ? (parsed as { Questions: unknown[] }).Questions
          : null;

    if (!questionList) return null;

    const normalized = questionList
      .map((item) => {
        const q = item as Record<string, unknown>;
        const question =
          typeof q.question === 'string'
            ? q.question
            : typeof q.Question === 'string'
              ? q.Question
              : typeof q.prompt === 'string'
                ? q.prompt
                : typeof q.Prompt === 'string'
                  ? q.Prompt
                  : '';
        const optionList = Array.isArray(q.options)
          ? q.options
          : Array.isArray(q.Options)
            ? q.Options
            : Array.isArray(q.choices)
              ? q.choices
              : Array.isArray(q.Choices)
                ? q.Choices
                : [];
        const options = optionList
          .map((option) => (typeof option === 'string' ? option : String(option ?? '').trim()))
          .filter((option) => option.length > 0);
        const correctIndex =
          typeof q.correctIndex === 'number'
            ? q.correctIndex
            : typeof q.CorrectIndex === 'number'
              ? q.CorrectIndex
              : typeof q.correctAnswerIndex === 'number'
                ? q.correctAnswerIndex
                : typeof q.CorrectAnswerIndex === 'number'
                  ? q.CorrectAnswerIndex
                  : null;

        if (!question.trim() || options.length === 0) return null;

        return {
          question: question.trim(),
          options,
          correctIndex: correctIndex != null && correctIndex >= 0 && correctIndex < options.length ? correctIndex : null,
        };
      })
      .filter((question): question is HypothesisQuestion => question !== null);

    return normalized.length > 0 ? normalized : null;
  } catch {
    return null;
  }
}

function HypothesisQuestionCard({
  sectionId,
  personId,
  step,
  isEn,
}: {
  sectionId: string;
  personId: string;
  step: StructuredLearningStepDetail;
  isEn: boolean;
}) {
  const questions = parseHypothesisQuestions(step);
  const [selectedAnswers, setSelectedAnswers] = useState<Record<number, number>>({});
  const [submitted, setSubmitted] = useState(false);
  const [saving, setSaving] = useState(false);
  const [loadingSavedResponses, setLoadingSavedResponses] = useState(true);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    if (!step.StructuredLearningSectionStepId || !personId) {
      setLoadingSavedResponses(false);
      return;
    }
    setLoadingSavedResponses(true);
    setError(null);
    getStructuredLearningHypothesisResponses(sectionId, personId)
      .then((saved) => {
        if (saved.length === 0) return;
        const restored = saved.reduce<Record<number, number>>((acc, r) => {
          acc[r.QuestionIndex] = r.SelectedOptionIndex;
          return acc;
        }, {});
        setSelectedAnswers(restored);
        setSubmitted(true);
      })
      .catch((err) => {
        setError(
          err instanceof Error
            ? err.message
            : (isEn ? 'Could not restore your saved responses.' : 'No pudimos recuperar tus respuestas guardadas.')
        );
      })
      .finally(() => setLoadingSavedResponses(false));
  }, [isEn, sectionId, personId, step.StructuredLearningSectionStepId]);

  if (!questions || questions.length === 0) return null;

  const answeredCount = Object.keys(selectedAnswers).length;
  const isComplete = questions.length > 0 && answeredCount === questions.length && questions.every((_, index) => selectedAnswers[index] !== undefined);

  async function handleSave() {
    setSaving(true);
    setError(null);
    try {
      await submitStructuredLearningHypothesisResponses(
        sectionId,
        personId,
        Object.entries(selectedAnswers).map(([questionIndex, selectedOptionIndex]) => ({
          questionIndex: Number(questionIndex),
          selectedOptionIndex,
        }))
      );
      setSubmitted(true);
    } catch (err) {
      setError(err instanceof Error ? err.message : String(err));
    } finally {
      setSaving(false);
    }
  }

  return (
    <div className="mt-4 space-y-4 rounded-2xl border border-indigo-200 bg-indigo-50/40 dark:border-indigo-500/20 dark:bg-indigo-500/[0.04] p-4">
      <p className="text-[10px] font-bold uppercase tracking-[0.2em] text-indigo-700 dark:text-indigo-300">
        {isEn ? 'Before we start' : 'Antes de comenzar'}
      </p>

      {loadingSavedResponses ? (
        <div className="flex items-center gap-2 rounded-xl border border-slate-200 bg-white p-3 text-sm text-slate-600 dark:border-white/10 dark:bg-slate-950/20 dark:text-slate-300">
          <Loader2 className="h-4 w-4 animate-spin" />
          {isEn ? 'Loading your saved responses…' : 'Cargando tus respuestas guardadas…'}
        </div>
      ) : submitted ? (
        <div className="space-y-3">
          <div className="rounded-xl border border-emerald-200 bg-emerald-50 p-3 text-sm font-medium text-emerald-900 dark:border-emerald-500/20 dark:bg-emerald-500/10 dark:text-emerald-100">
            {isEn ? 'Your saved responses' : 'Tus respuestas guardadas'}
          </div>
          {questions.map((question, index) => {
            const selectedIndex = selectedAnswers[index];
            const selectedOption = selectedIndex !== undefined ? question.options[selectedIndex] : null;
            return (
              <div key={`${question.question}-answer-${index}`} className="rounded-xl border border-slate-200 bg-white p-3 dark:border-white/10 dark:bg-slate-950/20">
                <p className="text-sm font-semibold text-slate-900 dark:text-white">
                  {index + 1}. {question.question}
                </p>
                <p className="mt-2 flex items-center gap-2 text-sm text-indigo-700 dark:text-indigo-300">
                  <span className="flex h-6 w-6 shrink-0 items-center justify-center rounded-full bg-indigo-600 text-xs font-bold text-white dark:bg-indigo-500/20 dark:text-indigo-100">
                    {selectedIndex !== undefined ? String.fromCharCode(65 + selectedIndex) : '?'}
                  </span>
                  <span>{selectedOption ?? (isEn ? 'No answer recorded' : 'Sin respuesta registrada')}</span>
                  <span className="ml-auto text-xs font-semibold uppercase tracking-wide text-emerald-700 dark:text-emerald-300">
                    {isEn ? 'Saved' : 'Guardada'}
                  </span>
                </p>
              </div>
            );
          })}
        </div>
      ) : (
        <div className="space-y-4">
          {error && <p className="text-sm text-red-600 dark:text-red-300">{error}</p>}
          {questions.map((question, index) => {
            const selectedIndex = selectedAnswers[index];

            return (
              <div key={`${question.question}-${index}`} className="rounded-xl border border-slate-200 bg-white p-3 dark:border-white/10 dark:bg-slate-950/20">
                <p className="text-sm font-semibold text-slate-900 dark:text-white">
                  {index + 1}. {question.question}
                </p>
                <div className="mt-3 space-y-2">
                  {question.options.map((option, optionIndex) => {
                    const isSelected = selectedIndex === optionIndex;

                    return (
                      <button
                        key={`${question.question}-${optionIndex}`}
                        type="button"
                        onClick={() => setSelectedAnswers((previous) => ({ ...previous, [index]: optionIndex }))}
                        className={`flex w-full items-center gap-3 rounded-xl border px-3.5 py-2.5 text-left text-sm transition ${
                          isSelected
                            ? 'border-indigo-500 bg-indigo-50 font-semibold text-indigo-950 dark:border-indigo-500/50 dark:bg-indigo-500/10 dark:text-white'
                            : 'border-slate-200 bg-white text-slate-700 hover:border-slate-300 hover:bg-slate-50 dark:border-white/10 dark:bg-white/[0.02] dark:text-slate-200 dark:hover:border-white/20 dark:hover:bg-white/[0.04]'
                        }`}
                      >
                        <span
                          className={`flex h-6 w-6 items-center justify-center rounded-full text-xs font-bold ${
                            isSelected ? 'bg-indigo-600 text-white dark:bg-indigo-500/20 dark:text-indigo-100' : 'bg-slate-100 text-slate-700 dark:bg-white/5 dark:text-slate-300'
                          }`}
                        >
                          {String.fromCharCode(65 + optionIndex)}
                        </span>
                        <span className="flex-1">{option}</span>
                      </button>
                    );
                  })}
                </div>
              </div>
            );
          })}

          <div className="flex items-center justify-between gap-3 rounded-xl border border-slate-200 bg-slate-50 p-3 dark:border-white/10 dark:bg-white/[0.02]">
            <p className="text-xs font-medium text-slate-600 dark:text-slate-300">
              {answeredCount}/{questions.length} {isEn ? 'answered' : 'respondidas'}
            </p>
            <button
              type="button"
              disabled={!isComplete || saving}
              onClick={handleSave}
              className="inline-flex items-center justify-center rounded-xl bg-gradient-to-r from-indigo-600 to-purple-600 px-4 py-2 text-xs font-bold text-white shadow-md shadow-indigo-500/20 transition hover:brightness-110 disabled:cursor-not-allowed disabled:opacity-40"
            >
              {saving ? (isEn ? 'Saving…' : 'Guardando…') : (isEn ? 'Save responses' : 'Guardar respuestas')}
            </button>
          </div>
        </div>
      )}
    </div>
  );
}

export default function StructuredLearningSectionPage() {
  const navigate = useNavigate();
  const { documentId, sectionId } = useParams<{ documentId: string; sectionId: string }>();
  const { user } = useAuth();
  const { language } = useI18n();
  const isEn = language === 'en';
  const personId = user?.personId ?? '';

  // Course focus mode (2026-10-02) — same guard as StructuredLearningCoursePage,
  // enabled here too in case the student lands directly on an engram.
  const enterFocusMode = useCourseFocusModeStore((state) => state.enter);
  useEffect(() => {
    enterFocusMode();
  }, [enterFocusMode]);

  const [document, setDocument] = useState<StructuredLearningDocumentDetail | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [stepIndex, setStepIndex] = useState(0);
  const [maxReachedIndex, setMaxReachedIndex] = useState(0);
  // Already-completed (Assessment previously Passed) sections open in a free-review
  // mode: every step is browsable immediately, no re-answering required.
  const [isSectionCompleted, setIsSectionCompleted] = useState(false);
  const [showKnowledgeGraph, setShowKnowledgeGraph] = useState(false);
  const [knowledgeGraphInitialView, setKnowledgeGraphInitialView] = useState<'graph' | 'facts'>('graph');
  const [showEntityGlossary, setShowEntityGlossary] = useState(false);
  const [showKeyIdeas, setShowKeyIdeas] = useState(false);
  const [showTextProfessorUsage, setShowTextProfessorUsage] = useState(false);
  const [textProfessorUsage, setTextProfessorUsage] = useState<StructuredLearningTextProfessorUsage | null>(null);
  const [textProfessorUsageLoading, setTextProfessorUsageLoading] = useState(false);
  const [textProfessorUsageError, setTextProfessorUsageError] = useState<string | null>(null);

  // Engram Impact Score & Learner Profile state
  const [impactScores, setImpactScores] = useState<EngramImpactScoreDto[] | null>(null);
  const [learnerProfile, setLearnerProfile] = useState<LearnerProfileSummaryDto | null>(null);
  const [showScoreModal, setShowScoreModal] = useState(false);

  const loadTextProfessorUsage = useCallback(async () => {
    if (!sectionId) return;
    setShowTextProfessorUsage(true);
    setTextProfessorUsageLoading(true);
    setTextProfessorUsageError(null);
    try {
      setTextProfessorUsage(await getStructuredLearningTextProfessorUsage(sectionId));
    } catch (err) {
      setTextProfessorUsageError(err instanceof Error ? err.message : String(err));
    } finally {
      setTextProfessorUsageLoading(false);
    }
  }, [sectionId]);

  useEffect(() => {
    if (!documentId) return;
    getStructuredLearningDocument(documentId)
      .then(setDocument)
      .catch((err) => setError(err instanceof Error ? err.message : String(err)));
  }, [documentId]);

  useEffect(() => {
    if (!documentId) return;
    getEngramImpactScores(documentId, personId)
      .then(setImpactScores)
      .catch((err) => console.error('Failed to load engram impact scores on section page:', err));
  }, [documentId, personId]);

  useEffect(() => {
    getLearnerProfile(personId)
      .then(setLearnerProfile)
      .catch((err) => console.warn('Could not load learner profile summary:', err));
  }, [personId]);

  useEffect(() => {
    setStepIndex(0);
    setMaxReachedIndex(0);
    setIsSectionCompleted(false);
  }, [sectionId]);

  // The course session starts only after this section has a learning step.
  const [engramSessionId, setEngramSessionId] = useState<string | undefined>(undefined);
  const [engramSessionStartedDate, setEngramSessionStartedDate] = useState<string | undefined>(undefined);
  const [sessionDocumentId, setSessionDocumentId] = useState<string | undefined>(undefined);

  useEffect(() => {
    if (!sectionId || !personId) return;
    getStructuredLearningSectionSummary(sectionId, personId)
      .then((summary) => setIsSectionCompleted((summary.AttemptCount ?? 0) > 0))
      .catch(() => setIsSectionCompleted(false));
  }, [sectionId, personId]);

  const sections = document?.Sections ?? [];
  const currentIndex = sections.findIndex((s) => s.StructuredLearningDocumentSectionId === sectionId);
  const currentSection = currentIndex >= 0 ? sections[currentIndex] : null;
  const previousSection = currentIndex > 0 ? sections[currentIndex - 1] : null;
  const nextSection = currentIndex >= 0 && currentIndex < sections.length - 1 ? sections[currentIndex + 1] : null;

  const currentEngramScore = useMemo(() => {
    if (!impactScores || !sectionId) return null;
    return impactScores.find((s) => s.engramId.toLowerCase() === sectionId.toLowerCase()) ?? null;
  }, [impactScores, sectionId]);

  const courseLanguage: 'es' | 'en' = useMemo(() => {
    const configs = [
      currentSection?.Steps?.find((s) => s.StepType === 'Teaching')?.StepDataJson,
      document?.ExecutiveSummary,
    ];
    for (const json of configs) {
      if (json) {
        try {
          const parsed = JSON.parse(json);
          const l = parsed.LanguageCode || parsed.languageCode;
          if (l) return String(l).toLowerCase().startsWith('es') ? 'es' : 'en';
        } catch { }
      }
    }
    const sample = `${currentSection?.SubchapterTitle ?? ''} ${currentSection?.ChapterTitle ?? ''} ${currentSection?.Text ?? ''} ${document?.DocumentName ?? ''}`.toLowerCase();
    const spanishWords = [' el ', ' la ', ' de ', ' que ', ' los ', ' las ', ' para ', ' con ', ' es ', ' en ', ' del ', ' por '];
    const englishWords = [' the ', ' and ', ' you ', ' is ', ' to ', ' your ', ' with ', ' that ', ' this '];
    const spHits = spanishWords.filter((w) => sample.includes(w)).length;
    const enHits = englishWords.filter((w) => sample.includes(w)).length;
    if (spHits > enHits) return 'es';
    if (enHits > spHits) return 'en';
    return isEn ? 'en' : 'es';
  }, [currentSection, document, isEn]);

  const steps = useMemo(() => {
    // DeepDive was replaced by ApplyYourKnowledge (2026-11-30) — hidden from
    // students here (filtered out), though its render branch/component
    // (DeepDiveQuiz) is kept in the codebase per the "hide, don't delete" rule.
    const sorted = [...(currentSection?.Steps ?? [])]
      .filter((s) => s.StepType !== 'DeepDive')
      .sort((a, b) => STEP_ORDER.indexOf(a.StepType) - STEP_ORDER.indexOf(b.StepType));
    // Virtual 'ApplyYourKnowledge' step (2026-11-30) — shown even for Engrams
    // generated BEFORE this feature existed (no backing step row yet), to
    // stay identical to Studio's step bar. Renders an empty state until the
    // professor generates cards for it in Studio. Inserted right after
    // Teaching (where DeepDive used to sit).
    if (!sorted.some((s) => s.StepType === 'ApplyYourKnowledge')) {
      const teachingIdx = sorted.findIndex((s) => s.StepType === 'Teaching');
      sorted.splice(teachingIdx >= 0 ? teachingIdx + 1 : sorted.length, 0, {
        StructuredLearningSectionStepId: `${currentSection?.StructuredLearningDocumentSectionId ?? sectionId}-apply-your-knowledge-virtual`,
        StepType: 'ApplyYourKnowledge',
        SortOrder: teachingIdx >= 0 ? teachingIdx + 1 : sorted.length,
        Content: '',
        StepDataJson: null,
        IsHumanApproved: true,
        HumanApprovedAtUtc: null,
      } as (typeof sorted)[number]);
    }
    // Virtual 'Practice' step (Practice My Workplace Application, 2026-11-23)
    // — appended after Assessment, only once the real Assessment step exists
    // and the designer enabled the Workplace Application feature. It has no
    // backend-persisted row; WorkplacePracticeStep fetches/creates its own
    // data lazily from sectionId.
    if (
      document?.IncludeWorkplaceApplicationStep !== false &&
      sorted.some((s) => s.StepType === 'Assessment')
    ) {
      sorted.push({
        StructuredLearningSectionStepId: `${currentSection?.StructuredLearningDocumentSectionId ?? sectionId}-practice-virtual`,
        StepType: 'Practice',
        SortOrder: sorted.length,
        Content: '',
        StepDataJson: null,
        IsHumanApproved: true,
        HumanApprovedAtUtc: null,
      } as (typeof sorted)[number]);
    }
    return sorted;
  }, [currentSection, document?.IncludeWorkplaceApplicationStep, sectionId]);
  const currentStep = steps[stepIndex] ?? null;
  const hasLearningStep = currentStep !== null;
  const isFirstStep = stepIndex === 0;
  const isLastStep = stepIndex === steps.length - 1;

  useEffect(() => {
    if (!documentId || !hasLearningStep) return;
    const storageKey = `structuredLearningCourseSession:${documentId}`;
    const cached = sessionStorage.getItem(storageKey);
    const cachedSession = cached
      ? JSON.parse(cached) as { EngramSessionId: string; StartedDate: string; StartedAtLocal?: string }
      : null;
    if (cachedSession?.StartedAtLocal) {
      setEngramSessionId(cachedSession.EngramSessionId);
      setEngramSessionStartedDate(cachedSession.StartedAtLocal);
      setSessionDocumentId(documentId);
      return;
    }

    if (cached) sessionStorage.removeItem(storageKey);
    let cancelled = false;
    startStructuredLearningCourseSession(documentId, personId || undefined)
      .then((res) => {
        const activeSession = { ...res, StartedAtLocal: new Date().toISOString() };
        sessionStorage.setItem(storageKey, JSON.stringify(activeSession));
        if (cancelled) return;
        setEngramSessionId(res.EngramSessionId);
        setEngramSessionStartedDate(activeSession.StartedAtLocal);
        setSessionDocumentId(documentId);
      })
      .catch((err) => console.warn('Could not start course session:', err));

    return () => { cancelled = true; };
  }, [documentId, hasLearningStep, personId]);

  useStructuredLearningStepTiming(sessionDocumentId === documentId ? engramSessionId : undefined, sectionId, currentStep?.StepType);

  useEffect(() => {
    if (!currentStep) return;
    // An ApplyYourKnowledge step with no cards yet (engram not regenerated
    // in Studio) has nothing for the student to complete — don't gate
    // navigation on it, same as any other non-gated step.
    const isEmptyApplyYourKnowledge = currentStep.StepType === 'ApplyYourKnowledge' && !currentStep.StepDataJson;
    if (!GATED_STEP_TYPES.has(currentStep.StepType) || isEmptyApplyYourKnowledge) {
      setMaxReachedIndex((m) => Math.max(m, stepIndex + 1));
    }
  }, [currentStep, stepIndex]);

  const handleStepComplete = useCallback(() => {
    setMaxReachedIndex((m) => Math.max(m, stepIndex + 1));
  }, [stepIndex]);

  // Recall regression (2026-10-06): when a student exhausts every attempt on
  // a Recall item without mastering it, the step must send them back to
  // Learn to review instead of pretending there's "a next question" that
  // doesn't exist. Re-locks Deep dive/Recall/Assessment until re-earned.
  const regressToTeaching = useCallback(() => {
    const teachingIndex = steps.findIndex((s) => s.StepType === 'Teaching');
    if (teachingIndex < 0) return;
    setStepIndex(teachingIndex);
    setMaxReachedIndex(teachingIndex);
  }, [steps]);

  const canAdvancePastCurrentStep = isSectionCompleted || stepIndex < maxReachedIndex;

  // Anti-cheat lock (2026-10-06): once a student has reached Recall, Learn
  // and Deep dive must stay locked for the rest of this section's active
  // attempt — otherwise they could flip back to re-read the material while
  // answering a Recall question that's supposed to test unaided memory.
  // Already-completed sections (free review mode) are exempt.
  const recallStepIndex = useMemo(() => steps.findIndex((s) => s.StepType === 'Recall'), [steps]);
  const isAntiCheatLocked = useCallback(
    (index: number) =>
      !isSectionCompleted && recallStepIndex >= 0 && maxReachedIndex >= recallStepIndex && index < recallStepIndex,
    [isSectionCompleted, recallStepIndex, maxReachedIndex]
  );

  function goToStep(index: number) {
    if (!isSectionCompleted && index > maxReachedIndex) return;
    if (isAntiCheatLocked(index)) return;
    setStepIndex(index);
  }

  function goPrevious() {
    if (!isFirstStep) {
      const prevIndex = stepIndex - 1;
      if (isAntiCheatLocked(prevIndex)) return;
      setStepIndex(prevIndex);
      return;
    }
    if (previousSection) {
      navigate(`/structured-learning/${documentId}/sections/${previousSection.StructuredLearningDocumentSectionId}`);
    }
  }

  function goNext(bypassGate = false) {
    if (!bypassGate && !canAdvancePastCurrentStep) return;
    if (!isLastStep) {
      setStepIndex((i) => i + 1);
      return;
    }
    if (nextSection) {
      navigate(`/structured-learning/${documentId}/sections/${nextSection.StructuredLearningDocumentSectionId}`);
    } else {
      navigate(`/structured-learning/${documentId}`);
    }
  }

  if (error) {
    return (
      <div className="mx-auto max-w-3xl px-6 py-16">
        <div className="rounded-2xl border border-red-500/20 bg-red-500/5 p-6 text-red-300">
          {error}
        </div>
      </div>
    );
  }

  if (!document) {
    return (
      <div className="flex min-h-[50vh] items-center justify-center">
        <div className="inline-block h-8 w-8 animate-spin rounded-full border-4 border-indigo-500 border-t-transparent" />
      </div>
    );
  }

  return (
    <div className="mx-auto max-w-5xl px-4 py-8 sm:px-6 lg:px-8">
      {showTextProfessorUsage && (
        <div
          className="fixed inset-0 z-[90] flex items-center justify-center bg-slate-950/75 p-4 backdrop-blur-sm"
          onClick={() => setShowTextProfessorUsage(false)}
        >
          <div
            className="max-h-[92vh] w-full max-w-5xl overflow-y-auto rounded-2xl border border-white/10 bg-white p-5 shadow-2xl dark:bg-slate-900"
            onClick={(event) => event.stopPropagation()}
          >
            <div className="flex items-start justify-between gap-4">
              <div>
                <p className="text-xs font-bold uppercase tracking-wider text-indigo-600 dark:text-indigo-400">
                  {isEn ? 'All sessions in this Engram' : 'Todas las sesiones de este Engram'}
                </p>
                <h2 className="mt-1 text-lg font-bold text-slate-900 dark:text-white">
                  {isEn ? 'AI usage and costs' : 'Uso y costos de IA'}
                </h2>
              </div>
              <button
                type="button"
                onClick={() => setShowTextProfessorUsage(false)}
                className="rounded-lg p-2 text-slate-500 hover:bg-slate-100 dark:hover:bg-white/10"
                aria-label={isEn ? 'Close' : 'Cerrar'}
              >
                <X className="h-4 w-4" />
              </button>
            </div>

            {textProfessorUsageLoading ? (
              <div className="flex items-center justify-center gap-2 py-10 text-sm text-slate-500 dark:text-slate-300">
                <Loader2 className="h-5 w-5 animate-spin" />
                {isEn ? 'Reading the complete usage log…' : 'Leyendo el log completo…'}
              </div>
            ) : textProfessorUsageError ? (
              <p className="mt-5 rounded-xl border border-red-200 bg-red-50 p-3 text-sm text-red-700 dark:border-red-500/20 dark:bg-red-500/10 dark:text-red-200">
                {textProfessorUsageError}
              </p>
            ) : textProfessorUsage ? (
              <div className="mt-5 space-y-4">
                <div className="grid gap-4 lg:grid-cols-2">
                  <section className="space-y-4 rounded-2xl border border-indigo-100 bg-indigo-50/30 p-4 dark:border-indigo-500/20 dark:bg-indigo-500/5">
                    <h3 className="text-base font-bold text-indigo-900 dark:text-indigo-100">
                      {isEn ? 'Text Professor usage' : 'Consumo del Profesor por texto'}
                    </h3>
                <div className="grid grid-cols-2 gap-3">
                  <div className="rounded-xl bg-slate-50 p-3 dark:bg-white/[0.04]">
                    <p className="text-xs text-slate-500 dark:text-slate-400">{isEn ? 'Sessions' : 'Sesiones'}</p>
                    <p className="text-xl font-bold text-slate-900 dark:text-white">{textProfessorUsage.SessionCount}</p>
                  </div>
                  <div className="rounded-xl bg-slate-50 p-3 dark:bg-white/[0.04]">
                    <p className="text-xs text-slate-500 dark:text-slate-400">{isEn ? 'Text questions' : 'Preguntas de texto'}</p>
                    <p className="text-xl font-bold text-slate-900 dark:text-white">{textProfessorUsage.TurnCount}</p>
                  </div>
                </div>
                <p className="text-xs font-medium text-indigo-700 dark:text-indigo-300">
                  {isEn
                    ? `Learn: ${textProfessorUsage.TeachingTurnCount} turns · Deep Dive: ${textProfessorUsage.DeepDiveTurnCount} turns`
                    : `Learn: ${textProfessorUsage.TeachingTurnCount} turnos · Deep Dive: ${textProfessorUsage.DeepDiveTurnCount} turnos`}
                </p>
                <div className="divide-y divide-slate-200 rounded-xl border border-slate-200 dark:divide-white/10 dark:border-white/10">
                  <div className="flex items-center justify-between gap-4 px-4 py-3 text-sm">
                    <span>{isEn ? 'Model used' : 'Modelo usado'}</span>
                    <span className="font-mono font-semibold text-right">
                      {textProfessorUsage.ModelsUsed.length > 0
                        ? textProfessorUsage.ModelsUsed.join(', ')
                        : (isEn ? 'Unknown' : 'Desconocido')}
                    </span>
                  </div>
                  <div className="flex items-center justify-between px-4 py-3 text-sm">
                    <span>{isEn ? 'Total input' : 'Entrada total'}</span>
                    <span className="font-mono font-semibold">{textProfessorUsage.InputTokens.toLocaleString()} tokens</span>
                  </div>
                  <div className="flex items-center justify-between px-4 py-3 text-sm">
                    <span>{isEn ? 'Cached input' : 'Entrada en caché'}</span>
                    <span className="font-mono font-semibold">{textProfessorUsage.CachedInputTokens.toLocaleString()} tokens</span>
                  </div>
                  <div className="flex items-center justify-between px-4 py-3 text-sm">
                    <span>{isEn ? 'Total output' : 'Salida total'}</span>
                    <span className="font-mono font-semibold">{textProfessorUsage.OutputTokens.toLocaleString()} tokens</span>
                  </div>
                  <div className="flex items-center justify-between px-4 py-3 text-sm">
                    <span>{isEn ? 'Input cost ($0.25/M)' : 'Costo input ($0.25/M)'}</span>
                    <span className="font-mono font-semibold">US${textProfessorUsage.InputCostUsd.toFixed(7)}</span>
                  </div>
                  <div className="flex items-center justify-between px-4 py-3 text-sm">
                    <span>{isEn ? 'Cached cost ($0.025/M)' : 'Costo caché ($0.025/M)'}</span>
                    <span className="font-mono font-semibold">US${textProfessorUsage.CachedInputCostUsd.toFixed(7)}</span>
                  </div>
                  <div className="flex items-center justify-between px-4 py-3 text-sm">
                    <span>{isEn ? 'Output cost ($2.00/M)' : 'Costo output ($2.00/M)'}</span>
                    <span className="font-mono font-semibold">US${textProfessorUsage.OutputCostUsd.toFixed(7)}</span>
                  </div>
                </div>
                <div className="flex items-center justify-between rounded-xl bg-indigo-600 px-4 py-4 text-white">
                  <span className="font-semibold">{isEn ? 'Total cost so far' : 'Costo total hasta ahora'}</span>
                  <span className="font-mono text-xl font-bold">US${textProfessorUsage.TotalCostUsd.toFixed(7)}</span>
                </div>
                  </section>
                  <section className="rounded-2xl border border-violet-200 bg-violet-50/30 p-4 dark:border-violet-500/20 dark:bg-violet-500/5">
                  <div className="flex items-center justify-between gap-3">
                    <h3 className="font-bold text-violet-900 dark:text-violet-100">
                      {isEn ? 'Voice Professor usage' : 'Consumo del Profesor por voz'}
                    </h3>
                    <span className="text-xs font-semibold text-violet-700 dark:text-violet-300">
                      {textProfessorUsage.VoiceSessionCount} {isEn ? 'sessions' : 'sesiones'} · {Math.floor(textProfessorUsage.VoiceDurationSeconds / 60)}m {textProfessorUsage.VoiceDurationSeconds % 60}s
                    </span>
                  </div>
                  <p className="mt-2 text-xs font-medium text-violet-700 dark:text-violet-300">
                    {isEn
                      ? `Learn: ${textProfessorUsage.TeachingVoiceSessionCount} sessions · Deep Dive: ${textProfessorUsage.DeepDiveVoiceSessionCount} sessions`
                      : `Learn: ${textProfessorUsage.TeachingVoiceSessionCount} sesiones · Deep Dive: ${textProfessorUsage.DeepDiveVoiceSessionCount} sesiones`}
                  </p>
                  {textProfessorUsage.VoiceSessionsWithDetailedTokens < textProfessorUsage.VoiceSessionCount && (
                    <p className="mt-2 rounded-lg border border-amber-200 bg-amber-50 px-3 py-2 text-xs text-amber-800 dark:border-amber-500/20 dark:bg-amber-500/10 dark:text-amber-200">
                      {isEn
                        ? `Detailed audio/text token split is available for ${textProfessorUsage.VoiceSessionsWithDetailedTokens} of ${textProfessorUsage.VoiceSessionCount} sessions. Older calls only contain combined totals.`
                        : `El detalle de tokens audio/texto está disponible para ${textProfessorUsage.VoiceSessionsWithDetailedTokens} de ${textProfessorUsage.VoiceSessionCount} sesiones. Las llamadas antiguas solo tienen totales combinados.`}
                    </p>
                  )}
                  <div className="mt-3 divide-y divide-violet-200 text-sm dark:divide-violet-500/20">
                    <div className="flex justify-between gap-4 py-2"><span>{isEn ? 'Realtime model' : 'Modelo realtime'}</span><span className="font-mono font-semibold">{textProfessorUsage.VoiceModel}</span></div>
                    <div className="flex justify-between gap-4 py-2"><span>Audio input tokens</span><span className="font-mono">{textProfessorUsage.AudioInputTokens.toLocaleString()}</span></div>
                    <div className="flex justify-between gap-4 py-2"><span>{isEn ? 'Cached audio input' : 'Audio input caché'}</span><span className="font-mono">{textProfessorUsage.CachedAudioInputTokens.toLocaleString()} · US$0.30/M</span></div>
                    <div className="flex justify-between gap-4 py-2"><span>Audio output tokens</span><span className="font-mono">{textProfessorUsage.AudioOutputTokens.toLocaleString()}</span></div>
                    <div className="flex justify-between gap-4 py-2"><span>Text input tokens</span><span className="font-mono">{textProfessorUsage.TextInputTokens.toLocaleString()}</span></div>
                    <div className="flex justify-between gap-4 py-2"><span>{isEn ? 'Cached text input' : 'Texto input caché'}</span><span className="font-mono">{textProfessorUsage.CachedTextInputTokens.toLocaleString()} · US$0.06/M</span></div>
                    <div className="flex justify-between gap-4 py-2"><span>Text output tokens</span><span className="font-mono">{textProfessorUsage.TextOutputTokens.toLocaleString()}</span></div>
                    <div className="flex justify-between gap-4 py-2"><span>{isEn ? 'Realtime model cost' : 'Costo modelo realtime'}</span><span className="font-mono font-semibold">US${textProfessorUsage.RealtimeModelCostUsd.toFixed(7)}</span></div>
                    <div className="flex justify-between gap-4 py-2"><span>{isEn ? 'Transcription model' : 'Modelo de transcripción'}</span><span className="font-mono">{textProfessorUsage.TranscriptionModel}</span></div>
                    <div className="flex justify-between gap-4 py-2"><span>{isEn ? 'Whisper cost' : 'Costo Whisper'}</span><span className="font-mono font-semibold">US${textProfessorUsage.WhisperCostUsd.toFixed(7)}</span></div>
                  </div>
                  <div className="mt-3 flex items-center justify-between rounded-lg bg-violet-600 px-3 py-3 text-white">
                    <span className="font-semibold">{isEn ? 'Total voice cost' : 'Costo total de voz'}</span>
                    <span className="font-mono text-lg font-bold">US${textProfessorUsage.TotalVoiceCostUsd.toFixed(7)}</span>
                  </div>
                  </section>
                </div>
                <section className="rounded-2xl border border-slate-200 p-4 dark:border-white/10">
                  <h3 className="text-base font-bold text-slate-900 dark:text-white">
                    {isEn ? 'Cost audit by learning submodule' : 'Auditoría de costo por submódulo'}
                  </h3>
                  <div className="mt-3 rounded-xl border border-indigo-200 bg-indigo-50/40 p-3 dark:border-indigo-500/20 dark:bg-indigo-500/5">
                    <h4 className="text-xs font-bold uppercase tracking-wide text-indigo-700 dark:text-indigo-200">
                      {isEn ? 'Practice cost by execution phase' : 'Costo de Practice por fase de ejecución'}
                    </h4>
                    <div className="mt-2 overflow-x-auto">
                      <table className="w-full min-w-[720px] text-left text-xs">
                        <thead className="text-slate-500 dark:text-slate-400">
                          <tr className="border-b border-slate-200 dark:border-white/10">
                            <th className="py-2 pr-3">{isEn ? 'Phase' : 'Fase'}</th>
                            <th className="py-2 pr-3">{isEn ? 'Events' : 'Eventos'}</th>
                            <th className="py-2 pr-3">Input</th>
                            <th className="py-2 pr-3">Cached</th>
                            <th className="py-2 pr-3">Output</th>
                            <th className="py-2 pr-3">{isEn ? 'Voice' : 'Voz'}</th>
                            <th className="py-2 pr-3">{isEn ? 'Images' : 'Imágenes'}</th>
                            <th className="py-2 text-right">{isEn ? 'Cost' : 'Costo'}</th>
                          </tr>
                        </thead>
                        <tbody>
                          {textProfessorUsage.PracticePhases.map((phase) => {
                            const labels: Record<string, string> = {
                              CreatePractice: isEn ? '1. Create Practice' : '1. Crear Practice',
                              RealtimeVoice: isEn ? '2. Realtime voice practice' : '2. Práctica de voz Realtime',
                              SubmitEvidence: isEn ? '3. Submit text/evidence' : '3. Enviar texto/evidencia',
                              GlobalFeedback: isEn ? '4. Global result grading' : '4. Calificación global del resultado',
                              ImproveDraft: isEn ? 'Improve with AI' : 'Mejorar con IA',
                            };
                            return (
                              <tr key={phase.Phase} className="border-b border-slate-100 last:border-0 dark:border-white/5">
                                <td className="py-2 pr-3 font-semibold">{labels[phase.Phase] ?? phase.Phase}</td>
                                <td className="py-2 pr-3 font-mono">{phase.Count}</td>
                                <td className="py-2 pr-3 font-mono">{phase.InputTokens.toLocaleString()}</td>
                                <td className="py-2 pr-3 font-mono">{phase.CachedInputTokens.toLocaleString()}</td>
                                <td className="py-2 pr-3 font-mono">{phase.OutputTokens.toLocaleString()}</td>
                                <td className="py-2 pr-3 font-mono">{phase.VoiceDurationSeconds}s</td>
                                <td className="py-2 pr-3 font-mono">{phase.ImagesGenerated}</td>
                                <td className="py-2 text-right font-mono font-semibold">US${phase.EstimatedCostUsd.toFixed(7)}</td>
                              </tr>
                            );
                          })}
                        </tbody>
                      </table>
                    </div>
                    <p className="mt-2 text-[11px] text-slate-500 dark:text-slate-400">
                      {isEn
                        ? 'Submitting evidence is a transport/persistence event with direct cost 0; the global grading call is billed separately.'
                        : 'Enviar evidencia es un evento de transporte/persistencia con costo directo 0; la llamada de calificación global se factura por separado.'}
                    </p>
                  </div>
                  <div className="mt-3 grid gap-2 rounded-xl border border-slate-200 bg-slate-50 p-3 text-xs leading-relaxed text-slate-600 dark:border-white/10 dark:bg-white/[0.03] dark:text-slate-300 sm:grid-cols-3">
                    <p>
                      <b>* {isEn ? 'Input' : 'Entrada'}:</b>{' '}
                      {isEn
                        ? 'All tokens sent to the model: instructions, lesson context, user text and conversation context.'
                        : 'Todos los tokens enviados al modelo: instrucciones, contexto de la lección, texto del usuario e historial.'}
                    </p>
                    <p>
                      <b>** {isEn ? 'Visible output' : 'Salida visible'}:</b>{' '}
                      {isEn
                        ? 'The answer, question or result actually shown to the user.'
                        : 'La respuesta, pregunta o resultado que realmente ve el usuario.'}
                    </p>
                    <p>
                      <b>*** {isEn ? 'Internal output' : 'Salida interna'}:</b>{' '}
                      {isEn
                        ? 'Hidden reasoning, JSON structure and model work required to produce the result. Azure bills it too.'
                        : 'Razonamiento oculto, estructura JSON y trabajo interno necesario para generar el resultado. Azure también lo cobra.'}
                    </p>
                  </div>
                  <div className="mt-3 overflow-x-auto">
                    <table className="w-full min-w-[920px] text-left text-xs">
                      <thead className="text-slate-500 dark:text-slate-400">
                        <tr className="border-b border-slate-200 dark:border-white/10">
                          <th className="py-2 pr-3">{isEn ? 'Submodule' : 'Submódulo'}</th>
                          <th className="py-2 pr-3">{isEn ? 'Text calls' : 'Llamadas texto'}</th>
                          <th className="py-2 pr-3">{isEn ? 'Voice sessions' : 'Sesiones voz'}</th>
                          <th className="py-2 pr-3">TTS</th>
                          <th className="py-2 pr-3">{isEn ? 'Practice cases' : 'Casos práctica'}</th>
                          <th className="py-2 pr-3">{isEn ? 'Attempts' : 'Intentos'}</th>
                          <th className="py-2 pr-3">{isEn ? 'Images' : 'Imágenes'}</th>
                          <th className="py-2 pr-3">* Input</th>
                          <th className="py-2 pr-3">Cached</th>
                          <th className="py-2 pr-3">Output</th>
                          <th className="py-2 pr-3">{isEn ? '** Visible output' : '** Salida visible'}</th>
                          <th className="py-2 pr-3">{isEn ? '*** Internal output' : '*** Salida interna'}</th>
                          <th className="py-2 text-right">{isEn ? 'Cost' : 'Costo'}</th>
                        </tr>
                      </thead>
                      <tbody>
                        {textProfessorUsage.ModuleUsage.map((row) => {
                          const label: Record<string, string> = {
                            Hypothesis: isEn ? 'Before you start' : 'Antes de iniciar',
                            Teaching: 'Learn',
                            DeepDive: 'Deep Dive',
                            Production: isEn ? 'Apply this lesson' : 'Aplícalo',
                            Recall: 'Recall',
                            Assessment: isEn ? 'Assessment' : 'Evaluación',
                            Practice: isEn ? 'Practice' : 'Práctica',
                            ImageQa: isEn ? 'Ask about image' : 'Pregunta por imagen',
                            AiAgentChat: isEn ? 'AI Agent chat' : 'Chat Agente IA',
                          };
                          return (
                            <tr key={row.StepType} className="border-b border-slate-100 last:border-0 dark:border-white/5">
                              <td className="py-2 pr-3 font-semibold">{label[row.StepType] ?? row.StepType}</td>
                              <td className="py-2 pr-3 font-mono">{row.TextCalls}</td>
                              <td className="py-2 pr-3 font-mono">{row.VoiceSessions}</td>
                              <td className="py-2 pr-3 font-mono">{row.TextToSpeechCalls}</td>
                              <td className="py-2 pr-3 font-mono">{row.PracticeCases}</td>
                              <td className="py-2 pr-3 font-mono">{row.PracticeAttempts}</td>
                              <td className="py-2 pr-3 font-mono">{row.ImagesGenerated}</td>
                              <td className="py-2 pr-3 font-mono">{row.InputTokens.toLocaleString()}</td>
                              <td className="py-2 pr-3 font-mono">{row.CachedInputTokens.toLocaleString()}</td>
                              <td className="py-2 pr-3 font-mono">{row.OutputTokens.toLocaleString()}</td>
                              <td className="py-2 pr-3 font-mono">{row.VisibleOutputTokens.toLocaleString()}</td>
                              <td className="py-2 pr-3 font-mono">{row.InternalOutputTokens.toLocaleString()}</td>
                              <td className="py-2 text-right font-mono font-semibold">US${row.EstimatedCostUsd.toFixed(7)}</td>
                            </tr>
                          );
                        })}
                      </tbody>
                    </table>
                  </div>
                  <div className="mt-4 space-y-2">
                    {textProfessorUsage.ModuleUsage.filter((row) => row.Calls.length > 0).map((row) => (
                      <details key={`${row.StepType}-calls`} className="rounded-xl border border-slate-200 p-3 dark:border-white/10">
                        <summary className="cursor-pointer text-xs font-bold text-slate-700 dark:text-slate-200">
                          {row.StepType}: {row.Calls.length} {isEn ? 'individual billable calls' : 'llamadas facturables individuales'}
                        </summary>
                        <div className="mt-3 space-y-3">
                          {row.Calls.map((call, index) => (
                            <div key={`${call.CreatedDate}-${index}`} className="rounded-lg bg-slate-50 p-3 dark:bg-white/[0.04]">
                              <div className="flex flex-wrap items-center justify-between gap-2 text-[11px]">
                                <span className="font-mono">{new Date(call.CreatedDate).toLocaleString(isEn ? 'en-US' : 'es-MX')}</span>
                                <span>{call.Channel} · {call.ModelName} · US${call.EstimatedCostUsd.toFixed(7)}</span>
                              </div>
                              <div className="mt-2 grid grid-cols-2 gap-x-4 gap-y-1 text-xs sm:grid-cols-3">
                                <span>Input: <b className="font-mono">{call.InputTokens.toLocaleString()}</b></span>
                                <span>Cached: <b className="font-mono">{call.CachedInputTokens.toLocaleString()}</b></span>
                                <span>Output: <b className="font-mono">{call.OutputTokens.toLocaleString()}</b></span>
                                <span>{isEn ? 'Visible' : 'Visible'}: <b className="font-mono">{call.VisibleOutputTokens.toLocaleString()}</b></span>
                                <span>{isEn ? 'Internal' : 'Interno'}: <b className="font-mono">{call.InternalOutputTokens.toLocaleString()}</b></span>
                                <span>{isEn ? 'Duration' : 'Duración'}: <b className="font-mono">{call.DurationSeconds}s</b></span>
                              </div>
                              {call.QuestionText && (
                                <details className="mt-2 text-xs">
                                  <summary className="cursor-pointer font-semibold">{isEn ? 'Prompt / user text' : 'Prompt / texto del usuario'}</summary>
                                  <pre className="mt-1 max-h-48 overflow-auto whitespace-pre-wrap rounded bg-white p-2 dark:bg-black/20">{call.QuestionText}</pre>
                                </details>
                              )}
                              {call.ResponseText && (
                                <details className="mt-2 text-xs">
                                  <summary className="cursor-pointer font-semibold">{isEn ? 'Agent response' : 'Respuesta del agente'}</summary>
                                  <pre className="mt-1 max-h-48 overflow-auto whitespace-pre-wrap rounded bg-white p-2 dark:bg-black/20">{call.ResponseText}</pre>
                                </details>
                              )}
                            </div>
                          ))}
                        </div>
                      </details>
                    ))}
                  </div>
                  <div className="mt-4 flex items-center justify-between rounded-xl bg-slate-900 px-4 py-4 text-white dark:bg-black">
                    <span className="font-bold">{isEn ? 'Grand total — all submodules' : 'Total general — todos los submódulos'}</span>
                    <span className="font-mono text-xl font-bold">US${textProfessorUsage.GrandTotalCostUsd.toFixed(7)}</span>
                  </div>
                </section>
                <p className="text-xs text-slate-500 dark:text-slate-400">
                  {isEn
                    ? 'Totals read every billable log row. Prompt/context tokens and model-internal reasoning are included in Azure totals; profit is not included.'
                    : 'Los totales leen cada registro facturable. Los tokens de prompt/contexto y el razonamiento interno del modelo están incluidos en los totales de Azure; no se incluye margen/profit.'}
                </p>
              </div>
            ) : null}
          </div>
        </div>
      )}

      {/* Persistent, well-sized session banner (2026-10-02) — shown inline
          in the page flow so the session id + real server-recorded time
          this engram was opened are always clearly visible. */}
      {engramSessionId && (
        <div className="flex flex-col items-center justify-center gap-3 rounded-2xl border border-indigo-200 bg-indigo-50/70 px-4 py-3 text-center dark:border-indigo-500/20 dark:bg-indigo-500/10">
          <div className="flex flex-wrap items-center justify-center gap-2">
            <PlayCircle className="h-4 w-4 text-indigo-600 dark:text-indigo-300" />
            <span className="text-sm font-semibold text-indigo-900 dark:text-indigo-100">
              {isEn ? 'Session' : 'Sesión'} <span className="font-mono">{engramSessionId.slice(0, 8)}</span>
            </span>
            {engramSessionStartedDate && (
              <span className="text-sm text-indigo-700 dark:text-indigo-300">
                · {isEn ? 'course started at' : 'curso inició a las'}{' '}
                {formatStructuredLearningLocalTime(engramSessionStartedDate, isEn ? 'en-US' : 'es-MX')}
              </span>
            )}
          </div>
          <button
            type="button"
            onClick={loadTextProfessorUsage}
            className="inline-flex w-full items-center justify-center gap-2 rounded-xl bg-violet-600 px-4 py-3 text-sm font-bold text-white shadow-md shadow-violet-500/20 transition hover:bg-violet-700 sm:w-auto"
          >
            <Bot className="h-4 w-4" />
            {isEn ? 'View AI usage and costs' : 'Ver uso y costos de IA'}
          </button>
        </div>
      )}

      <Link
        to={`/structured-learning/${documentId}`}
        className="mt-4 inline-flex items-center gap-1.5 text-sm font-medium text-slate-500 hover:text-slate-900 dark:text-slate-400 dark:hover:text-white transition"
      >
        <ArrowLeft className="h-4 w-4" /> {isEn ? 'Back to course map' : 'Volver al mapa del curso'}
      </Link>

      <div className="mt-4 text-center">
        <p className="text-xs font-bold uppercase tracking-wider text-indigo-600 dark:text-indigo-400">{currentSection?.ChapterTitle}</p>
        <h1 className="mt-1 text-2xl font-bold text-slate-900 dark:text-white">{currentSection?.SubchapterTitle}</h1>

        {/* Personalized Engram Impact Score & Details Button */}
        {currentEngramScore && (
          <div className="mt-3 flex flex-wrap items-center justify-center gap-2">
            <button
              type="button"
              onClick={() => setShowScoreModal(true)}
              className={`inline-flex items-center gap-1.5 rounded-full px-3.5 py-1 text-xs font-bold transition hover:scale-105 shadow-xs ${
                currentEngramScore.tier === 'Critical'
                  ? 'bg-rose-100 text-rose-800 border border-rose-300 dark:bg-rose-500/20 dark:text-rose-300 dark:border-rose-500/40'
                  : currentEngramScore.tier === 'Important'
                  ? 'bg-amber-100 text-amber-800 border border-amber-300 dark:bg-amber-500/20 dark:text-amber-300 dark:border-amber-500/40'
                  : currentEngramScore.tier === 'Refresher'
                  ? 'bg-sky-100 text-sky-800 border border-sky-300 dark:bg-sky-500/20 dark:text-sky-300 dark:border-sky-500/40'
                  : 'bg-slate-100 text-slate-700 border border-slate-300 dark:bg-slate-500/20 dark:text-slate-300 dark:border-slate-500/40'
              }`}
            >
              {currentEngramScore.tier === 'Critical' && <Flame className="h-3.5 w-3.5 text-rose-600 dark:text-rose-400 animate-pulse" />}
              {currentEngramScore.tier === 'Important' && <Zap className="h-3.5 w-3.5 text-amber-600 dark:text-amber-400" />}
              {currentEngramScore.tier === 'Refresher' && <RefreshCw className="h-3.5 w-3.5 text-sky-600 dark:text-sky-400" />}
              <span>{currentEngramScore.score}/100 — {currentEngramScore.tier} {isEn ? 'Impact' : 'Impacto'}</span>
              <span className="text-[10px] opacity-75 font-normal">({currentEngramScore.primarySignal})</span>
            </button>

            <button
              type="button"
              onClick={() => setShowScoreModal(true)}
              className="inline-flex items-center gap-1.5 rounded-full border border-indigo-200 bg-indigo-50 px-3.5 py-1 text-xs font-semibold text-indigo-700 transition hover:bg-indigo-100 dark:border-indigo-400/30 dark:bg-indigo-500/10 dark:text-indigo-200 dark:hover:bg-indigo-500/20"
            >
              <Info className="h-3.5 w-3.5 text-indigo-600 dark:text-indigo-400" />
              <span>{isEn ? 'Score Details' : 'Detalles del Score'}</span>
            </button>
          </div>
        )}

      </div>

      {/* 1:1 Personalization Banner for the Learner */}
      {currentEngramScore && (
        <div className="mt-5 overflow-hidden rounded-2xl border border-indigo-200 bg-gradient-to-br from-indigo-50/80 via-white to-purple-50/50 p-4 shadow-sm dark:border-indigo-500/30 dark:bg-gradient-to-br dark:from-indigo-950/40 dark:via-slate-900/80 dark:to-purple-950/30 animate-in fade-in duration-200">
          <div className="flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">
            <div className="flex items-center gap-2.5">
              <div className="flex h-8 w-8 items-center justify-center rounded-lg bg-indigo-100 text-indigo-700 border border-indigo-200 flex-none dark:bg-indigo-500/20 dark:text-indigo-400 dark:border-indigo-500/30">
                <Target className="h-4 w-4" />
              </div>
              <div>
                <h3 className="text-sm font-bold text-slate-900 dark:text-white flex items-center gap-1.5">
                  <span>
                    {isEn
                      ? `🎯 Personalized for you${learnerProfile?.employeeName ? `, ${learnerProfile.employeeName}` : ''}`
                      : `🎯 Personalizado para ti${learnerProfile?.employeeName ? `, ${learnerProfile.employeeName}` : ''}`}
                  </span>
                </h3>
                {learnerProfile?.roleTitle && (
                  <p className="text-[11px] text-indigo-700 dark:text-indigo-300/80 font-medium">
                    {learnerProfile.roleTitle}
                    {learnerProfile.yearsOfExperience ? ` · ${learnerProfile.yearsOfExperience}+ ${isEn ? 'years exp' : 'años de exp'}` : ''}
                  </p>
                )}
              </div>
            </div>

            <div className="flex items-center gap-2">
              <span
                className={`inline-flex items-center gap-1 rounded-full px-3 py-0.5 text-xs font-bold border ${
                  currentEngramScore.tier === 'Critical'
                    ? 'bg-rose-100 text-rose-800 border-rose-300 dark:bg-rose-500/20 dark:text-rose-300 dark:border-rose-500/40'
                    : currentEngramScore.tier === 'Important'
                    ? 'bg-amber-100 text-amber-800 border-amber-300 dark:bg-amber-500/20 dark:text-amber-300 dark:border-amber-500/40'
                    : 'bg-sky-100 text-sky-800 border-sky-300 dark:bg-sky-500/20 dark:text-sky-300 dark:border-sky-500/40'
                }`}
              >
                {currentEngramScore.tier === 'Critical' && <Flame className="h-3 w-3 text-rose-600 dark:text-rose-400" />}
                {currentEngramScore.tier === 'Important' && <Zap className="h-3 w-3 text-amber-600 dark:text-amber-400" />}
                {currentEngramScore.tier !== 'Critical' && currentEngramScore.tier !== 'Important' && <RefreshCw className="h-3 w-3 text-sky-600 dark:text-sky-400" />}
                <span>
                  {currentEngramScore.tier === 'Critical'
                    ? (isEn ? 'High Strategic Impact' : 'Alto Impacto')
                    : currentEngramScore.tier === 'Important'
                    ? (isEn ? 'Reinforces Your Role' : 'Refuerza tu Rol')
                    : (isEn ? 'Quick Refresher & Alignment' : 'Repaso / Refuerzo')}
                </span>
              </span>
            </div>
          </div>

          {/* Reason quote */}
          {currentEngramScore.reason && (
            <div className="mt-3 rounded-xl border border-indigo-100 bg-indigo-50/50 px-3.5 py-2.5 text-xs text-slate-700 dark:border-indigo-500/20 dark:bg-indigo-950/20 dark:text-slate-200">
              <p className="italic leading-relaxed">
                "{currentEngramScore.reason}"
              </p>
              {currentEngramScore.tier === 'Refresher' || currentEngramScore.score < 55 ? (
                <p className="mt-1 text-[11px] font-semibold text-sky-700 dark:text-sky-300/90">
                  {isEn
                    ? '💡 You already demonstrated foundation in this area — the tutor will move fast and focus on team alignment.'
                    : '💡 Ya dominas la base de este tema según tu perfil — el tutor avanzará con agilidad para alinear con los estándares del equipo.'}
                </p>
              ) : null}
            </div>
          )}

          {/* Tutor Adaptation Line */}
          {learnerProfile && (
            <div className="mt-2.5 flex items-center gap-1.5 text-[11px] font-medium text-indigo-800 dark:text-indigo-200/90 pt-2 border-t border-indigo-100/80 dark:border-white/5">
              <Sparkles className="h-3.5 w-3.5 text-indigo-600 dark:text-indigo-400 flex-none" />
              <span>
                {isEn
                  ? `AI Tutor is personalized for your ${learnerProfile.roleTitle ? `${learnerProfile.roleTitle} ` : ''}role and experience level.`
                  : `El Tutor IA está personalizado para tu rol ${learnerProfile.roleTitle ? `de ${learnerProfile.roleTitle} ` : ''}y nivel de experiencia.`}
              </span>
            </div>
          )}
        </div>
      )}

      {/* Engram Impact Score Details Modal */}
      {showScoreModal && currentEngramScore && (
        <div
          className="fixed inset-0 z-50 flex items-center justify-center bg-slate-950/60 p-4 backdrop-blur-sm animate-in fade-in duration-150"
          role="dialog"
          aria-modal="true"
        >
          <div className="relative w-full max-w-xl max-h-[90vh] overflow-y-auto rounded-2xl border border-slate-200 bg-white p-6 shadow-2xl text-left dark:border-white/15 dark:bg-slate-900">
            <button
              type="button"
              onClick={() => setShowScoreModal(false)}
              className="absolute right-4 top-4 rounded-lg p-1.5 text-slate-400 hover:bg-slate-100 hover:text-slate-700 dark:hover:bg-white/10 dark:hover:text-white transition"
              aria-label="Close"
            >
              <X className="h-4 w-4" />
            </button>

            <div className="flex items-center gap-2 text-xs font-bold uppercase tracking-wider text-indigo-600 dark:text-indigo-400">
              <Sparkles className="h-3.5 w-3.5" />
              <span>{isEn ? 'AI Personalization Rationale & Score Composition' : 'Justificación y Composición del Score con IA'}</span>
            </div>

            <h3 className="mt-2 text-lg font-bold text-slate-900 dark:text-white">
              {currentSection?.SubchapterTitle ?? currentEngramScore.engramId}
            </h3>

            <div className="mt-3 flex flex-wrap items-center gap-2">
              <span
                className={`inline-flex items-center gap-1 rounded-full px-3 py-1 text-xs font-bold ${
                  currentEngramScore.tier === 'Critical'
                    ? 'bg-rose-100 text-rose-800 border border-rose-300 dark:bg-rose-900/40 dark:text-rose-200 dark:border-rose-500/40'
                    : currentEngramScore.tier === 'Important'
                    ? 'bg-amber-100 text-amber-800 border border-amber-300 dark:bg-amber-900/40 dark:text-amber-200 dark:border-amber-500/40'
                    : currentEngramScore.tier === 'Refresher'
                    ? 'bg-sky-100 text-sky-800 border border-sky-300 dark:bg-sky-900/40 dark:text-sky-200 dark:border-sky-500/40'
                    : 'bg-slate-100 text-slate-700 border border-slate-300 dark:bg-slate-800 dark:text-slate-300 dark:border-slate-700'
                }`}
              >
                {currentEngramScore.tier === 'Critical' && <Flame className="h-3.5 w-3.5 text-rose-600 dark:text-rose-400" />}
                {currentEngramScore.tier === 'Important' && <Zap className="h-3.5 w-3.5 text-amber-600 dark:text-amber-400" />}
                {currentEngramScore.tier === 'Refresher' && <RefreshCw className="h-3.5 w-3.5 text-sky-600 dark:text-sky-400" />}
                {currentEngramScore.score}/100 — {currentEngramScore.tier} {isEn ? 'Impact' : 'Impacto'}
              </span>

              <span className="inline-flex items-center gap-1.5 rounded-full bg-indigo-50 border border-indigo-200 px-3 py-1 text-xs font-semibold text-indigo-700 dark:bg-indigo-950/40 dark:border-indigo-500/30 dark:text-indigo-300">
                <Target className="h-3.5 w-3.5 text-indigo-600 dark:text-indigo-400" />
                <span>
                  {isEn ? 'Primary Driver:' : 'Impulsor Principal:'} <strong>{currentEngramScore.primarySignal}</strong>
                </span>
              </span>
            </div>

            {/* AI Personalization Reason Narrative */}
            <div className="mt-4 rounded-xl border border-indigo-100 bg-indigo-50/50 p-4 text-sm text-slate-800 dark:border-indigo-500/20 dark:bg-indigo-950/30 dark:text-slate-200 leading-relaxed">
              <div className="text-[11px] font-bold uppercase tracking-wider text-indigo-700 dark:text-indigo-300 mb-1">
                {isEn ? 'Why this score was assigned to you:' : 'Por qué se te asignó este puntaje:'}
              </div>
              <p className="italic">"{currentEngramScore.reason}"</p>
            </div>

            {/* Why this Score vs Higher Scores Comparison Box */}
            <div className="mt-4 rounded-xl border border-slate-200 bg-slate-50 p-4 text-xs space-y-2.5 dark:border-slate-700/60 dark:bg-slate-950/40">
              <div className="font-bold text-slate-900 dark:text-white flex items-center gap-1.5">
                <Target className="h-3.5 w-3.5 text-indigo-600 dark:text-indigo-400" />
                <span>{isEn ? `Why ${currentEngramScore.score}/100 vs higher scores?` : `¿Por qué ${currentEngramScore.score}/100 vs puntajes más altos?`}</span>
              </div>
              
              <div className="grid grid-cols-1 sm:grid-cols-2 gap-2 text-[11px] text-slate-700 dark:text-slate-300">
                <div className="rounded-lg bg-sky-50 border border-sky-200 p-2.5 space-y-1 dark:bg-sky-950/30 dark:border-sky-500/20">
                  <div className="font-bold text-sky-800 dark:text-sky-300 flex items-center gap-1">
                    <RefreshCw className="h-3 w-3" />
                    <span>{isEn ? `This Engram (${currentEngramScore.score}/100):` : `Este Engrama (${currentEngramScore.score}/100):`}</span>
                  </div>
                  <p className="text-slate-600 dark:text-slate-300 leading-snug">
                    {isEn
                      ? 'Required for your role, but your resume already demonstrates foundational knowledge in this area. It serves as a quick alignment refresher.'
                      : 'Exigido para tu rol, pero tu CV ya demuestra conocimientos en esta área. Sirve como repaso de alineación.'}
                  </p>
                </div>

                <div className="rounded-lg bg-rose-50 border border-rose-200 p-2.5 space-y-1 dark:bg-rose-950/30 dark:border-rose-500/20">
                  <div className="font-bold text-rose-800 dark:text-rose-300 flex items-center gap-1">
                    <Flame className="h-3 w-3" />
                    <span>{isEn ? 'Higher Scores (80–100 Critical):' : 'Puntajes Más Altos (80–100 Crítico):'}</span>
                  </div>
                  <p className="text-slate-600 dark:text-slate-300 leading-snug">
                    {isEn
                      ? 'Target unverified skill gaps directly tied to your active Q4 SMART objectives and promotion milestones that you have not yet proven.'
                      : 'Apuntan a brechas no verificadas directamente ligadas a tus objetivos SMART Q4 y metas de ascenso aún no demostradas.'}
                  </p>
                </div>
              </div>
            </div>

            {/* Score Composition & Signal Breakdown */}
            <div className="mt-4 rounded-xl border border-slate-200 bg-slate-50/50 p-4 dark:border-white/10 dark:bg-white/[0.02]">
              <div className="text-[11px] font-bold uppercase tracking-wider text-slate-500 dark:text-slate-400 mb-2.5">
                {isEn ? 'Scoring Signals & Weighting Framework' : 'Ponderación y Señales del Score'}
              </div>

              <div className="space-y-2">
                {/* Signal 1: Job Description & Core Responsibilities */}
                <div
                  className={`flex items-center justify-between p-2 rounded-lg text-xs transition ${
                    currentEngramScore.primarySignal === 'Role'
                      ? 'bg-indigo-50 font-bold text-indigo-900 border border-indigo-200 dark:bg-indigo-900/40 dark:text-indigo-200 dark:border-indigo-500/40'
                      : 'text-slate-600 dark:text-slate-400'
                  }`}
                >
                  <div className="flex items-center gap-2">
                    <span className="h-2 w-2 rounded-full bg-sky-500" />
                    <span>{isEn ? '1. Job Description / Role' : '1. Descripción de Puesto / Rol'}</span>
                    <span className="text-[10px] text-slate-500">({isEn ? 'what role demands' : 'lo que el puesto exige'})</span>
                    {currentEngramScore.primarySignal === 'Role' && (
                      <span className="rounded bg-indigo-600 px-1.5 py-0.2 text-[9px] font-bold text-white uppercase">
                        {isEn ? 'Primary Driver' : 'Impulsor Principal'}
                      </span>
                    )}
                  </div>
                  <span className="font-mono font-bold">40%</span>
                </div>

                {/* Signal 2: KPIs & SMART Objectives */}
                <div
                  className={`flex items-center justify-between p-2 rounded-lg text-xs transition ${
                    currentEngramScore.primarySignal === 'KPI'
                      ? 'bg-indigo-50 font-bold text-indigo-900 border border-indigo-200 dark:bg-indigo-900/40 dark:text-indigo-200 dark:border-indigo-500/40'
                      : 'text-slate-600 dark:text-slate-400'
                  }`}
                >
                  <div className="flex items-center gap-2">
                    <span className="h-2 w-2 rounded-full bg-indigo-500" />
                    <span>{isEn ? '2. KPIs & Active Objectives' : '2. KPIs y Objetivos Activos'}</span>
                    <span className="text-[10px] text-slate-500">({isEn ? 'what is measured today' : 'lo que miden hoy'})</span>
                    {currentEngramScore.primarySignal === 'KPI' && (
                      <span className="rounded bg-indigo-600 px-1.5 py-0.2 text-[9px] font-bold text-white uppercase">
                        {isEn ? 'Primary Driver' : 'Impulsor Principal'}
                      </span>
                    )}
                  </div>
                  <span className="font-mono font-bold">25%</span>
                </div>

                {/* Signal 3: Manager Coaching & Flagged Gaps */}
                <div
                  className={`flex items-center justify-between p-2 rounded-lg text-xs transition ${
                    currentEngramScore.primarySignal === 'Coaching'
                      ? 'bg-indigo-50 font-bold text-indigo-900 border border-indigo-200 dark:bg-indigo-900/40 dark:text-indigo-200 dark:border-indigo-500/40'
                      : 'text-slate-600 dark:text-slate-400'
                  }`}
                >
                  <div className="flex items-center gap-2">
                    <span className="h-2 w-2 rounded-full bg-purple-500" />
                    <span>{isEn ? '3. Manager Coaching & Gaps' : '3. Coaching y Brechas'}</span>
                    <span className="text-[10px] text-slate-500">({isEn ? 'manager flagged areas' : 'gaps marcados por manager'})</span>
                    {currentEngramScore.primarySignal === 'Coaching' && (
                      <span className="rounded bg-indigo-600 px-1.5 py-0.2 text-[9px] font-bold text-white uppercase">
                        {isEn ? 'Primary Driver' : 'Impulsor Principal'}
                      </span>
                    )}
                  </div>
                  <span className="font-mono font-bold">15%</span>
                </div>

                {/* Signal 4: Career Growth & Promotion Roadmap */}
                <div
                  className={`flex items-center justify-between p-2 rounded-lg text-xs transition ${
                    currentEngramScore.primarySignal === 'CareerGrowth'
                      ? 'bg-indigo-50 font-bold text-indigo-900 border border-indigo-200 dark:bg-indigo-900/40 dark:text-indigo-200 dark:border-indigo-500/40'
                      : 'text-slate-600 dark:text-slate-400'
                  }`}
                >
                  <div className="flex items-center gap-2">
                    <span className="h-2 w-2 rounded-full bg-amber-500" />
                    <span>{isEn ? '4. Career Growth & Promotion' : '4. Career Growth y Ascenso'}</span>
                    <span className="text-[10px] text-slate-500">({isEn ? 'future advancement' : 'crecimiento futuro'})</span>
                    {currentEngramScore.primarySignal === 'CareerGrowth' && (
                      <span className="rounded bg-indigo-600 px-1.5 py-0.2 text-[9px] font-bold text-white uppercase">
                        {isEn ? 'Primary Driver' : 'Impulsor Principal'}
                      </span>
                    )}
                  </div>
                  <span className="font-mono font-bold">12%</span>
                </div>

                {/* Signal 5: Assigned Skills & Tools */}
                <div
                  className={`flex items-center justify-between p-2 rounded-lg text-xs transition ${
                    currentEngramScore.primarySignal === 'Skill'
                      ? 'bg-indigo-50 font-bold text-indigo-900 border border-indigo-200 dark:bg-indigo-900/40 dark:text-indigo-200 dark:border-indigo-500/40'
                      : 'text-slate-600 dark:text-slate-400'
                  }`}
                >
                  <div className="flex items-center gap-2">
                    <span className="h-2 w-2 rounded-full bg-emerald-500" />
                    <span>{isEn ? '5. Assigned Skills & Tools' : '5. Habilidades Asignadas y Herramientas'}</span>
                    <span className="text-[10px] text-slate-500">({isEn ? 'supporting signal' : 'señal de apoyo'})</span>
                    {currentEngramScore.primarySignal === 'Skill' && (
                      <span className="rounded bg-indigo-600 px-1.5 py-0.2 text-[9px] font-bold text-white uppercase">
                        {isEn ? 'Primary Driver' : 'Impulsor Principal'}
                      </span>
                    )}
                  </div>
                  <span className="font-mono font-bold">8%</span>
                </div>
              </div>
            </div>

            {/* Core Purpose Rule */}
            <div className="mt-4 rounded-xl border border-indigo-100 bg-indigo-50/60 p-3.5 text-xs text-indigo-900 dark:border-indigo-500/20 dark:bg-indigo-950/20 dark:text-indigo-300">
              <span className="font-bold text-indigo-950 dark:text-indigo-200">
                {isEn ? '📌 Progression Note: ' : '📌 Nota de Progreso: '}
              </span>
              {isEn
                ? 'All engrams in this course must be completed in order. This score highlights where your mastery produces the highest strategic value for your career.'
                : 'Todos los engramas de este curso deben completarse en orden. Este puntaje resalta dónde tu maestría genera el mayor valor estratégico para tu carrera.'}
            </div>

            <div className="mt-6 flex justify-end">
              <button
                type="button"
                onClick={() => setShowScoreModal(false)}
                className="rounded-xl bg-indigo-600 px-5 py-2 text-xs font-semibold text-white hover:bg-indigo-500 transition shadow-sm"
              >
                {isEn ? 'Close' : 'Cerrar'}
              </button>
            </div>
          </div>
        </div>
      )}

      {showKeyIdeas && sectionId && (
        <KeyIdeasModal
          sectionId={sectionId}
          isEn={isEn}
          onClose={() => setShowKeyIdeas(false)}
          onViewFullMap={() => {
            setShowKeyIdeas(false);
            setKnowledgeGraphInitialView('graph');
            setShowKnowledgeGraph(true);
          }}
        />
      )}

      {showEntityGlossary && documentId && sectionId && (
        <EntityGlossaryModal
          documentId={documentId}
          sectionId={sectionId}
          isEn={isEn}
          onClose={() => setShowEntityGlossary(false)}
        />
      )}

      {showKnowledgeGraph && documentId && sectionId && (
        <div
          className="fixed inset-0 z-50 flex items-center justify-center bg-black/70 p-4 backdrop-blur-sm"
          role="dialog"
          aria-modal="true"
          aria-label="Knowledge Graph"
        >
          <div className="max-h-[90vh] w-full max-w-6xl overflow-y-auto rounded-2xl border border-emerald-400/25 bg-slate-950 p-4 shadow-2xl sm:p-6">
            <div className="mb-4 flex items-center justify-between gap-3">
              <div>
                <p className="text-xs font-semibold uppercase tracking-[0.18em] text-emerald-400">Engram</p>
                <h2 className="mt-1 text-lg font-semibold text-white">
                  {knowledgeGraphInitialView === 'facts' ? 'Knowledge Facts' : 'Knowledge Graph'}
                </h2>
              </div>
              <button
                type="button"
                onClick={() => setShowKnowledgeGraph(false)}
                className="inline-flex items-center gap-1.5 rounded-xl border border-red-400/40 bg-red-500/10 px-3.5 py-1.5 text-xs font-semibold text-red-200 transition hover:border-red-400 hover:bg-red-500/20 hover:text-white shadow-sm"
                aria-label={isEn ? 'Close Knowledge Graph' : 'Cerrar Knowledge Graph'}
              >
                <X className="h-4 w-4 text-red-400" />
                <span>{isEn ? 'Close' : 'Cerrar'}</span>
              </button>
            </div>
            <KnowledgeGraphSection
              documentId={documentId}
              sectionId={sectionId}
              personId={user?.personId}
              initialView={knowledgeGraphInitialView}
            />
          </div>
        </div>
      )}

      {documentId && sectionId && (
        <div className="mt-6 flex flex-col gap-3 sm:flex-row">
          <button
            type="button"
            onClick={() => setShowKeyIdeas(true)}
            className="flex w-full items-center justify-center gap-2.5 rounded-2xl border-2 border-amber-200 bg-amber-50 px-5 py-4 text-base font-bold text-amber-800 transition hover:scale-[1.02] hover:bg-amber-100 dark:border-amber-400/30 dark:bg-amber-500/10 dark:text-amber-200 dark:hover:bg-amber-500/20 shadow-sm"
          >
            <Lightbulb className="h-5 w-5 text-amber-600 dark:text-amber-400" /> {isEn ? 'Key points' : 'Puntos clave'}
          </button>
          <button
            type="button"
            onClick={() => setShowEntityGlossary(true)}
            className="flex w-full items-center justify-center gap-2.5 rounded-2xl border-2 border-fuchsia-200 bg-fuchsia-50 px-5 py-4 text-base font-bold text-fuchsia-800 transition hover:scale-[1.02] hover:bg-fuchsia-100 dark:border-fuchsia-400/30 dark:bg-fuchsia-500/10 dark:text-fuchsia-200 dark:hover:bg-fuchsia-500/20 shadow-sm"
          >
            <Sparkles className="h-5 w-5 text-fuchsia-600 dark:text-fuchsia-400" /> {isEn ? 'What are you learning?' : '¿Qué estás aprendiendo?'}
          </button>
        </div>
      )}

      {steps.length > 0 && (
        <StepProgress
          steps={steps}
          currentIndex={stepIndex}
          maxReachedIndex={maxReachedIndex}
          freeNavigation={isSectionCompleted}
          onSelectStep={goToStep}
          isEn={isEn}
          isAntiCheatLocked={isAntiCheatLocked}
        />
      )}

      <div className="mt-8">
        {currentStep && currentSection ? (
          <StepContent
            key={currentStep.StructuredLearningSectionStepId}
            step={currentStep}
            allSteps={currentSection.Steps}
            sectionId={currentSection.StructuredLearningDocumentSectionId}
            sourceIllustrations={currentSection.SourceIllustrations}
            personId={personId}
            engramTitle={currentSection.SubchapterTitle || currentSection.ChapterTitle}
            courseLanguage={courseLanguage}
            tier={currentEngramScore?.tier}
            questionType={document.AssessmentQuestionType}
            onComplete={handleStepComplete}
            isEn={isEn}
            isStudent={learnerProfile?.isStudent ?? false}
            engramSessionId={engramSessionId}
            showQaProfessorStep={document.ShowQaProfessorStep}
            showDeepDiveAgentChat={document.ShowDeepDiveAgentChat}
            enableQaProfessorVoice={document.EnableQaProfessorVoice}
            enableDeepDiveAgentVoice={document.EnableDeepDiveAgentVoice}
            showWorkplaceApplicationStep={document.IncludeWorkplaceApplicationStep}
            onRegressToTeaching={regressToTeaching}
          />
        ) : (
          <p className="text-sm text-slate-500">{isEn ? 'No steps yet.' : 'No hay pasos aún.'}</p>
        )}
      </div>

      <div className="mt-8 flex items-center justify-between gap-3">
        <button
          type="button"
          disabled={(isFirstStep && !previousSection) || isAntiCheatLocked(stepIndex - 1)}
          onClick={goPrevious}
          className="inline-flex items-center gap-1.5 rounded-xl border border-slate-200 bg-white px-4 py-2.5 text-sm font-semibold text-slate-700 hover:bg-slate-50 disabled:cursor-not-allowed disabled:opacity-40 dark:border-white/10 dark:bg-white/[0.03] dark:text-slate-200 dark:hover:bg-white/[0.06]"
        >
          <ArrowLeft className="h-4 w-4" /> {isEn ? 'Previous' : 'Anterior'}
        </button>
        <button
          type="button"
          onClick={() => goNext()}
          disabled={!canAdvancePastCurrentStep}
          className="inline-flex items-center gap-1.5 rounded-xl bg-gradient-to-r from-indigo-600 to-purple-600 px-5 py-2.5 text-sm font-semibold text-white shadow-md shadow-indigo-500/20 transition hover:brightness-110 disabled:cursor-not-allowed disabled:opacity-40"
        >
          {isLastStep && !nextSection
            ? (isEn ? 'Finish Lesson' : 'Finalizar Lección')
            : (isEn ? 'Next' : 'Siguiente')}{' '}
          <ArrowLeft className="h-4 w-4 rotate-180" />
        </button>
      </div>
    </div>
  );
}

function StepProgress({
  steps,
  currentIndex,
  maxReachedIndex,
  freeNavigation,
  onSelectStep,
  isEn,
  isAntiCheatLocked,
}: {
  steps: StructuredLearningStepDetail[];
  currentIndex: number;
  maxReachedIndex: number;
  freeNavigation: boolean;
  onSelectStep: (index: number) => void;
  isEn: boolean;
  isAntiCheatLocked: (index: number) => boolean;
}) {
  const orderedSteps = [...steps].sort((a, b) => STEP_ORDER.indexOf(a.StepType) - STEP_ORDER.indexOf(b.StepType));

  return (
    <div className="mt-6 flex items-center">
      {orderedSteps.map((step, index) => {
        const meta = STEP_META[step.StepType] ?? { labelEn: step.StepType, labelEs: step.StepType, Icon: BookOpenText };
        const Icon = meta.Icon;
        const isDone = index < currentIndex;
        const isActive = index === currentIndex;
        const isReachable = (freeNavigation || index <= maxReachedIndex) && !isAntiCheatLocked(index);
        return (
          <div key={step.StructuredLearningSectionStepId} className="flex flex-1 items-center">
            <button
              type="button"
              disabled={!isReachable}
              onClick={() => onSelectStep(index)}
              className={`flex flex-col items-center gap-1 ${isReachable ? 'cursor-pointer' : 'cursor-not-allowed opacity-40'}`}
            >
              <div
                className={`flex h-9 w-9 items-center justify-center rounded-full border-2 ${
                  isDone
                    ? 'border-transparent bg-gradient-to-br from-indigo-600 to-purple-600 text-white'
                    : isActive
                      ? 'border-indigo-500 bg-indigo-50 text-indigo-700 dark:border-indigo-400 dark:bg-indigo-500/10 dark:text-indigo-300'
                      : 'border-slate-200 bg-white text-slate-400 dark:border-white/10 dark:bg-white/[0.03] dark:text-slate-500'
                }`}
              >
                {isDone ? <Check className="h-4 w-4" /> : <Icon className="h-4 w-4" />}
              </div>
              <span className={`text-[11px] font-semibold ${isActive ? 'text-slate-900 dark:text-white font-bold' : isDone ? 'text-indigo-700 dark:text-indigo-300' : 'text-slate-400 dark:text-slate-500'}`}>
                {isEn ? meta.labelEn : meta.labelEs}
              </span>
            </button>
            {index < orderedSteps.length - 1 && (
              <div className={`mx-1 h-0.5 flex-1 ${index < currentIndex ? 'bg-indigo-600 dark:bg-indigo-500' : 'bg-slate-200 dark:bg-white/10'}`} />
            )}
          </div>
        );
      })}
    </div>
  );
}

function StepContent({
  step,
  allSteps: _allSteps,
  sectionId,
  sourceIllustrations,
  personId,
  engramTitle,
  courseLanguage,
  tier,
  questionType,
  onComplete,
  isEn,
  isStudent,
  engramSessionId,
  showQaProfessorStep,
  showDeepDiveAgentChat,
  enableQaProfessorVoice,
  enableDeepDiveAgentVoice,
  showWorkplaceApplicationStep,
  onRegressToTeaching,
}: {
  step: StructuredLearningStepDetail;
  allSteps?: StructuredLearningStepDetail[];
  sectionId: string;
  sourceIllustrations?: StructuredLearningSourceIllustration[];
  personId: string;
  engramTitle?: string;
  courseLanguage?: 'es' | 'en';
  tier?: string;
  questionType: string;
  onComplete: () => void;
  isEn: boolean;
  isStudent: boolean;
  engramSessionId?: string;
  showQaProfessorStep: boolean;
  showDeepDiveAgentChat: boolean;
  /** Course design toggle (2026-10-06) — set by the course designer, NOT a
   * student choice: when false, the QA Professor trigger is TEXT-ONLY (no
   * voice tab offered at all), to save the realtime voice session cost. */
  enableQaProfessorVoice: boolean;
  /** Same designer-only cost lever as enableQaProfessorVoice, for Deep
   * Dive's "speak with your agent". */
  enableDeepDiveAgentVoice: boolean;
  /** Course design toggle (2026-10-06) — hides the "In your role"
   * (Production step) entirely when the designer turned it off. */
  showWorkplaceApplicationStep: boolean;
  onRegressToTeaching: () => void;
}) {
  // Every Teaching step should open directly on the recorded lecture/scene
  // player tab (2026-11-09) — it's the primary content; "Videos" (a separate,
  // optional pre-lecture clip set) and "Q&A" are secondary, opt-in tabs.
  const [teachingSubStep, setTeachingSubStep] = useState<'listen' | 'videos' | 'images'>('listen');
  const [isAudioFinished, setIsAudioFinished] = useState(false);
  const [audioProgressPercent, setAudioProgressPercent] = useState(0);
  const [teachingQaModalOpen, setTeachingQaModalOpen] = useState(false);
  const [askImageIllustrationId, setAskImageIllustrationId] = useState<string | null>(null);
  // Gate (ported from Studio): if this Engram has extra "Keep Learning" images,
  // the student must at least open that tab once before the Teaching step can
  // be marked complete — not just the lesson/videos tabs.
  const [hasViewedImagesTab, setHasViewedImagesTab] = useState(false);

  const [publishedVideos, setPublishedVideos] = useState<StructuredLearningSectionVideo[]>([]);
  const [watchedVideoIds, setWatchedVideoIds] = useState<Set<string>>(new Set());

  useEffect(() => {
    let cancelled = false;
    listStructuredLearningSectionVideos(sectionId)
      .then((list) => {
        if (!cancelled) setPublishedVideos(list.filter((v) => v.IsPublished));
      })
      .catch(() => {
        if (!cancelled) setPublishedVideos([]);
      });
    return () => {
      cancelled = true;
    };
  }, [sectionId]);

  const hasVideos = publishedVideos.length > 0;
  const areVideosFinished = !hasVideos || watchedVideoIds.size >= publishedVideos.length;

  const meta = STEP_META[step.StepType] ?? { labelEn: step.StepType, labelEs: step.StepType, Icon: BookOpenText };
  const teachingShowsVideo = step.StepType === 'Teaching' && teachingSubStep === 'videos';

  const hasAudio = step.StepType === 'Teaching' && Boolean(
    step.StepDataJson && (step.StepDataJson.includes('SpeechStoragePath') || step.StepDataJson.includes('ProfessorLecture'))
  );

  // Synced image+audio scenes (2026-10-08): when the lecture was generated with
  // real per-scene illustration prompts, prefer the scene player (one image per
  // narrated clip, perfectly in sync) over the old single-image + whole-lecture-audio
  // presentation. Falls back to the old presentation for lectures generated before
  // this feature existed (no Scenes, or only the single-scene/no-ImagePrompt shape).
  const scenesForPlayer = useMemo(() => {
    if (step.StepType !== 'Teaching' || !step.StepDataJson) return [];
    try {
      const parsed = JSON.parse(step.StepDataJson) as {
        Scenes?: { SceneIndex: number; Text: string; IllustrationId: string | null; AlternateIllustrationId?: string | null; AudioStoragePath: string | null }[];
      };
      const scenes = parsed.Scenes ?? [];
      const hasRealMedia = scenes.some((s) => s.IllustrationId || s.AudioStoragePath);
      return scenes.length > 1 && hasRealMedia ? scenes : [];
    } catch {
      return [];
    }
  }, [step.StepType, step.StepDataJson]);
  const hasScenes = scenesForPlayer.length > 0;
  // Web search source citations (2026-11-28) — surfaced for compliance so the
  // learner can see what real-world sources were used to enrich this Engram's
  // Teaching content, mirroring the same block shown in capabilitystudio.
  const webCitations = useMemo(() => {
    if (step.WebSearchCitations && step.WebSearchCitations.length > 0) return step.WebSearchCitations;
    if (step.StepDataJson) {
      try {
        const parsed = JSON.parse(step.StepDataJson);
        if (Array.isArray(parsed.WebSearchCitations) && parsed.WebSearchCitations.length > 0) {
          return parsed.WebSearchCitations as string[];
        }
      } catch { /* ignore malformed StepDataJson */ }
    }
    return [];
  }, [step.StepDataJson, step.WebSearchCitations]);
  const [showWebCitations, setShowWebCitations] = useState(false);
  // Tracks which real-frame scene is currently playing (2026-11-05) so the
  // "Learn" text block below can show ONLY that scene's own narration chunk
  // instead of always rendering the full step.Content — keeping image,
  // audio, and visible text perfectly in sync as the learner moves through
  // an Engram's multiple real video frames.
  const [activeSceneIndex, setActiveSceneIndex] = useState(0);
  const teachingDisplayContent = hasScenes
    ? (scenesForPlayer[activeSceneIndex]?.Text || step.Content)
    : step.Content;


  // Mirrors the reachability of the ternary's final/"listen" branch below: the
  // Videos branch renders its own full layout, so the sticky-image
  // + scrolling-text grid only applies when it doesn't match (this is
  // also true whenever hasVideos is false, even if teachingSubStep is still
  // its default 'videos' value — there's no Videos tab to show in that case).
  const reachesListenFragment =
    !(step.StepType === 'Teaching' && teachingSubStep === 'videos' && hasVideos);
  // Keeps the lesson illustration pinned in view (sticky, left column) while the
  // lecture text scrolls independently on the right — only for the no-scenes
  // "listen" reading experience; the scene player and other step types keep
  // their existing single-column layout untouched.
  const isListenLayout = step.StepType === 'Teaching' && !hasScenes && reachesListenFragment;

  const canGoToListen = areVideosFinished;

  // "Keep Learning" images tab (ported from Studio): shown whenever this
  // Engram has attached/source illustrations.
  const showAttachedImagesGallery = (sourceIllustrations?.length ?? 0) > 0;
  const hasViewedBothTeachingTabs = !showAttachedImagesGallery || hasViewedImagesTab;

  useEffect(() => {
    if (step.StepType !== 'Teaching') return;
    const audioDone = !hasAudio || hasScenes || isAudioFinished;
    const videosDone = !hasVideos || areVideosFinished;
    if (audioDone && videosDone && hasViewedBothTeachingTabs) {
      onComplete();
    }
  }, [step.StepType, hasAudio, hasScenes, isAudioFinished, hasVideos, areVideosFinished, hasViewedBothTeachingTabs, onComplete]);

  const audioCacheKey = `${step.StepDataJson?.length || 0}_${step.Content.length}`;
  const audioUrl = `http://localhost:7071/api/studio/structured-learning/sections/${sectionId}/audio?v=${encodeURIComponent(audioCacheKey)}`;
  const stepIllustrationId = useMemo(() => {
    if (!step.StepDataJson) return '';
    try {
      return (JSON.parse(step.StepDataJson) as { IllustrationId?: string }).IllustrationId ?? '';
    } catch {
      return '';
    }
  }, [step.StepDataJson]);

  return (
    <div className="space-y-4">
      {teachingQaModalOpen && (
        <TeachingQaModal
          illustrationId={stepIllustrationId || null}
          lessonText={step.Content}
          audioUrl={hasAudio ? audioUrl : undefined}
          structuredLearningSectionStepId={step.StructuredLearningSectionStepId}
          enableVoice={enableQaProfessorVoice}
          personId={personId}
          isEn={isEn}
          engramSessionId={engramSessionId}
          onClose={() => setTeachingQaModalOpen(false)}
        />
      )}
      {askImageIllustrationId && (() => {
        const illus = (sourceIllustrations ?? []).find((s) => s.StructuredLearningIllustrationId === askImageIllustrationId);
        return (
          <ImageQaModal
            illustrationId={askImageIllustrationId}
            explanationText={illus?.AiExplanationText ?? ''}
            citations={illus?.AiExplanationCitations}
            hasExplanationAudio={illus?.HasExplanationAudio}
            personId={personId}
            isEn={isEn}
            onClose={() => setAskImageIllustrationId(null)}
          />
        );
      })()}
      {step.StepType === 'Teaching' && !hasScenes && !reachesListenFragment && (
        <StepIllustration stepDataJson={step.StepDataJson} />
      )}
      {step.StepType === 'Teaching' && (
        <div className="space-y-2 rounded-2xl border border-slate-200 bg-slate-50/80 p-1.5 shadow-sm dark:border-white/10 dark:bg-slate-900/60">
          <div className="flex flex-col gap-2 sm:flex-row sm:items-center">
            {hasVideos && (
              <button
                type="button"
                onClick={() => setTeachingSubStep('videos')}
                className={`flex flex-1 items-center justify-center gap-2 rounded-xl py-2.5 px-3 text-xs font-semibold transition-all ${
                  teachingSubStep === 'videos'
                    ? 'bg-gradient-to-r from-sky-500 to-blue-500 text-white shadow-md shadow-sky-500/25'
                    : 'text-slate-500 hover:text-slate-900 dark:text-slate-400 dark:hover:text-white hover:bg-slate-200/50 dark:hover:bg-white/[0.05]'
                }`}
              >
                <Video className="h-4 w-4 text-sky-400" />
                <span>{isEn ? `1. Videos (${watchedVideoIds.size}/${publishedVideos.length})` : `1. Videos (${watchedVideoIds.size}/${publishedVideos.length})`}</span>
                {areVideosFinished && <CheckCircle2 className="h-3.5 w-3.5 text-sky-400 ml-1" />}
              </button>
            )}

            <button
              type="button"
              disabled={!canGoToListen}
              onClick={() => {
                if (!canGoToListen) return;
                setTeachingSubStep('listen');
              }}
              title={!canGoToListen ? (isEn ? 'Watch all videos first' : 'Mira todos los videos primero') : undefined}
              className={`flex flex-1 items-center justify-center gap-2 rounded-xl py-2.5 px-3 text-xs font-semibold transition-all ${
                teachingSubStep === 'listen'
                  ? 'bg-gradient-to-r from-blue-600 to-indigo-600 text-white shadow-md shadow-blue-500/25'
                  : !canGoToListen
                  ? 'cursor-not-allowed opacity-40 text-slate-400 dark:text-slate-500 bg-slate-100 dark:bg-white/[0.02]'
                  : 'text-slate-500 hover:text-slate-900 dark:text-slate-400 dark:hover:text-white hover:bg-slate-200/50 dark:hover:bg-white/[0.05]'
              }`}
            >
              {!canGoToListen ? <Lock className="h-4 w-4 text-amber-500" /> : <BookOpenText className="h-4 w-4" />}
              <span>{isEn ? (hasVideos ? '2. Chapter Learn' : '1. Chapter Learn') : (hasVideos ? '2. Aprende el capítulo' : '1. Aprende el capítulo')}</span>
              {hasAudio && isAudioFinished && <CheckCircle2 className="h-3.5 w-3.5 text-emerald-300 ml-1" />}
            </button>

            {showAttachedImagesGallery && (
              <button
                type="button"
                onClick={() => {
                  setTeachingSubStep('images');
                  setHasViewedImagesTab(true);
                }}
                className={`flex flex-1 items-center justify-center gap-2 rounded-xl py-2.5 px-3 text-xs font-semibold transition-all ${
                  teachingSubStep === 'images'
                    ? 'bg-gradient-to-r from-purple-500 to-fuchsia-500 text-white shadow-md shadow-purple-500/25'
                    : 'text-slate-500 hover:text-slate-900 dark:text-slate-400 dark:hover:text-white hover:bg-slate-200/50 dark:hover:bg-white/[0.05]'
                }`}
              >
                <Camera className="h-4 w-4" />
                <span>{isEn ? 'Keep Learning' : 'Sigue aprendiendo'}{(sourceIllustrations?.length ?? 0) > 0 ? ` (${sourceIllustrations?.length})` : ''}</span>
                {hasViewedImagesTab && <CheckCircle2 className="h-3.5 w-3.5 text-emerald-500 dark:text-emerald-300 ml-1" />}
              </button>
            )}
          </div>
        </div>
      )}

      {step.StepType === 'Teaching' && teachingSubStep === 'images' && showAttachedImagesGallery ? (
        <div className="animate-fade-in rounded-2xl border border-sky-500/20 bg-sky-500/[0.06] p-4">
          <div className="flex items-center gap-1.5 text-sm font-semibold text-sky-700 dark:text-sky-300">
            <Camera className="h-4 w-4 text-sky-500 dark:text-sky-400" />
            <span>{isEn ? 'Keep Learning — attached images' : 'Sigue aprendiendo — imágenes adjuntas'}</span>
          </div>
          <div className="mt-3 flex flex-wrap items-start gap-3">
            {(sourceIllustrations ?? []).map((illus, i) => (
              <div key={illus.StructuredLearningIllustrationId} className="flex w-56 flex-col gap-1.5">
                <ZoomableIllustration
                  illustrationId={illus.StructuredLearningIllustrationId}
                  alt={illus.Caption || `${isEn ? 'Source figure' : 'Figura fuente'} ${i + 1}`}
                  className="h-44 w-full rounded-lg border border-black/10 object-cover dark:border-white/10"
                />
                {illus.IsExplainedByAi && illus.AiExplanationText && (
                  <div className="rounded-lg border border-emerald-500/20 bg-emerald-500/[0.06] p-1.5">
                    <p className="max-h-16 overflow-y-auto whitespace-pre-line text-[10px] leading-snug text-slate-700 dark:text-slate-200">
                      {illus.AiExplanationText}
                    </p>
                    {illus.HasExplanationAudio && (
                      <CompactAudioPlayer
                        className="mt-1"
                        src={apiImageUrl(`/studio/structured-learning/source-frames/${illus.StructuredLearningIllustrationId}/explanation-audio`)}
                      />
                    )}
                    {illus.AiExplanationCitations && illus.AiExplanationCitations.length > 0 && (
                      <div className="mt-1 flex flex-wrap gap-1">
                        {illus.AiExplanationCitations.slice(0, 3).map((url, ci) => {
                          try {
                            const host = new URL(url).hostname.replace(/^www\./, '');
                            return (
                              <a
                                key={ci}
                                href={url}
                                target="_blank"
                                rel="noopener noreferrer"
                                title={url}
                                className="rounded bg-indigo-500/15 px-1 py-0.5 text-[9px] text-indigo-700 hover:bg-indigo-500/25 hover:underline dark:text-indigo-300"
                              >
                                🔗 {host}
                              </a>
                            );
                          } catch {
                            return null;
                          }
                        })}
                      </div>
                    )}
                    <button
                      type="button"
                      onClick={() => setAskImageIllustrationId(illus.StructuredLearningIllustrationId)}
                      className="mt-1 flex w-full items-center justify-center gap-1 rounded-md border border-indigo-500/30 bg-indigo-500/10 px-1.5 py-1 text-[10px] font-medium text-indigo-700 hover:bg-indigo-500/20 dark:text-indigo-300"
                    >
                      <Sparkles className="h-3 w-3" /> {isEn ? 'Ask about this image' : 'Pregunta sobre esta imagen'}
                    </button>
                  </div>
                )}
              </div>
            ))}
          </div>
          <div className="mt-4 flex flex-wrap items-center justify-end gap-2 border-t border-sky-500/10 pt-3">
            {showQaProfessorStep && (
              <button
                type="button"
                onClick={() => setTeachingQaModalOpen(true)}
                className="inline-flex items-center gap-2 rounded-xl border border-indigo-500/30 bg-indigo-500/10 px-4 py-2 text-xs font-semibold text-indigo-700 shadow-sm transition-all hover:scale-[1.02] hover:bg-indigo-500/20 dark:text-indigo-300"
              >
                <Bot className="h-4 w-4" />
                <span>{isEn ? 'Talk to Your Professor' : 'Habla con tu Profesor'}</span>
              </button>
            )}
            <button
              type="button"
              onClick={() => setTeachingSubStep('listen')}
              className="inline-flex items-center gap-2 rounded-xl bg-gradient-to-r from-emerald-600 to-teal-600 px-4 py-2 text-xs font-semibold text-white shadow-md shadow-emerald-500/25 transition-all hover:scale-[1.02]"
            >
              <Headphones className="h-4 w-4" />
              <span>{isEn ? 'Back to Lesson' : 'Volver a la Lección'}</span>
            </button>
          </div>
        </div>
      ) : step.StepType === 'Teaching' && teachingSubStep === 'videos' && hasVideos ? (
        <div className="space-y-4 animate-fade-in">
          <div className="overflow-hidden rounded-3xl border border-sky-300 bg-sky-50/50 p-6 shadow-xl dark:border-sky-500/30 dark:bg-slate-950/40">
            <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-3 mb-5 border-b border-slate-200 dark:border-white/10 pb-4">
              <div className="flex items-center gap-2.5">
                <div className="flex h-9 w-9 items-center justify-center rounded-xl bg-sky-100 text-sky-700 dark:bg-sky-500/20 dark:text-sky-300">
                  <Video className="h-5 w-5" />
                </div>
                <div>
                  <h3 className="text-base font-bold text-slate-900 dark:text-white">
                    {isEn ? 'Lesson Video Clips' : 'Clips de Video de la Lección'}
                  </h3>
                  <p className="text-xs text-slate-600 dark:text-slate-400">
                    {isEn ? 'Watch the generated pedagogical videos in order.' : 'Mira los videos pedagógicos en orden.'}
                  </p>
                </div>
              </div>
              <div className="flex items-center gap-2">
                <span className="text-xs font-medium text-slate-600 dark:text-slate-300">
                  {isEn ? `${watchedVideoIds.size} of ${publishedVideos.length} watched` : `${watchedVideoIds.size} de ${publishedVideos.length} vistos`}
                </span>
                {areVideosFinished && (
                  <span className="flex items-center gap-1 rounded-full bg-emerald-100 border border-emerald-300 px-2 py-0.5 text-[11px] font-semibold text-emerald-800 dark:bg-emerald-500/20 dark:border-emerald-500/30 dark:text-emerald-300">
                    <CheckCircle2 className="h-3.5 w-3.5" /> {isEn ? 'All Videos Watched' : 'Videos Completados'}
                  </span>
                )}
              </div>
            </div>

            {/* Video cards — all clips shown at once so it's clear there's more than one. */}
            <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
              {publishedVideos.map((v, i) => {
                const isWatched = watchedVideoIds.has(v.IllustrationId);
                return (
                  <div
                    key={v.IllustrationId}
                    className={`overflow-hidden rounded-2xl border bg-white shadow-sm dark:bg-slate-900/60 ${
                      isWatched ? 'border-emerald-300 dark:border-emerald-500/40' : 'border-slate-200 dark:border-white/10'
                    }`}
                  >
                    <div className="overflow-hidden bg-black">
                      <video
                        src={apiImageUrl(`/illustrations/structured-learning/${v.IllustrationId}/image`)}
                        controls
                        autoPlay={i === 0}
                        muted={i === 0}
                        playsInline
                        className="w-full max-h-[320px] object-contain bg-black"
                        onPlay={(e) => {
                          // Browsers only allow autoplay when muted; unmute right
                          // after playback actually starts so there's sound.
                          if (i === 0) e.currentTarget.muted = false;
                        }}
                        onEnded={() => setWatchedVideoIds((prev) => new Set([...prev, v.IllustrationId]))}
                      />
                    </div>
                    <div className="flex items-center justify-between gap-2 p-3">
                      <div className="min-w-0">
                        <p className="text-xs font-semibold text-slate-900 dark:text-white">{isEn ? `Clip ${i + 1}` : `Clip ${i + 1}`}</p>
                        <p className="line-clamp-1 text-xs text-slate-500 dark:text-slate-400">{v.Prompt}</p>
                      </div>
                      <button
                        type="button"
                        onClick={() => setWatchedVideoIds((prev) => new Set([...prev, v.IllustrationId]))}
                        className={`inline-flex shrink-0 items-center gap-1.5 rounded-lg px-2.5 py-1.5 text-xs font-semibold border transition-colors ${
                          isWatched
                            ? 'border-emerald-300 bg-emerald-50 text-emerald-800 dark:border-emerald-500/40 dark:bg-emerald-500/10 dark:text-emerald-300'
                            : 'border-slate-200 bg-white text-slate-700 hover:bg-slate-50 dark:border-white/20 dark:bg-white/[0.05] dark:text-slate-200 dark:hover:bg-white/10'
                        }`}
                      >
                        {isWatched ? (
                          <>
                            <Check className="h-3.5 w-3.5" />
                            <span>{isEn ? 'Watched' : 'Visto'}</span>
                          </>
                        ) : (
                          <span>{isEn ? 'Mark as watched' : 'Marcar como visto'}</span>
                        )}
                      </button>
                    </div>
                  </div>
                );
              })}
            </div>

            {/* Bottom Actions */}
            <div className="mt-6 flex items-center justify-end border-t border-slate-200 dark:border-white/10 pt-4">
              <button
                type="button"
                disabled={!areVideosFinished}
                onClick={() => {
                  if (!areVideosFinished) return;
                  setTeachingSubStep('listen');
                }}
                className={`inline-flex items-center gap-2 rounded-xl px-4 py-2 text-xs font-semibold shadow-md transition-all ${
                  areVideosFinished
                    ? 'bg-gradient-to-r from-emerald-600 to-teal-600 text-white shadow-emerald-500/25 hover:scale-[1.02]'
                    : 'bg-slate-200 text-slate-400 cursor-not-allowed opacity-50 dark:bg-slate-800 dark:text-slate-500'
                }`}
              >
                {!areVideosFinished ? <Lock className="h-4 w-4" /> : <Headphones className="h-4 w-4" />}
                <span>{isEn ? 'Continue to Recorded Lecture' : 'Continuar a la Clase Grabada'}</span>
              </button>
            </div>
          </div>
        </div>
      ) : (
        <>
          {step.StepType === 'Teaching' && !teachingShowsVideo && hasScenes && (
            <SyncedLectureScenePlayer
              sectionId={sectionId}
              scenes={scenesForPlayer}
              isAudioFinished={isAudioFinished}
              isEn={isEn}
              onSceneChange={setActiveSceneIndex}
              onAllScenesFinished={() => {
                setIsAudioFinished(true);
                setAudioProgressPercent(100);
              }}
              onContinue={() => setTeachingQaModalOpen(true)}
              showContinue={showQaProfessorStep}
            />
          )}

          <div className={isListenLayout ? 'md:grid md:grid-cols-2 md:items-start md:gap-6' : undefined}>
          {isListenLayout && (
            <div className="md:sticky md:top-20 md:self-start">
              <StepIllustration
                stepDataJson={step.StepDataJson}
                className="h-64 sm:h-80 md:h-[32rem] w-full rounded-xl bg-slate-950/50 object-contain object-center"
                onImageClick={step.StepType === 'Teaching' && showQaProfessorStep ? () => setTeachingQaModalOpen(true) : undefined}
              />
            </div>
          )}
          <div className="min-w-0 space-y-4">
          {step.StepType === 'Teaching' && !teachingShowsVideo && hasAudio && !hasScenes && (
            <div className="flex flex-col gap-2 rounded-2xl border border-emerald-300 bg-emerald-50/70 p-4 dark:border-emerald-500/30 dark:bg-emerald-500/10">
              <div className="flex items-center justify-between">
                <div className="flex items-center gap-2">
                  <Volume2 className="h-4 w-4 text-emerald-600 dark:text-emerald-400" />
                  <span className="text-sm font-semibold text-emerald-800 dark:text-emerald-300">
                    {isEn ? 'Pre-recorded Neural Lecture' : 'Clase Magistral con Voz Neuronal'}
                  </span>
                </div>
                {isAudioFinished ? (
                  <span className="flex items-center gap-1 rounded-full bg-emerald-100 border border-emerald-300 px-2.5 py-0.5 text-[11px] font-medium text-emerald-800 dark:bg-emerald-500/20 dark:border-emerald-500/40 dark:text-emerald-300">
                    <CheckCircle2 className="h-3 w-3" /> {isEn ? 'Finished' : 'Completado'}
                  </span>
                ) : (
                  <span className="flex items-center gap-1 rounded-full bg-amber-100 border border-amber-300 px-2.5 py-0.5 text-[11px] font-medium text-amber-800 dark:bg-amber-500/20 dark:border-amber-500/30 dark:text-amber-300">
                    <Lock className="h-3 w-3" /> {audioProgressPercent > 0 ? (isEn ? `Listening (${audioProgressPercent}%)` : `Escuchando (${audioProgressPercent}%)`) : (isEn ? 'Listen to continue' : 'Escucha para continuar')}
                  </span>
                )}
              </div>
              <audio
                key={audioUrl}
                controls
                className="w-full h-10 rounded-lg accent-emerald-500"
                src={audioUrl}
                onTimeUpdate={(e) => {
                  const audio = e.currentTarget;
                  if (audio.duration && audio.duration > 0) {
                    const pct = Math.round((audio.currentTime / audio.duration) * 100);
                    setAudioProgressPercent(pct);
                    if (audio.currentTime >= audio.duration - 0.5 && !isAudioFinished) {
                      setIsAudioFinished(true);
                    }
                  }
                }}
                onEnded={() => {
                  setIsAudioFinished(true);
                  setAudioProgressPercent(100);
                }}
              >
                {isEn ? 'Your browser does not support audio playback.' : 'Tu navegador no soporta reproducción de audio.'}
              </audio>
              <div className="flex items-center justify-between pt-1 text-xs text-slate-500 dark:text-slate-400 border-t border-emerald-200 dark:border-emerald-500/20">
                {isAudioFinished ? (
                  <span className="text-emerald-700 dark:text-emerald-300 font-medium flex items-center gap-1">
                    <Check className="h-3.5 w-3.5" /> {isEn ? 'Lecture completed' : 'Clase terminada'}
                  </span>
                ) : (
                  <span className="text-slate-500 dark:text-slate-400 flex items-center gap-1">
                    {isEn ? 'You can move on whenever you like' : 'Puedes avanzar cuando quieras'}
                  </span>
                )}
                {showQaProfessorStep && (
                  <button
                    type="button"
                    onClick={() => setTeachingQaModalOpen(true)}
                    className="inline-flex items-center gap-1 font-semibold text-emerald-700 dark:text-emerald-300 hover:underline cursor-pointer"
                  >
                    <span>{isEn ? 'Talk to Your Professor' : 'Habla con tu Profesor'}</span>
                    <ArrowRight className="h-3.5 w-3.5" />
                  </button>
                )}
              </div>
            </div>
          )}

          <div className="overflow-hidden rounded-3xl border border-slate-200 bg-white shadow-xl dark:border-white/10 dark:bg-slate-900/80">
            {step.StepType === 'Hypothesis' && (
              <StepIllustration stepDataJson={step.StepDataJson} />
            )}
            <div className="px-5 py-6 sm:px-8 sm:py-8">
              <p className="text-xs font-bold uppercase tracking-wider text-indigo-600 dark:text-indigo-400">
                {isEn ? meta.labelEn : meta.labelEs}
              </p>

              {step.StepType === 'Hypothesis' && step.Content && (
                <RichStepContent content={step.Content.replace(/^ContractVersion:\s*[^\n]+\s*/i, '').trim() || step.Content} />
              )}

              {step.StepType === 'Hypothesis' && (
                <HypothesisQuestionCard sectionId={sectionId} personId={personId} step={step} isEn={isEn} />
              )}

              {step.StepType === 'Teaching' && (
                <>
                  {/* Scene text is rendered inside SyncedLectureScenePlayer itself (next
                      to its own image/audio) when there are Scenes — avoids showing the
                      narration twice (2026-11-09, mirrors capabilitystudio's demo view). */}
                  {!hasScenes && <RichStepContent content={teachingDisplayContent} />}

                  {webCitations.length > 0 && (
                    <div className="mt-4 rounded-xl border border-slate-200 bg-slate-50 p-3 text-xs dark:border-indigo-500/20 dark:bg-indigo-500/[0.06]">
                      <button
                        type="button"
                        onClick={() => setShowWebCitations((v) => !v)}
                        className="flex w-full items-center gap-1.5 text-left font-semibold text-slate-600 dark:text-indigo-300"
                      >
                        <Globe className="h-4 w-4 text-slate-500 dark:text-indigo-400" />
                        <span>{isEn ? 'Sources' : 'Fuentes'}</span>
                        <span className="rounded-full bg-slate-200 px-2 py-0.5 text-[10px] text-slate-600 dark:bg-indigo-500/20 dark:text-indigo-300">
                          {webCitations.length}
                        </span>
                        {showWebCitations ? (
                          <ChevronUp className="ml-auto h-3.5 w-3.5 text-slate-400" />
                        ) : (
                          <ChevronDown className="ml-auto h-3.5 w-3.5 text-slate-400" />
                        )}
                      </button>
                      {showWebCitations && (
                        <div className="mt-2 flex flex-wrap gap-1.5">
                          {webCitations.slice(0, 6).map((url, i) => {
                            try {
                              const host = new URL(url).hostname.replace(/^www\./, '');
                              return (
                                <a
                                  key={i}
                                  href={url}
                                  target="_blank"
                                  rel="noopener noreferrer"
                                  className="rounded-md bg-white px-2 py-0.5 text-[11px] text-sky-600 hover:underline dark:bg-white/[0.05] dark:text-sky-300"
                                  title={url}
                                >
                                  🔗 {host}
                                </a>
                              );
                            } catch {
                              return null;
                            }
                          })}
                        </div>
                      )}
                    </div>
                  )}

                  <div className="mt-6 flex flex-col sm:flex-row items-start sm:items-center justify-between gap-3 rounded-2xl border border-slate-200 bg-slate-50 p-4 dark:border-white/5 dark:bg-white/[0.02]">
                    <span className="text-xs text-slate-500 dark:text-slate-400">
                      {isEn ? 'You can move on whenever you like' : 'Puedes avanzar cuando quieras'}
                    </span>
                    {showQaProfessorStep && (
                      <button
                        type="button"
                        onClick={() => setTeachingQaModalOpen(true)}
                        className="inline-flex items-center gap-2 rounded-xl bg-gradient-to-r from-blue-600 to-indigo-600 px-4 py-2 text-xs font-semibold text-white shadow-md shadow-blue-500/20 transition-all hover:scale-[1.02] active:scale-[0.98]"
                      >
                        <MessageSquareText className="h-4 w-4" />
                        <span>{isEn ? 'Talk to Your Professor' : 'Habla con tu Profesor'}</span>
                      </button>
                    )}
                  </div>
                </>
              )}

              {step.StepType === 'ApplyYourKnowledge' && (
                step.StepDataJson ? (
                  <ApplyYourKnowledgeStep
                    stepId={step.StructuredLearningSectionStepId}
                    stepDataJson={step.StepDataJson}
                    personId={personId}
                    onComplete={onComplete}
                    isEn={isEn}
                    engramSessionId={engramSessionId}
                  />
                ) : (
                  <p className="mt-3 text-sm text-slate-500 dark:text-white/50">
                    {isEn
                      ? 'No practice exercises have been generated for this topic yet.'
                      : 'Aún no se han generado ejercicios de práctica para este tema.'}
                  </p>
                )
              )}

              {step.StepType === 'DeepDive' && step.StepDataJson && (
                <DeepDiveQuiz
                  sectionId={sectionId}
                  stepId={step.StructuredLearningSectionStepId}
                  stepDataJson={step.StepDataJson}
                  personId={personId}
                  onComplete={onComplete}
                  isEn={isEn}
                  engramSessionId={engramSessionId}
                  showDeepDiveAgentChat={showDeepDiveAgentChat}
                  enableDeepDiveAgentVoice={enableDeepDiveAgentVoice}
                />
              )}

              {step.StepType === 'Production' && showWorkplaceApplicationStep && (
                <WorkplaceApplicationStep
                  key={sectionId}
                  sectionId={sectionId}
                  personId={personId}
                  courseLanguage={courseLanguage}
                  onComplete={onComplete}
                  isEn={isEn}
                  isStudent={isStudent}
                  engramSessionId={engramSessionId}
                />
              )}

              {step.StepType === 'Recall' && (
                <RecallPractice sectionId={sectionId} personId={personId} onComplete={onComplete} isEn={isEn} engramSessionId={engramSessionId} onRegressToTeaching={onRegressToTeaching} />
              )}

              {step.StepType === 'Assessment' && (
                <AssessmentPractice
                  sectionId={sectionId}
                  personId={personId}
                  engramTitle={engramTitle}
                  tier={tier}
                  questionType={questionType}
                  onComplete={onComplete}
                  isEn={isEn}
                  engramSessionId={engramSessionId}
                />
              )}

              {step.StepType === 'Practice' && (
                <WorkplacePracticeStep sectionId={sectionId} personId={personId} isEn={isEn} />
              )}
            </div>
          </div>
          </div>
          </div>
        </>
      )}
    </div>
  );
}

function RichStepContent({ content }: { content: string }) {
  const blocks = normalizeRichBlocks(content);

  return (
    <div className="mt-6 max-w-4xl space-y-6 text-[16px] leading-8 text-slate-800 dark:text-slate-200 sm:text-[17px]">
      {blocks.map((block, index) => {
        const lines = block.split('\n').map((line) => line.trim()).filter(Boolean);
        const isList = lines.length > 0 && lines.every((line) => /^([-*]|\d+[.)])\s+/.test(line));
        const heading = lines.length === 1 && (/^#{1,3}\s+/.test(lines[0]) || (lines[0].length < 90 && /:$/.test(lines[0])));

        if (heading) {
          const text = lines[0].replace(/^#{1,3}\s+/, '');
          return <h3 key={index} className="pt-2 text-lg font-bold leading-7 text-slate-900 dark:text-white">{text}</h3>;
        }

        if (isList) {
          const ordered = /^\d+[.)]/.test(lines[0]);
          const List = ordered ? 'ol' : 'ul';
          return (
            <List key={index} className={`space-y-2 pl-6 ${ordered ? 'list-decimal' : 'list-disc'}`}>
              {lines.map((line, lineIndex) => (
                <li key={lineIndex} className="pl-1 text-slate-700 dark:text-slate-300">
                  {formatInlineText(line.replace(/^([-*]|\d+[.)])\s+/, ''))}
                </li>
              ))}
            </List>
          );
        }

        return (
          <p key={index} className="text-slate-700 dark:text-slate-300">
            {lines.map((line, lineIndex) => (
              <span key={lineIndex}>
                {lineIndex > 0 && <br />}
                {formatInlineText(line)}
              </span>
            ))}
          </p>
        );
      })}
    </div>
  );
}

function splitLongBlock(block: string): string[] {
  if (!block || block.length < 420) return [block];
  const sentences = block.match(/[^.!?]+[.!?]+(?=\s|$)/g)?.map((sentence) => sentence.trim()).filter(Boolean);
  if (!sentences || sentences.length < 3) return [block];
  const groups: string[] = [];
  for (let index = 0; index < sentences.length; index += 2) {
    groups.push(sentences.slice(index, index + 2).join(' '));
  }
  return groups;
}

function cleanEngramContent(raw: string): string {
  if (!raw) return '';
  return raw
    .replace(/^ContractVersion:\s*[^\n]+\s*/i, '')
    .replace(/\[(?:Descripci[óo]n\s+de\s+imagen|Image\s+description)[^\]]*\]/gi, '')
    .replace(/(?:^|\n)#{0,6}\s*(?:\d+\.\s*)?D?ETAILED\s+DESCRIPTION:?[\s\S]*?(?=(?:\n#{1,6}\s+[^\n]+|\n\[(?:Descripci|Image)|$))/gi, '')
    .replace(/(?:^|\n)#{0,6}\s*(?:\d+\.\s*)?VERBATIM\s+TRANSCRIPTION:?\s*/gi, '\n')
    .replace(/#{0,6}\s*(?:\d+\.\s*)?D?ETAILED\s+DESCRIPTION:?\s*/gi, '')
    .trim();
}

function normalizeRichBlocks(content: string): string[] {
  const cleaned = cleanEngramContent(content);
  const normalized = cleaned
    .replace(/\r\n/g, '\n')
    .replace(/\s+•\s+/g, '\n• ')
    .replace(/\s+(Why this matters)\s+/gi, '\n\n$1\n')
    .replace(/\s+(Next, connect)\s+/gi, '\n\n$1 ')
    .replace(/\s+(Foundations of AI:|What is generative AI\?|AI value also comes from other capabilities:|Responsible AI means)/g, '\n\n$1');

  return normalized
    .split(/\n\s*\n|\n/)
    .map((block) => block.trim())
    .filter(Boolean)
    .flatMap((block) => splitLongBlock(block));
}

function formatInlineText(value: string): ReactNode {
  const parts = value.split(/(\*\*[^*]+\*\*|__[^_]+__)/g);
  return parts.map((part, index) => {
    const bold = /^\*\*[^*]+\*\*$/.test(part) || /^__[^_]+__$/.test(part);
    return bold ? (
      <strong key={index} className="font-bold text-slate-900 dark:text-white">
        {part.slice(2, -2)}
      </strong>
    ) : (
      <span key={index}>{part}</span>
    );
  });
}

interface DeepDiveCard {
  Title: string;
  Text: string;
  Emoji?: string | null;
  IllustrationId?: string | null;
  IllustrationIds?: string[] | null;
}

/** Synced image+audio "storyboard" player for the Teaching step (2026-10-08) —
 * each scene gets its OWN short audio clip + OWN illustration (see
 * StructuredLearningProfessorLectureService), so swapping the image exactly when
 * the current clip ends gives perfect sync with zero timestamp alignment needed.
 * Auto-advances to the next scene on `onEnded`; manual Prev/Next also available.
 * Two-column "big image / scrolling text" layout (2026-11-09) — ported from
 * capabilitystudio's demo (read-only) view of this same player: the scene's
 * illustration stays large and pinned on the left, while the narration text +
 * audio controls live in a narrower, independently scrollable column on the
 * right (editing-only affordances like "generate alternate illustration" /
 * "delete scene" are Studio-only and intentionally not ported here). */
function SyncedLectureScenePlayer({
  sectionId,
  scenes,
  isAudioFinished,
  isEn,
  onSceneChange,
  onAllScenesFinished,
  onContinue,
  showContinue,
}: {
  sectionId?: string;
  scenes: { SceneIndex: number; Text: string; IllustrationId: string | null; AlternateIllustrationId?: string | null; AudioStoragePath: string | null }[];
  isAudioFinished: boolean;
  isEn: boolean;
  onSceneChange?: (index: number) => void;
  onAllScenesFinished: () => void;
  onContinue: () => void;
  showContinue: boolean;
}) {
  const [sceneIndex, setSceneIndex] = useState(0);
  const scene = scenes[sceneIndex];
  const isLastScene = sceneIndex === scenes.length - 1;

  useEffect(() => {
    onSceneChange?.(sceneIndex);
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [sceneIndex]);

  const audioUrl = `http://localhost:7071/api/studio/structured-learning/sections/${sectionId}/audio?scene=${sceneIndex}&v=${encodeURIComponent(scene?.AudioStoragePath ?? String(sceneIndex))}`;

  function goNext() {
    if (sceneIndex < scenes.length - 1) {
      setSceneIndex((i) => i + 1);
    } else {
      onAllScenesFinished();
    }
  }

  function goPrevious() {
    if (sceneIndex > 0) setSceneIndex((i) => i - 1);
  }

  if (!scene) return null;

  return (
    <div className="grid gap-4 lg:grid-cols-[3fr_2fr] lg:items-start rounded-2xl border border-sky-500/30 bg-sky-500/10 p-4">
      <div className="lg:sticky lg:top-20">
        {(scene.IllustrationId || scene.AlternateIllustrationId) && (
          // When there are two images (real video frame + AI-generated
          // illustration), stack them one above the other — matching
          // Studio's demo/edit scene player — instead of side by side, so
          // each stays as large as possible.
          <div className={scene.AlternateIllustrationId ? 'flex flex-col gap-2' : undefined}>
            {scene.IllustrationId && (
              <ZoomableIllustration
                illustrationId={scene.IllustrationId}
                alt=""
                className={
                  scene.AlternateIllustrationId
                    ? 'h-[42vh] sm:h-[44vh] lg:h-[46vh] w-full rounded-xl bg-slate-950/50 object-contain object-center'
                    : 'h-[60vh] sm:h-[70vh] lg:h-[82vh] w-full rounded-xl bg-slate-950/50 object-contain object-center'
                }
              />
            )}
            {scene.AlternateIllustrationId && (
              <div className="relative">
                <ZoomableIllustration
                  illustrationId={scene.AlternateIllustrationId}
                  alt=""
                  className="h-[42vh] sm:h-[44vh] lg:h-[46vh] w-full rounded-xl bg-slate-950/50 object-contain object-center"
                />
                <span className="absolute left-1.5 top-1.5 flex items-center gap-1 rounded-full bg-violet-500/80 px-2 py-0.5 text-[10px] font-semibold text-white">
                  <Sparkles className="h-3 w-3" /> {isEn ? 'AI-generated illustration' : 'Ilustración generada por IA'}
                </span>
              </div>
            )}
          </div>
        )}
      </div>

      <div className="flex flex-col gap-3 lg:h-[82vh]">
        <div className="flex items-center justify-between gap-2">
          <div className="flex items-center gap-2 min-w-0">
            <Volume2 className="h-4 w-4 shrink-0 text-sky-600 dark:text-sky-400" />
            <span className="text-sm font-semibold text-sky-800 dark:text-sky-300 truncate">
              {isEn ? 'Pre-recorded Neural Lecture' : 'Clase Magistral con Voz Neuronal'}
            </span>
          </div>
          <span className="shrink-0 rounded-full bg-sky-100 border border-sky-300 px-2.5 py-0.5 text-[11px] font-medium text-sky-800 dark:bg-sky-500/20 dark:border-sky-500/40 dark:text-sky-300">
            {sceneIndex + 1} / {scenes.length}
          </span>
        </div>

        {/* Prev/Next pinned right at the top of this column — immediately
            visible without scrolling past the (potentially long) narration
            text below. */}
        <div className="flex items-center gap-2">
          <button
            type="button"
            onClick={goPrevious}
            disabled={sceneIndex === 0}
            className="inline-flex flex-1 items-center justify-center gap-1.5 rounded-lg border border-sky-500/40 bg-sky-500/10 px-4 py-2.5 text-sm font-semibold text-sky-700 dark:text-sky-200 hover:bg-sky-500/20 disabled:opacity-30 disabled:cursor-not-allowed"
          >
            ← {isEn ? 'Back' : 'Atrás'}
          </button>
          <button
            type="button"
            onClick={goNext}
            className="inline-flex flex-1 items-center justify-center gap-1.5 rounded-lg border border-sky-500/50 bg-sky-500/20 px-4 py-2.5 text-sm font-semibold text-sky-900 dark:text-sky-100 hover:bg-sky-500/30"
          >
            {isLastScene ? (isEn ? 'Finish' : 'Terminar') : (isEn ? 'Next' : 'Siguiente')} →
          </button>
        </div>

        {scene.Text && (
          // Only the narration text scrolls (flex-1 + overflow-y-auto); the
          // audio player and prev/next/continue controls stay pinned in
          // view at all times, matching the fixed image on the left.
          <div className="flex-1 min-h-0 overflow-y-auto pr-1 text-xs leading-relaxed text-slate-700 dark:text-slate-300">
            <RichStepContent content={scene.Text} />
          </div>
        )}

        <audio key={audioUrl} controls autoPlay className="w-full h-10 rounded-lg accent-sky-500" src={audioUrl} onEnded={goNext}>
          {isEn ? 'Your browser does not support audio playback.' : 'Tu navegador no soporta reproducción de audio.'}
        </audio>

        {isAudioFinished ? (
          showContinue ? (
            <button
              type="button"
              onClick={onContinue}
              className="inline-flex items-center justify-center gap-1.5 rounded-lg bg-sky-500 px-4 py-2 text-sm font-semibold text-white shadow-lg shadow-sky-500/30 hover:bg-sky-400 cursor-pointer transition-colors"
            >
              <span>{isEn ? 'Go to Q&A' : 'Ir a Q&A'}</span>
              <ArrowRight className="h-4 w-4" />
            </button>
          ) : (
            <span className="text-sky-700 dark:text-sky-300 font-medium flex items-center gap-1 pt-1 text-xs border-t border-sky-500/20">
              <Check className="h-3.5 w-3.5" /> {isEn ? 'Lecture completed' : 'Clase terminada'}
            </span>
          )
        ) : (
          <span className="text-slate-500 dark:text-slate-400 flex items-center gap-1">
            <Lock className="h-3.5 w-3.5" /> {isEn ? 'Listen to continue' : 'Escucha para continuar'}
          </span>
        )}
      </div>
    </div>
  );
}

function StepIllustration({ stepDataJson, className, onImageClick }: { stepDataJson: string | null; className?: string; onImageClick?: () => void }) {
  if (!stepDataJson) return null;
  let illustrationId: string | null = null;
  try {
    illustrationId = (JSON.parse(stepDataJson) as { IllustrationId?: string | null }).IllustrationId ?? null;
  } catch {
    return null;
  }
  if (!illustrationId) return null;

  return (
    <ZoomableIllustration
      illustrationId={illustrationId}
      alt=""
      className={className ?? 'h-72 w-full rounded-xl bg-slate-950/50 object-contain object-center'}
      onImageClick={onImageClick}
    />
  );
}

async function downloadImageFile(url: string, filename = 'lesson-illustration.png') {
  try {
    const res = await fetch(url);
    if (!res.ok) throw new Error('Fetch failed');
    const blob = await res.blob();
    const blobUrl = URL.createObjectURL(blob);
    const link = document.createElement('a');
    link.href = blobUrl;
    link.download = filename;
    document.body.appendChild(link);
    link.click();
    document.body.removeChild(link);
    URL.revokeObjectURL(blobUrl);
  } catch {
    const link = document.createElement('a');
    link.href = url;
    link.download = filename;
    link.target = '_blank';
    document.body.appendChild(link);
    link.click();
    document.body.removeChild(link);
  }
}

/** Like ZoomableIllustration but for images served by an arbitrary absolute URL
 * (e.g. the CQI Type 6 example images), not an internal illustrationId. */
function ZoomableIllustration({ illustrationId, alt, className, onImageClick }: { illustrationId: string; alt: string; className: string; onImageClick?: () => void }) {
  const [open, setOpen] = useState(false);

  useEffect(() => {
    if (!open) return;
    const handleKeyDown = (event: KeyboardEvent) => {
      if (event.key === 'Escape') setOpen(false);
    };
    window.addEventListener('keydown', handleKeyDown);
    return () => window.removeEventListener('keydown', handleKeyDown);
  }, [open]);

  const src = apiImageUrl(`/illustrations/structured-learning/${illustrationId}/image`);
  const filename = `${(alt ? alt.replace(/[^a-zA-Z0-9_-]/g, '_').slice(0, 50) : 'illustration') || 'illustration'}.png`;

  return (
    <div className="group relative block w-full">
      <button
        type="button"
        onClick={() => (onImageClick ? onImageClick() : setOpen(true))}
        className="block w-full cursor-zoom-in"
        aria-label="Enlarge image"
      >
        <img src={src} alt={alt} className={className} />
        <span className="pointer-events-none absolute bottom-2 right-2 rounded-lg bg-black/65 px-2 py-1 text-[10px] font-semibold text-white opacity-0 transition group-hover:opacity-100">
          Enlarge
        </span>
      </button>
      <button
        type="button"
        onClick={(e) => {
          e.stopPropagation();
          e.preventDefault();
          void downloadImageFile(src, filename);
        }}
        title="Download / Save image to local file"
        className="absolute top-2 right-2 z-10 flex items-center gap-1.5 rounded-lg border border-white/20 bg-slate-900/85 px-2.5 py-1 text-[11px] font-medium text-slate-200 shadow-md backdrop-blur-xs opacity-0 transition hover:bg-slate-800 hover:text-white group-hover:opacity-100 cursor-pointer"
        aria-label="Save image to local file"
      >
        <Download className="h-3.5 w-3.5" />
        <span>Save image</span>
      </button>
      {open && (
        <div
          className="fixed inset-0 z-[70] flex items-center justify-center bg-black/85 p-4 backdrop-blur-sm"
          role="dialog"
          aria-modal="true"
          onClick={() => setOpen(false)}
        >
          <div className="relative flex max-h-[95vh] max-w-[95vw] items-center justify-center" onClick={(event) => event.stopPropagation()}>
            <img src={src} alt={alt} className="max-h-[90vh] max-w-[92vw] rounded-xl object-contain shadow-2xl" />
            <button
              type="button"
              onClick={(event) => {
                event.stopPropagation();
                void downloadImageFile(src, filename);
              }}
              className="absolute -top-2 right-12 flex items-center gap-1.5 rounded-full border border-white/20 bg-slate-900 px-3.5 py-1.5 text-xs font-medium text-white shadow-lg hover:bg-slate-800 cursor-pointer"
              aria-label="Download image"
            >
              <Download className="h-3.5 w-3.5" />
              <span>Download</span>
            </button>
            <button
              type="button"
              onClick={() => setOpen(false)}
              className="absolute -right-2 -top-2 rounded-full border border-white/20 bg-slate-900 p-2 text-white shadow-lg hover:bg-slate-800 cursor-pointer"
              aria-label="Close"
            >
              <X className="h-4 w-4" />
            </button>
          </div>
        </div>
      )}
    </div>
  );
}

interface ApplyYourKnowledgeCard {
  Title: string;
  ProblemStatement: string;
  SolutionText: string;
  ReflectionPrompt?: string | null;
  IllustrationId?: string | null;
}

/** Splits a (possibly run-on) block of text into separate paragraphs.
 * Prefers real newlines; falls back to breaking before "Step N —" labels or
 * "1)"/"2)" numbered-list markers when the AI (or older content) produced
 * everything on one line. */
function splitTextIntoParagraphs(text: string): string[] {
  const byNewline = text
    .split(/\n+/)
    .map((s) => s.trim())
    .filter(Boolean);
  if (byNewline.length > 1) return byNewline;
  const byLabel = text
    .split(/(?=Step\s*\d+\s*[—:-])|(?<!^)\s(?=\d+\)\s)/gi)
    .map((s) => s.trim())
    .filter(Boolean);
  return byLabel.length > 1 ? byLabel : [text];
}

/** Renders text as separate, readable paragraphs instead of one dense wall
 * of text, bolding a leading "Step N —" or "N)" label when present. */
function FormattedParagraphText({ text, paragraphClassName }: { text: string; paragraphClassName: string }) {
  const paragraphs = splitTextIntoParagraphs(text);
  return (
    <div className="space-y-3">
      {paragraphs.map((paragraph, index) => {
        const match = paragraph.match(/^(Step\s*\d+\s*[—:-]|\d+\))\s*(.*)$/is);
        return (
          <p key={index} className={paragraphClassName}>
            {match ? (
              <>
                <span className="font-bold">{match[1]}</span> {match[2]}
              </>
            ) : (
              paragraph
            )}
          </p>
        );
      })}
    </div>
  );
}

/** Apply Your Knowledge step (2026-11-30) — replaces the old "Problem Solving"
 * naming/idea. AI presents a situation + its illustration, a "Show how to
 * apply it" button reveals the worked solution + an optional reflection
 * prompt, mirroring Studio's ApplyYourKnowledgeViewer reveal-button pattern.
 * One card at a time; onComplete fires after the last card. Generously
 * spaced/large text and a big image per the "no fonts muy pequeños, que se
 * vea bien el texto" styling requirement. */
function ApplyYourKnowledgeStep({
  stepId,
  stepDataJson,
  personId,
  onComplete,
  isEn,
  engramSessionId,
}: {
  stepId: string;
  stepDataJson: string;
  personId: string;
  onComplete: () => void;
  isEn: boolean;
  engramSessionId?: string;
}) {
  let cards: ApplyYourKnowledgeCard[] = [];
  try {
    cards = JSON.parse(stepDataJson) as ApplyYourKnowledgeCard[];
  } catch {
    cards = [];
  }

  const completedRef = useRef(false);
  const [cardIndex, setCardIndex] = useState(0);
  const [revealed, setRevealed] = useState(false);
  const [cardTalkMode, setCardTalkMode] = useState<'voice' | 'text'>('text');

  const markCompleteOnce = () => {
    if (!completedRef.current) {
      completedRef.current = true;
      onComplete();
    }
  };

  if (cards.length === 0) return null;

  const card = cards[Math.min(cardIndex, cards.length - 1)];
  const isLast = cardIndex >= cards.length - 1;

  return (
    <div className="mt-3 space-y-4">
      {cards.length > 1 && (
        <div className="flex flex-wrap gap-1.5">
          {cards.map((c, index) => (
            <button
              key={index}
              type="button"
              onClick={() => {
                setCardIndex(index);
                setRevealed(false);
              }}
              title={c.Title}
              className={`flex h-7 min-w-[1.75rem] items-center justify-center rounded-full border px-2 text-[11px] font-bold transition ${
                index === cardIndex
                  ? 'border-indigo-500 bg-indigo-50 text-indigo-700 dark:border-indigo-400 dark:bg-indigo-500/20 dark:text-indigo-200 shadow-xs'
                  : 'border-slate-200 bg-white text-slate-600 hover:bg-slate-50 dark:border-white/10 dark:bg-white/[0.02] dark:text-slate-400 dark:hover:bg-white/[0.06]'
              }`}
            >
              {index + 1}
            </button>
          ))}
        </div>
      )}

      <div className="overflow-hidden rounded-2xl border border-slate-200 bg-slate-50/60 dark:border-white/10 dark:bg-white/[0.03]">
        {card.IllustrationId && (
          <ZoomableIllustration
            illustrationId={card.IllustrationId}
            alt={card.Title}
            className="max-h-[32rem] min-h-[20rem] w-full bg-slate-100 object-contain object-center dark:bg-black/20"
          />
        )}
        <div className="space-y-4 p-5">
          <p className="text-lg font-bold text-slate-900 dark:text-white">{card.Title}</p>

          <div className="space-y-1.5">
            <div className="flex items-center gap-1.5 text-xs font-bold uppercase tracking-wide text-slate-500 dark:text-slate-400">
              <Sparkles className="h-3.5 w-3.5" />
              {isEn ? 'Situation' : 'Situación'}
            </div>
            <FormattedParagraphText text={card.ProblemStatement} paragraphClassName="text-base leading-relaxed text-slate-700 dark:text-slate-300" />
          </div>

          {!revealed ? (
            <button
              type="button"
              onClick={() => setRevealed(true)}
              className="inline-flex items-center gap-1.5 rounded-xl bg-gradient-to-r from-indigo-600 to-purple-600 px-4 py-2 text-sm font-semibold text-white shadow-md shadow-indigo-500/20 transition hover:brightness-110"
            >
              <Lightbulb className="h-4 w-4" /> {isEn ? 'Show how to apply it' : 'Ver cómo aplicarlo'}
            </button>
          ) : (
            <div className="space-y-2 rounded-xl border border-blue-200 bg-blue-50 p-4 dark:border-blue-400/30 dark:bg-blue-500/[0.1]">
              <div className="flex items-center gap-1.5 text-xs font-bold uppercase tracking-wide text-blue-700 dark:text-blue-300">
                <CheckCircle2 className="h-3.5 w-3.5" />
                {isEn ? 'How to apply the knowledge' : 'Cómo aplicar el conocimiento'}
              </div>
              <FormattedParagraphText text={card.SolutionText} paragraphClassName="text-base leading-relaxed text-blue-900 dark:text-blue-100" />
              {card.ReflectionPrompt && (
                <p className="whitespace-pre-wrap text-sm italic leading-relaxed text-slate-600 dark:text-sky-300">{card.ReflectionPrompt}</p>
              )}
            </div>
          )}

          {revealed && (
            <div className="space-y-2 border-t border-slate-200 pt-4 dark:border-white/10">
              <div className="flex items-center gap-1.5 text-xs font-bold uppercase tracking-wide text-indigo-600 dark:text-indigo-300">
                <MessageSquareText className="h-3.5 w-3.5" />
                {isEn ? 'Ask about this situation' : 'Pregunta sobre esta situación'}
              </div>
              <div className="flex gap-2">
                <button
                  type="button"
                  onClick={() => setCardTalkMode('voice')}
                  className={`flex-1 rounded-lg py-1.5 text-[11px] font-semibold transition-all ${
                    cardTalkMode === 'voice'
                      ? 'bg-gradient-to-r from-indigo-600 to-purple-600 text-white shadow-sm'
                      : 'border border-indigo-200 text-slate-600 hover:bg-indigo-50 dark:border-indigo-500/20 dark:text-slate-300 dark:hover:bg-indigo-500/10'
                  }`}
                >
                  {isEn ? 'Voice Professor' : 'Profesor de Voz'}
                </button>
                <button
                  type="button"
                  onClick={() => setCardTalkMode('text')}
                  className={`flex-1 rounded-lg py-1.5 text-[11px] font-semibold transition-all ${
                    cardTalkMode === 'text'
                      ? 'bg-gradient-to-r from-indigo-600 to-purple-600 text-white shadow-sm'
                      : 'border border-indigo-200 text-slate-600 hover:bg-indigo-50 dark:border-indigo-500/20 dark:text-slate-300 dark:hover:bg-indigo-500/10'
                  }`}
                >
                  {isEn ? 'Text Professor' : 'Profesor de Texto'}
                </button>
              </div>

              {cardTalkMode === 'voice' ? (
                <VoiceTutorAgent
                  structuredLearningSectionStepId={stepId}
                  exampleCardIndex={cardIndex}
                  isQaMode
                  autoConnect={false}
                  compact
                  engramSessionId={engramSessionId}
                />
              ) : (
                <ProfessorTextChat
                  structuredLearningSectionStepId={stepId}
                  personId={personId}
                  isEn={isEn}
                  exampleCardIndex={cardIndex}
                  engramSessionId={engramSessionId}
                />
              )}
            </div>
          )}
        </div>
      </div>

      <div className="flex items-center justify-between gap-3 pt-2">
        <button
          type="button"
          disabled={cardIndex === 0}
          onClick={() => {
            setCardIndex((i) => Math.max(0, i - 1));
            setRevealed(false);
          }}
          className="rounded-xl border border-slate-200 bg-white px-3.5 py-1.5 text-xs font-semibold text-slate-700 hover:bg-slate-50 disabled:cursor-not-allowed disabled:opacity-30 dark:border-white/10 dark:bg-white/[0.03] dark:text-slate-300 dark:hover:bg-white/[0.06]"
        >
          {isEn ? 'Previous' : 'Anterior'}
        </button>
        {!isLast ? (
          <button
            type="button"
            disabled={!revealed}
            onClick={() => {
              setCardIndex((i) => Math.min(cards.length - 1, i + 1));
              setRevealed(false);
            }}
            className="rounded-xl border border-slate-200 bg-white px-3.5 py-1.5 text-xs font-semibold text-slate-700 hover:bg-slate-50 disabled:cursor-not-allowed disabled:opacity-30 dark:border-white/10 dark:bg-white/[0.03] dark:text-slate-300 dark:hover:bg-white/[0.06]"
          >
            {isEn ? 'Next' : 'Siguiente'}
          </button>
        ) : (
          <button
            type="button"
            disabled={!revealed}
            onClick={() => markCompleteOnce()}
            className="rounded-xl bg-gradient-to-r from-indigo-600 to-purple-600 px-4 py-1.5 text-xs font-bold text-white shadow-md shadow-indigo-500/20 transition hover:brightness-110 disabled:cursor-not-allowed disabled:opacity-40"
          >
            {isEn ? 'Continue' : 'Continuar'}
          </button>
        )}
      </div>
    </div>
  );
}

function DeepDiveQuiz({
  stepId,
  stepDataJson,
  personId,
  onComplete,
  isEn,
  engramSessionId,
  showDeepDiveAgentChat,
  enableDeepDiveAgentVoice,
}: {
  sectionId?: string;
  stepId: string;
  stepDataJson: string;
  personId: string;
  onComplete: () => void;
  isEn: boolean;
  engramSessionId?: string;
  showDeepDiveAgentChat: boolean;
  /** Course design toggle (2026-10-06), designer-only — when false, the
   * Deep Dive agent chat is TEXT-ONLY, no voice tab offered. */
  enableDeepDiveAgentVoice: boolean;
}) {
  let cards: DeepDiveCard[] = [];
  try {
    cards = JSON.parse(stepDataJson) as DeepDiveCard[];
  } catch {
    cards = [];
  }

  const completedRef = useRef(false);
  const [cardIndex, setCardIndex] = useState(0);
  const [cardTalkMode, setCardTalkMode] = useState<'voice' | 'text'>(enableDeepDiveAgentVoice ? 'voice' : 'text');

  const markCompleteOnce = () => {
    if (!completedRef.current) {
      completedRef.current = true;
      onComplete();
    }
  };

  if (cards.length === 0) return null;

  const freeCard = cards[Math.min(cardIndex, cards.length - 1)];
  return (
    <div className="mt-3 space-y-3">
      {cards.length > 1 && (
        <div className="flex flex-wrap gap-1.5">
          {cards.map((c, index) => (
            <button
              key={index}
              type="button"
              onClick={() => setCardIndex(index)}
              title={c.Title}
              className={`flex h-7 min-w-[1.75rem] items-center justify-center rounded-full border px-2 text-[11px] font-bold transition ${
                index === cardIndex
                  ? 'border-indigo-500 bg-indigo-50 text-indigo-700 dark:border-indigo-400 dark:bg-indigo-500/20 dark:text-indigo-200 shadow-xs'
                  : 'border-slate-200 bg-white text-slate-600 hover:bg-slate-50 dark:border-white/10 dark:bg-white/[0.02] dark:text-slate-400 dark:hover:bg-white/[0.06]'
              }`}
            >
              {index + 1}
            </button>
          ))}
        </div>
      )}
      <div className="rounded-2xl border border-slate-200 bg-slate-50/60 p-5 dark:border-white/10 dark:bg-white/[0.03]">
        {freeCard.IllustrationIds && freeCard.IllustrationIds.length > 0 ? (
          <div className="mb-3 grid grid-cols-1 gap-2 sm:grid-cols-2">
            {freeCard.IllustrationIds.map((id, i) => (
              <div key={id} className="space-y-1">
                <ZoomableIllustration
                  illustrationId={id}
                  alt={`${freeCard.Title} — step ${i + 1}`}
                  className="h-auto max-h-48 w-full rounded-xl object-contain bg-slate-100 dark:bg-black/20"
                />
                <p className="text-center text-[11px] font-medium text-slate-500 dark:text-slate-400">Step {i + 1}</p>
              </div>
            ))}
          </div>
        ) : freeCard.IllustrationId ? (
          <ZoomableIllustration
            illustrationId={freeCard.IllustrationId}
            alt={freeCard.Title}
            className="mb-3 h-auto max-h-72 w-full rounded-xl object-contain bg-slate-100 dark:bg-black/20"
          />
        ) : (
          freeCard.Emoji && <div className="mb-3 text-3xl leading-none">{freeCard.Emoji}</div>
        )}
        <p className="text-base font-bold text-slate-900 dark:text-white">{freeCard.Title}</p>
        <p className="mt-1.5 whitespace-pre-wrap text-sm leading-relaxed text-slate-700 dark:text-slate-300">{freeCard.Text}</p>

        <div className="mt-3 flex gap-2">
          {showDeepDiveAgentChat && enableDeepDiveAgentVoice && (
            <>
              <button
                type="button"
                onClick={() => setCardTalkMode('voice')}
                className={`flex-1 rounded-lg py-1.5 text-[11px] font-semibold transition-all ${
                  cardTalkMode === 'voice'
                    ? 'bg-gradient-to-r from-indigo-600 to-purple-600 text-white shadow-sm'
                    : 'border border-indigo-200 text-slate-600 hover:bg-indigo-50 dark:border-indigo-500/20 dark:text-slate-300 dark:hover:bg-indigo-500/10'
                }`}
              >
                {isEn ? 'Voice Professor' : 'Profesor de Voz'}
              </button>
              <button
                type="button"
                onClick={() => setCardTalkMode('text')}
                className={`flex-1 rounded-lg py-1.5 text-[11px] font-semibold transition-all ${
                  cardTalkMode === 'text'
                    ? 'bg-gradient-to-r from-indigo-600 to-purple-600 text-white shadow-sm'
                    : 'border border-indigo-200 text-slate-600 hover:bg-indigo-50 dark:border-indigo-500/20 dark:text-slate-300 dark:hover:bg-indigo-500/10'
                }`}
              >
                {isEn ? 'Text Professor' : 'Profesor de Texto'}
              </button>
            </>
          )}
        </div>

        {showDeepDiveAgentChat && (
          enableDeepDiveAgentVoice && cardTalkMode === 'voice' ? (
            <VoiceTutorAgent
              structuredLearningSectionStepId={stepId}
              exampleCardIndex={cardIndex}
              reviewOnly
              autoConnect={false}
              compact
              engramSessionId={engramSessionId}
            />
          ) : (
            <div className="mt-3">
              <ProfessorTextChat
                structuredLearningSectionStepId={stepId}
                personId={personId}
                isEn={isEn}
                exampleCardIndex={cardIndex}
                engramSessionId={engramSessionId}
              />
            </div>
          )
        )}
      </div>
      <div className="flex items-center justify-between gap-3 pt-2">
        <button
          type="button"
          disabled={cardIndex === 0}
          onClick={() => setCardIndex((i) => Math.max(0, i - 1))}
          className="rounded-xl border border-slate-200 bg-white px-3.5 py-1.5 text-xs font-semibold text-slate-700 hover:bg-slate-50 disabled:cursor-not-allowed disabled:opacity-30 dark:border-white/10 dark:bg-white/[0.03] dark:text-slate-300 dark:hover:bg-white/[0.06]"
        >
          {isEn ? 'Previous' : 'Anterior'}
        </button>
        {cardIndex < cards.length - 1 ? (
          <button
            type="button"
            onClick={() => setCardIndex((i) => Math.min(cards.length - 1, i + 1))}
            className="rounded-xl border border-slate-200 bg-white px-3.5 py-1.5 text-xs font-semibold text-slate-700 hover:bg-slate-50 dark:border-white/10 dark:bg-white/[0.03] dark:text-slate-300 dark:hover:bg-white/[0.06]"
          >
            {isEn ? 'Next' : 'Siguiente'}
          </button>
        ) : (
          <button
            type="button"
            onClick={() => markCompleteOnce()}
            className="rounded-xl bg-gradient-to-r from-indigo-600 to-purple-600 px-4 py-1.5 text-xs font-bold text-white shadow-md shadow-indigo-500/20 transition hover:brightness-110"
          >
            {isEn ? 'Continue' : 'Continuar'}
          </button>
        )}
      </div>
    </div>
  );
}

function RecallPractice({
  sectionId,
  personId,
  onComplete,
  isEn,
  engramSessionId,
  onRegressToTeaching,
}: {
  sectionId: string;
  personId: string;
  onComplete: () => void;
  isEn: boolean;
  engramSessionId?: string;
  onRegressToTeaching: () => void;
}) {
  const startedRef = useRef(false);
  const completedRef = useRef(false);
  const [question, setQuestion] = useState<string | null>(null);
  const [response, setResponse] = useState('');
  const [submitting, setSubmitting] = useState(false);
  const [attemptsUsed, setAttemptsUsed] = useState(0);
  const [itemsMastered, setItemsMastered] = useState(0);
  const [itemsRequired, setItemsRequired] = useState(3);
  const [complete, setComplete] = useState(false);
  const [lastMastered, setLastMastered] = useState<boolean | null>(null);
  const [regressingToTeaching, setRegressingToTeaching] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const markCompleteOnce = () => {
    setComplete(true);
    if (!completedRef.current) {
      completedRef.current = true;
      onComplete();
    }
  };

  useEffect(() => {
    if (startedRef.current || !personId) return;
    startedRef.current = true;
    getStructuredLearningRecallState(sectionId, personId, engramSessionId)
      .then((result) => {
        setQuestion(result.NextQuestion);
        setItemsRequired(result.ItemsRequired);
        setItemsMastered(result.ItemsMastered);
        setAttemptsUsed(result.AttemptsUsedForItem);
        if (result.Complete) markCompleteOnce();
      })
      .catch((err) => setError(err instanceof Error ? err.message : String(err)));
  }, [sectionId, personId]);

  // Exhausted every attempt without mastering the item (2026-10-06): the
  // backend has already wiped this student's Recall progress for the
  // section, so there is no "next question" to show — send them back to
  // Learn to review instead, same as reading "ItemFailed" used to promise
  // in the docs but never actually did for this runtime.
  useEffect(() => {
    if (!regressingToTeaching) return;
    const timer = setTimeout(() => onRegressToTeaching(), 2600);
    return () => clearTimeout(timer);
  }, [regressingToTeaching, onRegressToTeaching]);

  async function handleSubmit() {
    if (!response.trim()) return;
    setSubmitting(true);
    setError(null);
    try {
      const result = await submitStructuredLearningRecallAttempt(sectionId, personId, response, engramSessionId);
      setItemsMastered(result.ItemsMastered);
      setItemsRequired(result.ItemsRequired);
      setAttemptsUsed(result.AttemptsUsedForItem);
      setLastMastered(result.MasteredThisAttempt);
      setResponse('');
      if (result.ItemFailed) {
        setRegressingToTeaching(true);
        setQuestion(null);
        return;
      }
      setQuestion(result.NextQuestion);
      if (result.Complete) {
        markCompleteOnce();
      } else {
        setComplete(false);
      }
    } catch (err) {
      setError(err instanceof Error ? err.message : String(err));
    } finally {
      setSubmitting(false);
    }
  }

  if (error) return <p className="mt-3 text-sm text-red-300">{error}</p>;

  if (regressingToTeaching) {
    return (
      <div className="mt-3 flex items-center gap-2 rounded-xl border border-amber-200 bg-amber-50 p-3 text-sm text-amber-800 dark:border-amber-400/30 dark:bg-amber-500/10 dark:text-amber-200">
        <Loader2 className="h-4 w-4 animate-spin" />
        {isEn
          ? "You've used all your attempts without mastering this yet - taking you back to Learn to review before trying again."
          : 'Usaste todos tus intentos sin lograrlo todavia - te llevamos de regreso a Learn para repasar antes de volver a intentarlo.'}
      </div>
    );
  }

  if (complete) {
    return (
      <div className="mt-3 flex items-center gap-2 rounded-xl border border-emerald-200 bg-emerald-50 p-3 text-sm text-emerald-800 dark:border-emerald-400/30 dark:bg-emerald-500/10 dark:text-emerald-200">
        <CheckCircle2 className="h-4 w-4" /> {isEn ? 'Recall completed! Great work.' : '¡Evocación completada! Excelente trabajo.'}
      </div>
    );
  }

  if (!question) {
    return (
      <div className="flex items-center gap-2 p-4 text-xs text-slate-400">
        <Loader2 className="h-4 w-4 animate-spin" /> {isEn ? 'Preparing active recall question...' : 'Preparando pregunta de evocación...'}
      </div>
    );
  }

  return (
    <div className="mt-3 space-y-3">
      <p className="text-xs font-semibold uppercase tracking-wider text-slate-500 dark:text-slate-400">
        {isEn ? `Attempt ${attemptsUsed + 1} of ${RECALL_MAX_ATTEMPTS}` : `Intento ${attemptsUsed + 1} de ${RECALL_MAX_ATTEMPTS}`}
      </p>
      <div className="flex items-center gap-2">
        <div className="h-2 flex-1 overflow-hidden rounded-full bg-slate-200 dark:bg-white/10">
          <div
            className="h-full rounded-full bg-fuchsia-500 transition-all"
            style={{ width: `${Math.min(100, (itemsMastered / itemsRequired) * 100)}%` }}
          />
        </div>
        <span className="text-xs font-semibold text-slate-600 dark:text-slate-400">
          {itemsMastered} / {itemsRequired} {isEn ? 'mastered' : 'dominados'}
        </span>
      </div>
      {lastMastered === true && (
        <p className="text-xs font-bold text-emerald-700 dark:text-emerald-300">{isEn ? '✓ Great explanation!' : '✓ ¡Excelente explicación!'}</p>
      )}
      {lastMastered === false && (
        <p className="text-xs font-semibold text-amber-700 dark:text-amber-300">
          {isEn
            ? 'Not quite yet - try again, covering the point(s) you missed.'
            : 'Aun no - intenta de nuevo, cubriendo los puntos que te faltaron.'}
        </p>
      )}
      <p className="text-sm font-medium leading-relaxed text-slate-800 dark:text-slate-200">{question}</p>
      <textarea
        value={response}
        onChange={(e) => setResponse(e.target.value)}
        rows={3}
        placeholder={isEn ? 'Explain in your own words...' : 'Explica con tus propias palabras...'}
        className="w-full rounded-2xl border border-slate-200 bg-white p-3.5 text-sm text-slate-900 placeholder:text-slate-400 focus:border-indigo-500 focus:ring-1 focus:ring-indigo-500 focus:outline-none dark:border-white/10 dark:bg-slate-950/40 dark:text-white dark:placeholder:text-slate-500"
      />
      <button
        type="button"
        onClick={handleSubmit}
        disabled={submitting || !response.trim()}
        className="inline-flex items-center gap-2 rounded-xl bg-gradient-to-r from-fuchsia-600 to-pink-600 px-5 py-2.5 text-sm font-bold text-white shadow-md shadow-fuchsia-500/20 transition hover:brightness-110 disabled:opacity-50"
      >
        {submitting ? <Loader2 className="h-4 w-4 animate-spin" /> : <Send className="h-4 w-4" />}
        {isEn ? 'Submit Explanation' : 'Enviar Explicación'}
      </button>
    </div>
  );
}

function AssessmentPractice({
  sectionId,
  personId,
  engramTitle,
  tier,
  questionType,
  onComplete,
  isEn,
  engramSessionId,
}: {
  sectionId: string;
  personId: string;
  engramTitle?: string;
  tier?: string;
  questionType: string;
  onComplete: () => void;
  isEn: boolean;
  engramSessionId?: string;
}) {
  const completedRef = useRef(false);
  const [round, setRound] = useState<StructuredLearningAssessmentRoundState | null | undefined>(undefined);
  const [selectedOption, setSelectedOption] = useState<number | null>(null);
  const [openAnswer, setOpenAnswer] = useState('');
  const [submitting, setSubmitting] = useState(false);
  const [lastGrade, setLastGrade] = useState<{ Correctness: string; Feedback: string } | null>(null);
  const [roundResult, setRoundResult] = useState<{ Passed: boolean; FinalScore: number } | null>(null);
  const [gamificationBundle, setGamificationBundle] = useState<GamificationRewardBundleDto | null>(null);
  const [showReflection, setShowReflection] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const passed =
    round && !round.CurrentQuestion ? (roundResult?.Passed ?? round.Status === 'Passed') : false;

  useEffect(() => {
    if (passed && !completedRef.current) {
      completedRef.current = true;
      onComplete();
    }
  }, [passed, onComplete]);

  useEffect(() => {
    if (!personId) return;
    getActiveStructuredLearningAssessmentRound(sectionId, personId)
      .then((active) => setRound(active))
      .catch((err) => setError(err instanceof Error ? err.message : String(err)));
  }, [sectionId, personId]);

  async function handleStart() {
    setSubmitting(true);
    setError(null);
    try {
      const state = await startStructuredLearningAssessmentRound(sectionId, personId, engramSessionId);
      setRound(state);
      setRoundResult(null);
      setLastGrade(null);
    } catch (err) {
      setError(err instanceof Error ? err.message : String(err));
    } finally {
      setSubmitting(false);
    }
  }

  async function handleSubmitAnswer() {
    if (!round?.CurrentQuestion) return;
    const isMultipleChoice = questionType === 'MultipleChoice';
    if (isMultipleChoice && selectedOption === null) return;
    if (!isMultipleChoice && !openAnswer.trim()) return;
    const answer = isMultipleChoice ? String(selectedOption) : openAnswer;

    setSubmitting(true);
    setError(null);
    try {
      const result = await submitStructuredLearningAssessmentAnswer(
        round.CurrentQuestion.StructuredLearningAssessmentQuestionAttemptId,
        answer,
        engramSessionId
      );
      setLastGrade(result.Grade);
      setSelectedOption(null);
      setOpenAnswer('');

      const gami = result.Gamification ?? result.gamification;
      if (result.Passed && gami && !(gami.alreadyEarned || gami.AlreadyEarned)) {
        const effectiveTier = gami.reward?.tier ?? gami.Reward?.Tier ?? gami.tier ?? gami.Tier ?? tier;
        const isCriticalOrImportant = effectiveTier === 'Critical' || effectiveTier === 'Important';
        if (isCriticalOrImportant) {
          setShowReflection(true);
        }
        setGamificationBundle(gami);
      }

      if (result.RoundComplete) {
        setRoundResult(result.Passed !== null ? { Passed: result.Passed, FinalScore: result.FinalScore ?? 0 } : null);
        if (result.NextQuestion && result.NewStructuredLearningAssessmentRoundId) {
          setRound({
            StructuredLearningAssessmentRoundId: result.NewStructuredLearningAssessmentRoundId,
            RoundNumber: result.NewRoundNumber ?? round.RoundNumber + 1,
            Status: 'InProgress',
            FinalScore: null,
            TotalQuestions: round.TotalQuestions,
            CurrentQuestion: result.NextQuestion,
          });
        } else {
          setRound({
            ...round,
            CurrentQuestion: null,
            Status: result.Passed ? 'Passed' : 'Failed',
            FinalScore: result.FinalScore ?? null,
          });
        }
      } else {
        setRound({ ...round, CurrentQuestion: result.NextQuestion });
      }
    } catch (err) {
      setError(err instanceof Error ? err.message : String(err));
    } finally {
      setSubmitting(false);
    }
  }

  if (error) return <p className="mt-3 text-sm text-red-300">{error}</p>;

  if (round === undefined) {
    return (
      <div className="flex items-center gap-2 p-4 text-xs text-slate-400">
        <Loader2 className="h-4 w-4 animate-spin" /> {isEn ? 'Loading assessment...' : 'Cargando evaluación...'}
      </div>
    );
  }

  if (round === null) {
    return (
      <button
        type="button"
        onClick={handleStart}
        disabled={submitting}
        className="mt-3 inline-flex items-center gap-2 rounded-xl bg-emerald-500 px-4 py-2 text-sm font-semibold text-white disabled:opacity-50"
      >
        {submitting ? <Loader2 className="h-4 w-4 animate-spin" /> : <ClipboardCheck className="h-4 w-4" />}
        {isEn ? 'Start Assessment' : 'Iniciar Evaluación'}
      </button>
    );
  }

  if (!round.CurrentQuestion) {
    return (
      <div
        className={`mt-3 rounded-xl border p-4 text-sm ${
          passed
            ? 'border-emerald-200 bg-emerald-50 text-emerald-800 dark:border-emerald-400/30 dark:bg-emerald-500/10 dark:text-emerald-200'
            : 'border-red-200 bg-red-50 text-red-800 dark:border-red-400/30 dark:bg-red-500/10 dark:text-red-200'
        }`}
      >
        <p className="font-semibold">
          {passed
            ? (isEn ? 'Assessment Passed! Engram Mastered.' : '¡Evaluación Aprobada! Engrama Dominado.')
            : (isEn ? 'Assessment not passed. You can retry.' : 'Evaluación no aprobada. Puedes intentarlo de nuevo.')}
        </p>
        {(roundResult?.FinalScore ?? round.FinalScore) != null && (
          <p className="mt-0.5 text-xs">
            {isEn ? 'Final Score' : 'Puntuación Final'}: {roundResult?.FinalScore ?? round.FinalScore}%
          </p>
        )}
        {passed && (
          <button type="button" onClick={handleStart} className="mt-2 text-xs font-medium underline">
            {isEn ? 'Retake Assessment' : 'Repetir Evaluación'}
          </button>
        )}

        {showReflection && gamificationBundle && (
          <ReflectionPause
            engramTitle={engramTitle}
            onComplete={() => setShowReflection(false)}
            onSkip={() => setShowReflection(false)}
          />
        )}

        {!showReflection && gamificationBundle && (
          <RewardCelebration
            bundle={gamificationBundle}
            onClose={() => setGamificationBundle(null)}
          />
        )}
      </div>
    );
  }

  const q = round.CurrentQuestion;
  const gradeColor =
    lastGrade?.Correctness === 'Correct'
      ? 'border-emerald-200 bg-emerald-50 text-emerald-800 dark:border-emerald-400/30 dark:bg-emerald-500/10 dark:text-emerald-200'
      : lastGrade?.Correctness === 'PartiallyCorrect'
        ? 'border-amber-200 bg-amber-50 text-amber-800 dark:border-amber-400/30 dark:bg-amber-500/10 dark:text-amber-200'
        : 'border-red-200 bg-red-50 text-red-800 dark:border-red-400/30 dark:bg-red-500/10 dark:text-red-200';

  return (
    <div className="mt-3 space-y-3">
      <p className="text-xs font-semibold uppercase tracking-wider text-slate-500 dark:text-slate-400">
        {isEn ? `Question ${q.QuestionIndex} of ${round.TotalQuestions} (Round ${round.RoundNumber})` : `Pregunta ${q.QuestionIndex} de ${round.TotalQuestions} (Ronda ${round.RoundNumber})`}
      </p>
      <p className="text-sm font-semibold text-slate-900 dark:text-white leading-relaxed">{q.QuestionText}</p>

      {lastGrade && <div className={`rounded-xl border p-3 text-xs font-medium ${gradeColor}`}>{lastGrade.Feedback}</div>}

      {questionType === 'MultipleChoice' && q.Options ? (
        <div className="space-y-2">
          {q.Options.map((opt, index) => (
            <label
              key={index}
              className={`flex cursor-pointer items-center gap-2.5 rounded-xl border p-3 text-sm transition ${
                selectedOption === index
                  ? 'border-emerald-500 bg-emerald-50 font-semibold text-emerald-950 dark:border-emerald-400/60 dark:bg-emerald-500/10 dark:text-white'
                  : 'border-slate-200 bg-white text-slate-700 hover:bg-slate-50 dark:border-white/10 dark:bg-white/[0.02] dark:text-slate-300 dark:hover:bg-white/[0.04]'
              }`}
            >
              <input
                type="radio"
                name={`sl-assessment-${q.StructuredLearningAssessmentQuestionAttemptId}`}
                checked={selectedOption === index}
                onChange={() => setSelectedOption(index)}
                className="h-4 w-4 accent-emerald-600"
              />
              {opt}
            </label>
          ))}
        </div>
      ) : (
        <textarea
          value={openAnswer}
          onChange={(e) => setOpenAnswer(e.target.value)}
          rows={3}
          placeholder={isEn ? 'Enter your answer...' : 'Ingresa tu respuesta...'}
          className="w-full rounded-2xl border border-slate-200 bg-white p-3.5 text-sm text-slate-900 placeholder:text-slate-400 focus:border-emerald-500 focus:ring-1 focus:ring-emerald-500 focus:outline-none dark:border-white/10 dark:bg-slate-950/40 dark:text-white dark:placeholder:text-slate-500"
        />
      )}

      <button
        type="button"
        onClick={handleSubmitAnswer}
        disabled={submitting}
        className="inline-flex items-center gap-2 rounded-xl bg-gradient-to-r from-emerald-600 to-teal-600 px-5 py-2.5 text-sm font-bold text-white shadow-md shadow-emerald-500/20 transition hover:brightness-110 disabled:opacity-50"
      >
        {submitting ? <Loader2 className="h-4 w-4 animate-spin" /> : <Send className="h-4 w-4" />}
        {isEn ? 'Submit Answer' : 'Enviar Respuesta'}
      </button>
    </div>
  );
}
