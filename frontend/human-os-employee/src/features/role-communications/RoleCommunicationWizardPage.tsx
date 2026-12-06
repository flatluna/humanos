import { useEffect, useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  ArrowLeft,
  ArrowRight,
  BadgeCheck,
  BookOpen,
  Check,
  CheckCircle2,
  ChevronRight,
  ClipboardList,
  HelpCircle,
  Inbox,
  Languages,
  Loader2,
  LockKeyhole,
  Mail,
  MessageCircle,
  Send,
  ShieldCheck,
  Sparkles,
} from 'lucide-react';
import { useNavigate, useParams } from 'react-router';
import { useI18n } from '@/features/capabilities/i18n/useI18n';
import { MotivationQuestionnaire } from './MotivationQuestionnaire';
import {
  acknowledgeRoleCommunication,
  getMyRoleCommunications,
  openRoleCommunication,
  requestCommunicationClarification,
  type MyRoleCommunication,
} from './roleCommunicationApi';

type WizardStep = {
  id: 'overview' | 'impact' | 'learning' | 'confirmation' | 'questionnaire';
  label: string;
  description: string;
  icon: typeof Mail;
};

export function RoleCommunicationWizardPage() {
  const { communicationId } = useParams<{ communicationId: string }>();
  const navigate = useNavigate();
  const { language } = useI18n();
  const queryClient = useQueryClient();
  const [activeStep, setActiveStep] = useState(0);
  const [question, setQuestion] = useState('');
  const [questionProgress, setQuestionProgress] = useState({ answered: 0, total: 0 });
  const query = useQuery({ queryKey: ['my-role-communications'], queryFn: getMyRoleCommunications });
  const communication = query.data?.find((item) => item.communicationAssignmentId === communicationId);
  const isEnglish = (communication?.languageCode ?? language).startsWith('en');
  const steps: WizardStep[] = [
    { id: 'overview', label: isEnglish ? 'Overview' : 'Resumen', description: isEnglish ? 'Message and context' : 'Mensaje y contexto', icon: Mail },
    { id: 'impact', label: isEnglish ? 'Role impact' : 'Impacto en tu rol', description: isEnglish ? 'What changes' : 'Qué cambia', icon: Sparkles },
    { id: 'learning', label: isEnglish ? 'Learning' : 'Aprendizaje', description: isEnglish ? 'Courses and Engrams' : 'Cursos y Engrams', icon: BookOpen },
    { id: 'confirmation', label: isEnglish ? 'Confirmation' : 'Confirmación', description: isEnglish ? 'Acknowledge or ask' : 'Confirmar o consultar', icon: ShieldCheck },
    { id: 'questionnaire', label: isEnglish ? 'Questionnaire' : 'Cuestionario', description: isEnglish ? 'Readiness check' : 'Preparación', icon: ClipboardList },
  ];

  const open = useMutation({
    mutationFn: openRoleCommunication,
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ['my-role-communications'] }),
  });
  const acknowledge = useMutation({
    mutationFn: acknowledgeRoleCommunication,
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['my-role-communications'] });
      setActiveStep(4);
    },
  });
  const clarify = useMutation({
    mutationFn: ({ id, text }: { id: string; text: string }) => requestCommunicationClarification(id, text),
    onSuccess: () => {
      setQuestion('');
      queryClient.invalidateQueries({ queryKey: ['my-role-communications'] });
    },
  });

  useEffect(() => {
    if (communication?.status === 'Sent') open.mutate(communication.communicationAssignmentId);
  }, [communication?.communicationAssignmentId, communication?.status]);

  if (query.isPending) {
    return <div className="flex justify-center py-24"><Loader2 className="h-8 w-8 animate-spin text-indigo-500" /></div>;
  }

  if (!communication) {
    return (
      <div className="mx-auto max-w-xl rounded-3xl border border-slate-200 bg-white p-12 text-center dark:border-white/10 dark:bg-white/5">
        <Inbox className="mx-auto h-10 w-10 text-slate-300" />
        <h1 className="mt-4 text-xl font-semibold text-slate-900 dark:text-white">{isEnglish ? 'Change package not found' : 'Paquete de cambio no encontrado'}</h1>
        <button onClick={() => navigate('/role-communications')} className="mt-5 inline-flex items-center gap-2 rounded-xl bg-slate-900 px-4 py-2.5 text-sm font-semibold text-white dark:bg-white dark:text-slate-900">
          <ArrowLeft className="h-4 w-4" /> {isEnglish ? 'Back to packages' : 'Volver a paquetes'}
        </button>
      </div>
    );
  }

  const acknowledged = communication.status === 'Acknowledged';
  const questionnaireLocked = !acknowledged || !communication.motivationQuestionnaireId;
  const currentStep = steps[activeStep];

  return (
    <div className="-mx-4 min-h-[calc(100vh-5rem)] bg-slate-50/70 sm:-mx-6 lg:-mx-8 dark:bg-transparent">
      <div className="mx-auto max-w-[1500px]">
        <header className="border-b border-slate-200 bg-white px-5 py-5 dark:border-white/10 dark:bg-slate-950/60 sm:px-8">
          <button onClick={() => navigate('/role-communications')} className="inline-flex items-center gap-2 text-sm font-semibold text-slate-500 hover:text-indigo-600">
            <ArrowLeft className="h-4 w-4" /> {isEnglish ? 'All change packages' : 'Todos los paquetes de cambio'}
          </button>
          <div className="mt-4 flex flex-wrap items-start justify-between gap-4">
            <div className="min-w-0">
              <p className="text-xs font-semibold uppercase tracking-[0.16em] text-indigo-600">{communication.content.initiativeNumber} · {isEnglish ? 'Employee change package' : 'Paquete de cambio'}</p>
              <h1 className="mt-2 text-2xl font-semibold tracking-tight text-slate-900 dark:text-white sm:text-3xl">{communication.content.initiativeName}</h1>
              <p className="mt-2 text-sm text-slate-500">{communication.content.title} · {communication.roleName} · v{communication.communicationVersion}</p>
            </div>
            <div className="flex flex-wrap gap-2">
              <span className="inline-flex items-center gap-1.5 rounded-full bg-indigo-50 px-3 py-1.5 text-xs font-semibold text-indigo-700 dark:bg-indigo-500/10 dark:text-indigo-200">
                <Languages className="h-3.5 w-3.5" /> {isEnglish ? 'English package' : 'Paquete en español'}
              </span>
              <span className={`inline-flex items-center gap-1.5 rounded-full px-3 py-1.5 text-xs font-semibold ${acknowledged ? 'bg-emerald-50 text-emerald-700 dark:bg-emerald-500/10 dark:text-emerald-200' : 'bg-amber-50 text-amber-700 dark:bg-amber-500/10 dark:text-amber-200'}`}>
                {acknowledged ? <CheckCircle2 className="h-3.5 w-3.5" /> : <ClockIcon />}
                {acknowledged ? (isEnglish ? 'Acknowledged' : 'Confirmado') : (isEnglish ? 'Action required' : 'Acción requerida')}
              </span>
            </div>
          </div>
        </header>

        <div className="grid lg:grid-cols-[19rem_minmax(0,1fr)]">
          <aside className="border-b border-slate-200 bg-white px-5 py-6 dark:border-white/10 dark:bg-slate-950/40 lg:min-h-[calc(100vh-14rem)] lg:border-b-0 lg:border-r lg:px-6">
            <p className="text-xs font-semibold uppercase tracking-[0.16em] text-slate-400">{isEnglish ? 'Package workflow' : 'Flujo del paquete'}</p>
            <nav className="mt-5 grid gap-2 sm:grid-cols-5 lg:grid-cols-1" aria-label={isEnglish ? 'Change package steps' : 'Pasos del paquete de cambio'}>
              {steps.map((step, index) => {
                const Icon = step.icon;
                const complete = index < activeStep || (step.id === 'confirmation' && acknowledged);
                const locked = step.id === 'questionnaire' && questionnaireLocked;
                return (
                  <button
                    key={step.id}
                    type="button"
                    disabled={locked}
                    onClick={() => setActiveStep(index)}
                    className={`group flex min-h-16 items-center gap-3 rounded-2xl px-3.5 py-3 text-left transition disabled:cursor-not-allowed disabled:opacity-55 lg:px-4 ${
                      activeStep === index
                        ? 'bg-indigo-600 text-white shadow-lg shadow-indigo-600/15'
                        : 'text-slate-600 hover:bg-slate-100 dark:text-white/65 dark:hover:bg-white/5'
                    }`}
                  >
                    <span className={`flex h-9 w-9 shrink-0 items-center justify-center rounded-xl ${
                      activeStep === index ? 'bg-white/15' : complete ? 'bg-emerald-100 text-emerald-600 dark:bg-emerald-500/15 dark:text-emerald-300' : 'bg-slate-100 text-slate-500 dark:bg-white/10'
                    }`}>
                      {locked ? <LockKeyhole className="h-4 w-4" /> : complete ? <Check className="h-4 w-4" /> : <Icon className="h-4 w-4" />}
                    </span>
                    <span className="min-w-0">
                      <span className="block text-sm font-semibold">{step.label}</span>
                      <span className={`mt-0.5 hidden text-xs lg:block ${activeStep === index ? 'text-indigo-100' : 'text-slate-400'}`}>{step.description}</span>
                    </span>
                  </button>
                );
              })}
            </nav>
            <div className="mt-7 hidden rounded-2xl border border-slate-200 bg-slate-50 p-4 lg:block dark:border-white/10 dark:bg-white/5">
              <p className="text-xs font-semibold text-slate-700 dark:text-white/75">{isEnglish ? 'Package progress' : 'Progreso del paquete'}</p>
              <div className="mt-3 h-1.5 overflow-hidden rounded-full bg-slate-200 dark:bg-white/10">
                <div className="h-full rounded-full bg-indigo-600 transition-all" style={{ width: `${((activeStep + 1) / steps.length) * 100}%` }} />
              </div>
              <p className="mt-2 text-xs text-slate-400">{activeStep + 1} / {steps.length} · {isEnglish ? 'steps' : 'pasos'}</p>
              {questionProgress.total > 0 ? (
                <p className="mt-1 text-xs font-semibold text-violet-600 dark:text-violet-300">
                  {isEnglish ? 'Questions answered: ' : 'Preguntas contestadas: '}{questionProgress.answered} / {questionProgress.total}
                </p>
              ) : null}
            </div>
          </aside>

          <main className="min-w-0 px-5 py-7 sm:px-8 lg:px-10">
            <div className="mx-auto max-w-4xl">
              <div className="mb-6">
                <p className="text-xs font-semibold uppercase tracking-[0.15em] text-indigo-600">{isEnglish ? `Step ${activeStep + 1} of ${steps.length}` : `Paso ${activeStep + 1} de ${steps.length}`}</p>
                <h2 className="mt-2 text-2xl font-semibold text-slate-900 dark:text-white">{currentStep.label}</h2>
                <p className="mt-1 text-sm text-slate-500">{currentStep.description}</p>
              </div>

              {activeStep === 0 ? <OverviewStep communication={communication} isEnglish={isEnglish} /> : null}
              {activeStep === 1 ? <ImpactStep communication={communication} isEnglish={isEnglish} /> : null}
              {activeStep === 2 ? <LearningStep communication={communication} isEnglish={isEnglish} /> : null}
              {activeStep === 3 ? (
                <ConfirmationStep
                  communication={communication}
                  isEnglish={isEnglish}
                  question={question}
                  onQuestionChange={setQuestion}
                  acknowledging={acknowledge.isPending}
                  clarifying={clarify.isPending}
                  onAcknowledge={() => acknowledge.mutate(communication.communicationAssignmentId)}
                  onClarify={() => clarify.mutate({ id: communication.communicationAssignmentId, text: question })}
                  acknowledgeError={acknowledge.error instanceof Error ? acknowledge.error.message : null}
                  clarificationError={clarify.error instanceof Error ? clarify.error.message : null}
                />
              ) : null}
              {activeStep === 4 && communication.motivationQuestionnaireId ? (
                <MotivationQuestionnaire
                  questionnaireId={communication.motivationQuestionnaireId}
                  communicationAssignmentId={communication.communicationAssignmentId}
                  isEnglish={isEnglish}
                  onProgressChange={setQuestionProgress}
                />
              ) : null}

              <div className="mt-8 flex items-center justify-between border-t border-slate-200 pt-5 dark:border-white/10">
                <button
                  type="button"
                  disabled={activeStep === 0}
                  onClick={() => setActiveStep((step) => Math.max(0, step - 1))}
                  className="inline-flex items-center gap-2 rounded-xl border border-slate-200 bg-white px-4 py-2.5 text-sm font-semibold text-slate-600 hover:border-slate-300 disabled:cursor-not-allowed disabled:opacity-40 dark:border-white/10 dark:bg-white/5 dark:text-white/70"
                >
                  <ArrowLeft className="h-4 w-4" /> {isEnglish ? 'Previous' : 'Anterior'}
                </button>
                {activeStep < steps.length - 1 ? (
                  <button
                    type="button"
                    disabled={activeStep === 3 && !acknowledged}
                    onClick={() => setActiveStep((step) => Math.min(steps.length - 1, step + 1))}
                    className="inline-flex items-center gap-2 rounded-xl bg-indigo-600 px-5 py-2.5 text-sm font-semibold text-white hover:bg-indigo-700 disabled:cursor-not-allowed disabled:opacity-40"
                  >
                    {isEnglish ? 'Continue' : 'Continuar'} <ArrowRight className="h-4 w-4" />
                  </button>
                ) : (
                  <button type="button" onClick={() => navigate('/role-communications')} className="inline-flex items-center gap-2 rounded-xl bg-slate-900 px-5 py-2.5 text-sm font-semibold text-white dark:bg-white dark:text-slate-900">
                    {isEnglish ? 'Back to all packages' : 'Volver a todos los paquetes'} <ChevronRight className="h-4 w-4" />
                  </button>
                )}
              </div>
            </div>
          </main>
        </div>
      </div>
    </div>
  );
}

