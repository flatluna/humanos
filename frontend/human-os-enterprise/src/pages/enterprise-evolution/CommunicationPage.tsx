import { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useNavigate, useParams } from 'react-router';
import { AlertTriangle, ArrowLeft, CheckCircle2, ClipboardCheck, ClipboardList, ExternalLink, Eye, History, Languages, Link2, Mail, MailCheck, Route, Send, ShieldCheck, UserRoundCheck, Users, X, XCircle } from 'lucide-react';
import { useTranslation } from 'react-i18next';
import { getRoleCommunicationWorkspace, prepareRoleCommunications, sendRoleCommunication, completeCommunicationClarification, cancelRoleCommunication, updateRoleCommunicationManagerMessage, type RoleCommunicationAssignmentDto, type RoleCommunicationStatus } from '@/api/roleCommunicationApi';
import { listMotivationQuestionnaires, listMotivationResults, type RoleMotivationQuestionnaireDto, type RoleMotivationResultSummaryDto } from '@/api/roleMotivationApi';

const statusStyle: Record<RoleCommunicationStatus, string> = {
  NotPrepared: 'bg-slate-100 text-slate-600',
  ReadyToSend: 'bg-sky-100 text-sky-700',
  Sent: 'bg-indigo-100 text-indigo-700',
  Opened: 'bg-amber-100 text-amber-700',
  Acknowledged: 'bg-emerald-100 text-emerald-700',
  ManagerFollowUpRequired: 'bg-rose-100 text-rose-700',
  FailedDelivery: 'bg-red-100 text-red-700',
  Superseded: 'bg-slate-100 text-slate-500 line-through',
  Cancelled: 'bg-slate-100 text-slate-500',
};

const EMPLOYEE_PORTAL_URL = import.meta.env.VITE_EMPLOYEE_PORTAL_URL ?? 'http://localhost:5180';

