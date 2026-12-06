import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useTranslation } from 'react-i18next';
import { AlertTriangle, ArrowRight, BookOpen, CheckCircle2, ExternalLink, GraduationCap, IdCard, Loader2, Send, ShieldCheck, Users } from 'lucide-react';
import { useNavigate } from 'react-router';
import { useAuth } from '@/auth/AuthContext';
import { getProcessStudioCourseStatus } from '@/api/processDocumentsApi';
import { getCapabilityBuildingWorkspace } from '@/api/capabilityBuildingApi';
import { getGapAnalysis, type ProjectActionItemDto } from '@/api/projectPlanApi';
import { syncRoleCardsFromApprovedImpacts } from '@/api/roleCardApi';

const STUDIO_BASE_URL = 'http://localhost:3010';

function buildStudioLaunchUrl(
  studioPath: string,
  user: { oid: string; tid: string; email: string } | null,
): string {
  if (user) {
    return `http://localhost:7071/api/humanos/studio-launch?oid=${encodeURIComponent(user.oid)}&tid=${encodeURIComponent(user.tid)}&email=${encodeURIComponent(user.email)}&returnTo=${encodeURIComponent(studioPath)}`;
  }
  return `${STUDIO_BASE_URL}${studioPath}`;
}

/** Deploy-step-only panel: locates the Studio course behind this milestone's process
 * (via RelatedScopeReferenceId → ProcessDocumentId) and the Capability's linked Engrams,
 * and shows a simple "course found, N Engrams, M flagged outdated" summary — this is
 * deliberately NOT the full Engram-level impact mapper (semantic compare vs. Gap Analysis
 * changes), only the locate-and-count step requested before building that. */
