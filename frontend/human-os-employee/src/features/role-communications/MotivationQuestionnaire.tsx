import { useState } from 'react';
import { useMutation } from '@tanstack/react-query';
import { CheckCircle2, ChevronRight, ClipboardList, Loader2, MessageSquare, ShieldCheck } from 'lucide-react';
import { apiClient } from '@/api';

type Question = {
  factorCode: string;
  prompt: string;
  options: string[];
  clarityGate: boolean;
  lowScoreCommentPrompt: string;
  highScoreCommentPrompt: string;
  actionOwner: string;
};
type Answer = { factorCode: string; score: number; comment: string | null };
type Result = {
  clarityScore: number | null;
  motivationScore: number | null;
  factorScores: Record<string, number>;
  actions: Array<{ factorCode: string; ownerType: string; summary: string }>;
  deferredFactors: string[];
};
type Participation = {
  responseId: string;
  status: 'InProgress' | 'ClarityRequired' | 'Completed';
  context: { initiativeName: string; roleName: string; changeSummary: string; unchangedSummary: string };
  visibleQuestions: Question[];
  answers: Answer[];
  result: Result | null;
};

export function MotivationQuestionnaire({
  questionnaireId, communicationAssignmentId, isEnglish,
}: { questionnaireId: string; communicationAssignmentId: string; isEnglish: boolean }) {
  const [participation, setParticipation] = useState<Participation | null>(null);
  const [optedIn, setOptedIn] = useState(false);
  const [answers, setAnswers] = useState<Record<string, { score: number; comment: string }>>({});
  const start = useMutation({
    mutationFn: async () => {
      const { data } = await apiClient.post<Participation>(`/me/motivation-questionnaires/${questionnaireId}/start`, {
        communicationAssignmentId, optedIn,
      });
      return data;
    },
    onSuccess: (data) => {
      setParticipation(data);
      setAnswers(Object.fromEntries(data.answers.map((answer) => [answer.factorCode, { score: answer.score, comment: answer.comment ?? '' }])));
    },
  });
  const submit = useMutation({
    mutationFn: async () => {
      const payload = participation!.visibleQuestions.map((question) => ({
        factorCode: question.factorCode,
        score: answers[question.factorCode]?.score ?? 0,
        comment: answers[question.factorCode]?.comment?.trim() || null,
      }));
      const { data } = await apiClient.post<Participation>(`/me/motivation-responses/${participation!.responseId}/answers`, { answers: payload });
      return data;
    },
    onSuccess: (data) => {
      setParticipation(data);
      setAnswers(Object.fromEntries(data.answers.map((answer) => [answer.factorCode, { score: answer.score, comment: answer.comment ?? '' }])));
    },
  });

  if (!participation) return (
    <section className="rounded-3xl border border-violet-200 bg-violet-50/60 p-6 dark:border-violet-400/20 dark:bg-violet-500/5">
      <p className="flex items-center gap-2 text-lg font-semibold text-violet-900 dark:text-violet-100"><ClipboardList className="h-5 w-5" />{isEnglish ? 'Motivation readiness questionnaire' : 'Cuestionario de preparación y Motivation'}</p>
      <p className="mt-2 text-sm leading-6 text-violet-800/80 dark:text-violet-100/70">{isEnglish ? 'Optional, private to the change process. Your comments are not scored.' : 'Opcional y privado para este proceso de cambio. Tus comentarios no se califican.'}</p>
      <label className="mt-4 flex items-start gap-3 rounded-2xl bg-white p-4 text-sm text-slate-700 dark:bg-white/5 dark:text-white/75">
        <input type="checkbox" checked={optedIn} onChange={(event) => setOptedIn(event.target.checked)} className="mt-1 h-4 w-4 accent-violet-600" />
        {isEnglish ? 'I choose to participate and allow my answers and routed follow-up actions to be used for this change.' : 'Elijo participar y autorizo que mis respuestas y las acciones derivadas se usen para este cambio.'}
      </label>
      <button disabled={!optedIn || start.isPending} onClick={() => start.mutate()} className="mt-4 inline-flex items-center gap-2 rounded-xl bg-violet-600 px-5 py-3 text-sm font-semibold text-white hover:bg-violet-700 disabled:opacity-50">{start.isPending ? <Loader2 className="h-4 w-4 animate-spin" /> : <ChevronRight className="h-4 w-4" />}{isEnglish ? 'Start questionnaire' : 'Comenzar cuestionario'}</button>
      {start.error ? <p className="mt-3 text-sm text-rose-600">{start.error instanceof Error ? start.error.message : 'Error'}</p> : null}
    </section>
  );

  if (participation.result) return <MotivationResult result={participation.result} roleName={participation.context.roleName} isEnglish={isEnglish} stopped={participation.status === 'ClarityRequired'} />;

  const allAnswered = participation.visibleQuestions.every((question) => (answers[question.factorCode]?.score ?? 0) >= 1);
  return (
    <section className="space-y-5 rounded-3xl border border-violet-200 bg-white p-6 dark:border-violet-400/20 dark:bg-white/5">
      <div>
        <p className="text-xs font-semibold uppercase tracking-wider text-violet-500">{participation.context.roleName}</p>
        <h2 className="mt-1 text-2xl font-semibold text-slate-900 dark:text-white">{isEnglish ? 'Choose the statement closest to your situation' : 'Elige la afirmación más cercana a tu situación'}</h2>
        <p className="mt-2 text-sm leading-6 text-slate-500 dark:text-white/50">{participation.visibleQuestions.some((q) => q.clarityGate) ? (isEnglish ? 'Clarity is evaluated first. Scores 1–3 stop the questionnaire and request manager clarification.' : 'Primero se evalúa claridad. Las opciones 1–3 detienen el cuestionario y solicitan aclaración del manager.') : null}</p>
      </div>
      <details className="rounded-2xl border border-slate-200 bg-slate-50 p-4 dark:border-white/10 dark:bg-white/[0.03]">
        <summary className="cursor-pointer text-sm font-semibold text-slate-700 dark:text-white/75">{isEnglish ? 'View change summary' : 'Ver resumen del cambio'}</summary>
        <div className="mt-3 space-y-3 text-sm leading-6 text-slate-600 dark:text-white/60">
          <p><span className="font-semibold">{isEnglish ? 'What changes: ' : 'Qué cambia: '}</span>{participation.context.changeSummary}</p>
          {participation.context.unchangedSummary ? <p><span className="font-semibold">{isEnglish ? 'What remains unchanged: ' : 'Qué permanece igual: '}</span>{participation.context.unchangedSummary}</p> : null}
        </div>
      </details>
      {participation.visibleQuestions.map((question) => (
        <article key={question.factorCode} className="rounded-2xl border border-slate-200 p-5 dark:border-white/10">
          <div className="flex items-center gap-2"><span className="rounded-lg bg-violet-100 px-2.5 py-1 text-xs font-bold text-violet-700">{question.factorCode}</span>{question.clarityGate ? <span className="text-xs font-semibold text-amber-600">{isEnglish ? 'Clarity gate' : 'Gate de claridad'}</span> : null}</div>
          <p className="mt-3 text-base font-semibold leading-6 text-slate-800 dark:text-white">{question.prompt}</p>
          <div className="mt-4 grid gap-2">{question.options.map((option, index) => {
            const score = index + 1;
            const selected = answers[question.factorCode]?.score === score;
            return <label key={option} className={`flex cursor-pointer items-start gap-3 rounded-xl border p-3 text-sm leading-6 transition ${selected ? 'border-violet-500 bg-violet-50 dark:bg-violet-500/10' : 'border-slate-200 hover:border-violet-300 dark:border-white/10'}`}>
              <input type="radio" name={question.factorCode} checked={selected} onChange={() => setAnswers((current) => ({ ...current, [question.factorCode]: { score, comment: current[question.factorCode]?.comment ?? '' } }))} className="mt-1 h-4 w-4 accent-violet-600" />
              <span className="flex h-6 w-6 shrink-0 items-center justify-center rounded-full bg-slate-100 text-xs font-bold text-slate-600">{score}</span>
              <span className="text-slate-700 dark:text-white/75">{option}</span>
            </label>;
          })}</div>
          {(answers[question.factorCode]?.score ?? 0) > 0 ? <label className="mt-4 block text-sm text-slate-500"><span className="flex items-center gap-2 font-medium"><MessageSquare className="h-4 w-4" />{(answers[question.factorCode]?.score ?? 0) <= 3 ? question.lowScoreCommentPrompt : question.highScoreCommentPrompt}</span><textarea rows={2} value={answers[question.factorCode]?.comment ?? ''} onChange={(event) => setAnswers((current) => ({ ...current, [question.factorCode]: { score: current[question.factorCode]?.score ?? 0, comment: event.target.value } }))} className="mt-2 w-full rounded-xl border border-slate-200 bg-white p-3 text-sm text-slate-700 dark:border-white/10 dark:bg-white/5 dark:text-white" /></label> : null}
        </article>
      ))}
      <button disabled={!allAnswered || submit.isPending} onClick={() => submit.mutate()} className="inline-flex items-center gap-2 rounded-xl bg-violet-600 px-5 py-3 text-sm font-semibold text-white hover:bg-violet-700 disabled:opacity-50">{submit.isPending ? <Loader2 className="h-4 w-4 animate-spin" /> : <CheckCircle2 className="h-4 w-4" />}{participation.visibleQuestions.some((q) => q.clarityGate) ? (isEnglish ? 'Check clarity and continue' : 'Validar claridad y continuar') : (isEnglish ? 'Complete and see my result' : 'Completar y ver mi resultado')}</button>
      {submit.error ? <p className="text-sm text-rose-600">{submit.error instanceof Error ? submit.error.message : 'Error'}</p> : null}
    </section>
  );
}

