import { useEffect, useMemo, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useNavigate, useParams } from 'react-router';
import {
  AlertTriangle,
  ArrowLeft,
  Building2,
  CalendarRange,
  CheckCircle2,
  ChevronRight,
  Compass,
  Cpu,
  FileText,
  Flag,
  GraduationCap,
  Hammer,
  ListChecks,
  Lock,
  Pencil,
  Plus,
  Rocket,
  Search,
  ShieldCheck,
  Trash2,
  User,
  Wand2,
  ExternalLink,
} from 'lucide-react';
import { clsx } from 'clsx';
import { useAuth } from '@/auth/AuthContext';
import { getTransformationInitiativeById } from '@/api/transformationInitiativesApi';
import { getTenantPeople } from '@/api/orgStructureApi';
import { listChangeImpacts, listTargetBehaviors } from '@/api/changeScopeBehaviorApi';
import {
  createProjectActionItem,
  createProjectMilestone,
  deleteProjectActionItem,
  deleteProjectMilestone,
  getProjectPlan,
  saveProjectPlanHeader,
  suggestProjectPlan,
  updateProjectActionItem,
  updateProjectMilestone,
  type ProjectActionItemDto,
  type ProjectActionItemSourceTypeCode,
  type ProjectActionItemStatusCode,
  type ProjectDeliveryApproachCode,
  type ProjectMilestoneDto,
  type ProjectPlanningAgentSuggestionsDto,
  type SaveProjectActionItemRequest,
  type SaveProjectMilestoneRequest,
} from '@/api/projectPlanApi';

const inputClass =
  'mt-1 w-full rounded-lg border border-slate-200 bg-white px-3 py-2 text-sm text-slate-900 outline-none focus:border-brand-500 dark:border-white/10 dark:bg-white/5 dark:text-white';
const labelClass = 'block text-xs font-medium text-slate-500 dark:text-white/50';

const DELIVERY_APPROACHES: { code: ProjectDeliveryApproachCode; label: string; hint: string }[] = [
  { code: 'Sequential', label: 'Sequential', hint: 'Traditional waterfall approach — phases run one after another.' },
  { code: 'Iterative', label: 'Iterative', hint: 'Delivered in successive releases, each adding capability.' },
  { code: 'Hybrid', label: 'Hybrid', hint: 'Design up front, then iterative releases toward go-live.' },
];

const STATUS_OPTIONS: ProjectActionItemStatusCode[] = ['Draft', 'Open', 'InProgress', 'Completed'];

/** Small styled confirmation modal (replaces the native browser window.confirm, which cannot be
 * styled and looks out of place next to the rest of the UI). */
function ConfirmDialog({ message, onConfirm, onCancel }: { message: string; onConfirm: () => void; onCancel: () => void }) {
  return (
    <div className="fixed inset-0 z-50 flex items-center justify-center bg-slate-900/40 p-4">
      <div className="w-full max-w-sm rounded-2xl border border-slate-200 bg-white p-5 shadow-xl dark:border-white/10 dark:bg-slate-900">
        <p className="whitespace-pre-line text-sm text-slate-700 dark:text-white/70">{message}</p>
        <div className="mt-4 flex justify-end gap-2">
          <button
            type="button"
            onClick={onCancel}
            className="rounded-lg border border-slate-200 px-3 py-1.5 text-xs font-semibold text-slate-600 hover:bg-slate-50 dark:border-white/10 dark:text-white/60 dark:hover:bg-white/10"
          >
            Cancel
          </button>
          <button
            type="button"
            onClick={onConfirm}
            className="rounded-lg bg-rose-600 px-3 py-1.5 text-xs font-semibold text-white hover:bg-rose-500"
          >
            Delete
          </button>
        </div>
      </div>
    </div>
  );
}

const STATUS_BADGE_CLASS: Record<ProjectActionItemStatusCode, string> = {
  Draft: 'bg-slate-100 text-slate-600 dark:bg-white/10 dark:text-white/60',
  Open: 'bg-sky-50 text-sky-700 dark:bg-sky-500/15 dark:text-sky-300',
  InProgress: 'bg-amber-50 text-amber-700 dark:bg-amber-500/15 dark:text-amber-300',
  Completed: 'bg-emerald-50 text-emerald-700 dark:bg-emerald-500/15 dark:text-emerald-300',
};

/** Highlights the action item that documents a change and publishes it as
 * training content in EngramsIQ Studio, so capability-generating tasks stand
 * out from the other operational steps. */
function CapabilityBadge({ className }: { className?: string }) {
  return (
    <span
      className={clsx(
        'inline-flex items-center gap-1 rounded-full bg-violet-50 px-2 py-0.5 text-[11px] font-semibold text-violet-700 dark:bg-violet-500/15 dark:text-violet-300',
        className,
      )}
    >
      <GraduationCap className="h-3 w-3" />
      Capability
    </span>
  );
}

function CapabilityLink({
  capabilityId,
  capabilityName,
  user,
}: {
  capabilityId: string | null;
  capabilityName: string | null;
  user: { oid: string; tid: string; email: string } | null;
}) {
  if (!capabilityId || !capabilityName) return null;
  const studioPath = `/capabilities/${capabilityId}`;
  const href = user
    ? `http://localhost:7071/api/humanos/studio-launch?oid=${encodeURIComponent(user.oid)}&tid=${encodeURIComponent(user.tid)}&email=${encodeURIComponent(user.email)}&returnTo=${encodeURIComponent(studioPath)}`
    : `http://localhost:3010${studioPath}`;
  return (
    <a
      href={href}
      target="_blank"
      rel="noreferrer"
      className="inline-flex items-center gap-1 text-[11px] font-semibold text-violet-600 hover:text-violet-700 dark:text-violet-300"
    >
      <ExternalLink className="h-3 w-3" />
      Open {capabilityName}
    </a>
  );
}

const SCOPE_BADGE_ICON: Record<string, typeof User> = {
  ROLE: User,
  DEPARTMENT: Building2,
  PROCESS: FileText,
  POLICY: ShieldCheck,
  TECHNOLOGY: Cpu,
};

const SCOPE_BADGE_CLASS: Record<string, string> = {
  ROLE: 'bg-blue-50 text-blue-700 dark:bg-blue-500/15 dark:text-blue-300',
  DEPARTMENT: 'bg-slate-100 text-slate-500 dark:bg-white/10 dark:text-white/40',
  PROCESS: 'bg-teal-50 text-teal-700 dark:bg-teal-500/15 dark:text-teal-300',
  POLICY: 'bg-indigo-50 text-indigo-700 dark:bg-indigo-500/15 dark:text-indigo-300',
  TECHNOLOGY: 'bg-orange-50 text-orange-700 dark:bg-orange-500/15 dark:text-orange-300',
};

const SCOPE_TYPE_LABEL: Record<string, string> = {
  ROLE: 'Role',
  DEPARTMENT: 'Department',
  PROCESS: 'Process',
  POLICY: 'Policy',
  TECHNOLOGY: 'Technology',
};

/** Highlights a real, already-registered Role or Department from HumanOS'
 * catalogs that this milestone affects — resolved server-side from the
 * Change Scope's catalog reference, never a fabricated name, so reviewers can
 * see at a glance exactly which organizational roles are impacted. */
function ScopeReferenceBadge({ scopeTypeCode, name }: { scopeTypeCode: string; name: string }) {
  const Icon = SCOPE_BADGE_ICON[scopeTypeCode] ?? User;
  const label = SCOPE_TYPE_LABEL[scopeTypeCode];
  return (
    <span
      className={clsx(
        'inline-flex items-center gap-1 rounded-full px-2 py-0.5 text-[11px] font-semibold',
        SCOPE_BADGE_CLASS[scopeTypeCode] ?? 'bg-slate-100 text-slate-600 dark:bg-white/10 dark:text-white/60',
      )}
    >
      <Icon className="h-3 w-3" />
      {label ? `${label}: ` : ''}
      {name}
    </span>
  );
}

/** Order in which impacted items naturally cascade through a change:
 * a Process or Policy changes first, which drives the Technology/App that
 * supports it, which in turn requires the affected Role/Department to build
 * new Capability. Used to render the "what changes → what's affected" path. */
const SCOPE_CHAIN_ORDER: Record<string, number> = {
  PROCESS: 0,
  POLICY: 0,
  TECHNOLOGY: 1,
  ROLE: 2,
  DEPARTMENT: 2,
};

/** Shows the end-to-end change path for a milestone as a left-to-right chain:
 * Process/Policy → Technology → Role/Department → Capability — so reviewers
 * can see at a glance how a change cascades from "what changes" to "who has
 * to learn what", instead of a flat, unordered list of badges. */