function OverviewStep({ communication, isEnglish }: { communication: MyRoleCommunication; isEnglish: boolean }) {
  return (
    <div className="space-y-5">
      {communication.managerMessage ? (
        <section className="rounded-3xl border border-sky-200 bg-gradient-to-br from-sky-50 to-indigo-50 p-6 dark:border-sky-400/20 dark:from-sky-500/10 dark:to-indigo-500/5">
          <p className="flex items-center gap-2 text-xs font-semibold uppercase tracking-[0.14em] text-sky-700 dark:text-sky-200"><Mail className="h-4 w-4" /> {isEnglish ? 'Message from your manager' : 'Mensaje de tu manager'}</p>
          <p className="mt-4 whitespace-pre-line text-base leading-8 text-slate-700 dark:text-white/75">{communication.managerMessage}</p>
        </section>
      ) : null}
      <section className="grid gap-4 sm:grid-cols-2">
        <InfoCard label={isEnglish ? 'Change' : 'Cambio'} value={communication.content.initiativeName} />
        <InfoCard label={isEnglish ? 'Your role' : 'Tu rol'} value={communication.roleName} />
        <InfoCard label={isEnglish ? 'Source' : 'Origen'} value={[communication.content.sourceType, communication.content.sourceName].filter(Boolean).join(' · ') || '—'} />
        <InfoCard label={isEnglish ? 'Version' : 'Versión'} value={`Role Card v${communication.roleCardVersion} · ${isEnglish ? 'Communication' : 'Comunicación'} v${communication.communicationVersion}`} />
      </section>
    </div>
  );
}

