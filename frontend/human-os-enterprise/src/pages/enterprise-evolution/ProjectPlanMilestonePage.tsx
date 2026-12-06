import { useQuery } from '@tanstack/react-query';
import { useTranslation } from 'react-i18next';
import { useNavigate, useParams } from 'react-router';
import { ArrowLeft, Loader2 } from 'lucide-react';
import { getTransformationInitiativeById } from '@/api/transformationInitiativesApi';
import { getProjectPlan, type ProjectActionItemDto } from '@/api/projectPlanApi';
import { MilestoneWizard } from './ProjectPlanMilestoneWizard';

export function ProjectPlanMilestonePage() {
  const navigate = useNavigate();
  const { i18n } = useTranslation();
  const { initiativeId, milestoneId } = useParams<{ initiativeId: string; milestoneId: string }>();

  const initiativeQuery = useQuery({
    queryKey: ['transformation-initiative', initiativeId],
    queryFn: () => getTransformationInitiativeById(initiativeId!),
    enabled: Boolean(initiativeId),
  });
  const planQuery = useQuery({
    queryKey: ['project-plan', initiativeId, i18n.language],
    queryFn: () => getProjectPlan(initiativeId!, i18n.language?.startsWith('en') ? 'en' : 'es'),
    enabled: Boolean(initiativeId),
  });

  const milestone = planQuery.data?.milestones.find((m) => m.projectMilestoneId === milestoneId) ?? null;

  const handleOpenStep = (action: ProjectActionItemDto) => {
    navigate(`/enterprise-evolution/initiatives/${initiativeId}/capabilities/milestones/${milestoneId}/actions/${action.projectActionItemId}`);
  };

  const handleCreateCapability = (action: ProjectActionItemDto) => {
    if (!action.relatedTargetBehaviorId) return;
    navigate(`/enterprise-evolution/initiatives/${initiativeId}/capabilities?expectedActionId=${action.relatedTargetBehaviorId}`);
  };

  return (
    <div className="mx-auto max-w-5xl space-y-6">
      <button
        type="button"
        onClick={() => navigate(`/enterprise-evolution/initiatives/${initiativeId}/capabilities`)}
        className="inline-flex items-center gap-1.5 text-sm font-medium text-slate-400 hover:text-slate-600 dark:hover:text-white/70"
      >
        <ArrowLeft className="h-4 w-4" /> Capability Building
      </button>

      <header className="rounded-3xl border border-slate-200 bg-gradient-to-br from-white via-indigo-50/60 to-emerald-50/50 p-7 dark:border-white/10 dark:from-white/5 dark:via-indigo-500/5 dark:to-emerald-500/5">
        <p className="flex items-center gap-2 text-sm font-semibold uppercase tracking-[0.16em] text-indigo-600 dark:text-indigo-300">Project Plan milestone</p>
        <h1 className="mt-2 text-3xl font-semibold text-slate-900 dark:text-white">{milestone?.name ?? initiativeQuery.data?.initiativeName ?? ''}</h1>
        <p className="mt-2 text-base text-slate-600 dark:text-white/60">
          Work through each step in order. A Capability can only be created once its enabling step unlocks.
        </p>
      </header>

      {planQuery.isPending ? (
        <div className="flex items-center justify-center py-20"><Loader2 className="h-8 w-8 animate-spin text-indigo-500" /></div>
      ) : milestone ? (
        <div className="rounded-2xl border border-slate-200 bg-white p-5 dark:border-white/10 dark:bg-white/5">
          <MilestoneWizard
            milestone={milestone}
            onOpenStep={handleOpenStep}
            onCreateCapability={handleCreateCapability}
          />
        </div>
      ) : (
        <div className="rounded-2xl border border-rose-200 bg-rose-50 p-5 text-rose-700">Milestone not found.</div>
      )}
    </div>
  );
}