function MotivationResult({ result, roleName, isEnglish, stopped }: { result: Result; roleName: string; isEnglish: boolean; stopped: boolean }) {
  const scores = ['E1', 'I1', 'I2', 'I3', 'I4', 'E2', 'E3', 'E4', 'E5', 'E6'];
  const labels: Record<string, string> = isEnglish
    ? { E1: 'Clarity', I1: 'Meaningfulness', I2: 'Willingness', I3: 'Felt capability', I4: 'Belief in success', E2: 'Resources', E3: 'Supportive norms', E4: 'Safety around mistakes', E5: 'Help availability', E6: 'Practice opportunity' }
    : { E1: 'Claridad', I1: 'Significado', I2: 'Disposición', I3: 'Capacidad percibida', I4: 'Creencia en el éxito', E2: 'Recursos', E3: 'Normas de apoyo', E4: 'Seguridad ante errores', E5: 'Disponibilidad de ayuda', E6: 'Oportunidad de práctica' };
  return <section className="rounded-3xl border border-slate-200 bg-white p-6 shadow-sm dark:border-white/10 dark:bg-white/5">
    <p className="text-xs font-semibold uppercase tracking-wider text-violet-500">{isEnglish ? 'Your result' : 'Tu resultado'}</p>
    <h2 className="mt-1 text-2xl font-semibold text-slate-900 dark:text-white">{isEnglish ? 'Motivation dashboard' : 'Dashboard de Motivation'} · {roleName}</h2>
    {stopped ? <div className="mt-4 rounded-2xl border border-rose-200 bg-rose-50 p-4 text-rose-800"><strong>{isEnglish ? 'Clarity is not sufficient yet.' : 'La claridad aún no es suficiente.'}</strong><p className="mt-1 text-sm">{isEnglish ? 'The flow stopped at E1. Your manager needs to clarify the change before you continue.' : 'El flujo se detuvo en E1. Tu manager necesita aclarar el cambio antes de continuar.'}</p></div> : null}
    {!stopped && result.motivationScore !== null ? <div className="mt-5 rounded-2xl border border-violet-200 bg-violet-50 p-5 text-center"><p className="text-sm font-semibold text-violet-600">M = MIN(I1, I2)</p><p className="mt-1 text-4xl font-bold text-violet-800">{result.motivationScore}</p><p className="mt-1 text-sm text-violet-700">{isEnglish ? 'Motivation is limited by the lower of meaning and willingness.' : 'La Motivation queda limitada por el menor valor entre significado y disposición.'}</p></div> : null}
    <div className="mt-5 grid gap-2">{scores.map((code) => {
      const score = result.factorScores[code];
      const deferred = result.deferredFactors.includes(code);
      const color = score == null ? 'bg-slate-100 text-slate-400' : score <= 3 ? 'bg-rose-100 text-rose-700' : score === 4 ? 'bg-amber-100 text-amber-700' : 'bg-emerald-100 text-emerald-700';
      return <div key={code} className="flex items-center justify-between rounded-xl border border-slate-100 p-3 dark:border-white/5"><span><span className="mr-2 font-bold text-slate-500">{code}</span>{labels[code]}</span><span className={`rounded-lg px-3 py-1 text-xs font-bold ${color}`}>{deferred ? (isEnglish ? 'deferred' : 'post-go-live') : score}</span></div>;
    })}</div>
    {result.actions.length > 0 ? <div className="mt-6"><p className="flex items-center gap-2 font-semibold text-slate-800 dark:text-white"><ShieldCheck className="h-5 w-5 text-violet-500" />{isEnglish ? 'Follow-up actions' : 'Acciones de seguimiento'}</p><div className="mt-3 space-y-2">{result.actions.map((action) => <div key={action.factorCode} className="rounded-xl border border-amber-200 bg-amber-50 p-4"><p className="text-xs font-bold uppercase text-amber-700">{action.ownerType} · {action.factorCode}</p><p className="mt-1 text-sm text-slate-700">{action.summary}</p></div>)}</div></div> : <p className="mt-5 rounded-xl bg-emerald-50 p-4 text-sm font-medium text-emerald-700">{isEnglish ? 'No follow-up action is currently required.' : 'No se requiere acción de seguimiento por ahora.'}</p>}
  </section>;
}
