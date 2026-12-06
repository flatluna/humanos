import { useEffect, useId, useState } from 'react';
import { Dumbbell, Loader2, CheckCircle2, AlertTriangle, HelpCircle, XCircle, History, X, Copy, Info, Sparkles, Mic, Phone, Trash2 } from 'lucide-react';
import {
  getOrCreateStructuredLearningWorkplacePractice,
  submitStructuredLearningWorkplacePracticeAttempt,
  listStructuredLearningWorkplacePracticeAttempts,
  improveStructuredLearningWorkplacePracticeAttempt,
  listStructuredLearningWorkplacePracticeHistory,
  getStructuredLearningWorkplacePracticeHistoryItem,
  deleteStructuredLearningWorkplacePracticeHistoryItem,
  deleteStructuredLearningWorkplacePracticeAttempt,
  WorkplacePracticeScenarioRequiredError,
  type WorkplacePracticeDto,
  type WorkplacePracticeAttemptDto,
  type WorkplacePracticeHistorySummary,
  type WorkplacePracticeCriterion,
  type WorkplacePracticeCriterionStatus,
  type WorkplacePracticeMode,
} from '../api/structuredLearningRuntimeApi';
import WorkplacePracticeVoiceModal from './WorkplacePracticeVoiceModal';

const STATUS_STYLE: Record<WorkplacePracticeCriterionStatus, { icon: typeof CheckCircle2; className: string }> = {
  Demonstrated: { icon: CheckCircle2, className: 'text-emerald-600 dark:text-emerald-400' },
  PartiallyDemonstrated: { icon: AlertTriangle, className: 'text-amber-600 dark:text-amber-400' },
  NotDemonstrated: { icon: XCircle, className: 'text-red-600 dark:text-red-400' },
  InsufficientEvidence: { icon: HelpCircle, className: 'text-slate-500 dark:text-slate-400' },
};

const STATUS_LABEL: Record<WorkplacePracticeCriterionStatus, { en: string; es: string }> = {
  Demonstrated: { en: 'Demonstrated', es: 'Demostrado' },
  PartiallyDemonstrated: { en: 'Partially demonstrated', es: 'Parcialmente demostrado' },
  NotDemonstrated: { en: 'Not demonstrated', es: 'No demostrado' },
  InsufficientEvidence: { en: 'Insufficient evidence', es: 'Evidencia insuficiente' },
};

