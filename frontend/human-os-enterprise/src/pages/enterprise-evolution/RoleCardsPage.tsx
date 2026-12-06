import { useMemo, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useNavigate, useParams } from 'react-router';
import {
  AlertTriangle,
  ArrowLeft,
  BadgeCheck,
  BookOpen,
  ChevronDown,
  ChevronUp,
  Layers3,
  Flag,
  Loader2,
  PencilLine,
  Plus,
  Sun,
  Sparkles,
  TrendingUp,
  Trash2,
  UserCircle2,
  Users,
  Workflow,
} from 'lucide-react';
import { useAuth } from '@/auth/AuthContext';
import { getTransformationInitiativeById } from '@/api/transformationInitiativesApi';
import {
  generateRoleCardDraft,
  updateRoleCard,
  deleteRoleCard,
  listRoleCards,
  selectRoleCardOutcomeMetric,
  unselectRoleCardOutcomeMetric,
  type RoleCardDto,
} from '@/api/roleCardApi';

const inputClass =
  'mt-1 w-full rounded-lg border border-slate-200 bg-white px-3 py-2 text-sm text-slate-900 outline-none focus:border-brand-500 dark:border-white/10 dark:bg-white/5 dark:text-white';
const labelClass = 'block text-xs font-medium text-slate-500 dark:text-white/50';

function SectionHeader({
  icon: Icon,
  colorClass,
  title,
}: {
  icon: typeof Sun;
  colorClass: string;
  title: string;
}) {
  return (
    <p className={`flex items-center gap-1.5 text-xs font-semibold uppercase tracking-wider ${colorClass}`}>
      <Icon className="h-3.5 w-3.5" />
      {title}
    </p>
  );
}

