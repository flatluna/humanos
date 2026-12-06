import { useMemo, useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useNavigate, useParams } from 'react-router';
import { ArrowLeft, BadgeCheck, Brain, CheckCircle2, Sparkles } from 'lucide-react';
import { useTranslation } from 'react-i18next';
import { listRoleCards } from '@/api/roleCardApi';
import {
  approveMotivationQuestionnaire,
  generateMotivationQuestionnaire,
  listMotivationResults,
  listMotivationQuestionnaires,
  updateMotivationQuestionnaire,
  type RoleMotivationQuestionnaireDto,
  type RoleMotivationQuestionDto,
  type RoleMotivationResultSummaryDto,
} from '@/api/roleMotivationApi';

export function MotivationPage() {
  const { initiativeId } = useParams<{ initiativeId: string }>();
  const { i18n } = useTranslation();
  const isEnglish = i18n.language.startsWith('en');
  const navigate = useNavigate();
  const queryClient = useQueryClient();
  const [roleCardId, setRoleCardId] = useState('');
  const [selectedQuestionnaireId, setSelectedQuestionnaireId] = useState('');
  const [approvalCandidate, setApprovalCandidate] = useState<RoleMotivationQuestionnaireDto | null>(null);
  const [approvalNote, setApprovalNote] = useState('');
  const cards = useQuery({
    queryKey: ['role-cards', initiativeId],
    queryFn: () => listRoleCards(initiativeId!),
    enabled: Boolean(initiativeId),
  });
  const questionnaires = useQuery({
    queryKey: ['role-motivation', initiativeId],
    queryFn: () => listMotivationQuestionnaires(initiativeId!),
    enabled: Boolean(initiativeId),
  });
  const results = useQuery({
    queryKey: ['role-motivation-results', initiativeId],
    queryFn: () => listMotivationResults(initiativeId!),
    enabled: Boolean(initiativeId),
  });
  const generate = useMutation({
    mutationFn: (id: string) => generateMotivationQuestionnaire(id, isEnglish ? 'en' : 'es'),
    onSuccess: (row) => {
      setSelectedQuestionnaireId(row.questionnaireId);
      queryClient.setQueryData(
        ['role-motivation', initiativeId],
        (previous: RoleMotivationQuestionnaireDto[] | undefined) =>
          [row, ...(previous ?? []).filter((item) =>
            item.roleCardId !== row.roleCardId || item.status !== 'Draft')],
      );
      queryClient.invalidateQueries({ queryKey: ['role-motivation', initiativeId] });
    },
  });
  const approve = useMutation({
    mutationFn: ({ questionnaireId, note }: { questionnaireId: string; note: string }) =>
      approveMotivationQuestionnaire(questionnaireId, note || undefined),
    onSuccess: (updated) => {
      queryClient.setQueryData(
        ['role-motivation', initiativeId],
        (previous: RoleMotivationQuestionnaireDto[] | undefined) =>
          (previous ?? []).map((item) => item.questionnaireId === updated.questionnaireId ? updated : item),
      );
      setApprovalCandidate(null);
      setApprovalNote('');
      queryClient.invalidateQueries({ queryKey: ['role-motivation', initiativeId] });
    },
  });
  const publishedCards = cards.data?.filter((card) => card.status === 'Published') ?? [];
  const selected = useMemo(() => questionnaires.data?.find((x) => x.questionnaireId === selectedQuestionnaireId)
    ?? questionnaires.data?.[0] ?? null, [questionnaires.data, selectedQuestionnaireId]);

  return (
    <div className="mx-auto max-w-7xl space-y-6">
      <button onClick={() => navigate(`/enterprise-evolution/initiatives/${initiativeId}`)} className="inline-flex items-center gap-2 text-sm text-slate-400 hover:text-slate-600">
        <ArrowLeft className="h-4 w-4" /> {isEnglish ? 'Initiative workspace' : 'Espacio de iniciativa'}
      </button>
      <header className="rounded-3xl border border-violet-200 bg-gradient-to-br from-white via-violet-50 to-fuchsia-50 p-7 dark:border-violet-400/20 dark:from-white/5 dark:to-fuchsia-500/5">
        <p className="text-xs font-semibold uppercase tracking-[0.16em] text-violet-600">6 · {isEnglish ? 'Motivation' : 'Motivación'}</p>
        <h1 className="mt-2 flex items-center gap-3 text-3xl font-semibold text-slate-900 dark:text-white"><Brain className="h-8 w-8 text-violet-500" /> {isEnglish ? 'Motivation setup' : 'Diseño de Motivation'}</h1>
        <p className="mt-3 max-w-4xl text-base leading-7 text-slate-600 dark:text-white/60">
          {isEnglish
            ? 'Ground the fixed readiness questionnaire in the approved Role Card. The AI personalizes context only; factors, order, and five-level anchors remain controlled.'
            : 'Fundamenta el cuestionario fijo de readiness en el Role Card aprobado. La IA personaliza solo el contexto; factores, orden y anchors de cinco niveles permanecen controlados.'}
        </p>
      </header>

      <section className="grid gap-5 lg:grid-cols-[20rem_minmax(0,1fr)]">
        <div className="space-y-4 rounded-3xl border border-slate-200 bg-white p-5 dark:border-white/10 dark:bg-white/5">
          <label className="block text-sm font-semibold text-slate-700 dark:text-white/80">{isEnglish ? 'Published Role Card' : 'Role Card publicado'}</label>
          <select value={roleCardId || publishedCards[0]?.roleCardId || ''} onChange={(event) => setRoleCardId(event.target.value)} className="w-full rounded-xl border border-slate-200 bg-white px-3 py-2.5 text-sm text-slate-800 dark:border-white/10 dark:bg-slate-900 dark:text-white">
            {!publishedCards.length ? <option>{isEnglish ? 'No published Role Cards' : 'No hay Role Cards publicados'}</option> : publishedCards.map((card) => <option key={card.roleCardId} value={card.roleCardId}>{card.jobRoleTitle} · v{card.version}</option>)}
          </select>
          <button disabled={!publishedCards.length || generate.isPending} onClick={() => { const id = roleCardId || publishedCards[0]?.roleCardId; if (id) { setRoleCardId(id); generate.mutate(id); } }} className="inline-flex w-full items-center justify-center gap-2 rounded-xl bg-violet-600 px-4 py-3 text-sm font-semibold text-white hover:bg-violet-700 disabled:opacity-50">
            <Sparkles className="h-4 w-4" /> {isEnglish ? 'Design questionnaire' : 'Diseñar cuestionario'}
          </button>
          {generate.error ? <p className="rounded-lg bg-rose-50 p-3 text-sm text-rose-700">{generate.error instanceof Error ? generate.error.message : 'Error'}</p> : null}
          <div className="space-y-2 border-t border-slate-100 pt-4 dark:border-white/10">
            {questionnaires.data?.map((row) => <button key={row.questionnaireId} onClick={() => setSelectedQuestionnaireId(row.questionnaireId)} className={`w-full rounded-xl border p-3 text-left ${selected?.questionnaireId === row.questionnaireId ? 'border-violet-300 bg-violet-50 dark:bg-violet-500/10' : 'border-slate-200 dark:border-white/10'}`}>
              <div className="flex items-center justify-between gap-2"><span className="text-sm font-semibold text-slate-800 dark:text-white">{row.roleName}</span><span className={`rounded-full px-2 py-1 text-[10px] font-bold ${row.status === 'Approved' ? 'bg-emerald-100 text-emerald-700' : 'bg-amber-100 text-amber-700'}`}>{row.status}</span></div>
              <p className="mt-1 text-xs text-slate-500">Role Card v{row.roleCardVersion} · Template v{row.templateVersion}</p>
            </button>)}
          </div>
        </div>
        <div>{selected ? <QuestionnairePreview key={selected.questionnaireId} row={selected} isEnglish={isEnglish} approving={approve.isPending} onApprove={() => setApprovalCandidate(selected)} /> : <div className="rounded-3xl border border-dashed border-slate-300 p-12 text-center text-slate-400 dark:border-white/15">{isEnglish ? 'Select a published Role Card and design its Motivation questionnaire.' : 'Selecciona un Role Card publicado y diseña su cuestionario de Motivation.'}</div>}</div>
      </section>
      <section className="rounded-3xl border border-slate-200 bg-white p-6 dark:border-white/10 dark:bg-white/5">
        <div className="flex items-center justify-between gap-3"><div><p className="text-xs font-semibold uppercase tracking-wider text-indigo-500">{isEnglish ? 'Operational follow-up' : 'Seguimiento operativo'}</p><h2 className="mt-1 text-xl font-semibold text-slate-900 dark:text-white">{isEnglish ? 'Employee results and routed actions' : 'Resultados y acciones dirigidas'}</h2></div><span className="rounded-full bg-indigo-50 px-3 py-1 text-sm font-semibold text-indigo-700">{results.data?.length ?? 0}</span></div>
        {results.data?.some((result) => result.result) ? <ResultsDashboard results={results.data} isEnglish={isEnglish} /> : null}
        {results.data?.length ? <div className="mt-4 grid gap-3">{results.data.map((result) => <article key={result.responseId} className="rounded-2xl border border-slate-100 p-4 dark:border-white/10">
          <div className="flex flex-wrap items-center justify-between gap-2"><div><p className="font-semibold text-slate-800 dark:text-white">{result.personName}</p><p className="text-xs text-slate-500">{result.roleName} · {result.managerName ? `${isEnglish ? 'Manager' : 'Manager'}: ${result.managerName}` : (isEnglish ? 'No manager assigned' : 'Sin manager asignado')}</p></div><span className={`rounded-full px-3 py-1 text-xs font-bold ${result.status === 'Completed' ? 'bg-emerald-100 text-emerald-700' : result.status === 'ClarityRequired' ? 'bg-rose-100 text-rose-700' : 'bg-amber-100 text-amber-700'}`}>{result.status}</span></div>
          {result.result?.motivationScore != null ? <p className="mt-3 text-sm text-violet-700">M = MIN(I1, I2) = <b>{result.result.motivationScore}</b></p> : null}
          {result.result?.actions.length ? <div className="mt-3 grid gap-2 sm:grid-cols-2">{result.result.actions.map((action) => <div key={action.factorCode} className="rounded-xl bg-amber-50 p-3"><p className="text-[11px] font-bold uppercase text-amber-700">{action.ownerType} · {action.factorCode}</p><p className="mt-1 text-sm text-slate-700">{action.summary}</p></div>)}</div> : result.status === 'Completed' ? <p className="mt-3 text-sm text-emerald-700">{isEnglish ? 'No routed action required.' : 'No requiere acción dirigida.'}</p> : null}
        </article>)}</div> : <p className="mt-4 text-sm text-slate-400">{isEnglish ? 'No employee has started Motivation yet.' : 'Ningún empleado ha comenzado Motivation todavía.'}</p>}
      </section>
      {approve.error ? <p className="rounded-xl bg-rose-50 p-3 text-sm text-rose-700">{approve.error instanceof Error ? approve.error.message : 'Error'}</p> : null}
      {approvalCandidate ? (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-slate-950/60 p-4 backdrop-blur-sm" role="dialog" aria-modal="true" aria-labelledby="approve-motivation-title">
          <div className="w-full max-w-xl rounded-3xl bg-white p-7 shadow-2xl dark:bg-slate-900">
            <div className="flex h-12 w-12 items-center justify-center rounded-2xl bg-emerald-100 text-emerald-700"><BadgeCheck className="h-6 w-6" /></div>
            <h2 id="approve-motivation-title" className="mt-4 text-2xl font-semibold text-slate-900 dark:text-white">{isEnglish ? 'Approve this Motivation questionnaire?' : '¿Aprobar este cuestionario de Motivation?'}</h2>
            <p className="mt-2 text-sm leading-6 text-slate-500 dark:text-white/55">{isEnglish ? `The ${approvalCandidate.roleName} questionnaire will become the approved instrument for Role Card v${approvalCandidate.roleCardVersion}.` : `El cuestionario de ${approvalCandidate.roleName} será el instrumento aprobado para el Role Card v${approvalCandidate.roleCardVersion}.`}</p>
            <div className="mt-5 space-y-3 rounded-2xl bg-slate-50 p-4 dark:bg-white/5">
              <p className="flex gap-3 text-sm text-slate-700 dark:text-white/70"><span className="font-bold text-emerald-600">1</span><span>{isEnglish ? 'Eight factors and their five behavioral anchors are locked.' : 'Se bloquean los ocho factores y sus cinco anchors conductuales.'}</span></p>
              <p className="flex gap-3 text-sm text-slate-700 dark:text-white/70"><span className="font-bold text-emerald-600">2</span><span>{isEnglish ? 'Step 7 Communication can use this questionnaire when preparing delivery.' : 'El paso 7 Comunicación podrá usar este cuestionario al preparar el envío.'}</span></p>
              <p className="flex gap-3 text-sm text-slate-700 dark:text-white/70"><span className="font-bold text-emerald-600">3</span><span>{isEnglish ? 'Employees access it only after acknowledging the communication. Nothing is sent by approving this modal.' : 'Los empleados podrán responder solo después de acusar recibo. Aprobar aquí no envía ninguna comunicación.'}</span></p>
              <p className="flex gap-3 text-sm text-slate-700 dark:text-white/70"><span className="font-bold text-emerald-600">4</span><span>{isEnglish ? 'You may revise it before delivery; after communication is sent, a new Role Card version is required.' : 'Podrás revisarlo antes del envío; después de enviarse la comunicación se requiere una nueva versión de Role Card.'}</span></p>
            </div>
            <label className="mt-5 block text-sm font-medium text-slate-700 dark:text-white/75">{isEnglish ? 'Approval note (optional)' : 'Nota de aprobación (opcional)'}<textarea value={approvalNote} onChange={(event) => setApprovalNote(event.target.value)} rows={3} placeholder={isEnglish ? 'Why is this version ready?' : '¿Por qué esta versión está lista?'} className="mt-2 w-full rounded-xl border border-slate-200 bg-white p-3 text-sm dark:border-white/10 dark:bg-white/5 dark:text-white" /></label>
            {approve.error ? <p className="mt-3 rounded-xl bg-rose-50 p-3 text-sm text-rose-700">{approve.error instanceof Error ? approve.error.message : 'Error'}</p> : null}
            <div className="mt-6 flex justify-end gap-3">
              <button disabled={approve.isPending} onClick={() => { setApprovalCandidate(null); setApprovalNote(''); }} className="rounded-xl px-4 py-2.5 text-sm font-semibold text-slate-500 hover:bg-slate-100 disabled:opacity-50">{isEnglish ? 'Cancel' : 'Cancelar'}</button>
              <button disabled={approve.isPending} onClick={() => approve.mutate({ questionnaireId: approvalCandidate.questionnaireId, note: approvalNote })} className="inline-flex items-center gap-2 rounded-xl bg-emerald-600 px-5 py-2.5 text-sm font-semibold text-white hover:bg-emerald-700 disabled:opacity-50"><CheckCircle2 className="h-4 w-4" />{approve.isPending ? (isEnglish ? 'Approving…' : 'Aprobando…') : (isEnglish ? 'Approve questionnaire' : 'Aprobar cuestionario')}</button>
            </div>
          </div>
        </div>
      ) : null}
    </div>
  );
}