function AttemptResult({ attempt, criteria, isEn, onDelete }: { attempt: WorkplacePracticeAttemptDto; criteria?: WorkplacePracticeCriterion[]; isEn: boolean; onDelete?: (attemptId: string) => void }) {
  // Splits the assembled transcript ("Learner: ...\nCounterpart: ...") into turns so Student vs
  // AI Agent can be shown as clearly separated, distinctly colored blocks instead of one wall of
  // text (2026-11-24).
  const transcriptTurns = (() => {
    if (!attempt.SubmittedEvidenceText) return null;
    const lines = attempt.SubmittedEvidenceText.split('\n').filter((l) => l.trim());
    const turns = lines
      .map((line) => {
        const match = line.match(/^(Learner|Estudiante|Counterpart|Contraparte)\s*:\s*(.*)$/);
        if (!match) return null;
        const isStudent = match[1] === 'Learner' || match[1] === 'Estudiante';
        return { isStudent, text: match[2] };
      })
      .filter((t): t is { isStudent: boolean; text: string } => t !== null);
    return turns.length > 0 ? turns : null;
  })();

  return (
    <div className="space-y-4 rounded-2xl border border-slate-200 p-5 dark:border-white/10">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <h4 className="font-semibold">{isEn ? `Attempt ${attempt.AttemptNumber}` : `Intento ${attempt.AttemptNumber}`}</h4>
        <div className="flex items-center gap-2">
          <span className="text-xs text-slate-500 dark:text-slate-400">{new Date(attempt.SubmittedAt).toLocaleString()}</span>
          {onDelete && (
            <button
              type="button"
              onClick={() => onDelete(attempt.AttemptId)}
              title={isEn ? 'Delete this attempt' : 'Borrar este intento'}
              className="rounded-lg p-1 text-slate-400 hover:bg-red-500/10 hover:text-red-500 transition-colors cursor-pointer dark:text-slate-500 dark:hover:text-red-300"
            >
              <Trash2 className="h-3.5 w-3.5" />
            </button>
          )}
        </div>
      </div>

      {attempt.RequiresHumanReview && (
        <div className="flex items-start gap-2 rounded-xl border border-amber-300 bg-amber-50 p-3 text-sm text-amber-800 dark:border-amber-500/30 dark:bg-amber-500/10 dark:text-amber-200">
          <AlertTriangle className="mt-0.5 h-4 w-4 shrink-0" />
          <div>
            <p className="font-semibold">{isEn ? 'A human should review this attempt' : 'Un humano debe revisar este intento'}</p>
            {attempt.HumanReviewReason && <p className="mt-1">{attempt.HumanReviewReason}</p>}
          </div>
        </div>
      )}

      {attempt.SubmittedEvidenceText && (
        <div className="rounded-xl border border-slate-200 bg-slate-50 p-4 dark:border-white/10 dark:bg-white/[0.03]">
          <h5 className="mb-2 text-sm font-semibold">{isEn ? 'Your submission' : 'Tu respuesta'}</h5>
          {transcriptTurns ? (
            <div className="space-y-2">
              {transcriptTurns.map((turn, i) => (
                <div
                  key={i}
                  className={`rounded-lg border p-2.5 text-sm leading-6 ${
                    turn.isStudent
                      ? 'border-indigo-300 bg-indigo-50 text-indigo-900 dark:border-indigo-400/30 dark:bg-indigo-500/10 dark:text-indigo-100'
                      : 'border-teal-300 bg-teal-50 text-teal-900 dark:border-teal-400/30 dark:bg-teal-500/10 dark:text-teal-100'
                  }`}
                >
                  <span
                    className={`mr-2 text-xs font-semibold uppercase tracking-wide ${
                      turn.isStudent ? 'text-indigo-600 dark:text-indigo-300' : 'text-teal-600 dark:text-teal-300'
                    }`}
                  >
                    {turn.isStudent ? (isEn ? 'Student' : 'Estudiante') : isEn ? 'AI Agent' : 'Agente IA'}
                  </span>
                  {turn.text}
                </div>
              ))}
            </div>
          ) : (
            <p className="whitespace-pre-wrap text-sm leading-6 text-slate-600 dark:text-slate-300">{attempt.SubmittedEvidenceText}</p>
          )}
        </div>
      )}

      <ul className="space-y-3">
        {attempt.CriteriaResults.map((result) => {
          const { icon: Icon, className } = STATUS_STYLE[result.Status];
          const criterionName = criteria?.find((c) => c.CriterionId === result.CriterionId)?.Name;
          return (
            <li key={result.CriterionId} className="rounded-xl bg-slate-50 p-3 dark:bg-white/[0.03]">
              {criterionName && <p className="mb-1 text-sm font-semibold text-sky-600 dark:text-sky-300">{criterionName}</p>}
              <div className="flex items-center gap-2">
                <Icon className={`h-4 w-4 shrink-0 ${className}`} />
                <span className={`text-sm font-semibold ${className}`}>{STATUS_LABEL[result.Status][isEn ? 'en' : 'es']}</span>
                {typeof result.Score === 'number' && (
                  <span className="rounded-full bg-slate-200 px-2 py-0.5 text-xs font-bold text-slate-800 dark:bg-slate-700/60 dark:text-white">{result.Score}/10</span>
                )}
              </div>
              {result.Observation && <p className="mt-1 text-sm leading-6">{result.Observation}</p>}
              {result.EvidenceExcerpt && (
                <p className="mt-1 rounded-lg bg-white p-2 text-xs italic text-slate-600 dark:bg-slate-900 dark:text-slate-300">
                  &ldquo;{result.EvidenceExcerpt}&rdquo;
                </p>
              )}
              {result.ImprovementFeedback && <p className="mt-1 text-sm text-slate-600 dark:text-slate-300">{result.ImprovementFeedback}</p>}
            </li>
          );
        })}
      </ul>

      <section className="rounded-xl bg-teal-50 p-4 dark:bg-teal-500/10">
        <h5 className="mb-1 text-sm font-semibold text-teal-800 dark:text-teal-200">{isEn ? 'Overall feedback' : 'Retroalimentaci\u00f3n general'}</h5>
        <p className="text-sm leading-6 whitespace-pre-wrap">{attempt.OverallFeedback}</p>
      </section>

      {attempt.Strengths.length > 0 && (
        <section>
          <h5 className="mb-1 text-sm font-semibold">{isEn ? 'Strengths' : 'Fortalezas'}</h5>
          <ul className="list-disc space-y-1 pl-5 text-sm">{attempt.Strengths.map((s, i) => <li key={i}>{s}</li>)}</ul>
        </section>
      )}
      {attempt.ImprovementAreas.length > 0 && (
        <section>
          <h5 className="mb-1 text-sm font-semibold">{isEn ? 'Areas to improve' : '\u00c1reas a mejorar'}</h5>
          <ul className="list-disc space-y-1 pl-5 text-sm">{attempt.ImprovementAreas.map((s, i) => <li key={i}>{s}</li>)}</ul>
        </section>
      )}
      {attempt.SuggestedNextAttempt && (
        <p className="text-sm italic text-slate-600 dark:text-slate-300">{attempt.SuggestedNextAttempt}</p>
      )}
    </div>
  );
}

/** "Practice My Workplace Application" — repeatable practice with AI feedback, placed after
 *  Assessment. NOT a formal assessment, NOT mastery: see backend
 *  StructuredLearningWorkplacePracticeFeedbackAgent remarks. Reuses the already-generated
 *  Workplace Scenario as grounding; never generates a new one. */