export function CommunicationPage() {
  const { initiativeId } = useParams<{ initiativeId: string }>();
  const { i18n } = useTranslation();
  const isEnglish = i18n.language.startsWith('en');
  const navigate = useNavigate();
  const queryClient = useQueryClient();
  const [selectedId, setSelectedId] = useState<string | null>(null);
  const [sendModalOpen, setSendModalOpen] = useState(false);
  const queryKey = ['role-communications', initiativeId];
  const workspace = useQuery({
    queryKey,
    queryFn: () => getRoleCommunicationWorkspace(initiativeId!),
    enabled: Boolean(initiativeId),
  });
  const questionnaires = useQuery({
    queryKey: ['role-motivation', initiativeId],
    queryFn: () => listMotivationQuestionnaires(initiativeId!),
    enabled: Boolean(initiativeId),
  });
  const motivationResults = useQuery({
    queryKey: ['role-motivation-results', initiativeId],
    queryFn: () => listMotivationResults(initiativeId!),
    enabled: Boolean(initiativeId),
    refetchInterval: 5000,
    refetchOnWindowFocus: true,
  });
  const prepare = useMutation({
    mutationFn: () => prepareRoleCommunications(initiativeId!),
    onSuccess: () => queryClient.invalidateQueries({ queryKey }),
  });
  const send = useMutation({
    mutationFn: (id: string) => sendRoleCommunication(id),
    onSuccess: () => queryClient.invalidateQueries({ queryKey }),
  });
  const sendReady = useMutation({
    mutationFn: async (ids: string[]) => Promise.all(ids.map(sendRoleCommunication)),
    onSuccess: () => {
      setSendModalOpen(false);
      queryClient.invalidateQueries({ queryKey });
    },
  });
  const complete = useMutation({
    mutationFn: (requestId: string) => completeCommunicationClarification(requestId),
    onSuccess: () => queryClient.invalidateQueries({ queryKey }),
  });
  const cancel = useMutation({
    mutationFn: ({ id, reason }: { id: string; reason: string }) => cancelRoleCommunication(id, reason),
    onSuccess: () => queryClient.invalidateQueries({ queryKey }),
  });
  const updateMessage = useMutation({
    mutationFn: ({ id, message }: { id: string; message: string }) => updateRoleCommunicationManagerMessage(id, message),
    onSuccess: () => queryClient.invalidateQueries({ queryKey }),
  });
  const data = workspace.data;
  const selected = data?.assignments.find((x) => x.communicationAssignmentId === selectedId)
    ?? data?.assignments[0]
    ?? null;
  const selectedQuestionnaire = questionnaires.data?.find((questionnaire) =>
    questionnaire.questionnaireId === selected?.motivationQuestionnaireId
    || (questionnaire.roleCardId === selected?.roleCardId
      && questionnaire.roleCardVersion === selected?.roleCardVersion
      && questionnaire.status === 'Approved'));
  const selectedMotivationResult = motivationResults.data
    ?.filter((result) => result.personId === selected?.personId)
    .sort((left, right) => new Date(right.startedAtUtc).getTime() - new Date(left.startedAtUtc).getTime())
    .find((result) => !selectedQuestionnaire || result.questionnaireId === selectedQuestionnaire.questionnaireId)
    ?? motivationResults.data
      ?.filter((result) => result.personId === selected?.personId)
      .sort((left, right) => new Date(right.startedAtUtc).getTime() - new Date(left.startedAtUtc).getTime())[0];
  const readyAssignments = data?.assignments.filter((assignment) => assignment.status === 'ReadyToSend') ?? [];

  const metrics = data ? [
    [isEnglish ? 'Affected people' : 'Personas afectadas', data.totalAffectedPeople, Users],
    [isEnglish ? 'Not prepared' : 'Sin preparar', data.notPrepared, ShieldCheck],
    [isEnglish ? 'Ready to send' : 'Listas para enviar', data.readyToSend, Send],
    [isEnglish ? 'Sent' : 'Enviadas', data.sent, MailCheck],
    [isEnglish ? 'Opened' : 'Abiertas', data.opened, Eye],
    [isEnglish ? 'Acknowledged' : 'Acusadas', data.acknowledged, CheckCircle2],
    [isEnglish ? 'Manager follow-up' : 'Seguimiento manager', data.managerFollowUpRequired, UserRoundCheck],
  ] as const : [];

  return (
    <div className="mx-auto max-w-7xl space-y-6">
      <button onClick={() => navigate(`/enterprise-evolution/initiatives/${initiativeId}`)} className="inline-flex items-center gap-2 text-sm text-slate-400 hover:text-slate-600">
        <ArrowLeft className="h-4 w-4" /> {isEnglish ? 'Initiative workspace' : 'Espacio de iniciativa'}
      </button>
      <header className="rounded-3xl border border-indigo-200 bg-gradient-to-br from-white via-indigo-50 to-violet-50 p-7 dark:border-indigo-400/20 dark:from-white/5 dark:to-violet-500/5">
        <p className="text-xs font-semibold uppercase tracking-[0.16em] text-indigo-600">7 · {isEnglish ? 'Communication' : 'Comunicación'}</p>
        <h1 className="mt-2 text-3xl font-semibold text-slate-900 dark:text-white">{data?.initiativeName ?? (isEnglish ? 'Role Communication' : 'Comunicación por rol')}</h1>
        <div className="mt-2 flex flex-wrap gap-2 text-xs">
          <span className="rounded-full bg-white/80 px-3 py-1 text-slate-600">{data?.initiativeNumber}</span>
          <span className="rounded-full bg-indigo-100 px-3 py-1 text-indigo-700">{data?.initiativeStatus}</span>
        </div>
        <p className="mt-3 max-w-3xl text-base leading-6 text-slate-600 dark:text-white/60">
          {isEnglish
            ? 'Deliver the approved Role Card, record receipt, and request manager clarification when needed.'
            : 'Entrega el Role Card aprobado, registra su recepción y solicita aclaración del manager cuando sea necesario.'}
        </p>
      </header>

      <div className="grid grid-cols-2 gap-3 md:grid-cols-4 xl:grid-cols-7">
        {metrics.map(([label, value, Icon]) => (
          <div key={label} className="rounded-2xl border border-slate-200 bg-white p-4 dark:border-white/10 dark:bg-white/5">
            <Icon className="h-4 w-4 text-indigo-500" />
            <p className="mt-2 text-2xl font-bold text-slate-900 dark:text-white">{value}</p>
            <p className="text-xs text-slate-500 dark:text-white/50">{label}</p>
          </div>
        ))}
      </div>

      <div className="flex flex-wrap gap-3">
        <button
          disabled={prepare.isPending}
          onClick={() => {
            const hasExisting = Boolean(data?.assignments.length);
            const message = hasExisting
              ? (isEnglish
                  ? 'Prepare again? This refreshes the latest Role Card metadata for Ready to send communications. Your edited manager message and already sent/opened/acknowledged communications will not be replaced.'
                  : '¿Preparar nuevamente? Esto actualizará la metadata del Role Card en comunicaciones listas para enviar. No reemplazará el mensaje del manager ya editado ni comunicaciones enviadas, abiertas o acusadas.')
              : (isEnglish
                  ? 'Prepare communications for every person affected by a published Role Card?'
                  : '¿Preparar comunicaciones para cada persona afectada por un Role Card publicado?');
            if (window.confirm(message)) prepare.mutate();
          }}
          className="inline-flex items-center gap-2 rounded-xl bg-indigo-600 px-4 py-2.5 text-sm font-semibold text-white hover:bg-indigo-700 disabled:opacity-50"
        >
          <Users className="h-4 w-4" /> {isEnglish ? 'Prepare role communications' : 'Preparar comunicaciones por rol'}
        </button>
        <button
          disabled={send.isPending || readyAssignments.length === 0}
          onClick={() => setSendModalOpen(true)}
          className="inline-flex items-center gap-2 rounded-xl border border-indigo-200 bg-white px-4 py-2.5 text-sm font-semibold text-indigo-700 hover:bg-indigo-50 disabled:opacity-50"
        >
          <Send className="h-4 w-4" /> {isEnglish ? 'Send ready communications' : 'Enviar comunicaciones listas'}
        </button>
      </div>
      {prepare.error ? <p className="rounded-xl bg-rose-50 p-3 text-sm text-rose-700">{prepare.error instanceof Error ? prepare.error.message : 'Error'}</p> : null}
      {motivationResults.error ? <p className="rounded-xl bg-rose-50 p-3 text-sm text-rose-700">{isEnglish ? 'Employee questionnaire status could not be refreshed: ' : 'No se pudo actualizar el estado del cuestionario: '}{motivationResults.error instanceof Error ? motivationResults.error.message : 'Error'}</p> : null}
      {prepare.isPending ? (
        <div className="rounded-xl border border-indigo-200 bg-indigo-50 p-3 text-sm text-indigo-700 dark:border-indigo-400/20 dark:bg-indigo-500/10 dark:text-indigo-200">
          {isEnglish ? 'Refreshing Role Card metadata… Existing communication details remain available below.' : 'Actualizando metadata del Role Card… El detalle existente permanece disponible abajo.'}
        </div>
      ) : null}
      {motivationResults.isFetching && motivationResults.data ? (
        <p className="text-xs text-slate-400">{isEnglish ? 'Refreshing employee questionnaire status…' : 'Actualizando estado de cuestionarios…'}</p>
      ) : null}

      <div className="grid gap-5 lg:grid-cols-[17rem_minmax(0,1fr)] xl:grid-cols-[18rem_minmax(0,1fr)]">
        <section className="overflow-hidden rounded-2xl border border-slate-200 bg-white dark:border-white/10 dark:bg-white/5">
          <div className="border-b border-slate-100 p-4 dark:border-white/10">
            <h2 className="font-semibold text-slate-900 dark:text-white">{isEnglish ? 'People and delivery status' : 'Personas y estado de entrega'}</h2>
          </div>
          <div className="divide-y divide-slate-100 dark:divide-white/10">
            {(data?.assignments ?? []).map((assignment) => (
              <button key={assignment.communicationAssignmentId} onClick={() => setSelectedId(assignment.communicationAssignmentId)}
                className={`flex w-full items-center gap-3 p-4 text-left hover:bg-slate-50 dark:hover:bg-white/5 ${selectedId === assignment.communicationAssignmentId ? 'bg-indigo-50/60 dark:bg-indigo-500/10' : ''}`}>
                <div className="min-w-0 flex-1">
                  <p className="font-semibold text-slate-900 dark:text-white">{assignment.personName}</p>
                  <p className="mt-0.5 text-sm text-slate-500 dark:text-white/50">{assignment.roleName} · v{assignment.roleCardVersion}</p>
                  <p className="mt-1 text-xs text-slate-400">{isEnglish ? 'Sent' : 'Enviado'}: {assignment.sentAtUtc ? new Date(assignment.sentAtUtc).toLocaleString() : '—'}</p>
                </div>
                <span className={`rounded-full px-2.5 py-1 text-xs font-semibold ${statusStyle[assignment.status]}`}>{assignment.status}</span>
              </button>
            ))}
            {!data?.assignments.length ? (
              <p className="p-8 text-center text-sm text-slate-400">{isEnglish ? 'No communications prepared yet.' : 'Aún no hay comunicaciones preparadas.'}</p>
            ) : null}
          </div>
        </section>

        <aside className="rounded-2xl border border-slate-200 bg-white p-5 dark:border-white/10 dark:bg-white/5">
          {selected ? <AssignmentDetail key={selected.communicationAssignmentId} assignment={selected} questionnaire={selectedQuestionnaire} motivationResult={selectedMotivationResult} isEnglish={isEnglish} onSend={() => send.mutate(selected.communicationAssignmentId)}
            onComplete={() => selected.openClarification && complete.mutate(selected.openClarification.requestId)}
            onSaveMessage={(message) => updateMessage.mutate({ id: selected.communicationAssignmentId, message })}
            onCancel={() => { const reason = window.prompt(isEnglish ? 'Cancellation reason' : 'Motivo de cancelación'); if (reason?.trim()) cancel.mutate({ id: selected.communicationAssignmentId, reason: reason.trim() }); }} />
            : <div className="py-16 text-center text-sm text-slate-400"><History className="mx-auto mb-3 h-7 w-7" />{isEnglish ? 'Select a person to view delivery history.' : 'Selecciona una persona para ver su historial de entrega.'}</div>}
        </aside>
      </div>
      {sendModalOpen ? (
        <SendConfirmationModal
          assignments={readyAssignments}
          isEnglish={isEnglish}
          pending={sendReady.isPending}
          error={sendReady.error instanceof Error ? sendReady.error : null}
          onClose={() => setSendModalOpen(false)}
          onConfirm={() => sendReady.mutate(readyAssignments.map((assignment) => assignment.communicationAssignmentId))}
        />
      ) : null}
    </div>
  );
}

