import { useMemo, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useNavigate, useParams, useSearchParams } from 'react-router';
import {
  Archive,
  ArrowLeft,
  BookOpen,
  ChevronRight,
  CircleAlert,
  ExternalLink,
  Filter,
  Layers3,
  Loader2,
  Pencil,
  Plus,
  RotateCcw,
  Search,
  ShieldCheck,
  Target,
  Users,
  X,
} from 'lucide-react';
import { getTransformationInitiativeById } from '@/api/transformationInitiativesApi';
import {
  archiveInitiativeCapability,
  createInitiativeCapability,
  getCapabilityBuildingWorkspace,
  restoreInitiativeCapability,
  updateInitiativeCapability,
  type CapabilityBuildingWorkspaceDto,
  type CapabilityEngramOptionDto,
  type CapabilityEngramPurpose,
  type InitiativeCapabilityDto,
  type SaveCapabilityEngramLinkRequest,
  type SaveInitiativeCapabilityRequest,
} from '@/api/capabilityBuildingApi';
import {
  getProjectPlan,
} from '@/api/projectPlanApi';
import { MilestoneCard } from './ProjectPlanMilestoneWizard';

const purposes: CapabilityEngramPurpose[] = [
  'Builds foundational knowledge',
  'Develops application',
  'Provides practice',
  'Supports assessment',
];

const inputClass =
  'w-full rounded-xl border border-slate-200 bg-white px-3 py-2.5 text-base text-slate-900 outline-none transition focus:border-indigo-500 focus:ring-2 focus:ring-indigo-500/15 dark:border-white/10 dark:bg-white/5 dark:text-white';

