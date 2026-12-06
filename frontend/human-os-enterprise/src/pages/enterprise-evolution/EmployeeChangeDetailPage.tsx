import { useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import {
  ArrowLeft,
  BookOpen,
  CheckCircle2,
  ClipboardCheck,
  Clock3,
  Eye,
  Mail,
  MessageCircle,
  Send,
  ShieldCheck,
  Sparkles,
  UserRound,
} from 'lucide-react';
import { useNavigate, useParams } from 'react-router';
import { useTranslation } from 'react-i18next';
import { getRoleCommunicationWorkspace } from '@/api/roleCommunicationApi';
import { listMotivationResults } from '@/api/roleMotivationApi';

const steps = [
  { id: 'message', icon: Mail },
  { id: 'impact', icon: Sparkles },
  { id: 'learning', icon: BookOpen },
  { id: 'confirmation', icon: ShieldCheck },
  { id: 'questionnaire', icon: ClipboardCheck },
] as const;

export function EmployeeChangeDetailPage() {
  const { initiativeId, assignmentId } = useParams<{ initiativeId: string; assignmentId: string }>();
  const { i18n } = useTranslation();
  const navigate = useNavigate();
  const isEnglish = i18n.language.startsWith('en');
  const [activeStep, setActiveStep] = useState(0);
  const workspace = useQuery({
    queryKey: ['role-communications', initiativeId],
    queryFn: () => getRoleCommunicationWorkspace(initiativeId!),
    enabled: Boolean(initiativeId),
    refetchInterval: 5000,
  });
  const results = useQuery({
    queryKey: ['role-motivation-results', initiativeId],
    queryFn: () => listMotivationResults(initiativeId!),
    enabled: Boolean(initiativeId),
    refetchInterval: 5000,
  });
  const assignment = workspace.data?.assignments.find((item) => item.communicationAssignmentId === assignmentId);
  const result = results.data
    ?.filter((item) => item.communicationAssignmentId === assignmentId)
    .sort((left, right) => new Date(right.startedAtUtc).getTime() - new Date(left.startedAtUtc).getTime())[0];
  const labels = isEnglish
    ? ['Message', 'Role impact', 'Learning', 'Confirmation', 'Questionnaire']
    : ['Mensaje', 'Impacto en rol', 'Aprendizaje', 'Confirmación', 'Cuestionario'];
  const complete = [true, true, true, Boolean(assignment?.acknowledgedAtUtc), Boolean(result?.completedAtUtc)];

  if (workspace.isPending) {
    return <div className="py-24 text-center text-sm text-slate-400">{isEnglish ? 'Loading employee journey…' : 'Cargando ruta del empleado…'}</div>;
  }
  if (!assignment) {
    return <div className="mx-auto max-w-xl rounded-3xl border border-slate-200 bg-white p-10 text-center dark:border-white/10 dark:bg-white/5"><p className="text-slate-500">{isEnglish ? 'Employee package not found.' : 'Paquete del empleado no encontrado.'}</p></div>;
  }

  return (
    <div className="mx-auto max-w-7xl space-y-6">
      <button onClick={() => navigate(`/enterprise-evolution/initiatives/${initiativeId}/change-tracking`)} className="inline-flex items-center gap-2 text-sm text-slate-400 hover:text-slate-600">
        <ArrowLeft className="h-4 w-4" /> {isEnglish ? 'Change tracking' : 'Seguimiento del cambio'}
      </button>
      <header className="overflow-hidden rounded-3xl border border-indigo-200 bg-gradient-to-br from-white to-indigo-50 dark:border-indigo-400/20 dark:from-white/5 dark:to-indigo-500/5">
        <div className="flex flex-wrap items-center justify-between gap-5 p-7">
          <div className="flex items-center gap-4">
            <div className="flex h-14 w-14 items-center justify-center rounded-2xl bg-indigo-600 text-white shadow-lg shadow-indigo-600/20"><UserRound className="h-7 w-7" /></div>
            <div>
              <p className="text-xs font-semibold uppercase tracking-wide text-indigo-600">{isEnglish ? 'Employee change detail' : 'Detalle del cambio del empleado'}</p>
              <h1 className="mt-1 text-2xl font-semibold text-slate-900 dark:text-white">{assignment.personName}</h1>
              <p className="mt-1 text-sm text-slate-500">{assignment.roleName} · {isEnglish ? 'Role Card' : 'Role Card'} v{assignment.roleCardVersion}</p>
            </div>
          </div>
          <div className="flex flex-wrap gap-2">
            <InfoBadge icon={Send} label={isEnglish ? 'Sent' : 'Enviado'} value={assignment.sentAtUtc ? new Date(assignment.sentAtUtc).toLocaleDateString() : '—'} />
            <InfoBadge icon={Eye} label={isEnglish ? 'Opened' : 'Abierto'} value={assignment.openedAtUtc ? new Date(assignment.openedAtUtc).toLocaleDateString() : '—'} />
            <InfoBadge icon={CheckCircle2} label={isEnglish ? 'Confirmed' : 'Confirmado'} value={assignment.acknowledgedAtUtc ? new Date(assignment.acknowledgedAtUtc).toLocaleDateString() : '—'} />
          </div>
        </div>
      </header>

      <div className="grid gap-6 lg:grid-cols-[17rem_minmax(0,1fr)]">
        <aside className="rounded-3xl border border-slate-200 bg-white p-4 dark:border-white/10 dark:bg-white/5">
          <p className="px-3 py-2 text-xs font-semibold uppercase tracking-wider text-slate-400">{isEnglish ? 'Employee wizard' : 'Wizard del empleado'}</p>
          <div className="mt-2 space-y-2">
            {steps.map((step, index) => {
              const Icon = step.icon;
              return <button key={step.id} onClick={() => setActiveStep(index)} className={`flex w-full items-center gap-3 rounded-xl p-3 text-left transition ${activeStep === index ? 'bg-indigo-600 text-white' : 'text-slate-600 hover:bg-slate-50 dark:text-white/65 dark:hover:bg-white/5'}`}>
                <span className={`flex h-9 w-9 items-center justify-center rounded-lg ${activeStep === index ? 'bg-white/15' : complete[index] ? 'bg-emerald-100 text-emerald-600 dark:bg-emerald-500/15 dark:text-emerald-300' : 'bg-slate-100 text-slate-400 dark:bg-white/10'}`}>
                  {complete[index] ? <CheckCircle2 className="h-4 w-4" /> : <Icon className="h-4 w-4" />}
                </span>
                <span className="text-sm font-semibold">{labels[index]}</span>
              </button>;
            })}
          </div>
        </aside>

        <main className="min-w-0 rounded-3xl border border-slate-200 bg-white p-7 dark:border-white/10 dark:bg-white/5">
          {activeStep === 0 ? <Section title={isEnglish ? 'Manager communication' : 'Comunicación del manager'}><p className="whitespace-pre-line text-base leading-8 text-slate-700 dark:text-white/70">{assignment.managerMessage || '—'}</p></Section> : null}
          {activeStep === 1 ? <Section title={isEnglish ? 'Role impact' : 'Impacto en el rol'}>
            <p className="whitespace-pre-line text-base leading-8 text-slate-700 dark:text-white/70">{assignment.content.whatIsChanging}</p>
            {assignment.content.whatIsNotChanging ? <div className="mt-5 rounded-2xl bg-slate-50 p-5 dark:bg-white/5"><p className="text-xs font-semibold uppercase text-emerald-600">{isEnglish ? 'What stays the same' : 'Qué permanece igual'}</p><p className="mt-2 text-sm leading-6 text-slate-600 dark:text-white/60">{assignment.content.whatIsNotChanging}</p></div> : null}
          </Section> : null}
          {activeStep === 2 ? <Section title={isEnglish ? 'Learning update' : 'Actualización de aprendizaje'}>
            <div className="grid gap-3 sm:grid-cols-3"><BigMetric label={isEnglish ? 'New' : 'Nuevos'} value={assignment.content.newEngramCount} /><BigMetric label={isEnglish ? 'Review' : 'Repasar'} value={assignment.content.modifiedEngramCount} /><BigMetric label={isEnglish ? 'Impacted lessons' : 'Lecciones'} value={assignment.content.lessonsImpacted} /></div>
            <div className="mt-5 space-y-2">{assignment.content.newEngramTitles.map((title) => <p key={title} className="rounded-xl bg-emerald-50 p-3 text-sm text-emerald-800">{isEnglish ? 'Learn: ' : 'Aprender: '}{title}</p>)}{assignment.content.modifiedEngramTitles.map((title) => <p key={title} className="rounded-xl bg-amber-50 p-3 text-sm text-amber-800">{isEnglish ? 'Review: ' : 'Repasar: '}{title}</p>)}</div>
          </Section> : null}
          {activeStep === 3 ? <Section title={isEnglish ? 'Confirmation and follow-up' : 'Confirmación y seguimiento'}>
            {assignment.acknowledgedAtUtc ? <div className="rounded-2xl border border-emerald-200 bg-emerald-50 p-5 text-emerald-800"><p className="flex items-center gap-2 font-semibold"><CheckCircle2 className="h-5 w-5" />{isEnglish ? 'Employee confirmed receipt' : 'El empleado confirmó la recepción'}</p><p className="mt-1 text-sm">{new Date(assignment.acknowledgedAtUtc).toLocaleString()}</p></div> : <div className="rounded-2xl bg-amber-50 p-5 text-sm text-amber-800"><Clock3 className="mr-2 inline h-4 w-4" />{isEnglish ? 'Awaiting employee confirmation.' : 'Esperando confirmación del empleado.'}</div>}
            {assignment.openClarification ? <div className="mt-4 rounded-2xl border border-amber-200 bg-white p-5"><p className="flex items-center gap-2 font-semibold text-amber-800"><MessageCircle className="h-4 w-4" />{isEnglish ? 'Clarification requested' : 'Aclaración solicitada'}</p><p className="mt-2 text-sm text-slate-600">{assignment.openClarification.optionalQuestion ?? '—'}</p></div> : null}
          </Section> : null}
          {activeStep === 4 ? <Section title={isEnglish ? 'Questionnaire and answers' : 'Cuestionario y respuestas'}>
            {!result ? <p className="rounded-2xl bg-slate-50 p-6 text-sm text-slate-500 dark:bg-white/5">{isEnglish ? 'The employee has not started the questionnaire.' : 'El empleado aún no ha iniciado el cuestionario.'}</p> : <>
              <div className="flex flex-wrap gap-2">
                <span className="rounded-full bg-violet-100 px-3 py-1.5 text-xs font-semibold text-violet-700">{result.status}</span>
                <span className="rounded-full bg-slate-100 px-3 py-1.5 text-xs text-slate-500">{isEnglish ? 'Started ' : 'Iniciado '}{new Date(result.startedAtUtc).toLocaleString()}</span>
                {result.completedAtUtc ? <span className="rounded-full bg-emerald-100 px-3 py-1.5 text-xs text-emerald-700">{isEnglish ? 'Completed ' : 'Completado '}{new Date(result.completedAtUtc).toLocaleString()}</span> : null}
              </div>
              <div className="mt-5 space-y-4">{result.questions.map((question, index) => {
                const answer = result.answers.find((item) => item.factorCode === question.factorCode);
                const score = answer?.score;
                return <article key={question.factorCode} className="rounded-2xl border border-slate-200 p-5 dark:border-white/10">
                  <div className="flex items-center justify-between gap-3"><div className="flex items-center gap-2"><span className="rounded-lg bg-violet-100 px-2.5 py-1 text-xs font-bold text-violet-700">{question.factorCode}</span><span className="text-xs text-slate-400">{isEnglish ? 'Question' : 'Pregunta'} {index + 1}</span></div>{score ? <span className="rounded-full bg-indigo-600 px-3 py-1 text-xs font-bold text-white">{score}/5</span> : null}</div>
                  <p className="mt-3 text-sm font-semibold leading-6 text-slate-800 dark:text-white">{question.prompt}</p>
                  {score ? <div className="mt-3 rounded-xl bg-indigo-50 p-4 text-sm text-indigo-900 dark:bg-indigo-500/10 dark:text-indigo-100"><p className="font-semibold">{question.options[score - 1]}</p>{answer?.comment ? <p className="mt-2 border-t border-indigo-100 pt-2 text-xs leading-5 text-slate-600 dark:border-white/10 dark:text-white/60"><b>{isEnglish ? 'Employee comment: ' : 'Comentario: '}</b>{answer.comment}</p> : null}</div> : null}
                </article>;
              })}</div>
              {result.result ? (
                <section className="mt-7 overflow-hidden rounded-3xl border border-violet-200 bg-gradient-to-br from-violet-50 to-white dark:border-violet-400/20 dark:from-violet-500/10 dark:to-white/[0.02]">
                  <div className="border-b border-violet-100 p-6 dark:border-white/10">
                    <p className="text-xs font-semibold uppercase tracking-[0.16em] text-violet-600">{isEnglish ? 'Private manager analysis' : 'Análisis privado para manager'}</p>
                    <h3 className="mt-1 text-xl font-semibold text-slate-900 dark:text-white">{isEnglish ? 'Readiness scorecard' : 'Scorecard de preparación'}</h3>
                    <div className="mt-5 grid gap-3 sm:grid-cols-3">
                      <BigMetric label={isEnglish ? 'Clarity' : 'Claridad'} value={result.result.clarityScore ?? 0} />
                      <BigMetric label="Motivation" value={result.result.motivationScore ?? 0} />
                      <BigMetric label={isEnglish ? 'Follow-up actions' : 'Acciones'} value={result.result.actions.length} />
                    </div>
                  </div>
                  <div className="grid gap-7 p-6 lg:grid-cols-[minmax(0,1fr)_18rem]">
                    <div className="space-y-4">
                      {factorLabels(isEnglish).map(({ code, label }) => {
                        const value = result.result!.factorScores[code];
                        return <div key={code}>
                          <div className="flex items-center justify-between gap-3 text-sm">
                            <p className="font-medium text-slate-700 dark:text-white/70"><span className="mr-2 font-bold text-violet-600">{code}</span>{label}</p>
                            <span className={`rounded-lg px-2.5 py-1 text-xs font-bold ${scoreTone(value)}`}>{value ?? '—'} / 5</span>
                          </div>
                          <div className="mt-2 h-2.5 overflow-hidden rounded-full bg-slate-100 dark:bg-white/10">
                            <div className={`h-full rounded-full transition-all ${scoreBarTone(value)}`} style={{ width: `${(value ?? 0) * 20}%` }} />
                          </div>
                        </div>;
                      })}
                    </div>
                    <div className="rounded-2xl border border-amber-200 bg-amber-50/70 p-5 dark:border-amber-400/20 dark:bg-amber-500/5">
                      <p className="text-xs font-semibold uppercase tracking-wide text-amber-700 dark:text-amber-200">{isEnglish ? 'Recommended follow-up' : 'Seguimiento recomendado'}</p>
                      {result.result.actions.length ? (
                        <div className="mt-4 space-y-3">
                          {result.result.actions.map((action) => (
                            <div key={`${action.factorCode}-${action.summary}`} className="rounded-xl bg-white/80 p-3 dark:bg-white/5">
                              <p className="text-[11px] font-bold text-amber-700">{action.factorCode} · {action.ownerType}</p>
                              <p className="mt-1 text-xs leading-5 text-slate-600 dark:text-white/60">{action.summary}</p>
                            </div>
                          ))}
                        </div>
                      ) : (
                        <p className="mt-3 text-sm text-slate-500">{isEnglish ? 'No follow-up action generated.' : 'No se generó una acción de seguimiento.'}</p>
                      )}
                    </div>
                  </div>
                </section>
              ) : null}
            </>}
          </Section> : null}
        </main>
      </div>
    </div>
  );
}

function Section({ title, children }: { title: string; children: React.ReactNode }) {
  return <section><h2 className="text-xl font-semibold text-slate-900 dark:text-white">{title}</h2><div className="mt-5">{children}</div></section>;
}

function InfoBadge({ icon: Icon, label, value }: { icon: typeof Send; label: string; value: string }) {
  return <div className="flex items-center gap-2 rounded-xl bg-white/80 px-3 py-2 shadow-sm dark:bg-white/5"><Icon className="h-4 w-4 text-indigo-500" /><div><p className="text-[10px] uppercase text-slate-400">{label}</p><p className="text-xs font-semibold text-slate-700 dark:text-white/75">{value}</p></div></div>;
}

function BigMetric({ label, value }: { label: string; value: number }) {
  return <div className="rounded-2xl bg-indigo-50 p-4 text-center dark:bg-indigo-500/10"><p className="text-2xl font-bold text-indigo-700 dark:text-indigo-200">{value}</p><p className="mt-1 text-xs font-semibold text-indigo-600 dark:text-indigo-300">{label}</p></div>;
}

function factorLabels(isEnglish: boolean) {
  const labels: Record<string, string> = isEnglish
    ? { E1: 'Clarity', I1: 'Meaningfulness', I2: 'Willingness', I3: 'Felt capability', I4: 'Belief in success', E2: 'Resources', E3: 'Supportive norms', E4: 'Safety around mistakes' }
    : { E1: 'Claridad', I1: 'Significado', I2: 'Disposición', I3: 'Capacidad percibida', I4: 'Creencia en el éxito', E2: 'Recursos', E3: 'Normas de apoyo', E4: 'Seguridad ante errores' };
  return Object.entries(labels).map(([code, label]) => ({ code, label }));
}

function scoreTone(value: number | undefined) {
  if (value == null) return 'bg-slate-100 text-slate-400';
  if (value <= 3) return 'bg-rose-100 text-rose-700';
  if (value === 4) return 'bg-amber-100 text-amber-700';
  return 'bg-emerald-100 text-emerald-700';
}

function scoreBarTone(value: number | undefined) {
  if (value == null) return 'bg-slate-300';
  if (value <= 3) return 'bg-rose-500';
  if (value === 4) return 'bg-amber-500';
  return 'bg-emerald-500';
}