function ImpactPathChain({
  scopeReferences,
  hasCapabilityStep,
}: {
  scopeReferences: { relatedScopeTypeCode: string; relatedScopeReferenceName: string }[];
  hasCapabilityStep: boolean;
}) {
  const ordered = [...scopeReferences].sort(
    (a, b) => (SCOPE_CHAIN_ORDER[a.relatedScopeTypeCode] ?? 1) - (SCOPE_CHAIN_ORDER[b.relatedScopeTypeCode] ?? 1),
  );
  // A Department alone is just an org unit, not a person doing a job — Change
  // Management is only complete once a specific Role is identified.
  const hasRoleImpact = ordered.some((a) => a.relatedScopeTypeCode === 'ROLE');
  if (ordered.length === 0 && !hasCapabilityStep) return null;
  return (
    <div className="flex flex-wrap items-center gap-1">
      {ordered.map((a, i) => (
        <span key={`${a.relatedScopeTypeCode}:${a.relatedScopeReferenceName}`} className="flex items-center gap-1">
          {i > 0 && <ChevronRight className="h-3 w-3 shrink-0 text-slate-300 dark:text-white/20" />}
          <ScopeReferenceBadge scopeTypeCode={a.relatedScopeTypeCode} name={a.relatedScopeReferenceName} />
        </span>
      ))}
      {hasCapabilityStep && (
        <span className="flex items-center gap-1">
          {ordered.length > 0 && <ChevronRight className="h-3 w-3 shrink-0 text-slate-300 dark:text-white/20" />}
          <CapabilityBadge />
        </span>
      )}
      {!hasRoleImpact && (
        <span
          className="inline-flex items-center gap-1 rounded-full bg-rose-50 px-2 py-0.5 text-[11px] font-semibold text-rose-700 dark:bg-rose-500/15 dark:text-rose-300"
          title="Change Management is incomplete without an impacted Role — a Department alone doesn't say who is affected."
        >
          <AlertTriangle className="h-3 w-3" />
          No role identified
        </span>
      )}
    </div>
  );
}

type ProjectActionItemPhaseCodeLocal = 'Initiate' | 'Design' | 'Develop' | 'Deploy' | 'Stabilize';

const PHASE_ICON: Record<ProjectActionItemPhaseCodeLocal, typeof Search> = {
  Initiate: Search,
  Design: Compass,
  Develop: Hammer,
  Deploy: Rocket,
  Stabilize: CheckCircle2,
};

const PHASE_BADGE_CLASS: Record<ProjectActionItemPhaseCodeLocal, string> = {
  Initiate: 'bg-slate-100 text-slate-600 dark:bg-white/10 dark:text-white/60',
  Design: 'bg-sky-50 text-sky-700 dark:bg-sky-500/15 dark:text-sky-300',
  Develop: 'bg-amber-50 text-amber-700 dark:bg-amber-500/15 dark:text-amber-300',
  Deploy: 'bg-emerald-50 text-emerald-700 dark:bg-emerald-500/15 dark:text-emerald-300',
  Stabilize: 'bg-violet-50 text-violet-700 dark:bg-violet-500/15 dark:text-violet-300',
};

const PHASE_ORDER: Record<ProjectActionItemPhaseCodeLocal, number> = {
  Initiate: 0,
  Design: 1,
  Develop: 2,
  Deploy: 3,
  Stabilize: 4,
};

/** Sorts action items so the Project Plan always reads as a real change journey:
 * Initiate → Design → Develop → Deploy → Stabilize, with Stabilize always last. */
function sortByPhase<T extends { phaseCode?: string | null }>(items: T[]): T[] {
  return [...items].sort((a, b) => {
    const orderA = PHASE_ORDER[(a.phaseCode ?? 'Design') as ProjectActionItemPhaseCodeLocal] ?? 1;
    const orderB = PHASE_ORDER[(b.phaseCode ?? 'Design') as ProjectActionItemPhaseCodeLocal] ?? 1;
    return orderA - orderB;
  });
}

function canDeleteMilestone(milestone: ProjectMilestoneDto): boolean {
  return milestone.artifacts.length === 0 && milestone.actionItems.every((action) =>
    action.statusCode === 'Draft'
    && !action.executionNotes
    && !action.executedAtUtc
    && !action.approvedAtUtc
    && !action.linkedCapabilityId);
}

/** Shows which adoption-lifecycle phase (Initiate → Design → Develop → Deploy →
 * Stabilize) this task belongs to, so the Project Plan reads as a real change
 * journey and not just a flat task list. */
function PhaseBadge({ phaseCode, className }: { phaseCode: string; className?: string }) {
  const code = (phaseCode in PHASE_ICON ? phaseCode : 'Design') as ProjectActionItemPhaseCodeLocal;
  const Icon = PHASE_ICON[code];
  return (
    <span
      className={clsx(
        'inline-flex items-center gap-1 rounded-full px-2 py-0.5 text-[11px] font-semibold',
        PHASE_BADGE_CLASS[code],
        className,
      )}
    >
      <Icon className="h-3 w-3" />
      {code}
    </span>
  );
}

interface MilestoneForm {
  name: string;
  targetDate: string;
  ownerPersonId: string;
  isGoLive: boolean;
  whatWillBeDelivered: string;
  whoWillBeImpacted: string;
}

const emptyMilestoneForm: MilestoneForm = {
  name: '',
  targetDate: '',
  ownerPersonId: '',
  isGoLive: false,
  whatWillBeDelivered: '',
  whoWillBeImpacted: '',
};

interface ActionItemForm {
  sourceTypeCode: ProjectActionItemSourceTypeCode;
  relatedTargetBehaviorId: string;
  relatedChangeImpactId: string;
  actionStatement: string;
  ownerPersonId: string;
  expectedResult: string;
  statusCode: ProjectActionItemStatusCode;
}

const emptyActionItemForm: ActionItemForm = {
  sourceTypeCode: 'BehaviorReadiness',
  relatedTargetBehaviorId: '',
  relatedChangeImpactId: '',
  actionStatement: '',
  ownerPersonId: '',
  expectedResult: '',
  statusCode: 'Draft',
};