function CapabilityFormDialog({
  workspace,
  capability,
  initialExpectedActionId,
  onClose,
  onSaved,
}: {
  workspace: CapabilityBuildingWorkspaceDto;
  capability: InitiativeCapabilityDto | null;
  initialExpectedActionId: string | null;
  onClose: () => void;
  onSaved: (request: SaveInitiativeCapabilityRequest) => void;
}) {
  const [name, setName] = useState(capability?.name ?? '');
  const [description, setDescription] = useState(capability?.description ?? '');
  const [status, setStatus] = useState<'Draft' | 'Active'>(
    capability?.status === 'Active' ? 'Active' : 'Draft',
  );
  const [expectedActionIds, setExpectedActionIds] = useState<string[]>(
    capability?.expectedActions.filter((x) => x.isAvailable).map((x) => x.targetBehaviorId)
      ?? (initialExpectedActionId ? [initialExpectedActionId] : []),
  );
  const [engrams, setEngrams] = useState<SaveCapabilityEngramLinkRequest[]>(
    capability?.engrams
      .filter((x) => x.isAvailable)
      .map((x) => ({ engramId: x.engramId, relationshipPurpose: x.relationshipPurpose })) ?? [],
  );
  const [roleFilter, setRoleFilter] = useState('');
  const [engramSearch, setEngramSearch] = useState('');

  const roles = useMemo(
    () => [...new Map(workspace.expectedActions.map((x) => [x.jobRoleId, x.jobRoleTitle])).entries()],
    [workspace.expectedActions],
  );
  const filteredActions = workspace.expectedActions.filter(
    (x) => !roleFilter || x.jobRoleId === roleFilter,
  );
  const filteredEngrams = workspace.engrams.filter((x) =>
    `${x.title} ${x.sourceCourseTitle}`.toLowerCase().includes(engramSearch.toLowerCase()),
  );
  const selectedEngrams = filteredEngrams.filter((x) =>
    engrams.some((link) => link.engramId === x.engramId),
  );
  const visibleEngrams = [
    ...selectedEngrams,
    ...filteredEngrams.filter((x) => !selectedEngrams.some((selected) => selected.engramId === x.engramId)),
  ].slice(0, 30);

  const toggleAction = (id: string) => {
    setExpectedActionIds((current) =>
      current.includes(id) ? current.filter((value) => value !== id) : [...current, id],
    );
  };
  const toggleEngram = (engram: CapabilityEngramOptionDto) => {
    setEngrams((current) =>
      current.some((x) => x.engramId === engram.engramId)
        ? current.filter((x) => x.engramId !== engram.engramId)
        : [...current, { engramId: engram.engramId, relationshipPurpose: 'Builds foundational knowledge' }],
    );
  };

  const valid = name.trim().length > 0
    && description.trim().length > 0
    && (status !== 'Active' || expectedActionIds.length > 0);

  return (
    <div className="fixed inset-0 z-50 flex items-center justify-center bg-slate-950/55 p-4">
      <div className="flex max-h-[92vh] w-full max-w-5xl flex-col overflow-hidden rounded-3xl bg-white shadow-2xl dark:bg-slate-950">
        <div className="flex items-start justify-between gap-4 border-b border-slate-200 px-7 py-6 dark:border-white/10">
          <div>
            <p className="text-sm font-semibold uppercase tracking-wider text-indigo-600 dark:text-indigo-300">
              Initiative capability
            </p>
            <h2 className="mt-1 text-2xl font-semibold text-slate-900 dark:text-white">
              {capability ? 'Edit capability' : 'Create capability'}
            </h2>
          </div>
          <button type="button" onClick={onClose} className="rounded-xl p-2 text-slate-400 hover:bg-slate-100 dark:hover:bg-white/10">
            <X className="h-5 w-5" />
          </button>
        </div>

        <div className="overflow-y-auto px-7 py-6">
          <div className="grid gap-6 lg:grid-cols-[1fr_17rem]">
            <div>
              <label className="block text-sm font-semibold text-slate-700 dark:text-white/70">Capability name</label>
              <input value={name} onChange={(event) => setName(event.target.value)} className={`mt-2 ${inputClass}`} />
            </div>
            <div>
              <label className="block text-sm font-semibold text-slate-700 dark:text-white/70">Status</label>
              <select value={status} onChange={(event) => setStatus(event.target.value as 'Draft' | 'Active')} className={`mt-2 ${inputClass}`}>
                <option value="Draft">Draft</option>
                <option value="Active">Active</option>
              </select>
            </div>
          </div>

          <div className="mt-5">
            <label className="block text-sm font-semibold text-slate-700 dark:text-white/70">Description</label>
            <textarea value={description} onChange={(event) => setDescription(event.target.value)} rows={4} className={`mt-2 ${inputClass}`} />
          </div>

          <section className="mt-7">
            <div className="flex flex-wrap items-end justify-between gap-3">
              <div>
                <h3 className="text-lg font-semibold text-slate-900 dark:text-white">Expected Actions</h3>
                <p className="mt-1 text-sm text-slate-500 dark:text-white/45">
                  Select the actions this capability is intended to enable. Linked roles are derived automatically.
                </p>
              </div>
              <label className="min-w-64">
                <span className="mb-1.5 flex items-center gap-1.5 text-xs font-semibold uppercase tracking-wider text-slate-400">
                  <Filter className="h-3.5 w-3.5" /> Filter by role
                </span>
                <select value={roleFilter} onChange={(event) => setRoleFilter(event.target.value)} className={inputClass}>
                  <option value="">All impacted roles</option>
                  {roles.map(([id, title]) => <option key={id} value={id}>{title}</option>)}
                </select>
              </label>
            </div>
            <div className="mt-4 max-h-72 space-y-3 overflow-y-auto pr-1">
              {filteredActions.map((action) => (
                <label key={action.targetBehaviorId} className={`flex cursor-pointer gap-3 rounded-2xl border p-4 transition ${
                  expectedActionIds.includes(action.targetBehaviorId)
                    ? 'border-indigo-300 bg-indigo-50/70 dark:border-indigo-400/40 dark:bg-indigo-500/10'
                    : 'border-slate-200 hover:border-slate-300 dark:border-white/10'
                }`}>
                  <input type="checkbox" checked={expectedActionIds.includes(action.targetBehaviorId)} onChange={() => toggleAction(action.targetBehaviorId)} className="mt-1 h-4 w-4" />
                  <span className="min-w-0">
                    <span className="text-xs font-semibold uppercase tracking-wider text-indigo-500">{action.jobRoleTitle} · {action.behaviorCode}</span>
                    <span className="mt-1 block text-base leading-6 text-slate-700 dark:text-white/70">{action.behaviorStatement}</span>
                  </span>
                </label>
              ))}
              {filteredActions.length === 0 && <p className="rounded-xl bg-slate-50 p-4 text-slate-500 dark:bg-white/5">No Expected Actions are available for this filter.</p>}
            </div>
          </section>

          <section className="mt-7">
            <div className="flex flex-wrap items-end justify-between gap-3">
              <div>
                <h3 className="text-lg font-semibold text-slate-900 dark:text-white">Existing Engrams</h3>
                <p className="mt-1 text-sm text-slate-500 dark:text-white/45">Link existing learning objects without copying their content.</p>
              </div>
              <label className="relative min-w-64">
                <Search className="absolute left-3 top-3 h-5 w-5 text-slate-400" />
                <input value={engramSearch} onChange={(event) => setEngramSearch(event.target.value)} placeholder="Search Engrams or courses" className={`${inputClass} pl-10`} />
              </label>
            </div>
            <div className="mt-4 max-h-80 space-y-3 overflow-y-auto pr-1">
              {visibleEngrams.map((engram) => {
                const selected = engrams.find((x) => x.engramId === engram.engramId);
                return (
                  <div key={engram.engramId} className={`rounded-2xl border p-4 ${selected ? 'border-emerald-300 bg-emerald-50/50 dark:border-emerald-400/30 dark:bg-emerald-500/10' : 'border-slate-200 dark:border-white/10'}`}>
                    <div className="flex gap-3">
                      <input type="checkbox" checked={Boolean(selected)} onChange={() => toggleEngram(engram)} className="mt-1 h-4 w-4" />
                      <div className="min-w-0 flex-1">
                        <p className="text-base font-semibold text-slate-900 dark:text-white">{engram.title}</p>
                        <p className="mt-1 text-sm text-slate-500 dark:text-white/45">{engram.sourceCourseTitle}</p>
                        <div className="mt-2 flex flex-wrap gap-1.5">
                          {engram.availableLearningExperiences.map((experience) => (
                            <span key={experience} className="rounded-full bg-slate-100 px-2.5 py-1 text-xs text-slate-600 dark:bg-white/10 dark:text-white/55">{experience}</span>
                          ))}
                        </div>
                      </div>
                    </div>
                    {selected && (
                      <label className="mt-3 block pl-7">
                        <span className="mb-1 block text-xs font-semibold uppercase tracking-wider text-slate-400">Relationship purpose</span>
                        <select
                          value={selected.relationshipPurpose}
                          onChange={(event) => setEngrams((current) => current.map((x) => x.engramId === engram.engramId ? { ...x, relationshipPurpose: event.target.value as CapabilityEngramPurpose } : x))}
                          className={inputClass}
                        >
                          {purposes.map((purpose) => <option key={purpose}>{purpose}</option>)}
                        </select>
                      </label>
                    )}
                  </div>
                );
              })}
              {filteredEngrams.length > visibleEngrams.length && (
                <p className="rounded-xl bg-indigo-50 px-4 py-3 text-sm text-indigo-700 dark:bg-indigo-500/10 dark:text-indigo-300">
                  Showing {visibleEngrams.length} of {filteredEngrams.length} matching Engrams. Refine the search to
                  find a specific Engram.
                </p>
              )}
              {filteredEngrams.length === 0 && <p className="rounded-xl bg-slate-50 p-4 text-slate-500 dark:bg-white/5">No matching Engrams found.</p>}
            </div>
          </section>
        </div>

        <div className="flex justify-end gap-3 border-t border-slate-200 px-7 py-5 dark:border-white/10">
          <button type="button" onClick={onClose} className="rounded-xl px-4 py-2.5 text-sm font-semibold text-slate-600 hover:bg-slate-100 dark:text-white/60 dark:hover:bg-white/10">Cancel</button>
          <button
            type="button"
            disabled={!valid}
            onClick={() => onSaved({ name, description, status, expectedActionIds, engrams })}
            className="rounded-xl bg-indigo-600 px-5 py-2.5 text-sm font-semibold text-white hover:bg-indigo-700 disabled:cursor-not-allowed disabled:opacity-50"
          >
            {capability ? 'Save changes' : 'Create capability'}
          </button>
        </div>
      </div>
    </div>
  );
}