export function DeployCourseImpactPanel({
  initiativeId,
  action,
  gapAnalysisActionItemId,
}: {
  initiativeId: string;
  action: ProjectActionItemDto;
  /** The milestone's Develop-step action item id — the Gap Analysis this Engram-level
   * restructure proposal is grounded in lives there, read-only-inherited by Deploy. */
  gapAnalysisActionItemId: string;
}) {
  const { i18n } = useTranslation();
  const isEnglish = Boolean(i18n.language?.startsWith('en'));
  const { user } = useAuth();
  const navigate = useNavigate();
  const queryClient = useQueryClient();

  const isProcessOrPolicyScope =
    action.relatedScopeTypeCode === 'PROCESS' || action.relatedScopeTypeCode === 'POLICY';
  const processDocumentId = isProcessOrPolicyScope ? action.relatedScopeReferenceId : null;

  const courseStatusQuery = useQuery({
    queryKey: ['process-studio-course-status', processDocumentId],
    queryFn: () => getProcessStudioCourseStatus(processDocumentId!),
    enabled: Boolean(processDocumentId),
  });

  const workspaceQuery = useQuery({
    queryKey: ['capability-building-workspace', initiativeId],
    queryFn: () => getCapabilityBuildingWorkspace(initiativeId),
    enabled: Boolean(action.linkedCapabilityId),
  });
  const gapAnalysisQuery = useQuery({
    queryKey: ['gap-analysis', gapAnalysisActionItemId],
    queryFn: () => getGapAnalysis(gapAnalysisActionItemId),
    enabled: Boolean(gapAnalysisActionItemId),
  });
  const approvedImpacts = (gapAnalysisQuery.data?.roleImpacts ?? [])
    .filter((impact) => impact.statusCode === 'Approved' && impact.jobRoleId);
  const syncRoleCardsMutation = useMutation({
    mutationFn: () => syncRoleCardsFromApprovedImpacts(initiativeId),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['role-cards', initiativeId] });
    },
  });

  const capability = workspaceQuery.data?.capabilities.find(
    (c) => c.initiativeCapabilityId === action.linkedCapabilityId,
  );

  const engramsByCourse = capability
    ? Object.values(
        capability.engrams.reduce<Record<string, { sourceCourseId: string; sourceCourseTitle: string; count: number }>>(
          (acc, e) => {
            acc[e.sourceCourseId] ??= { sourceCourseId: e.sourceCourseId, sourceCourseTitle: e.sourceCourseTitle, count: 0 };
            acc[e.sourceCourseId].count += 1;
            return acc;
          },
          {},
        ),
      )
    : [];

  const status = courseStatusQuery.data;

  return (
    <div className="rounded-2xl border border-indigo-200 bg-indigo-50/50 p-5 dark:border-indigo-400/20 dark:bg-indigo-500/5">
      <div className="flex items-center gap-2 text-sm font-semibold uppercase tracking-[0.12em] text-indigo-700 dark:text-indigo-300">
        <GraduationCap className="h-4 w-4" />
        {isEnglish ? 'Studio course impact' : 'Impacto en el curso de Studio'}
      </div>
      <p className="mt-1.5 text-sm text-slate-600 dark:text-white/60">
        {isEnglish
          ? 'Locates the Studio course linked to this process and the Capability built from it, and summarizes how many Engrams exist and how many may be outdated.'
          : 'Localiza el curso de Studio vinculado a este proceso y la Capability construida a partir de él, y resume cuántos Engrams existen y cuántos podrían estar desactualizados.'}
      </p>

      <div className="mt-4 rounded-2xl border border-amber-200 bg-gradient-to-br from-amber-50 to-orange-50 p-4 dark:border-amber-400/20 dark:from-amber-500/10 dark:to-orange-500/5">
        <div className="flex flex-wrap items-center justify-between gap-3">
          <div>
            <p className="flex items-center gap-2 text-sm font-semibold text-slate-900 dark:text-white">
              <ShieldCheck className="h-4 w-4 text-amber-600" />
              {isEnglish ? 'Approved role impacts' : 'Impactos de rol aprobados'}
            </p>
            <p className="mt-1 text-sm text-slate-600 dark:text-white/60">
              {approvedImpacts.length > 0
                ? isEnglish
                  ? `${approvedImpacts.length} approved role impact${approvedImpacts.length === 1 ? '' : 's'} ready to become Role Card drafts.`
                  : `${approvedImpacts.length} impacto${approvedImpacts.length === 1 ? '' : 's'} aprobado${approvedImpacts.length === 1 ? '' : 's'} listo${approvedImpacts.length === 1 ? '' : 's'} para convertirse en borradores de Role Card.`
                : isEnglish
                  ? 'No approved role impacts yet. Complete Change Lead approval in Develop.'
                  : 'Aún no hay impactos aprobados. Completa la aprobación del Change Lead en Develop.'}
            </p>
          </div>
          <button
            type="button"
            disabled={approvedImpacts.length === 0 || syncRoleCardsMutation.isPending}
            onClick={() => syncRoleCardsMutation.mutate()}
            className="inline-flex items-center gap-2 rounded-xl bg-gradient-to-r from-amber-500 to-orange-500 px-4 py-2.5 text-sm font-semibold text-white shadow-sm hover:from-amber-600 hover:to-orange-600 disabled:opacity-45"
          >
            {syncRoleCardsMutation.isPending ? <Loader2 className="h-4 w-4 animate-spin" /> : <IdCard className="h-4 w-4" />}
            {isEnglish ? 'Create / update Role Cards' : 'Crear / actualizar Role Cards'}
          </button>
        </div>

        {approvedImpacts.length > 0 ? (
          <div className="mt-4 grid gap-2 sm:grid-cols-2">
            {approvedImpacts.map((impact) => (
              <div key={impact.projectRoleImpactId} className="flex items-center gap-3 rounded-xl border border-amber-200/80 bg-white/80 p-3 dark:border-amber-400/20 dark:bg-white/5">
                <span className="flex h-9 w-9 shrink-0 items-center justify-center rounded-xl bg-amber-100 text-amber-700 dark:bg-amber-400/15 dark:text-amber-200">
                  <Users className="h-4 w-4" />
                </span>
                <div className="min-w-0">
                  <p className="truncate text-sm font-semibold text-slate-800 dark:text-white">{impact.roleName}</p>
                  <p className="truncate text-xs text-slate-500 dark:text-white/45">{impact.impactSummary}</p>
                </div>
                <CheckCircle2 className="ml-auto h-4 w-4 shrink-0 text-emerald-600" />
              </div>
            ))}
          </div>
        ) : null}

        {syncRoleCardsMutation.data ? (
          <div className="mt-4 flex flex-wrap items-center justify-between gap-3 rounded-xl border border-emerald-200 bg-emerald-50 p-3 dark:border-emerald-400/20 dark:bg-emerald-500/10">
            <p className="text-sm font-medium text-emerald-800 dark:text-emerald-200">
              {syncRoleCardsMutation.data.createdCount} {isEnglish ? 'created' : 'creadas'} · {syncRoleCardsMutation.data.updatedCount} {isEnglish ? 'updated' : 'actualizadas'}
            </p>
            <button
              type="button"
              onClick={() => navigate(`/enterprise-evolution/initiatives/${initiativeId}/organization`)}
              className="inline-flex items-center gap-1.5 text-sm font-semibold text-emerald-700 hover:text-emerald-800 dark:text-emerald-200"
            >
              {isEnglish ? 'Review Role Cards' : 'Revisar Role Cards'} <ArrowRight className="h-4 w-4" />
            </button>
          </div>
        ) : null}
        {syncRoleCardsMutation.isError ? (
          <p className="mt-3 text-sm text-rose-600 dark:text-rose-300">
            {isEnglish ? 'Could not create the Role Cards. Confirm the narrative and approved impacts.' : 'No se pudieron crear los Role Cards. Confirma la narrativa y los impactos aprobados.'}
          </p>
        ) : null}
      </div>

      {!action.linkedCapabilityId && !processDocumentId ? (
        <p className="mt-3 text-sm text-slate-500 dark:text-white/50">
          {isEnglish
            ? 'This step has no linked Capability or process scope yet.'
            : 'Este paso todavía no tiene una Capability o un proceso vinculado.'}
        </p>
      ) : (
        <div className="mt-3 space-y-3">
          {/* Capability → Engram summary, grouped by source course */}
          {action.linkedCapabilityId ? (
            <div className="rounded-xl border border-indigo-200 bg-white p-4 dark:border-indigo-400/30 dark:bg-white/10">
              <p className="text-xs font-semibold uppercase tracking-[0.1em] text-slate-500 dark:text-white/50">
                {isEnglish ? 'Capability' : 'Capability'}: {capability?.name ?? action.linkedCapabilityName ?? '—'}
              </p>
              {workspaceQuery.isPending ? (
                <div className="mt-2 flex items-center gap-2 text-sm text-slate-500 dark:text-white/50">
                  <Loader2 className="h-4 w-4 animate-spin" /> {isEnglish ? 'Loading…' : 'Cargando…'}
                </div>
              ) : engramsByCourse.length === 0 ? (
                <p className="mt-2 text-sm text-slate-500 dark:text-white/50">
                  {isEnglish
                    ? 'This Capability has no Engrams linked yet.'
                    : 'Esta Capability todavía no tiene Engrams vinculados.'}
                </p>
              ) : (
                <ul className="mt-2 space-y-1.5">
                  {engramsByCourse.map((c) => (
                    <li key={c.sourceCourseId} className="flex items-center justify-between gap-2 text-sm">
                      <span className="flex items-center gap-1.5 text-slate-700 dark:text-white/80">
                        <BookOpen className="h-3.5 w-3.5 text-indigo-500" /> {c.sourceCourseTitle}
                      </span>
                      <span className="font-medium text-slate-500 dark:text-white/50">
                        {c.count} {isEnglish ? (c.count === 1 ? 'Engram' : 'Engrams') : (c.count === 1 ? 'Engram' : 'Engrams')}
                      </span>
                    </li>
                  ))}
                </ul>
              )}
            </div>
          ) : null}

          {/* Process → Studio course version/stale status */}
          {processDocumentId ? (
            <div className="rounded-xl border border-indigo-200 bg-white p-4 dark:border-indigo-400/30 dark:bg-white/10">
              {courseStatusQuery.isPending ? (
                <div className="flex items-center gap-2 text-sm text-slate-500 dark:text-white/50">
                  <Loader2 className="h-4 w-4 animate-spin" /> {isEnglish ? 'Locating course…' : 'Localizando curso…'}
                </div>
              ) : !status?.studioDocumentId ? (
                <p className="text-sm text-slate-500 dark:text-white/50">
                  {isEnglish
                    ? 'No Studio course has been generated yet for this process.'
                    : 'Todavía no se ha generado un curso de Studio para este proceso.'}
                </p>
              ) : (
                <div className="space-y-2 text-sm">
                  <div className="flex items-center gap-2 rounded-lg bg-indigo-50 px-3 py-2 text-indigo-800 dark:bg-indigo-400/10 dark:text-indigo-200">
                    <Send className="h-4 w-4" />
                    <span>{isEnglish ? 'Publish/refresh learning content before finalizing Role Cards.' : 'Publica/actualiza el contenido de aprendizaje antes de finalizar los Role Cards.'}</span>
                  </div>
                  <div className="flex flex-wrap items-center gap-2">
                    {status.isOutdated ? (
                      <span className="inline-flex items-center gap-1 rounded-full bg-amber-100 px-2.5 py-0.5 text-xs font-semibold text-amber-800 dark:bg-amber-400/20 dark:text-amber-200">
                        <AlertTriangle className="h-3.5 w-3.5" />
                        {isEnglish ? 'Outdated' : 'Desactualizado'}
                      </span>
                    ) : (
                      <span className="inline-flex items-center gap-1 rounded-full bg-emerald-100 px-2.5 py-0.5 text-xs font-semibold text-emerald-700 dark:bg-emerald-400/20 dark:text-emerald-200">
                        <CheckCircle2 className="h-3.5 w-3.5" />
                        {isEnglish ? 'Up to date' : 'Al día'}
                      </span>
                    )}
                    <span className="text-slate-500 dark:text-white/50">
                      {status.totalEngrams} {isEnglish ? 'Engrams total' : 'Engrams en total'}
                      {status.staleCount > 0
                        ? ` · ${status.staleCount} ${isEnglish ? 'flagged stale' : 'marcados como obsoletos'}`
                        : ''}
                      {status.pendingCount > 0
                        ? ` · ${status.pendingCount} ${isEnglish ? 'still generating' : 'aún generándose'}`
                        : ''}
                    </span>
                  </div>
                  {status.generatedFromVersion && status.currentVersion && status.generatedFromVersion !== status.currentVersion ? (
                    <p className="text-xs text-slate-500 dark:text-white/50">
                      {isEnglish
                        ? `Course generated from process version ${status.generatedFromVersion}, process is now at ${status.currentVersion}.`
                        : `Curso generado desde la versión ${status.generatedFromVersion} del proceso; el proceso ya está en la versión ${status.currentVersion}.`}
                    </p>
                  ) : null}
                  <a
                    href={buildStudioLaunchUrl(
                      `/structured-learning/${status.studioDocumentId}/gap-restructure?processDocumentId=${processDocumentId}&gapAnalysisActionItemId=${gapAnalysisActionItemId}`,
                      user,
                    )}
                    target="_blank"
                    rel="noreferrer"
                    className="inline-flex items-center gap-1.5 text-sm font-medium text-indigo-700 hover:underline dark:text-indigo-300"
                  >
                    {isEnglish ? 'Review & update course' : 'Revisar y actualizar curso'} <ExternalLink className="h-3.5 w-3.5" />
                  </a>
                  <p className="text-xs text-slate-500 dark:text-white/50">
                    {isEnglish
                      ? 'Opens a dedicated AI-driven review screen: proposes which Engrams stay unchanged, which need updated content, which are no longer needed, and which brand-new Engrams the process change requires — nothing is applied until you approve it.'
                      : 'Abre una pantalla de revisión impulsada por IA dedicada: propone qué Engrams quedan sin cambio, cuáles necesitan contenido actualizado, cuáles ya no son necesarios, y qué Engrams nuevos requiere el cambio de proceso — nada se aplica hasta que lo apruebes.'}
                  </p>
                </div>
              )}
            </div>
          ) : null}
        </div>
      )}
    </div>
  );
}
