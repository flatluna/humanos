import { clsx } from 'clsx';
import { useQuery } from '@tanstack/react-query';
import {
  CheckCircle2,
  Compass,
  GraduationCap,
  Hammer,
  Lock,
  Rocket,
  Search,
} from 'lucide-react';
import {
  type ProjectActionItemDto,
  type ProjectActionItemPhaseCode,
  type ProjectActionItemStatusCode,
  type ProjectMilestoneDto,
} from '@/api/projectPlanApi';
import { getProcessStudioCourseStatus } from '@/api/processDocumentsApi';

/** This mirrors the read-only step badges/ordering used in ProjectPlanPage.tsx —
 * duplicated here (rather than imported) so that page stays completely
 * unchanged, per the instruction to leave Project Plan exactly as it was. */

const STATUS_BADGE_CLASS: Record<ProjectActionItemStatusCode, string> = {
  Draft: 'bg-slate-100 text-slate-600 dark:bg-white/10 dark:text-white/60',
  Open: 'bg-sky-50 text-sky-700 dark:bg-sky-500/15 dark:text-sky-300',
  InProgress: 'bg-amber-50 text-amber-700 dark:bg-amber-500/15 dark:text-amber-300',
  Completed: 'bg-emerald-50 text-emerald-700 dark:bg-emerald-500/15 dark:text-emerald-300',
};

const PHASE_ICON: Record<ProjectActionItemPhaseCode, typeof Search> = {
  Initiate: Search,
  Design: Compass,
  Develop: Hammer,
  Deploy: Rocket,
  Stabilize: CheckCircle2,
};

const PHASE_BADGE_CLASS: Record<ProjectActionItemPhaseCode, string> = {
  Initiate: 'bg-slate-100 text-slate-600 dark:bg-white/10 dark:text-white/60',
  Design: 'bg-sky-50 text-sky-700 dark:bg-sky-500/15 dark:text-sky-300',
  Develop: 'bg-amber-50 text-amber-700 dark:bg-amber-500/15 dark:text-amber-300',
  Deploy: 'bg-emerald-50 text-emerald-700 dark:bg-emerald-500/15 dark:text-emerald-300',
  Stabilize: 'bg-violet-50 text-violet-700 dark:bg-violet-500/15 dark:text-violet-300',
};

const PHASE_ORDER: Record<ProjectActionItemPhaseCode, number> = {
  Initiate: 0,
  Design: 1,
  Develop: 2,
  Deploy: 3,
  Stabilize: 4,
};

export function sortByPhase<T extends { phaseCode?: string | null }>(items: T[]): T[] {
  return [...items].sort((a, b) => {
    const orderA = PHASE_ORDER[(a.phaseCode ?? 'Design') as ProjectActionItemPhaseCode] ?? 1;
    const orderB = PHASE_ORDER[(b.phaseCode ?? 'Design') as ProjectActionItemPhaseCode] ?? 1;
    return orderA - orderB;
  });
}

function PhaseBadge({ phaseCode }: { phaseCode: string }) {
  const code = (phaseCode in PHASE_ICON ? phaseCode : 'Design') as ProjectActionItemPhaseCode;
  const Icon = PHASE_ICON[code];
  return (
    <span className={clsx('inline-flex items-center gap-1 rounded-full px-2 py-0.5 text-[11px] font-semibold', PHASE_BADGE_CLASS[code])}>
      <Icon className="h-3 w-3" />
      {code}
    </span>
  );
}

function CapabilityBadge() {
  return (
    <span className="inline-flex items-center gap-1 rounded-full bg-violet-50 px-2 py-0.5 text-[11px] font-semibold text-violet-700 dark:bg-violet-500/15 dark:text-violet-300">
      <GraduationCap className="h-3 w-3" />
      Capability
    </span>
  );
}

/** One card per Project Plan milestone — the entry point into "execute the
 * plan" before any capability can be created for it. */
export function MilestoneCard({
  milestone,
  isSelected,
  onSelect,
}: {
  milestone: ProjectMilestoneDto;
  isSelected: boolean;
  onSelect: () => void;
}) {
  const steps = sortByPhase(milestone.actionItems);
  const completedCount = steps.filter((a) => a.statusCode === 'Completed').length;
  const hasCapabilityStep = steps.some((a) => a.isCapabilityEnablement);
  const capabilityStepLinked = steps.find((a) => a.isCapabilityEnablement)?.linkedCapabilityId;
  const publishedStep = steps.find((a) => a.phaseCode === 'Deploy' && a.statusCode === 'Completed');
  const processDocumentId = publishedStep?.relatedScopeTypeCode === 'PROCESS' || publishedStep?.relatedScopeTypeCode === 'POLICY'
    ? publishedStep.relatedScopeReferenceId
    : null;
  const studioStatusQuery = useQuery({
    queryKey: ['process-studio-course-status', processDocumentId],
    queryFn: () => getProcessStudioCourseStatus(processDocumentId!),
    enabled: Boolean(processDocumentId),
  });
  const isPublishedToStudio = Boolean(studioStatusQuery.data?.studioDocumentId && studioStatusQuery.data.isComplete);
  return (
    <button
      type="button"
      onClick={onSelect}
      className={clsx(
        'rounded-2xl border p-5 text-left transition',
        isSelected
          ? 'border-indigo-400 bg-indigo-50/60 shadow-sm dark:bg-indigo-500/10'
          : 'border-slate-200 bg-white hover:border-slate-300 dark:border-white/10 dark:bg-white/5',
      )}
    >
      <div className="flex items-start justify-between gap-3">
        <div>
          <p className="text-xs font-semibold uppercase tracking-wider text-indigo-500">Project Plan milestone</p>
          <h3 className="mt-1 text-lg font-semibold text-slate-900 dark:text-white">{milestone.name}</h3>
        </div>
        {hasCapabilityStep && (
          capabilityStepLinked ? <CapabilityBadge /> : isPublishedToStudio ? (
            <span className="rounded-full bg-emerald-50 px-2 py-0.5 text-[11px] font-semibold text-emerald-700 dark:bg-emerald-500/15 dark:text-emerald-300">
              Published to EngramsIQ
            </span>
          ) : (
            <span className="rounded-full bg-amber-50 px-2 py-0.5 text-[11px] font-semibold text-amber-700 dark:bg-amber-500/15 dark:text-amber-300">Capability pending</span>
          )
        )}
      </div>
      <div className="mt-4 flex flex-wrap gap-2 text-xs font-medium">
        <span className="rounded-full bg-slate-100 px-2.5 py-1 text-slate-600 dark:bg-white/10 dark:text-white/60">
          {completedCount}/{steps.length} actions completed
        </span>
        {isPublishedToStudio ? (
          <span className="rounded-full bg-indigo-50 px-2.5 py-1 text-indigo-700 dark:bg-indigo-500/15 dark:text-indigo-300">
            {studioStatusQuery.data?.totalEngrams ?? 0} Engrams published
          </span>
        ) : null}
      </div>
    </button>
  );
}