function CapabilityDetail({
  capability,
  onEdit,
  onArchive,
  onRestore,
  onRemoveEngram,
  pending,
}: {
  capability: InitiativeCapabilityDto;
  onEdit: () => void;
  onArchive: () => void;
  onRestore: () => void;
  onRemoveEngram: (engramId: string) => void;
  pending: boolean;
}) {
  return (
    <div className="rounded-3xl border border-slate-200 bg-white p-6 shadow-sm dark:border-white/10 dark:bg-white/5">
      <div className="flex flex-wrap items-start justify-between gap-4">
        <div>
          <span className={`rounded-full px-3 py-1 text-xs font-semibold ${
            capability.status === 'Active'
              ? 'bg-emerald-100 text-emerald-700 dark:bg-emerald-500/15 dark:text-emerald-300'
              : capability.status === 'Draft'
                ? 'bg-amber-100 text-amber-700 dark:bg-amber-500/15 dark:text-amber-300'
                : 'bg-slate-200 text-slate-600 dark:bg-white/10 dark:text-white/50'
          }`}>
            {capability.status}
          </span>
          <h2 className="mt-3 text-2xl font-semibold text-slate-900 dark:text-white">{capability.name}</h2>
          <p className="mt-2 max-w-4xl text-base leading-7 text-slate-600 dark:text-white/60">{capability.description}</p>
        </div>
        <div className="flex gap-2">
          {capability.status !== 'Archived' ? (
            <>
              <button type="button" onClick={onEdit} className="inline-flex items-center gap-2 rounded-xl border border-slate-200 px-3 py-2 text-sm font-semibold text-slate-600 hover:bg-slate-50 dark:border-white/10 dark:text-white/60 dark:hover:bg-white/10">
                <Pencil className="h-4 w-4" /> Edit
              </button>
              <button type="button" onClick={onArchive} disabled={pending} className="inline-flex items-center gap-2 rounded-xl border border-rose-200 px-3 py-2 text-sm font-semibold text-rose-600 hover:bg-rose-50 disabled:opacity-50 dark:border-rose-400/20 dark:hover:bg-rose-500/10">
                <Archive className="h-4 w-4" /> Archive
              </button>
            </>
          ) : (
            <button type="button" onClick={onRestore} disabled={pending} className="inline-flex items-center gap-2 rounded-xl bg-indigo-600 px-4 py-2 text-sm font-semibold text-white disabled:opacity-50">
              <RotateCcw className="h-4 w-4" /> Restore
            </button>
          )}
        </div>
      </div>

      <div className="mt-7 grid gap-6 xl:grid-cols-2">
        <section>
          <h3 className="flex items-center gap-2 text-base font-semibold text-slate-900 dark:text-white"><Users className="h-5 w-5 text-violet-500" /> Linked roles</h3>
          <div className="mt-3 flex flex-wrap gap-2">
            {capability.roles.map((role) => <span key={role.jobRoleId} className="rounded-full bg-violet-50 px-3 py-1.5 text-sm font-medium text-violet-700 dark:bg-violet-500/15 dark:text-violet-300">{role.title}</span>)}
            {capability.roles.length === 0 && <p className="text-sm text-slate-400">Roles are derived from valid Expected Actions.</p>}
          </div>
          <h3 className="mt-6 flex items-center gap-2 text-base font-semibold text-slate-900 dark:text-white"><Target className="h-5 w-5 text-indigo-500" /> Linked Expected Actions</h3>
          <div className="mt-3 space-y-3">
            {capability.expectedActions.map((action) => (
              <div key={action.targetBehaviorId} className={`rounded-xl border p-4 ${action.isAvailable ? 'border-slate-200 dark:border-white/10' : 'border-amber-300 bg-amber-50/50 dark:border-amber-400/30 dark:bg-amber-500/10'}`}>
                <div className="flex items-center gap-2">
                  <span className="text-xs font-semibold uppercase tracking-wider text-indigo-500">{action.jobRoleTitle} · {action.behaviorCode}</span>
                  {!action.isAvailable && <span className="rounded-full bg-amber-100 px-2 py-0.5 text-xs font-semibold text-amber-700">Needs attention</span>}
                </div>
                <p className="mt-2 text-base leading-6 text-slate-700 dark:text-white/70">{action.behaviorStatement}</p>
              </div>
            ))}
          </div>
        </section>

        <section>
          <h3 className="flex items-center gap-2 text-base font-semibold text-slate-900 dark:text-white"><BookOpen className="h-5 w-5 text-emerald-500" /> Linked Engrams</h3>
          <div className="mt-3 space-y-3">
            {capability.engrams.map((engram) => (
              <div key={engram.capabilityEngramId} className={`rounded-xl border p-4 ${engram.isAvailable ? 'border-slate-200 dark:border-white/10' : 'border-amber-300 bg-amber-50/50 dark:border-amber-400/30 dark:bg-amber-500/10'}`}>
                <div className="flex items-start justify-between gap-3">
                  <div>
                    <p className="text-base font-semibold text-slate-900 dark:text-white">{engram.title}</p>
                    <p className="mt-1 text-sm text-slate-500 dark:text-white/45">{engram.sourceCourseTitle}</p>
                  </div>
                  <div className="flex shrink-0 items-center gap-2">
                    <a href={`http://localhost:3010/structured-learning/${engram.sourceCourseId}/course?mode=edit`} target="_blank" rel="noreferrer" className="inline-flex items-center gap-1.5 rounded-lg bg-emerald-50 px-2.5 py-1.5 text-xs font-semibold text-emerald-700 dark:bg-emerald-500/15 dark:text-emerald-300">
                      Open Engram <ExternalLink className="h-3.5 w-3.5" />
                    </a>
                    {capability.status !== 'Archived' && (
                      <button
                        type="button"
                        onClick={() => onRemoveEngram(engram.engramId)}
                        disabled={pending || !engram.isAvailable}
                        className="rounded-lg px-2 py-1.5 text-xs font-semibold text-rose-500 hover:bg-rose-50 disabled:opacity-40 dark:hover:bg-rose-500/10"
                      >
                        Remove link
                      </button>
                    )}
                  </div>
                </div>
                <p className="mt-3 text-sm font-medium text-emerald-700 dark:text-emerald-300">{engram.relationshipPurpose}</p>
                <div className="mt-2 flex flex-wrap gap-1.5">
                  {engram.availableLearningExperiences.map((experience) => <span key={experience} className="rounded-full bg-slate-100 px-2 py-1 text-xs text-slate-600 dark:bg-white/10 dark:text-white/50">{experience}</span>)}
                </div>
              </div>
            ))}
            {capability.engrams.length === 0 && (
              <div className="rounded-xl border border-dashed border-amber-300 bg-amber-50/50 p-4 text-sm text-amber-700 dark:border-amber-400/30 dark:bg-amber-500/10 dark:text-amber-300">
                No Engram linked. This capability is still valid, but it has no configured Engram coverage.
              </div>
            )}
          </div>
        </section>
      </div>

      <section className="mt-7 border-t border-slate-200 pt-6 dark:border-white/10">
        <h3 className="text-base font-semibold text-slate-900 dark:text-white">Next implementation step</h3>
        <div className="mt-3 grid gap-3 md:grid-cols-3">
          {['Demonstration Requirements', 'People Progress', 'Evidence & Validation'].map((label) => (
            <div key={label} className="rounded-xl bg-slate-50 p-4 dark:bg-white/5">
              <p className="text-sm font-semibold text-slate-700 dark:text-white/65">{label}</p>
              <p className="mt-1 text-sm text-slate-400 dark:text-white/35">Coming in the next implementation step.</p>
            </div>
          ))}
        </div>
      </section>
    </div>
  );
}

