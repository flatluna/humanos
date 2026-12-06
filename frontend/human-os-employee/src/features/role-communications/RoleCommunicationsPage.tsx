import { useQuery } from '@tanstack/react-query';
import {
  ArrowRight,
  BadgeCheck,
  BellRing,
  BookOpen,
  CheckCircle2,
  Clock3,
  Inbox,
  Languages,
  Loader2,
  Sparkles,
  Users,
} from 'lucide-react';
import { useNavigate } from 'react-router';
import { useI18n } from '@/features/capabilities/i18n/useI18n';
import { getMyRoleCommunications, type MyRoleCommunication } from './roleCommunicationApi';

export function RoleCommunicationsPage() {
  const { language } = useI18n();
  const navigate = useNavigate();
  const query = useQuery({ queryKey: ['my-role-communications'], queryFn: getMyRoleCommunications });
  const isEnglish = language.startsWith('en');

  if (query.isPending) {
    return <div className="flex justify-center py-24"><Loader2 className="h-8 w-8 animate-spin text-indigo-500" /></div>;
  }

  const communications = query.data ?? [];
  const pending = communications.filter((item) => item.status !== 'Acknowledged').length;
  const acknowledged = communications.filter((item) => item.status === 'Acknowledged').length;

  return (
    <div className="mx-auto max-w-6xl space-y-8">
      <header className="overflow-hidden rounded-[2rem] border border-indigo-200 bg-slate-950 text-white shadow-xl shadow-indigo-950/10 dark:border-indigo-400/20">
        <div className="relative px-7 py-9 sm:px-10">
          <div className="absolute -right-16 -top-24 h-64 w-64 rounded-full bg-indigo-500/20 blur-3xl" />
          <div className="absolute bottom-0 left-1/3 h-32 w-64 rounded-full bg-violet-500/10 blur-3xl" />
          <div className="relative max-w-3xl">
            <p className="flex items-center gap-2 text-xs font-semibold uppercase tracking-[0.2em] text-indigo-300">
              <Sparkles className="h-4 w-4" /> {isEnglish ? 'Change workspace' : 'Espacio de cambios'}
            </p>
            <h1 className="mt-4 text-3xl font-semibold tracking-tight sm:text-4xl">
              {isEnglish ? 'Changes that evolve your work' : 'Cambios que hacen evolucionar tu trabajo'}
            </h1>
            <p className="mt-3 max-w-2xl text-base leading-7 text-slate-300">
              {isEnglish
                ? 'Review each approved change at your pace. Understand the impact, confirm receipt, and complete the accompanying readiness questionnaire.'
                : 'Revisa cada cambio aprobado a tu ritmo. Entiende el impacto, confirma su recepción y completa el cuestionario de preparación.'}
            </p>
          </div>
        </div>
        <div className="grid border-t border-white/10 sm:grid-cols-3">
          <SummaryMetric icon={BellRing} label={isEnglish ? 'Assigned changes' : 'Cambios asignados'} value={communications.length} />
          <SummaryMetric icon={Clock3} label={isEnglish ? 'Pending review' : 'Pendientes por revisar'} value={pending} />
          <SummaryMetric icon={CheckCircle2} label={isEnglish ? 'Receipt confirmed' : 'Recepción confirmada'} value={acknowledged} />
        </div>
      </header>

      {!communications.length ? (
        <section className="rounded-3xl border border-dashed border-slate-300 bg-white p-14 text-center dark:border-white/15 dark:bg-white/5">
          <div className="mx-auto flex h-14 w-14 items-center justify-center rounded-2xl bg-slate-100 dark:bg-white/10">
            <Inbox className="h-7 w-7 text-slate-400" />
          </div>
          <h2 className="mt-5 text-xl font-semibold text-slate-900 dark:text-white">
            {isEnglish ? 'You are all caught up' : 'No tienes cambios pendientes'}
          </h2>
          <p className="mt-2 text-sm text-slate-500">
            {isEnglish ? 'New role changes and communications will appear here.' : 'Los nuevos cambios de rol y comunicaciones aparecerán aquí.'}
          </p>
        </section>
      ) : (
        <section className="space-y-4">
          <div className="flex flex-wrap items-end justify-between gap-3">
            <div>
              <p className="text-xs font-semibold uppercase tracking-[0.16em] text-indigo-600">
                {isEnglish ? 'Your change packages' : 'Tus paquetes de cambio'}
              </p>
              <h2 className="mt-1 text-2xl font-semibold text-slate-900 dark:text-white">
                {isEnglish ? 'Review each change' : 'Revisa cada cambio'}
              </h2>
            </div>
            <p className="text-sm text-slate-500">{isEnglish ? 'Open a package to continue' : 'Abre un paquete para continuar'}</p>
          </div>

          <div className="grid gap-5 xl:grid-cols-2">
            {communications.map((communication) => (
              <ChangeCard
                key={communication.communicationAssignmentId}
                communication={communication}
                onOpen={() => navigate(`/role-communications/${communication.communicationAssignmentId}`)}
              />
            ))}
          </div>
        </section>
      )}
    </div>
  );
}

function SummaryMetric({ icon: Icon, label, value }: { icon: typeof BellRing; label: string; value: number }) {
  return (
    <div className="flex items-center gap-4 border-white/10 px-7 py-5 not-last:border-b sm:not-last:border-b-0 sm:not-last:border-r">
      <div className="flex h-10 w-10 items-center justify-center rounded-xl bg-white/10">
        <Icon className="h-5 w-5 text-indigo-200" />
      </div>
      <div>
        <p className="text-2xl font-semibold">{value}</p>
        <p className="text-xs text-slate-400">{label}</p>
      </div>
    </div>
  );
}