function ImpactStep({ communication, isEnglish }: { communication: MyRoleCommunication; isEnglish: boolean }) {
  return (
    <div className="space-y-5">
      <section className="rounded-3xl border border-indigo-200 bg-white p-7 shadow-sm dark:border-indigo-400/20 dark:bg-white/5">
        <p className="text-xs font-semibold uppercase tracking-wider text-indigo-500">{isEnglish ? 'What changes in your work' : 'Qué cambia en tu trabajo'}</p>
        <p className="mt-4 whitespace-pre-line text-lg leading-8 text-slate-700 dark:text-white/75">{communication.content.whatIsChanging}</p>
      </section>
      {communication.content.whatIsNotChanging ? (
        <section className="rounded-3xl border border-slate-200 bg-slate-50 p-7 dark:border-white/10 dark:bg-white/[0.03]">
          <p className="text-xs font-semibold uppercase tracking-wider text-emerald-600">{isEnglish ? 'What stays the same' : 'Qué permanece igual'}</p>
          <p className="mt-3 text-base leading-7 text-slate-600 dark:text-white/65">{communication.content.whatIsNotChanging}</p>
        </section>
      ) : null}
      {communication.scopeSummary ? (
        <section className="rounded-2xl border border-violet-200 bg-violet-50/50 p-5 dark:border-violet-400/20 dark:bg-violet-500/5">
          <p className="text-xs font-semibold uppercase tracking-wide text-violet-600">{isEnglish ? 'Scope' : 'Alcance'}</p>
          <p className="mt-2 text-sm leading-6 text-slate-600 dark:text-white/65">{communication.scopeSummary}</p>
        </section>
      ) : null}
    </div>
  );
}