export function CapabilityBuildingPage() {
  const navigate = useNavigate();
  const { i18n } = useTranslation();
  const { initiativeId } = useParams<{ initiativeId: string }>();
  const [searchParams] = useSearchParams();
  const queryClient = useQueryClient();
  const [editing, setEditing] = useState<InitiativeCapabilityDto | null | undefined>(undefined);
  const [selectedCapabilityId, setSelectedCapabilityId] = useState<string | null>(null);
  const [showArchived, setShowArchived] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const initiativeQuery = useQuery({
    queryKey: ['transformation-initiative', initiativeId],
    queryFn: () => getTransformationInitiativeById(initiativeId!),
    enabled: Boolean(initiativeId),
  });
  const workspaceQuery = useQuery({
    queryKey: ['capability-building', initiativeId],
    queryFn: () => getCapabilityBuildingWorkspace(initiativeId!),
    enabled: Boolean(initiativeId),
  });
  const planQuery = useQuery({
    queryKey: ['project-plan', initiativeId, i18n.language],
    queryFn: () => getProjectPlan(initiativeId!, i18n.language?.startsWith('en') ? 'en' : 'es'),
    enabled: Boolean(initiativeId),
  });

  const invalidate = () => {
    queryClient.invalidateQueries({ queryKey: ['capability-building', initiativeId] });
    queryClient.invalidateQueries({ queryKey: ['role-cards', initiativeId] });
  };
  const saveMutation = useMutation({
    mutationFn: (request: SaveInitiativeCapabilityRequest) => editing
      ? updateInitiativeCapability(editing.initiativeCapabilityId, request)
      : createInitiativeCapability(initiativeId!, request),
    onSuccess: (capability) => {
      setEditing(undefined);
      setSelectedCapabilityId(capability.initiativeCapabilityId);
      setError(null);
      invalidate();
    },
    onError: (cause: Error) => setError(cause.message),
  });
  const archiveMutation = useMutation({
    mutationFn: archiveInitiativeCapability,
    onSuccess: (capability) => {
      setSelectedCapabilityId(capability.initiativeCapabilityId);
      invalidate();
    },
    onError: (cause: Error) => setError(cause.message),
  });
  const restoreMutation = useMutation({
    mutationFn: restoreInitiativeCapability,
    onSuccess: (capability) => {
      setSelectedCapabilityId(capability.initiativeCapabilityId);
      invalidate();
    },
    onError: (cause: Error) => setError(cause.message),
  });
  const removeEngramMutation = useMutation({
    mutationFn: ({
      capability,
      engramId,
    }: {
      capability: InitiativeCapabilityDto;
      engramId: string;
    }) => updateInitiativeCapability(capability.initiativeCapabilityId, {
      name: capability.name,
      description: capability.description,
      status: capability.status === 'Active' ? 'Active' : 'Draft',
      expectedActionIds: capability.expectedActions
        .filter((action) => action.isAvailable)
        .map((action) => action.targetBehaviorId),
      engrams: capability.engrams
        .filter((engram) => engram.isAvailable && engram.engramId !== engramId)
        .map((engram) => ({
          engramId: engram.engramId,
          relationshipPurpose: engram.relationshipPurpose,
        })),
    }),
    onSuccess: (capability) => {
      setSelectedCapabilityId(capability.initiativeCapabilityId);
      invalidate();
    },
    onError: (cause: Error) => setError(cause.message),
  });

  const workspace = workspaceQuery.data;
  const capabilities = workspace?.capabilities.filter(
    (capability) => showArchived || capability.status !== 'Archived',
  ) ?? [];
  const selectedCapability = workspace?.capabilities.find(
    (capability) => capability.initiativeCapabilityId === selectedCapabilityId,
  ) ?? capabilities[0] ?? null;
  const initialExpectedActionId = searchParams.get('expectedActionId');
  const filteredAction = workspace?.expectedActions.find((x) => x.targetBehaviorId === initialExpectedActionId);

  const milestones = planQuery.data?.milestones ?? [];

  return (
    <div className="mx-auto max-w-7xl space-y-6">
      <button type="button" onClick={() => navigate(`/enterprise-evolution/initiatives/${initiativeId}`)} className="inline-flex items-center gap-1.5 text-sm font-medium text-slate-400 hover:text-slate-600 dark:hover:text-white/70">
        <ArrowLeft className="h-4 w-4" /> Initiative workspace
      </button>

      <header className="rounded-3xl border border-slate-200 bg-gradient-to-br from-white via-indigo-50/60 to-emerald-50/50 p-7 dark:border-white/10 dark:from-white/5 dark:via-indigo-500/5 dark:to-emerald-500/5">
        <div className="flex flex-wrap items-start justify-between gap-5">
          <div>
            <p className="flex items-center gap-2 text-sm font-semibold uppercase tracking-[0.16em] text-indigo-600 dark:text-indigo-300"><Layers3 className="h-4 w-4" /> Capabilities</p>
            <h1 className="mt-2 text-3xl font-semibold text-slate-900 dark:text-white">Capability Building</h1>
            <p className="mt-2 text-lg text-slate-600 dark:text-white/60">{initiativeQuery.data?.initiativeName ?? 'Change initiative'}</p>
            <div className="mt-3 flex flex-wrap gap-2 text-sm">
              <span className="rounded-full bg-white/80 px-3 py-1 font-medium text-slate-500 dark:bg-white/10 dark:text-white/50">{initiativeQuery.data?.initiativeNumber}</span>
              <span className="rounded-full bg-white/80 px-3 py-1 font-medium text-slate-500 dark:bg-white/10 dark:text-white/50">{initiativeQuery.data?.statusName}</span>
              <span className="rounded-full bg-white/80 px-3 py-1 font-medium text-slate-500 dark:bg-white/10 dark:text-white/50">{initiativeQuery.data?.lifecycleStageName}</span>
            </div>
          </div>
          <button type="button" onClick={() => setEditing(null)} className="inline-flex items-center gap-2 rounded-xl bg-indigo-600 px-4 py-3 text-sm font-semibold text-white shadow-lg shadow-indigo-500/20 hover:bg-indigo-700">
            <Plus className="h-4 w-4" /> Create capability
          </button>
        </div>
        <p className="mt-5 max-w-4xl text-base leading-7 text-slate-500 dark:text-white/50">
          Connect the capabilities required by the change with the EngramsIQ experiences intended to develop them.
        </p>
      </header>

      <div className="flex items-start gap-3 rounded-2xl border border-amber-200 bg-amber-50/70 p-4 text-sm leading-6 text-amber-800 dark:border-amber-400/20 dark:bg-amber-500/10 dark:text-amber-200">
        <ShieldCheck className="mt-0.5 h-5 w-5 shrink-0" />
        <p><span className="font-semibold">Coverage indicates configured relationships only.</span> It does not indicate sufficiency or demonstrated performance.</p>
      </div>

      {error && (
        <div className="flex items-start justify-between gap-3 rounded-2xl border border-rose-200 bg-rose-50 p-4 text-rose-700 dark:border-rose-400/20 dark:bg-rose-500/10 dark:text-rose-300">
          <span>{error}</span>
          <button type="button" onClick={() => setError(null)}><X className="h-4 w-4" /></button>
        </div>
      )}

      {filteredAction && (
        <div className="flex flex-wrap items-center justify-between gap-3 rounded-2xl border border-indigo-200 bg-indigo-50/70 p-4 dark:border-indigo-400/20 dark:bg-indigo-500/10">
          <p className="text-sm text-indigo-800 dark:text-indigo-200"><span className="font-semibold">Filtered from Organization:</span> {filteredAction.behaviorStatement}</p>
          <button type="button" onClick={() => navigate(`/enterprise-evolution/initiatives/${initiativeId}/capabilities`)} className="text-sm font-semibold text-indigo-600 hover:underline dark:text-indigo-300">Clear filter</button>
        </div>
      )}

      <section>
        <div className="mb-4">
          <h2 className="text-xl font-semibold text-slate-900 dark:text-white">Execute the plan</h2>
          <p className="mt-1 text-sm text-slate-500 dark:text-white/45">
            One card per Project Plan milestone. Open a milestone to work through its steps in order — a
            Capability can only be created once its enabling step unlocks.
          </p>
        </div>
        {planQuery.isPending ? (
          <div className="flex items-center justify-center py-10"><Loader2 className="h-6 w-6 animate-spin text-indigo-500" /></div>
        ) : milestones.length === 0 ? (
          <div className="rounded-3xl border border-dashed border-slate-300 bg-white p-8 text-center dark:border-white/15 dark:bg-white/5">
            <p className="text-base text-slate-500 dark:text-white/45">No Project Plan milestones yet.</p>
          </div>
        ) : (
          <div className="grid gap-3 lg:grid-cols-2">
            {milestones.map((milestone) => (
              <MilestoneCard
                key={milestone.projectMilestoneId}
                milestone={milestone}
                isSelected={false}
                onSelect={() =>
                  navigate(
                    `/enterprise-evolution/initiatives/${initiativeId}/capabilities/milestones/${milestone.projectMilestoneId}`,
                  )
                }
              />
            ))}
          </div>
        )}
      </section>


      {workspaceQuery.isPending ? (
        <div className="flex items-center justify-center py-20"><Loader2 className="h-8 w-8 animate-spin text-indigo-500" /></div>
      ) : workspace ? (
        <>

          <section>
            <div className="mb-4 flex flex-wrap items-end justify-between gap-3">
              <div>
                <h2 className="text-xl font-semibold text-slate-900 dark:text-white">Required capabilities</h2>
                <p className="mt-1 text-sm text-slate-500 dark:text-white/45">Initiative-level definitions for this Change Initiative.</p>
              </div>
              <label className="flex items-center gap-2 text-sm text-slate-500 dark:text-white/50">
                <input type="checkbox" checked={showArchived} onChange={(event) => setShowArchived(event.target.checked)} />
                Show archived
              </label>
            </div>
            {capabilities.length === 0 ? (
              <div className="rounded-3xl border border-dashed border-slate-300 bg-white p-12 text-center dark:border-white/15 dark:bg-white/5">
                <CircleAlert className="mx-auto h-9 w-9 text-slate-300" />
                <h3 className="mt-4 text-lg font-semibold text-slate-900 dark:text-white">No capabilities configured</h3>
                <p className="mt-2 text-base text-slate-500 dark:text-white/45">Create a capability and link it to one or more Expected Actions.</p>
              </div>
            ) : (
              <div className="grid gap-3 lg:grid-cols-2">
                {capabilities.map((capability) => {
                  const filteredByAction = initialExpectedActionId && capability.expectedActions.some((x) => x.targetBehaviorId === initialExpectedActionId);
                  return (
                    <button
                      key={capability.initiativeCapabilityId}
                      type="button"
                      onClick={() => setSelectedCapabilityId(capability.initiativeCapabilityId)}
                      className={`rounded-2xl border p-5 text-left transition ${
                        selectedCapability?.initiativeCapabilityId === capability.initiativeCapabilityId
                          ? 'border-indigo-400 bg-indigo-50/60 shadow-sm dark:bg-indigo-500/10'
                          : 'border-slate-200 bg-white hover:border-slate-300 dark:border-white/10 dark:bg-white/5'
                      } ${initialExpectedActionId && !filteredByAction ? 'opacity-45' : ''}`}
                    >
                      <div className="flex items-start justify-between gap-3">
                        <div>
                          <span className="text-xs font-semibold uppercase tracking-wider text-indigo-500">{capability.status}</span>
                          <h3 className="mt-1 text-lg font-semibold text-slate-900 dark:text-white">{capability.name}</h3>
                          <p className="mt-2 line-clamp-2 text-sm leading-6 text-slate-500 dark:text-white/45">{capability.description}</p>
                        </div>
                        <ChevronRight className="mt-1 h-5 w-5 shrink-0 text-slate-300" />
                      </div>
                      <div className="mt-4 flex flex-wrap gap-2 text-xs font-medium">
                        <span className="rounded-full bg-violet-50 px-2.5 py-1 text-violet-600 dark:bg-violet-500/15 dark:text-violet-300">{capability.expectedActions.length} Expected Actions</span>
                        <span className="rounded-full bg-emerald-50 px-2.5 py-1 text-emerald-600 dark:bg-emerald-500/15 dark:text-emerald-300">{capability.engrams.length} Engrams</span>
                        {capability.status === 'Draft' && <span className="rounded-full bg-amber-50 px-2.5 py-1 text-amber-700 dark:bg-amber-500/15 dark:text-amber-300">Not counted in coverage</span>}
                      </div>
                    </button>
                  );
                })}
              </div>
            )}
          </section>

          {selectedCapability && (
            <CapabilityDetail
              capability={selectedCapability}
              onEdit={() => setEditing(selectedCapability)}
              onArchive={() => {
                if (window.confirm(`Archive "${selectedCapability.name}"? Historical relationships will be preserved.`)) {
                  archiveMutation.mutate(selectedCapability.initiativeCapabilityId);
                }
              }}
              onRestore={() => restoreMutation.mutate(selectedCapability.initiativeCapabilityId)}
              onRemoveEngram={(engramId) => {
                if (!window.confirm('Remove this Engram relationship? The Engram content will not be changed.')) return;
                removeEngramMutation.mutate({ capability: selectedCapability, engramId });
              }}
              pending={
                archiveMutation.isPending
                || restoreMutation.isPending
                || removeEngramMutation.isPending
              }
            />
          )}
        </>
      ) : (
        <div className="rounded-2xl border border-rose-200 bg-rose-50 p-5 text-rose-700">Unable to load Capability Building.</div>
      )}

      {editing !== undefined && workspace && (
        <CapabilityFormDialog
          workspace={workspace}
          capability={editing}
          initialExpectedActionId={initialExpectedActionId}
          onClose={() => !saveMutation.isPending && setEditing(undefined)}
          onSaved={(request) => saveMutation.mutate(request)}
        />
      )}
      {saveMutation.isPending && (
        <div className="fixed bottom-5 right-5 flex items-center gap-2 rounded-xl bg-slate-900 px-4 py-3 text-sm font-semibold text-white shadow-xl">
          <Loader2 className="h-4 w-4 animate-spin" /> Saving capability…
        </div>
      )}
    </div>
  );
}
