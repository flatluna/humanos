import { useCallback, useEffect, useMemo, useRef, useState, type ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import { Link, useNavigate, useParams } from 'react-router-dom';
import {
  ArrowLeft,
  ArrowRight,
  Check,
  Lightbulb,
  BookOpenText,
  Layers,
  Brain,
  PenLine,
  ClipboardCheck,
  CheckCircle2,
  Loader2,
  Send,
  X,
  Sparkles,
  Pencil,
  Trash2,
  Plus,
  Upload,
  Network,
  Video,
  ChevronUp,
  ChevronDown,
  Image,
  Download,
  Globe,
  Headphones,
  MessageSquareText,
  Volume2,
  Bot,
  Lock,
  Clock,
  Star,
  Camera,
  FileText,
  AlertTriangle,
  RefreshCw,
  Wand2,
  Play,
  Pause,
  GitBranch,
  History,
} from 'lucide-react';
import {
  getStructuredLearningDocument,
  getStructuredLearningHypothesisResponses,
  submitStructuredLearningHypothesisResponses,
  submitStructuredLearningRecallAttempt,
  getStructuredLearningRecallState,
  resetStructuredLearningRecallState,
  regenerateStructuredLearningRecallItems,
  startStructuredLearningAssessmentRound,
  getActiveStructuredLearningAssessmentRound,
  submitStructuredLearningAssessmentAnswer,
  getStructuredLearningDeepDiveState,
  submitStructuredLearningDeepDiveAttempt,
  addStructuredLearningDeepDiveCard,
  editStructuredLearningDeepDiveCard,
  deleteStructuredLearningDeepDiveCard,
  listStructuredLearningSectionVideos,
  setStructuredLearningVideoPublished,
  startStructuredLearningVideo,
  getStructuredLearningVideoStatus,
  deleteStructuredLearningVideo,
  mergeStructuredLearningVideos,
  cutStructuredLearningVideoSegments,
  undoStructuredLearningVideoEdit,
  setStructuredLearningStepTimeline,
  setStructuredLearningVideoWizardState,
  generateStructuredLearningVideoPrompt,
  generateStructuredLearningVideoStartImage,
  getStructuredLearningVideoLastFrame,
  regenerateStructuredLearningVideo,
  regenerateStructuredLearningLectureScene,
  regenerateStructuredLearningLessonIllustration,
  deleteStructuredLearningLectureScene,
  getStructuredLearningWorkplaceApplication,
  postStructuredLearningWorkplaceChat,
  editStructuredLearningSourceText,
  getStructuredLearningSourceTextVersions,
  renameStructuredLearningSection,
  type WorkplaceApplicationDto,
  type StructuredLearningDocumentDetail,
  type StructuredLearningStepDetail,
  type StructuredLearningAssessmentRoundState,
  type StructuredLearningSectionVideo,
  type StructuredLearningVideoRunStatus,
  type StructuredLearningSourceIllustration,
  type StructuredLearningSourceTextEditResult,
  type StructuredLearningSourceTextVersion,
} from '../lib/api/structuredLearningApi';
import { apiImageUrl } from '../lib/api/httpClient';
import { getStructuredLearningCostPerEngram, type StructuredLearningEngramCost } from '../lib/api/costsApi';
import LoadingSpinner from '../components/LoadingSpinner';
import VoiceTutorAgent from '../components/VoiceTutorAgent';
import { generateRecallQuestionImage } from '../lib/api/runtimeApi';
import VoiceTextModeToggle, { type QaInteractionMode } from '../components/VoiceTextModeToggle';
import QaProfessorTextChat from '../components/QaProfessorTextChat';
import ImageQaModal from '../components/ImageQaModal';
import TeachingQaModal from '../components/TeachingQaModal';
import PreviewModeSwitcher from '../components/PreviewModeSwitcher';
import KnowledgeGraphSection from '../components/KnowledgeGraphSection';
import { usePreviewMode, withPreviewMode, type PreviewMode } from '../lib/previewMode';
import { useAuth } from '../auth/AuthContext';
import { deleteVideoStructuredLearningSourceFrame, addVideoStructuredLearningSourceFrame, generateVideoStructuredLearningSourceFrame, explainVideoStructuredLearningSourceFrame } from '../lib/api/videoStructuredLearningApi';

const STEP_ORDER = ['Hypothesis', 'Teaching', 'DeepDive', 'Production', 'Recall', 'Assessment'];

/** Gated step types (2026-08-10) — mirrors Graph's PreviewNodePage
 * `isGatedStepType`: DeepDive/Recall/Assessment must actually be cleared
 * (not just visited) before the wizard lets the student move past them.
 * Hypothesis/Teaching/Production stay free (no backend evaluation gate
 * exists for Production yet — same as Graph's own "no attempt cap"). */
const GATED_STEP_TYPES = new Set(['DeepDive', 'Recall', 'Assessment']);

const STEP_META: Record<string, { labelKey: string; Icon: typeof Lightbulb }> = {
  Hypothesis: { labelKey: 'stepHypothesis', Icon: Lightbulb },
  Teaching: { labelKey: 'stepTeaching', Icon: BookOpenText },
  DeepDive: { labelKey: 'stepDeepDive', Icon: Layers },
  Recall: { labelKey: 'stepRecall', Icon: Brain },
  Production: { labelKey: 'stepProduction', Icon: PenLine },
  Assessment: { labelKey: 'stepAssessment', Icon: ClipboardCheck },
};

type HypothesisQuestion = {
  question: string;
  options: string[];
  correctIndex: number | null;
};

function formatVideoTimestamp(seconds: number): string {
  const totalSeconds = Math.max(0, Math.round(seconds));
  const mm = Math.floor(totalSeconds / 60);
  const ss = totalSeconds % 60;
  return `${mm}:${ss.toString().padStart(2, '0')}`;
}

// A compact play/pause + slim progress-bar player, used instead of the native
// <audio controls> element wherever space is tight (e.g. per-image explanation
// clips) — native controls have a fixed minimum size that CSS cannot shrink.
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
        const question = typeof q.question === 'string'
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
        const correctIndex = typeof q.correctIndex === 'number'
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

function HypothesisQuestionCard({ sectionId, step }: { sectionId: string; step: StructuredLearningStepDetail }) {
  const { t } = useTranslation();
  const questions = parseHypothesisQuestions(step);
  const [selectedAnswers, setSelectedAnswers] = useState<Record<number, number>>({});
  const [submitted, setSubmitted] = useState(false);
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);

  // Loads this student's previously saved answers, if any (2026-08-13 fix —
  // replaces the OLD localStorage-only design: answers are now persisted
  // server-side per StructuredLearningHypothesisResponse row so they survive
  // reloads/devices and are visible to an instructor).
  useEffect(() => {
    if (!step.StructuredLearningSectionStepId) return;
    getStructuredLearningHypothesisResponses(sectionId)
      .then((saved) => {
        if (saved.length === 0) return;
        const restored = saved.reduce<Record<number, number>>((acc, r) => {
          acc[r.QuestionIndex] = r.SelectedOptionIndex;
          return acc;
        }, {});
        setSelectedAnswers(restored);
        setSubmitted(true);
      })
      .catch(() => {
        // No saved answers yet, or transient error — leave the form blank.
      });
  }, [sectionId, step.StructuredLearningSectionStepId]);

  if (!questions || questions.length === 0) return null;

  const answeredCount = Object.keys(selectedAnswers).length;
  const isComplete = questions.length > 0 && answeredCount === questions.length && questions.every((_, index) => selectedAnswers[index] !== undefined);

  async function handleSave() {
    setSaving(true);
    setError(null);
    try {
      await submitStructuredLearningHypothesisResponses(
        sectionId,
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
    <div className="mt-4 space-y-4 rounded-2xl border border-brand-500/20 bg-brand-500/[0.04] p-4">
      <p className="text-[10px] font-semibold uppercase tracking-[0.2em] text-brand-300">
        {t('structuredLearningCourse.hypothesisBeforeWeStart')}
      </p>

      {submitted ? (
        <div className="rounded-xl border border-emerald-500/20 bg-emerald-500/10 p-3 text-sm text-emerald-100">
          {t('structuredLearningCourse.hypothesisThankYou')}
        </div>
      ) : (
        <div className="space-y-4">
          {error && <p className="text-sm text-red-300">{error}</p>}
          {questions.map((question, index) => {
            const selectedIndex = selectedAnswers[index];

            return (
              <div key={`${question.question}-${index}`} className="rounded-xl border border-white/10 bg-slate-950/20 p-3">
                <p className="text-sm font-medium text-white">{index + 1}. {question.question}</p>
                <div className="mt-3 space-y-2">
                  {question.options.map((option, optionIndex) => {
                    const isSelected = selectedIndex === optionIndex;

                    return (
                      <button
                        key={`${question.question}-${optionIndex}`}
                        type="button"
                        onClick={() => setSelectedAnswers((previous) => ({ ...previous, [index]: optionIndex }))}
                        className={`flex w-full items-center gap-3 rounded-lg border px-3 py-2 text-left text-sm transition-colors ${
                          isSelected
                            ? 'border-brand-500/50 bg-brand-500/10 text-white'
                            : 'border-white/10 bg-white/[0.02] text-slate-200 hover:border-white/20 hover:bg-white/[0.04]'
                        }`}
                      >
                        <span className={`flex h-6 w-6 items-center justify-center rounded-full text-[10px] font-bold ${
                          isSelected ? 'bg-brand-500/20 text-brand-100' : 'bg-white/5 text-slate-300'
                        }`}>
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

          <div className="flex items-center justify-between gap-3 rounded-xl border border-white/10 bg-white/[0.02] p-3">
            <p className="text-xs text-slate-300">
              {t('structuredLearningCourse.hypothesisAnsweredCount', { answered: answeredCount, total: questions.length })}
            </p>
            <button
              type="button"
              disabled={!isComplete || saving}
              onClick={handleSave}
              className="inline-flex items-center justify-center rounded-lg bg-gradient-to-r from-brand-500 to-accent-500 px-3 py-2 text-xs font-semibold text-white shadow-lg shadow-brand-500/20 disabled:cursor-not-allowed disabled:opacity-40"
            >
              {saving ? t('structuredLearningCourse.hypothesisSaving') : t('structuredLearningCourse.hypothesisSaveResponses')}
            </button>
          </div>
        </div>
      )}
    </div>
  );
}

/**
 * Structured Learning's per-section detail view (2026-08-10, rewritten
 * per explicit user feedback: this must be a STEP-BY-STEP wizard, exactly
 * like PreviewNodePage's own stepper — Hypothesis first, then Teaching,
 * etc., one step visible at a time — never a long vertical scroll of
 * every step stacked together). Mirrors PreviewNodePage's own step
 * progress bar (icons in circles connected by a line, current step
 * highlighted, completed ones checked). Gated (2026-08-10, mirrors
 * Graph's PreviewNodePage `isGatedStepType`): DeepDive/Recall/Assessment
 * must report real completion (via each sub-component's `onComplete`)
 * before the wizard lets the student move past them — only
 * Hypothesis/Teaching/Production stay freely clickable ahead of time.
 * Hypothesis/Teaching/DeepDive steps render the SAME real-time voice
 * VoiceTutorAgent orb Graph uses, wired to a NEW StructuredLearningStep
 * voice-session path (VoiceTutorSessionFunction.RunStructuredLearningStepAsync)
 * — Recall/Assessment stay text-only (same rule as Graph's own Recall/
 * Assessment voice exclusion).
 */
export default function StructuredLearningSectionPage() {
  const { t, i18n } = useTranslation();
  const navigate = useNavigate();
  const { documentId, sectionId } = useParams<{ documentId: string; sectionId: string }>();
  const [mode, setMode] = usePreviewMode();
  const [document, setDocument] = useState<StructuredLearningDocumentDetail | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [stepIndex, setStepIndex] = useState(0);
  // Furthest step index reached in the CURRENT section — a gated step
  // (DeepDive/Recall/Assessment) only bumps this once its own onComplete
  // fires; ungated steps bump it immediately on arrival (see effect below).
  const [maxReachedIndex, setMaxReachedIndex] = useState(0);
  const [showKnowledgeGraph, setShowKnowledgeGraph] = useState(false);
  const [knowledgeGraphInitialView, setKnowledgeGraphInitialView] = useState<'graph' | 'facts'>('graph');
  const [isEditingTitle, setIsEditingTitle] = useState(false);
  const [titleDraft, setTitleDraft] = useState('');
  const [isSavingTitle, setIsSavingTitle] = useState(false);
  const [titleSaveError, setTitleSaveError] = useState<string | null>(null);

  useEffect(() => {
    if (!documentId) return;
    getStructuredLearningDocument(documentId)
      .then(setDocument)
      .catch((err) => setError(err instanceof Error ? err.message : String(err)));
  }, [documentId]);

  // A different section was navigated to — always start at its first step.
  useEffect(() => {
    setStepIndex(0);
    setMaxReachedIndex(0);
  }, [sectionId]);

  const sections = document?.Sections ?? [];
  const currentIndex = sections.findIndex((s) => s.StructuredLearningDocumentSectionId === sectionId);
  const currentSection = currentIndex >= 0 ? sections[currentIndex] : null;
  const previousSection = currentIndex > 0 ? sections[currentIndex - 1] : null;

  function startEditingTitle() {
    setTitleDraft(currentSection?.SubchapterTitle ?? '');
    setTitleSaveError(null);
    setIsEditingTitle(true);
  }

  async function saveTitle() {
    if (!sectionId || !titleDraft.trim() || isSavingTitle) return;
    setIsSavingTitle(true);
    setTitleSaveError(null);
    try {
      const result = await renameStructuredLearningSection(sectionId, titleDraft.trim());
      setDocument((prev) => prev
        ? {
          ...prev,
          Sections: prev.Sections.map((s) => s.StructuredLearningDocumentSectionId === sectionId
            ? { ...s, SubchapterTitle: result.SubchapterTitle }
            : s),
        }
        : prev);
      setIsEditingTitle(false);
    } catch (err) {
      setTitleSaveError(err instanceof Error ? err.message : String(err));
    } finally {
      setIsSavingTitle(false);
    }
  }
  const nextSection = currentIndex >= 0 && currentIndex < sections.length - 1 ? sections[currentIndex + 1] : null;

  const sectionWebSources = useMemo(() => {
    if (currentSection?.WebSearchSources && currentSection.WebSearchSources.length > 0) {
      return currentSection.WebSearchSources;
    }
    if (currentSection?.ConfigSnapshotJson) {
      try {
        const parsed = JSON.parse(currentSection.ConfigSnapshotJson);
        if (Array.isArray(parsed.webSearchSources) && parsed.webSearchSources.length > 0) {
          return parsed.webSearchSources as string[];
        }
        if (Array.isArray(parsed.WebSearchSources) && parsed.WebSearchSources.length > 0) {
          return parsed.WebSearchSources as string[];
        }
      } catch { }
    }
    return [];
  }, [currentSection]);

  const courseLanguage: 'es' | 'en' = useMemo(() => {
    const configs = [
      currentSection?.Steps?.find((s) => s.StepType === 'Teaching')?.ConfigSnapshotJson,
      currentSection?.ConfigSnapshotJson,
      document?.ConfigSnapshotJson,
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
    return i18n.language?.startsWith('es') ? 'es' : 'en';
  }, [currentSection, document, i18n.language]);

  // The steps are ordered according to STEP_ORDER. Hypothesis and
  // Production ("In your role") are filtered out entirely (not just their
  // content) when the designer disabled them via document.IncludeHypothesisStep
  // / document.IncludeWorkplaceApplicationStep — e.g. pre-reader grades
  // (Kindergarten/1st) where a written hypothesis or workplace-role prompt
  // doesn't make pedagogical sense.
  const steps = useMemo(() => {
    const all = currentSection?.Steps ?? [];
    const filtered = all.filter((s) => {
      if (s.StepType === 'Hypothesis' && document?.IncludeHypothesisStep === false) return false;
      if (s.StepType === 'Production' && document?.IncludeWorkplaceApplicationStep === false) return false;
      return true;
    });
    return [...filtered].sort(
      (a, b) => STEP_ORDER.indexOf(a.StepType) - STEP_ORDER.indexOf(b.StepType)
    );
  }, [currentSection, document?.IncludeHypothesisStep, document?.IncludeWorkplaceApplicationStep]);
  const currentStep = steps[stepIndex] ?? null;
  const isFirstStep = stepIndex === 0;
  const isLastStep = stepIndex === steps.length - 1;

  // Ungated steps unlock the NEXT index the instant they're visited — only
  // DeepDive/Recall/Assessment and Teaching (audio+video gate) wait for their own onComplete callback below.
  useEffect(() => {
    if (!currentStep) return;
    const isGated = GATED_STEP_TYPES.has(currentStep.StepType) || currentStep.StepType === 'Teaching';
    if (!isGated) {
      setMaxReachedIndex((m) => Math.max(m, stepIndex + 1));
    }
  }, [currentStep, stepIndex]);

  const handleStepComplete = useCallback(() => {
    setMaxReachedIndex((m) => Math.max(m, stepIndex + 1));
  }, [stepIndex]);

  // In real mode, a step is gated until completed.
  const canAdvancePastCurrentStep = mode !== 'real' || stepIndex < maxReachedIndex;

  function goToStep(index: number) {
    if (mode === 'real' && index > maxReachedIndex) return;
    setStepIndex(index);
  }

  function goPrevious() {
    if (!isFirstStep) {
      setStepIndex((i) => i - 1);
      return;
    }
    if (previousSection) {
      navigate(withPreviewMode(`/structured-learning/${documentId}/course/sections/${previousSection.StructuredLearningDocumentSectionId}`, mode));
    }
  }

  function goNext(force: boolean | unknown = false) {
    const isForced = force === true;
    if (!isForced && !canAdvancePastCurrentStep) return;
    setMaxReachedIndex((m) => Math.max(m, stepIndex + 1));
    if (!isLastStep) {
      setStepIndex((i) => i + 1);
      return;
    }
    if (nextSection) {
      navigate(withPreviewMode(`/structured-learning/${documentId}/course/sections/${nextSection.StructuredLearningDocumentSectionId}`, mode));
    } else {
      navigate(withPreviewMode(`/structured-learning/${documentId}/course`, mode));
    }
  }

  if (error) {
    return (
      <div className="mx-auto max-w-3xl px-6 py-16">
        <div className="rounded-2xl border border-red-500/20 bg-red-500/5 p-6 text-red-300">{t('structuredLearningCourse.loadError', { error })}</div>
      </div>
    );
  }

  if (!document) {
    return (
      <div className="flex min-h-[50vh] items-center justify-center">
        <LoadingSpinner label={t('structuredLearningCourse.loading')} />
      </div>
    );
  }

  return (
    <div className="mx-auto max-w-5xl px-4 py-10 sm:px-6 lg:px-8">
      <Link to={withPreviewMode(`/structured-learning/${documentId}/course`, mode)} className="inline-flex items-center gap-1.5 text-sm text-slate-400 hover:text-white">
        <ArrowLeft className="h-4 w-4" /> {t('structuredLearningCourse.backToMap')}
      </Link>

      <div className="mt-4 text-center">
        <p className="text-xs font-medium uppercase tracking-wide text-brand-400">{currentSection?.ChapterTitle}</p>
        {mode === 'edit' && isEditingTitle ? (
          <div className="mt-1 flex items-center justify-center gap-2">
            <input
              autoFocus
              type="text"
              value={titleDraft}
              onChange={(e) => setTitleDraft(e.target.value)}
              onKeyDown={(e) => {
                if (e.key === 'Enter') saveTitle();
                if (e.key === 'Escape') setIsEditingTitle(false);
              }}
              className="w-full max-w-md rounded-lg border border-white/10 bg-white/[0.03] px-3 py-1.5 text-center text-xl font-bold text-white focus:border-brand-400 focus:outline-none"
            />
            <button
              type="button"
              onClick={saveTitle}
              disabled={isSavingTitle || !titleDraft.trim()}
              className="rounded-lg bg-brand-500 p-1.5 text-white hover:bg-brand-600 disabled:opacity-40"
            >
              {isSavingTitle ? <Loader2 className="h-4 w-4 animate-spin" /> : <Check className="h-4 w-4" />}
            </button>
            <button
              type="button"
              onClick={() => setIsEditingTitle(false)}
              disabled={isSavingTitle}
              className="rounded-lg border border-white/10 p-1.5 text-slate-300 hover:bg-white/[0.06]"
            >
              <X className="h-4 w-4" />
            </button>
          </div>
        ) : (
          <h1 className="mt-1 flex items-center justify-center gap-2 text-2xl font-bold text-white">
            {currentSection?.SubchapterTitle}
            {mode === 'edit' && (
              <button
                type="button"
                onClick={startEditingTitle}
                className="text-slate-500 hover:text-white"
                title={i18n.language?.startsWith('es') ? 'Editar título' : 'Edit title'}
              >
                <Pencil className="h-4 w-4" />
              </button>
            )}
          </h1>
        )}
        {titleSaveError && <p className="mt-1 text-xs text-red-400">{titleSaveError}</p>}
        {typeof currentSection?.EstimatedMinutesToComplete === 'number' && (
          <p className="mt-1.5 flex items-center justify-center gap-1.5 text-xs font-medium text-amber-300">
            <Clock className="h-3.5 w-3.5" />
            {t('structuredLearningCourse.estimatedMinutes', { minutes: currentSection.EstimatedMinutesToComplete })}
          </p>
        )}
        {(currentSection?.PedagogyGeneratedAt || currentSection?.SourceProcessVersionApplied) && (
          <div className="mt-2 flex flex-wrap items-center justify-center gap-2">
            {currentSection?.SourceProcessVersionApplied && (
              <span
                className="inline-flex items-center gap-1 rounded-full border border-slate-500/30 bg-slate-500/10 px-2.5 py-1 text-[11px] font-semibold text-slate-300"
                title={i18n.language?.startsWith('es') ? 'Versión del proceso de origen de este Engram' : 'Source process version for this Engram'}
              >
                <GitBranch className="h-3.5 w-3.5" />
                {currentSection?.IsNewSinceLastProcessVersion
                  ? (i18n.language?.startsWith('es') ? `Actualizado en v${currentSection.SourceProcessVersionApplied}` : `Updated in v${currentSection.SourceProcessVersionApplied}`)
                  : (i18n.language?.startsWith('es') ? `Sin cambios desde v${currentSection.SourceProcessVersionApplied}` : `No changes since v${currentSection.SourceProcessVersionApplied}`)}
              </span>
            )}
            {currentSection?.IsNewSinceLastProcessVersion && (
              <span className="inline-flex items-center gap-1 rounded-full bg-amber-500 px-2.5 py-1 text-[10px] font-bold uppercase tracking-wider text-white shadow-sm">
                {i18n.language?.startsWith('es') ? 'Nuevo' : 'New'}
              </span>
            )}
            {currentSection?.PedagogyGeneratedAt && (
              <span
                className="inline-flex items-center gap-1.5 rounded-full border border-white/10 bg-white/5 px-2.5 py-1 text-[11px] font-medium text-slate-300"
                title={i18n.language?.startsWith('es') ? 'Última generación/actualización de este Engram' : 'This Engram\'s last generation/update'}
              >
                <History className="h-3.5 w-3.5 text-slate-400" />
                {new Date(currentSection.PedagogyGeneratedAt).toLocaleDateString(i18n.language?.startsWith('es') ? 'es-ES' : 'en-US', {
                  year: 'numeric', month: 'short', day: 'numeric',
                })}
              </span>
            )}
          </div>
        )}
        {mode === 'edit' && documentId && sectionId && <EngramCostBadge documentId={documentId} sectionId={sectionId} />}
        {documentId && sectionId && (
          <button
            type="button"
            onClick={() => { setKnowledgeGraphInitialView('graph'); setShowKnowledgeGraph(true); }}
            className="mt-4 inline-flex items-center gap-2 rounded-xl border border-emerald-400/30 bg-emerald-500/10 px-3 py-2 text-xs font-semibold text-emerald-200 transition hover:border-emerald-300/60 hover:bg-emerald-500/20"
          >
            <Network className="h-4 w-4" /> {t('structuredLearningCourse.viewKnowledgeGraph')}
          </button>
        )}
        {documentId && sectionId && (
          <button
            type="button"
            onClick={() => { setKnowledgeGraphInitialView('facts'); setShowKnowledgeGraph(true); }}
            className="ml-2 mt-4 inline-flex items-center gap-2 rounded-xl border border-brand-400/30 bg-brand-500/10 px-3 py-2 text-xs font-semibold text-brand-200 transition hover:border-brand-300/60 hover:bg-brand-500/20"
          >
            {t('structuredLearningCourse.viewKnowledgeFacts')}
          </button>
        )}
        {sectionWebSources.length > 0 && (
          <span
            className="ml-2 mt-4 inline-flex items-center gap-1.5 rounded-xl border border-teal-400/30 bg-teal-500/10 px-3 py-2 text-xs font-semibold text-teal-200"
            title={sectionWebSources.join('\n')}
          >
            <Globe className="h-4 w-4 text-teal-400" />
            <span>Perplexity AI ({sectionWebSources.length} fuentes)</span>
          </span>
        )}
        <div className="mt-4 flex justify-center">
          <PreviewModeSwitcher mode={mode} onChange={setMode} />
        </div>
        {mode === 'demo' && <p className="mt-2 text-xs text-amber-300">{t('structuredLearningMap.demoModeNotice')}</p>}
      </div>

      {mode === 'edit' && currentSection?.Text?.trim() && (
        <details open className="mt-6 overflow-hidden rounded-xl border border-amber-400/20 bg-amber-500/[0.04]">
          <summary className="cursor-pointer px-4 py-3 text-sm font-semibold text-amber-100 marker:text-amber-400">
            <span className="ml-1 inline-flex items-center gap-2">
              <FileText className="h-4 w-4 text-amber-400" />
              {t('structuredLearningCourse.originalEngramSourceText')}
            </span>
          </summary>
          <div className="max-h-[50vh] overflow-y-auto border-t border-white/10 px-4 py-3">
            <p className="whitespace-pre-wrap text-xs leading-relaxed text-slate-300">{currentSection.Text}</p>
          </div>
          {currentSection?.SourceProcessVersionApplied && currentSection?.PreviousText && (
            <ProcessTextVersionDiff
              previousText={currentSection.PreviousText}
              previousVersionLabel={currentSection.PreviousProcessVersionApplied}
              currentText={currentSection.Text}
              currentVersionLabel={currentSection.SourceProcessVersionApplied}
            />
          )}
          <div className="border-t border-white/10 px-4 py-3">
            <SourceTextEditBox
              sectionId={currentSection.StructuredLearningDocumentSectionId}
              currentText={currentSection.Text}
              onApplied={(result) =>
                setDocument((prev) =>
                  prev
                    ? {
                        ...prev,
                        Sections: prev.Sections.map((s) =>
                          s.StructuredLearningDocumentSectionId === currentSection.StructuredLearningDocumentSectionId
                            ? {
                                ...s,
                                Text: result.Text,
                                // The full Engram was regenerated from scratch —
                                // every step (Hypothesis/Teaching/DeepDive/Recall/
                                // Production/Assessment) got a brand-new id, so the
                                // OLD Steps array must be replaced wholesale, not
                                // patched by matching old ids (which no longer exist).
                                Steps: result.AllSteps.length > 0 ? result.AllSteps : s.Steps,
                              }
                            : s
                        ),
                      }
                    : prev
                )
              }
            />
          </div>
        </details>
      )}

      {showKnowledgeGraph && documentId && sectionId && (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-black/70 p-4 backdrop-blur-sm" role="dialog" aria-modal="true" aria-label="Knowledge Graph">
          <div className="max-h-[90vh] w-full max-w-6xl overflow-y-auto rounded-2xl border border-emerald-400/25 bg-slate-950 p-4 shadow-2xl sm:p-6">
            <div className="mb-4 flex items-center justify-between gap-3">
              <div>
                <p className="text-xs font-semibold uppercase tracking-[0.18em] text-emerald-400">Engram</p>
                <h2 className="mt-1 text-lg font-semibold text-white">{knowledgeGraphInitialView === 'facts' ? 'Knowledge Facts' : 'Knowledge Graph'}</h2>
              </div>
              <button
                type="button"
                onClick={() => setShowKnowledgeGraph(false)}
                className="rounded-lg p-2 text-slate-400 transition hover:bg-white/10 hover:text-white"
                aria-label="Cerrar Knowledge Graph"
              >
                <X className="h-5 w-5" />
              </button>
            </div>
            <KnowledgeGraphSection documentId={documentId} sectionId={sectionId} initialView={knowledgeGraphInitialView} canRegenerateFacts={mode === 'edit'} />
          </div>
        </div>
      )}

      {steps.length > 0 && (
        <StepProgress steps={steps} currentIndex={stepIndex} maxReachedIndex={maxReachedIndex} freeNavigation={mode !== 'real'} onSelectStep={goToStep} />
      )}

      <div className="mt-8">
        {currentStep && currentSection ? (
          <StepContent
            key={currentStep.StructuredLearningSectionStepId}
            step={currentStep}
            allSteps={currentSection.Steps}
            sectionId={currentSection.StructuredLearningDocumentSectionId}
            sourceIllustrations={currentSection.SourceIllustrations}
            sourceVideoText={currentSection.Text}
            videoStartSeconds={currentSection.VideoStartSeconds}
            videoEndSeconds={currentSection.VideoEndSeconds}
            isYoungLearner={document.PedagogicalAudience === 'YoungLearner'}
            onDeleteSourceFrame={(illustrationId) => {
              deleteVideoStructuredLearningSourceFrame(currentSection.StructuredLearningDocumentSectionId, illustrationId)
                .then(() => {
                  setDocument((prev) =>
                    prev
                      ? {
                          ...prev,
                          Sections: prev.Sections.map((s) =>
                            s.StructuredLearningDocumentSectionId === currentSection.StructuredLearningDocumentSectionId
                              ? { ...s, SourceIllustrations: (s.SourceIllustrations ?? []).filter((i) => i.StructuredLearningIllustrationId !== illustrationId) }
                              : s
                          ),
                        }
                      : prev
                  );
                })
                .catch((err) => setError(err instanceof Error ? err.message : String(err)));
            }}
            onAddSourceFrame={(contentBase64, contentType) => {
              addVideoStructuredLearningSourceFrame(currentSection.StructuredLearningDocumentSectionId, {
                contentBase64,
                contentType,
              })
                .then(({ IllustrationId }) => {
                  setDocument((prev) =>
                    prev
                      ? {
                          ...prev,
                          Sections: prev.Sections.map((s) =>
                            s.StructuredLearningDocumentSectionId === currentSection.StructuredLearningDocumentSectionId
                              ? {
                                  ...s,
                                  SourceIllustrations: [
                                    ...(s.SourceIllustrations ?? []),
                                    { StructuredLearningIllustrationId: IllustrationId, Caption: null, VideoTimestampSeconds: null, IsExplainedByAi: false },
                                  ],
                                }
                              : s
                          ),
                        }
                      : prev
                  );
                })
                .catch((err) => setError(err instanceof Error ? err.message : String(err)));
            }}
            onGenerateSourceFrame={(prompt, referenceImageBase64, caption) =>
              generateVideoStructuredLearningSourceFrame(currentSection.StructuredLearningDocumentSectionId, {
                prompt,
                referenceImageBase64,
                caption,
              }).then(({ IllustrationId }) => {
                setDocument((prev) =>
                  prev
                    ? {
                        ...prev,
                        Sections: prev.Sections.map((s) =>
                          s.StructuredLearningDocumentSectionId === currentSection.StructuredLearningDocumentSectionId
                            ? {
                                ...s,
                                SourceIllustrations: [
                                  ...(s.SourceIllustrations ?? []),
                                  { StructuredLearningIllustrationId: IllustrationId, Caption: caption ?? null, VideoTimestampSeconds: null, IsExplainedByAi: false },
                                ],
                              }
                            : s
                        ),
                      }
                    : prev
                );
              })
            }
            onExplainSourceFrame={(illustrationId) =>
              explainVideoStructuredLearningSourceFrame(illustrationId).then(({ ExplanationText, HasAudio, Citations }) => {
                // The main lesson image + Teaching step narration/audio are never touched by
                // this (2026-11-12, revised) — only this ONE attached image's own standalone
                // text/audio is updated here.
                setDocument((prev) =>
                  prev
                    ? {
                        ...prev,
                        Sections: prev.Sections.map((s) =>
                          s.StructuredLearningDocumentSectionId === currentSection.StructuredLearningDocumentSectionId
                            ? {
                                ...s,
                                SourceIllustrations: (s.SourceIllustrations ?? []).map((i) =>
                                  i.StructuredLearningIllustrationId === illustrationId
                                    ? { ...i, IsExplainedByAi: true, AiExplanationText: ExplanationText, HasExplanationAudio: HasAudio, AiExplanationCitations: Citations }
                                    : i
                                ),
                              }
                            : s
                        ),
                      }
                    : prev
                );
              })
            }
            courseLanguage={courseLanguage}
            questionType={document.AssessmentQuestionType}
            showQaProfessorStep={document.ShowQaProfessorStep}
            showDeepDiveAgentChat={document.ShowDeepDiveAgentChat}
            enableQaProfessorVoice={document.EnableQaProfessorVoice}
            enableDeepDiveAgentVoice={document.EnableDeepDiveAgentVoice}
            showWorkplaceApplicationStep={document.IncludeWorkplaceApplicationStep}
            mode={mode}
            onComplete={handleStepComplete}
            onNext={() => goNext(true)}
            onStepUpdated={(updated) =>
              setDocument((prev) =>
                prev
                  ? {
                      ...prev,
                      Sections: prev.Sections.map((s) =>
                        s.StructuredLearningDocumentSectionId === currentSection.StructuredLearningDocumentSectionId
                          ? { ...s, Steps: s.Steps.map((st) => (st.StructuredLearningSectionStepId === updated.StructuredLearningSectionStepId ? updated : st)) }
                          : s
                      ),
                    }
                  : prev
              )
            }
          />
        ) : (
          <p className="text-sm text-slate-500">{t('structuredLearningCourse.noStepsYet')}</p>
        )}
      </div>

      <div className="mt-8 flex items-center justify-between gap-3">
        <button
          type="button"
          disabled={isFirstStep && !previousSection}
          onClick={goPrevious}
          className="inline-flex items-center gap-1.5 rounded-xl border border-white/10 bg-white/[0.03] px-4 py-2.5 text-sm font-medium text-slate-200 hover:bg-white/[0.06] disabled:cursor-not-allowed disabled:opacity-30"
        >
          <ArrowLeft className="h-4 w-4" /> {t('structuredLearningCourse.wizardPrevious')}
        </button>
        <button
          type="button"
          onClick={goNext}
          disabled={!canAdvancePastCurrentStep}
          title={canAdvancePastCurrentStep ? undefined : (t('structuredLearningCourse.stepLocked') as string)}
          className="inline-flex items-center gap-1.5 rounded-xl bg-gradient-to-r from-brand-500 to-accent-500 px-4 py-2.5 text-sm font-semibold text-white shadow-lg shadow-brand-500/20 disabled:cursor-not-allowed disabled:opacity-30"
        >
          {t('structuredLearningCourse.wizardNext')} <ArrowLeft className="h-4 w-4 rotate-180" />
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
}: {
  steps: StructuredLearningStepDetail[];
  currentIndex: number;
  maxReachedIndex: number;
  freeNavigation: boolean;
  onSelectStep: (index: number) => void;
}) {
  const { t } = useTranslation();
  const orderedSteps = [...steps].sort((a, b) => STEP_ORDER.indexOf(a.StepType) - STEP_ORDER.indexOf(b.StepType));

  return (
    <div className="mt-6 flex items-center">
      {orderedSteps.map((step, index) => {
        const meta = STEP_META[step.StepType] ?? { labelKey: step.StepType, Icon: BookOpenText };
        const Icon = meta.Icon;
        const isDone = index < currentIndex;
        const isActive = index === currentIndex;
        const isReachable = freeNavigation || index <= maxReachedIndex;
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
                    ? 'border-transparent bg-gradient-to-br from-brand-500 to-accent-500 text-white'
                    : isActive
                      ? 'border-brand-400 bg-brand-500/10 text-brand-300'
                      : 'border-white/10 bg-white/[0.03] text-slate-500'
                }`}
              >
                {isDone ? <Check className="h-4 w-4" /> : <Icon className="h-4 w-4" />}
              </div>
              <span className={`text-[11px] font-medium ${isActive ? 'text-white' : isDone ? 'text-brand-300' : 'text-slate-500'}`}>
                {t(`structuredLearningCourse.${meta.labelKey}`)}
              </span>
            </button>
            {index < orderedSteps.length - 1 && <div className={`mx-1 h-0.5 flex-1 ${index < currentIndex ? 'bg-brand-500' : 'bg-white/10'}`} />}
          </div>
        );
      })}
    </div>
  );
}

/** Renders ONE step's content — the current step in the wizard. */
function StepContent({
  step,
  allSteps,
  sectionId,
  sourceIllustrations,
  sourceVideoText,
  videoStartSeconds,
  videoEndSeconds,
  onDeleteSourceFrame,
  onAddSourceFrame,
  onGenerateSourceFrame,
  onExplainSourceFrame,
  courseLanguage,
  questionType,
  mode,
  onComplete,
  onNext,
  onStepUpdated,
  showQaProfessorStep,
  showDeepDiveAgentChat,
  enableQaProfessorVoice,
  enableDeepDiveAgentVoice,
  showWorkplaceApplicationStep,
  isYoungLearner,
}: {
  step: StructuredLearningStepDetail;
  allSteps?: StructuredLearningStepDetail[];
  sectionId: string;
  /** Real source-document images (e.g. extracted video frames) attached
   * to this section, if any — only non-empty for video-sourced documents. */
  sourceIllustrations?: StructuredLearningSourceIllustration[];
  /** The section's raw extracted/original video transcript text (2026-11-07)
   * — shown to the student in a collapsible "original video content" panel
   * so they can verify/read exactly what was said in the source clip. */
  sourceVideoText?: string;
  /** Source-video clip range (seconds) this Engram covers — present only
   * for documents created from a video (2026-11-07). */
  videoStartSeconds?: number | null;
  videoEndSeconds?: number | null;
  /** Soft-deletes (excludes) one raw source frame so the next "Restart
   * engrams" run skips it — edit-mode only (2026-11-06). */
  onDeleteSourceFrame?: (illustrationId: string) => void;
  /** Uploads a new real image, saved ALONGSIDE the existing source frames
   * (never replacing them) — edit-mode only (2026-11-07). */
  onAddSourceFrame?: (contentBase64: string, contentType: string) => void;
  /** Creates a brand new AI-generated image from a prompt (optionally steered
   * by a reference/logo image) instead of uploading one — edit-mode only
   * (2026-11-14). Resolves once the new illustration is persisted. */
  onGenerateSourceFrame?: (prompt: string, referenceImageBase64?: string | null, caption?: string | null) => Promise<void>;
  /** Explicit, opt-in "Explain with AI" reviewer action (2026-11-12) — sends
   * ONE attached image to the vision LLM and appends its didactic explanation
   * to the Teaching step's narration + audio. Edit-mode only; capped at 3
   * explained images per Engram (enforced server-side). */
  onExplainSourceFrame?: (illustrationId: string) => Promise<void>;
  courseLanguage?: 'es' | 'en';
  questionType: string;
  mode: PreviewMode;
  onComplete: () => void;
  onNext?: () => void;
  onStepUpdated: (updated: StructuredLearningStepDetail) => void;
  /** Course design toggle (2026-10-06) — hides the "Q&A with the
   * professor" trigger during Teaching when the designer turned it off. */
  showQaProfessorStep: boolean;
  /** Course design toggle (2026-10-06) — hides "Speak with your agent
   * about this example" inside Deep Dive cards; students can still answer
   * in writing. */
  showDeepDiveAgentChat: boolean;
  /** Designer-only cost lever (2026-10-06, NOT a student choice): when
   * false, QA Professor offers ONLY the text chat (no realtime voice
   * option at all) to save the voice session cost. */
  enableQaProfessorVoice: boolean;
  /** Same cost lever as enableQaProfessorVoice, for Deep Dive's agent chat. */
  enableDeepDiveAgentVoice: boolean;
  /** Course design toggle (2026-10-06) — hides the "In your role"
   * (Production) step entirely. */
  showWorkplaceApplicationStep: boolean;
  /** True when this document's PedagogicalAudience is "YoungLearner"
   * (children under ~7, 2026-11-07) — Recall forces written-answer-only
   * mode (no Realtime voice/speech agent) for this audience; the voice
   * Recall feature itself stays intact and is still used for Standard
   * (older/enterprise) audiences. */
  isYoungLearner?: boolean;
}) {
  const { t } = useTranslation();
  const { user } = useAuth();
  // Bumped whenever a video is added/deleted/merged (VideoGenerationBox) so
  // TeachingTimelineEditor's own independent video list re-fetches instead
  // of going stale until a full page reload.
  const [videoRefreshKey, setVideoRefreshKey] = useState(0);
  // Original video content panel (2026-11-07) — collapsed by default so it
  // doesn't clutter the Learn screen; lets the student verify the real
  // transcript/timing behind this Engram.
  const [showOriginalVideoText, setShowOriginalVideoText] = useState(false);
  // "Add image" upload in edit mode (2026-11-07) — hidden <input type="file">
  // triggered by a visible button, converts the chosen file to base64 and
  // hands it to onAddSourceFrame.
  const addSourceFrameInputRef = useRef<HTMLInputElement>(null);
  const handleAddSourceFrameFileChange = (e: React.ChangeEvent<HTMLInputElement>) => {
    const file = e.target.files?.[0];
    e.target.value = '';
    if (!file || !onAddSourceFrame) return;
    const reader = new FileReader();
    reader.onload = () => {
      const result = typeof reader.result === 'string' ? reader.result : '';
      const base64 = result.split(',')[1] ?? '';
      if (base64) onAddSourceFrame(base64, file.type || 'image/png');
    };
    reader.readAsDataURL(file);
  };

  // "Create with AI" panel (2026-11-14) — lets a designer generate a brand
  // new source-document image from a text prompt, optionally steered by a
  // reference/logo image, instead of uploading one. Collapsed by default.
  const [showGeneratePanel, setShowGeneratePanel] = useState(false);
  const [generatePrompt, setGeneratePrompt] = useState('');
  const [generateReferenceImageBase64, setGenerateReferenceImageBase64] = useState<string | null>(null);
  const [generateReferenceImageName, setGenerateReferenceImageName] = useState<string | null>(null);
  const [isGeneratingSourceFrame, setIsGeneratingSourceFrame] = useState(false);
  const [generateFrameError, setGenerateFrameError] = useState<string | null>(null);
  const generateReferenceInputRef = useRef<HTMLInputElement>(null);
  const handleGenerateReferenceFileChange = (e: React.ChangeEvent<HTMLInputElement>) => {
    const file = e.target.files?.[0];
    e.target.value = '';
    if (!file) return;
    const reader = new FileReader();
    reader.onload = () => {
      const result = typeof reader.result === 'string' ? reader.result : '';
      const base64 = result.split(',')[1] ?? '';
      if (base64) {
        setGenerateReferenceImageBase64(base64);
        setGenerateReferenceImageName(file.name);
      }
    };
    reader.readAsDataURL(file);
  };
  const handleGenerateSourceFrame = () => {
    if (!onGenerateSourceFrame || !generatePrompt.trim() || isGeneratingSourceFrame) return;
    setIsGeneratingSourceFrame(true);
    setGenerateFrameError(null);
    onGenerateSourceFrame(generatePrompt.trim(), generateReferenceImageBase64, null)
      .then(() => {
        setShowGeneratePanel(false);
        setGeneratePrompt('');
        setGenerateReferenceImageBase64(null);
        setGenerateReferenceImageName(null);
      })
      .catch((err) => setGenerateFrameError(err instanceof Error ? err.message : String(err)))
      .finally(() => setIsGeneratingSourceFrame(false));
  };

  // Professional confirm dialog for deleting a source frame (2026-11-07) —
  // holds the id pending deletion; null means the dialog is closed.
  const [confirmDeleteFrameId, setConfirmDeleteFrameId] = useState<string | null>(null);

  // "Explain with AI" per attached image (2026-11-12) — only one explanation
  // request in flight at a time (holds that image's id, or null); errors
  // (e.g. the 3-per-Engram cap) are surfaced inline next to the gallery.
  const [explainingFrameId, setExplainingFrameId] = useState<string | null>(null);
  const [explainFrameError, setExplainFrameError] = useState<string | null>(null);

  // "Ask about this image" modal (2026-11-14) — holds the clicked image's
  // own data (only opened for already-explained images, since that's the
  // Q&A agent's only grounding); null means the modal is closed.
  const [qaModalImage, setQaModalImage] = useState<StructuredLearningSourceIllustration | null>(null);
  // "Talk to Professor" modal (2026-11-14) — clicking the Listen tab's
  // lesson image opens the same text/voice Q&A surface as the existing
  // "qa" sub-step, alongside the original lesson image/text/audio.
  const [teachingQaModalOpen, setTeachingQaModalOpen] = useState(false);
  const handleExplainSourceFrame = (illustrationId: string) => {
    if (!onExplainSourceFrame || explainingFrameId) return;
    setExplainingFrameId(illustrationId);
    setExplainFrameError(null);
    onExplainSourceFrame(illustrationId)
      .catch((err) => setExplainFrameError(err instanceof Error ? err.message : String(err)))
      .finally(() => setExplainingFrameId(null));
  };

  // Two-step Learn wizard (2026-09-06, Q&A tab removed 2026-11-14 in favor of
  // the "Talk to Professor" modal opened from the lesson image):
  // 1) Listen to recorded class & read whiteboard, 2) Watch videos (if any)
  const [teachingSubStep, setTeachingSubStep] = useState<'listen' | 'videos'>('listen');
  const [isAudioFinished, setIsAudioFinished] = useState(false);
  const [audioProgressPercent, setAudioProgressPercent] = useState(0);

  const [publishedVideos, setPublishedVideos] = useState<StructuredLearningSectionVideo[]>([]);
  const [watchedVideoIds, setWatchedVideoIds] = useState<Set<string>>(new Set());
  const [selectedVideoIndex, setSelectedVideoIndex] = useState(0);

  useEffect(() => {
    let cancelled = false;
    listStructuredLearningSectionVideos(sectionId)
      .then((list) => {
        if (!cancelled) setPublishedVideos(list.filter((v) => v.IsPublished));
      })
      .catch(() => {
        if (!cancelled) setPublishedVideos([]);
      });
    return () => { cancelled = true; };
  }, [sectionId, videoRefreshKey]);

  const hasVideos = publishedVideos.length > 0;
  const areVideosFinished = !hasVideos || watchedVideoIds.size >= publishedVideos.length;

  const meta = STEP_META[step.StepType] ?? { labelKey: step.StepType, Icon: BookOpenText };
  const isEditing = mode === 'edit';
  const isEditableStepType = step.StepType === 'Hypothesis' || step.StepType === 'Teaching';

  const teachingShowsVideo = step.StepType === 'Teaching' && !isEditing && teachingSubStep === 'videos';

  // Course design toggle (2026-10-06) — when "Q&A with the professor" is
  // off, any transition that would normally land on the 'qa' sub-step
  // instead finishes the Teaching step right away.
  const goToQaOrFinishTeaching = () => {
    onComplete();
    onNext?.();
  };

  // Check if professor lecture audio or metadata exists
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
  // Tracks which real-frame scene is currently playing (2026-11-05) so the
  // "Learn" text block below can show ONLY that scene's own narration chunk
  // instead of always rendering the full step.Content — keeping image,
  // audio, and visible text perfectly in sync as the learner moves through
  // an Engram's multiple real video frames.
  const [activeSceneIndex, setActiveSceneIndex] = useState(0);
  const teachingDisplayContent = hasScenes
    ? (scenesForPlayer[activeSceneIndex]?.Text || step.Content)
    : step.Content;

  // Engram Cards (2026-10-08) — YoungLearner-only "Aprende" sequential
  // experience: one atomic concept per card (e.g. "Perro", "Gato"), each
  // auto-played and locked in order. Only ever present in StepDataJson for
  // documents whose PedagogicalAudience is "YoungLearner" (see
  // StructuredLearningEngramCardService's own gate) — absent (empty array)
  // for every "Standard" (enterprise) document, which keeps falling back to
  // Scenes/the old presentation exactly as before. When both "Cards" and
  // "Scenes" happen to be present, Cards takes priority (it is the more
  // specific, newer YoungLearner presentation).
  const cardsForPlayer = useMemo(() => {
    if (step.StepType !== 'Teaching' || !step.StepDataJson) return [];
    try {
      const parsed = JSON.parse(step.StepDataJson) as { Cards?: EngramCardData[] };
      return parsed.Cards ?? [];
    } catch {
      return [];
    }
  }, [step.StepType, step.StepDataJson]);
  const hasCards = cardsForPlayer.length > 0;
  // Keeps the lesson illustration pinned in view (sticky, left column) while the
  // lecture text scrolls independently on the right — only for the no-scenes,
  // no-cards "listen" reading experience; the scene/card players and other step
  // types keep their existing single-column layout untouched.
  const isListenLayout = step.StepType === 'Teaching' && !teachingShowsVideo && !hasScenes && !hasCards;

  // Attached images (2026-11-12): user-uploaded reference images for this
  // Engram's Teaching step, shown alongside the AI-generated lesson image
  // during Learn (all modes) — not just while editing. In edit mode the
  // gallery also shows even with zero images yet, so the first one can be
  // attached; add/delete controls stay edit-mode-only.
  const showAttachedImagesGallery = (sourceIllustrations?.length ?? 0) > 0 || (mode === 'edit' && !!onAddSourceFrame);
  const explainedFrameCount = (sourceIllustrations ?? []).filter((i) => i.IsExplainedByAi).length;
  const maxExplainedFramesReached = explainedFrameCount >= 3;
  const attachedImagesGallery = step.StepType === 'Teaching' && showAttachedImagesGallery && (
    <div className="mt-4 rounded-xl border border-sky-500/20 bg-sky-500/[0.06] p-3">
      <div className="flex items-center gap-1.5 text-xs font-semibold text-sky-300">
        <Camera className="h-4 w-4 text-sky-400" />
        <span>{t('structuredLearningCourse.sourceImagesBadge')}</span>
        {mode === 'edit' && (
          <span className="ml-auto flex items-center gap-2 text-[10px] font-normal text-sky-400/70">
            {(sourceIllustrations?.length ?? 0) > 0 && t('structuredLearningCourse.sourceImagesDeleteHint')}
            {onAddSourceFrame && (
              <>
                <input
                  ref={addSourceFrameInputRef}
                  type="file"
                  accept="image/*"
                  className="hidden"
                  onChange={handleAddSourceFrameFileChange}
                />
                <button
                  type="button"
                  onClick={() => addSourceFrameInputRef.current?.click()}
                  className="flex items-center gap-1 rounded-md border border-sky-500/40 bg-sky-500/10 px-2 py-0.5 font-semibold text-sky-300 hover:bg-sky-500/20"
                >
                  <Plus className="h-3 w-3" /> {t('structuredLearningCourse.sourceImagesAddButton')}
                </button>
              </>
            )}
            {onGenerateSourceFrame && (
              <button
                type="button"
                onClick={() => setShowGeneratePanel((v) => !v)}
                className="flex items-center gap-1 rounded-md border border-purple-500/40 bg-purple-500/10 px-2 py-0.5 font-semibold text-purple-300 hover:bg-purple-500/20"
              >
                <Wand2 className="h-3 w-3" /> {t('structuredLearningCourse.sourceImagesGenerateButton')}
              </button>
            )}
          </span>
        )}
      </div>
      {mode === 'edit' && onGenerateSourceFrame && showGeneratePanel && (
        <div className="mt-2 w-full max-w-2xl rounded-lg border border-purple-500/30 bg-purple-500/[0.06] p-3">
          <textarea
            value={generatePrompt}
            onChange={(e) => setGeneratePrompt(e.target.value)}
            disabled={isGeneratingSourceFrame}
            maxLength={800}
            rows={6}
            placeholder={t('structuredLearningCourse.sourceImagesGeneratePromptPlaceholder')}
            className="w-full resize-y rounded-md border border-white/10 bg-black/20 px-3 py-2 text-sm text-slate-100 placeholder:text-slate-500 focus:border-purple-400/60 focus:outline-none"
          />
          <div className="mt-1.5 flex flex-wrap items-center gap-2">
            <input
              ref={generateReferenceInputRef}
              type="file"
              accept="image/*"
              className="hidden"
              onChange={handleGenerateReferenceFileChange}
            />
            <button
              type="button"
              disabled={isGeneratingSourceFrame}
              onClick={() => generateReferenceInputRef.current?.click()}
              className="flex items-center gap-1 rounded-md border border-white/15 bg-white/5 px-2 py-0.5 text-[10px] font-medium text-slate-300 hover:bg-white/10 disabled:opacity-40"
            >
              <Upload className="h-3 w-3" />
              {generateReferenceImageName ?? t('structuredLearningCourse.sourceImagesGenerateLogoButton')}
            </button>
            {generateReferenceImageBase64 && (
              <button
                type="button"
                disabled={isGeneratingSourceFrame}
                onClick={() => {
                  setGenerateReferenceImageBase64(null);
                  setGenerateReferenceImageName(null);
                }}
                className="text-[10px] font-medium text-slate-400 hover:text-slate-200"
              >
                {t('structuredLearningCourse.sourceImagesGenerateRemoveLogo')}
              </button>
            )}
            <button
              type="button"
              disabled={!generatePrompt.trim() || isGeneratingSourceFrame}
              onClick={handleGenerateSourceFrame}
              className="ml-auto flex items-center gap-1 rounded-md bg-purple-600 px-2.5 py-1 text-[10px] font-semibold text-white hover:bg-purple-500 disabled:cursor-not-allowed disabled:opacity-40"
            >
              {isGeneratingSourceFrame ? <Loader2 className="h-3 w-3 animate-spin" /> : <Wand2 className="h-3 w-3" />}
              {isGeneratingSourceFrame
                ? t('structuredLearningCourse.sourceImagesGenerating')
                : t('structuredLearningCourse.sourceImagesGenerateSubmit')}
            </button>
          </div>
          {generateFrameError && <p className="mt-1 text-[10px] text-red-400">{generateFrameError}</p>}
        </div>
      )}
      {(sourceIllustrations?.length ?? 0) > 0 ? (
        <div className="mt-2 flex flex-wrap items-start gap-3">
          {(sourceIllustrations ?? []).map((illustration) => (
            <div key={illustration.StructuredLearningIllustrationId} className="flex w-56 flex-col gap-1.5">
            <div className="group relative">
              {/* ZoomableIllustration's enlarge modal is a separate overlay that never
                  unmounts this card's CompactAudioPlayer, so the voice explanation keeps
                  playing uninterrupted while the image is viewed bigger. */}
              <ZoomableIllustration
                illustrationId={illustration.StructuredLearningIllustrationId}
                alt={illustration.Caption ?? t('structuredLearningCourse.sourceImagesBadge')}
                className="h-44 w-full rounded-lg border border-white/10 object-cover"
                onImageClick={
                  illustration.IsExplainedByAi && illustration.AiExplanationText
                    ? () => setQaModalImage(illustration)
                    : undefined
                }
              />
              {typeof illustration.VideoTimestampSeconds === 'number' && (
                <span className="absolute left-1 bottom-1 rounded bg-black/70 px-1.5 py-0.5 text-[10px] font-medium text-white">
                  {formatVideoTimestamp(illustration.VideoTimestampSeconds)}
                </span>
              )}
              {mode === 'edit' && onDeleteSourceFrame && (
                <button
                  type="button"
                  onClick={() => setConfirmDeleteFrameId(illustration.StructuredLearningIllustrationId)}
                  title={t('structuredLearningCourse.sourceImagesDeleteTooltip')}
                  className="absolute left-1 top-1 z-20 rounded-full bg-black/70 p-1 text-white transition-opacity hover:bg-red-600"
                >
                  <X className="h-3.5 w-3.5" />
                </button>
              )}
            </div>
            {mode === 'edit' && onExplainSourceFrame && (
              // Always-visible (not hover-only) so the action is discoverable — it was
              // previously a tiny hover-reveal overlay on the thumbnail and easy to miss.
              illustration.IsExplainedByAi ? (
                <div className="flex w-full items-center gap-1">
                  <span className="flex flex-1 items-center justify-center gap-1 rounded-md bg-emerald-600/20 px-1.5 py-1 text-[10px] font-medium text-emerald-300">
                    <Sparkles className="h-3 w-3" /> {t('structuredLearningCourse.sourceImagesExplainedBadge')}
                  </span>
                  <button
                    type="button"
                    disabled={explainingFrameId !== null}
                    onClick={() => handleExplainSourceFrame(illustration.StructuredLearningIllustrationId)}
                    title={t('structuredLearningCourse.sourceImagesExplainAgainTooltip')}
                    className="flex items-center justify-center rounded-md border border-sky-500/40 bg-sky-500/10 p-1 text-sky-300 hover:bg-sky-500/20 disabled:cursor-not-allowed disabled:opacity-40"
                  >
                    {explainingFrameId === illustration.StructuredLearningIllustrationId ? (
                      <Loader2 className="h-3 w-3 animate-spin" />
                    ) : (
                      <RefreshCw className="h-3 w-3" />
                    )}
                  </button>
                </div>
              ) : (
                <button
                  type="button"
                  disabled={explainingFrameId !== null || maxExplainedFramesReached}
                  onClick={() => handleExplainSourceFrame(illustration.StructuredLearningIllustrationId)}
                  title={maxExplainedFramesReached ? t('structuredLearningCourse.sourceImagesExplainMaxReached') : t('structuredLearningCourse.sourceImagesExplainTooltip')}
                  className="flex w-full items-center justify-center gap-1 rounded-md border border-sky-500/40 bg-sky-500/10 px-1.5 py-1 text-[10px] font-semibold text-sky-300 hover:bg-sky-500/20 disabled:cursor-not-allowed disabled:opacity-40"
                >
                  {explainingFrameId === illustration.StructuredLearningIllustrationId ? (
                    <Loader2 className="h-3 w-3 animate-spin" />
                  ) : (
                    <Sparkles className="h-3 w-3" />
                  )}
                  {explainingFrameId === illustration.StructuredLearningIllustrationId
                    ? t('structuredLearningCourse.sourceImagesExplaining')
                    : t('structuredLearningCourse.sourceImagesExplainButton')}
                </button>
              )
            )}
            {illustration.IsExplainedByAi && illustration.AiExplanationText && (
              // This image's OWN standalone explanation text + audio (2026-11-12,
              // revised) — completely separate from the main lesson image/lecture,
              // which are never touched by this feature.
              <div className="rounded-lg border border-emerald-500/20 bg-emerald-500/[0.06] p-1.5">
                <p className="max-h-16 overflow-y-auto whitespace-pre-line text-[10px] leading-snug text-slate-200">
                  {illustration.AiExplanationText}
                </p>
                {illustration.HasExplanationAudio && (
                  <CompactAudioPlayer
                    className="mt-1"
                    src={apiImageUrl(`/studio/structured-learning/source-frames/${illustration.StructuredLearningIllustrationId}/explanation-audio`)}
                  />
                )}
                {illustration.AiExplanationCitations && illustration.AiExplanationCitations.length > 0 && (
                  // Sources used to enrich this image's explanation with live web research
                  // (2026-11-12) beyond what's literally visible — matches the main lecture's
                  // web-citation pill style, just more compact for this narrow card.
                  <div className="mt-1 flex flex-wrap gap-1">
                    {illustration.AiExplanationCitations.slice(0, 3).map((url, i) => {
                      try {
                        const host = new URL(url).hostname.replace(/^www\./, '');
                        return (
                          <a
                            key={i}
                            href={url}
                            target="_blank"
                            rel="noopener noreferrer"
                            title={url}
                            className="rounded bg-indigo-500/15 px-1 py-0.5 text-[9px] text-indigo-300 hover:bg-indigo-500/25 hover:underline"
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
                <div className="mt-1.5">
                  <button
                    type="button"
                    onClick={() => setQaModalImage(illustration)}
                    className="flex w-full items-center justify-center gap-1 rounded-md border border-indigo-500/30 bg-indigo-500/10 px-1.5 py-1 text-[10px] font-medium text-indigo-300 hover:bg-indigo-500/20"
                  >
                    <Sparkles className="h-3 w-3" /> {t('structuredLearningCourse.imageQaAskButton')}
                  </button>
                </div>
              </div>
            )}
            </div>
          ))}
        </div>
      ) : (
        mode === 'edit' && <p className="mt-2 text-[11px] text-sky-400/70">{t('structuredLearningCourse.sourceImagesEmptyHint')}</p>
      )}
      {qaModalImage && (
        <ImageQaModal
          illustrationId={qaModalImage.StructuredLearningIllustrationId}
          explanationText={qaModalImage.AiExplanationText ?? ''}
          citations={qaModalImage.AiExplanationCitations}
          hasExplanationAudio={qaModalImage.HasExplanationAudio}
          personId={user?.memberId || undefined}
          personName={user?.email ? user.email.split('@')[0] : undefined}
          onClose={() => setQaModalImage(null)}
        />
      )}
      {mode === 'edit' && onExplainSourceFrame && (sourceIllustrations?.length ?? 0) > 0 && (
        <p className="mt-2 text-[11px] text-sky-400/70">
          {t('structuredLearningCourse.sourceImagesExplainHint', { count: explainedFrameCount, max: 3 })}
        </p>
      )}
      {explainFrameError && (
        <p className="mt-1 flex items-center gap-1 text-[11px] text-red-400">
          <AlertTriangle className="h-3 w-3" /> {explainFrameError}
        </p>
      )}
    </div>
  );

  // 2026-10-06: students can move on to the next Learn sub-step (videos/Q&A/Deep
  // Dive) without having to finish listening to the whole lecture audio first.
  const canGoToVideos = true;

  // Signal completion of the whole Teaching step (unlocks Deep Dive) when videos
  // are done (audio no longer gates progress, 2026-10-06).
  useEffect(() => {
    if (step.StepType !== 'Teaching') return;
    const videosDone = !hasVideos || areVideosFinished;
    if (videosDone) {
      onComplete();
    }
  }, [step.StepType, hasAudio, isAudioFinished, hasVideos, areVideosFinished, onComplete]);

  const webCitations = useMemo(() => {
    if (step.WebSearchCitations && step.WebSearchCitations.length > 0) return step.WebSearchCitations;
    if (step.StepDataJson) {
      try {
        const parsed = JSON.parse(step.StepDataJson);
        if (Array.isArray(parsed.WebSearchCitations) && parsed.WebSearchCitations.length > 0) {
          return parsed.WebSearchCitations as string[];
        }
      } catch { }
    }
    return [];
  }, [step.StepDataJson, step.WebSearchCitations]);

  // Extract just the small IllustrationId GUID from StepDataJson (NOT the whole JSON
  // blob — that caused a 414 "URI Too Long" server error, 2026-11-11) to include in the
  // cache key. It always changes on every image regenerate, so the audio cache key
  // reliably busts every time, instead of relying on Content.length alone, which can
  // coincidentally stay identical even though the audio was re-synthesized.
  const stepIllustrationId = useMemo(() => {
    if (!step.StepDataJson) return '';
    try {
      return (JSON.parse(step.StepDataJson) as { IllustrationId?: string }).IllustrationId ?? '';
    } catch {
      return '';
    }
  }, [step.StepDataJson]);
  const audioCacheKey = `${step.HumanApprovedAtUtc || ''}_${step.Content.length}_${stepIllustrationId}_${videoRefreshKey}`;
  const audioUrl = `http://localhost:7071/api/studio/structured-learning/sections/${sectionId}/audio?v=${encodeURIComponent(audioCacheKey)}`;

  return (
    <div className="space-y-4">
      {teachingQaModalOpen && (
        <TeachingQaModal
          illustrationId={stepIllustrationId || null}
          lessonText={step.Content}
          audioUrl={hasAudio ? audioUrl : undefined}
          structuredLearningSectionStepId={step.StructuredLearningSectionStepId}
          enableVoice={enableQaProfessorVoice}
          personId={user?.memberId || undefined}
          personName={user?.email ? user.email.split('@')[0] : undefined}
          onClose={() => setTeachingQaModalOpen(false)}
        />
      )}
      {step.StepType === 'Teaching' && (
        <div className="flex flex-col sm:flex-row items-stretch sm:items-center gap-2 rounded-2xl border border-white/10 bg-slate-900/60 p-1.5 shadow-lg shadow-black/20">
          <button
            type="button"
            onClick={() => {
              if (teachingSubStep === 'listen' && showQaProfessorStep) {
                setTeachingQaModalOpen(true);
                return;
              }
              setTeachingSubStep('listen');
            }}
            title={teachingSubStep === 'listen' && showQaProfessorStep ? (t('structuredLearningCourse.teachingQaTitle') as string) : undefined}
            className={`flex flex-1 items-center justify-center gap-2 rounded-xl py-2.5 px-3 text-xs font-semibold transition-all ${
              teachingSubStep === 'listen'
                ? 'bg-gradient-to-r from-blue-500 to-indigo-500 text-white shadow-md shadow-blue-500/25'
                : 'text-slate-400 hover:text-white hover:bg-white/[0.05]'
            }`}
          >
            <Headphones className="h-4 w-4" />
            <span>{t('structuredLearningCourse.teachingStepListen')}</span>
            {hasAudio && isAudioFinished && <CheckCircle2 className="h-3.5 w-3.5 text-emerald-300 ml-1" />}
            {teachingSubStep === 'listen' && showQaProfessorStep && (
              <Bot className="h-3.5 w-3.5 ml-1 opacity-90" />
            )}
          </button>

          {hasVideos && (
            <button
              type="button"
              disabled={!canGoToVideos}
              onClick={() => {
                if (!canGoToVideos) return;
                setTeachingSubStep('videos');
              }}
              title={!canGoToVideos ? (t('structuredLearningCourse.teachingListenAllToUnlockVideosTooltip') as string) : undefined}
              className={`flex flex-1 items-center justify-center gap-2 rounded-xl py-2.5 px-3 text-xs font-semibold transition-all ${
                teachingSubStep === 'videos'
                  ? 'bg-gradient-to-r from-sky-500 to-blue-500 text-white shadow-md shadow-sky-500/25'
                  : !canGoToVideos
                  ? 'cursor-not-allowed opacity-40 text-slate-500 bg-white/[0.02]'
                  : 'text-slate-400 hover:text-white hover:bg-white/[0.05]'
              }`}
            >
              {!canGoToVideos ? <Lock className="h-4 w-4 text-amber-400" /> : <Video className="h-4 w-4 text-sky-300" />}
              <span>{t('structuredLearningCourse.teachingStepVideos', { watched: watchedVideoIds.size, total: publishedVideos.length })}</span>
              {!canGoToVideos ? (
                <span className="rounded-full bg-amber-500/20 px-1.5 py-0.5 text-[10px] text-amber-300">{t('structuredLearningCourse.teachingLockedBadge')}</span>
              ) : areVideosFinished ? (
                <CheckCircle2 className="h-3.5 w-3.5 text-sky-300 ml-1" />
              ) : null}
            </button>
          )}

        </div>
      )}

      {step.StepType === 'Teaching' && teachingSubStep === 'videos' && hasVideos ? (
        <div className="space-y-4 animate-fade-in">
          <div className="overflow-hidden rounded-3xl border border-sky-500/30 bg-slate-950/40 p-6 shadow-2xl shadow-black/20">
            <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-3 mb-5 border-b border-white/10 pb-4">
              <div className="flex items-center gap-2.5">
                <div className="flex h-9 w-9 items-center justify-center rounded-xl bg-sky-500/20 text-sky-300">
                  <Video className="h-5 w-5" />
                </div>
                <div>
                  <h3 className="text-base font-bold text-white">{t('structuredLearningCourse.teachingVideosTitle')}</h3>
                  <p className="text-xs text-slate-400">
                    {t('structuredLearningCourse.teachingVideosDescription')}
                  </p>
                </div>
              </div>
              <div className="flex items-center gap-2">
                <span className="text-xs font-medium text-slate-300">
                  {t('structuredLearningCourse.teachingVideosWatchedCount', { watched: watchedVideoIds.size, total: publishedVideos.length })}
                </span>
                {areVideosFinished && (
                  <span className="flex items-center gap-1 rounded-full bg-emerald-500/20 border border-emerald-500/30 px-2 py-0.5 text-[11px] font-semibold text-emerald-300">
                    <CheckCircle2 className="h-3.5 w-3.5" /> {t('structuredLearningCourse.teachingVideosCompletedBadge')}
                  </span>
                )}
              </div>
            </div>

            {/* Video Selector Tabs */}
            <div className="flex flex-wrap gap-2 mb-4">
              {publishedVideos.map((v, i) => {
                const isWatched = watchedVideoIds.has(v.IllustrationId);
                const isSelected = i === selectedVideoIndex;
                return (
                  <button
                    key={v.IllustrationId}
                    type="button"
                    onClick={() => setSelectedVideoIndex(i)}
                    className={`flex items-center gap-2 rounded-xl px-3.5 py-2 text-xs font-semibold border transition-all ${
                      isSelected
                        ? 'border-sky-400 bg-sky-500/20 text-sky-200 shadow-md shadow-sky-500/20'
                        : 'border-white/10 bg-white/[0.02] text-slate-400 hover:border-white/20 hover:text-white'
                    }`}
                  >
                    <Video className="h-3.5 w-3.5" />
                    <span>{t('structuredLearningCourse.teachingVideoTab', { number: i + 1 })}</span>
                    {isWatched && <CheckCircle2 className="h-3.5 w-3.5 text-emerald-400 ml-1" />}
                  </button>
                );
              })}
            </div>

            {/* Current Video Player */}
            {publishedVideos[selectedVideoIndex] && (
              <div className="space-y-3">
                <div className="overflow-hidden rounded-2xl border border-white/10 bg-black">
                  <video
                    key={publishedVideos[selectedVideoIndex].IllustrationId}
                    src={apiImageUrl(`/illustrations/structured-learning/${publishedVideos[selectedVideoIndex].IllustrationId}/image`)}
                    controls
                    className="w-full max-h-[460px] object-contain bg-black"
                    onEnded={() => {
                      const curId = publishedVideos[selectedVideoIndex].IllustrationId;
                      setWatchedVideoIds((prev) => new Set([...prev, curId]));
                    }}
                  />
                </div>

                <div className="flex items-center justify-between text-xs text-slate-400">
                  <p className="line-clamp-2 max-w-xl text-slate-300">
                    {publishedVideos[selectedVideoIndex].Prompt}
                  </p>
                  <button
                    type="button"
                    onClick={() => {
                      const curId = publishedVideos[selectedVideoIndex].IllustrationId;
                      setWatchedVideoIds((prev) => new Set([...prev, curId]));
                    }}
                    className={`inline-flex shrink-0 items-center gap-1.5 rounded-lg px-3 py-1.5 text-xs font-semibold border transition-colors ${
                      watchedVideoIds.has(publishedVideos[selectedVideoIndex].IllustrationId)
                        ? 'border-emerald-500/40 bg-emerald-500/10 text-emerald-300'
                        : 'border-white/20 bg-white/[0.05] text-slate-200 hover:bg-white/10'
                    }`}
                  >
                    {watchedVideoIds.has(publishedVideos[selectedVideoIndex].IllustrationId) ? (
                      <>
                        <Check className="h-3.5 w-3.5" />
                        <span>{t('structuredLearningCourse.teachingVideoCompleted')}</span>
                      </>
                    ) : (
                      <span>{t('structuredLearningCourse.teachingVideoMarkWatched')}</span>
                    )}
                  </button>
                </div>
              </div>
            )}

            {/* Bottom Actions */}
            <div className="mt-6 flex flex-col sm:flex-row items-start sm:items-center justify-between gap-3 border-t border-white/10 pt-4">
              <button
                type="button"
                onClick={() => setTeachingSubStep('listen')}
                className="inline-flex items-center gap-1.5 text-xs font-medium text-slate-400 hover:text-slate-200"
              >
                <ArrowLeft className="h-3.5 w-3.5" />
                <span>{t('structuredLearningCourse.teachingBackToAudio')}</span>
              </button>

              <div className="flex items-center gap-3">
                {isEditing && (
                  <button
                    type="button"
                    onClick={() => {
                      setWatchedVideoIds(new Set(publishedVideos.map((v) => v.IllustrationId)));
                    }}
                    className="text-[11px] text-slate-500 hover:text-slate-300 underline"
                  >
                    {t('structuredLearningCourse.teachingMarkAllWatchedEdit')}
                  </button>
                )}
                <button
                  type="button"
                  disabled={!areVideosFinished}
                  onClick={() => {
                    if (!areVideosFinished) return;
                    goToQaOrFinishTeaching();
                  }}
                  className={`inline-flex items-center gap-2 rounded-xl px-4 py-2 text-xs font-semibold shadow-lg transition-all ${
                    areVideosFinished
                      ? 'bg-gradient-to-r from-indigo-500 to-violet-500 text-white shadow-indigo-500/25 hover:scale-[1.02]'
                      : 'bg-slate-800 text-slate-500 cursor-not-allowed opacity-50'
                  }`}
                >
                  {!areVideosFinished ? <Lock className="h-4 w-4" /> : <ArrowRight className="h-4 w-4" />}
                  <span>{t('common.continue')}</span>
                </button>
              </div>
            </div>
          </div>
        </div>
      ) : (
        <>
          {step.StepType === 'Teaching' && !teachingShowsVideo && hasCards && (
            <EngramCardSequencePlayer
              sectionId={sectionId}
              cards={cardsForPlayer}
              language={courseLanguage}
              isAudioFinished={isAudioFinished}
              onAllCardsFinished={() => {
                setIsAudioFinished(true);
                setAudioProgressPercent(100);
              }}
              onContinue={() => {
                if (hasVideos) {
                  setTeachingSubStep('videos');
                } else {
                  goToQaOrFinishTeaching();
                }
              }}
              continueLabel={hasVideos ? t('structuredLearningCourse.teachingGoToVideosStep') : t('common.continue')}
            />
          )}

          {step.StepType === 'Teaching' && !teachingShowsVideo && !hasCards && hasScenes && (
            <SyncedLectureScenePlayer
              sectionId={sectionId}
              scenes={scenesForPlayer}
              mode={mode}
              isAudioFinished={isAudioFinished}
              onSceneChange={setActiveSceneIndex}
              onAllScenesFinished={() => {
                setIsAudioFinished(true);
                setAudioProgressPercent(100);
              }}
              onSceneDeleted={() => {
                try {
                  const parsed = JSON.parse(step.StepDataJson ?? '{}') as {
                    Scenes?: { SceneIndex: number; Text: string; IllustrationId: string | null; AlternateIllustrationId?: string | null; AudioStoragePath: string | null }[];
                  };
                  const remaining = (parsed.Scenes ?? [])
                    .filter((_, i) => i !== activeSceneIndex)
                    .map((s, i) => ({ ...s, SceneIndex: i }));
                  onStepUpdated({ ...step, StepDataJson: JSON.stringify({ ...parsed, Scenes: remaining }) });
                } catch {
                  // If StepDataJson can't be parsed client-side, the server-side delete
                  // already succeeded — a page refresh will still show the right result.
                }
              }}
              onContinue={() => {
                if (hasVideos) {
                  setTeachingSubStep('videos');
                } else {
                  goToQaOrFinishTeaching();
                }
              }}
              continueLabel={hasVideos ? t('structuredLearningCourse.teachingGoToVideosStep') : t('common.continue')}
            />
          )}

          <div className={isListenLayout ? 'md:grid md:grid-cols-2 md:items-start md:gap-6' : undefined}>
          {isListenLayout && (
            <div className="md:sticky md:top-20 md:max-h-[calc(100vh-6rem)] md:self-start md:overflow-y-auto md:pr-1">
              <StepIllustration
                stepDataJson={step.StepDataJson}
                className="h-64 sm:h-80 md:h-[32rem] w-full rounded-xl bg-slate-950/50 object-contain object-center"
                onImageClick={showQaProfessorStep ? () => setTeachingQaModalOpen(true) : undefined}
              />
              {isEditing && <LessonIllustrationRegenerateBox sectionId={sectionId} step={step} onUpdated={onStepUpdated} sourceIllustrations={sourceIllustrations} />}
              {attachedImagesGallery}
            </div>
          )}
          <div className="min-w-0 space-y-4">
          {!isListenLayout && attachedImagesGallery}
          {step.StepType === 'Teaching' && !teachingShowsVideo && hasAudio && !hasScenes && !hasCards && (
            <div className="flex flex-col gap-2 rounded-2xl border border-emerald-500/30 bg-emerald-500/10 p-4">
              <div className="flex items-center justify-between">
                <div className="flex items-center gap-2">
                  <Volume2 className="h-4 w-4 text-emerald-400" />
                  <span className="text-sm font-semibold text-emerald-300">
                    {t('structuredLearningCourse.teachingAudioTitle')}
                  </span>
                </div>
                {isAudioFinished ? (
                  <span className="flex items-center gap-1 rounded-full bg-emerald-500/20 border border-emerald-500/40 px-2.5 py-0.5 text-[11px] font-medium text-emerald-300">
                    <CheckCircle2 className="h-3 w-3" /> {t('structuredLearningCourse.teachingAudioCompleted')}
                  </span>
                ) : (
                  <span className="flex items-center gap-1 rounded-full bg-amber-500/20 border border-amber-500/30 px-2.5 py-0.5 text-[11px] font-medium text-amber-300">
                    <Lock className="h-3 w-3" /> {audioProgressPercent > 0 ? t('structuredLearningCourse.teachingAudioListening', { percent: audioProgressPercent }) : t('structuredLearningCourse.teachingAudioListenToContinue')}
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
                Your browser does not support audio playback.
              </audio>
              <div className="flex items-center justify-between pt-1 text-xs text-slate-400 border-t border-emerald-500/20">
                {isAudioFinished ? (
                  <span className="text-emerald-300 font-medium flex items-center gap-1">
                    <Check className="h-3.5 w-3.5" /> {t('structuredLearningCourse.teachingAudioCompletedMsg')}
                  </span>
                ) : (
                  <div className="flex items-center gap-2">
                    <span className="text-amber-300/90 flex items-center gap-1">
                      <Volume2 className="h-3.5 w-3.5" /> {t('structuredLearningCourse.teachingAudioMustListenMsg')}
                    </span>
                    {isEditing && (
                      <button
                        type="button"
                        onClick={() => {
                          setIsAudioFinished(true);
                        }}
                        className="text-[10px] text-slate-500 hover:text-slate-300 underline"
                      >
                        {t('structuredLearningCourse.teachingAudioSkipEdit')}
                      </button>
                    )}
                  </div>
                )}
                <button
                  type="button"
                  onClick={() => {
                    if (hasVideos) {
                      setTeachingSubStep('videos');
                    } else {
                      goToQaOrFinishTeaching();
                    }
                  }}
                  className="inline-flex items-center gap-1 font-semibold text-emerald-300 hover:text-emerald-200 cursor-pointer transition-colors"
                >
                  <span>{hasVideos ? t('structuredLearningCourse.teachingGoToVideosStep') : t('common.continue')}</span>
                  <ArrowRight className="h-3.5 w-3.5" />
                </button>
              </div>
            </div>
          )}

          <div className="overflow-hidden rounded-3xl border border-white/10 bg-slate-950/30 shadow-2xl shadow-black/10">
            {(step.StepType === 'Hypothesis' || (step.StepType === 'Teaching' && !isListenLayout && !teachingShowsVideo && !hasScenes && !hasCards)) && <StepIllustration stepDataJson={step.StepDataJson} />}
            <div className="px-5 py-6 sm:px-8 sm:py-8">
              <p className="text-xs font-semibold uppercase tracking-wide text-brand-400">{t(`structuredLearningCourse.${meta.labelKey}`)}</p>
              {step.StepType === 'Hypothesis' && step.Content && (
                <RichStepContent content={step.Content.replace(/^ContractVersion:\s*[^\n]+\s*/i, '').trim() || step.Content} />
              )}
              {step.StepType === 'Hypothesis' && !isEditing && (
                <HypothesisQuestionCard sectionId={sectionId} step={step} />
              )}
              {step.StepType === 'Teaching' ? (
                // Scene text is rendered inside SyncedLectureScenePlayer itself (next to its
                // own image, in the two-column split layout) — skip the duplicate copy here.
                !hasScenes && <RichStepContent content={teachingDisplayContent} />
              ) : (
                step.StepType !== 'Hypothesis' && step.StepType !== 'Production' && step.Content && <RichStepContent content={step.Content} />
              )}

              {webCitations.length > 0 && (
                <div className="mt-4 rounded-xl border border-indigo-500/20 bg-indigo-500/[0.06] p-3 text-xs text-indigo-200">
                  <div className="flex items-center gap-1.5 font-semibold text-indigo-300">
                    <Globe className="h-4 w-4 text-indigo-400" />
                    <span>{t('structuredLearningCourse.webSearchBadge')}</span>
                    <span className="ml-auto rounded-full bg-indigo-500/20 px-2 py-0.5 text-[10px] text-indigo-300">
                      {t('structuredLearningCourse.webSearchSourcesCount', { count: webCitations.length })}
                    </span>
                  </div>
                  <div className="mt-2 flex flex-wrap gap-1.5">
                    {webCitations.slice(0, 6).map((url, i) => {
                      try {
                        const host = new URL(url).hostname.replace(/^www\./, '');
                        return (
                          <a key={i} href={url} target="_blank" rel="noopener noreferrer" className="rounded-md bg-white/[0.05] px-2 py-0.5 text-[11px] text-sky-300 hover:bg-white/[0.1] hover:underline" title={url}>
                            🔗 {host}
                          </a>
                        );
                      } catch {
                        return null;
                      }
                    })}
                  </div>
                </div>
              )}

              {step.StepType === 'Teaching' && mode !== 'edit' && sourceVideoText && (
                <div className="mt-4 rounded-xl border border-white/10 bg-slate-900/60 p-3">
                  <button
                    type="button"
                    onClick={() => setShowOriginalVideoText((v) => !v)}
                    className="flex w-full items-center gap-1.5 text-left text-xs font-semibold text-slate-200"
                  >
                    <FileText className="h-4 w-4 text-amber-400" />
                    <span>{t('structuredLearningCourse.originalVideoContentBadge')}</span>
                    {(typeof videoStartSeconds === 'number' || typeof videoEndSeconds === 'number') && (
                      <span className="rounded bg-black/40 px-1.5 py-0.5 text-[10px] font-medium text-amber-300">
                        {typeof videoStartSeconds === 'number' ? formatVideoTimestamp(videoStartSeconds) : '--:--'}
                        {' – '}
                        {typeof videoEndSeconds === 'number' ? formatVideoTimestamp(videoEndSeconds) : '--:--'}
                      </span>
                    )}
                    {showOriginalVideoText ? (
                      <ChevronUp className="ml-auto h-3.5 w-3.5 text-slate-400" />
                    ) : (
                      <ChevronDown className="ml-auto h-3.5 w-3.5 text-slate-400" />
                    )}
                  </button>
                  {showOriginalVideoText && (
                    <p className="mt-2 whitespace-pre-wrap text-xs leading-relaxed text-slate-300">{sourceVideoText}</p>
                  )}
                </div>
              )}

              {step.StepType === 'Teaching' && (
                <div className="mt-6 flex flex-col sm:flex-row items-start sm:items-center justify-between gap-3 rounded-2xl border border-white/5 bg-white/[0.02] p-4">
                  <span className="text-xs text-slate-400">
                    {!canGoToVideos
                      ? t('structuredLearningCourse.teachingGateListenAudio')
                      : !areVideosFinished
                      ? t('structuredLearningCourse.teachingGateWatchVideos')
                      : t('structuredLearningCourse.teachingGateCompleted')}
                  </span>
                  <button
                    type="button"
                    disabled={!canGoToVideos}
                    onClick={() => {
                      if (!canGoToVideos) return;
                      if (hasVideos) {
                        setTeachingSubStep('videos');
                      } else {
                        goToQaOrFinishTeaching();
                      }
                    }}
                    className={`inline-flex items-center gap-2 rounded-xl px-4 py-2 text-xs font-semibold shadow-lg transition-all ${
                      !canGoToVideos
                        ? 'bg-slate-800 text-slate-500 cursor-not-allowed opacity-50 shadow-none'
                        : 'bg-gradient-to-r from-brand-500 to-indigo-500 text-white shadow-brand-500/20 hover:scale-[1.02] active:scale-[0.98]'
                    }`}
                  >
                    {!canGoToVideos ? <Lock className="h-4 w-4" /> : hasVideos ? <Video className="h-4 w-4" /> : <ArrowRight className="h-4 w-4" />}
                    <span>{hasVideos ? t('structuredLearningCourse.teachingContinueToVideos') : t('common.continue')}</span>
                  </button>
                </div>
              )}

              {isEditing && isEditableStepType && (
                <>
                  {step.StepType === 'Teaching' && <VideoGenerationBox sectionId={sectionId} step={step} allSteps={allSteps} onVideosChanged={() => setVideoRefreshKey((k) => k + 1)} />}
                  {step.StepType === 'Teaching' && <TeachingTimelineEditor sectionId={sectionId} step={step} onUpdated={onStepUpdated} refreshKey={videoRefreshKey} />}
                </>
              )}

              {step.StepType === 'DeepDive' && step.StepDataJson && (
                isEditing ? (
                  <DeepDiveCardsEditor sectionId={sectionId} step={step} onUpdated={onStepUpdated} />
                ) : (
                  <DeepDiveQuiz sectionId={sectionId} stepId={step.StructuredLearningSectionStepId} stepDataJson={step.StepDataJson} mode={mode} onComplete={onComplete} showDeepDiveAgentChat={showDeepDiveAgentChat} enableDeepDiveAgentVoice={enableDeepDiveAgentVoice} />
                )
              )}
              {step.StepType === 'Recall' &&
                (isEditing ? (
                  <p className="mt-3 text-sm text-slate-500">{t('structuredLearningCourse.editModeGeneratedLive')}</p>
                ) : (
                  <RecallPractice sectionId={sectionId} stepId={step.StructuredLearningSectionStepId} onComplete={onComplete} isYoungLearner={isYoungLearner} />
                ))}
              {step.StepType === 'Production' && showWorkplaceApplicationStep && (
                <WorkplaceApplicationStep
                  key={sectionId}
                  sectionId={sectionId}
                  courseLanguage={courseLanguage}
                  onComplete={onComplete}
                />
              )}
              {step.StepType === 'Assessment' &&
                (isEditing ? (
                  <p className="mt-3 text-sm text-slate-500">{t('structuredLearningCourse.editModeGeneratedLive')}</p>
                ) : (
                  <AssessmentPractice sectionId={sectionId} questionType={questionType} onComplete={onComplete} />
                ))}
            </div>
          </div>
          </div>
          </div>
        </>
      )}

      <ConfirmDialog
        open={confirmDeleteFrameId !== null}
        title={t('structuredLearningCourse.sourceImagesDeleteTooltip')}
        message={t('structuredLearningCourse.sourceImagesDeleteConfirm')}
        confirmLabel={t('common.delete') || 'Delete'}
        cancelLabel={t('common.cancel') || 'Cancel'}
        onConfirm={() => {
          if (confirmDeleteFrameId) onDeleteSourceFrame?.(confirmDeleteFrameId);
          setConfirmDeleteFrameId(null);
        }}
        onCancel={() => setConfirmDeleteFrameId(null)}
      />
    </div>
  );
}

function formatMentorInline(text: string): ReactNode {
  const codeParts = text.split(/(`[^`]+`)/g);
  return codeParts.map((part, i) => {
    if (part.startsWith('`') && part.endsWith('`') && part.length >= 2) {
      return (
        <code
          key={i}
          className="rounded bg-teal-950/80 border border-teal-500/30 px-1.5 py-0.5 text-teal-200 font-mono text-[11px]"
        >
          {part.slice(1, -1)}
        </code>
      );
    }
    const boldParts = part.split(/(\*\*[^*]+\*\*)/g);
    return boldParts.map((bPart, j) => {
      if (bPart.startsWith('**') && bPart.endsWith('**') && bPart.length >= 4) {
        return (
          <strong key={`${i}-${j}`} className="font-semibold text-white">
            {bPart.slice(2, -2)}
          </strong>
        );
      }
      if (bPart.includes(' → ') || bPart.includes(' -> ')) {
        const arrowTokens = bPart.split(/\s*(?:→|->)\s*/);
        return arrowTokens.map((tok, k) => (
          <span key={`${i}-${j}-${k}`}>
            {tok}
            {k < arrowTokens.length - 1 && (
              <span className="inline-flex items-center justify-center mx-1.5 px-1.5 py-0.5 text-[10px] rounded-md bg-teal-500/20 text-teal-300 font-mono border border-teal-500/30 shadow-xs">
                →
              </span>
            )}
          </span>
        ));
      }
      return bPart;
    });
  });
}

function MentorMessageContent({
  text,
  onPromptClick,
}: {
  text: string;
  onPromptClick?: (prompt: string) => void;
}) {
  const { t } = useTranslation();
  const codeBlocks = text.split(/(```[\s\S]*?```)/g);

  return (
    <div className="space-y-3 text-xs text-slate-200 leading-relaxed">
      {codeBlocks.map((block, bIdx) => {
        if (block.startsWith('```') && block.endsWith('```')) {
          const lines = block.slice(3, -3).trim().split('\n');
          const firstLine = lines[0]?.trim();
          const isLangHeader = /^[a-z0-9_-]+$/i.test(firstLine);
          const codeLines = isLangHeader ? lines.slice(1) : lines;
          return (
            <pre
              key={bIdx}
              className="my-3 rounded-xl bg-slate-950 p-3.5 border border-teal-500/30 font-mono text-[11px] text-teal-200 overflow-x-auto shadow-inner"
            >
              <code>{codeLines.join('\n')}</code>
            </pre>
          );
        }

        const paragraphs = block.split(/\n\s*\n/).map((p) => p.trim()).filter(Boolean);

        return paragraphs.map((para, pIdx) => {
          const lines = para.split('\n').map((l) => l.trim()).filter(Boolean);
          const isListGroup = lines.length > 0 && lines.every((l) => /^[-*•]\s+|\d+[.)]\s+/.test(l));

          if (isListGroup) {
            return (
              <ul key={`${bIdx}-${pIdx}`} className="space-y-2.5 my-3">
                {lines.map((line, lIdx) => {
                  const cleaned = line.replace(/^[-*•]\s+|\d+[.)]\s+/, '');
                  const colonIndex = cleaned.indexOf(':');
                  const hasTitle = colonIndex > 0 && colonIndex < 40;
                  const title = hasTitle ? cleaned.slice(0, colonIndex + 1) : '';
                  const body = hasTitle ? cleaned.slice(colonIndex + 1) : cleaned;

                  return (
                    <li
                      key={lIdx}
                      className="flex items-start gap-2.5 rounded-xl border border-white/10 bg-white/[0.025] p-3 hover:bg-white/[0.05] transition-colors shadow-xs"
                    >
                      <span className="h-2 w-2 rounded-full bg-teal-400 mt-1.5 shrink-0 ring-4 ring-teal-400/20" />
                      <div className="flex-1 text-slate-300 leading-relaxed">
                        {hasTitle && (
                          <span className="font-semibold text-teal-200 block sm:inline sm:mr-1.5">
                            {formatMentorInline(title)}
                          </span>
                        )}
                        {formatMentorInline(body)}
                      </div>
                    </li>
                  );
                })}
              </ul>
            );
          }

          const isEndingQuestion =
            para.endsWith('?') ||
            /^(would you like|do you want|shall we|¿te gustaría|deseas|quieres)/i.test(para);

          if (isEndingQuestion) {
            return (
              <div
                key={`${bIdx}-${pIdx}`}
                className="mt-3.5 rounded-2xl border border-teal-500/30 bg-gradient-to-r from-teal-500/15 via-slate-950 to-emerald-500/15 p-3.5 shadow-md space-y-2"
              >
                <div className="flex items-center gap-1.5 text-[11px] font-semibold uppercase tracking-wider text-teal-300">
                  <Sparkles className="h-3.5 w-3.5 text-teal-400" />
                  <span>{t('structuredLearningCourse.workplaceAppChatNextStep')}</span>
                </div>
                <p className="text-teal-100 font-medium leading-relaxed">
                  {formatMentorInline(para)}
                </p>
                {onPromptClick && (
                  <button
                    type="button"
                    onClick={() => onPromptClick(para)}
                    className="inline-flex items-center gap-1.5 rounded-lg border border-teal-400/30 bg-teal-500/20 hover:bg-teal-500/30 px-2.5 py-1 text-[11px] font-semibold text-teal-200 hover:text-white transition-colors cursor-pointer"
                  >
                    <span>{t('structuredLearningCourse.workplaceAppChatSend')}</span>
                    <ArrowRight className="h-3 w-3" />
                  </button>
                )}
              </div>
            );
          }

          return (
            <p key={`${bIdx}-${pIdx}`} className="text-slate-200 leading-relaxed">
              {formatMentorInline(para)}
            </p>
          );
        });
      })}
    </div>
  );
}

function WorkplaceApplicationStep({
  sectionId,
  courseLanguage,
  onComplete,
}: {
  sectionId: string;
  courseLanguage?: 'es' | 'en';
  onComplete: () => void;
}) {
  const { t, i18n } = useTranslation();
  const { user } = useAuth();
  const [data, setData] = useState<WorkplaceApplicationDto | null>(null);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [hasLoaded, setHasLoaded] = useState(false);
  const [audioTimestamp, setAudioTimestamp] = useState<number>(Date.now());
  const [isChatOpen, setIsChatOpen] = useState(false);
  const [chatMessages, setChatMessages] = useState<Array<{ role: 'user' | 'assistant'; text: string }>>([]);
  const [chatInput, setChatInput] = useState('');
  const [chatLoading, setChatLoading] = useState(false);
  const [chatSessionId, setChatSessionId] = useState<string | null>(null);

  const activeLanguage = courseLanguage || (i18n.language?.startsWith('es') ? 'es' : 'en');

  const sendChatMessage = useCallback(async (textToSend?: string) => {
    const msg = (textToSend ?? chatInput).trim();
    if (!msg || chatLoading) return;

    setChatMessages((prev) => [...prev, { role: 'user', text: msg }]);
    if (!textToSend) setChatInput('');
    setChatLoading(true);

    try {
      const res = await postStructuredLearningWorkplaceChat(
        sectionId,
        msg,
        chatSessionId || undefined,
        user?.memberId || undefined,
        activeLanguage
      );
      if (res.SessionId) setChatSessionId(res.SessionId);
      setChatMessages((prev) => [...prev, { role: 'assistant', text: res.Reply }]);
    } catch (err) {
      setChatMessages((prev) => [
        ...prev,
        {
          role: 'assistant',
          text: err instanceof Error ? `Error: ${err.message}` : String(err),
        },
      ]);
    } finally {
      setChatLoading(false);
    }
  }, [chatInput, chatLoading, sectionId, chatSessionId, user?.memberId, activeLanguage]);

  const clearChat = useCallback(() => {
    setChatMessages([]);
    setChatInput('');
    setChatSessionId(null);
  }, []);

  const fetchApplication = useCallback(async (force = false) => {
    setLoading(true);
    setError(null);
    try {
      const res = await getStructuredLearningWorkplaceApplication(
        sectionId,
        user?.memberId || undefined,
        activeLanguage,
        force
      );
      setData(res);
      setAudioTimestamp(Date.now());
      setHasLoaded(true);
      onComplete();
    } catch (err) {
      setError(err instanceof Error ? err.message : String(err));
    } finally {
      setLoading(false);
    }
  }, [sectionId, user?.memberId, activeLanguage, onComplete]);

  return (
    <div className="space-y-6 animate-fade-in mt-4">
      {!hasLoaded && !loading && (
        <div className="rounded-3xl border border-teal-500/30 bg-gradient-to-br from-teal-500/10 via-slate-950/60 to-emerald-500/10 p-8 text-center shadow-xl">
          <div className="mx-auto flex h-14 w-14 items-center justify-center rounded-2xl bg-teal-500/20 text-teal-300 mb-4">
            <Sparkles className="h-7 w-7" />
          </div>
          <h3 className="text-xl font-bold text-white mb-2">
            {t('structuredLearningCourse.workplaceAppTitle')}
          </h3>
          <p className="max-w-xl mx-auto text-sm text-slate-300 leading-relaxed mb-6">
            {t('structuredLearningCourse.workplaceAppDescription')}
          </p>
          <button
            type="button"
            onClick={() => fetchApplication(false)}
            disabled={loading}
            className="inline-flex items-center gap-2.5 rounded-xl bg-gradient-to-r from-teal-500 to-emerald-500 px-6 py-3.5 text-sm font-semibold text-white shadow-lg shadow-teal-500/25 transition-all hover:scale-[1.02] active:scale-[0.98] cursor-pointer"
          >
            <Headphones className="h-4 w-4" />
            <span>{t('structuredLearningCourse.workplaceAppButton')}</span>
          </button>
        </div>
      )}

      {loading && (
        <div className="rounded-3xl border border-teal-500/20 bg-slate-950/60 p-8 text-center">
          <Loader2 className="mx-auto h-8 w-8 animate-spin text-teal-400 mb-3" />
          <p className="text-sm font-medium text-white">{t('structuredLearningCourse.workplaceAppLoadingTitle')}</p>
          <p className="text-xs text-slate-400 mt-1">{t('structuredLearningCourse.workplaceAppLoadingSubtitle')}</p>
        </div>
      )}

      {error && (
        <div className="rounded-2xl border border-red-500/30 bg-red-500/10 p-4 text-xs text-red-300 text-center">
          <p>{error}</p>
          <button
            type="button"
            onClick={() => fetchApplication(false)}
            className="mt-2 inline-flex items-center gap-1.5 rounded-lg bg-red-500/20 px-3 py-1 text-xs font-semibold text-red-200 hover:bg-red-500/30"
          >
            {t('structuredLearningCourse.workplaceAppRetry')}
          </button>
        </div>
      )}

      {data && (
        <div className="rounded-3xl border border-teal-500/30 bg-gradient-to-br from-teal-500/10 via-slate-950 to-emerald-500/10 p-6 sm:p-8 shadow-2xl space-y-6">
          <div className="flex flex-col sm:flex-row items-start sm:items-center justify-between gap-4 border-b border-white/10 pb-4">
            <div>
              <span className="inline-flex items-center gap-1 rounded-full border border-teal-400/40 bg-teal-500/15 px-3 py-1 text-[11px] font-semibold text-teal-200">
                <Sparkles className="h-3 w-3" /> {t('structuredLearningCourse.workplaceAppBadge')}
              </span>
              <h2 className="text-xl font-bold text-white mt-2">{data.ScenarioTitle}</h2>
              <p className="text-xs text-slate-300 mt-0.5">
                {t('structuredLearningCourse.workplaceAppPersonalizedFor', { name: data.StudentName, role: data.RoleTitle })}
              </p>
            </div>
            <div className="flex items-center gap-2">
              {data.Tools.length > 0 && (
                <div className="flex flex-wrap gap-1.5 max-w-sm">
                  {data.Tools.slice(0, 3).map((tool, i) => (
                    <span key={i} className="rounded-md border border-white/10 bg-white/[0.04] px-2 py-0.5 text-[10px] text-slate-300">
                      {tool}
                    </span>
                  ))}
                </div>
              )}
              <button
                type="button"
                onClick={() => fetchApplication(true)}
                disabled={loading}
                title={t('structuredLearningCourse.workplaceAppRegenerateButton')}
                className="inline-flex items-center gap-1 rounded-lg border border-white/15 bg-white/5 hover:bg-white/10 px-2.5 py-1.5 text-[11px] font-medium text-slate-200 transition-colors cursor-pointer"
              >
                <Sparkles className="h-3 w-3 text-teal-300" />
                <span>{t('structuredLearningCourse.workplaceAppRegenerateButton')}</span>
              </button>
            </div>
          </div>

          {/* Full-width Chat with Professor Button right above the Audio Player */}
          <button
            type="button"
            onClick={() => setIsChatOpen(true)}
            className="w-full inline-flex items-center justify-center gap-2 rounded-2xl border border-teal-500/40 bg-gradient-to-r from-teal-500/20 via-slate-900 to-emerald-500/20 hover:from-teal-500/30 hover:to-emerald-500/30 px-5 py-3 text-sm font-semibold text-teal-200 transition-all hover:scale-[1.01] active:scale-[0.99] cursor-pointer shadow-lg shadow-teal-500/10"
          >
            <MessageSquareText className="h-4 w-4 text-teal-300" />
            <span>{t('structuredLearningCourse.workplaceAppChatButton')}</span>
          </button>

          {/* Audio Player */}
          {data.AudioUrl && (
            <div className="rounded-2xl border border-teal-500/20 bg-slate-900/80 p-4">
              <div className="flex items-center gap-2 mb-2">
                <Headphones className="h-4 w-4 text-teal-400" />
                <span className="text-xs font-semibold text-teal-200">
                  {t('structuredLearningCourse.workplaceAppAudioHeader')}
                </span>
              </div>
              <audio
                key={audioTimestamp}
                controls
                src={`${data.AudioUrl}${data.AudioUrl.includes('?') ? '&' : '?'}t=${audioTimestamp}`}
                className="w-full"
                onEnded={onComplete}
              >
                {t('structuredLearningCourse.workplaceAppAudioUnsupported')}
              </audio>
            </div>
          )}

          {/* Text Scenario */}
          <div className="space-y-4 text-sm leading-relaxed text-slate-200 whitespace-pre-wrap">
            <h4 className="font-semibold text-white text-base">{t('structuredLearningCourse.workplaceAppScenarioHeader')}</h4>
            <p className="text-slate-300">{data.ScenarioText}</p>
          </div>

          {data.PracticalActions.length > 0 && (
            <div className="rounded-2xl border border-white/10 bg-white/[0.03] p-4 space-y-2">
              <h4 className="font-semibold text-xs uppercase tracking-wide text-teal-300">
                {t('structuredLearningCourse.workplaceAppActionsHeader')}
              </h4>
              <ul className="list-disc pl-5 space-y-1 text-xs text-slate-300">
                {data.PracticalActions.map((action, i) => (
                  <li key={i}>{action}</li>
                ))}
              </ul>
            </div>
          )}
        </div>
      )}

      {/* Slide-over Side Drawer for Q&A with Professor (gpt-5-mini) */}
      {isChatOpen && (
        <div className="fixed inset-0 z-50 overflow-hidden bg-slate-950/70 backdrop-blur-sm animate-fade-in flex justify-end">
          <div className="w-full max-w-xl sm:max-w-2xl bg-slate-900 border-l border-teal-500/30 shadow-2xl flex flex-col h-full transform transition-transform duration-300 ease-out">
            {/* Header */}
            <div className="p-4 border-b border-white/10 flex items-center justify-between bg-slate-950/50">
              <div className="flex items-center gap-2.5">
                <div className="flex h-9 w-9 items-center justify-center rounded-xl bg-teal-500/20 text-teal-300">
                  <Bot className="h-5 w-5" />
                </div>
                <div>
                  <h3 className="text-sm font-bold text-white leading-tight">
                    {t('structuredLearningCourse.workplaceAppChatDrawerTitle')}
                  </h3>
                  <p className="text-[11px] text-slate-400 leading-tight">
                    {data?.StudentName ? `Professor for ${data.StudentName}` : 'Personalized AI Professor'} · gpt-5-mini
                  </p>
                </div>
              </div>
              <div className="flex items-center gap-1.5">
                {chatMessages.length > 0 && (
                  <button
                    type="button"
                    onClick={clearChat}
                    title={t('structuredLearningCourse.workplaceAppChatClear')}
                    className="inline-flex items-center gap-1 rounded-lg border border-white/10 bg-white/5 hover:bg-red-500/15 hover:border-red-500/30 px-2.5 py-1 text-[11px] font-medium text-slate-300 hover:text-red-200 transition-colors cursor-pointer"
                  >
                    <Trash2 className="h-3 w-3" />
                    <span>{t('structuredLearningCourse.workplaceAppChatClear')}</span>
                  </button>
                )}
                <button
                  type="button"
                  onClick={() => setIsChatOpen(false)}
                  className="rounded-lg p-1.5 text-slate-400 hover:bg-white/10 hover:text-white transition-colors cursor-pointer"
                >
                  <X className="h-5 w-5" />
                </button>
              </div>
            </div>

            {/* Message Thread */}
            <div className="flex-1 overflow-y-auto p-4 sm:p-5 space-y-4">
              {chatMessages.length === 0 ? (
                <div className="space-y-4 my-auto pt-6 text-center">
                  <div className="mx-auto flex h-12 w-12 items-center justify-center rounded-2xl bg-teal-500/10 text-teal-400 border border-teal-500/20">
                    <MessageSquareText className="h-6 w-6" />
                  </div>
                  <p className="text-xs text-slate-300 max-w-sm mx-auto leading-relaxed">
                    {t('structuredLearningCourse.workplaceAppChatEmptyHint')}
                  </p>

                  <div className="pt-2 flex flex-col gap-2 text-left">
                    <button
                      type="button"
                      onClick={() => sendChatMessage(t('structuredLearningCourse.workplaceAppChatSuggested1'))}
                      className="text-left text-xs rounded-xl border border-white/10 bg-white/[0.03] hover:bg-white/[0.08] p-3 text-teal-200 transition-colors cursor-pointer"
                    >
                      💡 {t('structuredLearningCourse.workplaceAppChatSuggested1')}
                    </button>
                    <button
                      type="button"
                      onClick={() => sendChatMessage(t('structuredLearningCourse.workplaceAppChatSuggested2'))}
                      className="text-left text-xs rounded-xl border border-white/10 bg-white/[0.03] hover:bg-white/[0.08] p-3 text-teal-200 transition-colors cursor-pointer"
                    >
                      🛡️ {t('structuredLearningCourse.workplaceAppChatSuggested2')}
                    </button>
                    <button
                      type="button"
                      onClick={() => sendChatMessage(t('structuredLearningCourse.workplaceAppChatSuggested3'))}
                      className="text-left text-xs rounded-xl border border-white/10 bg-white/[0.03] hover:bg-white/[0.08] p-3 text-teal-200 transition-colors cursor-pointer"
                    >
                      📋 {t('structuredLearningCourse.workplaceAppChatSuggested3')}
                    </button>
                  </div>
                </div>
              ) : (
                chatMessages.map((m, idx) => (
                  <div
                    key={idx}
                    className={`flex flex-col ${m.role === 'user' ? 'items-end' : 'items-start'}`}
                  >
                    {m.role === 'user' ? (
                      <div className="max-w-[85%] rounded-2xl px-4 py-2.5 text-xs leading-relaxed bg-teal-500 text-white rounded-br-none shadow-md">
                        {m.text}
                      </div>
                    ) : (
                      <div className="w-full max-w-[96%] rounded-2xl p-4 text-xs leading-relaxed bg-white/[0.04] border border-white/10 text-slate-200 rounded-bl-none shadow-md">
                        <MentorMessageContent text={m.text} onPromptClick={(opt) => sendChatMessage(opt)} />
                      </div>
                    )}
                  </div>
                ))
              )}

              {chatLoading && (
                <div className="flex items-center gap-2 text-xs text-teal-300 py-2">
                  <Loader2 className="h-4 w-4 animate-spin text-teal-400" />
                  <span>Thinking...</span>
                </div>
              )}
            </div>

            {/* Input Bar */}
            <div className="p-3 border-t border-white/10 bg-slate-950/70">
              <form
                onSubmit={(e) => {
                  e.preventDefault();
                  sendChatMessage();
                }}
                className="flex items-center gap-2"
              >
                <input
                  type="text"
                  value={chatInput}
                  onChange={(e) => setChatInput(e.target.value)}
                  placeholder={t('structuredLearningCourse.workplaceAppChatPlaceholder')}
                  disabled={chatLoading}
                  className="flex-1 rounded-xl border border-white/10 bg-white/5 px-3.5 py-2.5 text-xs text-white placeholder-slate-400 focus:border-teal-400 focus:outline-none"
                />
                <button
                  type="submit"
                  disabled={chatLoading || !chatInput.trim()}
                  className="inline-flex items-center justify-center rounded-xl bg-teal-500 hover:bg-teal-600 disabled:opacity-40 p-2.5 text-white shadow-md transition-colors cursor-pointer"
                >
                  <Send className="h-4 w-4" />
                </button>
              </form>
            </div>
          </div>
        </div>
      )}
    </div>
  );
}

function RichStepContent({ content }: { content: string }) {
  const blocks = normalizeRichBlocks(content);

  return (
    <div className="mt-6 max-w-4xl space-y-6 text-[16px] leading-8 text-slate-200 sm:text-[17px]">
      {blocks.map((block, index) => {
        const lines = block.split('\n').map((line) => line.trim()).filter(Boolean);
        const isList = lines.length > 0 && lines.every((line) => /^([-*]|\d+[.)])\s+/.test(line));
        const heading = lines.length === 1 && (/^#{1,3}\s+/.test(lines[0]) || (lines[0].length < 90 && /:$/.test(lines[0])));

        if (heading) {
          const text = lines[0].replace(/^#{1,3}\s+/, '');
          return <h3 key={index} className="pt-1 text-base font-semibold leading-6 text-white">{text}</h3>;
        }

        if (isList) {
          const ordered = /^\d+[.)]/.test(lines[0]);
          const List = ordered ? 'ol' : 'ul';
          return (
            <List key={index} className={`space-y-2 pl-6 ${ordered ? 'list-decimal' : 'list-disc'}`}>
              {lines.map((line, lineIndex) => <li key={lineIndex} className="pl-1">{formatInlineText(line.replace(/^([-*]|\d+[.)])\s+/, ''))}</li>)}
            </List>
          );
        }

        return <p key={index}>{lines.map((line, lineIndex) => <span key={lineIndex}>{lineIndex > 0 && <br />}{formatInlineText(line)}</span>)}</p>;
      })}
    </div>
  );
}

function splitLongBlock(block: string): string[] {
  if (!block || block.length < 420) return [block];
  // Split (never match-and-discard) on whitespace that immediately follows a sentence-ending
  // punctuation mark. `.split` is lossless by construction — any period NOT followed by
  // whitespace (decimals like "$25,000.00", emails like "elena.martinez@example.com",
  // abbreviations, etc.) simply stays attached to its sentence instead of being treated as a
  // dead-end by a match-based regex. The previous `block.match(/[^.!?]+[.!?]+(?=\s|$)/g)`
  // approach silently DROPPED entire spans of text whenever it hit a mid-sentence period not
  // followed by whitespace, because the regex engine could never find a valid "sentence" start
  // at that position and had to skip ahead to the next period that *was* followed by whitespace.
  const sentences = block.split(/(?<=[.!?])\s+/).map((sentence) => sentence.trim()).filter(Boolean);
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
    return bold ? <strong key={index} className="font-semibold text-white">{part.slice(2, -2)}</strong> : <span key={index}>{part}</span>;
  });
}

/** "Edit with AI" box (2026-08-10) — Structured Learning's Edit mode,
 * mirrors PreviewNodeBlueprintView's per-step editor exactly: a free-text
 * instruction box that rewrites this ONE step's Content via
 * StructuredLearningStepEditorAgent. Only rendered for Hypothesis/Teaching/
 * Production — DeepDive is edited card-by-card (DeepDiveCardsEditor);
 * Recall/Assessment have no static Content (generated live). */
/** Blocking modal (2026-09-26) shown while a Teaching step edit is being
 * applied — a single backend call already does text update + audio
 * resynthesis + full Knowledge Graph (entities/connections) + Knowledge
 * Facts regeneration synchronously, but that can take a while, so this
 * keeps the reviewer from navigating away mid-flight and explains each
 * stage happening server-side via a simulated step timer (no true
 * incremental backend progress exists for one HTTP call, same rationale
 * as AddStructuredLearningSectionModal's own ProgressView). */
const TEACHING_REGEN_STEP_DURATION_MS = 3000;

function TeachingRegenerationModal() {
  const { t } = useTranslation();
  const [stepIndex, setStepIndex] = useState(0);
  const steps = [
    t('structuredLearningCourse.teachingRegenStepText'),
    t('structuredLearningCourse.teachingRegenStepAudio'),
    t('structuredLearningCourse.teachingRegenStepGraph'),
    t('structuredLearningCourse.teachingRegenStepFacts'),
    t('structuredLearningCourse.teachingRegenStepAcademic'),
  ];

  useEffect(() => {
    const interval = setInterval(() => {
      setStepIndex((i) => Math.min(i + 1, steps.length - 1));
    }, TEACHING_REGEN_STEP_DURATION_MS);
    return () => clearInterval(interval);
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);

  return (
    <div className="fixed inset-0 z-[100] flex items-center justify-center bg-slate-950/85 p-4 backdrop-blur-sm">
      <div className="w-full max-w-md rounded-2xl border border-white/10 bg-slate-900 p-6 shadow-2xl">
        <p className="mb-1 flex items-center gap-2 text-sm font-semibold text-white">
          <Loader2 className="h-4 w-4 flex-none animate-spin text-sky-400" /> {t('structuredLearningCourse.teachingRegenTitle')}
        </p>
        <p className="mb-4 text-xs text-slate-400">{t('structuredLearningCourse.teachingRegenHint')}</p>
        <div className="space-y-3">
          {steps.map((label, i) => {
            const isDone = i < stepIndex;
            const isCurrent = i === stepIndex;
            return (
              <div key={label} className="flex items-center gap-3">
                {isDone ? (
                  <CheckCircle2 className="h-5 w-5 flex-none text-emerald-400" />
                ) : isCurrent ? (
                  <Loader2 className="h-5 w-5 flex-none animate-spin text-sky-400" />
                ) : (
                  <span className="h-5 w-5 flex-none rounded-full border border-slate-700" />
                )}
                <span className={`text-sm ${isDone ? 'text-slate-400 line-through' : isCurrent ? 'text-white' : 'text-slate-600'}`}>{label}</span>
              </div>
            );
          })}
        </div>
        <div className="mt-4 h-1.5 w-full overflow-hidden rounded-full bg-slate-800">
          <div
            className="h-full bg-gradient-to-r from-sky-500 to-violet-500 transition-all"
            style={{ width: `${((stepIndex + 1) / steps.length) * 100}%` }}
          />
        </div>
      </div>
    </div>
  );
}

/** Professional per-engram cost breakdown (2026-09-26) — shown at the top
 * of the section edit page, scoped to just this sectionId (unlike
 * StructuredLearningCostSection's whole-document breakdown). One row per
 * AI model actually used (its own input/output/cached rate per million
 * tokens and resulting cost), plus images and per-video-model rows, ending
 * in a grand total — the real all-in cost of this one engram. */
function EngramCostBadge({ documentId, sectionId }: { documentId: string; sectionId: string }) {
  const { t } = useTranslation();
  const [cost, setCost] = useState<StructuredLearningEngramCost | null>(null);
  const [expanded, setExpanded] = useState(false);

  useEffect(() => {
    let cancelled = false;
    getStructuredLearningCostPerEngram(documentId, sectionId)
      .then((rows) => { if (!cancelled) setCost(rows[0] ?? null); })
      .catch(() => { if (!cancelled) setCost(null); });
    return () => { cancelled = true; };
  }, [documentId, sectionId]);

  if (!cost) return null;

  const fmtUsd = (n: number) => `$${n.toFixed(4)}`;
  const fmtRate = (n: number) => `$${n.toFixed(2)}/M`;

  return (
    <div className="mx-auto mt-3 max-w-md rounded-xl border border-amber-400/20 bg-amber-500/[0.04] p-3 text-left">
      <button
        type="button"
        onClick={() => setExpanded((v) => !v)}
        className="flex w-full items-center justify-between text-xs font-semibold text-amber-300"
      >
        <span>{t('structuredLearningRunProgress.costPerEngramToggle')}</span>
        <span>{fmtUsd(cost.TotalCostUsd)}</span>
      </button>

      {expanded && (
        <table className="mt-2 w-full text-left text-[11px]">
          <thead>
            <tr className="text-[9px] uppercase tracking-wide text-slate-500">
              <th className="pb-1 pr-2 font-medium">{t('structuredLearningRunProgress.costColumnModel')}</th>
              <th className="pb-1 pr-2 font-medium text-right">{t('structuredLearningRunProgress.costColumnIn')}</th>
              <th className="pb-1 pr-2 font-medium text-right">{t('structuredLearningRunProgress.costColumnOut')}</th>
              <th className="pb-1 font-medium text-right">{t('structuredLearningRunProgress.costColumnCost')}</th>
            </tr>
          </thead>
          <tbody className="divide-y divide-white/5 text-slate-300">
            {cost.ModelBreakdown.map((m) => (
              <tr key={m.ModelName}>
                <td className="py-1 pr-2">
                  <p>{m.ModelName}</p>
                  <p className="text-[9px] text-slate-500">{fmtRate(m.InputRatePerMillionTokens)} in · {fmtRate(m.OutputRatePerMillionTokens)} out</p>
                </td>
                <td className="py-1 pr-2 text-right tabular-nums">{m.InputTokens.toLocaleString()}</td>
                <td className="py-1 pr-2 text-right tabular-nums">{m.OutputTokens.toLocaleString()}</td>
                <td className="py-1 text-right tabular-nums">{fmtUsd(m.TotalCostUsd)}</td>
              </tr>
            ))}
            {cost.ImagesGeneratedCount > 0 && (
              <tr>
                <td className="py-1 pr-2">
                  <p>{t('structuredLearningRunProgress.costColumnImages')} ({cost.ImagesGeneratedCount})</p>
                  <p className="text-[9px] text-slate-500">${cost.ImageRatePerImageUsd.toFixed(2)}/image</p>
                </td>
                <td className="py-1 pr-2 text-right tabular-nums">—</td>
                <td className="py-1 pr-2 text-right tabular-nums">—</td>
                <td className="py-1 text-right tabular-nums">{fmtUsd(cost.ImageCostUsd)}</td>
              </tr>
            )}
            {cost.VideoModelBreakdown.map((v) => (
              <tr key={v.ModelName}>
                <td className="py-1 pr-2">
                  <p>{v.ModelName} ({v.VideoCount})</p>
                  <p className="text-[9px] text-slate-500">${v.RatePerVideoUsd.toFixed(2)}/video</p>
                </td>
                <td className="py-1 pr-2 text-right tabular-nums">—</td>
                <td className="py-1 pr-2 text-right tabular-nums">—</td>
                <td className="py-1 text-right tabular-nums">{fmtUsd(v.TotalCostUsd)}</td>
              </tr>
            ))}
            <tr className="font-semibold text-amber-300">
              <td className="pt-1.5 pr-2">{t('structuredLearningRunProgress.costColumnCost')}</td>
              <td className="pt-1.5 pr-2 text-right tabular-nums">{cost.InputTokens.toLocaleString()}</td>
              <td className="pt-1.5 pr-2 text-right tabular-nums">{cost.OutputTokens.toLocaleString()}</td>
              <td className="pt-1.5 text-right tabular-nums">{fmtUsd(cost.TotalCostUsd)}</td>
            </tr>
          </tbody>
        </table>
      )}
    </div>
  );
}

/** "Edit with AI" box for the Engram's own canonical SOURCE text
 * (2026-11-11) — the only AI-edit entry point for a step's content (the
 * former per-step StepEditBox/ManualEditBox were removed since editing a
 * single already-styled step in isolation no longer applies: any change
 * must flow through the full regeneration pipeline below). Three
 * independent fields drive it: (1) the
 * new/edited text itself (prefilled with the current source text — the
 * reviewer edits it directly), (2) general AI instructions for this
 * specific Engram, and (3) instructions for the Teaching/"Learn" image.
 * Applying runs the FULL original generation pipeline again for this one
 * Engram (Hypothesis/Teaching/DeepDive/Recall/Production/Assessment,
 * illustrations, audio, Knowledge Graph/Facts) as if it were newly
 * created, grounded in the new text and guided by the instructions. The
 * source text itself is versioned (original preserved forever as V0, each
 * edit becomes V1, V2, ...) — only the latest AI-derived content/image/
 * audio are kept, not versioned. */
/** Shows a before/after text comparison for process-sourced Engrams whenever the underlying
 * business process was updated and this section's text was regenerated. Per product decision,
 * only the LAST TWO versions are EVER kept (never a growing history) — PreviousText/
 * PreviousProcessVersionApplied are captured directly on the Engram record itself, straight from
 * the real update pipeline (RegenerateStaleSectionsAsync/ApplyFase1SectionUpdatesAsync) the
 * moment it actually overwrites the text — never reconstructed/guessed after the fact, since
 * that would show fabricated data instead of what the business process really changed
 * (2026-11-18). */
function ProcessTextVersionDiff({
  previousText,
  previousVersionLabel,
  currentText,
  currentVersionLabel,
}: {
  previousText: string;
  previousVersionLabel: string | null | undefined;
  currentText: string;
  currentVersionLabel: string;
}) {
  const { i18n } = useTranslation();
  const isEs = i18n.language?.startsWith('es');
  const previousLabel = previousVersionLabel ? `v${previousVersionLabel}` : (isEs ? 'anterior' : 'previous');
  const newestLabel = `v${currentVersionLabel}`;

  return (
    <div className="border-t border-white/10 px-4 py-3">
      <p className="mb-2 flex items-center gap-1.5 text-xs font-semibold text-amber-200">
        <GitBranch className="h-3.5 w-3.5" />
        {isEs ? `Qué cambió: ${previousLabel} → ${newestLabel}` : `What changed: ${previousLabel} → ${newestLabel}`}
      </p>
      <div className="grid grid-cols-1 gap-3 md:grid-cols-2">
        <div className="rounded-lg border border-white/10 bg-slate-950/40 p-2.5">
          <p className="mb-1 text-[11px] font-semibold uppercase tracking-wide text-slate-400">
            {isEs ? `Versión anterior (${previousLabel})` : `Previous version (${previousLabel})`}
          </p>
          <p className="max-h-56 overflow-y-auto whitespace-pre-wrap text-xs leading-relaxed text-slate-400">{previousText}</p>
        </div>
        <div className="rounded-lg border border-amber-400/30 bg-amber-500/[0.06] p-2.5">
          <p className="mb-1 text-[11px] font-semibold uppercase tracking-wide text-amber-300">
            {isEs ? `Nueva versión (${newestLabel})` : `New version (${newestLabel})`}
          </p>
          <p className="max-h-56 overflow-y-auto whitespace-pre-wrap text-xs leading-relaxed text-slate-200">{currentText}</p>
        </div>
      </div>
    </div>
  );
}

function SourceTextEditBox({
  sectionId,
  currentText,
  onApplied,
}: {
  sectionId: string;
  currentText: string;
  onApplied: (result: StructuredLearningSourceTextEditResult) => void;
}) {
  const { t } = useTranslation();
  const [newText, setNewText] = useState(currentText);
  const [instruction, setInstruction] = useState('');
  const [imageInstruction, setImageInstruction] = useState('');
  const [usePerplexity, setUsePerplexity] = useState(false);
  const [submitting, setSubmitting] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [success, setSuccess] = useState(false);
  const [showVersions, setShowVersions] = useState(false);
  const [versions, setVersions] = useState<StructuredLearningSourceTextVersion[] | null>(null);
  const [versionsLoading, setVersionsLoading] = useState(false);
  // Reviewer must explicitly approve the pending edit before it is saved
  // and the Engram is regenerated — nothing is persisted just from typing
  // into the 3 fields above; "Apply" only opens this confirmation gate.
  const [showConfirm, setShowConfirm] = useState(false);

  const trimmedNewText = newText.trim();
  const trimmedInstruction = instruction.trim();
  const trimmedImageInstruction = imageInstruction.trim();
  const textChanged = trimmedNewText !== currentText.trim();
  const canApply = textChanged || trimmedInstruction.length > 0 || trimmedImageInstruction.length > 0;

  async function handleConfirmedApply() {
    setShowConfirm(false);
    if (!canApply) return;
    setSubmitting(true);
    setError(null);
    setSuccess(false);
    try {
      const result = await editStructuredLearningSourceText(
        sectionId,
        textChanged ? trimmedNewText : null,
        trimmedInstruction || null,
        trimmedImageInstruction || null,
        usePerplexity
      );
      onApplied(result);
      setNewText(result.Text);
      setInstruction('');
      setImageInstruction('');
      setSuccess(true);
      setVersions(null);
    } catch (err) {
      setError(err instanceof Error ? err.message : String(err));
    } finally {
      setSubmitting(false);
    }
  }

  async function toggleVersions() {
    const next = !showVersions;
    setShowVersions(next);
    if (next && versions === null) {
      setVersionsLoading(true);
      try {
        setVersions(await getStructuredLearningSourceTextVersions(sectionId));
      } catch (err) {
        setError(err instanceof Error ? err.message : String(err));
      } finally {
        setVersionsLoading(false);
      }
    }
  }

  return (
    <div className="rounded-xl border border-sky-400/20 bg-sky-500/[0.04] p-3">
      <div className="mb-2 flex items-center justify-between">
        <p className="flex items-center gap-1.5 text-xs font-semibold text-sky-300">
          <Sparkles className="h-3.5 w-3.5" /> {t('structuredLearningCourse.editSourceTextWithAiLabel')}
        </p>
        <label className="flex cursor-pointer items-center gap-1.5 rounded-lg border border-indigo-400/30 bg-indigo-500/10 px-2.5 py-1 text-xs font-medium text-indigo-300 transition-colors hover:border-indigo-400/50 hover:bg-indigo-500/20">
          <input
            type="checkbox"
            checked={usePerplexity}
            onChange={(e) => setUsePerplexity(e.target.checked)}
            className="h-3.5 w-3.5 rounded border-indigo-400/40 bg-slate-900 text-indigo-500 focus:ring-0 focus:ring-offset-0"
          />
          <Globe className="h-3.5 w-3.5 text-indigo-300" />
          <span>{t('structuredLearningCourse.webSearchLiveOption')}</span>
        </label>
      </div>

      <p className="mb-1 text-xs font-semibold text-slate-300">1) {t('structuredLearningCourse.editSourceTextNewTextLabel')}</p>
      <textarea
        value={newText}
        onChange={(e) => setNewText(e.target.value)}
        rows={6}
        className="input w-full font-mono text-xs"
      />

      <p className="mb-1 mt-3 text-xs font-semibold text-slate-300">2) {t('structuredLearningCourse.editSourceTextInstructionLabel')}</p>
      <textarea
        value={instruction}
        onChange={(e) => setInstruction(e.target.value)}
        rows={2}
        placeholder={t('structuredLearningCourse.editSourceTextPlaceholder')}
        className="input w-full"
      />

      <p className="mb-1 mt-3 text-xs font-semibold text-slate-300">3) {t('structuredLearningCourse.editSourceTextImageInstructionLabel')}</p>
      <textarea
        value={imageInstruction}
        onChange={(e) => setImageInstruction(e.target.value)}
        rows={2}
        placeholder={t('structuredLearningCourse.editSourceTextImageInstructionPlaceholder')}
        className="input w-full"
      />

      {error && <p className="mt-1.5 text-xs text-red-300">{error}</p>}
      {success && (
        <p className="mt-2 flex items-center gap-1 text-xs text-emerald-300">
          <Check className="h-3 w-3" /> {t('structuredLearningCourse.editApplied')}
        </p>
      )}
      <div className="mt-2 flex items-center gap-2">
        <button
          type="button"
          onClick={() => setShowConfirm(true)}
          disabled={submitting || !canApply}
          className="inline-flex items-center gap-1.5 rounded-lg bg-sky-500 px-3 py-1.5 text-xs font-semibold text-white disabled:opacity-50 hover:bg-sky-400"
        >
          {submitting ? <Loader2 className="h-3.5 w-3.5 animate-spin" /> : <Sparkles className="h-3.5 w-3.5" />}
          {t('structuredLearningCourse.editApply')}
        </button>
        <button
          type="button"
          onClick={toggleVersions}
          className="inline-flex items-center gap-1.5 rounded-lg border border-white/10 px-3 py-1.5 text-xs font-medium text-slate-300 hover:bg-white/5"
        >
          {t('structuredLearningCourse.viewSourceTextVersions')}
        </button>
      </div>
      {showConfirm && (
        <div className="fixed inset-0 z-[100] flex items-center justify-center bg-slate-950/85 p-4 backdrop-blur-sm">
          <div className="w-full max-w-md rounded-2xl border border-amber-400/30 bg-slate-900 p-6 shadow-2xl">
            <p className="mb-2 text-sm font-semibold text-white">{t('structuredLearningCourse.editSourceTextConfirmTitle')}</p>
            <p className="mb-3 text-xs text-slate-400">{t('structuredLearningCourse.editSourceTextConfirmHint')}</p>
            <ul className="mb-4 list-disc space-y-1 pl-4 text-xs text-slate-300">
              <li>{t('structuredLearningCourse.teachingRegenStepText')}</li>
              <li>{t('structuredLearningCourse.teachingRegenStepAudio')}</li>
              <li>{t('structuredLearningCourse.teachingRegenStepGraph')}</li>
              <li>{t('structuredLearningCourse.teachingRegenStepFacts')}</li>
              <li>{t('structuredLearningCourse.teachingRegenStepAcademic')}</li>
            </ul>
            <div className="flex items-center justify-end gap-2">
              <button
                type="button"
                onClick={() => setShowConfirm(false)}
                className="rounded-lg border border-white/10 px-3 py-1.5 text-xs font-medium text-slate-300 hover:bg-white/5"
              >
                {t('structuredLearningCourse.editSourceTextConfirmCancel')}
              </button>
              <button
                type="button"
                onClick={handleConfirmedApply}
                className="rounded-lg bg-amber-500 px-3 py-1.5 text-xs font-semibold text-white hover:bg-amber-400"
              >
                {t('structuredLearningCourse.editSourceTextConfirmButton')}
              </button>
            </div>
          </div>
        </div>
      )}
      {submitting && <TeachingRegenerationModal />}
      {showVersions && (
        <div className="mt-3 max-h-64 overflow-y-auto rounded-lg border border-white/10 bg-slate-950/40 p-2">
          {versionsLoading && <p className="text-xs text-slate-400">{t('structuredLearningCourse.loading')}</p>}
          {!versionsLoading && versions && versions.length === 0 && (
            <p className="text-xs text-slate-400">{t('structuredLearningCourse.noSourceTextVersionsYet')}</p>
          )}
          {!versionsLoading &&
            versions?.map((v) => (
              <details key={v.VersionNumber} className="mb-1.5 rounded-lg border border-white/10 bg-white/[0.02] p-2">
                <summary className="cursor-pointer text-xs font-semibold text-slate-200">
                  {v.VersionNumber === 0 ? t('structuredLearningCourse.sourceTextOriginalVersion') : t('structuredLearningCourse.sourceTextVersionLabel', { version: v.VersionNumber })}
                  <span className="ml-2 font-normal text-slate-500">{new Date(v.CreatedDate).toLocaleString()}</span>
                </summary>
                {v.Instruction && <p className="mt-1.5 text-xs italic text-sky-300">“{v.Instruction}”</p>}
                <p className="mt-1.5 whitespace-pre-wrap text-xs text-slate-300">{v.Text}</p>
              </details>
            ))}
        </div>
      )}
    </div>
  );
}

/** Visual frame-by-frame video trimmer (2026-08-22) — extracts a filmstrip
 * of thumbnail frames client-side (via a hidden &lt;video&gt; + &lt;canvas&gt;,
 * seeking through the clip) and overlays two draggable range handles for
 * start/end, instead of making the reviewer type raw seconds. Calls the
 * same trim endpoint on Apply. */
function VideoFrameTrimModal({
  illustrationId,
  src,
  onClose,
  onApplied,
}: {
  illustrationId: string;
  src: string;
  onClose: () => void;
  onApplied: () => void;
}) {
  const { t } = useTranslation();
  const hiddenVideoRef = useRef<HTMLVideoElement | null>(null);
  const previewVideoRef = useRef<HTMLVideoElement | null>(null);
  const [duration, setDuration] = useState(0);
  const [frames, setFrames] = useState<string[]>([]);
  const [extracting, setExtracting] = useState(true);
  const [scrubTime, setScrubTime] = useState(0);
  const [applying, setApplying] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [deletedFrames, setDeletedFrames] = useState<Set<number>>(new Set());
  const [frameCount, setFrameCount] = useState(2);
  const FRAME_STEP_SECONDS = 0.5;

  useEffect(() => {
    const video = hiddenVideoRef.current;
    if (!video) return;
    let cancelled = false;

    function waitForSeek(targetTime: number): Promise<void> {
      return new Promise<void>((resolve) => {
        let done = false;
        const finish = () => {
          if (done) return;
          done = true;
          video!.removeEventListener('seeked', onSeeked);
          clearTimeout(timeoutId);
          resolve();
        };
        const onSeeked = () => finish();
        // Some browsers/servers can stall a seek indefinitely (e.g. a
        // Range request that never resolves) — never let one bad frame
        // hang the whole extraction, just move on after 4s.
        const timeoutId = setTimeout(finish, 4000);
        video!.addEventListener('seeked', onSeeked);
        video!.currentTime = targetTime;
      });
    }

    async function extractFrames() {
      try {
        await new Promise<void>((resolve) => {
          if (video!.readyState >= 1 && !Number.isNaN(video!.duration)) resolve();
          else {
            video!.addEventListener('loadedmetadata', () => resolve(), { once: true });
            video!.addEventListener('error', () => resolve(), { once: true });
          }
        });
        if (cancelled) return;
        const dur = video!.duration;
        if (!dur || Number.isNaN(dur) || !Number.isFinite(dur)) {
          setExtracting(false);
          setError('Could not read video duration for frame preview.');
          return;
        }
        setDuration(dur);

        // One thumbnail every ~0.5s (capped so a long merged video doesn't
        // try to extract hundreds of frames) so the reviewer can pick out
        // and delete an exact bad moment, not just a coarse 1/14th slice.
        const count = Math.min(Math.max(Math.round(dur / FRAME_STEP_SECONDS) + 1, 2), 120);
        setFrameCount(count);

        const canvas = document.createElement('canvas');
        canvas.width = 96;
        canvas.height = 54;
        const ctx = canvas.getContext('2d');
        const captured: string[] = [];

        for (let i = 0; i < count; i += 1) {
          if (cancelled) return;
          const time = (i / (count - 1)) * Math.max(dur - 0.05, 0);
          await waitForSeek(time);
          if (cancelled) return;
          try {
            if (ctx) {
              ctx.drawImage(video!, 0, 0, canvas.width, canvas.height);
              captured.push(canvas.toDataURL('image/jpeg', 0.6));
            }
          } catch { /* skip an unreadable frame, keep going */ }
        }
        if (!cancelled) {
          setFrames(captured);
          setExtracting(false);
        }
      } catch (err) {
        if (!cancelled) {
          setExtracting(false);
          setError(err instanceof Error ? err.message : String(err));
        }
      }
    }

    extractFrames();
    return () => { cancelled = true; };
  }, []);

  function seekPreview(time: number) {
    if (previewVideoRef.current) previewVideoRef.current.currentTime = time;
  }

  function toggleFrameDeleted(index: number) {
    setDeletedFrames((prev) => {
      const next = new Set(prev);
      if (next.has(index)) next.delete(index); else next.add(index);
      return next;
    });
  }

  async function handleApply() {
    setApplying(true);
    setError(null);
    try {
      const step = duration / (frameCount - 1);
      // Only individually marked frames are cut — the scrub position
      // is just for navigation/preview, it does not delete anything.
      const cutIntervals: [number, number][] = [];
      for (const i of deletedFrames) {
        const center = i * step;
        cutIntervals.push([Math.max(center - step / 2, 0), Math.min(center + step / 2, duration)]);
      }

      if (cutIntervals.length === 0) {
        setError('Mark at least one frame for deletion first.');
        return;
      }

      cutIntervals.sort((a, b) => a[0] - b[0]);
      const mergedCuts: [number, number][] = [];
      for (const [s, e] of cutIntervals) {
        const last = mergedCuts[mergedCuts.length - 1];
        if (last && s <= last[1] + 0.01) last[1] = Math.max(last[1], e);
        else mergedCuts.push([s, e]);
      }
      const keepRanges: { start: number; end: number }[] = [];
      let cursor = 0;
      for (const [s, e] of mergedCuts) {
        if (s - cursor > 0.05) keepRanges.push({ start: cursor, end: s });
        cursor = Math.max(cursor, e);
      }
      if (duration - cursor > 0.05) keepRanges.push({ start: cursor, end: duration });

      if (keepRanges.length === 0) {
        setError('Cannot delete the entire video.');
        return;
      }

      await cutStructuredLearningVideoSegments(illustrationId, keepRanges);
      onApplied();
    } catch (err) {
      setError(err instanceof Error ? err.message : String(err));
    } finally {
      setApplying(false);
    }
  }

  return (
    <div className="fixed inset-0 z-50 flex items-center justify-center bg-black/70 p-4" onClick={onClose}>
      <div className="w-full max-w-xl rounded-2xl border border-white/10 bg-slate-900 p-4 shadow-2xl" onClick={(e) => e.stopPropagation()}>
        <div className="mb-3 flex items-center justify-between">
          <p className="text-sm font-semibold text-white">{t('structuredLearningCourse.videoTrimStart')}</p>
          <button type="button" onClick={onClose} className="rounded p-1 text-slate-400 hover:text-white" aria-label="Close">
            <X className="h-4 w-4" />
          </button>
        </div>

        <video ref={hiddenVideoRef} src={src} className="hidden" muted preload="auto" crossOrigin="anonymous" />
        <video ref={previewVideoRef} src={src} controls className="mb-3 h-40 w-full rounded-lg bg-black" crossOrigin="anonymous" />

        {extracting ? (
          <div className="flex h-16 items-center justify-center gap-2 text-xs text-slate-400">
            <Loader2 className="h-4 w-4 animate-spin" /> Extracting frames...
          </div>
        ) : (
          <div className="relative mb-3 select-none">
            <div className="flex overflow-x-auto rounded-lg border border-white/10">
              {frames.map((f, i) => {
                const frameTime = frameCount > 1 ? (i / (frameCount - 1)) * duration : 0;
                const isScrubFrame = Math.abs(frameTime - scrubTime) < (duration / (frameCount - 1)) / 2;
                return (
                  <button
                    key={i}
                    type="button"
                    onClick={() => toggleFrameDeleted(i)}
                    className="relative flex w-10 shrink-0 flex-col"
                    aria-label="Toggle delete frame"
                  >
                    <span className={`relative h-14 w-10 ${isScrubFrame ? 'ring-2 ring-inset ring-violet-400' : ''}`}>
                      <img
                        src={f}
                        alt=""
                        className={`h-14 w-10 object-cover ${deletedFrames.has(i) ? 'opacity-30' : ''}`}
                      />
                      {deletedFrames.has(i) && (
                        <span className="absolute inset-0 flex items-center justify-center bg-red-600/40">
                          <X className="h-3 w-3 text-white" />
                        </span>
                      )}
                    </span>
                    <span className="border-t border-white/10 bg-slate-950 py-0.5 text-center text-[8px] leading-none text-slate-400">
                      {frameTime.toFixed(1)}s
                    </span>
                  </button>
                );
              })}
            </div>
          </div>
        )}

        <div className="mb-3 space-y-2">
          <div className="flex items-center gap-2 text-xs text-slate-300">
            <span className="w-14 shrink-0">{t('structuredLearningCourse.videoScrubLabel')}</span>
            <input
              type="range"
              min={0}
              max={duration}
              step={0.05}
              value={scrubTime}
              onChange={(e) => { const v = parseFloat(e.target.value); setScrubTime(v); seekPreview(v); }}
              className="flex-1 accent-violet-500"
            />
            <span className="w-12 shrink-0 text-right tabular-nums">{scrubTime.toFixed(1)}s</span>
          </div>
        </div>

        {error && <p className="mb-2 text-xs text-red-300">{error}</p>}

        <div className="flex justify-end gap-2">
          <button type="button" onClick={onClose} className="rounded-lg border border-white/10 px-3 py-1.5 text-xs text-slate-300 hover:bg-white/5">
            {t('structuredLearningCourse.videoMergeCancel')}
          </button>
          <button
            type="button"
            onClick={handleApply}
            disabled={applying || extracting}
            className="inline-flex items-center gap-1.5 rounded-lg bg-violet-500 px-3 py-1.5 text-xs font-semibold text-white disabled:opacity-50"
          >
            {applying ? <Loader2 className="h-3.5 w-3.5 animate-spin" /> : null}
            {t('structuredLearningCourse.videoTrimApply')}
          </button>
        </div>
      </div>
    </div>
  );
}

type TeachingTimelineItem =
  | { Type: 'Text' }
  | { Type: 'Video'; IllustrationId: string };

function parseTeachingTimeline(timelineJson: string | null | undefined): TeachingTimelineItem[] | null {
  if (!timelineJson) return null;
  try {
    const parsed = JSON.parse(timelineJson) as unknown;
    if (!Array.isArray(parsed)) return null;
    return parsed.filter(
      (item): item is TeachingTimelineItem =>
        !!item && typeof item === 'object' && ((item as { Type?: string }).Type === 'Text' || (item as { Type?: string }).Type === 'Video')
    );
  } catch {
    return null;
  }
}

/** Author-facing order editor for the Teaching step's "wizard" (2026-08-22)
 * — lets the reviewer arrange the step's narration paragraphs (auto-split
 * from Content, same split RichStepContent uses) and its generated videos
 * into ONE numbered sequence (1) Video, 2) Text, 3) Video, ...), saved as
 * step.TimelineJson. In real/demo mode, TeachingTimelineWizard below then
 * plays this exact sequence one item at a time instead of showing
 * everything at once. */
function TeachingTimelineEditor({
  sectionId,
  step,
  onUpdated,
  refreshKey,
}: {
  sectionId: string;
  step: StructuredLearningStepDetail;
  onUpdated: (updated: StructuredLearningStepDetail) => void;
  refreshKey: number;
}) {
  const { t } = useTranslation();
  const [videos, setVideos] = useState<StructuredLearningSectionVideo[]>([]);
  const [loadingVideos, setLoadingVideos] = useState(true);
  const [order, setOrder] = useState<TeachingTimelineItem[]>([]);
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [success, setSuccess] = useState(false);

  useEffect(() => {
    let cancelled = false;
    setLoadingVideos(true);
    listStructuredLearningSectionVideos(sectionId)
      .then((list) => { if (!cancelled) setVideos(list); })
      .catch(() => { if (!cancelled) setVideos([]); })
      .finally(() => { if (!cancelled) setLoadingVideos(false); });
    return () => { cancelled = true; };
  }, [sectionId, refreshKey]);

  useEffect(() => {
    if (loadingVideos) return;
    const saved = parseTeachingTimeline(step.TimelineJson);
    // Only 3 kinds of item ever exist: the ONE whole Text block (Learn —
    // full lesson text with Talk to tutor + image, always present, default
    // first) and up to 4 individual Videos.
    const allItems: TeachingTimelineItem[] = [
      { Type: 'Text' },
      ...videos.map((v): TeachingTimelineItem => ({ Type: 'Video', IllustrationId: v.IllustrationId })),
    ];
    if (saved && saved.length > 0) {
      const validSaved = saved.filter((item) => item.Type === 'Text' || videos.some((v) => v.IllustrationId === item.IllustrationId));
      const missing = allItems.filter(
        (item) =>
          !validSaved.some((s) =>
            item.Type === 'Text' ? s.Type === 'Text' : s.Type === 'Video' && s.IllustrationId === item.IllustrationId
          )
      );
      setOrder([...validSaved, ...missing]);
    } else {
      setOrder(allItems);
    }
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [loadingVideos, step.StructuredLearningSectionStepId, videos.length]);

  function itemLabel(item: TeachingTimelineItem): string {
    if (item.Type === 'Text') return t('structuredLearningCourse.timelineTextItemLabel');
    // Purpose is always "Teaching" for every video in this step — not a
    // real per-video name — so label by creation order instead, otherwise
    // every video in this list looks like the same duplicated item.
    const videoIndex = videos.findIndex((v) => v.IllustrationId === item.IllustrationId);
    return `🎬 ${t('structuredLearningCourse.timelineVideoItemLabel', { number: videoIndex + 1 })}`;
  }

  function move(index: number, delta: 1 | -1) {
    setOrder((prev) => {
      const next = [...prev];
      const target = index + delta;
      if (target < 0 || target >= next.length) return prev;
      [next[index], next[target]] = [next[target], next[index]];
      return next;
    });
  }

  async function handleSave() {
    setSaving(true);
    setError(null);
    setSuccess(false);
    try {
      await setStructuredLearningStepTimeline(step.StructuredLearningSectionStepId, JSON.stringify(order));
      onUpdated({ ...step, TimelineJson: JSON.stringify(order) });
      setSuccess(true);
    } catch (err) {
      setError(err instanceof Error ? err.message : String(err));
    } finally {
      setSaving(false);
    }
  }

  async function handleClear() {
    setSaving(true);
    setError(null);
    setSuccess(false);
    try {
      await setStructuredLearningStepTimeline(step.StructuredLearningSectionStepId, null);
      onUpdated({ ...step, TimelineJson: null });
      setOrder([{ Type: 'Text' }, ...videos.map((v): TeachingTimelineItem => ({ Type: 'Video', IllustrationId: v.IllustrationId }))]);
    } catch (err) {
      setError(err instanceof Error ? err.message : String(err));
    } finally {
      setSaving(false);
    }
  }

  if (loadingVideos) return null;
  if (videos.length === 0) return null;

  return (
    <div className="mt-4 rounded-xl border border-amber-400/20 bg-amber-500/[0.04] p-3">
      <p className="mb-1.5 text-xs font-semibold text-amber-300">{t('structuredLearningCourse.timelineOrderLabel')}</p>
      <p className="mb-2 text-[11px] text-slate-400">{t('structuredLearningCourse.timelineOrderHint')}</p>
      <ol className="space-y-1.5">
        {order.map((item, index) => (
          <li
            key={item.Type === 'Text' ? 'text' : `video-${item.IllustrationId}`}
            className="flex items-center gap-2 rounded-lg border border-white/10 bg-white/[0.03] px-2 py-1.5 text-xs text-slate-200"
          >
            <span className="flex h-5 w-5 shrink-0 items-center justify-center rounded-full bg-amber-500/30 text-[10px] font-bold text-amber-200">
              {index + 1}
            </span>
            <span className="flex-1 truncate">{itemLabel(item)}</span>
            <button type="button" onClick={() => move(index, -1)} disabled={index === 0} className="rounded p-0.5 hover:bg-white/10 disabled:opacity-30" aria-label="Mover arriba">
              <ChevronUp className="h-3.5 w-3.5" />
            </button>
            <button type="button" onClick={() => move(index, 1)} disabled={index === order.length - 1} className="rounded p-0.5 hover:bg-white/10 disabled:opacity-30" aria-label="Mover abajo">
              <ChevronDown className="h-3.5 w-3.5" />
            </button>
          </li>
        ))}
      </ol>
      {error && <p className="mt-1.5 text-xs text-red-300">{error}</p>}
      {success && <p className="mt-1.5 flex items-center gap-1 text-xs text-emerald-300"><Check className="h-3 w-3" /> {t('structuredLearningCourse.timelineOrderSaved')}</p>}
      <div className="mt-2 flex gap-2">
        <button
          type="button"
          onClick={handleSave}
          disabled={saving || order.length === 0}
          className="inline-flex items-center gap-1.5 rounded-lg bg-amber-500 px-3 py-1.5 text-xs font-semibold text-white disabled:opacity-50"
        >
          {saving ? <Loader2 className="h-3.5 w-3.5 animate-spin" /> : null}
          {t('structuredLearningCourse.timelineOrderSave')}
        </button>
        {step.TimelineJson && (
          <button
            type="button"
            onClick={handleClear}
            disabled={saving}
            className="rounded-lg border border-white/10 px-3 py-1.5 text-xs font-medium text-slate-300 hover:bg-white/[0.06] disabled:opacity-50"
          >
            {t('structuredLearningCourse.timelineOrderClear')}
          </button>
        )}
      </div>
    </div>
  );
}

async function fetchIllustrationAsBase64(illustrationId: string): Promise<{ base64: string; contentType: string; previewUrl: string }> {
  const url = apiImageUrl(`/illustrations/structured-learning/${illustrationId}/image`);
  try {
    const resp = await fetch(url);
    if (resp.ok) {
      const blob = await resp.blob();
      return await new Promise((resolve, reject) => {
        const reader = new FileReader();
        reader.onload = () => {
          const dataUrl = reader.result as string;
          const base64 = dataUrl.split(',')[1] ?? '';
          resolve({
            base64,
            contentType: blob.type || 'image/png',
            previewUrl: dataUrl,
          });
        };
        reader.onerror = () => reject(new Error('Failed to read image data'));
        reader.readAsDataURL(blob);
      });
    }
  } catch {
    // Fallback to canvas
  }

  // Fallback via Image element + canvas
  return new Promise((resolve, reject) => {
    const img = new window.Image();
    img.crossOrigin = 'anonymous';
    img.onload = () => {
      try {
        const canvas = document.createElement('canvas');
        canvas.width = img.naturalWidth || img.width;
        canvas.height = img.naturalHeight || img.height;
        const ctx = canvas.getContext('2d');
        if (!ctx) throw new Error('Could not create canvas context');
        ctx.drawImage(img, 0, 0);
        const dataUrl = canvas.toDataURL('image/png');
        const base64 = dataUrl.split(',')[1] ?? '';
        resolve({
          base64,
          contentType: 'image/png',
          previewUrl: dataUrl,
        });
      } catch (err) {
        reject(err);
      }
    };
    img.onerror = () => reject(new Error('Failed to load engram illustration'));
    img.src = url;
  });
}

/** "Add video" box (2026-08-21, Google Veo) — Teaching step only, hard
 * cap of 2 videos per section enforced server-side (real billed cost per
 * call). Same async start/poll shape as pedagogy generation: kick off a
 * run, poll every few seconds until Completed/Failed, then show the
 * resulting .mp4. */
function VideoGenerationBox({
  sectionId,
  step,
  allSteps,
  onVideosChanged,
}: {
  sectionId: string;
  step: StructuredLearningStepDetail;
  allSteps?: StructuredLearningStepDetail[];
  onVideosChanged: () => void;
}) {
  const { t } = useTranslation();
  const [prompt, setPrompt] = useState('');
  const [submitting, setSubmitting] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [runStatus, setRunStatus] = useState<StructuredLearningVideoRunStatus | null>(null);
  const [videos, setVideos] = useState<StructuredLearningSectionVideo[]>([]);
  const [loadingVideos, setLoadingVideos] = useState(true);
  const [deletingId, setDeletingId] = useState<string | null>(null);
  const [togglingPublishedId, setTogglingPublishedId] = useState<string | null>(null);
  const [referenceImage, setReferenceImage] = useState<{ base64: string; contentType: string; previewUrl: string } | null>(null);
  const [videoModel, setVideoModel] = useState<'veo' | 'omni'>('omni');
  const [mergeMode, setMergeMode] = useState(false);
  const [mergeSelection, setMergeSelection] = useState<string[]>([]);
  const [merging, setMerging] = useState(false);
  const [trimmingId, setTrimmingId] = useState<string | null>(null);
  const [trimVersions, setTrimVersions] = useState<Record<string, number>>({});
  const [undoingId, setUndoingId] = useState<string | null>(null);
  const [regeneratingId, setRegeneratingId] = useState<string | null>(null);
  const [regenerateMenuId, setRegenerateMenuId] = useState<string | null>(null);

  // Lesson illustration detection for use as starting point
  const lessonIllustrationId = (() => {
    if (step.StepDataJson) {
      try {
        const parsed = JSON.parse(step.StepDataJson) as { IllustrationId?: string | null };
        if (parsed.IllustrationId) return parsed.IllustrationId;
      } catch {
        // ignore
      }
    }
    if (allSteps) {
      for (const s of allSteps) {
        if (s.StepDataJson) {
          try {
            const parsed = JSON.parse(s.StepDataJson) as { IllustrationId?: string | null };
            if (parsed.IllustrationId) return parsed.IllustrationId;
          } catch {
            // ignore
          }
        }
      }
    }
    return null;
  })();
  const [loadingLessonImage, setLoadingLessonImage] = useState(false);

  // === Video prompt wizard (2026-08-26 rebuild) ===
  const [wizardOpen, setWizardOpen] = useState(false);
  const [wizardTab, setWizardTab] = useState(0);
  const [wizardObjective, setWizardObjective] = useState('');
  const [wizardVideoDescription, setWizardVideoDescription] = useState('');
  const [wizardEnvironment, setWizardEnvironment] = useState('');
  const [wizardImageDescription, setWizardImageDescription] = useState('');
  const [wizardImageMode, setWizardImageMode] = useState<'engram' | 'upload' | 'ai' | 'edit' | 'none'>('none');
  const [wizardImage, setWizardImage] = useState<{ base64: string; contentType: string; previewUrl: string } | null>(null);
  const [wizardGeneratingImage, setWizardGeneratingImage] = useState(false);
  const [wizardGeneratingPrompts, setWizardGeneratingPrompts] = useState(false);
  const [wizardPrompts, setWizardPrompts] = useState<string[]>([]);
  const [wizardMaxVideos, setWizardMaxVideos] = useState(10);
  const [wizardActiveClip, setWizardActiveClip] = useState(0);
  const [wizardError, setWizardError] = useState<string | null>(null);
  const [wizardChainImage, setWizardChainImage] = useState<{ base64: string; contentType: string } | null>(null);
  const [wizardGeneratingClip, setWizardGeneratingClip] = useState<number | null>(null);
  const [lightboxSrc, setLightboxSrc] = useState<string | null>(null);
  const [promptModalVideo, setPromptModalVideo] = useState<StructuredLearningSectionVideo | null>(null);
  const wizardLoadedRef = useRef(false);

  // Restore any previously saved wizard inputs/prompts for this step
  // (2026-08-26) — runs once, before the save-effect below can fire.
  useEffect(() => {
    if (!step.VideoWizardStateJson) {
      wizardLoadedRef.current = true;
      return;
    }
    try {
      const saved = JSON.parse(step.VideoWizardStateJson) as {
        Objective?: string; VideoDescription?: string; Environment?: string; ImageDescription?: string; Prompts?: string[];
        ImageMode?: 'engram' | 'upload' | 'ai' | 'edit' | 'none';
        Image?: { base64?: string; contentType?: string };
        ChainImage?: { base64?: string; contentType?: string };
      };
      setWizardObjective(saved.Objective ?? '');
      setWizardVideoDescription(saved.VideoDescription ?? '');
      setWizardEnvironment(saved.Environment ?? '');
      setWizardImageDescription(saved.ImageDescription ?? '');
      setWizardPrompts(saved.Prompts ?? []);
      setWizardImageMode(saved.ImageMode ?? 'none');
      if (saved.Image?.base64 && saved.Image.contentType) {
        setWizardImage({
          base64: saved.Image.base64,
          contentType: saved.Image.contentType,
          previewUrl: `data:${saved.Image.contentType};base64,${saved.Image.base64}`,
        });
      }
      if (saved.ChainImage?.base64 && saved.ChainImage.contentType) {
        setWizardChainImage({ base64: saved.ChainImage.base64, contentType: saved.ChainImage.contentType });
      } else {
        // Older wizard state did not persist the frame. Rehydrate it once from
        // the latest generated clip so existing continuations remain usable.
        listStructuredLearningSectionVideos(sectionId)
          .then(async (videos) => {
            const sortedVideos = [...videos].sort((a, b) => Date.parse(a.CreatedDate) - Date.parse(b.CreatedDate));
            const latest = sortedVideos[sortedVideos.length - 1];
            if (!latest) return;
            const lastFrame = await getStructuredLearningVideoLastFrame(latest.IllustrationId);
            if (lastFrame?.Base64 && lastFrame.ContentType) {
              setWizardChainImage({ base64: lastFrame.Base64, contentType: lastFrame.ContentType });
            }
          })
          .catch(() => {});
      }
    } catch {
      // ignore malformed saved state
    } finally {
      wizardLoadedRef.current = true;
    }
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);

  // Auto-save wizard inputs/prompts (debounced) so reopening the wizard
  // later restores everything instead of starting blank (2026-08-26).
  useEffect(() => {
    if (!wizardLoadedRef.current) return;
    const timeout = setTimeout(() => {
      const hasContent = wizardObjective.trim() || wizardVideoDescription.trim() || wizardEnvironment.trim() || wizardPrompts.length > 0 || wizardImage || wizardChainImage;
      const json = hasContent
        ? JSON.stringify({
            Objective: wizardObjective,
            VideoDescription: wizardVideoDescription,
            Environment: wizardEnvironment,
            ImageDescription: wizardImageDescription,
            Prompts: wizardPrompts,
            ImageMode: wizardImageMode,
            Image: wizardImage ? { base64: wizardImage.base64, contentType: wizardImage.contentType } : null,
            ChainImage: wizardChainImage,
          })
        : null;
      setStructuredLearningVideoWizardState(step.StructuredLearningSectionStepId, json).catch(() => {});
    }, 1200);
    return () => clearTimeout(timeout);
  }, [wizardObjective, wizardVideoDescription, wizardEnvironment, wizardImageDescription, wizardPrompts, wizardImageMode, wizardImage, wizardChainImage, step.StructuredLearningSectionStepId]);

  async function handleWizardImageUpload(e: React.ChangeEvent<HTMLInputElement>) {
    const file = e.target.files?.[0];
    e.target.value = '';
    if (!file) return;
    const reader = new FileReader();
    reader.onload = () => {
      const dataUrl = reader.result as string;
      const base64 = dataUrl.split(',')[1] ?? '';
      setWizardImage({ base64, contentType: file.type || 'image/png', previewUrl: dataUrl });
      // A freshly selected image must always become the active anchor —
      // otherwise a stale wizardChainImage (set the last time "Generate
      // prompts" ran) keeps overriding it everywhere (preview, download,
      // clip generation) until prompts are regenerated (2026-09-19 fix).
      setWizardChainImage(null);
    };
    reader.readAsDataURL(file);
  }

  async function handleWizardGenerateImage() {
    if (!wizardImageDescription.trim()) return;
    setWizardGeneratingImage(true);
    setWizardError(null);
    try {
      const result = await generateStructuredLearningVideoStartImage(wizardImageDescription.trim(), wizardImage?.base64);
      setWizardImage({
        base64: result.ImageBase64,
        contentType: result.ContentType,
        previewUrl: `data:${result.ContentType};base64,${result.ImageBase64}`,
      });
      // Same fix as handleWizardImageUpload — a newly generated/edited image
      // must replace any stale chained anchor immediately.
      setWizardChainImage(null);
    } catch (err) {
      setWizardError(err instanceof Error ? err.message : String(err));
    } finally {
      setWizardGeneratingImage(false);
    }
  }

  async function handleSelectWizardImageMode(mode: 'engram' | 'upload' | 'ai' | 'edit' | 'none') {
    setWizardImageMode(mode);
    setWizardError(null);
    // Switching modes always invalidates whatever anchor "Generate prompts"
    // last locked in — otherwise the previous mode's image keeps being used
    // (2026-09-19 fix, same root cause as handleWizardImageUpload).
    setWizardChainImage(null);
    if (mode === 'engram') {
      if (lessonIllustrationId) {
        setLoadingLessonImage(true);
        try {
          const img = await fetchIllustrationAsBase64(lessonIllustrationId);
          setWizardImage(img);
          if (!wizardImageDescription.trim()) {
            setWizardImageDescription('Starting frame based on the engram lesson illustration.');
          }
        } catch (err) {
          setWizardError(err instanceof Error ? err.message : 'Failed to load the engram image.');
        } finally {
          setLoadingLessonImage(false);
        }
      } else {
        setWizardImage(null);
      }
    } else if (mode === 'none') {
      setWizardImage(null);
    }
  }

  async function handleUseLessonImageAsReference() {
    if (!lessonIllustrationId) return;
    setLoadingLessonImage(true);
    setError(null);
    try {
      const img = await fetchIllustrationAsBase64(lessonIllustrationId);
      setReferenceImage(img);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to load the engram image.');
    } finally {
      setLoadingLessonImage(false);
    }
  }

  async function handleWizardGeneratePrompts() {
    if (!wizardObjective.trim() || !wizardVideoDescription.trim() || !wizardEnvironment.trim()) return;
    // Guard (2026-08-30 fix): if the reviewer picked upload/ai/edit/engram but the
    // image hasn't actually arrived yet (still generating, or they forgot
    // to click "Generate image"/"Edit image with AI" first), silently
    // proceeding here would capture wizardChainImage as null below —
    // permanently losing the intended anchor for the WHOLE clip sequence,
    // so every clip falls back to pure text-to-video instead of using the
    // requested image.
    if (wizardImageMode !== 'none' && !wizardImage) {
      setWizardError('Please generate/upload/select the starting image first (or switch to "No image") before generating the prompt sequence.');
      return;
    }
    setWizardGeneratingPrompts(true);
    setWizardError(null);
    // Clear the previous clip sequence up front (2026-09-08) so a stale
    // list from an earlier run (e.g. with a different Max clips value)
    // never lingers on screen while the new one is being generated.
    setWizardPrompts([]);
    setWizardActiveClip(0);
    setWizardChainImage(null);
    try {
      const imageDesc = wizardImageMode === 'engram' && !wizardImageDescription.trim()
        ? 'Starting frame based on the engram lesson illustration.'
        : wizardImageDescription.trim() || 'No specific starting image provided.';

      let detectedLang = 'es';
      if (step.ConfigSnapshotJson) {
        try {
          const parsed = JSON.parse(step.ConfigSnapshotJson);
          const l = parsed.LanguageCode || parsed.languageCode;
          if (l) detectedLang = String(l).toLowerCase().startsWith('es') ? 'es' : 'en';
        } catch { }
      }

      const result = await generateStructuredLearningVideoPrompt(
        wizardObjective.trim(),
        wizardVideoDescription.trim(),
        wizardEnvironment.trim(),
        imageDesc,
        detectedLang,
        wizardMaxVideos
      );
      setWizardPrompts(result.RecommendedPrompts);
      setWizardActiveClip(0);
      setWizardChainImage(wizardImageMode !== 'none' && wizardImage ? { base64: wizardImage.base64, contentType: wizardImage.contentType } : null);
    } catch (err) {
      setWizardError(err instanceof Error ? err.message : String(err));
    } finally {
      setWizardGeneratingPrompts(false);
    }
  }

  function updateWizardPrompt(index: number, value: string) {
    setWizardPrompts((prev) => prev.map((p, i) => (i === index ? value : p)));
  }

  async function handleWizardCreateClip(index: number) {
    const clipPrompt = wizardPrompts[index];
    if (!clipPrompt?.trim()) return;
    setWizardGeneratingClip(index);
    setWizardError(null);
    // For the first clip (index 0), use the starting image from tab 3 (wizardImage) —
    // or none at all if the reviewer picked "no image" mode, letting Veo invent the scene.
    // For subsequent clips (index > 0), ALWAYS prefer the chained previous clip's last
    // frame for continuity (2026-09-08 fix) — even in "no image" mode, once clip 1 has
    // run we have a real last frame and must use it, otherwise every later clip restarts
    // from text alone and Veo invents a different-looking teacher each time.
    const anchorImage = index === 0
      ? (wizardImageMode === 'none' ? null : wizardImage)
      : (wizardChainImage ?? (wizardImageMode === 'none' ? null : wizardImage));
    try {
      const status = await startStructuredLearningVideo(
        sectionId, clipPrompt.trim(), step.StepType, videoModel,
        anchorImage?.base64, anchorImage?.contentType
      );
      // Poll until done so we can fetch the last frame for the next clip.
      let current = status;
      while (current.Stage === 'Running') {
        await new Promise((resolve) => setTimeout(resolve, 4000));
        current = await getStructuredLearningVideoStatus(current.RunId);
      }
      if (current.Stage === 'Failed') {
        throw new Error(current.ErrorMessage ?? 'Video generation failed.');
      }
      const updated = await listStructuredLearningSectionVideos(sectionId);
      setVideos(updated);
      onVideosChanged();
      if (current.IllustrationId) {
        try {
          const lastFrame = await getStructuredLearningVideoLastFrame(current.IllustrationId);
          setWizardChainImage({ base64: lastFrame.Base64, contentType: lastFrame.ContentType });
        } catch (frameErr) {
          // Surfaced (2026-09-19 fix) instead of silently swallowed — a failed
          // extraction previously left wizardChainImage untouched, so the NEXT
          // clip silently fell back to the original starting image instead of
          // this clip's last frame, looking like a random continuity break
          // with no visible error at all.
          setWizardError(
            `Video created, but continuity to the next clip failed (could not extract its last frame): ${frameErr instanceof Error ? frameErr.message : String(frameErr)}`,
          );
        }
      }
      setWizardActiveClip(index + 1);
    } catch (err) {
      setWizardError(err instanceof Error ? err.message : String(err));
    } finally {
      setWizardGeneratingClip(null);
    }
  }

  useEffect(() => {
    let cancelled = false;
    listStructuredLearningSectionVideos(sectionId)
      .then((list) => { if (!cancelled) setVideos(list); })
      .catch(() => { if (!cancelled) setVideos([]); })
      .finally(() => { if (!cancelled) setLoadingVideos(false); });
    return () => { cancelled = true; };
  }, [sectionId]);

  useEffect(() => {
    if (!runStatus || runStatus.Stage !== 'Running') return;
    const interval = setInterval(async () => {
      try {
        const updated = await getStructuredLearningVideoStatus(runStatus.RunId);
        setRunStatus(updated);
        if (updated.Stage === 'Completed') {
          listStructuredLearningSectionVideos(sectionId).then(setVideos).catch(() => {});
          onVideosChanged();
          // Continuity fix (2026-08-26): the plain manual "Create video" flow
          // (as opposed to the wizard's per-clip sequence) never carried the
          // just-finished clip's last frame forward — each new manual video
          // silently reused whatever referenceImage was left (usually none),
          // breaking visual continuity between manually-created clips.
          if (updated.IllustrationId) {
            try {
              const lastFrame = await getStructuredLearningVideoLastFrame(updated.IllustrationId);
              setReferenceImage({
                base64: lastFrame.Base64,
                contentType: lastFrame.ContentType,
                previewUrl: `data:${lastFrame.ContentType};base64,${lastFrame.Base64}`,
              });
            } catch (frameErr) {
              // Surfaced (2026-09-19 fix) instead of silently swallowed — see the
              // wizard's own handleWizardCreateClip fix for the same root cause.
              setError(
                `Video created, but continuity to the next manual video failed (could not extract its last frame): ${frameErr instanceof Error ? frameErr.message : String(frameErr)}`,
              );
            }
          }
        }
      } catch (err) {
        setRunStatus({ ...runStatus, Stage: 'Failed', ErrorMessage: err instanceof Error ? err.message : String(err) });
      }
    }, 8000);
    return () => clearInterval(interval);
  }, [runStatus, sectionId]);

  async function handleReferenceImageChange(e: React.ChangeEvent<HTMLInputElement>) {
    const file = e.target.files?.[0];
    e.target.value = '';
    if (!file) return;
    const reader = new FileReader();
    reader.onload = () => {
      const dataUrl = reader.result as string;
      const base64 = dataUrl.split(',')[1] ?? '';
      setReferenceImage({ base64, contentType: file.type || 'image/png', previewUrl: dataUrl });
    };
    reader.readAsDataURL(file);
  }

  async function handleGenerate() {
    if (!prompt.trim()) return;
    setSubmitting(true);
    setError(null);
    try {
      const status = await startStructuredLearningVideo(
        sectionId, prompt.trim(), step.StepType, videoModel, referenceImage?.base64, referenceImage?.contentType
      );
      setRunStatus(status);
      setPrompt('');
      setReferenceImage(null);
    } catch (err) {
      setError(err instanceof Error ? err.message : String(err));
    } finally {
      setSubmitting(false);
    }
  }

  async function handleTogglePublished(illustrationId: string, currentlyPublished: boolean) {
    setTogglingPublishedId(illustrationId);
    try {
      await setStructuredLearningVideoPublished(illustrationId, !currentlyPublished);
      setVideos((prev) => prev.map((v) => (v.IllustrationId === illustrationId ? { ...v, IsPublished: !currentlyPublished } : v)));
    } catch (err) {
      setError(err instanceof Error ? err.message : String(err));
    } finally {
      setTogglingPublishedId(null);
    }
  }

  async function handleDelete(illustrationId: string) {
    setDeletingId(illustrationId);
    try {
      await deleteStructuredLearningVideo(illustrationId);
      setVideos((prev) => prev.filter((v) => v.IllustrationId !== illustrationId));
      onVideosChanged();
    } catch (err) {
      setError(err instanceof Error ? err.message : String(err));
    } finally {
      setDeletingId(null);
    }
  }

  async function handleRegenerate(illustrationId: string, model: 'veo' | 'omni') {
    if (videos.length >= 15) {
      setError('Cannot regenerate — this section is already at the max video limit. Delete the old one first.');
      return;
    }
    setRegenerateMenuId(null);
    setRegeneratingId(illustrationId);
    setError(null);
    try {
      let status = await regenerateStructuredLearningVideo(illustrationId, model);
      while (status.Stage === 'Running') {
        await new Promise((resolve) => setTimeout(resolve, 8000));
        status = await getStructuredLearningVideoStatus(status.RunId);
      }
      if (status.Stage === 'Failed') {
        throw new Error(status.ErrorMessage ?? 'Regeneration failed.');
      }
      const updated = await listStructuredLearningSectionVideos(sectionId);
      setVideos(updated);
      onVideosChanged();
    } catch (err) {
      setError(err instanceof Error ? err.message : String(err));
    } finally {
      setRegeneratingId(null);
    }
  }

  function toggleMergeSelection(illustrationId: string) {
    setMergeSelection((prev) =>
      prev.includes(illustrationId) ? prev.filter((id) => id !== illustrationId) : [...prev, illustrationId]
    );
  }

  function moveMergeSelection(index: number, delta: 1 | -1) {
    setMergeSelection((prev) => {
      const next = [...prev];
      const target = index + delta;
      if (target < 0 || target >= next.length) return prev;
      [next[index], next[target]] = [next[target], next[index]];
      return next;
    });
  }

  async function handleMerge() {
    if (mergeSelection.length < 2) return;
    setMerging(true);
    setError(null);
    try {
      await mergeStructuredLearningVideos(sectionId, mergeSelection);
      setMergeSelection([]);
      setMergeMode(false);
      const updated = await listStructuredLearningSectionVideos(sectionId);
      setVideos(updated);
      onVideosChanged();
    } catch (err) {
      setError(err instanceof Error ? err.message : String(err));
    } finally {
      setMerging(false);
    }
  }

  async function handleTrim(illustrationId: string) {
    setTrimmingId(illustrationId);
  }

  function handleTrimApplied(illustrationId: string) {
    setTrimVersions((prev) => ({ ...prev, [illustrationId]: (prev[illustrationId] ?? 0) + 1 }));
    setTrimmingId(null);
  }

  async function handleUndo(illustrationId: string) {
    setUndoingId(illustrationId);
    setError(null);
    try {
      await undoStructuredLearningVideoEdit(illustrationId);
      setTrimVersions((prev) => ({ ...prev, [illustrationId]: (prev[illustrationId] ?? 0) + 1 }));
    } catch (err) {
      setError(err instanceof Error ? err.message : String(err));
    } finally {
      setUndoingId(null);
    }
  }

  const maxReached = videos.length >= 10;

  function priceForModel(imageModel: string | null | undefined): number | null {
    if (!imageModel) return null;
    if (imageModel.toLowerCase() === 'merged') return null; // local ffmpeg, unbilled
    return 0.1 * 10; // gemini-omni-flash-preview: ~$0.10/sec 720p, 10s clips
  }

  const totalPrice = videos.reduce((sum, v) => sum + (priceForModel(v.ImageModel) ?? 0), 0);

  return (
    <div className="mt-4 rounded-xl border border-violet-400/20 bg-violet-500/[0.04] p-3">
      <div className="mb-1.5 flex items-center justify-between">
        <p className="flex items-center gap-1.5 text-xs font-semibold text-violet-300">
          <Video className="h-3.5 w-3.5" /> {t('structuredLearningCourse.videoCountLabel', { count: videos.length })}
          {videos.length > 0 && <span className="text-slate-400">· Total: ${totalPrice.toFixed(2)}</span>}
        </p>
        {videos.length >= 2 && (
          <button
            type="button"
            onClick={() => { setMergeMode((v) => !v); setMergeSelection([]); }}
            className="text-[11px] font-medium text-violet-300 underline hover:text-violet-200"
          >
            {mergeMode ? t('structuredLearningCourse.videoMergeCancel') : t('structuredLearningCourse.videoMergeStart')}
          </button>
        )}
      </div>

      {!mergeMode && error && <p className="mb-2 text-xs text-red-300">{error}</p>}

      {!loadingVideos && videos.length > 0 && (
        <div className="mb-2 flex flex-wrap gap-2">
          {videos.map((video, videoIndex) => (
            <div key={video.IllustrationId} className="relative">
              <span className="absolute left-1.5 top-1.5 z-10 rounded-full border border-white/20 bg-slate-900/90 px-2 py-0.5 text-[10px] font-bold text-violet-200 shadow">
                {t('structuredLearningCourse.timelineVideoItemLabel', { number: videoIndex + 1 })}
              </span>
              {priceForModel(video.ImageModel) !== null && (
                <span className="absolute right-1.5 top-1.5 z-10 rounded-full border border-white/20 bg-slate-900/90 px-2 py-0.5 text-[10px] font-semibold text-emerald-300 shadow">
                  ${priceForModel(video.ImageModel)!.toFixed(2)}
                </span>
              )}
              {!video.IsPublished && (
                <span className="absolute right-1.5 top-7 z-10 rounded-full border border-amber-400/40 bg-slate-900/90 px-2 py-0.5 text-[10px] font-semibold text-amber-300 shadow">
                  Hidden
                </span>
              )}
              <video
                src={apiImageUrl(`/illustrations/structured-learning/${video.IllustrationId}/image?v=${trimVersions[video.IllustrationId] ?? 0}`)}
                controls={!mergeMode}
                className={`h-40 rounded-lg bg-black ${!video.IsPublished ? 'opacity-60 ring-2 ring-amber-400/40' : ''}`}
              />
              {mergeMode ? (
                <button
                  type="button"
                  onClick={() => toggleMergeSelection(video.IllustrationId)}
                  className={`absolute inset-0 flex items-center justify-center rounded-lg border-2 transition ${
                    mergeSelection.includes(video.IllustrationId)
                      ? 'border-violet-300 bg-violet-500/30'
                      : 'border-transparent bg-black/0 hover:bg-black/20'
                  }`}
                  aria-label="Seleccionar para unir"
                >
                  {mergeSelection.includes(video.IllustrationId) && (
                    <span className="flex h-8 w-8 items-center justify-center rounded-full border-2 border-violet-300 bg-violet-500 text-sm font-bold text-white shadow-lg">
                      {mergeSelection.indexOf(video.IllustrationId) + 1}
                    </span>
                  )}
                </button>
              ) : (
                <button
                  type="button"
                  onClick={() => handleDelete(video.IllustrationId)}
                  disabled={deletingId === video.IllustrationId}
                  className="absolute -right-1.5 -top-1.5 rounded-full border border-white/20 bg-slate-900 p-1 text-white shadow-lg hover:bg-red-600 disabled:opacity-50"
                  aria-label={t('structuredLearningCourse.deleteVideo')}
                >
                  {deletingId === video.IllustrationId ? <Loader2 className="h-3 w-3 animate-spin" /> : <Trash2 className="h-3 w-3" />}
                </button>
              )}

              {!mergeMode && (
                <div className="absolute bottom-1.5 left-1.5 flex gap-1">
                  <button
                    type="button"
                    onClick={() => handleTrim(video.IllustrationId)}
                    className="rounded-full border border-white/20 bg-slate-900/80 px-1.5 py-0.5 text-[10px] font-medium text-slate-300 hover:bg-slate-800"
                  >
                    {t('structuredLearningCourse.videoTrimStart')}
                  </button>
                  <button
                    type="button"
                    onClick={() => handleUndo(video.IllustrationId)}
                    disabled={undoingId === video.IllustrationId}
                    className="rounded-full border border-white/20 bg-slate-900/80 px-1.5 py-0.5 text-[10px] font-medium text-slate-300 hover:bg-slate-800 disabled:opacity-50"
                  >
                    {undoingId === video.IllustrationId ? <Loader2 className="h-2.5 w-2.5 animate-spin" /> : t('structuredLearningCourse.videoUndo')}
                  </button>
                  <button
                    type="button"
                    onClick={() => setPromptModalVideo(video)}
                    className="rounded-full border border-white/20 bg-slate-900/80 px-1.5 py-0.5 text-[10px] font-medium text-slate-300 hover:bg-slate-800"
                  >
                    View prompt
                  </button>
                  <button
                    type="button"
                    onClick={() => handleTogglePublished(video.IllustrationId, video.IsPublished)}
                    disabled={togglingPublishedId === video.IllustrationId}
                    className={`rounded-full border px-1.5 py-0.5 text-[10px] font-medium disabled:opacity-50 ${
                      video.IsPublished
                        ? 'border-white/20 bg-slate-900/80 text-slate-300 hover:bg-slate-800'
                        : 'border-amber-400/40 bg-amber-500/10 text-amber-300 hover:bg-amber-500/20'
                    }`}
                  >
                    {togglingPublishedId === video.IllustrationId ? (
                      <Loader2 className="h-2.5 w-2.5 animate-spin" />
                    ) : video.IsPublished ? (
                      'Published'
                    ) : (
                      'Hidden — click to publish'
                    )}
                  </button>
                  <div className="relative">
                    <button
                      type="button"
                      onClick={() => setRegenerateMenuId((prev) => (prev === video.IllustrationId ? null : video.IllustrationId))}
                      disabled={regeneratingId !== null}
                      className="rounded-full border border-white/20 bg-slate-900/80 px-1.5 py-0.5 text-[10px] font-medium text-slate-300 hover:bg-slate-800 disabled:opacity-50"
                    >
                      {regeneratingId === video.IllustrationId ? <Loader2 className="h-2.5 w-2.5 animate-spin" /> : 'Regenerate'}
                    </button>
                    {regenerateMenuId === video.IllustrationId && (
                      <div
                        className="absolute bottom-full left-0 z-20 mb-1 w-40 space-y-1 rounded-lg border border-white/10 bg-slate-900 p-1.5 shadow-xl"
                        onClick={(e) => e.stopPropagation()}
                      >
                        <button
                          type="button"
                          onClick={() => handleRegenerate(video.IllustrationId, 'veo')}
                          className="block w-full rounded px-2 py-1 text-left text-[10px] text-slate-200 hover:bg-violet-500/20"
                        >
                          Veo 3.1 Fast · $0.30
                        </button>
                        <button
                          type="button"
                          onClick={() => handleRegenerate(video.IllustrationId, 'omni')}
                          className="block w-full rounded px-2 py-1 text-left text-[10px] text-slate-200 hover:bg-violet-500/20"
                        >
                          Gemini Omni Flash · $0.55
                        </button>
                      </div>
                    )}
                  </div>
                </div>
              )}
            </div>
          ))}
        </div>
      )}

      {trimmingId && (
        <VideoFrameTrimModal
          key={trimmingId}
          illustrationId={trimmingId}
          src={apiImageUrl(`/illustrations/structured-learning/${trimmingId}/image?v=${trimVersions[trimmingId] ?? 0}`)}
          onClose={() => setTrimmingId(null)}
          onApplied={() => handleTrimApplied(trimmingId)}
        />
      )}

      {mergeMode && (
        <div className="mb-2 space-y-2">
          <p className="text-[11px] text-slate-400">{t('structuredLearningCourse.videoMergeInstructions', { count: mergeSelection.length })}</p>
          {mergeSelection.length > 0 && (
            <ol className="space-y-1">
              {mergeSelection.map((id, index) => (
                <li key={id} className="flex items-center gap-2 rounded-lg border border-white/10 bg-white/[0.03] px-2 py-1 text-xs text-slate-300">
                  <span className="flex h-5 w-5 shrink-0 items-center justify-center rounded-full bg-violet-500/30 text-[10px] font-bold text-violet-200">{index + 1}</span>
                  <span className="flex-1 truncate">{videos.find((v) => v.IllustrationId === id)?.Purpose ?? id}</span>
                  <button type="button" onClick={() => moveMergeSelection(index, -1)} disabled={index === 0} className="rounded p-0.5 hover:bg-white/10 disabled:opacity-30" aria-label="Mover arriba">
                    <ChevronUp className="h-3.5 w-3.5" />
                  </button>
                  <button type="button" onClick={() => moveMergeSelection(index, 1)} disabled={index === mergeSelection.length - 1} className="rounded p-0.5 hover:bg-white/10 disabled:opacity-30" aria-label="Mover abajo">
                    <ChevronDown className="h-3.5 w-3.5" />
                  </button>
                  <button type="button" onClick={() => toggleMergeSelection(id)} className="rounded p-0.5 text-red-300 hover:bg-red-500/10" aria-label="Quitar">
                    <Trash2 className="h-3.5 w-3.5" />
                  </button>
                </li>
              ))}
            </ol>
          )}
          <div className="flex items-center gap-2">
            <button
              type="button"
              onClick={handleMerge}
              disabled={mergeSelection.length < 2 || merging}
              className="ml-auto inline-flex items-center gap-1.5 whitespace-nowrap rounded-lg bg-violet-500 px-2.5 py-1 text-xs font-semibold text-white disabled:opacity-50"
            >
              {merging ? <Loader2 className="h-3.5 w-3.5 animate-spin" /> : <Video className="h-3.5 w-3.5" />}
              {t('structuredLearningCourse.videoMergeButton')}
            </button>
          </div>
          {merging && (
            <p className="flex items-center gap-1.5 text-xs text-violet-300">
              <Loader2 className="h-3 w-3 animate-spin" /> {t('structuredLearningCourse.videoMerging')}
            </p>
          )}
          {error && <p className="text-xs text-red-300">{error}</p>}
        </div>
      )}

      {!mergeMode && (
        <div className="mb-2 flex gap-2">
          <button
            type="button"
            onClick={() => setVideoModel('veo')}
            disabled={submitting || runStatus?.Stage === 'Running'}
            className={`flex-1 rounded-lg border px-2.5 py-1.5 text-left text-xs transition ${
              videoModel === 'veo' ? 'border-violet-400 bg-violet-500/15 text-violet-100' : 'border-white/10 bg-white/[0.02] text-slate-400 hover:bg-white/[0.05]'
            }`}
          >
            <span className="font-semibold">Veo 3.1 Fast</span> · $0.30/video
          </button>
          <button
            type="button"
            onClick={() => setVideoModel('omni')}
            disabled={submitting || runStatus?.Stage === 'Running'}
            className={`flex-1 rounded-lg border px-2.5 py-1.5 text-left text-xs transition ${
              videoModel === 'omni' ? 'border-violet-400 bg-violet-500/15 text-violet-100' : 'border-white/10 bg-white/[0.02] text-slate-400 hover:bg-white/[0.05]'
            }`}
          >
            <span className="font-semibold">Gemini Omni Flash (Preview)</span> · $0.55/video
          </button>
        </div>
      )}

      {!mergeMode && (
        <div className="mb-2">
          <button
            type="button"
            onClick={() => setWizardOpen((v) => !v)}
            className="inline-flex items-center gap-1.5 rounded-lg border border-violet-400/40 bg-violet-500/10 px-2.5 py-1.5 text-xs font-semibold text-violet-200 hover:bg-violet-500/20"
          >
            <Sparkles className="h-3.5 w-3.5" />
            {wizardOpen ? 'Hide wizard' : 'Use video wizard (objective, environment, image)'}
          </button>
        </div>
      )}

      {wizardOpen && !mergeMode && (
        <div className="mb-3 space-y-3 rounded-lg border border-violet-400/30 bg-violet-500/[0.04] p-3">
          <div className="flex gap-1 border-b border-white/10 pb-2">
            {['0. Objective', '1. Instructions', '2. Environment', '3. Starting image'].map((label, idx) => (
              <button
                key={label}
                type="button"
                onClick={() => setWizardTab(idx)}
                className={`rounded-md px-2 py-1 text-[11px] font-medium transition ${
                  wizardTab === idx ? 'bg-violet-500/20 text-violet-100' : 'text-slate-400 hover:text-white'
                }`}
              >
                {label}
              </button>
            ))}
          </div>

          {wizardTab === 0 && (
            <textarea
              value={wizardObjective}
              onChange={(e) => setWizardObjective(e.target.value)}
              rows={2}
              placeholder="What should students learn? E.g.: Teach how to sign HELLO in sign language."
              className="input w-full"
            />
          )}
          {wizardTab === 1 && (
            <textarea
              value={wizardVideoDescription}
              onChange={(e) => setWizardVideoDescription(e.target.value)}
              rows={3}
              placeholder="Describe step by step what the teacher should say/do in the video."
              className="input w-full"
            />
          )}
          {wizardTab === 2 && (
            <textarea
              value={wizardEnvironment}
              onChange={(e) => setWizardEnvironment(e.target.value)}
              rows={3}
              placeholder="Describe the environment/setting (classroom, lighting, colors, people present, etc.)."
              className="input w-full"
            />
          )}
          {wizardTab === 3 && (
            <div className="space-y-2">
              <div className="flex flex-wrap gap-2">
                {(['engram', 'upload', 'ai', 'edit', 'none'] as const).map((mode) => (
                  <button
                    key={mode}
                    type="button"
                    onClick={() => handleSelectWizardImageMode(mode)}
                    className={`flex-1 min-w-[90px] rounded-lg border px-2 py-1.5 text-[11px] font-medium transition ${
                      wizardImageMode === mode ? 'border-violet-400 bg-violet-500/15 text-violet-100 font-semibold shadow-xs' : 'border-white/10 text-slate-400 hover:bg-white/[0.05]'
                    }`}
                  >
                    {mode === 'engram'
                      ? 'Engram image'
                      : mode === 'upload'
                      ? 'Upload image'
                      : mode === 'ai'
                      ? 'Generate with AI'
                      : mode === 'edit'
                      ? 'Upload + edit with AI'
                      : 'No image'}
                  </button>
                ))}
              </div>

              {wizardImageMode === 'engram' && (
                <div className="space-y-2 rounded-lg border border-violet-400/30 bg-violet-500/[0.04] p-3">
                  {lessonIllustrationId ? (
                    <>
                      <div className="flex items-center justify-between">
                        <span className="flex items-center gap-1.5 text-xs font-semibold text-emerald-300">
                          <Check className="h-3.5 w-3.5" /> Engram lesson illustration detected
                        </span>
                        <button
                          type="button"
                          onClick={() => handleSelectWizardImageMode('engram')}
                          disabled={loadingLessonImage}
                          className="text-[11px] text-violet-300 hover:underline"
                        >
                          {loadingLessonImage ? 'Loading...' : 'Reload image'}
                        </button>
                      </div>
                      <p className="text-[11px] text-slate-400">
                        The illustration shown in this engram's lesson will be used as the starting anchor image for the video.
                      </p>
                      {loadingLessonImage && (
                        <div className="flex items-center gap-2 text-xs text-violet-300 py-2">
                          <Loader2 className="h-4 w-4 animate-spin" />
                          <span>Loading engram image data...</span>
                        </div>
                      )}
                    </>
                  ) : (
                    <div className="rounded-lg border border-amber-500/30 bg-amber-500/10 p-2 text-xs text-amber-200">
                      No illustration was found in this engram's lesson. Please choose <strong>Upload image</strong> or <strong>Generate with AI</strong>.
                    </div>
                  )}
                </div>
              )}

              {wizardImageMode === 'upload' && (
                <label className="flex cursor-pointer items-center gap-1.5 rounded-lg border border-dashed border-violet-400/40 px-2.5 py-1.5 text-xs text-violet-300 hover:bg-violet-500/10">
                  <input type="file" accept="image/png,image/jpeg,image/webp" className="hidden" onChange={handleWizardImageUpload} />
                  Upload image
                </label>
              )}
              {wizardImageMode === 'ai' && (
                <div className="space-y-1.5">
                  <textarea
                    value={wizardImageDescription}
                    onChange={(e) => setWizardImageDescription(e.target.value)}
                    rows={2}
                    placeholder="Describe the starting image you want to generate."
                    className="input w-full"
                  />
                  <button
                    type="button"
                    onClick={handleWizardGenerateImage}
                    disabled={wizardGeneratingImage || !wizardImageDescription.trim()}
                    className="inline-flex items-center gap-1.5 rounded-lg bg-violet-500 px-2.5 py-1 text-xs font-semibold text-white disabled:opacity-50"
                  >
                    {wizardGeneratingImage ? <Loader2 className="h-3.5 w-3.5 animate-spin" /> : <Sparkles className="h-3.5 w-3.5" />}
                    Generate image
                  </button>
                </div>
              )}
              {wizardImageMode === 'edit' && (
                <div className="space-y-1.5">
                  <label className="flex cursor-pointer items-center gap-1.5 rounded-lg border border-dashed border-violet-400/40 px-2.5 py-1.5 text-xs text-violet-300 hover:bg-violet-500/10">
                    <input type="file" accept="image/png,image/jpeg,image/webp" className="hidden" onChange={handleWizardImageUpload} />
                    Upload image to edit
                  </label>
                  <textarea
                    value={wizardImageDescription}
                    onChange={(e) => setWizardImageDescription(e.target.value)}
                    rows={2}
                    placeholder="Describe how the uploaded image should be changed."
                    className="input w-full"
                  />
                  <button
                    type="button"
                    onClick={handleWizardGenerateImage}
                    disabled={wizardGeneratingImage || !wizardImageDescription.trim() || !wizardImage}
                    className="inline-flex items-center gap-1.5 rounded-lg bg-violet-500 px-2.5 py-1 text-xs font-semibold text-white disabled:opacity-50"
                  >
                    {wizardGeneratingImage ? <Loader2 className="h-3.5 w-3.5 animate-spin" /> : <Sparkles className="h-3.5 w-3.5" />}
                    Edit image with AI
                  </button>
                  {!wizardImage && <p className="text-[11px] text-amber-400">Upload an image or select Engram image first.</p>}
                </div>
              )}
              {wizardImage && (
                <div className="flex items-center gap-2 pt-1">
                  <img
                    src={wizardImage.previewUrl}
                    alt="Starting image"
                    onClick={() => setLightboxSrc(wizardImage.previewUrl)}
                    className="h-24 w-24 cursor-zoom-in rounded-lg object-cover hover:ring-2 hover:ring-violet-400"
                  />
                  <div className="space-y-1">
                    <span className="inline-flex items-center gap-1 rounded-full bg-violet-500/20 px-2 py-0.5 text-[10px] font-semibold text-violet-200">
                      {wizardImageMode === 'engram' ? 'Engram lesson illustration' : 'Starting image'}
                    </span>
                    <div>
                      <a
                        href={wizardImage.previewUrl}
                        download={`starting-image.${wizardImage.contentType.split('/')[1] || 'png'}`}
                        className="inline-block rounded-full border border-white/20 bg-slate-900/80 px-2.5 py-1 text-[10px] font-medium text-slate-300 hover:bg-slate-800"
                      >
                        Download
                      </a>
                    </div>
                  </div>
                </div>
              )}
            </div>
          )}

          <div className="flex items-center gap-2 border-t border-white/10 pt-2">
            <label className="flex items-center gap-1.5 text-[11px] font-medium text-slate-300">
              Max clips
              <input
                type="number"
                min={1}
                max={10}
                value={wizardMaxVideos}
                onChange={(e) => setWizardMaxVideos(Math.min(10, Math.max(1, Number(e.target.value) || 1)))}
                className="input w-14 py-1 text-center text-xs"
              />
            </label>
            <button
              type="button"
              onClick={handleWizardGeneratePrompts}
              disabled={wizardGeneratingPrompts || wizardGeneratingImage || !wizardObjective.trim() || !wizardVideoDescription.trim() || !wizardEnvironment.trim()}
              className="ml-auto inline-flex items-center gap-1.5 rounded-lg bg-violet-500 px-3 py-1.5 text-xs font-semibold text-white disabled:opacity-50"
            >
              {wizardGeneratingPrompts ? <Loader2 className="h-3.5 w-3.5 animate-spin" /> : <Video className="h-3.5 w-3.5" />}
              Generate prompt sequence
            </button>
          </div>

          {wizardError && <p className="text-xs text-red-300">{wizardError}</p>}

          {maxReached && (
            <p className="text-xs text-amber-400">
              This section already has the max 10 videos — delete one below to free a slot before creating a new clip from these inputs.
            </p>
          )}

          {wizardPrompts.length > 0 && (
            <div className="space-y-2 border-t border-white/10 pt-2">
              {wizardPrompts.map((clipPrompt, idx) => {
                const anchor = wizardChainImage ?? (wizardImageMode === 'none' ? null : wizardImage);
                const anchorPreviewUrl = anchor ? (wizardChainImage ? `data:${wizardChainImage.contentType};base64,${wizardChainImage.base64}` : wizardImage!.previewUrl) : null;
                return (
                <div key={idx} className="rounded-lg border border-white/10 bg-white/[0.03] p-2">
                  <p className="mb-1 text-[11px] font-semibold text-violet-200">Video {idx + 1} of {wizardPrompts.length}</p>
                  <textarea
                    value={clipPrompt}
                    onChange={(e) => updateWizardPrompt(idx, e.target.value)}
                    rows={4}
                    className="input w-full font-mono text-[11px]"
                  />
                  <button
                    type="button"
                    onClick={() => handleWizardCreateClip(idx)}
                    disabled={wizardGeneratingClip !== null || maxReached}
                    className="mt-1.5 inline-flex items-center gap-1.5 rounded-lg bg-violet-500 px-2.5 py-1 text-xs font-semibold text-white disabled:opacity-50"
                  >
                    {wizardGeneratingClip === idx ? <Loader2 className="h-3.5 w-3.5 animate-spin" /> : <Video className="h-3.5 w-3.5" />}
                    Create video
                  </button>
                  <p className="mt-1 flex items-center gap-1.5 text-[10px] text-slate-400">
                    Anchor image for this clip:{' '}
                    {anchor ? (
                      <>
                        <img
                          src={anchorPreviewUrl!}
                          alt="Anchor"
                          onClick={() => setLightboxSrc(anchorPreviewUrl!)}
                          className="h-10 w-10 cursor-zoom-in rounded object-cover hover:ring-2 hover:ring-violet-400"
                        />
                        {wizardChainImage ? 'previous clip\'s last frame (click to zoom in and verify)' : 'your uploaded/generated starting image (click to zoom in)'}
                      </>
                    ) : (
                      <span className="text-amber-400">none — Veo will invent its own scene from the text prompt alone</span>
                    )}
                  </p>
                  {idx > 0 && wizardActiveClip < idx && (
                    <p className="mt-1 text-[10px] text-slate-500">
                      Tip: for the best visual continuity, create clip {wizardActiveClip + 1} first — this one will otherwise start from the wizard's own starting image instead of the previous clip's last frame.
                    </p>
                  )}
                </div>
                );
              })}
            </div>
          )}
        </div>
      )}

      {maxReached ? (
        <p className="text-xs text-slate-500">{t('structuredLearningCourse.videoMaxReached')}</p>
      ) : (
        <>
          <textarea
            value={prompt}
            onChange={(e) => setPrompt(e.target.value)}
            rows={2}
            placeholder={t('structuredLearningCourse.videoPromptPlaceholder')}
            className="input w-full"
            disabled={submitting || runStatus?.Stage === 'Running'}
          />
          <div className="mt-2 flex items-center gap-2">
            {referenceImage ? (
              <div className="relative">
                <img
                  src={referenceImage.previewUrl}
                  alt="Imagen de referencia"
                  onClick={() => setLightboxSrc(referenceImage.previewUrl)}
                  className="h-12 w-12 cursor-zoom-in rounded-lg object-cover hover:ring-2 hover:ring-violet-400"
                />
                <button
                  type="button"
                  onClick={() => setReferenceImage(null)}
                  disabled={submitting || runStatus?.Stage === 'Running'}
                  className="absolute -right-1.5 -top-1.5 rounded-full border border-white/20 bg-slate-900 p-0.5 text-white shadow-lg hover:bg-red-600 disabled:opacity-50"
                  aria-label="Quitar imagen de referencia"
                >
                  <Trash2 className="h-2.5 w-2.5" />
                </button>
              </div>
            ) : (
              <div className="flex flex-wrap items-center gap-2">
                {lessonIllustrationId && (
                  <button
                    type="button"
                    onClick={handleUseLessonImageAsReference}
                    disabled={submitting || runStatus?.Stage === 'Running' || loadingLessonImage}
                    className="flex items-center gap-1.5 rounded-lg border border-violet-400/40 bg-violet-500/10 px-2.5 py-1.5 text-xs font-semibold text-violet-200 hover:bg-violet-500/20 disabled:opacity-50"
                  >
                    {loadingLessonImage ? <Loader2 className="h-3.5 w-3.5 animate-spin" /> : <Image className="h-3.5 w-3.5" />}
                    Use engram image
                  </button>
                )}
                <label className="flex cursor-pointer items-center gap-1.5 rounded-lg border border-dashed border-violet-400/40 px-2.5 py-1.5 text-xs text-violet-300 hover:bg-violet-500/10">
                  <input
                    type="file"
                    accept="image/png,image/jpeg,image/webp"
                    className="hidden"
                    onChange={handleReferenceImageChange}
                    disabled={submitting || runStatus?.Stage === 'Running'}
                  />
                  {t('structuredLearningCourse.videoUploadImage')}
                </label>
              </div>
            )}
          </div>
          {error && <p className="mt-1.5 text-xs text-red-300">{error}</p>}
          {runStatus?.Stage === 'Running' && (
            <p className="mt-1.5 flex items-center gap-1 text-xs text-violet-300"><Loader2 className="h-3 w-3 animate-spin" /> {t('structuredLearningCourse.videoGenerating')}</p>
          )}
          {runStatus?.Stage === 'Failed' && <p className="mt-1.5 text-xs text-red-300">{runStatus.ErrorMessage}</p>}
          {runStatus?.Stage === 'Completed' && <p className="mt-1.5 flex items-center gap-1 text-xs text-emerald-300"><Check className="h-3 w-3" /> {t('structuredLearningCourse.videoGenerated')}</p>}
          <button
            type="button"
            onClick={handleGenerate}
            disabled={submitting || !prompt.trim() || runStatus?.Stage === 'Running'}
            className="mt-2 inline-flex items-center gap-1.5 rounded-lg bg-violet-500 px-3 py-1.5 text-xs font-semibold text-white disabled:opacity-50"
          >
            {submitting || runStatus?.Stage === 'Running' ? <Loader2 className="h-3.5 w-3.5 animate-spin" /> : <Video className="h-3.5 w-3.5" />}
            {t('structuredLearningCourse.videoGenerateButton')}
          </button>
        </>
      )}

      {lightboxSrc && (
        <div
          className="fixed inset-0 z-50 flex items-center justify-center bg-black/80 p-6"
          onClick={() => setLightboxSrc(null)}
        >
          <img src={lightboxSrc} alt="Enlarged preview" className="max-h-full max-w-full rounded-lg object-contain" />
          <a
            href={lightboxSrc}
            download="image.png"
            onClick={(e) => e.stopPropagation()}
            className="absolute right-14 top-4 rounded-full border border-white/20 bg-slate-900 px-3 py-1.5 text-xs font-medium text-white hover:bg-slate-800"
          >
            Download
          </a>
          <button
            type="button"
            onClick={() => setLightboxSrc(null)}
            className="absolute right-4 top-4 rounded-full border border-white/20 bg-slate-900 p-1.5 text-white hover:bg-red-600"
            aria-label="Close"
          >
            <X className="h-4 w-4" />
          </button>
        </div>
      )}

      {promptModalVideo && (
        <div
          className="fixed inset-0 z-50 flex items-center justify-center bg-black/80 p-6"
          onClick={() => setPromptModalVideo(null)}
        >
          <div
            className="max-h-[80vh] w-full max-w-xl overflow-auto rounded-lg border border-white/10 bg-slate-900 p-4"
            onClick={(e) => e.stopPropagation()}
          >
            <div className="mb-2 flex items-center justify-between">
              <p className="text-sm font-semibold text-violet-200">Prompt used for this video</p>
              <button type="button" onClick={() => setPromptModalVideo(null)} className="rounded-full p-1 text-slate-400 hover:bg-white/10 hover:text-white" aria-label="Close">
                <X className="h-4 w-4" />
              </button>
            </div>
            <pre className="whitespace-pre-wrap font-mono text-xs text-slate-300">{promptModalVideo.Prompt || '(no prompt recorded for this video)'}</pre>
          </div>
        </div>
      )}
    </div>
  );
}

/** Deep Dive card editor (2026-08-10) — Edit mode's static, editable card
 * list, replacing the interactive quiz. Mirrors PreviewNodeBlueprintView's
 * Deep Dive card editing (Pencil/Trash icons + inline edit/confirm boxes +
 * "+ Add Card"), backed by StructuredLearningExampleCardEditorAgent. */
function DeepDiveCardsEditor({
  sectionId,
  step,
  onUpdated,
}: {
  sectionId: string;
  step: StructuredLearningStepDetail;
  onUpdated: (updated: StructuredLearningStepDetail) => void;
}) {
  const { t } = useTranslation();
  let cards: DeepDiveCard[] = [];
  try {
    cards = step.StepDataJson ? (JSON.parse(step.StepDataJson) as DeepDiveCard[]) : [];
  } catch {
    cards = [];
  }

  const [editingIndex, setEditingIndex] = useState<number | null>(null);
  const [deletingIndex, setDeletingIndex] = useState<number | null>(null);
  const [adding, setAdding] = useState(false);
  const [instruction, setInstruction] = useState('');
  const [submitting, setSubmitting] = useState(false);
  const [error, setError] = useState<string | null>(null);

  function resetForms() {
    setEditingIndex(null);
    setDeletingIndex(null);
    setAdding(false);
    setInstruction('');
    setError(null);
  }

  async function handleEditCard(index: number) {
    if (!instruction.trim()) return;
    setSubmitting(true);
    setError(null);
    try {
      const updated = await editStructuredLearningDeepDiveCard(sectionId, index, instruction.trim());
      onUpdated(updated);
      resetForms();
    } catch (err) {
      setError(err instanceof Error ? err.message : String(err));
    } finally {
      setSubmitting(false);
    }
  }

  async function handleAddCard() {
    if (!instruction.trim()) return;
    setSubmitting(true);
    setError(null);
    try {
      const updated = await addStructuredLearningDeepDiveCard(sectionId, instruction.trim());
      onUpdated(updated);
      resetForms();
    } catch (err) {
      setError(err instanceof Error ? err.message : String(err));
    } finally {
      setSubmitting(false);
    }
  }

  async function handleDeleteCard(index: number) {
    setSubmitting(true);
    setError(null);
    try {
      const updated = await deleteStructuredLearningDeepDiveCard(sectionId, index);
      onUpdated(updated);
      resetForms();
    } catch (err) {
      setError(err instanceof Error ? err.message : String(err));
    } finally {
      setSubmitting(false);
    }
  }

  return (
    <div className="mt-3 space-y-3">
      {cards.map((card, index) => (
        <div key={index} className="overflow-hidden rounded-xl border border-white/10 bg-white/[0.02]">
          {card.IllustrationIds && card.IllustrationIds.length > 0 ? (
            <div className="grid grid-cols-2 gap-1 p-1">
              {card.IllustrationIds.map((id, i) => (
                <ZoomableIllustration key={id} illustrationId={id} alt={`${card.Title} — step ${i + 1}`} className="h-28 w-full rounded-lg bg-slate-950/50 object-contain object-center" />
              ))}
            </div>
          ) : card.IllustrationId ? (
            <ZoomableIllustration illustrationId={card.IllustrationId} alt={card.Title} className="h-56 w-full rounded-t-xl bg-slate-950/50 object-contain object-center" />
          ) : card.Emoji ? (
            <div className="flex h-24 w-full items-center justify-center bg-white/[0.03] text-4xl">{card.Emoji}</div>
          ) : null}
          <div className="p-3">
            <div className="flex items-start justify-between gap-2">
              <div>
                <div className="text-sm font-semibold text-white">{card.Title}</div>
                <p className="mt-1 whitespace-pre-wrap text-sm text-slate-300">{card.Text}</p>
              </div>
              <div className="flex flex-none gap-1">
                <button
                  type="button"
                  onClick={() => {
                    resetForms();
                    setEditingIndex(index);
                  }}
                  className="rounded-lg border border-white/10 bg-white/[0.03] p-1.5 text-slate-300 hover:bg-white/[0.08]"
                >
                  <Pencil className="h-3.5 w-3.5" />
                </button>
                <button
                  type="button"
                  onClick={() => {
                    resetForms();
                    setDeletingIndex(index);
                  }}
                  className="rounded-lg border border-red-400/20 bg-red-500/[0.05] p-1.5 text-red-300 hover:bg-red-500/10"
                >
                  <Trash2 className="h-3.5 w-3.5" />
                </button>
              </div>
            </div>

            {editingIndex === index && (
              <div className="mt-3 rounded-lg border border-sky-400/20 bg-sky-500/[0.04] p-2.5">
                <p className="mb-1.5 text-xs font-semibold text-sky-300">{t('structuredLearningCourse.editThisCardLabel')}</p>
                <textarea value={instruction} onChange={(e) => setInstruction(e.target.value)} rows={2} className="input w-full" />
                {error && <p className="mt-1.5 text-xs text-red-300">{error}</p>}
                <div className="mt-2 flex gap-2">
                  <button
                    type="button"
                    onClick={() => handleEditCard(index)}
                    disabled={submitting || !instruction.trim()}
                    className="inline-flex items-center gap-1.5 rounded-lg bg-sky-500 px-3 py-1.5 text-xs font-semibold text-white disabled:opacity-50"
                  >
                    {submitting ? <Loader2 className="h-3.5 w-3.5 animate-spin" /> : <Check className="h-3.5 w-3.5" />}
                    {t('structuredLearningCourse.editApply')}
                  </button>
                  <button type="button" onClick={resetForms} className="rounded-lg border border-white/10 px-3 py-1.5 text-xs text-slate-300 hover:bg-white/[0.06]">
                    {t('structuredLearningCourse.editCancel')}
                  </button>
                </div>
              </div>
            )}

            {deletingIndex === index && (
              <div className="mt-3 rounded-lg border border-red-400/30 bg-red-500/[0.06] p-2.5">
                <p className="text-xs text-red-200">{t('structuredLearningCourse.deleteCardConfirm')}</p>
                <div className="mt-2 flex gap-2">
                  <button
                    type="button"
                    onClick={() => handleDeleteCard(index)}
                    disabled={submitting}
                    className="inline-flex items-center gap-1.5 rounded-lg bg-red-500 px-3 py-1.5 text-xs font-semibold text-white disabled:opacity-50"
                  >
                    {submitting ? <Loader2 className="h-3.5 w-3.5 animate-spin" /> : <Trash2 className="h-3.5 w-3.5" />}
                    {t('structuredLearningCourse.deleteCardButton')}
                  </button>
                  <button type="button" onClick={resetForms} className="rounded-lg border border-white/10 px-3 py-1.5 text-xs text-slate-300 hover:bg-white/[0.06]">
                    {t('structuredLearningCourse.editCancel')}
                  </button>
                </div>
              </div>
            )}
          </div>
        </div>
      ))}

      {adding ? (
        <div className="rounded-xl border border-sky-400/20 bg-sky-500/[0.04] p-3">
          <p className="mb-1.5 text-xs font-semibold text-sky-300">{t('structuredLearningCourse.addCardLabel')}</p>
          <textarea value={instruction} onChange={(e) => setInstruction(e.target.value)} rows={2} className="input w-full" />
          {error && <p className="mt-1.5 text-xs text-red-300">{error}</p>}
          <div className="mt-2 flex gap-2">
            <button
              type="button"
              onClick={handleAddCard}
              disabled={submitting || !instruction.trim()}
              className="inline-flex items-center gap-1.5 rounded-lg bg-sky-500 px-3 py-1.5 text-xs font-semibold text-white disabled:opacity-50"
            >
              {submitting ? <Loader2 className="h-3.5 w-3.5 animate-spin" /> : <Plus className="h-3.5 w-3.5" />}
              {t('structuredLearningCourse.addCardButton')}
            </button>
            <button type="button" onClick={resetForms} className="rounded-lg border border-white/10 px-3 py-1.5 text-xs text-slate-300 hover:bg-white/[0.06]">
              {t('structuredLearningCourse.editCancel')}
            </button>
          </div>
        </div>
      ) : (
        <button
          type="button"
          onClick={() => {
            resetForms();
            setAdding(true);
          }}
          className="inline-flex items-center gap-1.5 rounded-xl border border-white/10 bg-white/[0.03] px-3 py-2 text-xs font-medium text-slate-200 hover:bg-white/[0.06]"
        >
          <Plus className="h-3.5 w-3.5" /> {t('structuredLearningCourse.addCardLabel')}
        </button>
      )}
    </div>
  );
}


interface DeepDiveCard {
  Title: string;
  Text: string;
  Emoji?: string | null;
  IllustrationId?: string | null;
  /** Ordered step-by-step illustrations (e.g. a math derivation) — when
   * present, shown instead of the single IllustrationId as a sequence. */
  IllustrationIds?: string[] | null;
}

/** Shape of one entry in Teaching step's StepDataJson "Cards" array — mirrors
 * HumanOS.Models.Capabilities.Studio.EngramCard 1:1 (2026-10-08). */
interface EngramCardData {
  Id: string;
  Title: string;
  Type: string;
  Sound?: string | null;
  Verb?: string | null;
  ImagePrompt?: string | null;
  IllustrationId?: string | null;
  AudioStoragePath?: string | null;
  ProfessorLine?: string | null;
  Explanation?: string | null;
  Example?: string | null;
  RecognitionCue?: string | null;
  RecognitionCueAudioStoragePath?: string | null;
  SoundEffectLabel?: string | null;
  SoundEffectStoragePath?: string | null;
  Facts: string[];
  Question?: string | null;
  Children?: string[] | null;
  SourceEntityId?: string | null;
  SourceKnowledgeFactIds: string[];
  IsComposedExample?: boolean;
  PatternSourceFactId?: string | null;
}

/** YoungLearner-only "Aprende" sequential Engram Card player (2026-10-08) —
 * each card is one atomic concept (e.g. "Perro"), auto-played and LOCKED in
 * order: the student cannot open the next card until the current one's audio
 * finishes (same gating pattern as SyncedLectureScenePlayer, just one concept
 * card at a time instead of one narration beat). Renders a different
 * "Experiencia" layout depending on the card's Type (Concept/Grouping/Skill/
 * SocialSkill/Story/Vocabulary) — see EngramCardExperience below. */
function EngramCardSequencePlayer({
  sectionId,
  cards,
  language,
  isAudioFinished,
  onAllCardsFinished,
  onContinue,
  continueLabel,
}: {
  sectionId?: string;
  cards: EngramCardData[];
  language?: 'es' | 'en';
  isAudioFinished: boolean;
  onAllCardsFinished: () => void;
  onContinue: () => void;
  continueLabel: string;
}) {
  const { t } = useTranslation();
  const [cardIndex, setCardIndex] = useState(0);
  const [unlockedUpTo, setUnlockedUpTo] = useState(0);
  // Grouping card's tap-to-select game (2026-10-08) — the card's own intro
  // audio ("Vamos a jugar...") must finish BEFORE the game appears; reset
  // whenever the student navigates to a different card.
  const [groupingIntroDone, setGroupingIntroDone] = useState(false);
  const [groupingSolved, setGroupingSolved] = useState(false);
  // Sequential narration -> real sound effect playback (2026-10-09) — these
  // are two SEPARATE audio files (never byte-concatenated server-side, since
  // Azure Speech TTS and ElevenLabs encode with different MPEG parameters
  // and naive concatenation silently failed to decode past the first
  // segment). Reset whenever the student navigates to a different card.
  const [narrationDone, setNarrationDone] = useState(false);
  const card = cards[cardIndex];
  const isLastCard = cardIndex === cards.length - 1;
  const isCurrentCardUnlocked = cardIndex <= unlockedUpTo;
  const isGroupingGame = card?.Type === 'Grouping' && (card.Children?.length ?? 0) >= 2;

  useEffect(() => {
    setGroupingIntroDone(false);
    setGroupingSolved(false);
    setNarrationDone(false);
  }, [cardIndex]);

  const audioUrl = card?.AudioStoragePath
    ? `http://localhost:7071/api/studio/structured-learning/sections/${sectionId}/audio?card=${cardIndex}&v=${encodeURIComponent(card.AudioStoragePath)}`
    : null;
  const soundEffectUrl = card?.SoundEffectStoragePath
    ? `http://localhost:7071/api/studio/structured-learning/sections/${sectionId}/audio?card=${cardIndex}&variant=sfx&v=${encodeURIComponent(card.SoundEffectStoragePath)}`
    : null;

  function goNext() {
    setUnlockedUpTo((prev) => Math.max(prev, cardIndex + 1));
    if (cardIndex < cards.length - 1) {
      setCardIndex((i) => i + 1);
    } else {
      onAllCardsFinished();
    }
  }

  function goPrevious() {
    if (cardIndex > 0) setCardIndex((i) => i - 1);
  }

  function goToCard(index: number) {
    if (index <= unlockedUpTo) setCardIndex(index);
  }

  if (!card) return null;

  return (
    <div className="flex flex-col gap-3 rounded-2xl border border-emerald-500/30 bg-emerald-500/10 p-4">
      <div className="flex items-center justify-between">
        <div className="flex items-center gap-2">
          <Volume2 className="h-4 w-4 text-emerald-400" />
          <span className="text-sm font-semibold text-emerald-300">{card.Title}</span>
          {card.IsComposedExample && (
            <span
              title="Ejemplo compuesto por IA a partir de un patrón aprobado — aún no es un Fact de Studio."
              className="rounded-full border border-amber-400/40 bg-amber-400/10 px-1.5 py-0.5 text-[10px] font-medium text-amber-300"
            >
              Ejemplo IA
            </span>
          )}
        </div>
        <span className="rounded-full bg-emerald-500/20 border border-emerald-500/40 px-2.5 py-0.5 text-[11px] font-medium text-emerald-300">
          {cardIndex + 1} / {cards.length}
        </span>
      </div>

      {/* Card dots — only cards already unlocked (audio finished) are clickable,
          same "cannot skip ahead" rule SyncedLectureScenePlayer enforces via
          onContinue's isAudioFinished gate, but per-card here instead of
          whole-step. */}
      <div className="flex items-center gap-1.5">
        {cards.map((c, i) => (
          <button
            key={c.Id}
            type="button"
            onClick={() => goToCard(i)}
            disabled={i > unlockedUpTo}
            className={`h-1.5 flex-1 rounded-full transition-colors ${
              i === cardIndex
                ? 'bg-emerald-400'
                : i <= unlockedUpTo
                  ? 'bg-emerald-500/40 hover:bg-emerald-500/60 cursor-pointer'
                  : 'bg-slate-700 cursor-not-allowed'
            }`}
            aria-label={`${c.Title} (${i + 1}/${cards.length})`}
          />
        ))}
      </div>

      {card.IllustrationId && (
        <ZoomableIllustration
          illustrationId={card.IllustrationId}
          alt=""
          className="h-72 w-full rounded-xl bg-slate-950/50 object-contain object-center"
        />
      )}

      <EngramCardExperience card={card} />

      {audioUrl ? (
        <>
          <audio
            key={audioUrl}
            controls
            autoPlay
            className="w-full h-10 rounded-lg accent-emerald-500"
            src={audioUrl}
            onEnded={() => {
              if (soundEffectUrl) {
                // Real sound effect still to play (2026-10-09) — a SEPARATE
                // audio element/file, never appended to this one (see
                // soundEffectUrl's comment above for why).
                setNarrationDone(true);
              } else if (isGroupingGame) {
                setGroupingIntroDone(true);
              } else {
                goNext();
              }
            }}
          >
            Your browser does not support audio playback.
          </audio>
          {soundEffectUrl && narrationDone && (
            <audio
              key={soundEffectUrl}
              controls
              autoPlay
              className="w-full h-10 rounded-lg accent-amber-500"
              src={soundEffectUrl}
              onEnded={isGroupingGame ? () => setGroupingIntroDone(true) : goNext}
            >
              Your browser does not support audio playback.
            </audio>
          )}
        </>
      ) : (
        // No audio for this card (synthesis failed/not configured) — never
        // block the student forever: unlock the next card immediately,
        // except for a Grouping game, which still needs to show its tap
        // interaction regardless of whether the intro audio played.
        isGroupingGame
          ? (isCurrentCardUnlocked || <AutoUnlockOnMount onUnlock={() => setGroupingIntroDone(true)} />)
          : (isCurrentCardUnlocked || <AutoUnlockOnMount onUnlock={goNext} />)
      )}

      {isGroupingGame && groupingIntroDone && (
        <EngramGroupingGame
          groupingCard={card}
          allCards={cards}
          sectionId={sectionId}
          language={language}
          onSolved={() => {
            setGroupingSolved(true);
            goNext();
          }}
        />
      )}

      <div className="flex items-center justify-between pt-1 text-xs text-slate-400 border-t border-emerald-500/20">
        <div className="flex items-center gap-3">
          <button
            type="button"
            onClick={goPrevious}
            disabled={cardIndex === 0}
            className="text-slate-400 hover:text-white disabled:opacity-30 disabled:cursor-not-allowed"
          >
            ← {t('common.back') || 'Back'}
          </button>
          <button
            type="button"
            onClick={goNext}
            disabled={!audioUrl || (isGroupingGame && !groupingSolved)}
            className="text-slate-400 hover:text-white disabled:opacity-30 disabled:cursor-not-allowed"
          >
            {isLastCard ? (t('common.finish') || 'Finish') : (t('common.continue') || 'Next')} →
          </button>
        </div>

        {isAudioFinished ? (
          <button
            type="button"
            onClick={onContinue}
            className="inline-flex items-center gap-1 font-semibold text-emerald-300 hover:text-emerald-200 cursor-pointer transition-colors"
          >
            <span>{continueLabel}</span>
            <ArrowRight className="h-3.5 w-3.5" />
          </button>
        ) : (
          <span className="text-amber-300/90 flex items-center gap-1">
            <Lock className="h-3.5 w-3.5" /> {t('structuredLearningCourse.teachingAudioMustListenMsg')}
          </span>
        )}
      </div>
    </div>
  );
}

/** Fires onUnlock once, right after mount — used only as a fallback so a
 * card with no audio (synthesis failed) never permanently blocks the
 * student from advancing. */
function AutoUnlockOnMount({ onUnlock }: { onUnlock: () => void }) {
  useEffect(() => {
    onUnlock();
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);
  return null;
}

/** Flying-stars reward animation (2026-10-08) — mounted only when the
 * student gets a Grouping game round correct, auto-removes itself after
 * the burst finishes. Purely decorative/pointer-events-none so it never
 * blocks the "✅ Correcto" feedback or the (now-disabled) option buttons
 * underneath it. */
function CelebrationStars() {
  const stars = useMemo(
    () =>
      Array.from({ length: 10 }, (_, i) => {
        const angle = (i / 10) * Math.PI * 2 + Math.random() * 0.4;
        const distance = 60 + Math.random() * 70;
        return {
          id: i,
          tx: Math.cos(angle) * distance,
          ty: Math.sin(angle) * distance - 20,
          delay: Math.random() * 150,
          size: 14 + Math.random() * 14,
        };
      }),
    [],
  );

  return (
    <div className="pointer-events-none absolute inset-0 z-20 flex items-center justify-center overflow-visible">
      <style>{`
        @keyframes engramStarBurst {
          0% { opacity: 1; transform: translate(0, 0) scale(0.5) rotate(0deg); }
          100% { opacity: 0; transform: translate(var(--tx), var(--ty)) scale(1.3) rotate(180deg); }
        }
      `}</style>
      {stars.map((star) => (
        <Star
          key={star.id}
          className="absolute fill-amber-300 text-amber-300"
          style={{
            width: star.size,
            height: star.size,
            // @ts-expect-error -- custom properties consumed by the engramStarBurst keyframes above
            '--tx': `${star.tx}px`,
            '--ty': `${star.ty}px`,
            animation: `engramStarBurst 900ms ease-out ${star.delay}ms forwards`,
          }}
        />
      ))}
    </div>
  );
}

/** Grouping card's interactive tap-to-select recognition game (2026-10-08) —
 * domain-agnostic: plays ONE referenced Concept card's RecognitionCue audio
 * at random, then shows EVERY referenced card again, FULL-SIZE (reusing
 * their already-generated illustrations — zero extra image cost), as
 * tappable options. The student physically taps the one they think matches;
 * wrong taps get gentle "try again" feedback with unlimited retries (no
 * punitive attempt cap, same forgiving philosophy as DeepDiveLoopGate);
 * correct tap calls onSolved() once. */
function EngramGroupingGame({
  groupingCard,
  allCards,
  sectionId,
  language,
  onSolved,
}: {
  groupingCard: EngramCardData;
  allCards: EngramCardData[];
  sectionId?: string;
  language?: 'es' | 'en';
  onSolved: () => void;
}) {
  const { t } = useTranslation();
  const options = useMemo(
    () => (groupingCard.Children ?? [])
      .map((id) => allCards.find((c) => c.Id === id))
      .filter((c): c is EngramCardData => Boolean(c)),
    [groupingCard.Children, allCards],
  );
  const playableOptions = useMemo(
    () => options.filter((c) => Boolean(c.SoundEffectStoragePath || c.RecognitionCueAudioStoragePath)),
    [options],
  );

  // Pick the round's target once per Grouping card instance (stable across
  // re-renders of this same card) — never re-pick on every render, or a
  // wrong-answer re-render would silently change the correct answer.
  const [targetId] = useState<string | null>(() =>
    playableOptions.length > 0
      ? playableOptions[Math.floor(Math.random() * playableOptions.length)].Id
      : null,
  );
  const [selectedId, setSelectedId] = useState<string | null>(null);
  const [isCorrect, setIsCorrect] = useState(false);
  // Profe's spoken reaction per tap (2026-10-08) — "step 1" (text+TTS) of
  // the eventual live voice agent; see
  // StructuredLearningEngramCardGameReactionAgent. Null while loading or
  // before any tap.
  const [reactionAudioUrl, setReactionAudioUrl] = useState<string | null>(null);
  const [isReactionLoading, setIsReactionLoading] = useState(false);

  const targetCard = options.find((c) => c.Id === targetId);
  const targetIndex = targetCard ? allCards.findIndex((c) => c.Id === targetCard.Id) : -1;
  // Prefer the REAL recorded sound effect (2026-10-09 — "¿qué sonido escuchaste?"
  // should play the actual bell/cow/train, not a spoken clue describing it) —
  // fall back to the spoken RecognitionCue only for cards with no real sound
  // effect (e.g. a color/shape concept with no inherent sound).
  const cueAudioUrl = targetCard && targetIndex >= 0
    ? targetCard.SoundEffectStoragePath
      ? `http://localhost:7071/api/studio/structured-learning/sections/${sectionId}/audio?card=${targetIndex}&variant=sfx&v=${encodeURIComponent(targetCard.SoundEffectStoragePath)}`
      : targetCard.RecognitionCueAudioStoragePath
        ? `http://localhost:7071/api/studio/structured-learning/sections/${sectionId}/audio?card=${targetIndex}&variant=cue&v=${encodeURIComponent(targetCard.RecognitionCueAudioStoragePath)}`
        : null
    : null;

  // Revoke the previous reaction audio's object URL whenever it changes/unmounts
  // — these are generated client-side blobs, never uploaded to Data Lake.
  useEffect(() => () => {
    if (reactionAudioUrl) URL.revokeObjectURL(reactionAudioUrl);
  }, [reactionAudioUrl]);

  async function handleTap(optionId: string) {
    if (isCorrect || isReactionLoading || !targetCard) return; // already solved or mid-reaction, ignore
    setSelectedId(optionId);
    const tappedCard = options.find((c) => c.Id === optionId);
    const tappedIsCorrect = optionId === targetId;

    setIsReactionLoading(true);
    try {
      const response = await fetch('http://localhost:7071/api/studio/structured-learning/engram-cards/grouping-reaction', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({
          CorrectTitle: targetCard.Title,
          CorrectCue: targetCard.RecognitionCue ?? null,
          TappedTitle: tappedCard?.Title ?? optionId,
          IsCorrect: tappedIsCorrect,
          Language: language ?? 'es',
        }),
      });
      if (response.ok) {
        const blob = await response.blob();
        setReactionAudioUrl(URL.createObjectURL(blob));
      }
    } catch {
      // Best-effort — a failed reaction call must never block the game; the
      // visual red/green feedback below still works without audio.
    } finally {
      setIsReactionLoading(false);
    }

    if (tappedIsCorrect) {
      setIsCorrect(true);
      onSolved();
    }
  }

  if (!targetCard || options.length < 2) return null;

  return (
    <div className="relative flex flex-col gap-3 rounded-xl border border-sky-500/30 bg-sky-500/10 p-3">
      {isCorrect && <CelebrationStars />}

      {isReactionLoading && (
        <div className="absolute inset-0 z-10 flex flex-col items-center justify-center gap-2 rounded-xl bg-slate-950/80 backdrop-blur-sm">
          <div className="relative flex h-12 w-12 items-center justify-center rounded-full bg-emerald-500/20 border border-emerald-400/40">
            <Bot className="h-6 w-6 text-emerald-300" />
            <Loader2 className="absolute -right-1 -top-1 h-5 w-5 animate-spin text-emerald-300" />
          </div>
          <p className="text-xs font-semibold text-emerald-200">
            {t('structuredLearningCourse.engramGroupingGameThinking') || 'Profe está pensando...'}
          </p>
        </div>
      )}

      {cueAudioUrl && (
        <audio key={cueAudioUrl} controls autoPlay className="w-full h-9 rounded-lg accent-sky-500" src={cueAudioUrl}>
          Your browser does not support audio playback.
        </audio>
      )}

      <p className="text-xs font-medium text-sky-200">
        {t('structuredLearningCourse.engramGroupingGamePrompt') || 'Toca la imagen correcta:'}
      </p>

      <div className="grid grid-cols-2 gap-3 sm:grid-cols-3">
        {options.map((option) => {
          const isSelectedWrong = selectedId === option.Id && option.Id !== targetId;
          const isSelectedRight = isCorrect && option.Id === targetId;
          return (
            <button
              key={option.Id}
              type="button"
              onClick={() => handleTap(option.Id)}
              disabled={isCorrect || isReactionLoading}
              className={`flex flex-col items-center gap-1.5 rounded-xl border-2 p-2 transition-colors ${
                isSelectedRight
                  ? 'border-emerald-400 bg-emerald-500/20'
                  : isSelectedWrong
                    ? 'border-rose-400 bg-rose-500/20'
                    : 'border-white/10 bg-white/[0.04] hover:border-sky-400/50 hover:bg-sky-500/10'
              } ${isCorrect || isReactionLoading ? 'cursor-default' : 'cursor-pointer'}`}
            >
              {option.IllustrationId && (
                <img
                  src={apiImageUrl(`/illustrations/structured-learning/${option.IllustrationId}/image`)}
                  alt={option.Title}
                  className="h-24 w-full rounded-lg bg-slate-950/50 object-contain object-center pointer-events-none"
                />
              )}
              <span className="text-xs font-medium text-slate-200">{option.Title}</span>
            </button>
          );
        })}
      </div>

      {reactionAudioUrl && (
        <audio key={reactionAudioUrl} autoPlay src={reactionAudioUrl} className="w-full h-9 rounded-lg accent-sky-500" controls>
          Your browser does not support audio playback.
        </audio>
      )}

      {selectedId && !isCorrect && !isReactionLoading && (
        <p className="text-xs font-semibold text-rose-300">
          {t('structuredLearningCourse.engramGroupingGameRetry') || 'Intenta de nuevo. ¡Tú puedes!'}
        </p>
      )}
      {isCorrect && (
        <p className="text-xs font-semibold text-emerald-300">
          {t('structuredLearningCourse.engramGroupingGameCorrect') || '¡Correcto! Muy bien.'}
        </p>
      )}
    </div>
  );
}

/** Renders the "Experiencia" body for one Engram Card, shaped by its Type —
 * same six types EngramCard's backend model documents (Concept/Grouping/
 * Skill/SocialSkill/Story/Vocabulary). Purely presentational — no state. */
function EngramCardExperience({ card }: { card: EngramCardData }) {
  const { t } = useTranslation();

  return (
    <div className="flex flex-col gap-2 rounded-xl bg-slate-950/40 p-3">
      {card.Sound && (
        <p className="text-sm text-slate-200">
          🔊 {t('structuredLearningCourse.engramCardSoundLabel') || 'Sonido'}: <span className="font-bold">{card.Sound}</span>
          {card.Verb && <span className="text-slate-400"> &middot; {card.Verb}</span>}
        </p>
      )}

      {card.Explanation && card.Example ? (
        <div className="flex flex-col gap-1.5">
          <p className="text-sm italic text-emerald-200">
            💡 {t('structuredLearningCourse.engramCardExplanationLabel') || 'Explicación'}: &ldquo;{card.Explanation}&rdquo;
          </p>
          <p className="text-sm italic text-sky-200">
            ✅ {t('structuredLearningCourse.engramCardExampleLabel') || 'Ejemplo'}: &ldquo;{card.Example}&rdquo;
          </p>
        </div>
      ) : (
        card.ProfessorLine && (
          <p className="text-sm italic text-emerald-200">🎤 {t('structuredLearningCourse.engramCardProfessorLabel') || 'Profe'}: &ldquo;{card.ProfessorLine}&rdquo;</p>
        )
      )}

      {card.Facts.length > 0 && (
        <ul className="list-disc space-y-0.5 pl-5 text-sm text-slate-300">
          {card.Facts.map((fact, i) => (
            <li key={i}>{fact}</li>
          ))}
        </ul>
      )}

      {/* Grouping cards' Children render as the REAL tap-to-select game
          (EngramGroupingGame, rendered by EngramCardSequencePlayer once this
          card's intro audio finishes) — never a static, non-interactive list
          here, which would just repeat the same Ids with nothing to do. */}

      {card.Question && (
        <p className="pt-1 text-sm font-semibold text-amber-200">❓ {card.Question}</p>
      )}
    </div>
  );
}

/** Professional, app-styled confirmation dialog (2026-11-07) — replaces raw
 * browser window.confirm()/alert() popups (which look out of place and
 * can't be styled) for destructive edit-mode actions like deleting a
 * source frame or a lecture scene. */
function ConfirmDialog({
  open,
  title,
  message,
  confirmLabel,
  cancelLabel,
  onConfirm,
  onCancel,
}: {
  open: boolean;
  title: string;
  message: string;
  confirmLabel: string;
  cancelLabel: string;
  onConfirm: () => void;
  onCancel: () => void;
}) {
  if (!open) return null;
  return (
    <div
      className="fixed inset-0 z-[80] flex items-center justify-center bg-black/70 p-4 backdrop-blur-sm"
      role="dialog"
      aria-modal="true"
      aria-label={title}
      onClick={onCancel}
    >
      <div
        className="w-full max-w-sm rounded-2xl border border-red-500/30 bg-slate-900 p-5 shadow-2xl"
        onClick={(e) => e.stopPropagation()}
      >
        <div className="flex items-start gap-3">
          <div className="flex h-9 w-9 flex-none items-center justify-center rounded-full bg-red-500/15 text-red-400">
            <AlertTriangle className="h-5 w-5" />
          </div>
          <div className="min-w-0">
            <p className="text-sm font-semibold text-white">{title}</p>
            <p className="mt-1 text-xs leading-relaxed text-slate-400">{message}</p>
          </div>
        </div>
        <div className="mt-5 flex justify-end gap-2">
          <button
            type="button"
            onClick={onCancel}
            className="rounded-lg border border-white/10 bg-white/5 px-3 py-1.5 text-xs font-medium text-slate-300 hover:bg-white/10"
          >
            {cancelLabel}
          </button>
          <button
            type="button"
            onClick={onConfirm}
            className="rounded-lg bg-red-600 px-3 py-1.5 text-xs font-semibold text-white hover:bg-red-500"
          >
            {confirmLabel}
          </button>
        </div>
      </div>
    </div>
  );
}

/** Synced image+audio "storyboard" player for the Teaching step (2026-10-08) —
 * each scene gets its OWN short audio clip + OWN illustration (see
 * StructuredLearningProfessorLectureService), so swapping the image exactly when
 * the current clip ends gives perfect sync with zero timestamp alignment needed.
 * Auto-advances to the next scene on `onEnded`; manual Prev/Next also available.
 * Calls onAllScenesFinished() once after the LAST scene's clip ends (mirrors the
 * old single-audio onEnded behavior used to gate advancing past Teaching). */
function SyncedLectureScenePlayer({
  sectionId,
  scenes,
  mode,
  isAudioFinished,
  onSceneChange,
  onAllScenesFinished,
  onSceneDeleted,
  onContinue,
  continueLabel,
}: {
  sectionId?: string;
  scenes: { SceneIndex: number; Text: string; IllustrationId: string | null; AlternateIllustrationId?: string | null; AudioStoragePath: string | null }[];
  mode?: PreviewMode;
  isAudioFinished: boolean;
  onSceneChange?: (index: number) => void;
  onAllScenesFinished: () => void;
  /** Fired after the backend confirms a scene was deleted, so the parent can
   * drop/renumber it from the step's own StepDataJson (2026-11-07). */
  onSceneDeleted?: () => void;
  onContinue: () => void;
  continueLabel: string;
}) {
  const { t } = useTranslation();
  const [sceneIndex, setSceneIndex] = useState(0);
  // "Generate illustration with AI" edit-mode escape hatch (2026-11-07) —
  // calls the LLM to produce a NEW image illustrating this scene's own
  // text/prompt, better than what the recorded professor shows on screen.
  const [isGeneratingIllustration, setIsGeneratingIllustration] = useState(false);
  const [generateIllustrationError, setGenerateIllustrationError] = useState<string | null>(null);
  const [alternateOverrides, setAlternateOverrides] = useState<Record<number, string>>({});
  const [isDeletingScene, setIsDeletingScene] = useState(false);
  const [deleteSceneError, setDeleteSceneError] = useState<string | null>(null);
  const [showDeleteConfirm, setShowDeleteConfirm] = useState(false);
  const scene = scenes[sceneIndex];
  const effectiveAlternateIllustrationId = scene ? (alternateOverrides[scene.SceneIndex] ?? scene.AlternateIllustrationId ?? null) : null;
  const isLastScene = sceneIndex === scenes.length - 1;

  useEffect(() => {
    onSceneChange?.(sceneIndex);
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [sceneIndex]);

  async function handleGenerateIllustration() {
    if (!sectionId || !scene) return;
    setIsGeneratingIllustration(true);
    setGenerateIllustrationError(null);
    try {
      const result = await regenerateStructuredLearningLectureScene(sectionId, scene.SceneIndex, {
        regenerateImage: true,
        regenerateVoice: false,
      });
      if (result.AlternateIllustrationId) {
        setAlternateOverrides((prev) => ({ ...prev, [scene.SceneIndex]: result.AlternateIllustrationId as string }));
      }
    } catch (err) {
      setGenerateIllustrationError(err instanceof Error ? err.message : String(err));
    } finally {
      setIsGeneratingIllustration(false);
    }
  }

  async function handleDeleteScene() {
    if (!sectionId || !scene) return;
    if (scenes.length <= 1) {
      setDeleteSceneError(t('structuredLearningCourse.teachingDeleteSceneLastError'));
      return;
    }
    setShowDeleteConfirm(true);
  }

  async function confirmDeleteScene() {
    if (!sectionId || !scene) return;
    setShowDeleteConfirm(false);
    setIsDeletingScene(true);
    setDeleteSceneError(null);
    try {
      await deleteStructuredLearningLectureScene(sectionId, scene.SceneIndex);
      setSceneIndex((i) => (i >= scenes.length - 1 ? Math.max(0, i - 1) : i));
      onSceneDeleted?.();
    } catch (err) {
      setDeleteSceneError(err instanceof Error ? err.message : String(err));
    } finally {
      setIsDeletingScene(false);
    }
  }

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

  // Two-column "big image / scrolling text" layout (2026-11-07): the real video
  // frame(s) stay large and pinned on the left (they never move), while the
  // narration text + audio controls live in a narrower, independently
  // scrollable column on the right with a smaller font — maximizing the space
  // given to the image, which is the whole point of showing real footage.
  return (
    <div className="grid gap-4 lg:grid-cols-[3fr_2fr] lg:items-start rounded-2xl border border-sky-500/30 bg-sky-500/10 p-4">
      <div className="lg:sticky lg:top-20">
        {(scene.IllustrationId || effectiveAlternateIllustrationId) && (
          // When there are two images (original + AI alternate), stack them
          // one above the other (not side by side) so each can still be as
          // large as possible, using nearly the full viewport height.
          <div className={effectiveAlternateIllustrationId ? 'flex flex-col gap-2' : undefined}>
            {scene.IllustrationId && (
              <ZoomableIllustration
                illustrationId={scene.IllustrationId}
                alt=""
                className={
                  effectiveAlternateIllustrationId
                    ? 'h-[42vh] sm:h-[44vh] lg:h-[46vh] w-full rounded-xl bg-slate-950/50 object-contain object-center'
                    : 'h-[60vh] sm:h-[70vh] lg:h-[82vh] w-full rounded-xl bg-slate-950/50 object-contain object-center'
                }
              />
            )}
            {effectiveAlternateIllustrationId && (
              <div className="relative">
                <ZoomableIllustration
                  illustrationId={effectiveAlternateIllustrationId}
                  alt=""
                  className="h-[42vh] sm:h-[44vh] lg:h-[46vh] w-full rounded-xl bg-slate-950/50 object-contain object-center"
                />
                <span className="absolute left-1.5 top-1.5 flex items-center gap-1 rounded-full bg-violet-500/80 px-2 py-0.5 text-[10px] font-semibold text-white">
                  <Sparkles className="h-3 w-3" /> {t('structuredLearningCourse.teachingGeneratedIllustrationBadge')}
                </span>
              </div>
            )}
          </div>
        )}
      </div>

      <div className="flex flex-col gap-3 lg:h-[82vh]">
        <div className="flex items-center justify-between gap-2">
          <div className="flex items-center gap-2 min-w-0">
            <Volume2 className="h-4 w-4 shrink-0 text-sky-400" />
            <span className="text-sm font-semibold text-sky-300 truncate">
              {t('structuredLearningCourse.teachingAudioTitle')}
            </span>
          </div>
          <span className="shrink-0 rounded-full bg-sky-500/20 border border-sky-500/40 px-2.5 py-0.5 text-[11px] font-medium text-sky-300">
            {sceneIndex + 1} / {scenes.length}
          </span>
        </div>

        {/* Prev/Next pinned right at the top of this column (2026-11-08) — moved
            up from the bottom so they're immediately visible without scrolling
            past the (potentially long) narration text below. */}
        <div className="flex items-center gap-2">
          <button
            type="button"
            onClick={goPrevious}
            disabled={sceneIndex === 0}
            className="inline-flex flex-1 items-center justify-center gap-1.5 rounded-lg border border-sky-500/40 bg-sky-500/10 px-4 py-2.5 text-sm font-semibold text-sky-200 hover:bg-sky-500/20 disabled:opacity-30 disabled:cursor-not-allowed"
          >
            ← {t('common.back') || 'Back'}
          </button>
          <button
            type="button"
            onClick={goNext}
            className="inline-flex flex-1 items-center justify-center gap-1.5 rounded-lg border border-sky-500/50 bg-sky-500/20 px-4 py-2.5 text-sm font-semibold text-sky-100 hover:bg-sky-500/30"
          >
            {isLastScene ? (t('common.finish') || 'Finish') : (t('common.continue') || 'Next')} →
          </button>
        </div>

        {mode === 'edit' && (
          <div className="flex flex-wrap items-center gap-2">
            <button
              type="button"
              onClick={handleGenerateIllustration}
              disabled={isGeneratingIllustration}
              className="inline-flex items-center gap-1.5 rounded-md border border-violet-500/40 bg-violet-500/10 px-2.5 py-1 text-[11px] font-semibold text-violet-300 hover:bg-violet-500/20 disabled:cursor-not-allowed disabled:opacity-50"
            >
              <Sparkles className="h-3.5 w-3.5" />
              {isGeneratingIllustration
                ? t('structuredLearningCourse.teachingGenerateIllustrationLoading')
                : effectiveAlternateIllustrationId
                  ? t('structuredLearningCourse.teachingRegenerateIllustrationButton')
                  : t('structuredLearningCourse.teachingGenerateIllustrationButton')}
            </button>
            {generateIllustrationError && (
              <span className="text-[11px] text-red-400">{generateIllustrationError}</span>
            )}
            <button
              type="button"
              onClick={handleDeleteScene}
              disabled={isDeletingScene}
              className="ml-auto inline-flex items-center gap-1.5 rounded-md border border-red-500/40 bg-red-500/10 px-2.5 py-1 text-[11px] font-semibold text-red-300 hover:bg-red-500/20 disabled:cursor-not-allowed disabled:opacity-50"
            >
              <Trash2 className="h-3.5 w-3.5" />
              {t('structuredLearningCourse.teachingDeleteSceneButton')}
            </button>
            {deleteSceneError && (
              <span className="text-[11px] text-red-400">{deleteSceneError}</span>
            )}
          </div>
        )}

        {scene.Text && (
          // Only the narration text scrolls (flex-1 + overflow-y-auto); the
          // audio player and prev/next/continue controls below stay pinned
          // in view at all times, matching the fixed image on the left.
          <div className="flex-1 min-h-0 overflow-y-auto pr-1 text-xs leading-relaxed text-slate-300">
            <RichStepContent content={scene.Text} />
          </div>
        )}

        <audio key={audioUrl} controls autoPlay className="w-full h-10 rounded-lg accent-sky-500" src={audioUrl} onEnded={goNext}>
          Your browser does not support audio playback.
        </audio>

        <div className="flex flex-col gap-2 pt-2 border-t border-sky-500/20">
          {isAudioFinished ? (
            <button
              type="button"
              onClick={onContinue}
              className="inline-flex items-center justify-center gap-1.5 rounded-lg bg-sky-500 px-4 py-2 text-sm font-semibold text-white shadow-lg shadow-sky-500/30 hover:bg-sky-400 cursor-pointer transition-colors"
            >
              <span>{continueLabel}</span>
              <ArrowRight className="h-4 w-4" />
            </button>
          ) : (
            <span className="text-xs text-amber-300/90 flex items-center gap-1">
              <Lock className="h-3.5 w-3.5" /> {t('structuredLearningCourse.teachingAudioMustListenMsg')}
            </span>
          )}
        </div>
      </div>

      <ConfirmDialog
        open={showDeleteConfirm}
        title={t('structuredLearningCourse.teachingDeleteSceneButton')}
        message={t('structuredLearningCourse.teachingDeleteSceneConfirm')}
        confirmLabel={t('common.delete') || 'Delete'}
        cancelLabel={t('common.cancel') || 'Cancel'}
        onConfirm={confirmDeleteScene}
        onCancel={() => setShowDeleteConfirm(false)}
      />
    </div>
  );
}

/** "Regenerate with AI" box (2026-11-11) for the Teaching step's single
 * lesson illustration — the ONLY image shown under "Learn" when there are
 * no Scenes/Cards. The reviewer only types extra instructions; the
 * backend always combines them with the Engram's own original lesson
 * illustration prompt (full class text included) rather than replacing it,
 * so a quick tweak can never discard what the image was supposed to
 * depict. See regenerateStructuredLearningLessonIllustration. */
function LessonIllustrationRegenerateBox({
  sectionId,
  step,
  onUpdated,
  sourceIllustrations,
}: {
  sectionId: string;
  step: StructuredLearningStepDetail;
  onUpdated: (updated: StructuredLearningStepDetail) => void;
  sourceIllustrations?: StructuredLearningSourceIllustration[];
}) {
  const { t } = useTranslation();
  const [instructions, setInstructions] = useState('');
  const [logoBase64, setLogoBase64] = useState<string | null>(null);
  const [logoPreviewUrl, setLogoPreviewUrl] = useState<string | null>(null);
  const [submitting, setSubmitting] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [referenceSourceIllustrationId, setReferenceSourceIllustrationId] = useState<string | null>(null);
  const logoInputRef = useRef<HTMLInputElement>(null);
  const hasSourceIllustrations = (sourceIllustrations?.length ?? 0) > 0;

  function handleLogoFileChange(e: React.ChangeEvent<HTMLInputElement>) {
    const file = e.target.files?.[0];
    e.target.value = '';
    if (!file) return;
    const reader = new FileReader();
    reader.onload = () => {
      const result = typeof reader.result === 'string' ? reader.result : '';
      const base64 = result.split(',')[1] ?? '';
      if (base64) {
        setLogoBase64(base64);
        setLogoPreviewUrl(result);
      }
    };
    reader.readAsDataURL(file);
  }

  function clearLogo() {
    setLogoBase64(null);
    setLogoPreviewUrl(null);
  }

  async function handleRegenerate() {
    if (!instructions.trim()) return;
    setSubmitting(true);
    setError(null);
    try {
      const { IllustrationId, Content } = await regenerateStructuredLearningLessonIllustration(
        sectionId,
        instructions.trim(),
        logoBase64 ?? undefined,
        referenceSourceIllustrationId ?? undefined
      );
      let updatedStepDataJson = step.StepDataJson;
      try {
        const parsed = JSON.parse(step.StepDataJson ?? '{}') as Record<string, unknown>;
        updatedStepDataJson = JSON.stringify({ ...parsed, IllustrationId });
      } catch {
        updatedStepDataJson = JSON.stringify({ IllustrationId });
      }
      // Content may have been patched by StructuredLearningLessonNarrationSyncAgent
      // (2026-11-11) so the narration's scene description matches the new image —
      // applying it here also changes audioCacheKey, which re-fetches the freshly
      // re-synthesized audio automatically.
      onUpdated({ ...step, StepDataJson: updatedStepDataJson, Content: Content || step.Content });
      setInstructions('');
    } catch (err) {
      setError(err instanceof Error ? err.message : String(err));
    } finally {
      setSubmitting(false);
    }
  }

  return (
    <div className="mt-3 rounded-xl border border-sky-400/20 bg-sky-500/[0.04] p-3">
      <p className="mb-1.5 flex items-center gap-1.5 text-xs font-semibold text-sky-300">
        <Sparkles className="h-3.5 w-3.5" /> {t('structuredLearningCourse.lessonIllustrationRegenerateLabel')}
      </p>
      <textarea
        value={instructions}
        onChange={(e) => {
          setInstructions(e.target.value);
          setError(null);
        }}
        rows={2}
        placeholder={t('structuredLearningCourse.lessonIllustrationRegeneratePlaceholder')}
        className="input w-full"
      />
      <div className="mt-2 flex items-center gap-2">
        <input
          ref={logoInputRef}
          type="file"
          accept="image/png"
          className="hidden"
          onChange={handleLogoFileChange}
        />
        {logoPreviewUrl ? (
          <div className="flex items-center gap-2 rounded-lg border border-indigo-400/30 bg-indigo-500/10 px-2 py-1">
            <img src={logoPreviewUrl} alt="" className="h-6 w-6 rounded object-contain" />
            <span className="text-[11px] text-indigo-300">{t('structuredLearningCourse.lessonIllustrationLogoAttached')}</span>
            <button type="button" onClick={clearLogo} className="text-indigo-300 hover:text-indigo-100">
              <X className="h-3.5 w-3.5" />
            </button>
          </div>
        ) : (
          <button
            type="button"
            onClick={() => logoInputRef.current?.click()}
            className="inline-flex items-center gap-1.5 rounded-lg border border-white/10 bg-white/[0.03] px-2.5 py-1 text-[11px] font-medium text-slate-300 hover:bg-white/[0.08]"
          >
            <Upload className="h-3.5 w-3.5" /> {t('structuredLearningCourse.lessonIllustrationAddLogo')}
          </button>
        )}
      </div>
      {hasSourceIllustrations && (
        <div className="mt-2.5">
          <p className="text-[11px] font-medium text-slate-300">{t('structuredLearningCourse.lessonIllustrationReferenceLabel')}</p>
          <div className="mt-1.5 flex flex-wrap gap-2">
            <button
              type="button"
              onClick={() => setReferenceSourceIllustrationId(null)}
              className={`flex h-14 w-20 shrink-0 items-center justify-center rounded-lg border text-center text-[10px] font-medium leading-tight ${
                referenceSourceIllustrationId === null
                  ? 'border-sky-400 bg-sky-500/20 text-sky-200'
                  : 'border-white/10 bg-white/[0.03] text-slate-400 hover:bg-white/[0.08]'
              }`}
            >
              {t('structuredLearningCourse.lessonIllustrationNoReference')}
            </button>
            {(sourceIllustrations ?? []).map((illustration) => (
              <button
                key={illustration.StructuredLearningIllustrationId}
                type="button"
                onClick={() => setReferenceSourceIllustrationId(illustration.StructuredLearningIllustrationId)}
                title={illustration.Caption ?? undefined}
                className={`h-14 w-20 shrink-0 overflow-hidden rounded-lg border ${
                  referenceSourceIllustrationId === illustration.StructuredLearningIllustrationId
                    ? 'border-sky-400 ring-2 ring-sky-400/60'
                    : 'border-white/10 hover:border-sky-400/50'
                }`}
              >
                <img
                  src={apiImageUrl(`/illustrations/structured-learning/${illustration.StructuredLearningIllustrationId}/image`)}
                  alt={illustration.Caption ?? ''}
                  className="h-full w-full object-cover"
                />
              </button>
            ))}
          </div>
        </div>
      )}
      <p className="mt-2 flex items-start gap-1.5 text-[11px] text-amber-300/90">
        <AlertTriangle className="mt-0.5 h-3.5 w-3.5 shrink-0" />
        {t('structuredLearningCourse.lessonIllustrationSyncWarning')}
      </p>
      {error && <p className="mt-1.5 text-xs text-red-300">{error}</p>}
      <button
        type="button"
        onClick={handleRegenerate}
        disabled={submitting || !instructions.trim()}
        className="mt-2 inline-flex items-center gap-1.5 rounded-lg bg-sky-500 px-3 py-1.5 text-xs font-semibold text-white disabled:opacity-50 hover:bg-sky-400"
      >
        {submitting ? <Loader2 className="h-3.5 w-3.5 animate-spin" /> : <Sparkles className="h-3.5 w-3.5" />}
        {t('structuredLearningCourse.lessonIllustrationRegenerateButton')}
      </button>
    </div>
  );
}

function StepIllustration({
  stepDataJson,
  className,
  onImageClick,
}: {
  stepDataJson: string | null;
  className?: string;
  /** Opens the "Talk to Professor" modal instead of the plain enlarge
   * lightbox (2026-11-14) — only wired for the Listen tab's lesson image. */
  onImageClick?: () => void;
}) {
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

function ZoomableIllustration({
  illustrationId,
  alt,
  className,
  onImageClick,
}: {
  illustrationId: string;
  alt: string;
  className: string;
  /** Overrides the default click-to-enlarge behavior (2026-11-14) — used by
   * the attached-images gallery to open the "Ask about this image" modal
   * instead, once an image has been explained by AI. */
  onImageClick?: () => void;
}) {
  const { t } = useTranslation();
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
      <button type="button" onClick={() => (onImageClick ? onImageClick() : setOpen(true))} className="block w-full cursor-zoom-in" aria-label={t('structuredLearningCourse.enlargeIllustration')}>
        <img src={src} alt={alt} className={className} />
        <span className="pointer-events-none absolute bottom-2 right-2 rounded-lg bg-black/65 px-2 py-1 text-[10px] font-semibold text-white opacity-0 transition group-hover:opacity-100">{t('structuredLearningCourse.enlargeIllustrationTooltip')}</span>
      </button>
      <button
        type="button"
        onClick={(e) => {
          e.stopPropagation();
          e.preventDefault();
          void downloadImageFile(src, filename);
        }}
        title={t('structuredLearningCourse.saveImageTitle')}
        className="absolute top-2 right-2 z-10 flex items-center gap-1.5 rounded-lg border border-white/20 bg-slate-900/85 px-2.5 py-1 text-[11px] font-medium text-slate-200 shadow-md backdrop-blur-xs opacity-0 transition hover:bg-slate-800 hover:text-white group-hover:opacity-100 cursor-pointer"
        aria-label={t('structuredLearningCourse.saveImage')}
      >
        <Download className="h-3.5 w-3.5" />
        <span>{t('structuredLearningCourse.saveImage')}</span>
      </button>
      {open && (
        <div className="fixed inset-0 z-[70] flex items-center justify-center bg-black/85 p-4 backdrop-blur-sm" role="dialog" aria-modal="true" aria-label={t('structuredLearningCourse.enlargedIllustration')} onClick={() => setOpen(false)}>
          <div className="relative flex max-h-[95vh] max-w-[95vw] items-center justify-center" onClick={(event) => event.stopPropagation()}>
            <img src={src} alt={alt} className="max-h-[90vh] max-w-[92vw] rounded-xl object-contain shadow-2xl" />
            <button
              type="button"
              onClick={(event) => {
                event.stopPropagation();
                void downloadImageFile(src, filename);
              }}
              className="absolute -top-2 right-12 flex items-center gap-1.5 rounded-full border border-white/20 bg-slate-900 px-3.5 py-1.5 text-xs font-medium text-white shadow-lg hover:bg-slate-800 cursor-pointer"
              aria-label={t('structuredLearningCourse.download')}
            >
              <Download className="h-3.5 w-3.5" />
              <span>{t('structuredLearningCourse.download')}</span>
            </button>
            <button type="button" onClick={() => setOpen(false)} className="absolute -right-2 -top-2 rounded-full border border-white/20 bg-slate-900 p-2 text-white shadow-lg hover:bg-slate-800 cursor-pointer" aria-label={t('structuredLearningCourse.closeIllustration')}>
              <X className="h-4 w-4" />
            </button>
          </div>
        </div>
      )}
    </div>
  );
}

/**
 * Interactive Deep Dive — card-by-card, SEQUENTIAL and MANDATORY-ALL quiz
 * loop (2026-08-10), ported from PreviewNodePage's Graph experience:
 * every card must be explained back and mastered, in order, before the
 * step is Complete — no attempt cap, no regression, just keep retrying
 * the SAME card. Backed by StructuredLearningDeepDiveEngine (mirrors
 * TutorService.SubmitDeepDiveAttemptAsync/DeepDiveLoopGate). Each card
 * gets its own compact VoiceTutorAgent — a spoken explanation that the
 * Agent itself accepts (`mark_explanation_understood`) is forwarded here
 * exactly like a typed answer, via `onExplanationAccepted`.
 */
function DeepDiveQuiz({
  sectionId,
  stepId,
  stepDataJson,
  mode: _mode,
  onComplete,
  showDeepDiveAgentChat,
  enableDeepDiveAgentVoice,
}: {
  sectionId: string;
  stepId: string;
  stepDataJson: string;
  mode: PreviewMode;
  onComplete: () => void;
  /** Course design toggle (2026-10-06) — hides the voice-tutor "speak with
   * your agent about this example" trigger; students can still answer in
   * writing. */
  showDeepDiveAgentChat: boolean;
  /** Designer-only cost lever (2026-10-06, NOT a student choice): when
   * false, Deep Dive's agent chat offers ONLY the text chat (no realtime
   * voice option at all). */
  enableDeepDiveAgentVoice: boolean;
}) {
  const { t } = useTranslation();
  let cards: DeepDiveCard[] = [];
  try {
    cards = JSON.parse(stepDataJson) as DeepDiveCard[];
  } catch {
    cards = [];
  }

  // Free card-to-card navigation, no forced Q&A gate (2026-08-23, explicit
  // user request: don't make the student answer a question to advance —
  // let them read/hear the card's explanation and move to the next one
  // freely). Previously this only applied to Review & acceptance/Edit and
  // forced a grading loop in `real` mode; now every mode behaves the same.
  const freeNavigation = true;

  const startedRef = useRef(false);
  const completedRef = useRef(false);
  const [cardIndex, setCardIndex] = useState(0);
  const [currentPrompt, setCurrentPrompt] = useState<string | undefined>(undefined);
  const [response, setResponse] = useState('');
  const [submitting, setSubmitting] = useState(false);
  const [pendingAdvance, setPendingAdvance] = useState<{ nextCardIndex: number } | null>(null);
  const [complete, setComplete] = useState(false);
  const [reviewCardIndex, setReviewCardIndex] = useState<number | null>(null);
  const [error, setError] = useState<string | null>(null);
  // Voice-vs-text choice for "Speak with your agent" (2026-10-06) — text
  // is always on by default; real-time voice is an explicit student opt-in.
  const [agentInteractionMode, setAgentInteractionMode] = useState<QaInteractionMode>('text');

  const markCompleteOnce = () => {
    setComplete(true);
    if (!completedRef.current) {
      completedRef.current = true;
      onComplete();
    }
  };

  useEffect(() => {
    if (freeNavigation) {
      // Unlike Review & acceptance/Edit (already ungated regardless), here
      // the student must page through to the LAST card before the outer
      // step unlocks — see the "Finish" button below, which is the only
      // thing that calls markCompleteOnce() in this branch.
      return;
    }
    if (startedRef.current) return;
    startedRef.current = true;
    getStructuredLearningDeepDiveState(sectionId)
      .then((state) => {
        setCardIndex(state.CardIndex);
        setCurrentPrompt(state.NextQuestion || undefined);
        if (state.Complete) markCompleteOnce();
      })
      .catch((err) => setError(err instanceof Error ? err.message : String(err)));
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [sectionId, freeNavigation]);

  async function handleSubmit(overrideText?: string) {
    const text = (overrideText ?? response).trim();
    if (!text || submitting) return;
    setSubmitting(true);
    setError(null);
    try {
      const result = await submitStructuredLearningDeepDiveAttempt(sectionId, text, currentPrompt);
      setResponse('');
      if (result.Complete) {
        markCompleteOnce();
      } else if (result.Mastered) {
        setPendingAdvance({ nextCardIndex: result.NextCardIndex });
      } else {
        setCardIndex(result.CardIndex);
        setCurrentPrompt(result.Message);
      }
    } catch (err) {
      setError(err instanceof Error ? err.message : String(err));
    } finally {
      setSubmitting(false);
    }
  }

  function handlePendingAdvanceContinue() {
    if (!pendingAdvance) return;
    setCardIndex(pendingAdvance.nextCardIndex);
    setCurrentPrompt(undefined);
    setPendingAdvance(null);
  }

  if (error) return <p className="mt-3 text-sm text-red-300">{error}</p>;
  if (cards.length === 0) return null;

  // Free card-to-card browsing in Review & acceptance/Edit (2026-08-23,
  // explicit user request): no grading, no completion banner, no
  // explain-and-submit gate at all — just the card's own content plus the
  // tutor agent, with plain Previous/Next buttons between the cards.
  if (freeNavigation) {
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
                className={`flex h-7 min-w-[1.75rem] items-center justify-center rounded-full border px-2 text-[11px] font-semibold transition ${
                  index === cardIndex
                    ? 'border-brand-400 bg-brand-500/20 text-brand-200'
                    : 'border-white/10 bg-white/[0.02] text-slate-400 hover:bg-white/[0.06]'
                }`}
              >
                {index + 1}
              </button>
            ))}
          </div>
        )}
        <div className="rounded-xl border border-white/10 bg-white/[0.03] p-4">
          {freeCard.IllustrationIds && freeCard.IllustrationIds.length > 0 ? (
            <div className="mb-2 grid grid-cols-1 gap-2 sm:grid-cols-2">
              {freeCard.IllustrationIds.map((id, i) => (
                <div key={id} className="space-y-1">
                  <ZoomableIllustration
                    illustrationId={id}
                    alt={`${freeCard.Title} — step ${i + 1}`}
                    className="h-auto max-h-48 w-full rounded-lg object-contain bg-black/20"
                  />
                  <p className="text-center text-[11px] font-medium text-slate-400">Step {i + 1}</p>
                </div>
              ))}
            </div>
          ) : freeCard.IllustrationId ? (
            <ZoomableIllustration
              illustrationId={freeCard.IllustrationId}
              alt={freeCard.Title}
              className="mb-2 h-auto max-h-72 w-full rounded-lg object-contain bg-black/20"
            />
          ) : (
            freeCard.Emoji && <div className="mb-2 text-3xl leading-none">{freeCard.Emoji}</div>
          )}
          <p className="text-sm font-semibold text-white">{freeCard.Title}</p>
          <p className="mt-1 whitespace-pre-wrap text-sm text-slate-300">{freeCard.Text}</p>

          {showDeepDiveAgentChat && (
          <div className="mt-2">
            {enableDeepDiveAgentVoice && <VoiceTextModeToggle mode={agentInteractionMode} onChange={setAgentInteractionMode} />}
            {enableDeepDiveAgentVoice && agentInteractionMode === 'voice' ? (
              <VoiceTutorAgent
                key={`${stepId}:${cardIndex}`}
                structuredLearningSectionStepId={stepId}
                exampleCardIndex={cardIndex}
                reviewOnly
                autoConnect={false}
                compact
              />
            ) : (
              <QaProfessorTextChat
                key={`${stepId}:${cardIndex}`}
                structuredLearningSectionStepId={stepId}
                exampleCardIndex={cardIndex}
              />
            )}
          </div>
          )}
        </div>
        {cards.length > 1 && (
          <div className="flex items-center justify-between gap-3">
            <button
              type="button"
              disabled={cardIndex === 0}
              onClick={() => setCardIndex((i) => Math.max(0, i - 1))}
              className="rounded-lg border border-white/10 bg-white/[0.03] px-3 py-1.5 text-xs font-medium text-slate-300 hover:bg-white/[0.06] disabled:cursor-not-allowed disabled:opacity-30"
            >
              {t('structuredLearningCourse.wizardPrevious')}
            </button>
            {cardIndex < cards.length - 1 ? (
              <button
                type="button"
                onClick={() => setCardIndex((i) => Math.min(cards.length - 1, i + 1))}
                className="rounded-lg border border-white/10 bg-white/[0.03] px-3 py-1.5 text-xs font-medium text-slate-300 hover:bg-white/[0.06]"
              >
                {t('structuredLearningCourse.wizardNext')}
              </button>
            ) : (
              <button
                type="button"
                onClick={() => markCompleteOnce()}
                className="rounded-lg bg-gradient-to-r from-brand-500 to-accent-500 px-3 py-1.5 text-xs font-semibold text-white"
              >
                {t('structuredLearningCourse.deepDiveContinue')}
              </button>
            )}
          </div>
        )}
      </div>
    );
  }

  // Complete (2026-08-10, explicit user request: "what happens if a
  // student wants to see Deep Dive again?") — still show every card as a
  // clickable, mastered pill so the student can revisit any of them
  // read-only at any time, instead of just a bare "done" banner with no
  // way back into the content. Mirrors Graph's own card-index-review
  // pattern, just available for the whole step's lifetime here (Graph's
  // real-mode session moves past DeepDive entirely once complete, so it
  // never needs this after-the-fact case).
  if (complete) {
    return (
      <div className="mt-3 space-y-3">
        <div className="flex items-center gap-2 rounded-xl border border-emerald-400/30 bg-emerald-500/10 p-3 text-sm text-emerald-200">
          <CheckCircle2 className="h-4 w-4" /> {t('structuredLearningCourse.deepDiveComplete')}
        </div>
        {cards.length > 0 && (
          <div className="space-y-2">
            {cards.map((c, index) => (
              <button
                key={index}
                type="button"
                onClick={() => setReviewCardIndex(index)}
                className="flex w-full cursor-pointer items-center justify-between gap-3 rounded-xl border border-emerald-400/30 bg-emerald-500/5 px-4 py-2.5 text-left transition hover:bg-emerald-500/10"
              >
                <span className="flex items-center gap-2 text-sm font-medium text-emerald-100">
                  <Check className="h-4 w-4 shrink-0 text-emerald-300" />
                  {c.Title}
                </span>
                <span className="shrink-0 text-xs text-emerald-400/80">{t('structuredLearningCourse.deepDiveReviewLabel')}</span>
              </button>
            ))}
          </div>
        )}
        {reviewCardIndex !== null && (
          <DeepDiveCardReviewOverlay
            card={cards[reviewCardIndex]}
            index={reviewCardIndex}
            stepId={stepId}
            onClose={() => setReviewCardIndex(null)}
            showDeepDiveAgentChat={showDeepDiveAgentChat}
            enableDeepDiveAgentVoice={enableDeepDiveAgentVoice}
          />
        )}
      </div>
    );
  }

  const card = cards[Math.min(cardIndex, cards.length - 1)];

  return (
    <div className="mt-3 space-y-3">
      {cards.length > 1 && (
        <div className="flex flex-wrap gap-1.5">
          {cards.map((c, index) => {
            const isMastered = index < cardIndex;
            const isCurrent = index === cardIndex;
            const isReviewable = isMastered || isCurrent;
            return (
              <button
                key={index}
                type="button"
                disabled={!isReviewable}
                onClick={() => isReviewable && setReviewCardIndex(index)}
                title={c.Title}
                className={`flex h-7 min-w-[1.75rem] items-center justify-center rounded-full border px-2 text-[11px] font-semibold transition ${
                  isCurrent
                    ? 'border-brand-400 bg-brand-500/20 text-brand-200'
                    : isMastered
                    ? 'border-emerald-400/40 bg-emerald-500/10 text-emerald-300 hover:bg-emerald-500/20 cursor-pointer'
                    : 'border-white/10 bg-white/[0.02] text-slate-600 cursor-not-allowed'
                }`}
              >
                {isMastered ? <Check className="h-3 w-3" /> : index + 1}
              </button>
            );
          })}
        </div>
      )}

      <div className="rounded-xl border border-white/10 bg-white/[0.03] p-4">
        {card.IllustrationIds && card.IllustrationIds.length > 0 ? (
          <div className="mb-2 grid grid-cols-1 gap-2 sm:grid-cols-2">
            {card.IllustrationIds.map((id, i) => (
              <div key={id} className="space-y-1">
                <ZoomableIllustration
                  illustrationId={id}
                  alt={`${card.Title} — step ${i + 1}`}
                  className="h-auto max-h-48 w-full rounded-lg object-contain bg-black/20"
                />
                <p className="text-center text-[11px] font-medium text-slate-400">Step {i + 1}</p>
              </div>
            ))}
          </div>
        ) : card.IllustrationId ? (
          <ZoomableIllustration
            illustrationId={card.IllustrationId}
            alt={card.Title}
            className="mb-2 h-auto max-h-72 w-full rounded-lg object-contain bg-black/20"
          />
        ) : (
          card.Emoji && <div className="mb-2 text-3xl leading-none">{card.Emoji}</div>
        )}
        <p className="text-sm font-semibold text-white">{card.Title}</p>
        <p className="mt-1 whitespace-pre-wrap text-sm text-slate-300">{card.Text}</p>

        {showDeepDiveAgentChat && (
        <div className="mt-2">
          {enableDeepDiveAgentVoice && <VoiceTextModeToggle mode={agentInteractionMode} onChange={setAgentInteractionMode} />}
          {enableDeepDiveAgentVoice && agentInteractionMode === 'voice' ? (
            <VoiceTutorAgent
              key={`${stepId}:${cardIndex}`}
              structuredLearningSectionStepId={stepId}
              exampleCardIndex={cardIndex}
              autoConnect={false}
              compact
              onExplanationAccepted={(explanation) => void handleSubmit(explanation)}
            />
          ) : (
            <QaProfessorTextChat
              key={`${stepId}:${cardIndex}`}
              structuredLearningSectionStepId={stepId}
              exampleCardIndex={cardIndex}
            />
          )}
        </div>
        )}
      </div>

      <p className="text-sm text-slate-300">{currentPrompt || t('structuredLearningCourse.deepDiveOpeningPrompt', { title: card.Title })}</p>

      {pendingAdvance ? (
        <div className="rounded-xl border border-emerald-400/30 bg-emerald-500/[0.08] p-4 text-center">
          <p className="text-sm font-semibold text-emerald-200">{t('structuredLearningCourse.deepDiveCardMastered')}</p>
          <button
            type="button"
            onClick={handlePendingAdvanceContinue}
            className="mt-3 rounded-xl bg-gradient-to-r from-brand-500 to-accent-500 px-4 py-2 text-sm font-semibold text-white"
          >
            {t('structuredLearningCourse.deepDiveContinue')}
          </button>
        </div>
      ) : (
        <>
          <textarea
            value={response}
            onChange={(e) => setResponse(e.target.value)}
            rows={3}
            placeholder={t('structuredLearningCourse.deepDivePlaceholder')}
            className="input w-full"
          />
          <button
            type="button"
            onClick={() => handleSubmit()}
            disabled={submitting || !response.trim()}
            className="inline-flex items-center gap-2 rounded-xl bg-fuchsia-500 px-4 py-2 text-sm font-semibold text-white disabled:opacity-50"
          >
            {submitting ? <Loader2 className="h-4 w-4 animate-spin" /> : <Send className="h-4 w-4" />}
            {t('structuredLearningCourse.deepDiveSubmit')}
          </button>
        </>
      )}

      {reviewCardIndex !== null && (
        <DeepDiveCardReviewOverlay
          card={cards[reviewCardIndex]}
          index={reviewCardIndex}
          stepId={stepId}
          onClose={() => setReviewCardIndex(null)}
          showDeepDiveAgentChat={showDeepDiveAgentChat}
          enableDeepDiveAgentVoice={enableDeepDiveAgentVoice}
        />
      )}
    </div>
  );
}

/** Read-only overlay for revisiting an already-mastered Deep Dive card
 * (ported from PreviewNodePage's DeepDiveCardReviewModal) — purely
 * display + a read-only voice explain, never touches grading state. */
function DeepDiveCardReviewOverlay({
  card,
  index,
  stepId,
  onClose,
  showDeepDiveAgentChat,
  enableDeepDiveAgentVoice,
}: {
  card: DeepDiveCard;
  index: number;
  stepId: string;
  onClose: () => void;
  showDeepDiveAgentChat: boolean;
  enableDeepDiveAgentVoice: boolean;
}) {
  const { t } = useTranslation();
  const [agentInteractionMode, setAgentInteractionMode] = useState<QaInteractionMode>('text');
  return (
    <div className="fixed inset-0 z-50 flex items-center justify-center bg-slate-950/70 p-4 backdrop-blur-sm">
      <div className="max-h-[85vh] w-full max-w-md overflow-y-auto rounded-2xl border border-white/10 bg-slate-950 p-6 shadow-2xl shadow-black/40">
        <div className="mb-3 flex items-start justify-between gap-3">
          <p className="text-xs font-medium uppercase tracking-wide text-slate-500">
            {t('structuredLearningCourse.deepDiveCardLabel')} {index + 1}
          </p>
          <button type="button" onClick={onClose} className="rounded-full p-1 text-slate-400 hover:bg-white/10 hover:text-white">
            <X className="h-5 w-5" />
          </button>
        </div>
        {card.IllustrationIds && card.IllustrationIds.length > 0 ? (
          <div className="mb-2 grid grid-cols-1 gap-2 sm:grid-cols-2">
            {card.IllustrationIds.map((id, i) => (
              <div key={id} className="space-y-1">
                <img
                  src={apiImageUrl(`/illustrations/structured-learning/${id}/image`)}
                  alt={`${card.Title} — step ${i + 1}`}
                  className="h-auto max-h-48 w-full rounded-lg object-contain bg-black/20"
                />
                <p className="text-center text-[11px] font-medium text-slate-400">Step {i + 1}</p>
              </div>
            ))}
          </div>
        ) : card.IllustrationId ? (
          <img
            src={apiImageUrl(`/illustrations/structured-learning/${card.IllustrationId}/image`)}
            alt={card.Title}
            className="mb-2 h-auto max-h-72 w-full rounded-lg object-contain bg-black/20"
          />
        ) : (
          card.Emoji && <div className="mb-2 text-3xl leading-none">{card.Emoji}</div>
        )}
        <p className="text-sm font-semibold text-white">{card.Title}</p>
        <p className="mt-1 whitespace-pre-wrap text-sm text-slate-300">{card.Text}</p>

        {showDeepDiveAgentChat && (
        <div className="mt-2">
          {enableDeepDiveAgentVoice && <VoiceTextModeToggle mode={agentInteractionMode} onChange={setAgentInteractionMode} />}
          {enableDeepDiveAgentVoice && agentInteractionMode === 'voice' ? (
            <VoiceTutorAgent
              key={`${stepId}:${index}`}
              structuredLearningSectionStepId={stepId}
              exampleCardIndex={index}
              reviewOnly
              autoConnect={false}
              compact
            />
          ) : (
            <QaProfessorTextChat
              key={`${stepId}:${index}`}
              structuredLearningSectionStepId={stepId}
              exampleCardIndex={index}
            />
          )}
        </div>
        )}
      </div>
    </div>
  );
}

/** Interactive Recall practice — every turn grades the previous answer AND
 * generates a genuinely new question (StructuredLearningRecallEngine),
 * never a static bank. */
function RecallPractice({
  sectionId,
  stepId,
  onComplete,
  isYoungLearner,
}: {
  sectionId: string;
  stepId: string;
  onComplete: () => void;
  /** When true (document's PedagogicalAudience === "YoungLearner", children
   * under ~7, 2026-11-07), Recall shows the Realtime voice/speech agent
   * (the original feature, designed for pre-readers) IN ADDITION to the
   * typed-answer textarea. For every other (Standard/adult) audience the
   * voice agent is NOT rendered at all — those students only ever answer
   * by typing; the LLM-generated question and the children's on-demand
   * illustration are also skipped for them. The voice feature itself is
   * untouched, just gated to YoungLearner-only use. */
  isYoungLearner?: boolean;
}) {
  const { t } = useTranslation();
  const startedRef = useRef(false);
  const completedRef = useRef(false);
  const [question, setQuestion] = useState<string | null>(null);
  useEffect(() => {
    recallAnsweredForQuestionRef.current = null;
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [question]);
  const [response, setResponse] = useState('');
  const [submitting, setSubmitting] = useState(false);
  const [, setAttemptsUsed] = useState(0);
  const [itemsMastered, setItemsMastered] = useState(0);
  const [itemsRequired, setItemsRequired] = useState(3);
  const [complete, setComplete] = useState(false);
  const [lastMastered, setLastMastered] = useState<boolean | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [resettingRecall, setResettingRecall] = useState(false);
  const [regeneratingRecall, setRegeneratingRecall] = useState(false);
  // yet also struggles with abstract multi-sentence writing prompts — a
  // simple picture of the scenario gives them something concrete to point
  // at/talk about instead of relying purely on words. Generated on demand
  // per question via the same ephemeral gpt-image-1.5 endpoint used by the
  // Realtime "show_visual_aid" tool elsewhere in this app; failures are
  // swallowed silently (the question itself still works fine as text/voice
  // without an image — this is a nice-to-have, never a blocker).
  const [questionImageUrl, setQuestionImageUrl] = useState<string | null>(null);
  const [imageLoading, setImageLoading] = useState(false);
  // True once this question's image either loaded OR permanently failed —
  // gates revealing the question/voice agent (2026-10-25: the student
  // can't read, so showing text before its picture defeats the purpose;
  // the picture must appear FIRST, then the question, then the answer,
  // then the grading — never text racing ahead of its image).
  const [imageSettled, setImageSettled] = useState(false);
  const [questionVisualDescription, setQuestionVisualDescription] = useState<string | null>(null);
  // Static-mode card id (2026-10-26) — when the backend already
  // pre-generated this question's picture during authoring, use it
  // directly instead of generating a brand-new image on demand for every
  // student/every visit (which is what made Static mode feel just as slow
  // as Dynamic mode).
  const [questionIllustrationId, setQuestionIllustrationId] = useState<string | null>(null);
  // Short ground-truth answer (2026-10-26) — passed to the Realtime voice
  // Agent so it can react INSTANTLY to the student's spoken answer itself
  // (see VoiceTutorAgent's recallCorrectAnswer prop), instead of waiting
  // on the submit_recall_answer tool call's own round-trip.
  const [questionCorrectAnswer, setQuestionCorrectAnswer] = useState<string | null>(null);
  // Whole-session voice Recall redesign (2026-10-27): every item's
  // illustration id in order, loaded once from the single voice session's
  // own response (see VoiceTutorAgent's onRecallItemsLoaded) — lets all of
  // the section's pictures be shown together instead of one at a time.
  const [recallIllustrationIds, setRecallIllustrationIds] = useState<string[] | null>(null);
  const imageRequestedForQuestionRef = useRef<string | null>(null);

  useEffect(() => {
    if (!question || imageRequestedForQuestionRef.current === question) return;
    imageRequestedForQuestionRef.current = question;
    setQuestionImageUrl(null);
    setImageSettled(false);
    setImageLoading(true);

    if (questionIllustrationId) {
      // Pre-generated static card — just point the <img> at it, no
      // on-demand generation call needed.
      setQuestionImageUrl(apiImageUrl(`/illustrations/structured-learning/${questionIllustrationId}/image`));
      setImageLoading(false);
      setImageSettled(true);
      return;
    }

    // Non-YoungLearner audiences (2026-11-07): the on-demand "children's
    // book illustration for a 6-year-old" picture generation below (and
    // its "Drawing your picture..." loading screen) was designed purely
    // for the YoungLearner (<7) audience — Standard/enterprise courses
    // must never show it. Skip image generation entirely and go straight
    // to the plain question+textarea UI.
    if (!isYoungLearner) {
      setImageLoading(false);
      setImageSettled(true);
      return;
    }

    // Prefer the agent's own literal object/scene description (grounded in
    // the EXACT items the question refers to) over the raw question text —
    // the question itself may phrase things conversationally ("look at the
    // picture — which is longer?") without naming the objects again.
    const scenePrompt = questionVisualDescription || question;
    const prompt = questionVisualDescription
      ? `Simple, colorful, cheerful children's book illustration for a 6-year-old, no text or letters ` +
        `anywhere in the image. Draw EXACTLY and PRECISELY this scene, matching every count/color/size detail ` +
        `exactly as described (the student must be able to answer a question just by looking at the picture, ` +
        `so accuracy of counts and comparative sizes/colors matters more than artistic style): ${scenePrompt}`
      : `Simple, colorful, cheerful children's book illustration for a 6-year-old, no text or letters ` +
        `anywhere in the image, clearly and literally depicting this scene: ${scenePrompt}`;
    generateRecallQuestionImage(prompt)
      .then((result) => setQuestionImageUrl(`data:${result.ContentType};base64,${result.ImageBase64}`))
      .catch(() => setQuestionImageUrl(null))
      .finally(() => {
        setImageLoading(false);
        setImageSettled(true);
      });
  }, [question, questionVisualDescription, questionIllustrationId, isYoungLearner]);

  // Full voice control (2026-10-25, explicit product reversal): the child
  // doesn't know what a "Submit" button is and shouldn't need to — when
  // using voice, the Agent itself drives the whole quiz loop by calling
  // the `submit_recall_answer` Realtime tool as soon as it hears an
  // answer. This handler is the ONLY place that tool call is actually
  // graded: it calls the exact same deterministic
  // submitStructuredLearningRecallAttempt used by a typed answer, updates
  // the on-screen progress for anyone watching, and returns a short
  // natural-language result for the Agent to read back (correct/incorrect,
  // and either the next pregenerated question or that the review is done)
  // — the Agent never decides correctness itself, it only ever repeats
  // what the real engine decided.
  // Fallback safety net (2026-10-26): the voice Agent is instructed to
  // ALWAYS call `submit_recall_answer` right after reacting out loud, but
  // an LLM can occasionally skip the actual tool call after already
  // speaking its own verdict (it "feels done"), which otherwise hangs the
  // whole flow forever — the student hears a verdict, then nothing else
  // ever happens (no next question, counters never advance). Guard against
  // that: track whether THIS question has already been submitted, and if
  // the Agent's own transcribed answer (`onTranscript`) arrives but no
  // tool call follows within a few seconds, submit it directly ourselves.
  const recallAnsweredForQuestionRef = useRef<string | null>(null);
  const recallFallbackTimerRef = useRef<ReturnType<typeof setTimeout> | null>(null);
  // Agent-controlled flow (2026-10-27, explicit product direction): "el
  // agente tiene todo el control y cuando termina pasa el control al UX"
  // — the UI must NOT re-render/update on every single answer anymore
  // (no more per-question progress bar/image-highlight churn). This ref
  // silently tracks which question/answer the Agent is CURRENTLY on
  // (updated in place, no setState) purely so grading/dedup logic still
  // knows what's current — the UI otherwise stays completely still until
  // the Agent reports the whole step Complete, at which point control
  // passes back to the UI (the "complete" screen below).
  const liveQuestionRef = useRef<{ question: string | null; correctAnswer: string | null }>({
    question: null,
    correctAnswer: null,
  });

  function handleRecallTranscript(transcript: string) {
    if (!transcript.trim() || recallAnsweredForQuestionRef.current === liveQuestionRef.current.question) return;
    if (recallFallbackTimerRef.current) clearTimeout(recallFallbackTimerRef.current);
    recallFallbackTimerRef.current = setTimeout(() => {
      if (recallAnsweredForQuestionRef.current === liveQuestionRef.current.question) return;
      void handleSubmitRecallAnswerForAgent(transcript);
    }, 4000);
  }

  async function handleSubmitRecallAnswerForAgent(answerText: string, isCorrect?: boolean): Promise<string> {
    const answer = answerText.trim() || (typeof isCorrect === 'boolean' ? '(voice verdict — no literal transcript)' : '');
    if (!answer) {
      return 'No answer was heard. Ask the student to say their answer again.';
    }
    const currentQuestion = liveQuestionRef.current.question;
    if (recallAnsweredForQuestionRef.current === currentQuestion) {
      // Already graded this exact question (either the Agent's own tool
      // call or the transcript fallback above got there first) — never
      // grade the same question twice.
      return 'Already recorded — do not grade again.';
    }
    recallAnsweredForQuestionRef.current = currentQuestion;
    if (recallFallbackTimerRef.current) {
      clearTimeout(recallFallbackTimerRef.current);
      recallFallbackTimerRef.current = null;
    }
    // Capture BEFORE the call overwrites it: whether the question just
    // answered already had a known correct answer, i.e. the voice Agent
    // itself already judged and announced a verdict out loud per its own
    // instructions. Used below only to tailor the feedback wording (avoid
    // sounding redundant) — NOT a correctness risk anymore (see next
    // comment): once `isCorrect` bypasses the backend's own grading
    // entirely, there is no more independent re-grading that could
    // disagree with what the Agent already said.
    const agentAlreadyAnnouncedVerdict = Boolean(liveQuestionRef.current.correctAnswer);
    // Verdict bypass (2026-10-27): when the voice Agent already knows the
    // correct answer, it's told to judge correctness ITSELF from the real
    // audio it heard (same verdict it already said out loud) and report
    // that boolean here directly — this REPLACES the old flow of trying to
    // get a reliable literal transcript out of the model (which repeatedly
    // failed; see VoiceTutorAgent.tsx's history) and skips the backend's
    // own independent text-grading LLM call entirely, so there is no more
    // risk of it disagreeing with the verdict the Agent already announced.
    try {
      const result = await submitStructuredLearningRecallAttempt(sectionId, answer, isCorrect);
      const questionIsChanging = result.NextQuestion !== currentQuestion;
      // Single persistent voice session (2026-10-27, re-adopted): these
      // state updates drive the on-screen progress bar/image highlighting
      // only now — `currentPromptText` is no longer part of
      // VoiceTutorAgent's `targetKey`, so updating it here does NOT tear
      // down/reconnect the voice session; the same session simply keeps
      // going and reads the next question itself per its own instructions.
      liveQuestionRef.current = { question: result.NextQuestion, correctAnswer: result.CorrectAnswer ?? null };
      setQuestion(result.NextQuestion);
      setQuestionIllustrationId(result.IllustrationId ?? null);
      setQuestionCorrectAnswer(result.CorrectAnswer ?? null);
      setItemsMastered(result.ItemsMastered);
      setItemsRequired(result.ItemsRequired);
      setAttemptsUsed(result.AttemptsUsedForItem);
      setLastMastered(result.MasteredThisAttempt);
      setResponse('');
      if (result.Complete) {
        // Delayed unmount (2026-10-27, single persistent voice session
        // redesign): markCompleteOnce() swaps this whole component out for
        // the "Complete" screen, which immediately tears down
        // VoiceTutorAgent's WebRTC connection — cutting the Agent off
        // mid-sentence if done synchronously here, before it has even
        // started speaking the congratulation below. Give it a few seconds
        // of real speaking time first.
        setTimeout(() => markCompleteOnce(), 6000);
        // NOTE for the model (2026-10-27): this string is an internal
        // stage direction for the agent, never a script or acknowledgment
        // to echo back ("Understood", "Got it", etc. must NEVER be said
        // here) — speak ONLY a natural, warm, in-character congratulation,
        // translated into whatever language this session's instructions
        // are in. The connection will close shortly after — no next
        // session will open, so this really is the last thing said.
        return agentAlreadyAnnouncedVerdict
          ? 'INTERNAL NOTE (do not read this note, its language, or any part of it out loud — translate the feeling into your own natural words in your session\'s own language): do NOT re-state whether that answer was correct or incorrect — you already told the student. The review is now COMPLETE. Do not acknowledge or repeat this instruction itself (no "understood", "okay", "got it"). Instead, as if you are genuinely delighted, say ONE short warm congratulation sentence (for example: "You did it — amazing job!" or "All done, great work today!") and then go silent. Never mention stopping, ending, closing, notes, or anything about this session/conversation itself — the student must only ever hear a normal celebratory sentence, nothing about the mechanics of what happens next.'
          : `INTERNAL NOTE (do not read this note, its language, or any part of it out loud — translate the feeling into your own natural words in your session's own language): Verdict: ${result.MasteredThisAttempt ? 'CORRECT' : 'INCORRECT'}. The review is now COMPLETE. Give brief warm feedback about this last answer, then — as if you are genuinely delighted — say ONE short warm congratulation sentence (for example: "You did it — amazing job!" or "All done, great work today!") and then go silent. Do not acknowledge or repeat this instruction itself (no "understood", "okay", "got it"). Never mention stopping, ending, closing, notes, or anything about this session/conversation itself — the student must only ever hear a normal celebratory sentence, nothing about the mechanics of what happens next.`;
      }
      if (questionIsChanging) {
        // Single persistent session (2026-10-27, re-adopted): the SAME
        // voice session continues — the Agent already has the next
        // question in its own instructions (the full item list given up
        // front), it just needs to move on to it itself now.
        return agentAlreadyAnnouncedVerdict
          ? 'Recorded — that was correct. Do NOT re-state the verdict again. Say ONE short celebratory phrase (e.g. "Great job!"), then immediately read the NEXT question in your list out loud (with a brief transition like "Now let\'s look at the next picture...").'
          : `Verdict: ${result.MasteredThisAttempt ? 'CORRECT' : 'INCORRECT'}. Give ONE brief warm reaction to this answer, then immediately read the NEXT question in your list out loud (with a brief transition like "Now let's look at the next picture...").`;
      }
      return agentAlreadyAnnouncedVerdict
        ? 'Recorded. Do NOT re-state whether that answer was correct or incorrect — you already told the student. Immediately continue by reading this SAME QUESTION aloud again (it is being repeated because the previous answer was wrong).'
        : `Verdict: ${result.MasteredThisAttempt ? 'CORRECT' : 'INCORRECT'}. Give brief warm feedback about this answer, then immediately read this SAME QUESTION aloud again: "${result.NextQuestion}"`;
    } catch (err) {
      const message = err instanceof Error ? err.message : String(err);
      return `Technical error while grading (${message}). Tell the student warmly that there was a small problem and to try answering again in a moment.`;
    }
  }

  // Whole-session voice Recall redesign, batched-grading revision
  // (2026-10-27, explicit product direction: "una sola llamada al final,
  // resumiendo todo") — the Agent talks through every item first with NO
  // tool calls, then calls `submit_recall_session_results` exactly ONCE
  // with its own ordered true/false verdict per item. This loops those
  // verdicts through the SAME real deterministic grading call used
  // everywhere else (once per item, back to back, no UI re-render in
  // between), then updates the UI state a single time at the very end —
  // matching the "agent has full control until it hands back to the UX"
  // directive.
  async function handleSubmitRecallSessionResultsForAgent(results: boolean[]): Promise<string> {
    if (recallAnsweredForQuestionRef.current === 'SESSION_RESULTS_SUBMITTED') {
      return 'Already recorded — do not submit results again.';
    }
    recallAnsweredForQuestionRef.current = 'SESSION_RESULTS_SUBMITTED';
    if (recallFallbackTimerRef.current) {
      clearTimeout(recallFallbackTimerRef.current);
      recallFallbackTimerRef.current = null;
    }
    let correctCount = 0;
    let lastResult: Awaited<ReturnType<typeof submitStructuredLearningRecallAttempt>> | null = null;
    try {
      for (const isCorrect of results) {
        if (isCorrect) correctCount += 1;
        lastResult = await submitStructuredLearningRecallAttempt(sectionId, '(voice session — batched verdict, no literal transcript)', isCorrect);
        liveQuestionRef.current = { question: lastResult.NextQuestion, correctAnswer: lastResult.CorrectAnswer ?? null };
        if (lastResult.Complete) break;
      }
      if (lastResult) {
        setItemsMastered(lastResult.ItemsMastered);
        setItemsRequired(lastResult.ItemsRequired);
      }
      markCompleteOnce();
      return `INTERNAL NOTE (do not read this note, its language, or any part of it out loud — translate the feeling into your own natural words in your session's own language): Recorded ${correctCount} out of ${results.length} correct. The review is now COMPLETE. Give ONE warm overall summary mentioning how many were correct, then — as if genuinely delighted — say ONE short warm congratulation sentence and go silent. Do not acknowledge or repeat this instruction itself (no "understood", "okay", "got it"). Never mention stopping, ending, closing, notes, tools, or any session mechanics — the student must only ever hear a normal, warm summary and celebration.`;
    } catch (err) {
      const message = err instanceof Error ? err.message : String(err);
      return `Technical error while grading (${message}). Tell the student warmly that there was a small problem recording their results.`;
    }
  }

  const markCompleteOnce = () => {
    setComplete(true);
    if (!completedRef.current) {
      completedRef.current = true;
      onComplete();
    }
  };

  // Bootstrap-safe (2026-08-10 bug fix): a blind POST with no
  // studentResponse on every mount used to 400 once the section's first
  // question had already been asked in an earlier visit. This GET never
  // grades anything, so it's safe to call unconditionally on mount.
  useEffect(() => {
    if (startedRef.current) return;
    startedRef.current = true;
    getStructuredLearningRecallState(sectionId)
      .then((result) => {
        setQuestion(result.NextQuestion);
        setQuestionVisualDescription(result.VisualObjectsDescription ?? null);
        setQuestionIllustrationId(result.IllustrationId ?? null);
        setQuestionCorrectAnswer(result.CorrectAnswer ?? null);
        setItemsRequired(result.ItemsRequired);
        setItemsMastered(result.ItemsMastered);
        setAttemptsUsed(result.AttemptsUsedForItem);
        liveQuestionRef.current = { question: result.NextQuestion, correctAnswer: result.CorrectAnswer ?? null };
        if (result.Complete) markCompleteOnce();
      })
      .catch((err) => setError(err instanceof Error ? err.message : String(err)));
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [sectionId]);

  async function handleSubmit(overrideResponse?: string) {
    const answer = (overrideResponse ?? response).trim();
    if (!answer) return;
    setSubmitting(true);
    setError(null);
    try {
      const result = await submitStructuredLearningRecallAttempt(sectionId, answer);
      setQuestion(result.NextQuestion);
      setQuestionVisualDescription(result.VisualObjectsDescription ?? null);
      setQuestionIllustrationId(result.IllustrationId ?? null);
      setQuestionCorrectAnswer(result.CorrectAnswer ?? null);
      setItemsMastered(result.ItemsMastered);
      setItemsRequired(result.ItemsRequired);
      setAttemptsUsed(result.AttemptsUsedForItem);
      setLastMastered(result.MasteredThisAttempt);
      setResponse('');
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

  if (complete) {
    return (
      <div className="mt-3 space-y-2">
        <div className="flex items-center gap-2 rounded-xl border border-emerald-400/30 bg-emerald-500/10 p-3 text-sm text-emerald-200">
          <CheckCircle2 className="h-4 w-4" /> {t('structuredLearningCourse.recallComplete')}
        </div>
        <button
          type="button"
          onClick={async () => {
            setResettingRecall(true);
            try {
              await resetStructuredLearningRecallState(sectionId);
              completedRef.current = false;
              setComplete(false);
              setLastMastered(null);
              setAttemptsUsed(0);
              setItemsMastered(0);
              startedRef.current = false;
              setQuestion(null);
              const result = await getStructuredLearningRecallState(sectionId);
              setQuestion(result.NextQuestion);
              setQuestionVisualDescription(result.VisualObjectsDescription ?? null);
              setQuestionIllustrationId(result.IllustrationId ?? null);
              setQuestionCorrectAnswer(result.CorrectAnswer ?? null);
              setItemsRequired(result.ItemsRequired);
              startedRef.current = true;
            } catch (err) {
              setError(err instanceof Error ? err.message : String(err));
            } finally {
              setResettingRecall(false);
            }
          }}
          disabled={resettingRecall}
          className="inline-flex items-center gap-2 rounded-xl border border-white/10 bg-white/5 px-3 py-1.5 text-xs font-medium text-slate-300 hover:bg-white/10 disabled:opacity-50"
        >
          {resettingRecall ? <Loader2 className="h-3.5 w-3.5 animate-spin" /> : null}
          {t('structuredLearningCourse.recallRetestFree')}
        </button>
      </div>
    );
  }

  if (!question) {
    return <LoadingSpinner label={t('structuredLearningCourse.recallLoading')} />;
  }

  // Image-first (2026-10-25): the student can't read yet, so revealing the
  // question text before its picture is ready defeats the purpose — show
  // a friendly "drawing your picture" placeholder and hold back the
  // question/voice agent/answer box until the image is settled (loaded OR
  // permanently failed, so a real failure never blocks the student
  // forever).
  if (imageLoading && !imageSettled) {
    return (
      <div className="mt-3 space-y-3">
        <div className="flex flex-col items-center justify-center gap-3 rounded-xl border border-white/10 bg-white/5 p-8">
          <span className="text-5xl animate-bounce">🎨</span>
          <Loader2 className="h-5 w-5 animate-spin text-fuchsia-300" />
          <p className="text-sm text-slate-300">{t('structuredLearningCourse.recallPreparingImage')}</p>
        </div>
      </div>
    );
  }

  return (
    <div className="mt-3 space-y-3">
      <div className="flex items-center gap-2">
        <div className="h-1.5 flex-1 overflow-hidden rounded-full bg-white/10">
          <div
            className="h-full rounded-full bg-fuchsia-400 transition-all"
            style={{ width: `${Math.min(100, (itemsMastered / itemsRequired) * 100)}%` }}
          />
        </div>
        <span className="text-xs text-slate-400">{t('structuredLearningCourse.recallProgress', { mastered: itemsMastered, required: itemsRequired })}</span>
      </div>
      {lastMastered === true && <p className="text-xs text-emerald-300">{t('structuredLearningCourse.recallGoodJob')}</p>}
      {recallIllustrationIds && recallIllustrationIds.length > 0 ? (
        // Whole-session voice Recall redesign (2026-10-27, "mantenerlo
        // simple"): just show every item's picture at once, side by side
        // — no badges/checkmarks, the voice Agent itself tells the
        // student how they're doing out loud.
        <div className="flex flex-wrap justify-center gap-3">
          {recallIllustrationIds.map((illustrationId, index) => (
            <img
              key={illustrationId || index}
              src={apiImageUrl(`/illustrations/structured-learning/${illustrationId}/image`)}
              alt=""
              className="h-28 w-28 rounded-xl border border-white/10 object-cover"
            />
          ))}
        </div>
      ) : (
        questionImageUrl && (
          <div className="flex justify-center">
            <img
              src={questionImageUrl}
              alt=""
              className="h-40 w-40 rounded-xl border border-white/10 object-cover"
            />
          </div>
        )
      )}
      <div className="flex items-start gap-2">
        <p className="flex-1 text-sm text-slate-200">{question}</p>
        <button
          type="button"
          title={t('structuredLearningCourse.recallRegenerateButton') || 'Regenerate question'}
          onClick={async () => {
            setRegeneratingRecall(true);
            setError(null);
            try {
              await regenerateStructuredLearningRecallItems(sectionId);
              completedRef.current = false;
              setComplete(false);
              setLastMastered(null);
              setAttemptsUsed(0);
              setItemsMastered(0);
              startedRef.current = false;
              setQuestion(null);
              setQuestionImageUrl(null);
              setImageSettled(false);
              const result = await getStructuredLearningRecallState(sectionId);
              setQuestion(result.NextQuestion);
              setQuestionVisualDescription(result.VisualObjectsDescription ?? null);
              setQuestionIllustrationId(result.IllustrationId ?? null);
              setQuestionCorrectAnswer(result.CorrectAnswer ?? null);
              setItemsRequired(result.ItemsRequired);
              startedRef.current = true;
            } catch (err) {
              setError(err instanceof Error ? err.message : String(err));
            } finally {
              setRegeneratingRecall(false);
            }
          }}
          disabled={regeneratingRecall}
          className="inline-flex shrink-0 items-center gap-1 rounded-lg border border-white/10 bg-white/5 px-2 py-1 text-xs font-medium text-slate-300 hover:bg-white/10 disabled:opacity-50"
        >
          {regeneratingRecall ? <Loader2 className="h-3.5 w-3.5 animate-spin" /> : <RefreshCw className="h-3.5 w-3.5" />}
          {t('structuredLearningCourse.recallRegenerateButton') || 'Regenerate'}
        </button>
      </div>
      {submitting && (
        <div className="flex flex-col items-center justify-center gap-2 rounded-xl border border-fuchsia-400/20 bg-fuchsia-500/10 p-6 text-center">
          <span className="text-3xl animate-bounce">🤔</span>
          <p className="flex items-center gap-2 text-xs text-fuchsia-200">
            <Loader2 className="h-3.5 w-3.5 animate-spin" /> {t('structuredLearningCourse.recallGrading')}
          </p>
        </div>
      )}
      {isYoungLearner && (
        <VoiceTutorAgent
          structuredLearningSectionStepId={stepId}
          currentPromptText={question}
          recallCorrectAnswer={questionCorrectAnswer}
          onSubmitRecallAnswer={handleSubmitRecallAnswerForAgent}
          onSubmitRecallSessionResults={handleSubmitRecallSessionResultsForAgent}
          onRecallItemsLoaded={(items) => setRecallIllustrationIds(items.map((it) => it.illustrationId || ''))}
          onTranscript={handleRecallTranscript}
          startLabel={t('structuredLearningCourse.recallVoiceAnswer')}
          compact
        />
      )}
      <textarea
        value={response}
        onChange={(e) => setResponse(e.target.value)}
        rows={3}
        placeholder={t('structuredLearningCourse.recallPlaceholder')}
        className="input w-full"
      />
      <div className="flex flex-wrap items-center gap-2">
        <button
          type="button"
          onClick={() => handleSubmit()}
          disabled={submitting || !response.trim()}
          className="inline-flex items-center gap-2 rounded-xl bg-fuchsia-500 px-4 py-2 text-sm font-semibold text-white disabled:opacity-50"
        >
          {submitting ? <Loader2 className="h-4 w-4 animate-spin" /> : <Send className="h-4 w-4" />}
          {t('structuredLearningCourse.recallSubmit')}
        </button>
      </div>
    </div>
  );
}

/** Interactive Assessment — rounds of questions generated fresh one at a
 * time (StructuredLearningAssessmentEngine); a Failed round auto-starts a
 * brand-new one with different questions in the same response. */
function AssessmentPractice({
  sectionId,
  questionType,
  onComplete,
}: {
  sectionId: string;
  questionType: string;
  onComplete: () => void;
}) {
  const { t } = useTranslation();
  const completedRef = useRef(false);
  const [round, setRound] = useState<StructuredLearningAssessmentRoundState | null | undefined>(undefined);
  const [selectedOption, setSelectedOption] = useState<number | null>(null);
  const [openAnswer, setOpenAnswer] = useState('');
  const [submitting, setSubmitting] = useState(false);
  const [lastGrade, setLastGrade] = useState<{ Correctness: string; Feedback: string } | null>(null);
  const [roundResult, setRoundResult] = useState<{ Passed: boolean; FinalScore: number } | null>(null);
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
    getActiveStructuredLearningAssessmentRound(sectionId)
      .then((active) => setRound(active))
      .catch((err) => setError(err instanceof Error ? err.message : String(err)));
  }, [sectionId]);

  async function handleStart() {
    setSubmitting(true);
    setError(null);
    try {
      const state = await startStructuredLearningAssessmentRound(sectionId);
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
      const result = await submitStructuredLearningAssessmentAnswer(round.CurrentQuestion.StructuredLearningAssessmentQuestionAttemptId, answer);
      setLastGrade(result.Grade);
      setSelectedOption(null);
      setOpenAnswer('');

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
          setRound({ ...round, CurrentQuestion: null, Status: result.Passed ? 'Passed' : 'Failed', FinalScore: result.FinalScore ?? null });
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
    return <LoadingSpinner label={t('structuredLearningCourse.assessmentLoading')} />;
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
        {t('structuredLearningCourse.assessmentStart')}
      </button>
    );
  }

  if (!round.CurrentQuestion) {
    return (
      <div className={`mt-3 rounded-xl border p-4 text-sm ${passed ? 'border-emerald-400/30 bg-emerald-500/10 text-emerald-200' : 'border-red-400/30 bg-red-500/10 text-red-200'}`}>
        <p className="font-semibold">{passed ? t('structuredLearningCourse.assessmentPassed') : t('structuredLearningCourse.assessmentFailed')}</p>
        {(roundResult?.FinalScore ?? round.FinalScore) != null && (
          <p className="mt-0.5 text-xs">{t('structuredLearningCourse.assessmentScoreLabel', { score: roundResult?.FinalScore ?? round.FinalScore })}</p>
        )}
        {passed && (
          <button type="button" onClick={handleStart} className="mt-2 text-xs font-medium underline">
            {t('structuredLearningCourse.assessmentRetry')}
          </button>
        )}
      </div>
    );
  }

  const q = round.CurrentQuestion;
  const gradeColor =
    lastGrade?.Correctness === 'Correct'
      ? 'border-emerald-400/30 bg-emerald-500/10 text-emerald-200'
      : lastGrade?.Correctness === 'PartiallyCorrect'
        ? 'border-amber-400/30 bg-amber-500/10 text-amber-200'
        : 'border-red-400/30 bg-red-500/10 text-red-200';

  return (
    <div className="mt-3 space-y-3">
      <p className="text-xs text-slate-400">
        {t('structuredLearningCourse.assessmentQuestionOf', { index: q.QuestionIndex, total: round.TotalQuestions, round: round.RoundNumber })}
      </p>
      <p className="text-sm text-slate-200">{q.QuestionText}</p>

      {lastGrade && <div className={`rounded-lg border p-2.5 text-xs ${gradeColor}`}>{lastGrade.Feedback}</div>}

      {questionType === 'MultipleChoice' && q.Options ? (
        <div className="space-y-2">
          {q.Options.map((opt, index) => (
            <label
              key={index}
              className={`flex cursor-pointer items-center gap-2 rounded-lg border p-2.5 text-sm ${
                selectedOption === index ? 'border-emerald-400/60 bg-emerald-500/10 text-white' : 'border-white/10 bg-white/[0.02] text-slate-300'
              }`}
            >
              <input
                type="radio"
                name={`sl-assessment-${q.StructuredLearningAssessmentQuestionAttemptId}`}
                checked={selectedOption === index}
                onChange={() => setSelectedOption(index)}
                className="h-4 w-4"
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
          placeholder={t('structuredLearningCourse.assessmentAnswerPlaceholder')}
          className="input w-full"
        />
      )}

      <button
        type="button"
        onClick={handleSubmitAnswer}
        disabled={submitting}
        className="inline-flex items-center gap-2 rounded-xl bg-emerald-500 px-4 py-2 text-sm font-semibold text-white disabled:opacity-50"
      >
        {submitting ? <Loader2 className="h-4 w-4 animate-spin" /> : <Send className="h-4 w-4" />}
        {t('structuredLearningCourse.assessmentSubmit')}
      </button>
    </div>
  );
}
