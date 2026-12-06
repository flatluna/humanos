import { useMemo, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useNavigate, useParams } from 'react-router';
import { ArrowLeft, CheckCircle2, GraduationCap, Loader2, ShieldCheck } from 'lucide-react';
import { useAuth } from '@/auth/AuthContext';
import { getTenantPeople } from '@/api/orgStructureApi';
import { approveProjectActionItem, getProjectPlan, recordProjectActionItemExecution } from '@/api/projectPlanApi';
import { ProjectMilestoneArtifactsPanel } from './ProjectMilestoneArtifactsPanel';
import { GapAnalysisPanel } from './GapAnalysisPanel';
import { DeployCourseImpactPanel } from './DeployCourseImpactPanel';

/** Dedicated execution page for a single Project Plan step. Replaces the old
 * "just click Completed" flow with three real stages: (1) capture what was
 * actually done in the real world, (2) optionally record who reviewed/
 * authorized that evidence, and (3) — only for the Deploy/Capability step —
 * publish as a Capability. Recording execution is what moves the step to
 * Completed; approval is informational and never blocks that. */
export function ProjectActionItemExecutionPage() {
  const navigate = useNavigate();
  const { user } = useAuth();
  const { i18n } = useTranslation();
  const { initiativeId, milestoneId, actionItemId } = useParams<{
    initiativeId: string;
    milestoneId: string;
    actionItemId: string;
  }>();
  const queryClient = useQueryClient();

  const planQuery = useQuery({
    queryKey: ['project-plan', initiativeId, i18n.language],
    queryFn: () => getProjectPlan(initiativeId!, i18n.language?.startsWith('en') ? 'en' : 'es'),
    enabled: Boolean(initiativeId),
  });
  const peopleQuery = useQuery({
    queryKey: ['tenant-people', user?.tenantId],
    queryFn: () => getTenantPeople(user!.tenantId),
    enabled: Boolean(user?.tenantId),
  });

  const milestone = planQuery.data?.milestones.find((m) => m.projectMilestoneId === milestoneId) ?? null;
  const action = milestone?.actionItems.find((a) => a.projectActionItemId === actionItemId) ?? null;

  const [executionNotes, setExecutionNotes] = useState('');
  const [approverId, setApproverId] = useState('');
  const [approvalNotes, setApprovalNotes] = useState('');

  const notes = action?.executionNotes ?? null;
  const effectiveExecutionNotes = executionNotes || notes || '';

  const recordExecutionMutation = useMutation({
    mutationFn: (text: string) => recordProjectActionItemExecution(action!.projectActionItemId, text),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['project-plan', initiativeId] });
    },
  });

  const approveMutation = useMutation({
    mutationFn: () => approveProjectActionItem(action!.projectActionItemId, approverId, approvalNotes || null),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['project-plan', initiativeId] });
      setApprovalNotes('');
    },
  });

  const canCreateCapability = useMemo(
    () => Boolean(action?.isCapabilityEnablement && !action?.linkedCapabilityId && action?.relatedTargetBehaviorId),
    [action],
  );

  const handleCreateCapability = () => {
    if (!action?.relatedTargetBehaviorId) return;
    navigate(`/enterprise-evolution/initiatives/${initiativeId}/capabilities?expectedActionId=${action.relatedTargetBehaviorId}`);
  };

  if (planQuery.isPending) {
    return (
      <div className="flex items-center justify-center py-20">
        <Loader2 className="h-8 w-8 animate-spin text-indigo-500" />
      </div>
    );
  }

  if (!milestone || !action) {
    return (
      <div className="mx-auto max-w-3xl rounded-2xl border border-rose-200 bg-rose-50 p-5 text-rose-700">
        Step not found.
      </div>
    );
  }

  return (
    <div className="mx-auto max-w-3xl space-y-6">
      <button
        type="button"
        onClick={() => navigate(`/enterprise-evolution/initiatives/${initiativeId}/capabilities/milestones/${milestoneId}`)}
        className="inline-flex items-center gap-1.5 text-sm font-medium text-slate-400 hover:text-slate-600 dark:hover:text-white/70"
      >
        <ArrowLeft className="h-4 w-4" /> {milestone.name}
      </button>

      <header className="rounded-3xl border border-slate-200 bg-white p-7 dark:border-white/10 dark:bg-white/5">
        <p className="text-sm font-semibold uppercase tracking-[0.16em] text-indigo-600 dark:text-indigo-300">
          {action.phaseCode} step
        </p>
        <h1 className="mt-2 text-2xl font-semibold text-slate-900 dark:text-white">{action.actionStatement}</h1>
        {(action.ownerPersonName || action.ownerRoleCode) && (
          <p className="mt-2 text-sm text-slate-500 dark:text-white/50">Owner: {action.ownerPersonName ?? action.ownerRoleCode}</p>
        )}
      </header>

      {/* Artifacts panel lives inside this step's page — the list itself is shared
         and accumulates across every step of the milestone. */}
      <ProjectMilestoneArtifactsPanel milestone={milestone} />

      {/* Generic AI before/after comparison — works the same for every phase/step,
         EXCEPT Deploy: Deploy never re-diagnoses the process, it inherits the Gap
         Analysis already produced in this milestone's Develop step (read-only) and
         instead focuses on what Deploy actually needs: locating the Studio course and
         summarizing its Engram impact. */}
      {action.phaseCode === 'Deploy' ? (
        <>
          <GapAnalysisPanel
            projectActionItemId={
              milestone.actionItems.find((a) => a.phaseCode === 'Develop')?.projectActionItemId
              ?? action.projectActionItemId
            }
            milestone={milestone}
            readOnly
          />
          <DeployCourseImpactPanel
            initiativeId={initiativeId!}
            action={action}
            gapAnalysisActionItemId={
              milestone.actionItems.find((a) => a.phaseCode === 'Develop')?.projectActionItemId
              ?? action.projectActionItemId
            }
          />
        </>
      ) : (
        <GapAnalysisPanel projectActionItemId={action.projectActionItemId} milestone={milestone} />
      )}

      {/* Stage 1: execution evidence */}
      <section className="rounded-2xl border border-slate-200 bg-white p-6 dark:border-white/10 dark:bg-white/5">
        <h2 className="flex items-center gap-2 text-base font-semibold text-slate-900 dark:text-white">
          <CheckCircle2 className="h-5 w-5 text-emerald-600" /> ¿Se ejecutó? ¿Cómo?
        </h2>
        <p className="mt-1 text-sm text-slate-500 dark:text-white/50">
          Describe lo que realmente se hizo (ej. "Se diseñó el nuevo proceso X"). Guardar esto marca el paso como Completed.
        </p>
        <textarea
          value={effectiveExecutionNotes}
          onChange={(e) => setExecutionNotes(e.target.value)}
          rows={4}
          placeholder="Describe qué se hizo para ejecutar este paso..."
          className="mt-3 w-full rounded-xl border border-slate-200 p-3 text-sm text-slate-900 focus:border-indigo-400 focus:outline-none dark:border-white/10 dark:bg-white/5 dark:text-white"
        />
        <div className="mt-3 flex items-center gap-3">
          <button
            type="button"
            disabled={!effectiveExecutionNotes.trim() || recordExecutionMutation.isPending}
            onClick={() => recordExecutionMutation.mutate(effectiveExecutionNotes.trim())}
            className="inline-flex items-center gap-1.5 rounded-full bg-emerald-50 px-4 py-2 text-sm font-semibold text-emerald-700 hover:bg-emerald-100 disabled:opacity-50 dark:bg-emerald-500/15 dark:text-emerald-300"
          >
            {recordExecutionMutation.isPending ? <Loader2 className="h-4 w-4 animate-spin" /> : <CheckCircle2 className="h-4 w-4" />}
            {notes ? 'Update execution' : 'Save execution'}
          </button>
          {action.statusCode === 'Completed' && action.executedAtUtc && (
            <span className="text-xs text-slate-400 dark:text-white/40">
              Completed {new Date(action.executedAtUtc).toLocaleString()}
              {action.executedByPersonName ? ` by ${action.executedByPersonName}` : ''}
            </span>
          )}
        </div>
      </section>

      {/* Stage 2: approval */}
      <section className="rounded-2xl border border-slate-200 bg-white p-6 dark:border-white/10 dark:bg-white/5">
        <h2 className="flex items-center gap-2 text-base font-semibold text-slate-900 dark:text-white">
          <ShieldCheck className="h-5 w-5 text-indigo-600" /> Aprobación de ejecución del paso
        </h2>
        <p className="mt-1 text-sm text-slate-500 dark:text-white/50">
          Esta aprobación confirma la evidencia del action item completo. Las aprobaciones de impactos por rol, realizadas arriba, son registros separados.
        </p>
        {action.approvedByPersonId ? (
          <div className="mt-4 rounded-2xl border border-indigo-200 bg-gradient-to-br from-indigo-50 to-violet-50 p-4 dark:border-indigo-400/20 dark:from-indigo-500/10 dark:to-violet-500/10">
            <div className="flex items-start gap-3">
              <span className="flex h-10 w-10 shrink-0 items-center justify-center rounded-xl bg-indigo-600 text-white shadow-sm">
                <ShieldCheck className="h-5 w-5" />
              </span>
              <div>
                <p className="font-semibold text-slate-900 dark:text-white">
                  Evidencia de ejecución aprobada
                </p>
                <p className="mt-1 text-sm text-slate-600 dark:text-white/65">
                  {action.approvedByPersonName ?? 'Persona no identificada'}
                  {action.approvedAtUtc ? ` · ${new Date(action.approvedAtUtc).toLocaleString()}` : ''}
                </p>
                {action.approvalNotes ? (
                  <p className="mt-2 rounded-lg bg-white/70 px-3 py-2 text-sm text-slate-600 dark:bg-white/5 dark:text-white/65">
                    {action.approvalNotes}
                  </p>
                ) : null}
              </div>
            </div>
          </div>
        ) : (
          <div className="mt-3 space-y-2">
            <select
              value={approverId}
              onChange={(e) => setApproverId(e.target.value)}
              className="w-full rounded-xl border border-slate-200 p-2.5 text-sm text-slate-900 focus:border-indigo-400 focus:outline-none dark:border-white/10 dark:bg-white/5 dark:text-white"
            >
              <option value="">Selecciona quién aprobó...</option>
              {peopleQuery.data?.map((p) => (
                <option key={p.personId} value={p.personId}>
                  {p.displayName ?? p.email ?? p.personId}
                </option>
              ))}
            </select>
            <textarea
              value={approvalNotes}
              onChange={(e) => setApprovalNotes(e.target.value)}
              rows={2}
              placeholder="Notas de aprobación (opcional)"
              className="w-full rounded-xl border border-slate-200 p-3 text-sm text-slate-900 focus:border-indigo-400 focus:outline-none dark:border-white/10 dark:bg-white/5 dark:text-white"
            />
            <button
              type="button"
              disabled={!approverId || approveMutation.isPending}
              onClick={() => approveMutation.mutate()}
              className="inline-flex items-center gap-1.5 rounded-full bg-indigo-50 px-4 py-2 text-sm font-semibold text-indigo-700 hover:bg-indigo-100 disabled:opacity-50 dark:bg-indigo-500/15 dark:text-indigo-300"
            >
              {approveMutation.isPending ? <Loader2 className="h-4 w-4 animate-spin" /> : <ShieldCheck className="h-4 w-4" />}
              Registrar aprobación de ejecución
            </button>
          </div>
        )}
      </section>

      {/* Stage 3: publish as capability — only on the Deploy/Capability step */}
      {canCreateCapability && (
        <section className="rounded-2xl border border-cyan-200 bg-cyan-50 p-6 dark:border-cyan-500/30 dark:bg-cyan-500/10">
          <h2 className="flex items-center gap-2 text-base font-semibold text-cyan-900 dark:text-cyan-200">
            <GraduationCap className="h-5 w-5" /> Publicar como Capability
          </h2>
          <p className="mt-1 text-sm text-cyan-800/80 dark:text-cyan-200/70">
            Este paso genera o actualiza el curso/Engrams que los empleados impactados necesitan aprender.
          </p>
          <button
            type="button"
            onClick={handleCreateCapability}
            className="mt-3 inline-flex items-center gap-1.5 rounded-full bg-cyan-600 px-4 py-2 text-sm font-semibold text-white hover:bg-cyan-700"
          >
            <GraduationCap className="h-4 w-4" />
            Create the capability this step enables
          </button>
        </section>
      )}
    </div>
  );
}
