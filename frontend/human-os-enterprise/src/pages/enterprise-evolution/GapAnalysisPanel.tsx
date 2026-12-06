import { useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { ArrowRight, Check, CheckCircle2, FileCheck2, GitCompare, Loader2, PencilLine, Search, Send, ShieldCheck, Sparkles, UserRound, Users, XCircle } from 'lucide-react';
import { useAuth } from '@/auth/AuthContext';
import { getTransformationInitiativeById } from '@/api/transformationInitiativesApi';
import {
  approveProjectRoleImpact,
  generateGapAnalysis,
  getGapAnalysis,
  getProjectMilestoneArtifactUrl,
  rejectProjectRoleImpact,
  updateGapAnalysisImpactedRoles,
  validateProjectRoleImpact,
  type GapAnalysisImpactedRoleDto,
  type ProjectRoleImpactDto,
  type ProjectMilestoneDto,
} from '@/api/projectPlanApi';

const STATUS_BADGE: Record<string, { es: string; en: string; className: string }> = {
  Added: { es: 'Agregado', en: 'Added', className: 'bg-emerald-100 text-emerald-700 dark:bg-emerald-400/20 dark:text-emerald-200' },
  Removed: { es: 'Eliminado', en: 'Removed', className: 'bg-rose-100 text-rose-700 dark:bg-rose-400/20 dark:text-rose-200' },
  Modified: { es: 'Modificado', en: 'Modified', className: 'bg-amber-100 text-amber-700 dark:bg-amber-400/20 dark:text-amber-200' },
};

const ROLE_IMPACT_STATUS: Record<ProjectRoleImpactDto['statusCode'], { es: string; en: string; className: string }> = {
  Proposed: { es: 'Propuesto por IA', en: 'AI proposed', className: 'bg-slate-100 text-slate-600 dark:bg-white/10 dark:text-white/60' },
  UnderReview: { es: 'Pendiente de validación', en: 'Pending validation', className: 'bg-amber-100 text-amber-700 dark:bg-amber-400/20 dark:text-amber-200' },
  Validated: { es: 'Validado por owner', en: 'Owner validated', className: 'bg-sky-100 text-sky-700 dark:bg-sky-400/20 dark:text-sky-200' },
  Approved: { es: 'Aprobado', en: 'Approved', className: 'bg-emerald-100 text-emerald-700 dark:bg-emerald-400/20 dark:text-emerald-200' },
  Rejected: { es: 'Rechazado', en: 'Rejected', className: 'bg-rose-100 text-rose-700 dark:bg-rose-400/20 dark:text-rose-200' },
};

/** Generic "before vs. after" Gap Analysis for one Project Action Item step.
 * Lets the user pick two already-uploaded milestone artifacts, runs an AI
 * comparison (what was added/removed/modified between them), and surfaces the
 * Job Roles impacted by those specific changes — editable before it's final.
 * Works the same way for every phase/step (Design, Develop, Deploy, ...) and
 * every artifact type, since it never assumes what the documents are about. */
export function GapAnalysisPanel({
  projectActionItemId,
  milestone,
  readOnly = false,
}: {
  projectActionItemId: string;
  milestone: ProjectMilestoneDto;
  /** When true (the Deploy step), this panel never lets the user pick artifacts or
   * (re)generate — it only displays the Gap Analysis already produced elsewhere in the
   * milestone (normally the Develop step), since Deploy must never silently overwrite
   * that diagnostic. Role removal is also disabled in this mode. */
  readOnly?: boolean;
}) {
  const { i18n } = useTranslation();
  const isEnglish = Boolean(i18n.language?.startsWith('en'));
  const { user } = useAuth();
  const queryClient = useQueryClient();

  const [beforeArtifactId, setBeforeArtifactId] = useState('');
  const [afterArtifactId, setAfterArtifactId] = useState('');
  const [error, setError] = useState<string | null>(null);
  const [draftRoles, setDraftRoles] = useState<GapAnalysisImpactedRoleDto[]>([]);
  const [editingRoleIndex, setEditingRoleIndex] = useState<number | null>(null);

  const gapAnalysisQuery = useQuery({
    queryKey: ['gap-analysis', projectActionItemId],
    queryFn: () => getGapAnalysis(projectActionItemId),
    enabled: Boolean(projectActionItemId),
  });
  const initiativeQuery = useQuery({
    queryKey: ['transformation-initiative', milestone.initiativeId],
    queryFn: () => getTransformationInitiativeById(milestone.initiativeId),
    enabled: Boolean(milestone.initiativeId),
  });

  const invalidate = () => queryClient.invalidateQueries({ queryKey: ['gap-analysis', projectActionItemId] });

  const generateMutation = useMutation({
    mutationFn: () =>
      generateGapAnalysis(projectActionItemId, {
        beforeArtifactId,
        afterArtifactId,
        language: isEnglish ? 'en' : 'es',
      }),
    onSuccess: () => {
      setError(null);
      invalidate();
    },
    onError: () =>
      setError(
        isEnglish
          ? 'Could not generate the Gap Analysis. Please try again.'
          : 'No se pudo generar el Gap Analysis. Intenta de nuevo.',
      ),
  });

  const updateRolesMutation = useMutation({
    mutationFn: (roles: GapAnalysisImpactedRoleDto[]) =>
      updateGapAnalysisImpactedRoles(gapAnalysisQuery.data!.projectActionItemGapAnalysisId, roles),
    onSuccess: () => {
      setEditingRoleIndex(null);
      invalidate();
    },
  });
  const validateImpactMutation = useMutation({
    mutationFn: (projectRoleImpactId: string) => validateProjectRoleImpact(projectRoleImpactId),
    onSuccess: () => invalidate(),
  });
  const approveImpactMutation = useMutation({
    mutationFn: (projectRoleImpactId: string) => approveProjectRoleImpact(projectRoleImpactId),
    onSuccess: () => invalidate(),
  });
  const rejectImpactMutation = useMutation({
    mutationFn: (projectRoleImpactId: string) => rejectProjectRoleImpact(projectRoleImpactId),
    onSuccess: () => invalidate(),
  });
  const reviewError = validateImpactMutation.error ?? approveImpactMutation.error ?? rejectImpactMutation.error;

  const result = gapAnalysisQuery.data;
  const roleImpacts = result?.roleImpacts ?? [];
  const isChangeLead = initiativeQuery.data?.transformationLeadPersonId === user?.personId;
  const isMilestoneOwner = milestone.ownerPersonId === user?.personId;
  const roleImpactByKey = new Map(
    roleImpacts.map((impact) => [
      impact.jobRoleId ?? `name:${impact.roleName.toLocaleLowerCase()}`,
      impact,
    ]),
  );
  const canEditImpacts = !readOnly && isChangeLead;
  const normalizedReviewRoles: GapAnalysisImpactedRoleDto[] = roleImpacts.map((impact) => ({
    roleId: impact.jobRoleId,
    roleName: impact.roleName,
    impactSummary: impact.impactSummary,
    relatedChangeTopics: impact.relatedChangeTopics,
    whyItMatters: impact.whyItMatters,
    newStepsCount: impact.newStepsCount,
    modifiedStepsCount: impact.modifiedStepsCount,
  }));
  const visibleRoles = canEditImpacts
    ? draftRoles
        .filter((role) => {
          const impact = roleImpactByKey.get(role.roleId ?? `name:${role.roleName.toLocaleLowerCase()}`);
          return impact?.statusCode !== 'Rejected';
        })
    : normalizedReviewRoles.length > 0
      ? normalizedReviewRoles.filter((role) => {
          const impact = roleImpactByKey.get(role.roleId ?? `name:${role.roleName.toLocaleLowerCase()}`);
          return impact?.statusCode !== 'Rejected';
        })
      : (result?.impactedRoles ?? []).filter((role) => {
          const impact = roleImpactByKey.get(role.roleId ?? `name:${role.roleName.toLocaleLowerCase()}`);
          return impact?.statusCode !== 'Rejected';
        });

  useEffect(() => {
    if (result) {
      const sourceRoles = normalizedReviewRoles.length > 0 ? normalizedReviewRoles : result.impactedRoles;
      setDraftRoles(sourceRoles.map((role) => ({
        ...role,
        relatedChangeTopics: [...role.relatedChangeTopics],
      })));
    }
  }, [result?.projectActionItemGapAnalysisId, result?.generatedAtUtc]);

  const setDraftRole = (index: number, patch: Partial<GapAnalysisImpactedRoleDto>) => {
    setDraftRoles((current) => current.map((role, roleIndex) =>
      roleIndex === index ? { ...role, ...patch } : role));
  };

  const submitDraftRoles = () => {
    if (!result) return;
    setError(null);
    updateRolesMutation.mutate(draftRoles.filter((role) =>
      role.roleName.trim() && role.impactSummary.trim() && role.whyItMatters.trim()));
  };

  return (
    <div className="overflow-hidden rounded-3xl border border-teal-200 bg-gradient-to-br from-white via-teal-50/60 to-cyan-50/70 shadow-sm dark:border-teal-400/20 dark:from-white/10 dark:via-teal-500/5 dark:to-cyan-500/5">
      <div className="border-b border-teal-100 bg-white/70 p-5 dark:border-white/10 dark:bg-white/[0.03]">
      <div className="flex items-center gap-2 text-sm font-semibold uppercase tracking-[0.12em] text-teal-700 dark:text-teal-300">
        <span className="flex h-8 w-8 items-center justify-center rounded-xl bg-gradient-to-br from-teal-500 to-cyan-500 text-white shadow-sm">
          <GitCompare className="h-4 w-4" />
        </span>
        {readOnly
          ? isEnglish
            ? 'Gap Analysis (inherited from Develop)'
            : 'Gap Analysis (heredado de Develop)'
          : isEnglish
            ? 'Gap Analysis (before vs. after)'
            : 'Gap Analysis (antes vs. después)'}
      </div>
      <p className="mt-2 text-base leading-6 text-slate-600 dark:text-white/60">
        {readOnly
          ? isEnglish
            ? 'Read-only diagnostic already generated in this milestone\'s Develop step — Deploy never regenerates it, to avoid overwriting that diagnosis.'
            : 'Diagnóstico de solo lectura ya generado en el paso Develop de este milestone — Deploy nunca lo regenera, para no sobrescribir ese diagnóstico.'
          : isEnglish
            ? 'Compares two already-uploaded artifacts above to show exactly what changed between them, and which Job Roles are impacted by those changes.'
            : 'Compara dos artifacts ya subidos arriba para mostrar exactamente qué cambió entre ellos, y qué Roles de puesto se ven impactados por esos cambios.'}
      </p>
      </div>

      <div className="p-5">
      {readOnly ? null : milestone.artifacts.length < 2 ? (
        <p className="mt-3 text-sm text-slate-500 dark:text-white/50">
          {isEnglish
            ? 'Upload at least 2 artifacts above (the "before" and the "after") to run a Gap Analysis.'
            : 'Sube al menos 2 artifacts arriba (el "antes" y el "después") para poder correr un Gap Analysis.'}
        </p>
      ) : (
        <div className="mt-3 grid gap-3 sm:grid-cols-2">
          <label className="block text-sm">
            <span className="mb-1 block font-medium text-slate-700 dark:text-white/70">
              {isEnglish ? 'Before (original)' : 'Antes (original)'}
            </span>
            <select
              value={beforeArtifactId}
              onChange={(e) => setBeforeArtifactId(e.target.value)}
              className="w-full rounded-lg border border-slate-300 px-3 py-2 text-sm dark:border-white/20 dark:bg-white/5"
            >
              <option value="">{isEnglish ? 'Choose an artifact…' : 'Elige un artifact…'}</option>
              {milestone.artifacts.map((a) => (
                <option key={a.projectMilestoneArtifactId} value={a.projectMilestoneArtifactId}>
                  {a.label}
                </option>
              ))}
            </select>
          </label>
          <label className="block text-sm">
            <span className="mb-1 block font-medium text-slate-700 dark:text-white/70">
              {isEnglish ? 'After (new/updated)' : 'Después (nuevo/actualizado)'}
            </span>
            <select
              value={afterArtifactId}
              onChange={(e) => setAfterArtifactId(e.target.value)}
              className="w-full rounded-lg border border-slate-300 px-3 py-2 text-sm dark:border-white/20 dark:bg-white/5"
            >
              <option value="">{isEnglish ? 'Choose an artifact…' : 'Elige un artifact…'}</option>
              {milestone.artifacts.map((a) => (
                <option key={a.projectMilestoneArtifactId} value={a.projectMilestoneArtifactId}>
                  {a.label}
                </option>
              ))}
            </select>
          </label>
          <div className="sm:col-span-2">
            <button
              type="button"
              disabled={!beforeArtifactId || !afterArtifactId || generateMutation.isPending}
              onClick={() => generateMutation.mutate()}
              className="inline-flex items-center gap-2 rounded-lg bg-teal-600 px-3 py-2 text-sm font-semibold text-white hover:bg-teal-700 disabled:opacity-60"
            >
              {generateMutation.isPending ? <Loader2 className="h-4 w-4 animate-spin" /> : <Sparkles className="h-4 w-4" />}
              {result
                ? isEnglish
                  ? 'Regenerate Gap Analysis'
                  : 'Regenerar Gap Analysis'
                : isEnglish
                  ? 'Generate Gap Analysis'
                  : 'Generar Gap Analysis'}
            </button>
          </div>
        </div>
      )}

      {error ? <p className="mt-2 text-xs text-rose-600">{error}</p> : null}

      {readOnly && !gapAnalysisQuery.isPending && !result ? (
        <p className="mt-3 text-sm text-slate-500 dark:text-white/50">
          {isEnglish
            ? 'The Develop step has not generated a Gap Analysis yet.'
            : 'El paso Develop todavía no ha generado un Gap Analysis.'}
        </p>
      ) : null}

      {result ? (
        <div className="mt-5 space-y-4 rounded-xl border border-teal-200 bg-white p-4 dark:border-teal-400/30 dark:bg-white/10">
          <div className="flex flex-wrap items-center gap-2 text-xs text-slate-500 dark:text-white/50">
            <a
              href={getProjectMilestoneArtifactUrl(result.beforeArtifactId)}
              target="_blank"
              rel="noreferrer"
              className="font-medium text-teal-700 hover:underline dark:text-teal-200"
            >
              {result.beforeArtifactLabel}
            </a>
            <span>→</span>
            <a
              href={getProjectMilestoneArtifactUrl(result.afterArtifactId)}
              target="_blank"
              rel="noreferrer"
              className="font-medium text-teal-700 hover:underline dark:text-teal-200"
            >
              {result.afterArtifactLabel}
            </a>
            <span>· {new Date(result.generatedAtUtc).toLocaleString()}</span>
          </div>

          <p className="text-sm text-slate-700 dark:text-white/80">{result.summaryText}</p>

          {result.changes.length > 0 ? (
            <div className="space-y-2">
              <div className="flex flex-wrap items-center justify-between gap-2">
                <h4 className="text-xs font-semibold uppercase tracking-[0.1em] text-slate-500 dark:text-white/50">
                  {isEnglish ? 'Detected changes' : 'Cambios detectados'}
                </h4>
                <span className="inline-flex items-center gap-1.5 rounded-full bg-slate-100 px-3 py-1 text-[11px] font-semibold text-slate-500 dark:bg-white/10 dark:text-white/50">
                  <ShieldCheck className="h-3.5 w-3.5" />
                  {isEnglish ? 'Evidence locked · regenerate to change' : 'Evidencia fija · regenerar para cambiar'}
                </span>
              </div>
              {result.changes.map((change, idx) => (
                <div key={idx} className="rounded-lg border border-slate-200 p-3 text-sm dark:border-white/10">
                  <div className="flex flex-wrap items-center gap-2">
                    <span className={`rounded-full px-2 py-0.5 text-xs font-medium ${STATUS_BADGE[change.statusCode]?.className ?? ''}`}>
                      {isEnglish ? STATUS_BADGE[change.statusCode]?.en : STATUS_BADGE[change.statusCode]?.es}
                    </span>
                    <span className="font-medium text-slate-800 dark:text-white/90">{change.topic}</span>
                  </div>
                  <p className="mt-1 text-slate-600 dark:text-white/60">{change.changeSummary}</p>
                </div>
              ))}
            </div>
          ) : null}

          <section className="space-y-4 pt-2">
            <div className="flex flex-wrap items-end justify-between gap-4 rounded-2xl border border-violet-100 bg-gradient-to-r from-violet-50 to-fuchsia-50 p-4 dark:border-violet-400/20 dark:from-violet-500/10 dark:to-fuchsia-500/10">
              <div>
                <h4 className="flex items-center gap-2 text-base font-semibold text-slate-900 dark:text-white">
                  <span className="flex h-9 w-9 items-center justify-center rounded-xl bg-violet-600 text-white shadow-sm">
                    <Users className="h-4 w-4" />
                  </span>
                  {isEnglish ? 'Role impact review' : 'Revisión de impactos por rol'}
                </h4>
                <p className="mt-1.5 max-w-2xl text-sm leading-6 text-slate-600 dark:text-white/60">
                  {isEnglish
                    ? 'Discovery identifies who may be affected. Develop turns that signal into a reviewed, actionable role impact.'
                    : 'Discovery identifica a quién puede afectar. Develop convierte esa señal en un impacto revisado y accionable por rol.'}
                </p>
              </div>
              <span className="inline-flex items-center gap-1.5 rounded-full bg-white px-3 py-2 text-xs font-semibold text-violet-700 shadow-sm dark:bg-white/5 dark:text-violet-200">
                <ShieldCheck className="h-4 w-4" />
                {isEnglish ? 'Roles fixed by Gap Analysis' : 'Roles fijados por Gap Analysis'}
              </span>
            </div>

            {visibleRoles.length === 0 ? (
              <div className="rounded-2xl border border-dashed border-slate-300 bg-white/70 p-8 text-center dark:border-white/15 dark:bg-white/5">
                <Search className="mx-auto h-7 w-7 text-slate-300 dark:text-white/30" />
                <p className="mt-3 text-base font-medium text-slate-600 dark:text-white/60">
                  {isEnglish ? 'No roles were identified as impacted.' : 'No se identificaron roles impactados.'}
                </p>
              </div>
            ) : visibleRoles.map((role, idx) => {
              const roleImpact = roleImpactByKey.get(role.roleId ?? `name:${role.roleName.toLocaleLowerCase()}`);
              const roleStatus = roleImpact ? ROLE_IMPACT_STATUS[roleImpact.statusCode] : null;
              const editableRole = canEditImpacts && (!roleImpact || roleImpact.statusCode === 'Proposed');
              const isEditing = editingRoleIndex === idx && editableRole;

              return (
                <article
                  key={role.roleId ?? `${role.roleName}-${idx}`}
                  className={`overflow-hidden rounded-2xl border bg-white shadow-sm transition dark:bg-white/5 ${
                    roleImpact?.statusCode === 'Approved'
                      ? 'border-emerald-200 dark:border-emerald-400/25'
                      : roleImpact?.statusCode === 'Validated'
                        ? 'border-sky-200 dark:border-sky-400/25'
                        : 'border-slate-200 dark:border-white/10'
                  }`}
                >
                  <div className="flex flex-wrap items-center justify-between gap-3 border-b border-slate-100 bg-gradient-to-r from-slate-50 to-white px-5 py-4 dark:border-white/10 dark:from-white/5 dark:to-transparent">
                    <div className="flex items-center gap-3">
                      <span className="flex h-11 w-11 items-center justify-center rounded-2xl bg-indigo-100 text-indigo-700 dark:bg-indigo-400/15 dark:text-indigo-200">
                        <UserRound className="h-5 w-5" />
                      </span>
                      <div>
                        <p className="text-lg font-semibold text-slate-900 dark:text-white">{role.roleName}</p>
                        <p className="mt-0.5 flex items-center gap-2 text-xs text-slate-500 dark:text-white/45">
                          <Sparkles className="h-3.5 w-3.5 text-violet-500" />
                          {role.newStepsCount} {isEnglish ? 'new' : 'nuevos'} · {role.modifiedStepsCount} {isEnglish ? 'modified' : 'modificados'}
                        </p>
                      </div>
                    </div>
                    <div className="flex flex-wrap items-center gap-2">
                      <span className={`rounded-full px-3 py-1 text-xs font-semibold ${roleStatus?.className ?? 'bg-violet-100 text-violet-700 dark:bg-violet-400/20 dark:text-violet-200'}`}>
                        {roleStatus ? (isEnglish ? roleStatus.en : roleStatus.es) : (isEnglish ? 'Ready to review' : 'Listo para revisar')}
                      </span>
                      {editableRole ? (
                        <button
                          type="button"
                          onClick={() => setEditingRoleIndex(isEditing ? null : idx)}
                          className="inline-flex items-center gap-1.5 rounded-xl border border-slate-200 bg-white px-3 py-1.5 text-xs font-semibold text-slate-600 hover:border-violet-300 hover:text-violet-700 dark:border-white/10 dark:bg-white/5 dark:text-white/60"
                        >
                          {isEditing ? <Check className="h-3.5 w-3.5" /> : <PencilLine className="h-3.5 w-3.5" />}
                          {isEditing ? (isEnglish ? 'Done' : 'Terminar') : (isEnglish ? 'Edit' : 'Editar')}
                        </button>
                      ) : null}
                    </div>
                  </div>

                  <div className="grid gap-5 p-5 lg:grid-cols-[1.2fr_0.8fr]">
                    <div className="space-y-4">
                      <div>
                        <p className="mb-1.5 text-xs font-semibold uppercase tracking-[0.12em] text-indigo-500">
                          {isEnglish ? 'What changes for this role' : 'Qué cambia para este rol'}
                        </p>
                        {isEditing ? (
                          <textarea
                            value={role.impactSummary}
                            onChange={(event) => setDraftRole(idx, { impactSummary: event.target.value })}
                            rows={4}
                            className="w-full rounded-xl border border-slate-200 bg-slate-50 p-3 text-base leading-6 text-slate-800 outline-none focus:border-violet-400 dark:border-white/10 dark:bg-white/5 dark:text-white"
                          />
                        ) : (
                          <p className="text-base leading-7 text-slate-700 dark:text-white/75">{role.impactSummary}</p>
                        )}
                      </div>
                      <div>
                        <p className="mb-1.5 text-xs font-semibold uppercase tracking-[0.12em] text-fuchsia-500">
                          {isEnglish ? 'Why it matters' : 'Por qué importa'}
                        </p>
                        {isEditing ? (
                          <textarea
                            value={role.whyItMatters}
                            onChange={(event) => setDraftRole(idx, { whyItMatters: event.target.value })}
                            rows={3}
                            className="w-full rounded-xl border border-slate-200 bg-slate-50 p-3 text-base leading-6 text-slate-800 outline-none focus:border-violet-400 dark:border-white/10 dark:bg-white/5 dark:text-white"
                          />
                        ) : (
                          <p className="text-base leading-7 text-slate-600 dark:text-white/65">{role.whyItMatters}</p>
                        )}
                      </div>
                    </div>

                    <div className="rounded-2xl bg-slate-50 p-4 dark:bg-white/[0.04]">
                      <p className="mb-3 flex items-center gap-2 text-xs font-semibold uppercase tracking-[0.12em] text-teal-600">
                        <FileCheck2 className="h-4 w-4" />
                        {isEnglish ? 'Related changes' : 'Cambios relacionados'}
                      </p>
                      <div className="space-y-2">
                        {result.changes.filter((change) => role.relatedChangeTopics.includes(change.topic)).map((change) => {
                          const selected = role.relatedChangeTopics.includes(change.topic);
                          const badge = STATUS_BADGE[change.statusCode];
                          return (
                            <div key={change.topic} className="rounded-xl border border-slate-200 bg-white p-3 dark:border-white/10 dark:bg-white/5">
                              {selected ? <Check className="mr-1 inline h-3.5 w-3.5 text-teal-600" /> : null}
                              <span className={`rounded-full px-2 py-0.5 text-[10px] font-semibold ${badge.className}`}>
                                {isEnglish ? badge.en : badge.es}
                              </span>
                              <p className="mt-1.5 text-sm font-medium text-slate-700 dark:text-white/75">{change.topic}</p>
                            </div>
                          );
                        })}
                      </div>
                    </div>
                  </div>

                  {roleImpact ? (
                    <div className="border-t border-slate-100 bg-slate-50/60 px-5 py-4 dark:border-white/10 dark:bg-white/[0.02]">
                      {reviewError ? (
                        <p className="mb-3 rounded-xl bg-rose-50 px-3 py-2 text-sm text-rose-700 dark:bg-rose-500/10 dark:text-rose-200">
                          {reviewError instanceof Error ? reviewError.message : 'No se pudo completar la revisión.'}
                        </p>
                      ) : null}
                      <div className="flex flex-wrap items-center justify-between gap-3">
                        <div className="flex flex-wrap items-center gap-3 text-xs text-slate-500 dark:text-white/45">
                          <span>{isEnglish ? 'Consolidated by' : 'Consolidado por'} {roleImpact.consolidatedByPersonName ?? '—'}{roleImpact.consolidatedAtUtc ? ` · ${new Date(roleImpact.consolidatedAtUtc).toLocaleString()}` : ''}</span>
                          {roleImpact.validatedByPersonName ? <span><ArrowRight className="mr-1 inline h-3 w-3" />{isEnglish ? 'Validated by' : 'Validado por'} {roleImpact.validatedByPersonName}{roleImpact.validatedAtUtc ? ` · ${new Date(roleImpact.validatedAtUtc).toLocaleString()}` : ''}</span> : null}
                          {roleImpact.approvedByPersonName ? <span><ArrowRight className="mr-1 inline h-3 w-3" />{isEnglish ? 'Approved by' : 'Aprobado por'} {roleImpact.approvedByPersonName}{roleImpact.approvedAtUtc ? ` · ${new Date(roleImpact.approvedAtUtc).toLocaleString()}` : ''}</span> : null}
                        </div>
                        <div className="flex flex-wrap gap-2">
                          {isMilestoneOwner && roleImpact.statusCode === 'UnderReview' ? (
                            <button type="button" disabled={validateImpactMutation.isPending} onClick={() => validateImpactMutation.mutate(roleImpact.projectRoleImpactId)} className="inline-flex items-center gap-1.5 rounded-xl bg-sky-600 px-4 py-2 text-xs font-semibold text-white hover:bg-sky-700 disabled:opacity-60">
                              <ShieldCheck className="h-4 w-4" /> {isEnglish ? 'Validate role impact' : 'Validar impacto'}
                            </button>
                          ) : null}
                          {isChangeLead && roleImpact.statusCode === 'Validated' ? (
                            <button type="button" disabled={approveImpactMutation.isPending} onClick={() => approveImpactMutation.mutate(roleImpact.projectRoleImpactId)} className="inline-flex items-center gap-1.5 rounded-xl bg-emerald-600 px-4 py-2 text-xs font-semibold text-white hover:bg-emerald-700 disabled:opacity-60">
                              <CheckCircle2 className="h-4 w-4" /> {isEnglish ? 'Approve for Role Card' : 'Aprobar para Role Card'}
                            </button>
                          ) : null}
                          {(isChangeLead || isMilestoneOwner) && !['Approved', 'Rejected'].includes(roleImpact.statusCode) ? (
                            <button type="button" disabled={rejectImpactMutation.isPending} onClick={() => rejectImpactMutation.mutate(roleImpact.projectRoleImpactId)} className="inline-flex items-center gap-1.5 rounded-xl border border-rose-200 bg-white px-4 py-2 text-xs font-semibold text-rose-600 hover:bg-rose-50 disabled:opacity-60 dark:border-rose-400/20 dark:bg-white/5 dark:text-rose-300">
                              <XCircle className="h-4 w-4" /> {isEnglish ? 'Reject' : 'Rechazar'}
                            </button>
                          ) : null}
                        </div>
                      </div>
                    </div>
                  ) : null}
                </article>
              );
            })}

            {canEditImpacts && (
              <div className="sticky bottom-4 z-10 flex flex-wrap items-center justify-between gap-3 rounded-2xl border border-violet-200 bg-white/95 p-4 shadow-xl shadow-violet-100/40 backdrop-blur dark:border-violet-400/20 dark:bg-slate-900/95 dark:shadow-none">
                <div>
                  <p className="text-sm font-semibold text-slate-800 dark:text-white">{isEnglish ? 'Develop review' : 'Revisión de Develop'}</p>
                  <p className="mt-0.5 text-xs text-slate-500 dark:text-white/45">{isEnglish ? 'Save the reviewed impacts and route them to the milestone owner.' : 'Guarda los impactos revisados y envíalos al owner del milestone.'}</p>
                </div>
                <button
                  type="button"
                  disabled={updateRolesMutation.isPending || draftRoles.some((role) => !role.impactSummary.trim() || !role.whyItMatters.trim())}
                  onClick={submitDraftRoles}
                  className="inline-flex items-center gap-2 rounded-xl bg-gradient-to-r from-violet-600 to-fuchsia-600 px-5 py-3 text-sm font-semibold text-white shadow-sm hover:from-violet-700 hover:to-fuchsia-700 disabled:opacity-50"
                >
                  {updateRolesMutation.isPending ? <Loader2 className="h-4 w-4 animate-spin" /> : <Send className="h-4 w-4" />}
                  {isEnglish ? 'Save & send to owner' : 'Guardar y enviar al owner'}
                </button>
              </div>
            )}
          </section>
        </div>
      ) : null}
    </div>
    </div>
  );
}