/** The step-by-step wizard for a single milestone's action items: each step is
 * locked until the previous one is marked Completed, and once the
 * capability-enabling (Deploy) step unlocks, it offers a direct path into
 * creating that Capability — never automatic, always a deliberate click. */
export function MilestoneWizard({
  milestone,
  onOpenStep,
  onCreateCapability,
}: {
  milestone: ProjectMilestoneDto;
  onOpenStep: (action: ProjectActionItemDto) => void;
  onCreateCapability: (action: ProjectActionItemDto) => void;
}) {
  const steps = sortByPhase(milestone.actionItems);
  return (
    <div className="space-y-3">
      <p className="text-xs text-slate-400 dark:text-white/40">
        Steps unlock one at a time: open and record the real-world evidence for each step before the next one opens.
      </p>
      {steps.map((a, index) => {
        const isLocked = steps.slice(0, index).some((prior) => prior.statusCode !== 'Completed');
        const canCreateCapability = a.isCapabilityEnablement && !a.linkedCapabilityId && !isLocked && a.relatedTargetBehaviorId;
        return (
          <div
            key={a.projectActionItemId}
            className={clsx(
              'rounded-xl border p-4',
              isLocked
                ? 'border-dashed border-slate-200 bg-slate-50/60 opacity-60 dark:border-white/10 dark:bg-white/[0.02]'
                : 'border-slate-200 dark:border-white/10',
            )}
          >
            <div className="flex flex-wrap items-center gap-1.5">
              <span className="inline-flex h-5 w-5 items-center justify-center rounded-full bg-slate-100 text-[11px] font-semibold text-slate-500 dark:bg-white/10 dark:text-white/50">
                {index + 1}
              </span>
              <PhaseBadge phaseCode={a.phaseCode} />
              {a.isCapabilityEnablement && <CapabilityBadge />}
              <span className={clsx('rounded-full px-2 py-0.5 text-[11px] font-semibold', STATUS_BADGE_CLASS[a.statusCode])}>
                {a.statusCode}
              </span>
              {isLocked && (
                <span className="inline-flex items-center gap-1 rounded-full bg-slate-100 px-2 py-0.5 text-[11px] font-semibold text-slate-500 dark:bg-white/10 dark:text-white/50">
                  <Lock className="h-3 w-3" />
                  Locked until step {index} is Completed
                </span>
              )}
            </div>
            <p className="mt-2 text-sm font-medium text-slate-900 dark:text-white">{a.actionStatement}</p>
            {(a.ownerPersonName || a.ownerRoleCode) && (
              <p className="mt-0.5 text-xs text-slate-400 dark:text-white/40">Owner: {a.ownerPersonName ?? a.ownerRoleCode}</p>
            )}
            {a.executionNotes && (
              <p className="mt-1 text-xs text-slate-500 dark:text-white/50">
                <span className="font-semibold">What was done:</span> {a.executionNotes}
              </p>
            )}
            <div className="mt-3 flex flex-wrap gap-2">
              {!isLocked && (
                <button
                  type="button"
                  onClick={() => onOpenStep(a)}
                  className="inline-flex items-center gap-1.5 rounded-full bg-indigo-50 px-3 py-1.5 text-xs font-semibold text-indigo-700 hover:bg-indigo-100 dark:bg-indigo-500/15 dark:text-indigo-300"
                >
                  {a.statusCode === 'Completed' ? <CheckCircle2 className="h-3.5 w-3.5" /> : <Search className="h-3.5 w-3.5" />}
                  {a.statusCode === 'Completed' ? 'View execution details' : 'Open this step'}
                </button>
              )}
              {canCreateCapability && (
                <button
                  type="button"
                  onClick={() => onCreateCapability(a)}
                  className="inline-flex items-center gap-1.5 rounded-full bg-cyan-50 px-3 py-1.5 text-xs font-semibold text-cyan-700 hover:bg-cyan-100 dark:bg-cyan-500/15 dark:text-cyan-300"
                >
                  <GraduationCap className="h-3.5 w-3.5" />
                  Create the capability this step enables
                </button>
              )}
            </div>
          </div>
        );
      })}
    </div>
  );
}