function LearningStep({ communication, isEnglish }: { communication: MyRoleCommunication; isEnglish: boolean }) {
  const hasLearning = communication.content.lessonsImpacted > 0;
  return (
    <div className="space-y-6">
      <section className="grid gap-4 sm:grid-cols-3">
        <BigMetric value={communication.content.newEngramCount} label={isEnglish ? 'New Engrams' : 'Engrams nuevos'} tone="emerald" />
        <BigMetric value={communication.content.modifiedEngramCount} label={isEnglish ? 'Engrams to review' : 'Engrams a repasar'} tone="amber" />
        <BigMetric value={communication.content.lessonsImpacted} label={isEnglish ? 'Impacted lessons' : 'Lecciones impactadas'} tone="indigo" />
      </section>
      {hasLearning ? (
        <section className="rounded-3xl border border-slate-200 bg-white p-7 dark:border-white/10 dark:bg-white/5">
          <div className="space-y-3">
            {communication.content.newEngramTitles.map((title) => <LearningItem key={`new-${title}`} title={title} label={isEnglish ? 'Learn' : 'Aprender'} tone="emerald" />)}
            {communication.content.modifiedEngramTitles.map((title) => <LearningItem key={`review-${title}`} title={title} label={isEnglish ? 'Review' : 'Repasar'} tone="amber" />)}
          </div>
          {communication.content.publishedCourseUrl ? (
            <a href={communication.content.publishedCourseUrl} className="mt-6 inline-flex items-center gap-2 rounded-xl bg-indigo-600 px-4 py-2.5 text-sm font-semibold text-white hover:bg-indigo-700">
              <BookOpen className="h-4 w-4" /> {isEnglish ? 'Open published course' : 'Abrir curso publicado'} <ArrowRight className="h-4 w-4" />
            </a>
          ) : null}
        </section>
      ) : (
        <section className="rounded-3xl border border-dashed border-slate-300 bg-white p-10 text-center dark:border-white/15 dark:bg-white/5">
          <BookOpen className="mx-auto h-8 w-8 text-slate-300" />
          <p className="mt-3 font-semibold text-slate-700 dark:text-white/75">{isEnglish ? 'No additional learning required' : 'No se requiere aprendizaje adicional'}</p>
          <p className="mt-1 text-sm text-slate-500">{isEnglish ? 'This package focuses on communication and readiness.' : 'Este paquete se centra en la comunicación y la preparación.'}</p>
        </section>
      )}
    </div>
  );
}