function QuestionnairePreview({ row, isEnglish, approving, onApprove }: { row: RoleMotivationQuestionnaireDto; isEnglish: boolean; approving: boolean; onApprove: () => void }) {
  const [editing, setEditing] = useState(false);
  const [questions, setQuestions] = useState(() => row.questions.map((question) => ({ ...question, options: [...question.options] })));
  const queryClient = useQueryClient();
  const update = useMutation({
    mutationFn: () => updateMotivationQuestionnaire(row.questionnaireId, questions),
    onSuccess: (updated) => {
      setQuestions(updated.questions);
      setEditing(false);
      queryClient.setQueryData(
        ['role-motivation', row.initiativeId],
        (previous: RoleMotivationQuestionnaireDto[] | undefined) =>
          (previous ?? []).map((item) => item.questionnaireId === updated.questionnaireId ? updated : item),
      );
    },
  });
  const updateQuestion = (index: number, patch: Partial<RoleMotivationQuestionDto>) =>
    setQuestions((current) => current.map((question, questionIndex) => questionIndex === index ? { ...question, ...patch } : question));
  return <div className="space-y-5">
    <section className="rounded-3xl border border-violet-200 bg-white p-6 dark:border-violet-400/20 dark:bg-white/5">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div><p className="text-xs font-semibold uppercase tracking-wider text-violet-500">{row.roleName} · Role Card v{row.roleCardVersion}</p><h2 className="mt-1 text-2xl font-semibold text-slate-900 dark:text-white">{isEnglish ? 'Change context' : 'Contexto del cambio'}</h2></div>
        {row.status === 'Approved' ? <div className="flex flex-wrap items-center gap-2">
          <span className="inline-flex items-center gap-2 rounded-full bg-emerald-100 px-3 py-1.5 text-sm font-semibold text-emerald-700"><BadgeCheck className="h-4 w-4" /> {isEnglish ? 'Approved and locked' : 'Aprobado y bloqueado'}</span>
          <button type="button" onClick={() => setEditing(true)} className="inline-flex items-center gap-2 rounded-xl border border-violet-200 bg-white px-4 py-2.5 text-sm font-semibold text-violet-700">{isEnglish ? 'Revise before sending' : 'Revisar antes de enviar'}</button>
          <button type="button" onClick={() => onContinueToCommunication(row.initiativeId)} className="inline-flex items-center gap-2 rounded-xl bg-indigo-600 px-4 py-2.5 text-sm font-semibold text-white hover:bg-indigo-700">{isEnglish ? 'Continue to Communication' : 'Continuar a Comunicación'} →</button>
        </div> : <div className="flex gap-2">
          <button disabled={update.isPending || editing} onClick={() => setEditing(true)} className="rounded-xl border border-violet-200 bg-white px-4 py-2.5 text-sm font-semibold text-violet-700 disabled:opacity-50">{isEnglish ? 'Edit questionnaire' : 'Editar cuestionario'}</button>
          <button disabled={approving || editing} onClick={onApprove} className="inline-flex items-center gap-2 rounded-xl bg-emerald-600 px-4 py-2.5 text-sm font-semibold text-white hover:bg-emerald-700 disabled:opacity-50"><CheckCircle2 className="h-4 w-4" /> {isEnglish ? 'Approve questionnaire' : 'Aprobar cuestionario'}</button>
        </div>}
      </div>
      <dl className="mt-5 grid gap-4 md:grid-cols-2">
        <ContextItem label={isEnglish ? 'What is changing' : 'Qué cambia'} value={row.context.changeSummary} />
        <ContextItem label={isEnglish ? 'What remains unchanged' : 'Qué permanece igual'} value={row.context.unchangedSummary} />
        <ContextItem label={isEnglish ? 'Practice context' : 'Contexto de práctica'} value={row.context.practiceContext} />
        <ContextItem label={isEnglish ? 'Success context' : 'Contexto de éxito'} value={row.context.successContext} />
      </dl>
      <div className="mt-4 grid gap-4 md:grid-cols-2">
        <div><p className="text-xs font-semibold uppercase text-slate-400">{isEnglish ? 'Expected work changes' : 'Cambios esperados en el trabajo'}</p><ul className="mt-2 space-y-1 text-sm text-slate-700 dark:text-white/70">{row.context.expectedWorkChanges.map((item) => <li key={item}>• {item}</li>)}</ul></div>
        <div><p className="text-xs font-semibold uppercase text-slate-400">{isEnglish ? 'Applicable resources' : 'Recursos aplicables'}</p><div className="mt-2 flex flex-wrap gap-2">{row.context.applicableResources.map((item) => <span key={item} className="rounded-full bg-violet-50 px-3 py-1 text-sm text-violet-700 dark:bg-violet-500/10 dark:text-violet-200">{item}</span>)}</div></div>
      </div>
    </section>
    <section className="rounded-3xl border border-slate-200 bg-white p-6 dark:border-white/10 dark:bg-white/5">
      <div className="flex items-center justify-between"><h2 className="text-xl font-semibold text-slate-900 dark:text-white">{isEnglish ? editing ? 'Edit questionnaire' : 'Questionnaire review' : editing ? 'Editar cuestionario' : 'Revisión del cuestionario'}</h2><span className="text-xs text-slate-400">E1 → I1/I2/I3/I4 → E2/E3/E4</span></div>
      {editing ? <p className="mt-2 text-xs leading-5 text-amber-700">{isEnglish ? 'All eight baseline factors and all five anchors are mandatory and cannot be added or deleted. This preserves validity, comparability, E1 gating, MIN scoring, and action routing.' : 'Los ocho factores baseline y sus cinco anchors son obligatorios y no pueden añadirse ni eliminarse. Esto conserva validez, comparabilidad, gate E1, scoring MIN y routing de acciones.'}</p> : null}
      <div className="mt-5 space-y-5">{questions.map((question, index) => <article key={question.factorCode} className="rounded-2xl border border-slate-100 bg-slate-50/60 p-4 dark:border-white/5 dark:bg-white/[0.03]">
        <div className="flex items-center gap-2"><span className="rounded-lg bg-slate-200 px-2 py-1 text-xs font-bold text-slate-600 dark:bg-white/10 dark:text-white/70">{question.factorCode}</span>{question.clarityGate ? <span className="text-xs font-semibold text-amber-600">{isEnglish ? 'Clarity gate' : 'Gate de claridad'}</span> : null}</div>
        {editing ? <textarea value={question.prompt} onChange={(event) => updateQuestion(index, { prompt: event.target.value })} rows={2} className="mt-3 w-full rounded-xl border border-slate-200 bg-white p-3 text-base font-semibold leading-6 text-slate-800 dark:border-white/10 dark:bg-white/5 dark:text-white" /> : <p className="mt-3 text-base font-semibold leading-6 text-slate-800 dark:text-white">{index + 1}. {question.prompt}</p>}
        <div className="mt-3 space-y-2">{question.options.map((option, optionIndex) => {
          return <div key={`${question.factorCode}-${optionIndex}`} className="flex gap-3 rounded-xl border border-transparent p-3 text-sm leading-6">
            <span className="flex h-6 w-6 shrink-0 items-center justify-center rounded-full bg-white text-xs font-semibold shadow-sm dark:bg-white/10">{optionIndex + 1}</span>
            {editing ? <input value={option} onChange={(event) => updateQuestion(index, { options: question.options.map((item, itemIndex) => itemIndex === optionIndex ? event.target.value : item) })} className="min-w-0 flex-1 rounded-lg border border-slate-200 bg-white px-3 py-1.5 text-sm dark:border-white/10 dark:bg-white/5" /> : <span className="text-slate-600 dark:text-white/60">{option}</span>}
          </div>;
        })}</div>
        <p className="mt-3 text-xs text-slate-400">
          1–3: {question.lowScoreCommentPrompt} · 4–5: {question.highScoreCommentPrompt}
        </p>
      </article>)}</div>
      {editing ? <div className="mt-5 flex flex-wrap items-center gap-3">
        <button onClick={() => { setQuestions(row.questions.map((question) => ({ ...question, options: [...question.options] }))); setEditing(false); }} className="px-3 py-2 text-sm font-semibold text-slate-500">{isEnglish ? 'Cancel' : 'Cancelar'}</button>
        <button disabled={update.isPending} onClick={() => update.mutate()} className="rounded-xl bg-violet-600 px-4 py-2.5 text-sm font-semibold text-white disabled:opacity-50">{update.isPending ? (isEnglish ? 'Saving…' : 'Guardando…') : (isEnglish ? 'Save questionnaire' : 'Guardar cuestionario')}</button>
      </div> : null}
      {update.error ? <p className="mt-3 rounded-xl bg-rose-50 p-3 text-sm text-rose-700">{update.error instanceof Error ? update.error.message : 'Error'}</p> : null}
    </section>
  </div>;
}

