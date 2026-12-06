import { useMemo, useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import {
  ArrowLeft,
  BarChart3,
  CheckCircle2,
  ChevronRight,
  CircleHelp,
  ClipboardCheck,
  Eye,
  MailCheck,
  RefreshCw,
  Search,
  Send,
  Users,
} from 'lucide-react';
import { useNavigate, useParams } from 'react-router';
import { useTranslation } from 'react-i18next';
import { getRoleCommunicationWorkspace, type RoleCommunicationAssignmentDto } from '@/api/roleCommunicationApi';
import { listMotivationResults, type RoleMotivationResultSummaryDto } from '@/api/roleMotivationApi';

type EmployeeRow = {
  assignment: RoleCommunicationAssignmentDto;
  result?: RoleMotivationResultSummaryDto;
};

export function ChangeTrackingPage() {
  const { initiativeId } = useParams<{ initiativeId: string }>();
  const { i18n } = useTranslation();
  const navigate = useNavigate();
  const isEnglish = i18n.language.startsWith('en');
  const [search, setSearch] = useState('');
  const [filter, setFilter] = useState<'all' | 'needs-action' | 'complete'>('all');
  const workspace = useQuery({
    queryKey: ['role-communications', initiativeId],
    queryFn: () => getRoleCommunicationWorkspace(initiativeId!),
    enabled: Boolean(initiativeId),
    refetchInterval: 5000,
    refetchOnWindowFocus: true,
  });
  const results = useQuery({
    queryKey: ['role-motivation-results', initiativeId],
    queryFn: () => listMotivationResults(initiativeId!),
    enabled: Boolean(initiativeId),
    refetchInterval: 5000,
    refetchOnWindowFocus: true,
  });

  const rows = useMemo<EmployeeRow[]>(() => {
    const assignments = workspace.data?.assignments.filter((item) =>
      !['Cancelled', 'Superseded', 'ReadyToSend', 'NotPrepared'].includes(item.status),
    ) ?? [];
    return assignments.map((assignment) => ({
      assignment,
      result: results.data
        ?.filter((item) => item.personId === assignment.personId)
        .sort((left, right) => new Date(right.startedAtUtc).getTime() - new Date(left.startedAtUtc).getTime())[0],
    }));
  }, [results.data, workspace.data?.assignments]);

  const visibleRows = rows.filter(({ assignment, result }) => {
    const matchesSearch = `${assignment.personName} ${assignment.roleName} ${assignment.content.initiativeName}`
      .toLowerCase().includes(search.trim().toLowerCase());
    const completed = assignment.status === 'Acknowledged' && Boolean(result?.completedAtUtc);
    const needsAction = !completed || assignment.status === 'ManagerFollowUpRequired';
    return matchesSearch && (filter === 'all' || (filter === 'complete' ? completed : needsAction));
  });

  const total = rows.length;
  const sent = rows.length;
  const opened = rows.filter(({ assignment }) => Boolean(assignment.openedAtUtc)).length;
  const acknowledged = rows.filter(({ assignment }) => Boolean(assignment.acknowledgedAtUtc)).length;
  const questionnaireCompleted = rows.filter(({ result }) => Boolean(result?.completedAtUtc)).length;
  const needsFollowUp = rows.filter(({ assignment }) => assignment.status === 'ManagerFollowUpRequired').length;
  const completionRate = total ? Math.round((questionnaireCompleted / total) * 100) : 0;

  return (
    <div className="mx-auto max-w-7xl space-y-6">
      <button onClick={() => navigate(`/enterprise-evolution/initiatives/${initiativeId}`)} className="inline-flex items-center gap-2 text-sm text-slate-400 hover:text-slate-600">
        <ArrowLeft className="h-4 w-4" /> {isEnglish ? 'Initiative workspace' : 'Espacio de iniciativa'}
      </button>

      <header className="overflow-hidden rounded-3xl border border-teal-200 bg-gradient-to-br from-white via-teal-50 to-emerald-50 dark:border-teal-400/20 dark:from-white/5 dark:to-emerald-500/5">
        <div className="flex flex-wrap items-start justify-between gap-5 p-7">
          <div>
            <p className="text-xs font-semibold uppercase tracking-[0.16em] text-teal-600">8 · {isEnglish ? 'Change tracking' : 'Seguimiento del cambio'}</p>
            <h1 className="mt-2 text-3xl font-semibold text-slate-900 dark:text-white">{isEnglish ? 'Employee progress' : 'Progreso por empleado'}</h1>
            <p className="mt-2 max-w-3xl text-base leading-6 text-slate-600 dark:text-white/60">
              {isEnglish ? 'One operational view from delivery through acknowledgement and private readiness review.' : 'Una vista operativa desde la entrega hasta la confirmación y revisión privada de preparación.'}
            </p>
          </div>
          <div className="flex items-center gap-3 rounded-2xl bg-white/80 px-4 py-3 shadow-sm dark:bg-white/5">
            <div className="relative h-12 w-12">
              <svg viewBox="0 0 44 44" className="h-12 w-12 -rotate-90">
                <circle cx="22" cy="22" r="18" fill="none" strokeWidth="4" className="stroke-slate-200 dark:stroke-white/10" />
                <circle cx="22" cy="22" r="18" fill="none" strokeWidth="4" strokeLinecap="round" className="stroke-teal-500" strokeDasharray={`${completionRate * 1.13} 113`} />
              </svg>
              <span className="absolute inset-0 flex items-center justify-center text-xs font-bold text-slate-700 dark:text-white">{completionRate}%</span>
            </div>
            <div>
              <p className="text-xs font-semibold uppercase tracking-wide text-slate-400">{isEnglish ? 'Completed' : 'Completado'}</p>
              <p className="text-sm font-semibold text-slate-800 dark:text-white">{questionnaireCompleted} / {total}</p>
            </div>
          </div>
        </div>
        <div className="grid grid-cols-2 border-t border-teal-100 bg-white/50 md:grid-cols-6 dark:border-white/10 dark:bg-white/[0.03]">
          <Metric label={isEnglish ? 'Affected' : 'Afectados'} value={workspace.data?.totalAffectedPeople ?? 0} icon={Users} />
          <Metric label={isEnglish ? 'Delivered' : 'Entregados'} value={sent} icon={Send} />
          <Metric label={isEnglish ? 'Opened' : 'Abiertos'} value={opened} icon={Eye} />
          <Metric label={isEnglish ? 'Acknowledged' : 'Confirmados'} value={acknowledged} icon={CheckCircle2} />
          <Metric label={isEnglish ? 'Questionnaires' : 'Cuestionarios'} value={questionnaireCompleted} icon={ClipboardCheck} />
          <Metric label={isEnglish ? 'Follow-up' : 'Seguimiento'} value={needsFollowUp} icon={CircleHelp} alert />
        </div>
      </header>

      <section className="overflow-hidden rounded-3xl border border-slate-200 bg-white shadow-sm dark:border-white/10 dark:bg-white/5">
        <div className="flex flex-wrap items-center justify-between gap-3 border-b border-slate-100 p-5 dark:border-white/10">
          <div>
            <h2 className="text-lg font-semibold text-slate-900 dark:text-white">{isEnglish ? 'Delivery register' : 'Registro de entregas'}</h2>
            <p className="mt-1 text-xs text-slate-400">
              {workspace.isFetching || results.isFetching ? (isEnglish ? 'Refreshing live status…' : 'Actualizando estado…') : (isEnglish ? 'Auto-refreshes every 5 seconds' : 'Actualización automática cada 5 segundos')}
            </p>
          </div>
          <div className="flex flex-wrap items-center gap-3">
            <div className="flex rounded-xl bg-slate-100 p-1 dark:bg-white/5">
              {([
                ['all', isEnglish ? 'All' : 'Todos'],
                ['needs-action', isEnglish ? 'Needs action' : 'Pendientes'],
                ['complete', isEnglish ? 'Complete' : 'Completos'],
              ] as const).map(([value, label]) => (
                <button key={value} onClick={() => setFilter(value)} className={`rounded-lg px-3 py-1.5 text-xs font-semibold ${filter === value ? 'bg-white text-slate-900 shadow-sm dark:bg-white/10 dark:text-white' : 'text-slate-500'}`}>{label}</button>
              ))}
            </div>
            <div className="relative">
              <Search className="pointer-events-none absolute left-3 top-1/2 h-4 w-4 -translate-y-1/2 text-slate-400" />
              <input value={search} onChange={(event) => setSearch(event.target.value)} placeholder={isEnglish ? 'Search employee or role' : 'Buscar empleado o rol'} className="rounded-xl border border-slate-200 bg-white py-2.5 pl-9 pr-3 text-sm outline-none focus:border-teal-400 dark:border-white/10 dark:bg-white/5" />
            </div>
            <button type="button" onClick={() => { workspace.refetch(); results.refetch(); }} className="rounded-xl border border-slate-200 p-2.5 text-slate-500 hover:bg-slate-50 dark:border-white/10 dark:hover:bg-white/5" title={isEnglish ? 'Refresh now' : 'Actualizar ahora'}>
              <RefreshCw className={`h-4 w-4 ${workspace.isFetching || results.isFetching ? 'animate-spin' : ''}`} />
            </button>
          </div>
        </div>

        <div className="overflow-x-auto">
          <table className="w-full min-w-[980px]">
            <thead className="bg-slate-50 text-left text-[11px] font-semibold uppercase tracking-wide text-slate-400 dark:bg-white/[0.03]">
              <tr>
                <th className="px-5 py-3">{isEnglish ? 'Employee' : 'Empleado'}</th>
                <th className="px-4 py-3">{isEnglish ? 'Delivered' : 'Entregado'}</th>
                <th className="px-4 py-3">{isEnglish ? 'Opened' : 'Abierto'}</th>
                <th className="px-4 py-3">{isEnglish ? 'Acknowledged' : 'Confirmado'}</th>
                <th className="px-4 py-3">{isEnglish ? 'Questionnaire' : 'Cuestionario'}</th>
                <th className="px-4 py-3">{isEnglish ? 'Internal result' : 'Resultado interno'}</th>
                <th className="px-5 py-3" />
              </tr>
            </thead>
            <tbody className="divide-y divide-slate-100 dark:divide-white/10">
              {visibleRows.map(({ assignment, result }) => (
                <tr key={assignment.communicationAssignmentId} className="hover:bg-slate-50/80 dark:hover:bg-white/[0.03]">
                  <td className="px-5 py-4">
                    <p className="font-semibold text-slate-900 dark:text-white">{assignment.personName}</p>
                    <p className="mt-0.5 text-xs text-slate-400">{assignment.roleName} · v{assignment.roleCardVersion}</p>
                    <span className={`mt-2 inline-block rounded-full px-2.5 py-1 text-[11px] font-semibold ${assignment.openClarification ? 'bg-amber-50 text-amber-700' : 'bg-slate-100 text-slate-500 dark:bg-white/10'}`}>
                      {assignment.status}
                    </span>
                  </td>
                  <StatusCell date={assignment.sentAtUtc} isEnglish={isEnglish} />
                  <StatusCell date={assignment.openedAtUtc} isEnglish={isEnglish} />
                  <StatusCell date={assignment.acknowledgedAtUtc} isEnglish={isEnglish} />
                  <td className="px-4 py-4">
                    {result?.completedAtUtc ? (
                      <div className="text-emerald-700 dark:text-emerald-300">
                        <p className="flex items-center gap-1.5 text-xs font-semibold"><CheckCircle2 className="h-3.5 w-3.5" /> {isEnglish ? 'Completed' : 'Completado'}</p>
                        <p className="mt-1 text-[11px] text-slate-400">{new Date(result.completedAtUtc).toLocaleString()}</p>
                      </div>
                    ) : result ? (
                      <p className="text-xs font-semibold text-amber-600">{isEnglish ? 'Started' : 'Iniciado'}</p>
                    ) : (
                      <p className="text-xs text-slate-400">{isEnglish ? 'Not started' : 'No iniciado'}</p>
                    )}
                  </td>
                  <td className="px-4 py-4">
                    {result?.result ? (
                      <div className="flex items-center gap-2 text-xs">
                        <span className="rounded-lg bg-violet-50 px-2.5 py-1.5 font-semibold text-violet-700 dark:bg-violet-500/10 dark:text-violet-200">M {result.result.motivationScore ?? '—'}</span>
                        <span className="rounded-lg bg-teal-50 px-2.5 py-1.5 font-semibold text-teal-700 dark:bg-teal-500/10 dark:text-teal-200">C {result.result.clarityScore ?? '—'}</span>
                      </div>
                    ) : <span className="text-xs text-slate-400">—</span>}
                  </td>
                  <td className="px-5 py-4 text-right">
                    <button onClick={() => navigate(`/enterprise-evolution/initiatives/${initiativeId}/change-tracking/${assignment.communicationAssignmentId}`)} className="inline-flex items-center gap-1 rounded-lg px-2.5 py-2 text-xs font-semibold text-teal-700 hover:bg-teal-50 dark:text-teal-200 dark:hover:bg-teal-500/10">
                      {isEnglish ? 'Open detail' : 'Ver detalle'} <ChevronRight className="h-4 w-4" />
                    </button>
                  </td>
                </tr>
              ))}
              {!visibleRows.length ? (
                <tr><td colSpan={7} className="px-5 py-14 text-center text-sm text-slate-400">{isEnglish ? 'No employees match this view.' : 'No hay empleados en esta vista.'}</td></tr>
              ) : null}
            </tbody>
          </table>
        </div>
      </section>
      <p className="flex items-center gap-2 text-xs text-slate-400">
        <BarChart3 className="h-3.5 w-3.5" />
        {isEnglish ? 'Internal motivation scores are only visible in Enterprise and are never returned to Grow for employee display.' : 'Los scores internos solo se muestran en Enterprise y nunca se devuelven a Grow para el empleado.'}
      </p>
    </div>
  );
}

function Metric({ label, value, icon: Icon, alert = false }: { label: string; value: number; icon: typeof Users; alert?: boolean }) {
  return (
    <div className="border-b border-teal-100 p-4 last:border-r-0 md:border-b-0 md:border-r dark:border-white/10">
      <Icon className={`h-4 w-4 ${alert && value > 0 ? 'text-amber-500' : 'text-teal-600'}`} />
      <p className="mt-2 text-xl font-bold text-slate-900 dark:text-white">{value}</p>
      <p className="text-xs text-slate-500">{label}</p>
    </div>
  );
}

function StatusCell({ date, isEnglish }: { date: string | null; isEnglish: boolean }) {
  return (
    <td className="px-4 py-4">
      {date ? (
        <div>
          <p className="flex items-center gap-1.5 text-xs font-semibold text-emerald-700 dark:text-emerald-300"><MailCheck className="h-3.5 w-3.5" /> {isEnglish ? 'Done' : 'Listo'}</p>
          <p className="mt-1 text-[11px] text-slate-400">{new Date(date).toLocaleString()}</p>
        </div>
      ) : <span className="text-xs text-slate-400">—</span>}
    </td>
  );
}