function ConfirmationStep({
  communication, isEnglish, question, onQuestionChange, acknowledging, clarifying, onAcknowledge, onClarify,
  acknowledgeError, clarificationError,
}: {
  communication: MyRoleCommunication;
  isEnglish: boolean;
  question: string;
  onQuestionChange: (value: string) => void;
  acknowledging: boolean;
  clarifying: boolean;
  onAcknowledge: () => void;
  onClarify: () => void;
  acknowledgeError: string | null;
  clarificationError: string | null;
}) {
  const acknowledged = communication.status === 'Acknowledged';
  return (
    <div className="space-y-5">
      {acknowledged ? (
        <section className="rounded-3xl border border-emerald-200 bg-emerald-50 p-8 text-center dark:border-emerald-400/20 dark:bg-emerald-500/10">
          <CheckCircle2 className="mx-auto h-12 w-12 text-emerald-600 dark:text-emerald-300" />
          <h3 className="mt-4 text-xl font-semibold text-emerald-900 dark:text-emerald-100">{isEnglish ? 'Receipt confirmed' : 'Recepción confirmada'}</h3>
          <p className="mt-2 text-sm text-emerald-800/75 dark:text-emerald-100/70">{communication.acknowledgedAtUtc ? new Date(communication.acknowledgedAtUtc).toLocaleString() : ''}</p>
        </section>
      ) : (
        <section className="rounded-3xl border border-indigo-200 bg-white p-8 dark:border-indigo-400/20 dark:bg-white/5">
          <div className="flex h-12 w-12 items-center justify-center rounded-2xl bg-indigo-100 text-indigo-600 dark:bg-indigo-500/15 dark:text-indigo-300"><ShieldCheck className="h-6 w-6" /></div>
          <h3 className="mt-5 text-xl font-semibold text-slate-900 dark:text-white">{isEnglish ? 'Confirm that you reviewed this package' : 'Confirma que revisaste este paquete'}</h3>
          <p className="mt-2 text-sm leading-6 text-slate-500">{isEnglish ? 'Acknowledgement unlocks the approved readiness questionnaire.' : 'La confirmación habilita el cuestionario aprobado de preparación.'}</p>
          <button disabled={acknowledging} onClick={onAcknowledge} className="mt-6 inline-flex items-center gap-2 rounded-xl bg-indigo-600 px-5 py-3 text-sm font-semibold text-white hover:bg-indigo-700 disabled:opacity-50">
            {acknowledging ? <Loader2 className="h-4 w-4 animate-spin" /> : <BadgeCheck className="h-4 w-4" />}
            {isEnglish ? 'I received and reviewed this change' : 'Recibí y revisé este cambio'}
          </button>
          {acknowledgeError ? <p className="mt-3 rounded-xl bg-rose-50 p-3 text-sm text-rose-700 dark:bg-rose-500/10 dark:text-rose-200">{acknowledgeError}</p> : null}
        </section>
      )}

      {!communication.openClarification ? (
        <section className="rounded-3xl border border-amber-200 bg-amber-50/50 p-6 dark:border-amber-400/20 dark:bg-amber-500/5">
          <p className="flex items-center gap-2 font-semibold text-amber-900 dark:text-amber-100"><HelpCircle className="h-5 w-5" /> {isEnglish ? 'Need clarification from your manager?' : '¿Necesitas una aclaración de tu manager?'}</p>
          <p className="mt-2 text-sm leading-6 text-amber-800/75 dark:text-amber-100/70">{isEnglish ? 'Ask a question or request follow-up without adding text.' : 'Haz una pregunta o solicita seguimiento sin agregar texto.'}</p>
          <textarea
            value={question}
            onChange={(event) => onQuestionChange(event.target.value)}
            placeholder={isEnglish ? 'Optional question' : 'Pregunta opcional'}
            rows={3}
            className="mt-4 w-full rounded-xl border border-amber-200 bg-white p-3 text-sm outline-none focus:border-amber-400 focus:ring-2 focus:ring-amber-100 dark:border-white/10 dark:bg-white/5"
          />
          <button disabled={clarifying} onClick={onClarify} className="mt-3 inline-flex items-center gap-2 rounded-xl bg-amber-600 px-4 py-2.5 text-sm font-semibold text-white hover:bg-amber-700 disabled:opacity-50">
            <MessageCircle className="h-4 w-4" /> {isEnglish ? 'Request follow-up' : 'Solicitar seguimiento'}
          </button>
          {clarificationError ? <p className="mt-3 rounded-xl bg-rose-50 p-3 text-sm text-rose-700 dark:bg-rose-500/10 dark:text-rose-200">{clarificationError}</p> : null}
        </section>
      ) : (
        <section className="rounded-2xl border border-amber-200 bg-amber-50 p-5 text-sm text-amber-900 dark:border-amber-400/20 dark:bg-amber-500/10 dark:text-amber-100">
          <Send className="mr-2 inline h-4 w-4" /> {isEnglish ? 'Your clarification request was sent to your manager.' : 'Tu solicitud de aclaración fue enviada a tu manager.'}
        </section>
      )}
    </div>
  );
}