function RoleCardPanel({
  card,
  initiativeId,
  initiativeName,
}: {
  card: RoleCardDto;
  initiativeId: string;
  initiativeName: string;
}) {
  const queryClient = useQueryClient();
  const { i18n } = useTranslation();
  const isEnglish = i18n.language.startsWith('en');
  const [expanded, setExpanded] = useState(true);
  const [selectedMetricId, setSelectedMetricId] = useState('');
  const { user } = useAuth();
  const invalidate = () => queryClient.invalidateQueries({ queryKey: ['role-cards', initiativeId] });

  const deleteCardMutation = useMutation({
    mutationFn: () => deleteRoleCard(card.roleCardId),
    onSuccess: invalidate,
  });

  const selectMetricMutation = useMutation({
    mutationFn: () => selectRoleCardOutcomeMetric(card.roleCardId, { outcomeMetricId: selectedMetricId }),
    onSuccess: () => {
      setSelectedMetricId('');
      invalidate();
    },
  });

  const unselectMetricMutation = useMutation({
    mutationFn: (roleCardOutcomeMetricId: string) => unselectRoleCardOutcomeMetric(roleCardOutcomeMetricId),
    onSuccess: invalidate,
  });
  const generateDraftMutation = useMutation({
    mutationFn: () => generateRoleCardDraft(card.roleCardId, i18n.language.startsWith('en') ? 'en' : 'es'),
    onSuccess: invalidate,
  });
  const publishCardMutation = useMutation({
    mutationFn: () => updateRoleCard(card.roleCardId, { jobRoleId: card.jobRoleId, status: 'Published' }),
    onSuccess: invalidate,
  });

  const alreadySelectedMetricIds = new Set(card.successMetrics.map((m) => m.outcomeMetricId));
  const selectableMetrics = card.availableOutcomeMetrics.filter((m) => !alreadySelectedMetricIds.has(m.outcomeMetricId));
  const publishedLearningCount = card.aiDraft?.learningUpdates.filter((update) => update.studioDocumentId).length ?? 0;
  const isReadyToRollOut = card.hasApprovedRoleImpacts
    && Boolean(card.aiDraft)
    && card.aiDraft!.learningUpdates.length > 0
    && publishedLearningCount === card.aiDraft!.learningUpdates.length;

  return (
    <div className={`overflow-hidden rounded-3xl border shadow-sm transition ${
      card.aiDraft
        ? 'border-violet-200 bg-gradient-to-br from-white via-violet-50/30 to-cyan-50/20 dark:border-violet-400/20 dark:from-white/5 dark:via-violet-500/5 dark:to-cyan-500/5'
        : 'border-amber-200 bg-white dark:border-amber-400/20 dark:bg-white/5'
    }`}>
      <div className="flex w-full items-center justify-between gap-3 border-b border-slate-100 bg-white/70 p-6 text-left dark:border-white/10 dark:bg-white/[0.02]">
        <button
          type="button"
          onClick={() => setExpanded((v) => !v)}
          className="flex-1 text-left"
        >
          <div className="flex flex-wrap items-center gap-2">
            <span className="rounded-full bg-amber-100 px-3 py-1 text-xs font-semibold text-amber-700 dark:bg-amber-400/15 dark:text-amber-200">
              {card.status}
            </span>
            {isReadyToRollOut ? (
              <span className="inline-flex items-center gap-1.5 rounded-full bg-emerald-100 px-3 py-1 text-xs font-semibold text-emerald-700 dark:bg-emerald-400/15 dark:text-emerald-200">
                <BadgeCheck className="h-3.5 w-3.5" />
                {isEnglish ? 'Approved change · Learning published' : 'Cambio aprobado · Aprendizaje publicado'}
              </span>
            ) : null}
            <span className={`inline-flex items-center gap-1.5 rounded-full px-3 py-1 text-xs font-semibold ${
              card.aiDraft
                ? 'bg-violet-100 text-violet-700 dark:bg-violet-400/15 dark:text-violet-200'
                : 'bg-slate-100 text-slate-500 dark:bg-white/10 dark:text-white/50'
            }`}>
              <Sparkles className="h-3.5 w-3.5" />
              {card.aiDraft
                ? (isEnglish ? 'AI draft ready for review' : 'Draft IA listo para revisión')
                : (isEnglish ? 'Pending AI generation' : 'Pendiente de generar con IA')}
            </span>
          </div>
          <p className="mt-2 flex items-center gap-1.5 text-[11px] font-semibold uppercase tracking-wider text-amber-500 dark:text-amber-300">
            <Flag className="h-3 w-3" />
            {isEnglish ? 'Change' : 'Cambio'}
          </p>
          <p className="text-sm font-medium text-slate-600 dark:text-white/60">{initiativeName}</p>
          <p className="mt-2 flex items-center gap-1.5 text-[11px] font-semibold uppercase tracking-wider text-violet-500 dark:text-violet-300">
            <UserCircle2 className="h-3 w-3" />
            {isEnglish ? 'Role' : 'Rol'}
          </p>
          <h3 className="mt-0.5 text-lg font-semibold text-slate-900 dark:text-white">
            {card.jobRoleTitle ?? 'Role'}
          </h3>
          {card.whatChanged.length > 0 && (
            <p className="mt-1 flex flex-wrap items-center gap-x-1.5 gap-y-1 text-xs font-medium text-teal-600 dark:text-teal-300">
              <Workflow className="h-3.5 w-3.5 shrink-0" />
              <span>
                {isEnglish ? 'What changed: ' : 'Qué cambió: '}
                {card.whatChanged
                  .map((w) => (w.referenceName ? `${w.scopeTypeName} (${w.referenceName})` : w.scopeTypeName))
                  .join(', ')}
              </span>
            </p>
          )}
          {card.roleChangeSummary && (
            <p className="mt-1 max-w-2xl text-sm text-slate-500 dark:text-white/50">{card.roleChangeSummary}</p>
          )}
          <div className="mt-3 flex flex-wrap items-center gap-3">
            <span className="rounded-full bg-emerald-50 px-3 py-1 text-xs font-medium text-emerald-700 dark:bg-emerald-400/10 dark:text-emerald-200">
              {card.aiDraft?.newLearningCount ?? 0} {isEnglish ? 'new Engrams' : 'Engrams nuevos'}
            </span>
            <span className="rounded-full bg-amber-50 px-3 py-1 text-xs font-medium text-amber-700 dark:bg-amber-400/10 dark:text-amber-200">
              {card.aiDraft?.modifiedLearningCount ?? 0} {isEnglish ? 'Engrams to review' : 'Engrams a repasar'}
            </span>
            <span className="flex items-center gap-1">
              <Users className="h-3.5 w-3.5" />
              {card.peopleAffectedCount} {isEnglish ? 'affected' : 'afectados'}
            </span>
          </div>
        </button>
        <div className="flex items-center gap-2">
          <button
            type="button"
            onClick={() => {
              if (window.confirm(isEnglish ? 'Delete this Role Card?' : '¿Eliminar este Role Card?')) deleteCardMutation.mutate();
            }}
            className="rounded-lg p-2 text-slate-400 hover:bg-rose-50 hover:text-rose-600 dark:hover:bg-rose-500/10"
          >
            <Trash2 className="h-4 w-4" />
          </button>
          <button type="button" onClick={() => setExpanded((v) => !v)} className="p-2">
            {expanded ? <ChevronUp className="h-5 w-5 text-slate-400" /> : <ChevronDown className="h-5 w-5 text-slate-400" />}
          </button>
        </div>
      </div>

      {expanded && (
        <div className="space-y-6 border-t border-slate-100 p-6 dark:border-white/10">
          <section className="overflow-hidden rounded-2xl border border-violet-200 bg-gradient-to-br from-violet-50 via-white to-cyan-50 dark:border-violet-400/20 dark:from-violet-500/10 dark:via-white/5 dark:to-cyan-500/5">
            <div className="flex flex-wrap items-center justify-between gap-4 border-b border-violet-100 p-5 dark:border-white/10">
              <div>
                <p className="flex items-center gap-2 text-sm font-semibold text-violet-700 dark:text-violet-200">
                  <span className="flex h-9 w-9 items-center justify-center rounded-xl bg-gradient-to-br from-violet-600 to-fuchsia-500 text-white shadow-sm">
                    <Sparkles className="h-4 w-4" />
                  </span>
                  {isEnglish ? 'Role Card Draft Agent' : 'Agente de borrador del Role Card'}
                </p>
                <p className="mt-2 max-w-2xl text-base leading-6 text-slate-600 dark:text-white/60">
                  {isEnglish
                    ? 'Builds a proposal from approved impacts, the role profile, and existing Capabilities. It does not publish or invent missing information.'
                    : 'Construye una propuesta desde impactos aprobados, perfil del rol y Capabilities existentes. No publica ni inventa información faltante.'}
                </p>
              </div>
              <div className="flex flex-wrap items-center gap-2">
                <button
                  type="button"
                  disabled={generateDraftMutation.isPending || card.status !== 'Draft' || !card.hasApprovedRoleImpacts}
                  onClick={() => generateDraftMutation.mutate()}
                  className="inline-flex items-center gap-2 rounded-xl bg-gradient-to-r from-violet-600 to-fuchsia-600 px-5 py-3 text-sm font-semibold text-white shadow-sm hover:from-violet-700 hover:to-fuchsia-700 disabled:opacity-50"
                >
                  {generateDraftMutation.isPending ? <Loader2 className="h-4 w-4 animate-spin" /> : <Sparkles className="h-4 w-4" />}
                  {card.aiDraft
                    ? (isEnglish ? 'Regenerate draft' : 'Regenerar borrador')
                    : (isEnglish ? 'Generate AI draft' : 'Generar borrador con IA')}
                </button>
                {card.aiDraft && card.hasApprovedRoleImpacts && card.status === 'Draft' ? (
                  <button
                    type="button"
                    disabled={publishCardMutation.isPending}
                    onClick={() => publishCardMutation.mutate()}
                    className="inline-flex items-center gap-2 rounded-xl bg-emerald-600 px-5 py-3 text-sm font-semibold text-white shadow-sm hover:bg-emerald-700 disabled:opacity-50"
                  >
                    {publishCardMutation.isPending ? <Loader2 className="h-4 w-4 animate-spin" /> : <BadgeCheck className="h-4 w-4" />}
                    {isEnglish ? 'Approve and publish Role Card' : 'Aprobar y publicar Role Card'}
                  </button>
                ) : null}
              </div>
            </div>
            {!card.hasApprovedRoleImpacts ? (
              <div className="border-b border-amber-200 bg-amber-50 px-5 py-4 dark:border-amber-400/20 dark:bg-amber-500/10">
                <p className="flex items-center gap-2 text-sm font-semibold text-amber-800 dark:text-amber-200">
                  <AlertTriangle className="h-4 w-4" />
                  {isEnglish ? 'No approved source impact' : 'Sin impacto de origen aprobado'}
                </p>
                <p className="mt-1 text-sm text-amber-700 dark:text-amber-200/80">
                  {isEnglish
                    ? 'This Role Card is not linked to an approved milestone change yet. It cannot generate learning or Engram coverage.'
                    : 'Este Role Card todavía no está vinculado a un cambio aprobado de un milestone. No puede generar aprendizaje ni cobertura de Engrams.'}
                </p>
              </div>
            ) : card.approvedImpactSources.length > 0 ? (
              <div className="border-b border-indigo-100 bg-indigo-50/40 px-5 py-3 dark:border-white/10 dark:bg-indigo-500/5">
                <p className="text-xs font-semibold uppercase tracking-wide text-indigo-600 dark:text-indigo-200">
                  {isEnglish ? 'Approved change sources' : 'Fuentes de cambio aprobadas'}
                </p>
                <div className="mt-2 flex flex-wrap gap-2">
                  {card.approvedImpactSources.map((source) => (
                    <span key={source.projectRoleImpactId} className="rounded-full bg-white px-3 py-1.5 text-xs font-medium text-slate-700 shadow-sm dark:bg-white/5 dark:text-white/70">
                      {source.milestoneName}{source.sourceName ? ` · ${source.sourceName}` : ''}
                    </span>
                  ))}
                </div>
              </div>
            ) : null}
            {generateDraftMutation.isError ? (
              <div className="border-b border-rose-200 bg-rose-50 px-5 py-3 text-sm text-rose-700 dark:border-rose-400/20 dark:bg-rose-500/10 dark:text-rose-200">
                {generateDraftMutation.error instanceof Error
                  ? generateDraftMutation.error.message
                  : (isEnglish ? 'Could not generate the draft. Verify approved impacts exist.' : 'No se pudo generar el borrador. Verifica que existan impactos aprobados.')}
              </div>
            ) : null}

            {card.aiDraft ? (
              <div className="space-y-5 p-5">
                <p className="text-xs text-slate-400 dark:text-white/40">
                  {isEnglish ? 'Generated by' : 'Generado por'} {card.aiDraft.generatedByPersonName ?? (isEnglish ? 'agent' : 'agente')}{card.aiDraft.generatedAtUtc ? ` · ${new Date(card.aiDraft.generatedAtUtc).toLocaleString(isEnglish ? 'en' : 'es')}` : ''}
                </p>
                <div className="rounded-2xl border border-indigo-200 bg-gradient-to-r from-indigo-50 to-slate-50 p-5 dark:border-indigo-400/20 dark:from-indigo-500/10 dark:to-white/5">
                  <p className="flex items-center gap-2 text-sm font-semibold uppercase tracking-[0.12em] text-indigo-700 dark:text-indigo-200">
                    <Workflow className="h-4 w-4" /> {isEnglish ? 'What changed in your work' : 'Qué cambió en tu trabajo'}
                  </p>
                  <p className="mt-3 text-lg leading-8 text-slate-800 dark:text-white/85">
                    {card.aiDraft.changeSummary || (isEnglish ? 'The summary must come from the published process and approved changes.' : 'El resumen debe derivarse del proceso publicado y sus cambios aprobados.')}
                  </p>
                </div>

                <div className="grid gap-3 sm:grid-cols-3">
                  <div className="rounded-2xl border border-emerald-200 bg-emerald-50 p-4 dark:border-emerald-400/20 dark:bg-emerald-500/10">
                    <p className="text-3xl font-bold text-emerald-700 dark:text-emerald-200">{card.aiDraft.newLearningCount ?? 0}</p>
                    <p className="mt-1 text-sm font-semibold text-emerald-800 dark:text-emerald-200">{isEnglish ? 'New Engrams to learn' : 'Engrams nuevos por aprender'}</p>
                  </div>
                  <div className="rounded-2xl border border-amber-200 bg-amber-50 p-4 dark:border-amber-400/20 dark:bg-amber-500/10">
                    <p className="text-3xl font-bold text-amber-700 dark:text-amber-200">{card.aiDraft.modifiedLearningCount ?? 0}</p>
                    <p className="mt-1 text-sm font-semibold text-amber-800 dark:text-amber-200">{isEnglish ? 'Modified Engrams to review' : 'Engrams modificados a repasar'}</p>
                  </div>
                  <div className="rounded-2xl border border-violet-200 bg-violet-50 p-4 dark:border-violet-400/20 dark:bg-violet-500/10">
                    <p className="text-3xl font-bold text-violet-700 dark:text-violet-200">{(card.aiDraft.newLearningCount ?? 0) + (card.aiDraft.modifiedLearningCount ?? 0)}</p>
                    <p className="mt-1 text-sm font-semibold text-violet-800 dark:text-violet-200">{isEnglish ? 'Lessons impacted' : 'Lecciones con impacto'}</p>
                  </div>
                </div>

                <section className="space-y-3">
                  <div className="flex items-center justify-between gap-3">
                    <p className="flex items-center gap-2 text-base font-semibold text-slate-900 dark:text-white">
                      <BookOpen className="h-5 w-5 text-indigo-600" /> {isEnglish ? 'Your updated learning' : 'Tu aprendizaje actualizado'}
                    </p>
                    <span className="rounded-full bg-indigo-50 px-3 py-1 text-xs font-semibold text-indigo-700 dark:bg-indigo-400/10 dark:text-indigo-200">
                      {isEnglish ? 'Published in EngramsIQ' : 'Publicado en EngramsIQ'}
                    </span>
                  </div>
                  {Object.entries(
                    (card.aiDraft.learningUpdates ?? []).reduce<Record<string, typeof card.aiDraft.learningUpdates>>(
                      (groups, update) => {
                        const key = `${update.milestoneId}:${update.sourceName}`;
                        (groups[key] ??= []).push(update);
                        return groups;
                      },
                      {},
                    ),
                  ).map(([groupKey, updates]) => {
                    const first = updates[0];
                    const newCount = updates.filter((u) => u.action === 'New').length;
                    const modifiedCount = updates.filter((u) => u.action === 'Modified').length;
                    const removedCount = updates.filter((u) => u.action === 'Removed').length;
                    return (
                    <div key={groupKey} className="overflow-hidden rounded-2xl border border-indigo-200 bg-white shadow-sm dark:border-indigo-400/20 dark:bg-white/5">
                      <div className="border-b border-indigo-100 bg-gradient-to-r from-indigo-50 to-violet-50 p-4 dark:border-white/10 dark:from-indigo-500/10 dark:to-violet-500/10">
                        <p className="text-xs font-semibold uppercase tracking-[0.12em] text-indigo-600 dark:text-indigo-200">
                          {isEnglish ? 'Change source' : 'Origen del cambio'} · {first.sourceType}
                        </p>
                        <p className="mt-1 text-base font-semibold text-slate-900 dark:text-white">{first.sourceName}</p>
                        {isReadyToRollOut ? (
                          <p className="mt-2 inline-flex items-center gap-1.5 rounded-full bg-emerald-100 px-3 py-1 text-xs font-semibold text-emerald-700 dark:bg-emerald-400/15 dark:text-emerald-200">
                            <BadgeCheck className="h-3.5 w-3.5" />
                            {isEnglish ? 'Ready for rollout to this role' : 'Listo para desplegarse a este rol'}
                          </p>
                        ) : null}
                        <p className="mt-1 text-sm text-slate-500 dark:text-white/50">
                          {isEnglish ? 'Milestone' : 'Milestone'}: {first.milestoneName}
                        </p>
                        {first.studioDocumentId ? (
                          <a
                            href={
                              `http://localhost:7071/api/humanos/studio-launch?oid=${encodeURIComponent(user?.oid ?? '')}` +
                              `&tid=${encodeURIComponent(user?.tid ?? '')}&email=${encodeURIComponent(user?.email ?? '')}` +
                              `&returnTo=${encodeURIComponent(`/structured-learning/${first.studioDocumentId}`)}`
                            }
                            target="_blank"
                            rel="noreferrer"
                            className="mt-3 inline-flex items-center gap-1.5 rounded-lg bg-indigo-600 px-3 py-2 text-xs font-semibold text-white hover:bg-indigo-700"
                          >
                            <BookOpen className="h-3.5 w-3.5" />
                            {isEnglish ? 'Open published course in EngramsIQ' : 'Abrir curso publicado en EngramsIQ'}
                          </a>
                        ) : null}
                        <div className="mt-3 flex flex-wrap gap-2 text-xs">
                          <span className="rounded-full bg-emerald-100 px-2.5 py-1 font-semibold text-emerald-700">{newCount} {isEnglish ? 'new' : 'nuevos'}</span>
                          <span className="rounded-full bg-amber-100 px-2.5 py-1 font-semibold text-amber-700">{modifiedCount} {isEnglish ? 'modified' : 'modificados'}</span>
                          {removedCount > 0 ? <span className="rounded-full bg-rose-100 px-2.5 py-1 font-semibold text-rose-700">{removedCount} {isEnglish ? 'removed' : 'eliminados'}</span> : null}
                        </div>
                      </div>
                      <div className="grid gap-3 p-4 md:grid-cols-2">
                      {updates.map((update) => (
                      <div key={`${update.action}-${update.title}`} className="rounded-xl border border-slate-200 bg-slate-50/60 p-4 dark:border-white/10 dark:bg-white/[0.03]">
                        <div className="flex items-start gap-3">
                          <span className={`rounded-full px-2.5 py-1 text-[11px] font-semibold ${
                            update.action === 'New'
                              ? 'bg-emerald-100 text-emerald-700 dark:bg-emerald-400/20 dark:text-emerald-200'
                              : update.action === 'Removed'
                                ? 'bg-rose-100 text-rose-700 dark:bg-rose-400/20 dark:text-rose-200'
                                : 'bg-amber-100 text-amber-700 dark:bg-amber-400/20 dark:text-amber-200'
                          }`}>
                            {update.action === 'New'
                              ? (isEnglish ? 'Learn' : 'Aprender')
                              : update.action === 'Removed'
                                ? (isEnglish ? 'No longer applies' : 'Ya no aplica')
                                : (isEnglish ? 'Review' : 'Repasar')}
                          </span>
                          <div>
                            <p className="text-base font-semibold leading-6 text-slate-900 dark:text-white">{update.title}</p>
                            <p className="mt-1 text-xs text-slate-500 dark:text-white/45">{update.relatedChangeTopics.join(' · ')}</p>
                          </div>
                        </div>
                      </div>
                      ))}
                      </div>
                    </div>
                    );
                  })}
                </section>

                <details className="rounded-2xl border border-slate-200 bg-white/70 dark:border-white/10 dark:bg-white/[0.03]">
                  <summary className="cursor-pointer list-none p-5 text-sm font-semibold text-slate-700 dark:text-white/70">
                    {isEnglish ? 'Evidence of workplace application' : 'Evidencia de aplicación en el trabajo'} · {card.aiDraft.expectedActions.length} {isEnglish ? 'actions' : 'acciones'}
                  </summary>
                  <div className="space-y-3 border-t border-slate-100 p-5 dark:border-white/10">
                    {card.aiDraft.expectedActions.map((action, index) => (
                      <div key={`${action.actionStatement}-${index}`} className="rounded-2xl border border-slate-200 bg-white p-5 dark:border-white/10 dark:bg-white/5">
                        <div className="flex flex-wrap items-start justify-between gap-3">
                          <p className="text-base font-semibold leading-6 text-slate-900 dark:text-white">{action.actionStatement}</p>
                          <span className={`rounded-full px-3 py-1 text-xs font-semibold ${
                            action.coverageStatus === 'Covered'
                              ? 'bg-emerald-100 text-emerald-700 dark:bg-emerald-400/20 dark:text-emerald-200'
                              : action.coverageStatus === 'Partial'
                                ? 'bg-amber-100 text-amber-700 dark:bg-amber-400/20 dark:text-amber-200'
                                : 'bg-rose-100 text-rose-700 dark:bg-rose-400/20 dark:text-rose-200'
                          }`}>{action.coverageStatus}</span>
                        </div>
                        <p className="mt-2 text-sm text-slate-500 dark:text-white/50"><span className="font-semibold">{isEnglish ? 'Expected evidence:' : 'Evidencia esperada:'}</span> {action.expectedEvidence || (isEnglish ? 'To be defined' : 'Por definir')}</p>
                        <div className="mt-3 flex flex-wrap gap-2">
                          {action.relatedChangeTopics.map((topic) => <span key={topic} className="rounded-full bg-teal-50 px-2.5 py-1 text-xs font-medium text-teal-700 dark:bg-teal-400/10 dark:text-teal-200">{topic}</span>)}
                        </div>
                        <div className="mt-4 grid gap-3 sm:grid-cols-2">
                          <div className="rounded-xl bg-violet-50 p-3 dark:bg-violet-400/10">
                            <p className="flex items-center gap-1.5 text-xs font-semibold uppercase tracking-wide text-violet-600"><Layers3 className="h-3.5 w-3.5" /> {isEnglish ? 'Capabilities' : 'Capacidades'}</p>
                            <p className="mt-1 text-sm text-slate-600 dark:text-white/60">{action.suggestedCapabilityIds.length ? `${action.suggestedCapabilityIds.length} ${isEnglish ? 'suggested capabilities' : 'capability(s) sugerida(s)'}` : (isEnglish ? 'No suggested coverage' : 'Sin cobertura sugerida')}</p>
                          </div>
                          <div className="rounded-xl bg-indigo-50 p-3 dark:bg-indigo-400/10">
                            <p className="flex items-center gap-1.5 text-xs font-semibold uppercase tracking-wide text-indigo-600"><BookOpen className="h-3.5 w-3.5" /> Engrams</p>
                            <div className="mt-2 space-y-1.5">
                              {action.learningUpdates?.length ? action.learningUpdates.map((update) => (
                                <div key={`${update.action}-${update.title}`} className="rounded-lg bg-white/80 px-3 py-2 dark:bg-white/5">
                                  <span className={`mr-2 rounded-full px-2 py-0.5 text-[10px] font-semibold ${
                                    update.action === 'New'
                                      ? 'bg-emerald-100 text-emerald-700 dark:bg-emerald-400/20 dark:text-emerald-200'
                                      : 'bg-amber-100 text-amber-700 dark:bg-amber-400/20 dark:text-amber-200'
                                  }`}>
                                    {update.action === 'New' ? (isEnglish ? 'New' : 'Nuevo') : (isEnglish ? 'Modified' : 'Modificado')}
                                  </span>
                                  <span className="text-sm font-medium text-slate-700 dark:text-white/75">{update.title}</span>
                                </div>
                              )) : <p className="text-sm text-slate-600 dark:text-white/60">{isEnglish ? 'No published Engrams for this action' : 'Sin Engrams publicados para esta acción'}</p>}
                            </div>
                          </div>
                        </div>
                      </div>
                    ))}
                  </div>
                </details>

                {card.aiDraft.missingInformation.length > 0 ? (
                  <div className="rounded-2xl border border-amber-200 bg-amber-50/70 p-4 dark:border-amber-400/20 dark:bg-amber-500/5">
                    <p className="flex items-center gap-2 text-sm font-semibold text-amber-700 dark:text-amber-200"><AlertTriangle className="h-4 w-4" /> {isEnglish ? 'Missing information' : 'Información faltante'}</p>
                    <ul className="mt-2 space-y-1.5 text-sm text-slate-600 dark:text-white/60">
                      {card.aiDraft.missingInformation.map((item) => <li key={item}>• {item}</li>)}
                    </ul>
                  </div>
                ) : null}
              </div>
            ) : (
              <div className="p-7 text-center">
                <PencilLine className="mx-auto h-8 w-8 text-violet-300" />
                <p className="mt-3 text-base text-slate-500 dark:text-white/50">{isEnglish ? 'No draft exists yet. Generate one when approved impacts are ready.' : 'Aún no existe un borrador. Genera uno cuando los impactos aprobados estén listos.'}</p>
              </div>
            )}
          </section>

          <div>
            <SectionHeader
              icon={TrendingUp}
              colorClass="text-blue-600 dark:text-blue-300"
              title={isEnglish ? 'What the business expects to get' : 'Lo que el negocio espera obtener'}
            />
            {card.successMetrics.length === 0 ? (
              <p className="mt-2 text-xs text-slate-400 dark:text-white/30">{isEnglish ? 'No Success Metrics selected yet.' : 'Aún no hay métricas de éxito seleccionadas.'}</p>
            ) : (
              <ul className="mt-2 space-y-1.5">
                {card.successMetrics.map((metric) => (
                  <li
                    key={metric.outcomeMetricId}
                    className="flex items-start justify-between gap-2 rounded-lg border border-blue-100 bg-blue-50/60 px-3 py-2 text-sm text-slate-700 dark:border-blue-400/20 dark:bg-blue-400/10 dark:text-white/70"
                  >
                    <div>
                      <p className="text-[10px] font-semibold uppercase tracking-wide text-blue-500 dark:text-blue-300">
                        {isEnglish ? 'Metric' : 'Métrica'}
                      </p>
                      <span className="font-semibold text-blue-700 dark:text-blue-300">{metric.metricName}</span>
                      {metric.outcomeStatement ? (
                        <span className="mt-1 block text-xs text-slate-500 dark:text-white/50">
                          <span className="font-semibold">{isEnglish ? 'Expected outcome:' : 'Resultado esperado:'}</span>{' '}
                          {metric.outcomeStatement}
                        </span>
                      ) : null}
                    </div>
                    {metric.roleCardOutcomeMetricId === '00000000-0000-0000-0000-000000000000' ? (
                      <span className="shrink-0 rounded-full bg-blue-100 px-2 py-0.5 text-[9px] font-semibold text-blue-700 dark:bg-blue-500/15 dark:text-blue-300">
                        {isEnglish ? 'Linked to role' : 'Vinculada al rol'}
                      </span>
                    ) : (
                      <button
                        type="button"
                        className="shrink-0 text-slate-400 hover:text-red-500 disabled:opacity-50"
                        disabled={unselectMetricMutation.isPending && unselectMetricMutation.variables === metric.roleCardOutcomeMetricId}
                        onClick={() => unselectMetricMutation.mutate(metric.roleCardOutcomeMetricId)}
                      >
                        <Trash2 className="h-3.5 w-3.5" />
                      </button>
                    )}
                  </li>
                ))}
              </ul>
            )}
            {selectableMetrics.length > 0 ? (
              <div className="mt-3 flex items-center gap-2">
                <select
                  value={selectedMetricId}
                  onChange={(e) => setSelectedMetricId(e.target.value)}
                  className="flex-1 rounded-lg border border-slate-200 bg-white px-2 py-1.5 text-sm dark:border-white/10 dark:bg-white/5 dark:text-white"
                >
                  <option value="">{isEnglish ? 'Select a Success Metric…' : 'Selecciona una métrica de éxito…'}</option>
                  {selectableMetrics.map((m) => (
                    <option key={m.outcomeMetricId} value={m.outcomeMetricId}>
                      {m.metricName}
                    </option>
                  ))}
                </select>
                <button
                  type="button"
                  disabled={!selectedMetricId || selectMetricMutation.isPending}
                  onClick={() => selectMetricMutation.mutate()}
                  className="flex items-center gap-1 rounded-lg bg-blue-600 px-3 py-1.5 text-xs font-semibold text-white hover:bg-blue-700 disabled:opacity-50"
                >
                  <Plus className="h-3.5 w-3.5" />
                  {isEnglish ? 'Add' : 'Agregar'}
                </button>
              </div>
            ) : null}
          </div>

          <div>
            <SectionHeader icon={Users} colorClass="text-cyan-600 dark:text-cyan-300" title={isEnglish ? 'People affected' : 'Personas afectadas'} />
            <p className="mt-2 text-sm text-slate-600 dark:text-white/60">
              {card.peopleAffectedCount} {isEnglish ? 'people currently hold this role in the organization.' : 'personas ocupan actualmente este rol en la organización.'}
            </p>
          </div>

        </div>
      )}
    </div>
  );
}