function SendConfirmationModal({
  assignments, isEnglish, pending, error, onClose, onConfirm,
}: {
  assignments: RoleCommunicationAssignmentDto[];
  isEnglish: boolean;
  pending: boolean;
  error: Error | null;
  onClose: () => void;
  onConfirm: () => void;
}) {
  return (
    <div className="fixed inset-0 z-50 flex items-center justify-center bg-slate-950/60 p-4 backdrop-blur-sm" role="dialog" aria-modal="true" aria-labelledby="send-confirmation-title">
      <div className="flex max-h-[90vh] w-full max-w-3xl flex-col overflow-hidden rounded-3xl border border-white/10 bg-white shadow-2xl dark:bg-slate-900">
        <header className="flex items-start justify-between gap-5 border-b border-slate-200 bg-gradient-to-r from-indigo-50 to-violet-50 px-6 py-5 dark:border-white/10 dark:from-indigo-500/10 dark:to-violet-500/10">
          <div>
            <p className="text-xs font-semibold uppercase tracking-[0.16em] text-indigo-600">{isEnglish ? 'Delivery confirmation' : 'Confirmación de entrega'}</p>
            <h2 id="send-confirmation-title" className="mt-2 text-xl font-semibold text-slate-900 dark:text-white">
              {isEnglish
                ? `Send ${assignments.length} employee package${assignments.length === 1 ? '' : 's'}?`
                : `¿Enviar ${assignments.length} paquete${assignments.length === 1 ? '' : 's'} al empleado?`}
            </h2>
          </div>
          <button type="button" disabled={pending} onClick={onClose} className="rounded-xl p-2 text-slate-400 hover:bg-white hover:text-slate-700 disabled:opacity-40 dark:hover:bg-white/10 dark:hover:text-white" aria-label={isEnglish ? 'Close' : 'Cerrar'}>
            <X className="h-5 w-5" />
          </button>
        </header>

        <div className="overflow-y-auto px-6 py-5">
          <div className="flex gap-3 rounded-2xl border border-sky-200 bg-sky-50 p-4 text-sm leading-6 text-sky-900 dark:border-sky-400/20 dark:bg-sky-500/10 dark:text-sky-100">
            <AlertTriangle className="mt-0.5 h-5 w-5 shrink-0 text-sky-600" />
            <div>
              <p className="font-semibold">{isEnglish ? 'This is an in-app delivery' : 'Esta es una entrega dentro de Grow'}</p>
              <p className="mt-1 text-sky-800/80 dark:text-sky-100/70">
                {isEnglish
                  ? 'Each existing assignment record will be marked Sent in the database, with sender, timestamp, and delivery event. The employee will then see one card with a permanent package link. No email is sent at this step.'
                  : 'Cada registro de asignación existente quedará marcado como Enviado en la base de datos, con remitente, fecha y evento de entrega. El empleado verá entonces una tarjeta con un enlace permanente al paquete. En este paso no se envía correo.'}
              </p>
            </div>
          </div>

          <div className="mt-5 overflow-hidden rounded-2xl border border-slate-200 dark:border-white/10">
            <div className="grid grid-cols-[minmax(0,1fr)_auto] gap-4 border-b border-slate-200 bg-slate-50 px-4 py-3 text-xs font-semibold uppercase tracking-wide text-slate-500 dark:border-white/10 dark:bg-white/5">
              <span>{isEnglish ? 'Employee and database record' : 'Empleado y registro'}</span>
              <span>{isEnglish ? 'Package link' : 'Enlace al paquete'}</span>
            </div>
            <div className="divide-y divide-slate-100 dark:divide-white/10">
              {assignments.map((assignment) => {
                const packageUrl = `${EMPLOYEE_PORTAL_URL}/role-communications/${assignment.communicationAssignmentId}`;
                return (
                  <div key={assignment.communicationAssignmentId} className="grid grid-cols-[minmax(0,1fr)_auto] items-center gap-4 px-4 py-4">
                    <div className="min-w-0">
                      <p className="font-semibold text-slate-900 dark:text-white">{assignment.personName}</p>
                      <p className="mt-0.5 text-sm text-slate-500">{assignment.roleName} · Role Card v{assignment.roleCardVersion}</p>
                      <p className="mt-1 flex items-center gap-1.5 truncate font-mono text-[11px] text-slate-400" title={assignment.communicationAssignmentId}>
                        <Link2 className="h-3.5 w-3.5 shrink-0" /> {assignment.communicationAssignmentId}
                      </p>
                    </div>
                    <a href={packageUrl} target="_blank" rel="noreferrer" className="inline-flex items-center gap-2 rounded-xl border border-indigo-200 bg-indigo-50 px-3 py-2 text-xs font-semibold text-indigo-700 hover:bg-indigo-100 dark:border-indigo-400/20 dark:bg-indigo-500/10 dark:text-indigo-200">
                      {isEnglish ? 'Open package' : 'Abrir paquete'} <ExternalLink className="h-3.5 w-3.5" />
                    </a>
                  </div>
                );
              })}
            </div>
          </div>
          {error ? <p className="mt-4 rounded-xl bg-rose-50 p-3 text-sm text-rose-700">{error.message}</p> : null}
        </div>

        <footer className="flex flex-wrap items-center justify-between gap-3 border-t border-slate-200 bg-slate-50 px-6 py-4 dark:border-white/10 dark:bg-white/[0.03]">
          <p className="text-xs text-slate-500">{isEnglish ? 'This action cannot be undone for an already sent package.' : 'Un paquete enviado ya no podrá volver a estado listo.'}</p>
          <div className="flex gap-3">
            <button type="button" disabled={pending} onClick={onClose} className="rounded-xl px-4 py-2.5 text-sm font-semibold text-slate-500 hover:bg-slate-100 disabled:opacity-40 dark:hover:bg-white/5">{isEnglish ? 'Review again' : 'Seguir revisando'}</button>
            <button type="button" disabled={pending || assignments.length === 0} onClick={onConfirm} className="inline-flex items-center gap-2 rounded-xl bg-indigo-600 px-5 py-2.5 text-sm font-semibold text-white hover:bg-indigo-700 disabled:opacity-50">
              {pending ? <span className="h-4 w-4 animate-spin rounded-full border-2 border-white/40 border-t-white" /> : <Send className="h-4 w-4" />}
              {pending ? (isEnglish ? 'Sending…' : 'Enviando…') : (isEnglish ? 'Confirm and send' : 'Confirmar y enviar')}
            </button>
          </div>
        </footer>
      </div>
    </div>
  );
}