function onContinueToCommunication(initiativeId: string) {
  window.location.assign(`/enterprise-evolution/initiatives/${initiativeId}/communication`);
}

function ResultsDashboard({ results, isEnglish }: { results: RoleMotivationResultSummaryDto[]; isEnglish: boolean }) {
  const scored = results.filter((result) => result.result);
  const factors = ['E1', 'I1', 'I2', 'I3', 'I4', 'E2', 'E3', 'E4'];
  const owners: Record<string, string> = {
    E1: 'Manager', I1: 'Manager', I2: 'Manager', I3: 'Manager', I4: 'Change Lead',
    E2: 'Organization', E3: 'Organization', E4: 'Organization',
  };
  const averageFor = (factor: string) => {
    const values = scored.flatMap((row) => row.result?.factorScores[factor] == null ? [] : [row.result.factorScores[factor]]);
    return values.length ? Number((values.reduce((sum, value) => sum + value, 0) / values.length).toFixed(1)) : null;
  };
  const motivations = scored.flatMap((row) => row.result?.motivationScore == null ? [] : [row.result.motivationScore]);
  const averageMotivation = motivations.length
    ? Number((motivations.reduce((sum, value) => sum + value, 0) / motivations.length).toFixed(1))
    : null;
  const managerActions = scored.flatMap((row) => row.result?.actions ?? []).filter((action) => action.ownerType === 'Manager').length;
  const organizationActions = scored.flatMap((row) => row.result?.actions ?? []).filter((action) => action.ownerType === 'Organization').length;

  return <section className="mt-5 rounded-3xl border border-indigo-200 bg-white p-6 dark:border-indigo-400/20 dark:bg-white/5">
    <div className="flex flex-wrap items-center justify-between gap-4">
      <div><p className="text-xs font-semibold uppercase tracking-wider text-indigo-500">{isEnglish ? 'Responses received' : 'Respuestas recibidas'}</p><h3 className="mt-1 text-xl font-semibold text-slate-900 dark:text-white">{isEnglish ? 'Motivation scoring dashboard' : 'Dashboard de calificación Motivation'}</h3><p className="mt-1 text-sm text-slate-500">{scored.length} {isEnglish ? 'results scored' : 'resultados calificados'}</p></div>
      {averageMotivation !== null ? <div className="rounded-2xl bg-violet-50 px-5 py-3 text-center"><p className="text-xs font-bold text-violet-600">M = MIN(I1, I2)</p><p className="text-3xl font-bold text-violet-800">{averageMotivation}</p></div> : null}
    </div>
    <div className="mt-5 grid gap-2 sm:grid-cols-2">{factors.map((factor) => {
      const score = averageFor(factor);
      const color = score == null ? 'bg-slate-100 text-slate-400' : score < 3.5 ? 'bg-rose-100 text-rose-700' : score < 4.5 ? 'bg-amber-100 text-amber-700' : 'bg-emerald-100 text-emerald-700';
      return <div key={factor} className="flex items-center justify-between rounded-xl border border-slate-100 p-3 text-sm dark:border-white/5"><span><b className="mr-2 text-slate-500">{factor}</b>{owners[factor]}</span><span className={`rounded-lg px-3 py-1 font-bold ${color}`}>{score ?? '—'}</span></div>;
    })}</div>
    <div className="mt-3 grid gap-2 sm:grid-cols-2">
      <div className="rounded-xl bg-slate-50 p-3 text-sm text-slate-500 dark:bg-white/5">E5 · Help availability <b>{isEnglish ? 'deferred' : 'post-go-live'}</b></div>
      <div className="rounded-xl bg-slate-50 p-3 text-sm text-slate-500 dark:bg-white/5">E6 · Practice opportunity <b>{isEnglish ? 'deferred' : 'post-go-live'}</b></div>
    </div>
    <div className="mt-4 flex flex-wrap gap-3 text-sm"><span className="rounded-full bg-amber-50 px-3 py-1.5 text-amber-700">{managerActions} {isEnglish ? 'Manager actions' : 'acciones Manager'}</span><span className="rounded-full bg-sky-50 px-3 py-1.5 text-sky-700">{organizationActions} {isEnglish ? 'Organization actions' : 'acciones Organization'}</span></div>
  </section>;
}

function ContextItem({ label, value }: { label: string; value: string }) {
  return <div><dt className="text-xs font-semibold uppercase tracking-wider text-slate-400">{label}</dt><dd className="mt-1 text-sm leading-6 text-slate-700 dark:text-white/70">{value || '—'}</dd></div>;
}