export function RoleCardsPage() {
  const navigate = useNavigate();
  const { i18n } = useTranslation();
  const isEnglish = i18n.language.startsWith('en');
  const { initiativeId } = useParams<{ initiativeId: string }>();
  const [selectedViewRoleId, setSelectedViewRoleId] = useState('');

  const initiativeQuery = useQuery({
    queryKey: ['transformation-initiative', initiativeId],
    queryFn: () => getTransformationInitiativeById(initiativeId!),
    enabled: Boolean(initiativeId),
  });

  const cardsQuery = useQuery({
    queryKey: ['role-cards', initiativeId],
    queryFn: () => listRoleCards(initiativeId!),
    enabled: Boolean(initiativeId),
  });

  const visibleCards = useMemo(() => {
    const cards = cardsQuery.data ?? [];
    if (selectedViewRoleId) return cards.filter((card) => card.jobRoleId === selectedViewRoleId);
    return cards.slice(0, 1);
  }, [cardsQuery.data, selectedViewRoleId]);

  return (
    <div className="mx-auto max-w-5xl space-y-6">
      <button
        type="button"
        onClick={() => navigate(`/enterprise-evolution/initiatives/${initiativeId}`)}
        className="inline-flex items-center gap-1.5 text-xs font-medium text-slate-400 hover:text-slate-600 dark:text-white/40 dark:hover:text-white/70"
      >
        <ArrowLeft className="h-3.5 w-3.5" />
        {isEnglish ? 'Initiative workspace' : 'Espacio de la iniciativa'}
      </button>

      <div className="rounded-3xl border border-slate-200 bg-gradient-to-br from-white via-amber-50/40 to-orange-50/40 p-7 dark:border-white/10 dark:from-white/5 dark:via-amber-500/5 dark:to-orange-500/5">
        <div className="flex items-center gap-2 text-xs font-semibold uppercase tracking-[0.18em] text-amber-600 dark:text-amber-300">
          <BadgeCheck className="h-4 w-4" />
          {isEnglish ? 'Organization' : 'Organización'}
        </div>
        <h1 className="mt-2 text-3xl font-semibold text-slate-900 dark:text-white">
          {initiativeQuery.data?.initiativeName ?? 'Role Cards'}
        </h1>
        {initiativeQuery.data && (
          <div className="mt-2 flex flex-wrap items-center gap-2">
            <span className="rounded-full bg-slate-100 px-2.5 py-1 text-[10px] font-semibold text-slate-600 dark:bg-white/10 dark:text-white/60">
              {initiativeQuery.data.initiativeNumber}
            </span>
            <span className="rounded-full bg-amber-100 px-2.5 py-1 text-[10px] font-semibold text-amber-700 dark:bg-amber-500/15 dark:text-amber-300">
              {initiativeQuery.data.statusName}
            </span>
            <span className="rounded-full bg-orange-100 px-2.5 py-1 text-[10px] font-semibold text-orange-700 dark:bg-orange-500/15 dark:text-orange-300">
              {initiativeQuery.data.lifecycleStageName}
            </span>
          </div>
        )}
        <p className="mt-2 max-w-3xl text-sm leading-relaxed text-slate-500 dark:text-white/50">
          {isEnglish
            ? 'One learning impact card per affected role: what changed, what must be learned, and what must be reviewed again.'
            : 'Una tarjeta por rol afectado: qué cambió, qué debe aprenderse y qué debe repasarse nuevamente.'}
        </p>
      </div>

      {(cardsQuery.data ?? []).length > 0 ? (
        <div className="rounded-2xl border border-indigo-200 bg-white p-4 shadow-sm dark:border-indigo-400/20 dark:bg-white/5">
          <div className="flex flex-wrap items-end justify-between gap-4">
            <div>
              <p className="text-xs font-semibold uppercase tracking-[0.12em] text-indigo-500">
                {isEnglish ? 'Role Card view' : 'Vista de Role Card'}
              </p>
              <p className="mt-1 text-sm text-slate-500 dark:text-white/50">
                {isEnglish ? 'Choose one affected role to review.' : 'Elige un rol afectado para revisarlo.'}
              </p>
            </div>
            <label className="w-full sm:w-auto">
              <span className={labelClass}>{isEnglish ? 'Role' : 'Rol'}</span>
              <select
                value={selectedViewRoleId || (cardsQuery.data?.[0]?.jobRoleId ?? '')}
                onChange={(e) => setSelectedViewRoleId(e.target.value)}
                className={`${inputClass} min-w-64 mt-1`}
              >
                {(cardsQuery.data ?? []).map((card) => (
                  <option key={card.jobRoleId} value={card.jobRoleId}>
                    {card.jobRoleTitle ?? (isEnglish ? 'Unnamed role' : 'Rol sin nombre')}
                  </option>
                ))}
              </select>
            </label>
          </div>
        </div>
      ) : null}

      <div className="space-y-4">
        {visibleCards.map((card) => (
          <RoleCardPanel
            key={card.roleCardId}
            card={card}
            initiativeId={initiativeId!}
            initiativeName={initiativeQuery.data?.initiativeName ?? 'This initiative'}
          />
        ))}
        {cardsQuery.data?.length === 0 && (
          <p className="text-sm text-slate-400 dark:text-white/30">{isEnglish ? 'No Role Cards yet for this initiative.' : 'Aún no hay Role Cards para esta iniciativa.'}</p>
        )}
      </div>
    </div>
  );
}