function ChangeCard({ communication, onOpen }: { communication: MyRoleCommunication; onOpen: () => void }) {
  const isEnglish = (communication.languageCode ?? 'es').startsWith('en');
  const acknowledged = communication.status === 'Acknowledged';
  const status = acknowledged
    ? (isEnglish ? 'Completed' : 'Completado')
    : communication.status === 'ManagerFollowUpRequired'
      ? (isEnglish ? 'Follow-up requested' : 'Seguimiento solicitado')
      : (isEnglish ? 'Review required' : 'Revisión requerida');
  const statusClass = acknowledged
    ? 'bg-emerald-50 text-emerald-700 dark:bg-emerald-500/10 dark:text-emerald-200'
    : communication.status === 'ManagerFollowUpRequired'
      ? 'bg-amber-50 text-amber-700 dark:bg-amber-500/10 dark:text-amber-200'
      : 'bg-indigo-50 text-indigo-700 dark:bg-indigo-500/10 dark:text-indigo-200';

  return (
    <article className="group overflow-hidden rounded-3xl border border-slate-200 bg-white shadow-sm transition hover:-translate-y-0.5 hover:border-indigo-300 hover:shadow-xl hover:shadow-indigo-950/5 dark:border-white/10 dark:bg-white/5">
      <div className="border-b border-slate-100 bg-gradient-to-br from-white to-slate-50 p-6 dark:border-white/10 dark:from-white/5 dark:to-indigo-500/5">
        <div className="flex items-start justify-between gap-4">
          <div className="min-w-0">
            <p className="text-xs font-semibold uppercase tracking-wide text-indigo-600">{communication.content.initiativeNumber} · {communication.roleName}</p>
            <h3 className="mt-2 text-xl font-semibold leading-7 text-slate-900 dark:text-white">{communication.content.initiativeName}</h3>
            <p className="mt-1 text-sm leading-6 text-slate-500">{communication.content.title}</p>
          </div>
          <span className={`shrink-0 rounded-full px-3 py-1.5 text-xs font-semibold ${statusClass}`}>{status}</span>
        </div>

        <div className="mt-5 flex flex-wrap gap-2 text-xs text-slate-500 dark:text-white/50">
          <span className="inline-flex items-center gap-1.5 rounded-lg bg-white px-2.5 py-1.5 shadow-sm ring-1 ring-slate-200 dark:bg-white/5 dark:ring-white/10">
            <Users className="h-3.5 w-3.5" /> {communication.roleName}
          </span>
          <span className="inline-flex items-center gap-1.5 rounded-lg bg-white px-2.5 py-1.5 shadow-sm ring-1 ring-slate-200 dark:bg-white/5 dark:ring-white/10">
            <Languages className="h-3.5 w-3.5" /> {isEnglish ? 'English' : 'Español'}
          </span>
          <span className="rounded-lg bg-white px-2.5 py-1.5 shadow-sm ring-1 ring-slate-200 dark:bg-white/5 dark:ring-white/10">
            v{communication.communicationVersion}
          </span>
        </div>
      </div>

      <div className="p-6">
        <p className="line-clamp-3 text-sm leading-6 text-slate-600 dark:text-white/65">{communication.scopeSummary || communication.content.whatIsChanging}</p>
        <div className="mt-5 grid grid-cols-3 gap-2">
          <CardMetric value={communication.content.newEngramCount} label={isEnglish ? 'New' : 'Nuevos'} tone="emerald" icon={BookOpen} />
          <CardMetric value={communication.content.modifiedEngramCount} label={isEnglish ? 'To review' : 'Por repasar'} tone="amber" icon={BookOpen} />
          <CardMetric value={communication.motivationQuestionnaireId ? 1 : 0} label={isEnglish ? 'Questionnaire' : 'Cuestionario'} tone="violet" icon={BadgeCheck} />
        </div>
        <button
          type="button"
          onClick={onOpen}
          className="mt-6 flex w-full items-center justify-between rounded-xl bg-slate-900 px-4 py-3 text-sm font-semibold text-white transition group-hover:bg-indigo-600 dark:bg-white dark:text-slate-900 dark:group-hover:bg-indigo-300"
        >
          <span>{acknowledged ? (isEnglish ? 'Review completed package' : 'Ver paquete completado') : (isEnglish ? 'Open change package' : 'Abrir paquete de cambio')}</span>
          {acknowledged ? <CheckCircle2 className="h-4 w-4" /> : <ArrowRight className="h-4 w-4 transition group-hover:translate-x-1" />}
        </button>
      </div>
    </article>
  );
}

function CardMetric({ value, label, tone, icon: Icon }: { value: number; label: string; tone: 'emerald' | 'amber' | 'violet'; icon: typeof BookOpen }) {
  const toneClass = {
    emerald: 'bg-emerald-50 text-emerald-700 dark:bg-emerald-500/10 dark:text-emerald-200',
    amber: 'bg-amber-50 text-amber-700 dark:bg-amber-500/10 dark:text-amber-200',
    violet: 'bg-violet-50 text-violet-700 dark:bg-violet-500/10 dark:text-violet-200',
  }[tone];
  return (
    <div className={`rounded-xl p-3 ${toneClass}`}>
      <div className="flex items-center gap-2">
        <Icon className="h-3.5 w-3.5" />
        <span className="text-lg font-bold">{value}</span>
      </div>
      <p className="mt-1 text-[11px] font-medium">{label}</p>
    </div>
  );
}