export function WorkplacePracticeStep({
  sectionId, personId, isEn,
}: {
  sectionId: string;
  personId: string;
  isEn: boolean;
}) {
  const [practice, setPractice] = useState<WorkplacePracticeDto | null>(null);
  const [attempts, setAttempts] = useState<WorkplacePracticeAttemptDto[]>([]);
  const [loading, setLoading] = useState(false);
  const [submitting, setSubmitting] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [needsScenarioFirst, setNeedsScenarioFirst] = useState(false);
  const [evidenceText, setEvidenceText] = useState('');
  const [improving, setImproving] = useState(false);
  const [improveChanges, setImproveChanges] = useState<string[] | null>(null);
  const [showHistory, setShowHistory] = useState(false);
  const [caseHistory, setCaseHistory] = useState<WorkplacePracticeHistorySummary[]>([]);
  const [isCaseHistoryOpen, setIsCaseHistoryOpen] = useState(false);
  const [selectedCaseId, setSelectedCaseId] = useState<string | null>(null);
  const [caseHistoryLoading, setCaseHistoryLoading] = useState(false);
  const [showCustomScenarioForm, setShowCustomScenarioForm] = useState(false);
  const [customScenarioAudience, setCustomScenarioAudience] = useState('');
  const [customScenarioContext, setCustomScenarioContext] = useState('');
  const [isVoiceSessionOpen, setIsVoiceSessionOpen] = useState(false);
  // Lets the learner override the Designer Agent's automatic modality choice (2026-11-25) —
  // 'Auto' keeps the existing AI-decided behavior.
  const [selectedModality, setSelectedModality] = useState<'Auto' | 'Text' | 'Voice'>('Auto');
  const inputId = useId();

  async function loadCaseHistory() {
    try {
      const list = await listStructuredLearningWorkplacePracticeHistory(sectionId, personId);
      setCaseHistory(list);
    } catch {
      // Non-fatal: the past-cases panel simply stays empty if this fails.
    }
  }

  useEffect(() => {
    void loadCaseHistory();
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [sectionId, personId]);

  async function viewCaseHistoryItem(practiceId: string) {
    if (caseHistoryLoading) return;
    setCaseHistoryLoading(true);
    setError(null);
    try {
      const result = await getStructuredLearningWorkplacePracticeHistoryItem(sectionId, personId, practiceId);
      setPractice(result);
      setEvidenceText('');
      setSelectedCaseId(practiceId);
      setIsCaseHistoryOpen(false);
      const history = await listStructuredLearningWorkplacePracticeAttempts(practiceId, personId);
      setAttempts(history);
    } catch (err) {
      setError(err instanceof Error ? err.message : String(err));
    } finally {
      setCaseHistoryLoading(false);
    }
  }

  // Deletes one past practice case (2026-11-25) — if it's the one currently open, clears the view.
  async function deleteCaseHistoryItem(practiceId: string) {
    if (!window.confirm(isEn ? 'Delete this practice case and all of its attempts? This cannot be undone.' : '¿Borrar este caso de práctica y todos sus intentos? Esto no se puede deshacer.')) return;
    setCaseHistoryLoading(true);
    setError(null);
    try {
      await deleteStructuredLearningWorkplacePracticeHistoryItem(sectionId, personId, practiceId);
      if (selectedCaseId === practiceId || practice?.PracticeId === practiceId) {
        setPractice(null);
        setAttempts([]);
        setSelectedCaseId(null);
      }
      await loadCaseHistory();
    } catch (err) {
      setError(err instanceof Error ? err.message : String(err));
    } finally {
      setCaseHistoryLoading(false);
    }
  }

  // Deletes one individual attempt (2026-11-25) — the practice case and its other attempts stay.
  async function deleteAttempt(attemptId: string) {
    if (!practice) return;
    if (!window.confirm(isEn ? 'Delete this attempt? This cannot be undone.' : '¿Borrar este intento? Esto no se puede deshacer.')) return;
    setError(null);
    try {
      await deleteStructuredLearningWorkplacePracticeAttempt(practice.PracticeId, personId, attemptId);
      setAttempts((prev) => prev.filter((a) => a.AttemptId !== attemptId));
      void loadCaseHistory();
    } catch (err) {
      setError(err instanceof Error ? err.message : String(err));
    }
  }

  async function startOrLoadPractice(forceNewCase = false, userScenarioContext?: string) {
    setLoading(true);
    setError(null);
    setNeedsScenarioFirst(false);
    try {
      const result = await getOrCreateStructuredLearningWorkplacePractice(
        sectionId, personId, selectedModality === 'Auto' ? undefined : selectedModality, forceNewCase, userScenarioContext
      );
      setPractice(result);
      setEvidenceText('');
      setSelectedCaseId(null);
      setShowCustomScenarioForm(false);
      setCustomScenarioAudience('');
      setCustomScenarioContext('');
      const history = forceNewCase ? [] : await listStructuredLearningWorkplacePracticeAttempts(result.PracticeId, personId);
      setAttempts(history);
      void loadCaseHistory();
    } catch (err) {
      if (err instanceof WorkplacePracticeScenarioRequiredError) {
        setNeedsScenarioFirst(true);
      } else {
        setError(err instanceof Error ? err.message : String(err));
      }
    } finally {
      setLoading(false);
    }
  }

  function submitCustomScenario() {
    const trimmedContext = customScenarioContext.trim();
    if (!trimmedContext) return;
    const audience = customScenarioAudience.trim();
    const combined = audience ? `Audience: ${audience}. Scenario: ${trimmedContext}` : trimmedContext;
    void startOrLoadPractice(true, combined);
  }

  async function submitAttempt() {
    if (!practice || !evidenceText.trim() || submitting) return;
    setSubmitting(true);
    setError(null);
    try {
      const result = await submitStructuredLearningWorkplacePracticeAttempt(practice.PracticeId, personId, evidenceText.trim());
      setAttempts((previous) => [...previous, result]);
      setEvidenceText('');
      setImproveChanges(null);
    } catch (err) {
      setError(err instanceof Error ? err.message : String(err));
    } finally {
      setSubmitting(false);
    }
  }

  // Voice/Audio practice — the modal hands back the assembled transcript, which is submitted
  // through the exact same grading pipeline as typed text (2026-11-24).
  async function submitVoiceTranscriptAsEvidence(transcriptText: string) {
    setIsVoiceSessionOpen(false);
    if (!practice || submitting) return;
    setSubmitting(true);
    setError(null);
    try {
      const result = await submitStructuredLearningWorkplacePracticeAttempt(practice.PracticeId, personId, transcriptText);
      setAttempts((previous) => [...previous, result]);
      setImproveChanges(null);
    } catch (err) {
      setError(err instanceof Error ? err.message : String(err));
    } finally {
      setSubmitting(false);
    }
  }

  // "Copy my last submission" — pure client-side prefill, no AI call (2026-11-24).
  function copyLastSubmission() {
    if (attempts.length === 0) return;
    setEvidenceText(attempts[attempts.length - 1].SubmittedEvidenceText);
    setImproveChanges(null);
  }

  // "Improve with AI" — rewrites the last attempt into a stronger, editable draft using its own
  // feedback. Never auto-submitted (2026-11-24).
  async function improveLastSubmission() {
    if (!practice || attempts.length === 0 || improving) return;
    setImproving(true);
    setError(null);
    try {
      const draft = await improveStructuredLearningWorkplacePracticeAttempt(practice.PracticeId, personId);
      setEvidenceText(draft.ImprovedDraftText);
      setImproveChanges(draft.ChangesMade);
    } catch (err) {
      setError(err instanceof Error ? err.message : String(err));
    } finally {
      setImproving(false);
    }
  }

  // "Past practices" modal is shared across both the empty-state (no practice loaded yet) and
  // the loaded-practice views, so it must be defined once here and rendered in both branches —
  // otherwise clicking the button before any practice is loaded silently does nothing.
  const caseHistoryModal = isCaseHistoryOpen && (
    <div className="fixed inset-0 z-50 flex items-center justify-center bg-slate-950/70 p-4 backdrop-blur-sm" role="dialog" aria-modal="true" aria-label={isEn ? 'Past practices' : 'Pr\u00e1cticas anteriores'}>
      <div className="max-h-[80vh] w-full max-w-lg overflow-y-auto rounded-2xl bg-white shadow-2xl dark:bg-slate-900">
        <header className="sticky top-0 flex items-center justify-between border-b border-slate-200 bg-white p-4 dark:border-white/10 dark:bg-slate-900">
          <h3 className="flex items-center gap-2 font-bold"><History className="h-4 w-4 text-indigo-600 dark:text-indigo-300" />{isEn ? 'Past practices' : 'Pr\u00e1cticas anteriores'}</h3>
          <button type="button" onClick={() => setIsCaseHistoryOpen(false)} aria-label={isEn ? 'Close' : 'Cerrar'} className="rounded-lg p-2 hover:bg-slate-100 dark:hover:bg-white/10"><X className="h-5 w-5" /></button>
        </header>
        <div className="space-y-2 p-3">
          {caseHistory.length === 0 && <p className="p-3 text-center text-sm text-slate-500 dark:text-slate-400">{isEn ? 'No past practice cases yet.' : 'A\u00fan no hay casos de pr\u00e1ctica anteriores.'}</p>}
          {caseHistory.map((item) => (
            <div
              key={item.PracticeId}
              className={`group relative w-full rounded-xl border p-3 transition-colors ${
                selectedCaseId === item.PracticeId
                  ? 'border-indigo-400 bg-indigo-50 dark:border-indigo-400/50 dark:bg-indigo-500/10'
                  : 'border-slate-200 hover:bg-slate-50 dark:border-white/10 dark:hover:bg-white/5'
              }`}
            >
              <button
                type="button"
                disabled={caseHistoryLoading}
                onClick={() => viewCaseHistoryItem(item.PracticeId)}
                className="w-full cursor-pointer text-left disabled:opacity-50"
              >
                <div className="flex items-center justify-between gap-2 pr-6">
                  <span className="truncate text-sm font-semibold">{item.PracticeTitle}</span>
                  <span className="shrink-0 text-xs text-slate-400">{item.AttemptCount} {isEn ? 'attempts' : 'intentos'}</span>
                </div>
                <p className="mt-1 text-[11px] text-slate-400">{new Date(item.CreatedDate).toLocaleString()}</p>
              </button>
              <button
                type="button"
                onClick={(e) => { e.stopPropagation(); void deleteCaseHistoryItem(item.PracticeId); }}
                disabled={caseHistoryLoading}
                title={isEn ? 'Delete this practice case' : 'Borrar este caso de práctica'}
                className="absolute right-2 top-2 rounded-lg p-1 text-slate-400 hover:bg-red-500/10 hover:text-red-500 transition-colors cursor-pointer disabled:opacity-50 dark:text-slate-500 dark:hover:text-red-300"
              >
                <Trash2 className="h-3.5 w-3.5" />
              </button>
            </div>
          ))}
        </div>
      </div>
    </div>
  );

  // Transparency badge (2026-11-24): shows the learner why this practice looks the way it does —
  // a real workplace deliverable, an AI-invented communication situation (used when the Engram is
  // foundational/conceptual and has no natural workplace artifact), or their own custom scenario.
  function practiceModeBadge(mode: WorkplacePracticeMode | undefined) {
    if (!mode) return null;
    const label =
      mode === 'WorkplaceArtifact'
        ? (isEn ? 'Workplace deliverable' : 'Entregable laboral')
        : mode === 'UserDefined'
        ? (isEn ? 'Your scenario' : 'Tu escenario')
        : (isEn ? 'AI-generated scenario' : 'Escenario generado por IA');
    return (
      <span className="inline-flex items-center rounded-full border border-indigo-300 bg-indigo-50 px-2.5 py-0.5 text-[10px] font-semibold uppercase tracking-wide text-indigo-700 dark:border-indigo-400/30 dark:bg-indigo-500/10 dark:text-indigo-200">
        {label}
      </span>
    );
  }

  // "Create your own scenario" (2026-11-24): a short, bounded form (audience + context) rather than
  // a blank page — the learner's input is sent as UserScenarioContext so the Designer Agent grounds
  // a brand-new case in both this input and the section's taught content.
  const customScenarioForm = showCustomScenarioForm && (
    <div className="rounded-2xl border border-indigo-300 bg-indigo-50/60 p-4 space-y-3 dark:border-indigo-400/30 dark:bg-indigo-500/5">
      <p className="text-sm font-semibold">{isEn ? 'Create your own practice scenario' : 'Crea tu propio escenario de pr\u00e1ctica'}</p>
      <div>
        <label className="mb-1 block text-xs font-semibold text-slate-600 dark:text-slate-300">
          {isEn ? 'Who are you explaining this to? (optional)' : '\u00bfA qui\u00e9n se lo explicas? (opcional)'}
        </label>
        <input
          type="text"
          value={customScenarioAudience}
          onChange={(event) => setCustomScenarioAudience(event.target.value)}
          placeholder={isEn ? 'e.g. executives, software engineers, a customer...' : 'ej. ejecutivos, ingenieros de software, un cliente...'}
          className="w-full rounded-lg border border-slate-300 bg-white p-2.5 text-sm focus:border-indigo-500 focus:outline-none dark:border-white/20 dark:bg-slate-900"
        />
      </div>
      <div>
        <label className="mb-1 block text-xs font-semibold text-slate-600 dark:text-slate-300">
          {isEn ? 'Describe the situation' : 'Describe la situaci\u00f3n'}
        </label>
        <textarea
          value={customScenarioContext}
          onChange={(event) => setCustomScenarioContext(event.target.value)}
          rows={3}
          maxLength={600}
          placeholder={isEn ? 'e.g. Explain why the McCulloch-Pitts neuron matters to a group of new engineers...' : 'ej. Explica por qu\u00e9 importa la neurona de McCulloch-Pitts a un grupo de ingenieros nuevos...'}
          className="w-full resize-y rounded-lg border border-slate-300 bg-white p-2.5 text-sm focus:border-indigo-500 focus:outline-none dark:border-white/20 dark:bg-slate-900"
        />
      </div>
      <div className="flex justify-end gap-2">
        <button
          type="button"
          onClick={() => setShowCustomScenarioForm(false)}
          className="rounded-lg px-3 py-2 text-xs font-semibold text-slate-600 hover:bg-slate-100 dark:text-slate-300 dark:hover:bg-white/5"
        >
          {isEn ? 'Cancel' : 'Cancelar'}
        </button>
        <button
          type="button"
          onClick={submitCustomScenario}
          disabled={loading || !customScenarioContext.trim()}
          className="inline-flex items-center gap-2 rounded-lg bg-indigo-600 px-4 py-2 text-xs font-semibold text-white hover:bg-indigo-700 disabled:cursor-not-allowed disabled:opacity-50"
        >
          {loading ? <Loader2 className="h-3.5 w-3.5 animate-spin" /> : null}
          {isEn ? 'Create scenario' : 'Crear escenario'}
        </button>
      </div>
    </div>
  );

  if (!practice) {
    return (
      <div className="mt-4 space-y-4 rounded-3xl border border-indigo-200 bg-gradient-to-br from-indigo-50 via-white to-slate-50 p-6 sm:p-8 dark:border-indigo-500/30 dark:from-indigo-500/10 dark:via-slate-950 dark:to-slate-900">
        <div className="flex items-start gap-3">
          <Dumbbell className="mt-1 h-6 w-6 shrink-0 text-indigo-600 dark:text-indigo-300" />
          <div>
            <h3 className="text-xl font-bold">{isEn ? 'Practice My Workplace Application' : 'Practicar mi aplicaci\u00f3n laboral'}</h3>
            <p className="mt-2 text-sm leading-6 text-slate-600 dark:text-slate-300">
              {isEn
                ? 'Get AI feedback on your own work — this is practice, not a formal evaluation. You can repeat it as many times as you like.'
                : 'Recibe retroalimentaci\u00f3n de la IA sobre tu propio trabajo \u2014 esto es pr\u00e1ctica, no una evaluaci\u00f3n formal. Puedes repetirla las veces que quieras.'}
            </p>
          </div>
        </div>
        {needsScenarioFirst && (
          <p className="rounded-xl border border-amber-300 bg-amber-50 p-3 text-sm text-amber-800 dark:border-amber-500/30 dark:bg-amber-500/10 dark:text-amber-200">
            {isEn
              ? 'Go back to the "In Your Role" step and generate your Workplace Scenario first — this practice is built on it.'
              : 'Regresa al paso "En tu puesto" y genera primero tu aplicaci\u00f3n laboral \u2014 esta pr\u00e1ctica se construye sobre ese resultado.'}
          </p>
        )}
        {error && <p role="alert" className="text-sm text-red-600 dark:text-red-300">{error}</p>}
        <div className="flex flex-wrap items-center gap-2 rounded-xl border border-slate-200 bg-slate-50 p-2 dark:border-white/10 dark:bg-white/[0.03]">
          <span className="px-1 text-[11px] font-semibold uppercase tracking-wide text-slate-500 dark:text-slate-400">{isEn ? 'Practice mode' : 'Modo de pr\u00e1ctica'}</span>
          {(['Auto', 'Text', 'Voice'] as const).map((m) => (
            <button
              key={m}
              type="button"
              onClick={() => setSelectedModality(m)}
              className={`rounded-lg px-3 py-1.5 text-xs font-semibold transition-colors cursor-pointer ${
                selectedModality === m
                  ? 'bg-indigo-600 text-white'
                  : 'text-slate-600 hover:bg-slate-200 dark:text-slate-300 dark:hover:bg-white/10'
              }`}
            >
              {m === 'Auto' ? (isEn ? 'Auto (recommended)' : 'Autom\u00e1tico (recomendado)') : m === 'Text' ? (isEn ? 'Text' : 'Texto') : (isEn ? 'Voice call' : 'Llamada de voz')}
            </button>
          ))}
        </div>
        <div className="flex flex-wrap gap-3">
          <button
            type="button"
            onClick={() => startOrLoadPractice(false)}
            disabled={loading}
            className="inline-flex items-center justify-center gap-2 rounded-xl bg-indigo-600 px-5 py-3 text-sm font-semibold text-white hover:bg-indigo-700 disabled:cursor-not-allowed disabled:opacity-50"
          >
            {loading ? <Loader2 className="h-4 w-4 animate-spin" /> : <Dumbbell className="h-4 w-4" />}
            {isEn ? 'Start practice' : 'Iniciar pr\u00e1ctica'}
          </button>
          {caseHistory.length > 0 && (
            <button
              type="button"
              onClick={() => setIsCaseHistoryOpen(true)}
              className="inline-flex items-center gap-2 rounded-xl border border-indigo-300 px-4 py-3 text-xs font-semibold text-indigo-700 hover:bg-indigo-50 dark:border-indigo-500/40 dark:text-indigo-300 dark:hover:bg-indigo-500/10"
            >
              <History className="h-3.5 w-3.5" />
              {isEn ? `Past practices (${caseHistory.length})` : `Pr\u00e1cticas anteriores (${caseHistory.length})`}
            </button>
          )}
          <button
            type="button"
            onClick={() => setShowCustomScenarioForm((v) => !v)}
            className="inline-flex items-center gap-2 rounded-xl border border-indigo-300 px-4 py-3 text-xs font-semibold text-indigo-700 hover:bg-indigo-50 dark:border-indigo-500/40 dark:text-indigo-300 dark:hover:bg-indigo-500/10"
          >
            {isEn ? 'Create your own scenario' : 'Crea tu propio escenario'}
          </button>
        </div>
        {customScenarioForm}
        {caseHistoryModal}
      </div>
    );
  }

  return (
    <div className="mt-4 space-y-6 text-slate-800 dark:text-slate-200">
      <div className="rounded-3xl border border-indigo-200 bg-gradient-to-br from-indigo-50 via-white to-slate-50 p-6 sm:p-8 dark:border-indigo-500/30 dark:from-indigo-500/10 dark:via-slate-950 dark:to-slate-900 space-y-4">
        <div className="flex items-start justify-between gap-3">
          <div className="flex items-start gap-3">
            <Dumbbell className="mt-1 h-6 w-6 shrink-0 text-indigo-600 dark:text-indigo-300" />
            <div>
              <div className="flex items-center gap-2">
                <h3 className="text-xl font-bold">{practice.PracticeTitle}</h3>
                {practiceModeBadge(practice.PracticeMode)}
              </div>
              <p className="mt-1 text-xs font-semibold uppercase tracking-wide text-indigo-700 dark:text-indigo-300">
                {isEn ? 'Practice with AI feedback — not a formal evaluation' : 'Pr\u00e1ctica con retroalimentaci\u00f3n de IA \u2014 no es una evaluaci\u00f3n formal'}
              </p>
            </div>
          </div>
          <button
            type="button"
            onClick={() => setShowCustomScenarioForm((v) => !v)}
            className="inline-flex shrink-0 items-center gap-2 rounded-xl border border-indigo-300 px-3 py-2 text-xs font-semibold text-indigo-700 hover:bg-indigo-50 dark:border-indigo-500/40 dark:text-indigo-300 dark:hover:bg-indigo-500/10"
          >
            {isEn ? 'Create your own scenario' : 'Crea tu propio escenario'}
          </button>
          <button
            type="button"
            onClick={() => startOrLoadPractice(true)}
            disabled={loading}
            title={isEn ? 'Generate a different workplace case to practice with' : 'Genera un caso laboral distinto para practicar'}
            className="inline-flex shrink-0 items-center gap-2 rounded-xl border border-indigo-300 px-3 py-2 text-xs font-semibold text-indigo-700 hover:bg-indigo-50 disabled:cursor-not-allowed disabled:opacity-50 dark:border-indigo-500/40 dark:text-indigo-300 dark:hover:bg-indigo-500/10"
          >
            {loading ? <Loader2 className="h-3.5 w-3.5 animate-spin" /> : null}
            {isEn ? 'Practice with a new case' : 'Practicar con un caso nuevo'}
          </button>
          {caseHistory.length > 0 && (
            <button
              type="button"
              onClick={() => setIsCaseHistoryOpen(true)}
              title={isEn ? `Past practices (${caseHistory.length})` : `Pr\u00e1cticas anteriores (${caseHistory.length})`}
              className="inline-flex shrink-0 items-center gap-2 rounded-xl border border-indigo-300 px-3 py-2 text-xs font-semibold text-indigo-700 hover:bg-indigo-50 dark:border-indigo-500/40 dark:text-indigo-300 dark:hover:bg-indigo-500/10"
            >
              <History className="h-3.5 w-3.5" />
              {isEn ? `Past practices (${caseHistory.length})` : `Pr\u00e1cticas anteriores (${caseHistory.length})`}
            </button>
          )}
        </div>

        {customScenarioForm}

        <div className="flex flex-wrap items-center gap-2 rounded-xl border border-slate-200 bg-slate-50 p-2 dark:border-white/10 dark:bg-white/[0.03]">
          <span className="px-1 text-[11px] font-semibold uppercase tracking-wide text-slate-500 dark:text-slate-400">{isEn ? 'Practice mode' : 'Modo de pr\u00e1ctica'}</span>
          {(['Auto', 'Text', 'Voice'] as const).map((m) => (
            <button
              key={m}
              type="button"
              onClick={() => setSelectedModality(m)}
              className={`rounded-lg px-3 py-1.5 text-xs font-semibold transition-colors cursor-pointer ${
                selectedModality === m
                  ? 'bg-indigo-600 text-white'
                  : 'text-slate-600 hover:bg-slate-200 dark:text-slate-300 dark:hover:bg-white/10'
              }`}
            >
              {m === 'Auto' ? (isEn ? 'Auto (recommended)' : 'Autom\u00e1tico (recomendado)') : m === 'Text' ? (isEn ? 'Text' : 'Texto') : (isEn ? 'Voice call' : 'Llamada de voz')}
            </button>
          ))}
          <span className="px-1 text-[10px] text-slate-400">{isEn ? 'Applies to the next new case you generate' : 'Aplica al pr\u00f3ximo caso nuevo que generes'}</span>
        </div>

        {selectedCaseId && (
          <div className="rounded-xl border border-amber-300 bg-amber-50 px-4 py-2 text-xs text-amber-800 dark:border-amber-500/30 dark:bg-amber-500/10 dark:text-amber-200">
            {isEn
              ? "You're viewing a past practice case. Start a new case to practice something different."
              : 'Est\u00e1s viendo un caso de pr\u00e1ctica anterior. Inicia un caso nuevo para practicar algo diferente.'}
          </div>
        )}

        <p className="whitespace-pre-wrap text-sm leading-6">{practice.Instructions}</p>

        {practice.VisualAidImageUrl && (
          <div>
            <img
              src={practice.VisualAidImageUrl}
              alt={practice.VisualAidCaption || practice.PracticeTitle}
              className="max-w-full rounded-xl border border-slate-200 dark:border-white/10"
            />
            {practice.VisualAidCaption && (
              <p className="mt-1 text-[11px] italic text-slate-500 dark:text-slate-400">{practice.VisualAidCaption}</p>
            )}
          </div>
        )}

        <p className="text-sm text-slate-600 dark:text-slate-300"><strong>{isEn ? 'What to submit: ' : 'Qu\u00e9 entregar: '}</strong>{practice.ExpectedArtifact}</p>

        {practice.Constraints.length > 0 && (
          <ul className="list-disc space-y-1 pl-5 text-sm text-slate-600 dark:text-slate-300">
            {practice.Constraints.map((c, i) => <li key={i}>{c}</li>)}
          </ul>
        )}
        {practice.CompletionGuidance && (
          <p className="rounded-xl bg-slate-50 p-3 text-sm italic dark:bg-white/[0.03]">{practice.CompletionGuidance}</p>
        )}

        <details className="rounded-xl border border-slate-200 p-3 text-sm dark:border-white/10">
          <summary className="cursor-pointer font-semibold">{isEn ? `Criteria (${practice.Criteria.length})` : `Criterios (${practice.Criteria.length})`}</summary>
          <ul className="mt-3 space-y-2">
            {practice.Criteria.map((c) => (
              <li key={c.CriterionId}>
                <span className="font-semibold">{c.Name}</span>{c.IsCritical && <span className="ml-2 rounded-full bg-amber-100 px-2 py-0.5 text-xs text-amber-800 dark:bg-amber-500/20 dark:text-amber-200">{isEn ? 'Critical' : 'Cr\u00edtico'}</span>}
                <p className="text-slate-600 dark:text-slate-300">{c.Description}</p>
              </li>
            ))}
          </ul>
        </details>

        {(practice.EvidenceModality === 'Voice' || practice.EvidenceModality === 'Audio') ? (
          <div>
            <label className="block text-sm font-semibold">{isEn ? 'Demonstrate it live' : 'Demuéstralo en vivo'}</label>
            <p className="mt-1 text-sm text-slate-600 dark:text-slate-300">
              {practice.EvidenceModality === 'Voice'
                ? (isEn
                  ? 'This practice is graded through a live simulated call. Start the call, hold the conversation with the counterpart, and once you hang up your transcript is automatically submitted for feedback.'
                  : 'Esta práctica se evalúa con una llamada simulada en vivo. Inicia la llamada, mantén la conversación con la contraparte y, al colgar, tu transcripción se enviará automáticamente para recibir retroalimentación.')
                : (isEn
                  ? 'This practice is graded from your recorded voice. Start the recording, speak when prompted, and once you hang up your transcript is automatically submitted for feedback.'
                  : 'Esta práctica se evalúa con tu voz grabada. Inicia la grabación, habla cuando se te indique y, al colgar, tu transcripción se enviará automáticamente para recibir retroalimentación.')}
            </p>
            {error && <p role="alert" className="mt-2 text-sm text-red-600 dark:text-red-300">{error}</p>}
            <div className="mt-3 flex justify-end">
              <button
                type="button"
                onClick={() => setIsVoiceSessionOpen(true)}
                disabled={submitting}
                className="inline-flex items-center justify-center gap-2 rounded-xl bg-indigo-600 px-5 py-3 text-sm font-semibold text-white hover:bg-indigo-700 disabled:cursor-not-allowed disabled:opacity-50"
              >
                {submitting ? <Loader2 className="h-4 w-4 animate-spin" /> : practice.EvidenceModality === 'Voice' ? <Phone className="h-4 w-4" /> : <Mic className="h-4 w-4" />}
                {practice.EvidenceModality === 'Voice'
                  ? (isEn ? 'Start simulated call' : 'Iniciar llamada simulada')
                  : (isEn ? 'Start recording' : 'Iniciar grabación')}
              </button>
            </div>
          </div>
        ) : (
          <div>
            <div className="mb-2 flex flex-wrap items-center justify-between gap-2">
              <label htmlFor={inputId} className="block text-sm font-semibold">{isEn ? 'Write your response' : 'Escribe tu respuesta'}</label>
              {attempts.length > 0 && (
                <div className="flex flex-wrap items-center gap-2">
                  <button
                    type="button"
                    onClick={copyLastSubmission}
                    title={isEn
                      ? 'Fills the box below with the exact text you submitted last time, so you can edit it yourself using the feedback you already read.'
                      : 'Llena el cuadro de abajo con el texto exacto que enviaste la última vez, para que lo edites tú mismo usando la retroalimentación que ya leíste.'}
                    className="inline-flex items-center gap-1.5 rounded-lg border border-slate-300 px-3 py-1.5 text-xs font-semibold text-slate-700 hover:bg-slate-50 dark:border-white/20 dark:text-slate-200 dark:hover:bg-white/5"
                  >
                    <Copy className="h-3.5 w-3.5" />
                    {isEn ? 'Copy my last submission' : 'Copiar mi última respuesta'}
                    <Info className="h-3.5 w-3.5 text-slate-400" />
                  </button>
                  <button
                    type="button"
                    onClick={improveLastSubmission}
                    disabled={improving}
                    title={isEn
                      ? 'Asks the AI to rewrite your last submission into a stronger draft based on its own feedback. You can still edit it before submitting — nothing is sent automatically.'
                      : 'Le pide a la IA que reescriba tu última respuesta en un borrador más sólido, basado en su propia retroalimentación. Puedes editarlo antes de enviarlo — nada se envía automáticamente.'}
                    className="inline-flex items-center gap-1.5 rounded-lg border border-indigo-300 px-3 py-1.5 text-xs font-semibold text-indigo-700 hover:bg-indigo-50 disabled:cursor-not-allowed disabled:opacity-50 dark:border-indigo-500/40 dark:text-indigo-300 dark:hover:bg-indigo-500/10"
                  >
                    {improving ? <Loader2 className="h-3.5 w-3.5 animate-spin" /> : <Sparkles className="h-3.5 w-3.5" />}
                    {isEn ? 'Improve with AI' : 'Mejorar con IA'}
                    <Info className="h-3.5 w-3.5 text-indigo-400/70" />
                  </button>
                </div>
              )}
            </div>
            {improveChanges && improveChanges.length > 0 && (
              <ul className="mb-2 list-disc space-y-1 rounded-xl bg-indigo-50 p-3 pl-7 text-xs text-indigo-800 dark:bg-indigo-500/10 dark:text-indigo-200">
                {improveChanges.map((c, i) => <li key={i}>{c}</li>)}
              </ul>
            )}
            <textarea
              id={inputId}
              value={evidenceText}
              onChange={(event) => setEvidenceText(event.target.value)}
              rows={8}
              maxLength={8000}
              placeholder={isEn ? 'Paste your text or code here...' : 'Pega aqu\u00ed tu texto o c\u00f3digo...'}
              className="w-full resize-y rounded-xl border border-slate-300 bg-white p-4 font-mono text-sm leading-6 focus:border-indigo-500 focus:outline-none focus:ring-2 focus:ring-indigo-500/20 dark:border-white/20 dark:bg-slate-900"
            />
            {error && <p role="alert" className="mt-2 text-sm text-red-600 dark:text-red-300">{error}</p>}
            <div className="mt-3 flex justify-end">
              <button
                type="button"
                onClick={submitAttempt}
                disabled={submitting || !evidenceText.trim()}
                className="inline-flex items-center justify-center gap-2 rounded-xl bg-indigo-600 px-5 py-3 text-sm font-semibold text-white hover:bg-indigo-700 disabled:cursor-not-allowed disabled:opacity-50"
              >
                {submitting ? <Loader2 className="h-4 w-4 animate-spin" /> : <Dumbbell className="h-4 w-4" />}
                {isEn ? 'Submit for feedback' : 'Enviar para retroalimentaci\u00f3n'}
              </button>
            </div>
          </div>
        )}
      </div>

      {isVoiceSessionOpen && practice && (
        <WorkplacePracticeVoiceModal
          practiceId={practice.PracticeId}
          personId={personId}
          isEn={isEn}
          onClose={() => setIsVoiceSessionOpen(false)}
          onTranscriptReady={(transcriptText) => void submitVoiceTranscriptAsEvidence(transcriptText)}
        />
      )}

      {attempts.length > 0 && (
        <div className="space-y-4">
          <button
            type="button"
            onClick={() => setShowHistory((v) => !v)}
            className="inline-flex items-center gap-2 text-sm font-semibold text-indigo-700 dark:text-indigo-300"
          >
            <History className="h-4 w-4" />
            {isEn ? `${showHistory ? 'Hide' : 'Show'} attempt history (${attempts.length})` : `${showHistory ? 'Ocultar' : 'Ver'} historial de intentos (${attempts.length})`}
          </button>
          {showHistory
            ? [...attempts].reverse().map((a) => <AttemptResult key={a.AttemptId} attempt={a} criteria={practice?.Criteria} isEn={isEn} onDelete={deleteAttempt} />)
            : <AttemptResult attempt={attempts[attempts.length - 1]} criteria={practice?.Criteria} isEn={isEn} onDelete={deleteAttempt} />}
        </div>
      )}

      {/* "Past practices" — every case ever generated is kept, so a student can revisit any
          earlier case for review/demo purposes without it being overwritten by a new case. */}
      {caseHistoryModal}
    </div>
  );
}