export function ProjectPlanPage() {
  const { i18n } = useTranslation();
  const { user } = useAuth();
  const navigate = useNavigate();
  const { initiativeId } = useParams<{ initiativeId: string }>();
  const queryClient = useQueryClient();

  const [view, setView] = useState<'timeline' | 'organization' | 'actions'>('timeline');
  const [selectedMilestoneId, setSelectedMilestoneId] = useState<string | null>(null);
  const [isAddingMilestone, setIsAddingMilestone] = useState(false);
  const [milestoneForm, setMilestoneForm] = useState<MilestoneForm>(emptyMilestoneForm);
  const [isAddingAction, setIsAddingAction] = useState(false);
  const [editingActionId, setEditingActionId] = useState<string | null>(null);
  const [actionForm, setActionForm] = useState<ActionItemForm>(emptyActionItemForm);
  const [error, setError] = useState<string | null>(null);

  const [headerDeliveryApproach, setHeaderDeliveryApproach] = useState<ProjectDeliveryApproachCode | ''>('');
  const [headerOwnerPersonId, setHeaderOwnerPersonId] = useState('');
  const [headerProjectStartDate, setHeaderProjectStartDate] = useState('');
  const [headerTargetCompletionDate, setHeaderTargetCompletionDate] = useState('');
  const [headerPrimaryGoLiveDate, setHeaderPrimaryGoLiveDate] = useState('');

  const [suggestions, setSuggestions] = useState<ProjectPlanningAgentSuggestionsDto | null>(null);
  const [suggestionsError, setSuggestionsError] = useState<string | null>(null);
  const [isAcceptingAllSuggestions, setIsAcceptingAllSuggestions] = useState(false);
  const [isDeletingAllMilestones, setIsDeletingAllMilestones] = useState(false);
  const [confirmDialog, setConfirmDialog] = useState<{ message: string; onConfirm: () => void } | null>(null);

  const [actionFilterMilestoneId, setActionFilterMilestoneId] = useState('');
  const [actionFilterOwnerPersonId, setActionFilterOwnerPersonId] = useState('');
  const [actionFilterStatus, setActionFilterStatus] = useState('');
  const [actionFilterSourceType, setActionFilterSourceType] = useState('');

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

  const peopleQuery = useQuery({
    queryKey: ['tenant-people', user?.tenantId],
    queryFn: () => getTenantPeople(user!.tenantId),
    enabled: Boolean(user?.tenantId),
  });

  const impactsQuery = useQuery({
    queryKey: ['change-impacts', initiativeId],
    queryFn: () => listChangeImpacts(initiativeId!),
    enabled: Boolean(initiativeId),
  });

  const behaviorsQuery = useQuery({
    queryKey: ['target-behaviors', initiativeId],
    queryFn: () => listTargetBehaviors(initiativeId!),
    enabled: Boolean(initiativeId),
  });

  useEffect(() => {
    const plan = planQuery.data;
    if (plan) {
      setHeaderDeliveryApproach(plan.deliveryApproachCode ?? '');
      setHeaderOwnerPersonId(plan.projectOwnerPersonId ?? '');
      setHeaderProjectStartDate(plan.projectStartDate ?? '');
      setHeaderTargetCompletionDate(plan.targetCompletionDate ?? '');
      setHeaderPrimaryGoLiveDate(plan.primaryGoLiveDate ?? '');
    }
  }, [planQuery.data]);

  const people = peopleQuery.data ?? [];
  const milestones = useMemo(
    () => [...(planQuery.data?.milestones ?? [])].sort((a, b) => a.sequenceOrder - b.sequenceOrder),
    [planQuery.data],
  );
  const selectedMilestone = milestones.find((m) => m.projectMilestoneId === selectedMilestoneId) ?? null;

  const allActionItems = useMemo(
    () =>
      milestones.flatMap((m) =>
        sortByPhase(m.actionItems).map((a) => ({ ...a, milestoneName: m.name, milestoneId: m.projectMilestoneId })),
      ),
    [milestones],
  );

  const filteredActionItems = allActionItems.filter((a) => {
    if (actionFilterMilestoneId && a.milestoneId !== actionFilterMilestoneId) return false;
    if (actionFilterOwnerPersonId && a.ownerPersonId !== actionFilterOwnerPersonId) return false;
    if (actionFilterStatus && a.statusCode !== actionFilterStatus) return false;
    if (actionFilterSourceType && a.sourceTypeCode !== actionFilterSourceType) return false;
    return true;
  });

  const invalidatePlan = () => queryClient.invalidateQueries({ queryKey: ['project-plan', initiativeId] });

  const saveHeaderMutation = useMutation({
    mutationFn: () =>
      saveProjectPlanHeader(initiativeId!, {
        deliveryApproachCode: headerDeliveryApproach || null,
        projectOwnerPersonId: headerOwnerPersonId || null,
        projectStartDate: headerProjectStartDate || null,
        targetCompletionDate: headerTargetCompletionDate || null,
        primaryGoLiveDate: headerPrimaryGoLiveDate || null,
      }),
    onSuccess: invalidatePlan,
    onError: (err: any) => setError(err?.response?.data?.message ?? err.message),
  });

  const createMilestoneMutation = useMutation({
    mutationFn: (body: SaveProjectMilestoneRequest) => createProjectMilestone(initiativeId!, body),
    onSuccess: (created) => {
      invalidatePlan();
      resetMilestoneForm();
      setSelectedMilestoneId(created.projectMilestoneId);
    },
    onError: (err: any) => setError(err?.response?.data?.message ?? err.message),
  });

  const updateMilestoneMutation = useMutation({
    mutationFn: ({ id, body }: { id: string; body: SaveProjectMilestoneRequest }) => updateProjectMilestone(id, body),
    onSuccess: () => {
      invalidatePlan();
      resetMilestoneForm();
    },
    onError: (err: any) => setError(err?.response?.data?.message ?? err.message),
  });

  const deleteMilestoneMutation = useMutation({
    mutationFn: (id: string) => deleteProjectMilestone(id),
    onSuccess: () => {
      invalidatePlan();
      setSelectedMilestoneId(null);
    },
  });

  const createActionMutation = useMutation({
    mutationFn: (body: SaveProjectActionItemRequest) => createProjectActionItem(body),
    onSuccess: () => {
      invalidatePlan();
      resetActionForm();
    },
    onError: (err: any) => setError(err?.response?.data?.message ?? err.message),
  });

  const updateActionMutation = useMutation({
    mutationFn: ({ id, body }: { id: string; body: SaveProjectActionItemRequest }) => updateProjectActionItem(id, body),
    onSuccess: () => {
      invalidatePlan();
      resetActionForm();
    },
    onError: (err: any) => setError(err?.response?.data?.message ?? err.message),
  });

  const deleteActionMutation = useMutation({
    mutationFn: (id: string) => deleteProjectActionItem(id),
    onSuccess: () => invalidatePlan(),
  });

  const suggestMutation = useMutation({
    mutationFn: () => suggestProjectPlan(initiativeId!, i18n.language),
    onSuccess: (data) => {
      setSuggestions(data);
      setSuggestionsError(null);
      if (data.suggestedDeliveryApproachCode && !headerDeliveryApproach) {
        setHeaderDeliveryApproach(data.suggestedDeliveryApproachCode);
      }
      // Auto-accept every suggested milestone as soon as the agent responds, so the
      // user doesn't have to click "Accept all" manually. The buttons stay as a
      // fallback for any milestones left behind by a partial failure.
      if (data.milestones.length > 0) {
        void acceptMilestoneList(data.milestones);
      }
    },
    onError: (err: any) => {
      setSuggestions(null);
      setSuggestionsError(err?.response?.data?.message ?? err.message);
    },
  });

  function resetMilestoneForm() {
    setIsAddingMilestone(false);
    setMilestoneForm(emptyMilestoneForm);
  }

  function resetActionForm() {
    setIsAddingAction(false);
    setEditingActionId(null);
    setActionForm(emptyActionItemForm);
  }

  function startEditMilestone(m: ProjectMilestoneDto) {
    setSelectedMilestoneId(m.projectMilestoneId);
    setIsAddingMilestone(true);
    setMilestoneForm({
      name: m.name,
      targetDate: m.targetDate ?? '',
      ownerPersonId: m.ownerPersonId ?? '',
      isGoLive: m.isGoLive,
      whatWillBeDelivered: m.whatWillBeDelivered ?? '',
      whoWillBeImpacted: m.whoWillBeImpacted ?? '',
    });
  }

  function startAddMilestone() {
    setIsAddingMilestone(true);
    setMilestoneForm({ ...emptyMilestoneForm });
  }

  function handleSaveMilestone() {
    setError(null);
    if (!milestoneForm.name.trim()) {
      setError('Milestone name is required.');
      return;
    }
    const body: SaveProjectMilestoneRequest = {
      name: milestoneForm.name.trim(),
      sequenceOrder: selectedMilestone?.sequenceOrder ?? milestones.length,
      targetDate: milestoneForm.targetDate || null,
      ownerPersonId: milestoneForm.ownerPersonId || null,
      isGoLive: milestoneForm.isGoLive,
      whatWillBeDelivered: milestoneForm.whatWillBeDelivered.trim() || null,
      whoWillBeImpacted: milestoneForm.whoWillBeImpacted.trim() || null,
    };
    if (selectedMilestone && isAddingMilestone) {
      updateMilestoneMutation.mutate({ id: selectedMilestone.projectMilestoneId, body });
    } else {
      createMilestoneMutation.mutate(body);
    }
  }

  function startAddAction() {
    setIsAddingAction(true);
    setEditingActionId(null);
    setActionForm(emptyActionItemForm);
  }

  function startEditAction(a: ProjectActionItemDto) {
    setIsAddingAction(true);
    setEditingActionId(a.projectActionItemId);
    setActionForm({
      sourceTypeCode: a.sourceTypeCode,
      relatedTargetBehaviorId: a.relatedTargetBehaviorId ?? '',
      relatedChangeImpactId: a.relatedChangeImpactId ?? '',
      actionStatement: a.actionStatement,
      ownerPersonId: a.ownerPersonId ?? '',
      expectedResult: a.expectedResult ?? '',
      statusCode: a.statusCode,
    });
  }

  function handleSaveAction() {
    setError(null);
    if (!selectedMilestone) return;
    if (!actionForm.actionStatement.trim()) {
      setError('Action statement is required.');
      return;
    }
    if (actionForm.sourceTypeCode === 'BehaviorReadiness' && !actionForm.relatedTargetBehaviorId) {
      setError('Select the target behavior this action supports.');
      return;
    }
    if (actionForm.sourceTypeCode === 'ImpactRemediation' && !actionForm.relatedChangeImpactId) {
      setError('Select the change impact this action remediates.');
      return;
    }
    const body: SaveProjectActionItemRequest = {
      milestoneId: selectedMilestone.projectMilestoneId,
      sourceTypeCode: actionForm.sourceTypeCode,
      relatedTargetBehaviorId: actionForm.sourceTypeCode === 'BehaviorReadiness' ? actionForm.relatedTargetBehaviorId : null,
      relatedChangeImpactId: actionForm.sourceTypeCode === 'ImpactRemediation' ? actionForm.relatedChangeImpactId : null,
      actionStatement: actionForm.actionStatement.trim(),
      ownerPersonId: actionForm.ownerPersonId || null,
      expectedResult: actionForm.expectedResult.trim() || null,
      statusCode: actionForm.statusCode,
    };
    if (editingActionId) {
      updateActionMutation.mutate({ id: editingActionId, body });
    } else {
      createActionMutation.mutate(body);
    }
  }

  async function createMilestoneFromSuggestion(
    proposed: ProjectPlanningAgentSuggestionsDto['milestones'][number],
  ) {
    const milestone = await createProjectMilestone(initiativeId!, {
      name: proposed.name,
      sequenceOrder: proposed.sequenceOrder,
      targetDate: proposed.targetDate,
      ownerPersonId: proposed.ownerPersonId,
      isGoLive: proposed.isGoLive,
      whatWillBeDelivered: proposed.whatWillBeDelivered,
      whoWillBeImpacted: proposed.whoWillBeImpacted,
    });
    for (const action of proposed.actionItems) {
      await createProjectActionItem({
        milestoneId: milestone.projectMilestoneId,
        sourceTypeCode: action.sourceTypeCode,
        relatedTargetBehaviorId: action.relatedTargetBehaviorId,
        relatedChangeImpactId: action.relatedChangeImpactId,
        actionStatement: action.actionStatement,
        ownerPersonId: action.ownerPersonId,
        ownerRoleCode: action.ownerRoleCode,
        expectedResult: action.expectedResult,
        isCapabilityEnablement: action.isCapabilityEnablement,
        phaseCode: action.phaseCode,
        statusCode: 'Draft',
      });
    }
  }

  function acceptProposedMilestone(index: number) {
    const proposed = suggestions?.milestones[index];
    if (!proposed) return;
    createMilestoneFromSuggestion(proposed)
      .then(() => {
        invalidatePlan();
        setSuggestions((prev) =>
          prev ? { ...prev, milestones: prev.milestones.filter((_, i) => i !== index) } : prev,
        );
      })
      .catch((err: any) => setError(err?.response?.data?.message ?? err.message));
  }

  function dismissProposedMilestone(index: number) {
    setSuggestions((prev) => (prev ? { ...prev, milestones: prev.milestones.filter((_, i) => i !== index) } : prev));
  }

  async function acceptMilestoneList(proposedMilestones: ProjectPlanningAgentSuggestionsDto['milestones']) {
    if (proposedMilestones.length === 0) return;
    setIsAcceptingAllSuggestions(true);
    setError(null);
    try {
      for (const proposed of proposedMilestones) {
        await createMilestoneFromSuggestion(proposed);
      }
      invalidatePlan();
      setSuggestions((prev) => (prev ? { ...prev, milestones: [] } : prev));
    } catch (err: any) {
      setError(err?.response?.data?.message ?? err.message);
    } finally {
      setIsAcceptingAllSuggestions(false);
    }
  }

  async function acceptAllProposedMilestones() {
    await acceptMilestoneList(suggestions?.milestones ?? []);
  }

  function dismissAllProposedMilestones() {
    setSuggestions((prev) => (prev ? { ...prev, milestones: [] } : prev));
  }

  async function deleteAllMilestones() {
    if (milestones.length === 0) return;
    setIsDeletingAllMilestones(true);
    setError(null);
    try {
      for (const m of milestones) {
        await deleteProjectMilestone(m.projectMilestoneId);
      }
      invalidatePlan();
      setSelectedMilestoneId(null);
    } catch (err: any) {
      setError(err?.response?.data?.message ?? err.message);
    } finally {
      setIsDeletingAllMilestones(false);
    }
  }

  return (
    <div className="mx-auto max-w-6xl space-y-6">
      <button
        type="button"
        onClick={() => navigate(`/enterprise-evolution/initiatives/${initiativeId}`)}
        className="inline-flex items-center gap-1.5 text-xs font-medium text-slate-400 hover:text-slate-600 dark:text-white/40 dark:hover:text-white/70"
      >
        <ArrowLeft className="h-3.5 w-3.5" />
        Back to workspace
      </button>

      <div className="rounded-3xl border border-slate-200 bg-gradient-to-br from-white via-indigo-50/50 to-teal-50/50 p-7 dark:border-white/10 dark:from-white/5 dark:via-indigo-500/5 dark:to-teal-500/5">
        <div className="flex items-center gap-2 text-xs font-semibold uppercase tracking-[0.18em] text-indigo-600 dark:text-indigo-300">
          <CalendarRange className="h-4 w-4" />
          Project Plan
        </div>
        <h1 className="mt-2 text-2xl font-semibold text-slate-900 dark:text-white">
          {initiativeQuery.data?.initiativeName ?? 'Evolution Initiative'}
        </h1>
        {initiativeQuery.data && (
          <div className="mt-2 flex flex-wrap items-center gap-2">
            <span className="rounded-full bg-slate-100 px-2.5 py-1 text-[10px] font-semibold text-slate-600 dark:bg-white/10 dark:text-white/60">
              {initiativeQuery.data.initiativeNumber}
            </span>
            <span className="rounded-full bg-indigo-100 px-2.5 py-1 text-[10px] font-semibold text-indigo-700 dark:bg-indigo-500/15 dark:text-indigo-300">
              {initiativeQuery.data.statusName}
            </span>
            <span className="rounded-full bg-violet-100 px-2.5 py-1 text-[10px] font-semibold text-violet-700 dark:bg-violet-500/15 dark:text-violet-300">
              {initiativeQuery.data.lifecycleStageName}
            </span>
          </div>
        )}
        <p className="mt-2 max-w-3xl text-sm leading-relaxed text-slate-500 dark:text-white/50">
          Define the delivery approach and the milestones that drive change, culture, and adoption activities.
        </p>
      </div>

      {error && (
        <div className="rounded-2xl border border-rose-200 bg-rose-50 p-4 text-sm text-rose-700 dark:border-rose-500/20 dark:bg-rose-500/10 dark:text-rose-300">
          {error}
        </div>
      )}

      {/* Delivery approach + header info */}
      <div className="rounded-2xl border border-slate-200 bg-white p-5 dark:border-white/10 dark:bg-white/5">
        <h2 className="text-sm font-semibold text-slate-900 dark:text-white">Delivery approach</h2>
        <div className="mt-3 grid grid-cols-1 gap-3 sm:grid-cols-3">
          {DELIVERY_APPROACHES.map((approach) => (
            <button
              key={approach.code}
              type="button"
              title={approach.hint}
              onClick={() => setHeaderDeliveryApproach(approach.code)}
              className={clsx(
                'rounded-xl border px-4 py-3 text-left text-sm font-semibold transition',
                headerDeliveryApproach === approach.code
                  ? 'border-indigo-500 bg-indigo-50 text-indigo-700 dark:border-indigo-400 dark:bg-indigo-500/10 dark:text-indigo-300'
                  : 'border-slate-200 text-slate-600 hover:border-indigo-300 dark:border-white/10 dark:text-white/60',
              )}
            >
              {approach.label}
              <span className="mt-1 block text-xs font-normal text-slate-400 dark:text-white/40">{approach.hint}</span>
            </button>
          ))}
        </div>

        <div className="mt-5 grid grid-cols-1 gap-4 sm:grid-cols-2 lg:grid-cols-4">
          <div>
            <label className={labelClass}>Project start date</label>
            <input
              type="date"
              value={headerProjectStartDate}
              onChange={(e) => setHeaderProjectStartDate(e.target.value)}
              className={inputClass}
            />
          </div>
          <div>
            <label className={labelClass}>Target completion date</label>
            <input
              type="date"
              value={headerTargetCompletionDate}
              onChange={(e) => setHeaderTargetCompletionDate(e.target.value)}
              className={inputClass}
            />
          </div>
          <div>
            <label className={labelClass}>Primary go-live date</label>
            <input
              type="date"
              value={headerPrimaryGoLiveDate}
              onChange={(e) => setHeaderPrimaryGoLiveDate(e.target.value)}
              className={inputClass}
            />
          </div>
          <div>
            <label className={labelClass}>Project owner</label>
            <select value={headerOwnerPersonId} onChange={(e) => setHeaderOwnerPersonId(e.target.value)} className={inputClass}>
              <option value="">Select a person…</option>
              {people.map((p) => (
                <option key={p.personId} value={p.personId}>
                  {p.displayName ?? p.email}
                </option>
              ))}
            </select>
          </div>
        </div>
        <div className="mt-4 flex justify-end">
          <button
            type="button"
            disabled={saveHeaderMutation.isPending}
            onClick={() => saveHeaderMutation.mutate()}
            className="inline-flex items-center gap-2 rounded-xl bg-indigo-600 px-4 py-2 text-sm font-semibold text-white hover:bg-indigo-500 disabled:opacity-50"
          >
            Save plan details
          </button>
        </div>
      </div>

      {/* Agent + add milestone actions */}
      <div className="flex flex-wrap gap-2">
        <button
          type="button"
          disabled={suggestMutation.isPending || milestones.length > 0}
          onClick={() => {
            setSuggestionsError(null);
            suggestMutation.mutate();
          }}
          className="inline-flex items-center gap-2 rounded-xl bg-indigo-600 px-4 py-2.5 text-sm font-semibold text-white hover:bg-indigo-500 disabled:opacity-50"
        >
          <Wand2 className="h-4 w-4" />
          {milestones.length > 0 ? 'Plan already generated' : 'Ask Project Planning Agent'}
        </button>
        <button
          type="button"
          onClick={() => {
            setSelectedMilestoneId(null);
            startAddMilestone();
          }}
          className="inline-flex items-center gap-2 rounded-xl border border-dashed border-indigo-300 px-4 py-2.5 text-sm font-semibold text-indigo-600 hover:bg-indigo-50 dark:border-indigo-500/30 dark:text-indigo-300 dark:hover:bg-indigo-500/10"
        >
          <Plus className="h-4 w-4" />
          Add milestone
        </button>
        {milestones.length > 0 && (
          <button
            type="button"
            disabled={isDeletingAllMilestones || milestones.some((milestone) => !canDeleteMilestone(milestone))}
            onClick={() =>
              setConfirmDialog({
                message: `Delete all ${milestones.length} milestone${milestones.length === 1 ? '' : 's'} and their action items? This cannot be undone.`,
                onConfirm: () => {
                  setConfirmDialog(null);
                  void deleteAllMilestones();
                },
              })
            }
            className="inline-flex items-center gap-2 rounded-xl border border-slate-200 px-4 py-2.5 text-sm font-semibold text-slate-500 hover:bg-rose-50 hover:text-rose-600 disabled:opacity-50 dark:border-white/10 dark:text-white/50 dark:hover:bg-rose-500/10 dark:hover:text-rose-300"
          >
            <Trash2 className="h-4 w-4" />
            {isDeletingAllMilestones
              ? 'Deleting all…'
              : milestones.some((milestone) => !canDeleteMilestone(milestone))
                ? 'Protected milestones'
                : 'Delete all milestones'}
          </button>
        )}
        <div className="ml-auto inline-flex rounded-xl border border-slate-200 p-1 text-xs font-semibold dark:border-white/10">
          <button
            type="button"
            onClick={() => setView('timeline')}
            className={clsx(
              'rounded-lg px-3 py-1.5',
              view === 'timeline' ? 'bg-indigo-600 text-white' : 'text-slate-500 dark:text-white/50',
            )}
          >
            Project Timeline
          </button>
          <button
            type="button"
            onClick={() => setView('organization')}
            className={clsx(
              'rounded-lg px-3 py-1.5',
              view === 'organization' ? 'bg-indigo-600 text-white' : 'text-slate-500 dark:text-white/50',
            )}
          >
            Organization
          </button>
          <button
            type="button"
            onClick={() => setView('actions')}
            className={clsx(
              'rounded-lg px-3 py-1.5',
              view === 'actions' ? 'bg-indigo-600 text-white' : 'text-slate-500 dark:text-white/50',
            )}
          >
            Adoption Actions
          </button>
        </div>
      </div>
      {milestones.length > 0 && (
        <p className="rounded-xl border border-slate-200 bg-slate-50 px-3 py-2 text-xs text-slate-500 dark:border-white/10 dark:bg-white/5 dark:text-white/50">
          The agent-generated plan is locked to prevent duplicates. Edit milestones directly, or delete all milestones to generate a new baseline.
        </p>
      )}

      {suggestMutation.isPending && <p className="text-sm text-slate-400 dark:text-white/40">Thinking…</p>}
      {suggestionsError && (
        <div className="rounded-2xl border border-rose-200 bg-rose-50 p-4 text-sm text-rose-700 dark:border-rose-500/20 dark:bg-rose-500/10 dark:text-rose-300">
          {suggestionsError}
        </div>
      )}

      {suggestions !== null && !suggestMutation.isPending && (
        <div className="space-y-3">
          <div className="flex flex-wrap items-center justify-between gap-2">
            <div>
              <h2 className="text-sm font-semibold text-slate-900 dark:text-white">Suggested milestones</h2>
              {suggestions.suggestedDeliveryApproachCode && (
                <p className="text-xs text-slate-400 dark:text-white/40">
                  Suggested delivery approach:{' '}
                  <span className="font-semibold">{suggestions.suggestedDeliveryApproachCode}</span>
                </p>
              )}
            </div>
            {suggestions.milestones.length > 0 && (
              <div className="flex gap-2">
                <button
                  type="button"
                  disabled={isAcceptingAllSuggestions}
                  onClick={acceptAllProposedMilestones}
                  className="inline-flex items-center gap-1.5 rounded-lg bg-indigo-600 px-3 py-1.5 text-xs font-semibold text-white hover:bg-indigo-500 disabled:opacity-50"
                >
                  <CheckCircle2 className="h-3.5 w-3.5" />
                  {isAcceptingAllSuggestions ? 'Adding all…' : 'Accept all'}
                </button>
                <button
                  type="button"
                  disabled={isAcceptingAllSuggestions}
                  onClick={dismissAllProposedMilestones}
                  className="inline-flex items-center gap-1.5 rounded-lg border border-slate-200 px-3 py-1.5 text-xs font-semibold text-slate-500 hover:bg-slate-100 disabled:opacity-50 dark:border-white/10 dark:text-white/50 dark:hover:bg-white/10"
                >
                  <Trash2 className="h-3.5 w-3.5" />
                  Delete all
                </button>
              </div>
            )}
          </div>
          {suggestions.milestones.length === 0 ? (
            <p className="rounded-2xl border border-dashed border-slate-200 p-4 text-center text-sm text-slate-400 dark:border-white/10 dark:text-white/40">
              No new milestone suggestions.
            </p>
          ) : (
            suggestions.milestones.map((m, index) => (
              <div key={`${m.name}-${index}`} className="rounded-2xl border border-indigo-100 bg-indigo-50/40 p-5 dark:border-indigo-500/20 dark:bg-indigo-500/5">
                <div className="flex items-start justify-between gap-3">
                  <h3 className="text-sm font-semibold text-slate-900 dark:text-white">
                    {m.name} {m.isGoLive && <Flag className="ml-1 inline h-3.5 w-3.5 text-indigo-600" />}
                  </h3>
                  <span className="text-xs text-slate-400 dark:text-white/40">{m.targetDate ?? 'Draft (no date yet)'}</span>
                </div>
                {m.whatWillBeDelivered && <p className="mt-1 text-sm text-slate-600 dark:text-white/60">{m.whatWillBeDelivered}</p>}
                {m.actionItems.length > 0 && (
                  <ul className="mt-2 space-y-1.5 text-xs text-slate-500 dark:text-white/50">
                    {sortByPhase(m.actionItems).map((a, ai) => (
                      <li key={ai} className="rounded-lg bg-white/60 p-2 dark:bg-white/5">
                        <div className="mb-1 flex flex-wrap items-center gap-1">
                          <PhaseBadge phaseCode={a.phaseCode} />
                          {a.isCapabilityEnablement && <CapabilityBadge />}
                        </div>
                        <p className="font-medium text-slate-700 dark:text-white/70">
                          {a.actionStatement}
                          {a.isLateWarning && ' (late warning)'}
                        </p>
                        {a.relatedScopeReferenceName && (
                          <p className="mt-0.5 text-[11px] font-medium text-slate-500 dark:text-white/50">
                            {a.relatedScopeReferenceName}
                          </p>
                        )}
                        <p className="mt-0.5 text-[11px] text-slate-400 dark:text-white/40">
                          {a.sourceTypeCode === 'BehaviorReadiness' ? 'Behavior: ' : 'Change impact: '}
                          {a.relatedTargetBehaviorStatement ?? a.relatedChangeImpactStatement ?? '—'}
                          {' · Owner: '}
                          {a.ownerPersonName ?? (a.ownerRoleCode ? a.ownerRoleCode.replace(/_/g, ' ') : 'Not assigned yet')}
                        </p>
                      </li>
                    ))}
                  </ul>
                )}
                <div className="mt-3 flex gap-2">
                  <button
                    type="button"
                    disabled={isAcceptingAllSuggestions}
                    onClick={() => acceptProposedMilestone(index)}
                    className="rounded-lg bg-indigo-600 px-3 py-1.5 text-xs font-semibold text-white hover:bg-indigo-500 disabled:opacity-50"
                  >
                    Add to plan
                  </button>
                  <button
                    type="button"
                    disabled={isAcceptingAllSuggestions}
                    onClick={() => dismissProposedMilestone(index)}
                    className="rounded-lg px-3 py-1.5 text-xs font-medium text-slate-500 hover:bg-slate-100 disabled:opacity-50 dark:text-white/50 dark:hover:bg-white/10"
                  >
                    Not relevant
                  </button>
                </div>
              </div>
            ))
          )}
        </div>
      )}

      {view === 'timeline' && (
        <div className="space-y-6">
          {/* Horizontal timeline */}
          <div className="rounded-2xl border border-slate-200 bg-white p-6 dark:border-white/10 dark:bg-white/5">
            {milestones.length === 0 ? (
              <p className="text-sm text-slate-400 dark:text-white/40">
                No milestones yet. Add one or ask the Project Planning Agent for suggestions.
              </p>
            ) : (
              <div className="grid grid-cols-1 gap-4 sm:grid-cols-2 lg:grid-cols-3">
                {milestones.map((m, index) => (
                  <button
                    key={m.projectMilestoneId}
                    type="button"
                    onClick={() => {
                      setSelectedMilestoneId(m.projectMilestoneId);
                      setIsAddingMilestone(false);
                      resetActionForm();
                    }}
                    className={clsx(
                      'flex w-full flex-col items-start gap-2 rounded-xl border px-4 py-3.5 text-left shadow-sm transition hover:shadow-md',
                      m.isGoLive
                        ? 'border-indigo-300 bg-indigo-50/70 dark:border-indigo-400/50 dark:bg-indigo-500/10'
                        : 'border-slate-200 bg-white dark:border-white/10 dark:bg-white/5',
                      selectedMilestoneId === m.projectMilestoneId && 'ring-2 ring-indigo-400 ring-offset-2 dark:ring-offset-slate-900',
                    )}
                  >
                    <div className="flex w-full items-center justify-between gap-2">
                      <span className="flex h-5 w-5 shrink-0 items-center justify-center rounded-full bg-slate-100 text-[10px] font-bold text-slate-500 dark:bg-white/10 dark:text-white/50">
                        {index + 1}
                      </span>
                      {m.isGoLive && <Flag className="h-3.5 w-3.5 shrink-0 text-indigo-600 dark:text-indigo-400" />}
                    </div>
                    <span className="line-clamp-2 text-sm font-semibold leading-snug text-slate-900 dark:text-white">
                      {m.name}
                    </span>
                    <div className="flex w-full flex-wrap items-center gap-x-2 gap-y-1 text-[11px] text-slate-400 dark:text-white/40">
                      <span className="font-medium text-slate-500 dark:text-white/50">{m.targetDate ?? 'Draft'}</span>
                      {m.ownerPersonName && (
                        <>
                          <span className="text-slate-300 dark:text-white/20">·</span>
                          <span className="truncate">{m.ownerPersonName}</span>
                        </>
                      )}
                    </div>
                    <span className="rounded-full bg-slate-100 px-2 py-0.5 text-[10px] font-semibold text-slate-500 dark:bg-white/10 dark:text-white/50">
                      {m.actionItems.length} action{m.actionItems.length === 1 ? '' : 's'}
                    </span>
                  </button>
                ))}
              </div>
            )}
          </div>

          {/* Milestone side panel */}
          {(isAddingMilestone || selectedMilestone) && (
            <div className="grid grid-cols-1 gap-4 lg:grid-cols-5">
              <div className="rounded-2xl border border-slate-200 bg-white p-5 dark:border-white/10 dark:bg-white/5 lg:col-span-2">
                <div className="flex items-center justify-between">
                  <h3 className="text-sm font-semibold text-slate-900 dark:text-white">Milestone details</h3>
                  {selectedMilestone && !isAddingMilestone && (
                    <div className="flex gap-1">
                      <button
                        type="button"
                        onClick={() => startEditMilestone(selectedMilestone)}
                        className="rounded-lg p-1.5 text-slate-400 hover:bg-slate-100 hover:text-slate-700 dark:text-white/40 dark:hover:bg-white/10"
                      >
                        <Pencil className="h-3.5 w-3.5" />
                      </button>
                      {canDeleteMilestone(selectedMilestone) ? <button
                        type="button"
                        onClick={() =>
                          setConfirmDialog({
                            message: 'Delete this milestone and its action items?',
                            onConfirm: () => {
                              setConfirmDialog(null);
                              deleteMilestoneMutation.mutate(selectedMilestone.projectMilestoneId);
                            },
                          })
                        }
                        className="rounded-lg p-1.5 text-slate-400 hover:bg-rose-50 hover:text-rose-600 dark:text-white/40 dark:hover:bg-rose-500/10 dark:hover:text-rose-300"
                      >
                        <Trash2 className="h-3.5 w-3.5" />
                      </button> : (
                        <span className="inline-flex items-center gap-1 rounded-full bg-slate-100 px-2 py-1 text-[10px] font-semibold text-slate-500 dark:bg-white/10 dark:text-white/50">
                          <Lock className="h-3 w-3" /> Protected
                        </span>
                      )}
                    </div>
                  )}
                </div>

                {isAddingMilestone ? (
                  <div className="mt-3 space-y-3">
                    <div>
                      <label className={labelClass}>Milestone name</label>
                      <input
                        value={milestoneForm.name}
                        onChange={(e) => setMilestoneForm((f) => ({ ...f, name: e.target.value }))}
                        className={inputClass}
                      />
                    </div>
                    <div>
                      <label className={labelClass}>Target date</label>
                      <input
                        type="date"
                        value={milestoneForm.targetDate}
                        onChange={(e) => setMilestoneForm((f) => ({ ...f, targetDate: e.target.value }))}
                        className={inputClass}
                      />
                    </div>
                    <div>
                      <label className={labelClass}>Owner</label>
                      <select
                        value={milestoneForm.ownerPersonId}
                        onChange={(e) => setMilestoneForm((f) => ({ ...f, ownerPersonId: e.target.value }))}
                        className={inputClass}
                      >
                        <option value="">Select a person…</option>
                        {people.map((p) => (
                          <option key={p.personId} value={p.personId}>
                            {p.displayName ?? p.email}
                          </option>
                        ))}
                      </select>
                    </div>
                    <div>
                      <label className={labelClass}>What will be delivered?</label>
                      <textarea
                        value={milestoneForm.whatWillBeDelivered}
                        onChange={(e) => setMilestoneForm((f) => ({ ...f, whatWillBeDelivered: e.target.value }))}
                        className={inputClass}
                        rows={2}
                      />
                    </div>
                    <div>
                      <label className={labelClass}>Who will be impacted?</label>
                      <textarea
                        value={milestoneForm.whoWillBeImpacted}
                        onChange={(e) => setMilestoneForm((f) => ({ ...f, whoWillBeImpacted: e.target.value }))}
                        className={inputClass}
                        rows={2}
                      />
                    </div>
                    <label className="flex items-center gap-2 text-sm text-slate-600 dark:text-white/60">
                      <input
                        type="checkbox"
                        checked={milestoneForm.isGoLive}
                        onChange={(e) => setMilestoneForm((f) => ({ ...f, isGoLive: e.target.checked }))}
                      />
                      Is this a go-live?
                    </label>
                    {error && <p className="text-xs text-rose-600 dark:text-rose-300">{error}</p>}
                    <div className="flex gap-2">
                      <button
                        type="button"
                        onClick={handleSaveMilestone}
                        disabled={createMilestoneMutation.isPending || updateMilestoneMutation.isPending}
                        className="rounded-lg bg-indigo-600 px-3 py-1.5 text-xs font-semibold text-white hover:bg-indigo-500 disabled:opacity-50"
                      >
                        Save milestone
                      </button>
                      <button
                        type="button"
                        onClick={resetMilestoneForm}
                        className="rounded-lg px-3 py-1.5 text-xs font-medium text-slate-500 hover:bg-slate-100 dark:text-white/50 dark:hover:bg-white/10"
                      >
                        Cancel
                      </button>
                    </div>
                  </div>
                ) : selectedMilestone ? (
                  <div className="mt-3 space-y-2 text-sm text-slate-600 dark:text-white/60">
                    {selectedMilestone.artifactName && (
                      <p>
                        <span className="font-medium text-slate-900 dark:text-white">Artifact:</span>{' '}
                        {selectedMilestone.artifactTypeCode ? (
                          <ScopeReferenceBadge
                            scopeTypeCode={selectedMilestone.artifactTypeCode}
                            name={selectedMilestone.artifactName}
                          />
                        ) : (
                          selectedMilestone.artifactName
                        )}
                      </p>
                    )}
                    <p>
                      <span className="font-medium text-slate-900 dark:text-white">Target date:</span>{' '}
                      {selectedMilestone.targetDate ?? 'Draft (not scheduled yet)'}
                    </p>
                    <p>
                      <span className="font-medium text-slate-900 dark:text-white">Owner:</span>{' '}
                      {selectedMilestone.ownerPersonName ?? '—'}
                    </p>
                    {selectedMilestone.whatWillBeDelivered && (
                      <p>
                        <span className="font-medium text-slate-900 dark:text-white">Delivered:</span>{' '}
                        {selectedMilestone.whatWillBeDelivered}
                      </p>
                    )}
                    {selectedMilestone.whoWillBeImpacted && (
                      <p>
                        <span className="font-medium text-slate-900 dark:text-white">Impacted:</span>{' '}
                        {selectedMilestone.whoWillBeImpacted}
                      </p>
                    )}
                  </div>
                ) : null}
              </div>

              {/* Action items for selected milestone */}
              {selectedMilestone && !isAddingMilestone && (
                <div className="rounded-2xl border border-slate-200 bg-white p-5 dark:border-white/10 dark:bg-white/5 lg:col-span-3">
                  <div className="flex items-center justify-between">
                    <h3 className="text-sm font-semibold text-slate-900 dark:text-white">Adoption actions</h3>
                    <button
                      type="button"
                      onClick={startAddAction}
                      className="inline-flex items-center gap-1 rounded-lg border border-dashed border-indigo-300 px-2.5 py-1 text-xs font-semibold text-indigo-600 hover:bg-indigo-50 dark:border-indigo-500/30 dark:text-indigo-300"
                    >
                      <Plus className="h-3.5 w-3.5" />
                      Add action
                    </button>
                  </div>

                  <p className="mt-1 text-xs text-slate-400 dark:text-white/40">
                    Steps unlock one at a time: complete each step before the next one can be opened or edited.
                  </p>

                  <div className="mt-3 space-y-3">
                    {sortByPhase(selectedMilestone.actionItems).map((a, index, sortedActions) => {
                      // Linear wizard gating: a step is locked until every earlier
                      // step in phase order is Completed. Never guessed — purely
                      // derived from statusCode of the preceding steps.
                      const isLocked = sortedActions
                        .slice(0, index)
                        .some((prior) => prior.statusCode !== 'Completed');
                      const canCreateCapability =
                        a.isCapabilityEnablement
                        && !a.linkedCapabilityId
                        && !isLocked
                        && a.relatedTargetBehaviorId;

                      return editingActionId === a.projectActionItemId ? (
                        <ActionItemFormFields
                          key={a.projectActionItemId}
                          form={actionForm}
                          setForm={setActionForm}
                          impacts={impactsQuery.data ?? []}
                          behaviors={behaviorsQuery.data ?? []}
                          people={people}
                          onCancel={resetActionForm}
                          onSave={handleSaveAction}
                          saving={updateActionMutation.isPending}
                        />
                      ) : (
                        <div
                          key={a.projectActionItemId}
                          className={clsx(
                            'rounded-xl border p-3',
                            isLocked
                              ? 'border-dashed border-slate-200 bg-slate-50/60 opacity-60 dark:border-white/10 dark:bg-white/[0.02]'
                              : 'border-slate-200 dark:border-white/10',
                          )}
                        >
                          <div className="flex items-start justify-between gap-2">
                            <div>
                              <div className="mb-1 flex flex-wrap items-center gap-1">
                                <span className="inline-flex h-5 w-5 items-center justify-center rounded-full bg-slate-100 text-[11px] font-semibold text-slate-500 dark:bg-white/10 dark:text-white/50">
                                  {index + 1}
                                </span>
                                <PhaseBadge phaseCode={a.phaseCode} />
                                {a.isCapabilityEnablement && <CapabilityBadge />}
                                <CapabilityLink capabilityId={a.linkedCapabilityId} capabilityName={a.linkedCapabilityName} user={user} />
                                {isLocked && (
                                  <span className="inline-flex items-center gap-1 rounded-full bg-slate-100 px-2 py-0.5 text-[11px] font-semibold text-slate-500 dark:bg-white/10 dark:text-white/50">
                                    <Lock className="h-3 w-3" />
                                    Locked until step {index} is Completed
                                  </span>
                                )}
                              </div>
                              <p className="text-sm font-medium text-slate-900 dark:text-white">{a.actionStatement}</p>
                              <p className="mt-0.5 text-xs text-slate-400 dark:text-white/40">
                                {a.sourceTypeCode === 'BehaviorReadiness' ? 'Behavior readiness' : 'Impact remediation'}
                                {a.relatedTargetBehaviorStatement ? ` — ${a.relatedTargetBehaviorStatement}` : ''}
                                {a.relatedChangeImpactStatement ? ` — ${a.relatedChangeImpactStatement}` : ''}
                              </p>
                              {(a.ownerPersonName || a.ownerRoleCode) && (
                                <p className="mt-0.5 text-xs text-slate-400 dark:text-white/40">
                                  Owner: {a.ownerPersonName ?? a.ownerRoleCode}
                                </p>
                              )}
                              {canCreateCapability && (
                                <button
                                  type="button"
                                  onClick={() =>
                                    navigate(
                                      `/enterprise-evolution/initiatives/${initiativeId}/capabilities?expectedActionId=${a.relatedTargetBehaviorId}`,
                                    )
                                  }
                                  className="mt-2 inline-flex items-center gap-1.5 rounded-full bg-cyan-50 px-3 py-1.5 text-xs font-semibold text-cyan-700 hover:bg-cyan-100 dark:bg-cyan-500/15 dark:text-cyan-300"
                                >
                                  <GraduationCap className="h-3.5 w-3.5" />
                                  Create the capability this step enables
                                </button>
                              )}
                            </div>
                            <div className="flex items-center gap-1">
                              <span
                                className={clsx(
                                  'rounded-full px-2 py-0.5 text-[11px] font-semibold',
                                  STATUS_BADGE_CLASS[a.statusCode],
                                )}
                              >
                                {a.statusCode}
                              </span>
                              {a.isLateWarning && (
                                <span className="rounded-full bg-amber-50 px-2 py-0.5 text-[11px] font-semibold text-amber-700 dark:bg-amber-500/15 dark:text-amber-300">
                                  Late
                                </span>
                              )}
                              <button
                                type="button"
                                disabled={isLocked}
                                title={isLocked ? `Complete step ${index} first` : undefined}
                                onClick={() => startEditAction(a)}
                                className="rounded-lg p-1.5 text-slate-400 hover:bg-slate-100 hover:text-slate-700 disabled:cursor-not-allowed disabled:opacity-40 disabled:hover:bg-transparent dark:text-white/40 dark:hover:bg-white/10"
                              >
                                {isLocked ? <Lock className="h-3.5 w-3.5" /> : <Pencil className="h-3.5 w-3.5" />}
                              </button>
                              <button
                                type="button"
                                disabled={isLocked}
                                onClick={() =>
                                  setConfirmDialog({
                                    message: 'Delete this action item?',
                                    onConfirm: () => {
                                      setConfirmDialog(null);
                                      deleteActionMutation.mutate(a.projectActionItemId);
                                    },
                                  })
                                }
                                className="rounded-lg p-1.5 text-slate-400 hover:bg-rose-50 hover:text-rose-600 disabled:cursor-not-allowed disabled:opacity-40 disabled:hover:bg-transparent dark:text-white/40 dark:hover:bg-rose-500/10 dark:hover:text-rose-300"
                              >
                                <Trash2 className="h-3.5 w-3.5" />
                              </button>
                            </div>
                          </div>
                        </div>
                      );
                    })}

                    {isAddingAction && !editingActionId && (
                      <ActionItemFormFields
                        form={actionForm}
                        setForm={setActionForm}
                        impacts={impactsQuery.data ?? []}
                        behaviors={behaviorsQuery.data ?? []}
                        people={people}
                        onCancel={resetActionForm}
                        onSave={handleSaveAction}
                        saving={createActionMutation.isPending}
                      />
                    )}

                    {selectedMilestone.actionItems.length === 0 && !isAddingAction && (
                      <p className="rounded-xl border border-dashed border-slate-200 p-4 text-center text-xs text-slate-400 dark:border-white/10 dark:text-white/40">
                        No adoption actions yet for this milestone.
                      </p>
                    )}
                    {error && <p className="text-xs text-rose-600 dark:text-rose-300">{error}</p>}
                  </div>
                </div>
              )}
            </div>
          )}
        </div>
      )}

      {view === 'organization' && (
        <div className="space-y-4">
          {milestones.length === 0 ? (
            <p className="rounded-2xl border border-dashed border-slate-200 p-6 text-center text-sm text-slate-400 dark:border-white/10 dark:text-white/40">
              No milestones yet. Add one or ask the Project Planning Agent for suggestions.
            </p>
          ) : (
            <div className="grid grid-cols-1 gap-4 md:grid-cols-2 xl:grid-cols-3">
              {milestones.map((m) => {
                const total = m.actionItems.length;
                const completed = m.actionItems.filter((a) => a.statusCode === 'Completed').length;
                const progressPct = total === 0 ? 0 : Math.round((completed / total) * 100);
                const directScopeReferences = m.actionItems
                  .filter((a) => a.relatedScopeTypeCode && a.relatedScopeReferenceName)
                  .map((a) => ({
                    relatedScopeTypeCode: a.relatedScopeTypeCode!,
                    relatedScopeReferenceName: a.relatedScopeReferenceName!,
                  }));
                // A Technology impact's own ChangeScope is always TECHNOLOGY — it never
                // carries a ROLE/DEPARTMENT scope type. The actual module-scoped roles
                // and departments impacted are surfaced separately via
                // impactedRoleNames/impactedDepartmentNames, so synthesize ROLE/DEPARTMENT
                // chain entries from them here rather than leaving the chain incomplete.
                const catalogScopeReferences = m.actionItems.flatMap((a) => [
                  ...(a.impactedRoleNames ?? []).map((name) => ({
                    relatedScopeTypeCode: 'ROLE',
                    relatedScopeReferenceName: name,
                  })),
                  ...(a.impactedDepartmentNames ?? []).map((name) => ({
                    relatedScopeTypeCode: 'DEPARTMENT',
                    relatedScopeReferenceName: name,
                  })),
                ]);
                const scopeReferences = Array.from(
                  new Map(
                    [...directScopeReferences, ...catalogScopeReferences].map((a) => [
                      `${a.relatedScopeTypeCode}:${a.relatedScopeReferenceName}`,
                      a,
                    ]),
                  ).values(),
                );
                return (
                  <div
                    key={m.projectMilestoneId}
                    className="flex flex-col gap-3 rounded-2xl border border-slate-200 bg-white p-5 shadow-sm dark:border-white/10 dark:bg-white/5"
                  >
                    <div className="flex items-start justify-between gap-2">
                      <h3 className="text-sm font-semibold leading-snug text-slate-900 dark:text-white">{m.name}</h3>
                      {m.isGoLive && <Flag className="h-4 w-4 shrink-0 text-indigo-600 dark:text-indigo-400" />}
                    </div>

                    <ImpactPathChain
                      scopeReferences={scopeReferences}
                      hasCapabilityStep={m.actionItems.some((a) => a.isCapabilityEnablement)}
                    />

                    {(() => {
                      const ownerName = m.ownerPersonName
                        ?? m.actionItems.find((a) => a.ownerPersonName)?.ownerPersonName
                        ?? null;
                      return ownerName ? (
                        <p className="text-xs text-slate-500 dark:text-white/50">
                          Owner: <span className="font-medium text-slate-700 dark:text-white/80">{ownerName}</span>
                        </p>
                      ) : null;
                    })()}

                    <ol className="space-y-1.5 text-xs text-slate-600 dark:text-white/60">
                      {sortByPhase(m.actionItems).map((a, i) => (
                        <li key={a.projectActionItemId} className="flex items-start gap-2">
                          <span className="mt-0.5 flex h-4 w-4 shrink-0 items-center justify-center rounded-full bg-slate-100 text-[10px] font-bold text-slate-500 dark:bg-white/10 dark:text-white/50">
                            {i + 1}
                          </span>
                          <span className="flex-1">
                            {a.actionStatement}
                            <PhaseBadge phaseCode={a.phaseCode} className="ml-1.5 align-middle" />
                            {a.isCapabilityEnablement && <CapabilityBadge className="ml-1.5 align-middle" />}
                          </span>
                        </li>
                      ))}
                      {m.actionItems.length === 0 && (
                        <li className="text-slate-400 dark:text-white/40">No actions defined yet.</li>
                      )}
                    </ol>

                    <div>
                      <div className="flex items-center justify-between text-[11px] text-slate-400 dark:text-white/40">
                        <span>
                          {completed}/{total} action{total === 1 ? '' : 's'} completed
                        </span>
                        <span>{progressPct}%</span>
                      </div>
                      <div className="mt-1 h-1.5 w-full overflow-hidden rounded-full bg-slate-100 dark:bg-white/10">
                        <div
                          className="h-full rounded-full bg-emerald-500 transition-all"
                          style={{ width: `${progressPct}%` }}
                        />
                      </div>
                    </div>

                    <div className="mt-auto flex items-center justify-between gap-3">
                      <button
                        type="button"
                        onClick={() => {
                          setView('timeline');
                          setSelectedMilestoneId(m.projectMilestoneId);
                          setIsAddingMilestone(false);
                          resetActionForm();
                        }}
                        className="text-xs font-semibold text-indigo-600 hover:underline dark:text-indigo-300"
                      >
                        View details →
                      </button>
                      {canDeleteMilestone(m) ? <button
                        type="button"
                        disabled={deleteMilestoneMutation.isPending}
                        onClick={() =>
                          setConfirmDialog({
                            message: `Delete "${m.name}" and its ${m.actionItems.length} action items? The records will remain auditable as soft-deleted.`,
                            onConfirm: () => {
                              setConfirmDialog(null);
                              deleteMilestoneMutation.mutate(m.projectMilestoneId);
                            },
                          })
                        }
                        className="inline-flex items-center gap-1 rounded-lg px-2 py-1 text-xs font-semibold text-slate-400 hover:bg-rose-50 hover:text-rose-600 disabled:opacity-50 dark:hover:bg-rose-500/10 dark:hover:text-rose-300"
                      >
                        <Trash2 className="h-3.5 w-3.5" />
                        Delete
                      </button> : (
                        <span className="inline-flex items-center gap-1 rounded-full bg-slate-100 px-2 py-1 text-[10px] font-semibold text-slate-500 dark:bg-white/10 dark:text-white/50">
                          <Lock className="h-3 w-3" /> Protected
                        </span>
                      )}
                    </div>
                  </div>
                );
              })}
            </div>
          )}
        </div>
      )}

      {view === 'actions' && (
        <div className="space-y-4">
          <div className="flex flex-wrap gap-3 rounded-2xl border border-slate-200 bg-white p-4 dark:border-white/10 dark:bg-white/5">
            <select value={actionFilterMilestoneId} onChange={(e) => setActionFilterMilestoneId(e.target.value)} className="rounded-lg border border-slate-200 bg-white px-2 py-1.5 text-xs dark:border-white/10 dark:bg-white/5 dark:text-white">
              <option value="">All milestones</option>
              {milestones.map((m) => (
                <option key={m.projectMilestoneId} value={m.projectMilestoneId}>
                  {m.name}
                </option>
              ))}
            </select>
            <select value={actionFilterOwnerPersonId} onChange={(e) => setActionFilterOwnerPersonId(e.target.value)} className="rounded-lg border border-slate-200 bg-white px-2 py-1.5 text-xs dark:border-white/10 dark:bg-white/5 dark:text-white">
              <option value="">All owners</option>
              {people.map((p) => (
                <option key={p.personId} value={p.personId}>
                  {p.displayName ?? p.email}
                </option>
              ))}
            </select>
            <select value={actionFilterStatus} onChange={(e) => setActionFilterStatus(e.target.value)} className="rounded-lg border border-slate-200 bg-white px-2 py-1.5 text-xs dark:border-white/10 dark:bg-white/5 dark:text-white">
              <option value="">All statuses</option>
              {STATUS_OPTIONS.map((s) => (
                <option key={s} value={s}>
                  {s}
                </option>
              ))}
            </select>
            <select value={actionFilterSourceType} onChange={(e) => setActionFilterSourceType(e.target.value)} className="rounded-lg border border-slate-200 bg-white px-2 py-1.5 text-xs dark:border-white/10 dark:bg-white/5 dark:text-white">
              <option value="">All action types</option>
              <option value="BehaviorReadiness">Behavior readiness</option>
              <option value="ImpactRemediation">Impact remediation</option>
            </select>
          </div>

          <div className="overflow-x-auto rounded-2xl border border-slate-200 bg-white dark:border-white/10 dark:bg-white/5">
            <table className="min-w-full text-left text-sm">
              <thead className="border-b border-slate-200 text-xs uppercase tracking-wide text-slate-400 dark:border-white/10 dark:text-white/40">
                <tr>
                  <th className="px-4 py-2">Action</th>
                  <th className="px-4 py-2">Milestone</th>
                  <th className="px-4 py-2">Phase</th>
                  <th className="px-4 py-2">Owner</th>
                  <th className="px-4 py-2">Type</th>
                  <th className="px-4 py-2">Status</th>
                </tr>
              </thead>
              <tbody>
                {filteredActionItems.map((a) => (
                  <tr key={a.projectActionItemId} className="border-b border-slate-100 last:border-0 dark:border-white/5">
                    <td className="px-4 py-2">
                      <div className="flex items-center gap-2">
                        {a.isLateWarning ? (
                          <Flag className="h-3.5 w-3.5 text-amber-500" />
                        ) : (
                          <ListChecks className="h-3.5 w-3.5 text-slate-300 dark:text-white/20" />
                        )}
                        <span className="text-slate-900 dark:text-white">{a.actionStatement}</span>
                        {a.isCapabilityEnablement && <CapabilityBadge />}
                        <CapabilityLink capabilityId={a.linkedCapabilityId} capabilityName={a.linkedCapabilityName} user={user} />
                      </div>
                    </td>
                    <td className="px-4 py-2 text-slate-500 dark:text-white/50">{a.milestoneName}</td>
                    <td className="px-4 py-2">
                      <PhaseBadge phaseCode={a.phaseCode} />
                    </td>
                    <td className="px-4 py-2 text-slate-500 dark:text-white/50">{a.ownerPersonName ?? a.ownerRoleCode ?? '—'}</td>
                    <td className="px-4 py-2 text-slate-500 dark:text-white/50">
                      {a.sourceTypeCode === 'BehaviorReadiness' ? 'Behavior readiness' : 'Impact remediation'}
                    </td>
                    <td className="px-4 py-2">
                      <span className={clsx('rounded-full px-2 py-0.5 text-[11px] font-semibold', STATUS_BADGE_CLASS[a.statusCode])}>
                        {a.statusCode}
                      </span>
                    </td>
                  </tr>
                ))}
                {filteredActionItems.length === 0 && (
                  <tr>
                    <td colSpan={5} className="px-4 py-6 text-center text-sm text-slate-400 dark:text-white/40">
                      No adoption actions match these filters.
                    </td>
                  </tr>
                )}
              </tbody>
            </table>
          </div>
        </div>
      )}

      {confirmDialog && (
        <ConfirmDialog
          message={confirmDialog.message}
          onConfirm={confirmDialog.onConfirm}
          onCancel={() => setConfirmDialog(null)}
        />
      )}
    </div>
  );
}