function InfoCard({ label, value }: { label: string; value: string }) {
  return <div className="rounded-2xl border border-slate-200 bg-white p-5 dark:border-white/10 dark:bg-white/5"><p className="text-xs font-semibold uppercase tracking-wide text-slate-400">{label}</p><p className="mt-2 text-sm font-semibold leading-6 text-slate-700 dark:text-white/75">{value}</p></div>;
}

function BigMetric({ value, label, tone }: { value: number; label: string; tone: 'emerald' | 'amber' | 'indigo' }) {
  const classes = {
    emerald: 'bg-emerald-50 text-emerald-700 dark:bg-emerald-500/10 dark:text-emerald-200',
    amber: 'bg-amber-50 text-amber-700 dark:bg-amber-500/10 dark:text-amber-200',
    indigo: 'bg-indigo-50 text-indigo-700 dark:bg-indigo-500/10 dark:text-indigo-200',
  }[tone];
  return <div className={`rounded-2xl p-5 ${classes}`}><p className="text-3xl font-bold">{value}</p><p className="mt-1 text-sm font-medium">{label}</p></div>;
}

function LearningItem({ title, label, tone }: { title: string; label: string; tone: 'emerald' | 'amber' }) {
  const classes = tone === 'emerald' ? 'bg-emerald-100 text-emerald-700' : 'bg-amber-100 text-amber-700';
  return (
    <div className="flex items-center gap-4 rounded-xl bg-slate-50 p-4 dark:bg-white/[0.03]">
      <span className={`rounded-lg px-2.5 py-1 text-xs font-semibold ${classes}`}>{label}</span>
      <span className="text-sm font-medium text-slate-700 dark:text-white/75">{title}</span>
    </div>
  );
}

function ClockIcon() {
  return <span className="h-2 w-2 rounded-full bg-current" />;
}