function AssignmentDetail({ assignment, questionnaire, motivationResult, isEnglish, onSend, onComplete, onCancel, onSaveMessage }: {
  assignment: RoleCommunicationAssignmentDto; questionnaire?: RoleMotivationQuestionnaireDto; motivationResult?: RoleMotivationResultSummaryDto; isEnglish: boolean; onSend: () => void; onComplete: () => void; onCancel: () => void; onSaveMessage: (message: string) => void;
}) {
  const [message, setMessage] = useState(assignment.managerMessage ?? '');
  const [activeTab, setActiveTab] = useState<'communication' | 'questionnaire' | 'status'>('communication');
  const packageIsEnglish = (assignment.languageCode ?? questionnaire?.languageCode ?? (isEnglish ? 'en' : 'es')).startsWith('en');
  return <div className="space-y-5">
    <div>
      <p className="text-lg font-semibold text-slate-900 dark:text-white">{assignment.personName}</p>
      <p className="text-sm text-slate-500">{assignment.roleName} · Role Card v{assignment.roleCardVersion}</p>
    </div>
    <div className="overflow-hidden rounded-2xl border border-indigo-200 bg-indigo-50 dark:border-indigo-400/20 dark:bg-indigo-500/10">
      <div className="flex flex-wrap items-center justify-between gap-3 border-b border-indigo-100 bg-white/70 px-4 py-3 dark:border-indigo-400/10 dark:bg-white/5">
        <div>
          <p className="text-xs font-semibold uppercase tracking-wide text-indigo-600">{isEnglish ? 'Employee package preview' : 'Vista previa del paquete al empleado'}</p>
          <p className="mt-1 text-xs text-slate-500">{isEnglish ? 'Everything this employee will receive' : 'Todo lo que recibirá esta persona'}</p>
        </div>
        <span className="inline-flex items-center gap-1.5 rounded-full bg-violet-100 px-3 py-1.5 text-xs font-semibold text-violet-700 dark:bg-violet-500/15 dark:text-violet-200">
          <Languages className="h-3.5 w-3.5" /> {packageIsEnglish ? 'English' : 'Español'}
        </span>
      </div>
      <div className="grid grid-cols-3 border-b border-indigo-100 bg-white/80 px-2 pt-2 dark:border-indigo-400/10 dark:bg-white/[0.03]">
        <button type="button" onClick={() => setActiveTab('communication')} className={`inline-flex items-center justify-center gap-2 rounded-t-xl px-4 py-3 text-sm font-semibold transition ${activeTab === 'communication' ? 'bg-indigo-50 text-indigo-700 shadow-[inset_0_-2px_0_0_#4f46e5] dark:bg-indigo-500/10 dark:text-indigo-200' : 'text-slate-500 hover:text-slate-800 dark:hover:text-white'}`}>
          <Mail className="h-4 w-4" /> {isEnglish ? 'Communication' : 'Comunicación'}
        </button>
        <button type="button" onClick={() => setActiveTab('questionnaire')} className={`inline-flex items-center justify-center gap-2 rounded-t-xl px-4 py-3 text-sm font-semibold transition ${activeTab === 'questionnaire' ? 'bg-indigo-50 text-indigo-700 shadow-[inset_0_-2px_0_0_#4f46e5] dark:bg-indigo-500/10 dark:text-indigo-200' : 'text-slate-500 hover:text-slate-800 dark:hover:text-white'}`}>
          <ClipboardList className="h-4 w-4" /> {isEnglish ? 'Questionnaire' : 'Cuestionario'}
        </button>
        <button type="button" onClick={() => setActiveTab('status')} className={`inline-flex items-center justify-center gap-2 rounded-t-xl px-4 py-3 text-sm font-semibold transition ${activeTab === 'status' ? 'bg-indigo-50 text-indigo-700 shadow-[inset_0_-2px_0_0_#4f46e5] dark:bg-indigo-500/10 dark:text-indigo-200' : 'text-slate-500 hover:text-slate-800 dark:hover:text-white'}`}>
          <Route className="h-4 w-4" /> {isEnglish ? 'Employee status' : 'Estado empleado'}
        </button>
      </div>
      {activeTab === 'communication' ? <div className="p-4">
      <h3 className="mt-2 font-semibold text-slate-900 dark:text-white">{assignment.content.title}</h3>
      <div className="mt-3 rounded-xl border border-slate-200 bg-white/80 p-3 text-xs text-slate-600 dark:border-white/10 dark:bg-white/5 dark:text-white/60">
        <p><span className="font-semibold">{isEnglish ? 'Capability change:' : 'Cambio de Capability:'}</span> {assignment.content.capabilityChangeTitle ?? '—'}</p>
        <p className="mt-1"><span className="font-semibold">{isEnglish ? 'Process:' : 'Proceso:'}</span> {assignment.content.sourceName ?? '—'}{assignment.content.sourceId ? ` · ${assignment.content.sourceId}` : ''}</p>
        <p className="mt-1"><span className="font-semibold">{isEnglish ? 'Studio course:' : 'Curso Studio:'}</span> {assignment.content.studioDocumentId ?? '—'}{assignment.content.courseVersion ? ` · v${assignment.content.courseVersion}` : ''}</p>
        <p className="mt-1"><span className="font-semibold">{isEnglish ? 'Last updated by:' : 'Última modificación:'}</span> {assignment.content.courseLastUpdatedBy ?? '—'}{assignment.content.courseLastUpdatedAtUtc ? ` · ${new Date(assignment.content.courseLastUpdatedAtUtc).toLocaleString()}` : ''}</p>
      </div>
      <div className="rounded-2xl border border-sky-200 bg-sky-50/60 p-4 dark:border-sky-400/20 dark:bg-sky-500/5">
        <p className="text-sm font-semibold text-sky-800 dark:text-sky-200">{isEnglish ? 'Manager message' : 'Mensaje del manager'}</p>
        {assignment.status === 'ReadyToSend' ? (
          <>
            <div className="mt-2 rounded-xl border border-sky-200 bg-white p-4 text-sm leading-6 text-slate-600 shadow-sm dark:border-white/10 dark:bg-white/5 dark:text-white/70">
              <div className="mb-3 grid gap-2 sm:grid-cols-3">
                <div className="rounded-lg bg-indigo-50 px-3 py-2 dark:bg-indigo-500/10"><span className="block text-[10px] font-semibold uppercase tracking-wide text-indigo-500">Process</span><span className="font-medium text-indigo-900 dark:text-indigo-200">{assignment.content.sourceName ?? '—'}</span></div>
                <div className="rounded-lg bg-emerald-50 px-3 py-2 dark:bg-emerald-500/10"><span className="block text-[10px] font-semibold uppercase tracking-wide text-emerald-500">New Engrams</span><span className="font-medium text-emerald-900 dark:text-emerald-200">{assignment.content.newEngramCount}</span></div>
                <div className="rounded-lg bg-amber-50 px-3 py-2 dark:bg-amber-500/10"><span className="block text-[10px] font-semibold uppercase tracking-wide text-amber-500">Review Engrams</span><span className="font-medium text-amber-900 dark:text-amber-200">{assignment.content.modifiedEngramCount}</span></div>
              </div>
              <textarea value={message} onChange={(e) => setMessage(e.target.value)} rows={12} className="w-full resize-y rounded-xl border-0 bg-transparent p-0 text-sm leading-7 text-slate-700 outline-none dark:text-white/75" />
            </div>
            <button type="button" onClick={() => onSaveMessage(message)} className="mt-2 rounded-lg bg-sky-600 px-3 py-2 text-xs font-semibold text-white">{isEnglish ? 'Save manager message' : 'Guardar mensaje del manager'}</button>
          </>
        ) : <p className="mt-2 whitespace-pre-line text-sm leading-6 text-slate-600">{assignment.managerMessage}</p>}
      </div>
      <div className="mt-3 flex flex-wrap gap-2 text-xs">
        <span className="rounded-full bg-white px-2.5 py-1 text-slate-600">{assignment.content.roleName}</span>
        {assignment.content.sourceName ? <span className="rounded-full bg-white px-2.5 py-1 text-slate-600">{assignment.content.sourceType} · {assignment.content.sourceName}</span> : null}
      </div>
      {assignment.content.milestoneName ? <p className="mt-2 text-xs text-indigo-700">{isEnglish ? 'Milestone:' : 'Milestone:'} {assignment.content.milestoneName}</p> : null}
      {assignment.content.scopeSummary ? <p className="mt-3 text-sm leading-6 text-slate-600">{assignment.content.scopeSummary}</p> : null}
      <p className="mt-3 whitespace-pre-line text-sm leading-6 text-slate-600 dark:text-white/65">{assignment.content.whatIsChanging}</p>
      {assignment.content.whatIsNotChanging ? <p className="mt-3 text-sm text-slate-600"><span className="font-semibold">{isEnglish ? 'What is not changing: ' : 'Qué no cambia: '}</span>{assignment.content.whatIsNotChanging}</p> : null}
      <div className="mt-4 grid grid-cols-3 gap-2">
        <div className="rounded-xl bg-emerald-50 p-3"><p className="text-xl font-bold text-emerald-700">{assignment.content.newEngramCount}</p><p className="text-[11px] text-emerald-800">{isEnglish ? 'new Engrams' : 'Engrams nuevos'}</p></div>
        <div className="rounded-xl bg-amber-50 p-3"><p className="text-xl font-bold text-amber-700">{assignment.content.modifiedEngramCount}</p><p className="text-[11px] text-amber-800">{isEnglish ? 'to review' : 'por repasar'}</p></div>
        <div className="rounded-xl bg-violet-50 p-3"><p className="text-xl font-bold text-violet-700">{assignment.content.lessonsImpacted}</p><p className="text-[11px] text-violet-800">{isEnglish ? 'impacted lessons' : 'lecciones impactadas'}</p></div>
      </div>
      {assignment.content.newEngramTitles.length + assignment.content.modifiedEngramTitles.length > 0 ? (
        <div className="mt-4 space-y-2">
          {assignment.content.newEngramTitles.map((title) => <p key={`new-${title}`} className="rounded-lg bg-white px-3 py-2 text-sm text-slate-600"><span className="mr-2 rounded bg-emerald-100 px-2 py-0.5 text-[10px] font-semibold text-emerald-700">{isEnglish ? 'Learn' : 'Aprender'}</span>{title}</p>)}
          {assignment.content.modifiedEngramTitles.map((title) => <p key={`modified-${title}`} className="rounded-lg bg-white px-3 py-2 text-sm text-slate-600"><span className="mr-2 rounded bg-amber-100 px-2 py-0.5 text-[10px] font-semibold text-amber-700">{isEnglish ? 'Review' : 'Repasar'}</span>{title}</p>)}
        </div>
      ) : null}
      </div> : activeTab === 'questionnaire' ? <div className="p-4">
        {questionnaire ? <div className="space-y-4">
          <div className="flex flex-wrap items-center justify-between gap-3">
            <div>
              <h3 className="font-semibold text-slate-900 dark:text-white">{packageIsEnglish ? 'Readiness questionnaire' : 'Cuestionario de preparación'}</h3>
              <p className="mt-1 text-xs text-slate-500">{questionnaire.roleName} · Role Card v{questionnaire.roleCardVersion}</p>
            </div>
            <span className="rounded-full bg-emerald-100 px-3 py-1 text-xs font-semibold text-emerald-700">
              {isEnglish ? 'Approved' : 'Aprobado'}
            </span>
          </div>
          <p className="text-sm leading-6 text-slate-600 dark:text-white/65">
            {packageIsEnglish
              ? 'Answer each question from 1 to 5 after acknowledging the communication. The employee may include context for each response.'
              : 'Responde cada pregunta del 1 al 5 después de confirmar la comunicación. La persona podrá agregar contexto a cada respuesta.'}
          </p>
          <div className="space-y-3">
            {questionnaire.questions.map((question, questionIndex) => (
              <article key={question.factorCode} className="rounded-xl border border-indigo-100 bg-white/90 p-4 dark:border-white/10 dark:bg-white/5">
                <div className="flex items-center gap-2">
                  <span className="rounded-md bg-indigo-100 px-2 py-1 text-[11px] font-bold text-indigo-700 dark:bg-indigo-500/20 dark:text-indigo-200">{question.factorCode}</span>
                  {question.clarityGate ? <span className="text-[11px] font-semibold uppercase tracking-wide text-amber-600">{packageIsEnglish ? 'Clarity gate' : 'Claridad'}</span> : null}
                </div>
                <p className="mt-3 text-sm font-semibold leading-6 text-slate-800 dark:text-white">{questionIndex + 1}. {question.prompt}</p>
                <div className="mt-3 grid gap-2">
                  {question.options.map((option, optionIndex) => (
                    <div key={`${question.factorCode}-${optionIndex}`} className="flex gap-2 rounded-lg bg-slate-50 p-2.5 text-xs leading-5 text-slate-600 dark:bg-white/5 dark:text-white/65">
                      <span className="flex h-5 w-5 shrink-0 items-center justify-center rounded-full bg-white font-semibold text-slate-500 shadow-sm dark:bg-white/10">{optionIndex + 1}</span>
                      <span>{option}</span>
                    </div>
                  ))}
                </div>
              </article>
            ))}
          </div>
        </div> : <div className="py-10 text-center">
          <ClipboardList className="mx-auto h-8 w-8 text-slate-300" />
          <p className="mt-3 text-sm font-semibold text-slate-600 dark:text-white/70">{isEnglish ? 'No approved questionnaire is attached yet' : 'Aún no hay un cuestionario aprobado en el paquete'}</p>
          <p className="mt-1 text-xs text-slate-400">{isEnglish ? 'Approve Motivation for this Role Card version before sending.' : 'Aprueba Motivation para esta versión del Role Card antes de enviar.'}</p>
        </div>}
      </div> : <EmployeeJourney
        assignment={assignment}
        motivationResult={motivationResult}
        isEnglish={isEnglish}
      />}
    </div>
    {assignment.openClarification ? (
      <div className="rounded-xl border border-rose-200 bg-rose-50 p-4 dark:border-rose-400/20 dark:bg-rose-500/10">
        <p className="text-sm font-semibold text-rose-700">{isEnglish ? 'Manager clarification requested' : 'Aclaración solicitada al manager'}</p>
        <p className="mt-1 text-sm text-rose-700/80">{assignment.openClarification.optionalQuestion ?? (isEnglish ? 'No written question.' : 'Sin pregunta escrita.')}</p>
        <button onClick={onComplete} className="mt-3 rounded-lg bg-rose-600 px-3 py-2 text-xs font-semibold text-white">{isEnglish ? 'Mark follow-up complete' : 'Marcar seguimiento completado'}</button>
      </div>
    ) : null}
    <div className="space-y-2">
      <p className="flex items-center gap-2 text-sm font-semibold text-slate-800 dark:text-white"><History className="h-4 w-4" />{isEnglish ? 'Delivery history' : 'Historial de entrega'}</p>
      {assignment.events.map((event) => <p key={event.eventId} className="text-xs text-slate-500">{event.eventType} · {event.actorName ?? '—'} · {new Date(event.eventAtUtc).toLocaleString()}</p>)}
    </div>
    <div className="flex flex-wrap gap-2">
      {assignment.status === 'ReadyToSend' ? <button onClick={onSend} className="rounded-lg bg-indigo-600 px-3 py-2 text-xs font-semibold text-white">{isEnglish ? 'Send' : 'Enviar'}</button> : null}
      {!['Cancelled','Superseded'].includes(assignment.status) ? <button onClick={onCancel} className="inline-flex items-center gap-1 rounded-lg border border-rose-200 px-3 py-2 text-xs font-semibold text-rose-600"><XCircle className="h-3.5 w-3.5" />{isEnglish ? 'Cancel' : 'Cancelar'}</button> : null}
    </div>
  </div>;
}