interface ActionItemFormFieldsProps {
  form: ActionItemForm;
  setForm: (updater: (f: ActionItemForm) => ActionItemForm) => void;
  impacts: { changeImpactId: string; impactStatement: string }[];
  behaviors: { targetBehaviorId: string; behaviorStatement: string }[];
  people: { personId: string; displayName: string | null; email: string | null }[];
  onCancel: () => void;
  onSave: () => void;
  saving: boolean;
}

function ActionItemFormFields({ form, setForm, impacts, behaviors, people, onCancel, onSave, saving }: ActionItemFormFieldsProps) {
  return (
    <div className="rounded-xl border border-indigo-100 bg-indigo-50/40 p-3 dark:border-indigo-500/20 dark:bg-indigo-500/5">
      <div className="space-y-2">
        <div>
          <label className={labelClass}>Action type</label>
          <select
            value={form.sourceTypeCode}
            onChange={(e) =>
              setForm((f) => ({ ...f, sourceTypeCode: e.target.value as ProjectActionItemSourceTypeCode }))
            }
            className={inputClass}
          >
            <option value="BehaviorReadiness">Behavior readiness</option>
            <option value="ImpactRemediation">Impact remediation</option>
          </select>
        </div>
        {form.sourceTypeCode === 'BehaviorReadiness' ? (
          <div>
            <label className={labelClass}>Related target behavior</label>
            <select
              value={form.relatedTargetBehaviorId}
              onChange={(e) => setForm((f) => ({ ...f, relatedTargetBehaviorId: e.target.value }))}
              className={inputClass}
            >
              <option value="">Select a target behavior…</option>
              {behaviors.map((b) => (
                <option key={b.targetBehaviorId} value={b.targetBehaviorId}>
                  {b.behaviorStatement}
                </option>
              ))}
            </select>
          </div>
        ) : (
          <div>
            <label className={labelClass}>Related change impact</label>
            <select
              value={form.relatedChangeImpactId}
              onChange={(e) => setForm((f) => ({ ...f, relatedChangeImpactId: e.target.value }))}
              className={inputClass}
            >
              <option value="">Select a change impact…</option>
              {impacts.map((i) => (
                <option key={i.changeImpactId} value={i.changeImpactId}>
                  {i.impactStatement}
                </option>
              ))}
            </select>
          </div>
        )}
        <div>
          <label className={labelClass}>Action</label>
          <textarea
            value={form.actionStatement}
            onChange={(e) => setForm((f) => ({ ...f, actionStatement: e.target.value }))}
            className={inputClass}
            rows={2}
          />
        </div>
        <div className="grid grid-cols-2 gap-2">
          <div>
            <label className={labelClass}>Owner</label>
            <select value={form.ownerPersonId} onChange={(e) => setForm((f) => ({ ...f, ownerPersonId: e.target.value }))} className={inputClass}>
              <option value="">Select a person…</option>
              {people.map((p) => (
                <option key={p.personId} value={p.personId}>
                  {p.displayName ?? p.email}
                </option>
              ))}
            </select>
          </div>
          <div>
            <label className={labelClass}>Status</label>
            <select
              value={form.statusCode}
              onChange={(e) => setForm((f) => ({ ...f, statusCode: e.target.value as ProjectActionItemStatusCode }))}
              className={inputClass}
            >
              {STATUS_OPTIONS.map((s) => (
                <option key={s} value={s}>
                  {s}
                </option>
              ))}
            </select>
          </div>
        </div>
        <div>
          <label className={labelClass}>Expected result</label>
          <textarea
            value={form.expectedResult}
            onChange={(e) => setForm((f) => ({ ...f, expectedResult: e.target.value }))}
            className={inputClass}
            rows={2}
          />
        </div>
        <div className="flex gap-2">
          <button
            type="button"
            onClick={onSave}
            disabled={saving}
            className="inline-flex items-center gap-1 rounded-lg bg-indigo-600 px-3 py-1.5 text-xs font-semibold text-white hover:bg-indigo-500 disabled:opacity-50"
          >
            <CheckCircle2 className="h-3.5 w-3.5" />
            Save action
          </button>
          <button
            type="button"
            onClick={onCancel}
            className="rounded-lg px-3 py-1.5 text-xs font-medium text-slate-500 hover:bg-slate-100 dark:text-white/50 dark:hover:bg-white/10"
          >
            Cancel
          </button>
        </div>
      </div>
    </div>
  );
}