function EmployeeJourney({
  assignment, motivationResult, isEnglish,
}: {
  assignment: RoleCommunicationAssignmentDto;
  motivationResult?: RoleMotivationResultSummaryDto;
  isEnglish: boolean;
}) {
  const milestones = [
    {
      key: 'prepared',
      label: isEnglish ? 'Package prepared' : 'Paquete preparado',
      detail: new Date(assignment.preparedAtUtc).toLocaleString(),
      complete: true,
      icon: ClipboardList,
    },
    {
      key: 'sent',
      label: isEnglish ? 'Delivered in Grow' : 'Entregado en Grow',
      detail: assignment.sentAtUtc ? new Date(assignment.sentAtUtc).toLocaleString() : (isEnglish ? 'Waiting for delivery' : 'Pendiente de envío'),
      complete: Boolean(assignment.sentAtUtc),
      icon: Send,
    },
    {
      key: 'opened',
      label: isEnglish ? 'Employee opened package' : 'Empleado abrió el paquete',
      detail: assignment.openedAtUtc ? new Date(assignment.openedAtUtc).toLocaleString() : (isEnglish ? 'Not opened yet' : 'Aún no lo abre'),
      complete: Boolean(assignment.openedAtUtc),
      icon: Eye,
    },
    {
      key: 'acknowledged',
      label: isEnglish ? 'Receipt acknowledged' : 'Recepción confirmada',
      detail: assignment.acknowledgedAtUtc ? new Date(assignment.acknowledgedAtUtc).toLocaleString() : (isEnglish ? 'Awaiting employee confirmation' : 'Esperando confirmación'),
      complete: Boolean(assignment.acknowledgedAtUtc),
      icon: CheckCircle2,
    },
    {
      key: 'questionnaire-started',
      label: isEnglish ? 'Questionnaire started' : 'Cuestionario iniciado',
      detail: motivationResult ? new Date(motivationResult.startedAtUtc).toLocaleString() : (isEnglish ? 'Not started yet' : 'Aún no inicia'),
      complete: Boolean(motivationResult),
      icon: ClipboardList,
    },
    {
      key: 'questionnaire-completed',
      label: isEnglish ? 'Questionnaire completed' : 'Cuestionario completado',
      detail: motivationResult?.completedAtUtc ? new Date(motivationResult.completedAtUtc).toLocaleString() : (isEnglish ? 'Awaiting submission' : 'Pendiente de enviar'),
      complete: Boolean(motivationResult?.completedAtUtc),
      icon: ClipboardCheck,
    },
  ] as const;

  return (
    <div className="p-5">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div>
          <p className="text-xs font-semibold uppercase tracking-wide text-indigo-600">{isEnglish ? 'Employee journey' : 'Ruta del empleado'}</p>
          <h3 className="mt-1 text-lg font-semibold text-slate-900 dark:text-white">{assignment.personName}</h3>
        </div>
        <span className={`rounded-full px-3 py-1.5 text-xs font-semibold ${statusStyle[assignment.status]}`}>{assignment.status}</span>
      </div>

      <div className="mt-6">
        {milestones.map((milestone, index) => {
          const Icon = milestone.icon;
          return (
            <div key={milestone.key} className="relative flex gap-4 pb-6 last:pb-0">
              {index < milestones.length - 1 ? <span className={`absolute left-[17px] top-9 h-full w-px ${milestone.complete ? 'bg-emerald-300' : 'bg-slate-200 dark:bg-white/10'}`} /> : null}
              <span className={`relative z-10 flex h-9 w-9 shrink-0 items-center justify-center rounded-full ${milestone.complete ? 'bg-emerald-100 text-emerald-600 dark:bg-emerald-500/15 dark:text-emerald-300' : 'bg-slate-100 text-slate-400 dark:bg-white/10'}`}>
                <Icon className="h-4 w-4" />
              </span>
              <div className="pt-1">
                <p className={`text-sm font-semibold ${milestone.complete ? 'text-slate-800 dark:text-white' : 'text-slate-400'}`}>{milestone.label}</p>
                <p className="mt-0.5 text-xs text-slate-500">{milestone.detail}</p>
              </div>
            </div>
          );
        })}
      </div>

      {motivationResult?.result ? (
        <section className="mt-5 rounded-2xl border border-violet-200 bg-violet-50/60 p-4 dark:border-violet-400/20 dark:bg-violet-500/5">
          <p className="text-xs font-semibold uppercase tracking-wide text-violet-600">{isEnglish ? 'Internal result · manager only' : 'Resultado interno · solo manager'}</p>
          <div className="mt-3 grid grid-cols-3 gap-2 text-center">
            <ResultMetric label={isEnglish ? 'Clarity' : 'Claridad'} value={motivationResult.result.clarityScore} />
            <ResultMetric label={isEnglish ? 'Motivation' : 'Motivation'} value={motivationResult.result.motivationScore} />
            <ResultMetric label={isEnglish ? 'Actions' : 'Acciones'} value={motivationResult.result.actions.length} />
          </div>
          <p className="mt-3 text-xs text-violet-700/70 dark:text-violet-200/60">{isEnglish ? 'This score is never shown in Grow.' : 'Esta calificación nunca se muestra en Grow.'}</p>
        </section>
      ) : null}

      {assignment.openClarification ? (
        <div className="mt-5 rounded-2xl border border-amber-200 bg-amber-50 p-4 text-sm text-amber-800 dark:border-amber-400/20 dark:bg-amber-500/10 dark:text-amber-200">
          <p className="font-semibold">{isEnglish ? 'Manager clarification pending' : 'Aclaración de manager pendiente'}</p>
          <p className="mt-1 text-xs">{assignment.openClarification.optionalQuestion ?? (isEnglish ? 'Follow-up requested without a written question.' : 'Seguimiento solicitado sin pregunta escrita.')}</p>
        </div>
      ) : null}
    </div>
  );
}

function ResultMetric({ label, value }: { label: string; value: number | null }) {
  return (
    <div className="rounded-xl bg-white/80 p-3 dark:bg-white/5">
      <p className="text-xl font-bold text-violet-700 dark:text-violet-200">{value ?? '—'}</p>
      <p className="mt-1 text-[11px] text-violet-600">{label}</p>
    </div>
  );
}
