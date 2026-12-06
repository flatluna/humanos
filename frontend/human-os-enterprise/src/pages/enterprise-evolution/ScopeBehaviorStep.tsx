import { useMemo, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  Building,
  Building2,
  Check,
  ChevronDown,
  ChevronUp,
  Cpu,
  ExternalLink,
  GitBranch,
  HelpCircle,
  MapPin,
  Pencil,
  Plus,
  ScanSearch,
  Shield,
  Sparkles,
  Target,
  Trash2,
  Users,
  UsersRound,
  Workflow,
  Wrench,
  X,
  type LucideIcon,
} from 'lucide-react';
import {
  analyzeRoleBehavior,
  createChangeScope,
  createChangeItem,
  createTargetBehavior,
  deleteChangeScope,
  deleteChangeItem,
  deleteTargetBehavior,
  listChangeItems,
  listChangeScopes,
  listTargetBehaviors,
  setChangeItemStatus,
  updateChangeScope,
  updateTargetBehavior,
  type ChangeItemDto,
  type ChangeItemTypeCode,
  type DepartmentCandidateProposalDto,
  type ProcessPolicyCandidateProposalDto,
  type ProposedChangeItemDto,
  type RoleCandidateProposalDto,
  type SaveChangeScopeRequest,
  type SaveTargetBehaviorRequest,
  type ScopeCascadeProposalDto,
  type TargetBehaviorCandidateDto,
  type TargetBehaviorDto,
  type TechnologyCandidateProposalDto,
} from '@/api/changeScopeBehaviorApi';
import { assistWithOrchestrator } from '@/api/changeNarrativeApi';
import { getDepartments, type DepartmentDto } from '@/api/orgStructureApi';
import { getJobRoles, type JobRoleDto } from '@/api/orgStructureApi';
import { getProcessDocuments, type ProcessDocumentListItemDto } from '@/api/processDocumentsApi';
import { getTechnologyApplications, type TechnologyApplicationSummaryDto } from '@/api/technologyApi';
import { SuccessMetricsStep } from './SuccessMetricsStep';

const inputClass =
  'mt-1 w-full rounded-lg border border-slate-200 bg-white px-3 py-2 text-sm text-slate-900 outline-none focus:border-brand-500 dark:border-white/10 dark:bg-white/5 dark:text-white';
const textareaClass = `${inputClass} min-h-[70px] resize-y`;
const labelClass = 'block text-xs font-medium text-slate-500 dark:text-white/50';
const selectClass = inputClass;

// Prefix prepended to a Tool scope row's reason/ScopeStatement (mirrors the
// `[Module: X]` and `[NEEDS VALIDATION]` bracket-tag convention elsewhere in
// this file) — lets a free-text Tool item share the ChangeScope table with
// catalog-backed Technology Application rows without a schema change.
const TOOL_TAG_PREFIX = '[Type: Tool] ';

// Prefix prepended to a Role or Department scope row's reason when it is an
// Implementation/Enabling relationship (helps build/configure/deploy the
// change) rather than Impacted (the role's/department's own day-to-day work
// changes). Absence of the tag means "Impacted" — the default and most
// common case. Same bracket-tag convention as TOOL_TAG_PREFIX.
const IMPLEMENTATION_RELATIONSHIP_TAG_PREFIX = '[Role: Implementation] ';

// Ref-table options — hardcoded to match the seeded codes/TypeIds (no generic
// ref-data REST API in this app; see TransformationInitiativeDetailPage's
// PRIORITY_OPTIONS for the established convention).
const SCOPE_TYPE_OPTIONS: Array<{ id: number; code: string; label: string }> = [
  { id: 1, code: 'PROCESS', label: 'Process' },
  { id: 2, code: 'POLICY', label: 'Policy' },
  { id: 3, code: 'TECHNOLOGY', label: 'Technology' },
  { id: 4, code: 'ORGANIZATION', label: 'Organization' },
  { id: 5, code: 'DEPARTMENT', label: 'Department' },
  { id: 6, code: 'ROLE', label: 'Role' },
  { id: 7, code: 'LOCATION', label: 'Location' },
  { id: 8, code: 'POPULATION', label: 'Population' },
  { id: 9, code: 'OTHER', label: 'Other' },
];

const INCLUSION_TYPE_OPTIONS: Array<{ id: number; code: string; label: string }> = [
  { id: 1, code: 'IN_SCOPE', label: 'In Scope' },
  { id: 2, code: 'OUT_OF_SCOPE', label: 'Out of Scope' },
  { id: 3, code: 'TO_BE_CONFIRMED', label: 'To Be Confirmed' },
];

// Icon + color per ScopeTypeCode — matches the pill/icon style
// established in NarrativeStep.tsx's sub-tabs.
const TYPE_STYLE: Record<string, { icon: LucideIcon; color: string }> = {
  PROCESS: { icon: Workflow, color: 'indigo' },
  POLICY: { icon: Shield, color: 'rose' },
  TECHNOLOGY: { icon: Cpu, color: 'sky' },
  ORGANIZATION: { icon: Building2, color: 'amber' },
  DEPARTMENT: { icon: Building, color: 'teal' },
  ROLE: { icon: Users, color: 'violet' },
  LOCATION: { icon: MapPin, color: 'orange' },
  POPULATION: { icon: UsersRound, color: 'fuchsia' },
  CAPABILITY: { icon: Sparkles, color: 'emerald' },
  METRIC: { icon: ScanSearch, color: 'cyan' },
  COMMUNICATION: { icon: Users, color: 'pink' },
  CULTURE: { icon: UsersRound, color: 'purple' },
  OTHER: { icon: HelpCircle, color: 'slate' },
};

function typeStyle(code: string) {
  return TYPE_STYLE[code] ?? TYPE_STYLE.OTHER;
}

const TYPE_BADGE_CLASS: Record<string, string> = {
  indigo: 'bg-indigo-100 text-indigo-700 dark:bg-indigo-500/15 dark:text-indigo-300',
  rose: 'bg-rose-100 text-rose-700 dark:bg-rose-500/15 dark:text-rose-300',
  sky: 'bg-sky-100 text-sky-700 dark:bg-sky-500/15 dark:text-sky-300',
  amber: 'bg-amber-100 text-amber-700 dark:bg-amber-500/15 dark:text-amber-300',
  teal: 'bg-teal-100 text-teal-700 dark:bg-teal-500/15 dark:text-teal-300',
  violet: 'bg-violet-100 text-violet-700 dark:bg-violet-500/15 dark:text-violet-300',
  orange: 'bg-orange-100 text-orange-700 dark:bg-orange-500/15 dark:text-orange-300',
  fuchsia: 'bg-fuchsia-100 text-fuchsia-700 dark:bg-fuchsia-500/15 dark:text-fuchsia-300',
  emerald: 'bg-emerald-100 text-emerald-700 dark:bg-emerald-500/15 dark:text-emerald-300',
  cyan: 'bg-cyan-100 text-cyan-700 dark:bg-cyan-500/15 dark:text-cyan-300',
  pink: 'bg-pink-100 text-pink-700 dark:bg-pink-500/15 dark:text-pink-300',
  purple: 'bg-purple-100 text-purple-700 dark:bg-purple-500/15 dark:text-purple-300',
  slate: 'bg-slate-200 text-slate-600 dark:bg-white/10 dark:text-white/60',
};

// The "Scope boundaries" tab is split into 4 category sub-tabs, each a simple
// "pick the exact existing record, add it as in-scope" combo box — no generic
// free-type/in-out-of-scope controls, per the user's simplified design.
type ScopeSubTab = 'processes' | 'applications' | 'departments' | 'roles';

// Step 0: "What changes does this initiative originate?" — a separate concept
// from the Scope sub-tabs above (cm.ChangeItem, not cm.ChangeScope). Lets the
// platform trace Scope rows (Process/Application/Department/Role/etc.) back
// to the specific discrete change that originated them, since a single
// Narrative commonly originates several changes of different natures at once
// (e.g. 2 Processes AND 5 Applications AND a Job role update simultaneously).
const CHANGE_ITEM_TYPE_OPTIONS: Array<{ code: ChangeItemTypeCode; labelKey: string; color: string }> = [
  { code: 'PROCESS', labelKey: 'enterpriseEvolution.initiatives.wizard.scope.changes.types.process', color: 'indigo' },
  { code: 'APPLICATION', labelKey: 'enterpriseEvolution.initiatives.wizard.scope.changes.types.application', color: 'sky' },
  { code: 'TOOL', labelKey: 'enterpriseEvolution.initiatives.wizard.scope.changes.types.tool', color: 'cyan' },
  { code: 'JOB_ROLE', labelKey: 'enterpriseEvolution.initiatives.wizard.scope.changes.types.jobRole', color: 'violet' },
  { code: 'BEHAVIOR', labelKey: 'enterpriseEvolution.initiatives.wizard.scope.changes.types.behavior', color: 'pink' },
  { code: 'MINDSET', labelKey: 'enterpriseEvolution.initiatives.wizard.scope.changes.types.mindset', color: 'purple' },
  { code: 'REPORTING', labelKey: 'enterpriseEvolution.initiatives.wizard.scope.changes.types.reporting', color: 'amber' },
  { code: 'PERFORMANCE_REVIEW', labelKey: 'enterpriseEvolution.initiatives.wizard.scope.changes.types.performanceReview', color: 'emerald' },
  { code: 'COMPENSATION', labelKey: 'enterpriseEvolution.initiatives.wizard.scope.changes.types.compensation', color: 'orange' },
  { code: 'LOCATION', labelKey: 'enterpriseEvolution.initiatives.wizard.scope.changes.types.location', color: 'rose' },
];

function changeItemTypeLabelKey(code: string): string {
  return CHANGE_ITEM_TYPE_OPTIONS.find((o) => o.code === code)?.labelKey ?? code;
}

// A Process/Policy card should read "Process Name: X", an Application/Tool
// card "System Name: X" — makes explicit WHAT kind of real record the title
// refers to, instead of a bare, ambiguous name.
function changeItemTitlePrefix(changeTypeCode: string): string | null {
  if (changeTypeCode === 'PROCESS' || changeTypeCode === 'POLICY') return 'Process Name:';
  if (changeTypeCode === 'APPLICATION' || changeTypeCode === 'TOOL') return 'System Name:';
  return null;
}

// Best-effort fallback to surface the module name for already-saved change
// items (which don't persist a dedicated module field) by reading it back out
// of the "... the X module ..." phrasing the agent is instructed to use.
function extractModuleNameFromReason(reasonStatement: string): string | null {
  const match = reasonStatement.match(/\bthe ([A-Z][\w\s&/.-]*?) module\b/);
  return match ? match[1].trim() : null;
}

function changeItemTypeColor(code: string): string {
  return CHANGE_ITEM_TYPE_OPTIONS.find((o) => o.code === code)?.color ?? 'slate';
}

// Candidate/change-item reason text is authored as "Before: ... Now: ..." —
// split it into its two halves so each can be visually highlighted (yellow)
// and separated, instead of rendering as one dense paragraph.
function splitBeforeNow(text: string): { before: string; now: string } | null {
  const match = text.match(/^\s*Before:\s*(.*?)\s*Now:\s*(.*)$/is);
  if (!match) return null;
  return { before: match[1].trim(), now: match[2].trim() };
}

function BeforeNowText({ text, className }: { text: string; className?: string }) {
  const parsed = splitBeforeNow(text);
  if (!parsed) {
    return <span className={className}>{text}</span>;
  }
  return (
    <span className={`block space-y-1 ${className ?? ''}`}>
      <span className="block">
        <span className="rounded bg-yellow-200 px-1 py-0.5 font-semibold dark:bg-yellow-500/30 dark:text-yellow-100">Before:</span>{' '}
        {parsed.before}
      </span>
      <span className="block">
        <span className="rounded bg-yellow-200 px-1 py-0.5 font-semibold dark:bg-yellow-500/30 dark:text-yellow-100">Now:</span>{' '}
        {parsed.now}
      </span>
    </span>
  );
}

const SCOPE_SUB_TABS: Array<{ key: ScopeSubTab; icon: LucideIcon; color: string; labelKey: string }> = [
  { key: 'processes', icon: Workflow, color: 'indigo', labelKey: 'enterpriseEvolution.initiatives.wizard.scopeAndMetrics.subSteps.processes.title' },
  { key: 'applications', icon: Cpu, color: 'sky', labelKey: 'enterpriseEvolution.initiatives.wizard.scopeAndMetrics.subSteps.systemsAndTools.title' },
  { key: 'departments', icon: Building, color: 'teal', labelKey: 'enterpriseEvolution.initiatives.wizard.scopeAndMetrics.subSteps.departments.title' },
  { key: 'roles', icon: Users, color: 'violet', labelKey: 'enterpriseEvolution.initiatives.wizard.scopeAndMetrics.subSteps.roles.title' },
];

const SCOPE_SUB_TAB_TYPE_CODES: Record<ScopeSubTab, string[]> = {
  processes: ['PROCESS', 'POLICY'],
  applications: ['TECHNOLOGY'],
  departments: ['DEPARTMENT'],
  roles: ['ROLE'],
};

// Each scope category has its own "title" / "reason" label copy (e.g. a Role
// row should read "Role: X" / "Why is this role affected?", not the
// Process/Policy wording) — this maps a row's scopeTypeCode to the right i18n keys.
function scopeItemLabelKeys(scopeTypeCode: string, isImplementationRelationshipRow = false): { titleKey: string; reasonKey: string } {
  switch (scopeTypeCode) {
    case 'TECHNOLOGY':
      return {
        titleKey: 'enterpriseEvolution.initiatives.wizard.scope.subTabs.applicationTag',
        reasonKey: 'enterpriseEvolution.initiatives.wizard.scope.subTabs.applicationReasonLabel',
      };
    case 'DEPARTMENT':
      return {
        titleKey: 'enterpriseEvolution.initiatives.wizard.scope.subTabs.departmentTag',
        reasonKey: isImplementationRelationshipRow
          ? 'enterpriseEvolution.initiatives.wizard.scope.subTabs.departmentImplementationReasonLabel'
          : 'enterpriseEvolution.initiatives.wizard.scope.subTabs.departmentReasonLabel',
      };
    case 'ROLE':
      return {
        titleKey: 'enterpriseEvolution.initiatives.wizard.scope.subTabs.roleTag',
        reasonKey: isImplementationRelationshipRow
          ? 'enterpriseEvolution.initiatives.wizard.scope.subTabs.roleImplementationReasonLabel'
          : 'enterpriseEvolution.initiatives.wizard.scope.subTabs.roleReasonLabel',
      };
    default:
      return {
        titleKey: 'enterpriseEvolution.initiatives.wizard.scope.subTabs.processLabel',
        reasonKey: 'enterpriseEvolution.initiatives.wizard.scope.subTabs.reasonLabel',
      };
  }
}

function TypeBadge({ code }: { code: string }) {
  const style = typeStyle(code);
  const Icon = style.icon;
  return (
    <span
      className={`inline-flex items-center gap-1 rounded px-1.5 py-0.5 text-[10px] font-semibold ${TYPE_BADGE_CLASS[style.color]}`}
    >
      <Icon className="h-3 w-3" />
      {code}
    </span>
  );
}

function scopeTypeIdFromCode(code: string): number {
  return SCOPE_TYPE_OPTIONS.find((o) => o.code === code)?.id ?? SCOPE_TYPE_OPTIONS[0].id;
}

function inclusionTypeIdFromCode(code: string): number {
  return INCLUSION_TYPE_OPTIONS.find((o) => o.code === code)?.id ?? INCLUSION_TYPE_OPTIONS[2].id;
}

interface ScopeBehaviorStepProps {
  initiativeId: string;
  tenantId?: string;
}

/** Step 3 of the wizard: Scope boundaries (cm.ChangeScope) and Target Behaviors
 * (cm.TargetBehavior) — Layer 3 "Map the Process & Role Impact" of the Nine-Layer
 * Change Framework. Each row is saved individually (no draft-form submit like
 * Narrative); "Ask Process & Role Impact Agent" stages editable proposals the
 * user adds one at a time. */
export function ScopeBehaviorStep({ initiativeId, tenantId }: ScopeBehaviorStepProps) {
  const { t, i18n } = useTranslation();
  const queryClient = useQueryClient();

  // "Ask Process & Policy Agent" (Processes & Policies sub-tab only) — recommends
  // ONLY existing Process/Policy records as change candidates, with a reason.
  const [processCandidates, setProcessCandidates] = useState<ProcessPolicyCandidateProposalDto['candidates']>([]);

  // "Ask Technology/Applications Agent" (Applications sub-tab only) — recommends
  // ONLY existing Technology Application records as change candidates, with a reason.
  const [technologyCandidates, setTechnologyCandidates] = useState<TechnologyCandidateProposalDto['candidates']>([]);

  // "Ask Departments Agent" (Departments sub-tab only) — recommends ONLY existing
  // Department records as change candidates, grounded in the Processes/Applications
  // already in scope, with a reason.
  const [departmentCandidates, setDepartmentCandidates] = useState<DepartmentCandidateProposalDto['candidates']>([]);

  // "Ask Roles Agent" (Roles affected sub-tab only) — recommends ONLY existing Job
  // Role records as change candidates, grounded in the Processes/Applications/
  // Departments already in scope, with a reason.
  const [roleCandidates, setRoleCandidates] = useState<RoleCandidateProposalDto['candidates']>([]);

  // The redesigned Scope + Metrics step is one linear, skippable 5-step
  // sub-wizard: Processes & Policies, Systems & Tools, Departments, Roles
  // affected, then Success Metrics (SuccessMetricsStep embedded as step 5).
  type WizardStep = 'changes' | ScopeSubTab | 'metrics';
  const [scopeSubTab, setScopeSubTab] = useState<WizardStep>('changes');

  // Step 0 "What changes does this initiative originate?" (cm.ChangeItem) —
  // "Ask Change Discovery Agent" reads the whole approved Narrative once and
  // proposes the complete, mixed-type list of discrete changes it originates.
  const [changeItemCandidatesError, setChangeItemCandidatesError] = useState<string | null>(null);
  const [changeItemCandidates, setChangeItemCandidates] = useState<ProposedChangeItemDto[]>([]);

  // Processes/Policies sub-tab: a single combo box listing both Business
  // Processes and Policies — picking one always adds it as In Scope (no
  // type/inclusion selectors, per the simplified design).
  const [newProcessPolicyRefId, setNewProcessPolicyRefId] = useState('');
  const [newProcessPolicyReason, setNewProcessPolicyReason] = useState('');
  // "Add another process/policy" lives in a modal (opened on demand) instead
  // of an always-visible inline form, so it's never confused with the
  // existing saved scope row(s) shown above it.
  const [isAddProcessModalOpen, setIsAddProcessModalOpen] = useState(false);

  // Applications sub-tab: same simplified design, combo box over the real
  // Technology Applications inventory. Module is optional but strongly
  // encouraged — narrows the scope item to a specific registered module
  // instead of the whole application (see "no tan global" feedback).
  const [newTechnologyRefId, setNewTechnologyRefId] = useState('');
  const [newTechnologyModuleId, setNewTechnologyModuleId] = useState('');
  const [newTechnologyReason, setNewTechnologyReason] = useState('');

  // Departments sub-tab: same simplified design, combo box over the real
  // Departments inventory.
  const [newDepartmentRefId, setNewDepartmentRefId] = useState('');
  const [newDepartmentReason, setNewDepartmentReason] = useState('');

  // Roles affected sub-tab: same simplified design, combo box over the real
  // Job Roles inventory.
  const [newRoleRefId, setNewRoleRefId] = useState('');
  const [newRoleReason, setNewRoleReason] = useState('');

  // Applications sub-tab: "Application" vs "Tool" toggle — Tools are a
  // lightweight free-text entry (no catalog/agent), tagged with a
  // `[Type: Tool]` ScopeStatement prefix (see TOOL_TAG_PREFIX).
  const [newTechnologyItemType, setNewTechnologyItemType] = useState<'application' | 'tool'>('application');
  const [isAddTechnologyModalOpen, setIsAddTechnologyModalOpen] = useState(false);
  const [newToolTitle, setNewToolTitle] = useState('');
  const [newToolToday, setNewToolToday] = useState('');
  const [newToolTomorrow, setNewToolTomorrow] = useState('');


  // Per-role, per-dimension "Ask Behavior Agent" candidate for the Critical
  // behaviors dimension specifically, keyed by changeScopeId — reuses the
  // same agent/response shape as the legacy Target Behaviors tab.
  const [dimensionCandidates, setDimensionCandidates] = useState<Record<string, TargetBehaviorCandidateDto[]>>({});
  const [behaviorAnalyzeError, setBehaviorAnalyzeError] = useState<string | null>(null);

  // Inline "edit reason" for a saved scope row (Processes & Policies etc. store
  // scopeStatement as "{Title}: {reason}" — editing only touches the reason part).
  const [editingScopeId, setEditingScopeId] = useState<string | null>(null);
  const [editScopeReasonDraft, setEditScopeReasonDraft] = useState('');
  // Current state only applies to PROCESS/POLICY scope rows; always
  // human-authored (never AI-suggested) — the "future state" is the existing
  // reason/scopeStatement field above.
  const [editScopeCurrentStateDraft, setEditScopeCurrentStateDraft] = useState('');
  // Lets the user re-point a PROCESS/POLICY scope row at a different
  // business-process record (e.g. picked the wrong process, or the real
  // process didn't exist yet when the scope was first created).
  const [editScopeReferenceIdDraft, setEditScopeReferenceIdDraft] = useState('');

  const language = i18n.language?.startsWith('en') ? 'en' : 'es';

  const scopesQuery = useQuery({
    queryKey: ['change-scopes', initiativeId],
    queryFn: () => listChangeScopes(initiativeId),
    enabled: Boolean(initiativeId),
  });

  const changeItemsQuery = useQuery({
    queryKey: ['change-items', initiativeId],
    queryFn: () => listChangeItems(initiativeId),
    enabled: Boolean(initiativeId),
  });

  const behaviorsQuery = useQuery({
    queryKey: ['target-behaviors', initiativeId],
    queryFn: () => listTargetBehaviors(initiativeId),
    enabled: Boolean(initiativeId),
  });

  const jobRolesQuery = useQuery({
    queryKey: ['job-roles', tenantId],
    queryFn: () => getJobRoles(tenantId!),
    enabled: Boolean(tenantId),
  });

  const jobRoles = jobRolesQuery.data ?? [];

  // Real inventories so the user can pick an exact existing Business
  // Process/Policy/Technology Application as a scope item's reference.
  const processDocsQuery = useQuery({
    queryKey: ['process-documents', tenantId],
    queryFn: () => getProcessDocuments(tenantId),
    enabled: Boolean(tenantId),
  });

  const processDocs: ProcessDocumentListItemDto[] = processDocsQuery.data ?? [];

  // Applications sub-tab inventory: the tenant's real Technology Applications.
  const technologyAppsQuery = useQuery({
    queryKey: ['technology-applications', tenantId],
    queryFn: () => getTechnologyApplications(tenantId!),
    enabled: Boolean(tenantId),
  });

  const technologyApps: TechnologyApplicationSummaryDto[] = technologyAppsQuery.data ?? [];
  const selectedTechnology = technologyApps.find((a) => a.technologyApplicationId === newTechnologyRefId) ?? null;
  const selectedTechnologyModule = selectedTechnology?.modules.find((m) => m.technologyApplicationModuleId === newTechnologyModuleId) ?? null;

  // Departments sub-tab inventory: the tenant's real Departments.
  const departmentsQuery = useQuery({
    queryKey: ['departments', tenantId],
    queryFn: () => getDepartments(tenantId!),
    enabled: Boolean(tenantId),
  });

  const departments: DepartmentDto[] = departmentsQuery.data ?? [];
  const selectedDepartment = departments.find((d) => d.departmentId === newDepartmentRefId) ?? null;

  // Roles affected sub-tab inventory: reuses the tenant's real Job Roles,
  // already fetched above as jobRoles.
  const selectedRole = jobRoles.find((r) => r.jobRoleId === newRoleRefId) ?? null;

  // Processes/Policies sub-tab inventory: both document types in one combo,
  // tagged so the Add button can set the right ScopeType automatically.
  const processPolicyOptions: Array<{ id: string; title: string; typeCode: 'PROCESS' | 'POLICY' }> = processDocs.map((p) => ({
    id: p.processDocumentId,
    title: p.title,
    typeCode: p.documentType === 'Policy' ? 'POLICY' : 'PROCESS',
  }));
  const selectedProcessPolicy = processPolicyOptions.find((o) => o.id === newProcessPolicyRefId) ?? null;

  const scopeCascadeMutation = useMutation({
    mutationFn: () => assistWithOrchestrator<ScopeCascadeProposalDto>(initiativeId, 'scope-cascade', language),
    onSuccess: (result) => {
      setProcessCandidates(result.proposal.processes);
      setTechnologyCandidates(result.proposal.applications);
      setDepartmentCandidates(result.proposal.departments);
      setRoleCandidates(result.proposal.roles);
      setChangeItemCandidatesError(null);
    },
    onError: (error: unknown) => {
      setChangeItemCandidatesError(error instanceof Error ? error.message : t('common.unexpectedError'));
    },
  });

  const createChangeItemMutation = useMutation({
    mutationFn: (body: { changeTypeCode: ChangeItemTypeCode; title: string; reasonStatement: string }) =>
      createChangeItem(initiativeId, body),
    onSuccess: () => void queryClient.invalidateQueries({ queryKey: ['change-items', initiativeId] }),
  });

  const setChangeItemStatusMutation = useMutation({
    mutationFn: ({ changeItemId, statusCode }: { changeItemId: string; statusCode: 'CONFIRMED' | 'REJECTED' }) =>
      setChangeItemStatus(changeItemId, statusCode),
    onSuccess: () => void queryClient.invalidateQueries({ queryKey: ['change-items', initiativeId] }),
  });

  const deleteChangeItemMutation = useMutation({
    mutationFn: (changeItemId: string) => deleteChangeItem(changeItemId),
    onSuccess: () => void queryClient.invalidateQueries({ queryKey: ['change-items', initiativeId] }),
  });

  const createScopeMutation = useMutation({
    mutationFn: (body: SaveChangeScopeRequest) => createChangeScope(initiativeId, body),
    onSuccess: () => void queryClient.invalidateQueries({ queryKey: ['change-scopes', initiativeId] }),
  });

  const deleteScopeMutation = useMutation({
    mutationFn: (id: string) => deleteChangeScope(id),
    onSuccess: () => void queryClient.invalidateQueries({ queryKey: ['change-scopes', initiativeId] }),
  });

  const updateScopeMutation = useMutation({
    mutationFn: ({ changeScopeId, body }: { changeScopeId: string; body: SaveChangeScopeRequest }) =>
      updateChangeScope(changeScopeId, body),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['change-scopes', initiativeId] });
      setEditingScopeId(null);
    },
  });

  const createBehaviorMutation = useMutation({
    mutationFn: (body: SaveTargetBehaviorRequest) => createTargetBehavior(initiativeId, body),
    onSuccess: () => void queryClient.invalidateQueries({ queryKey: ['target-behaviors', initiativeId] }),
  });

  const analyzeRoleBehaviorMutation = useMutation({
    mutationFn: (changeScopeId: string) => analyzeRoleBehavior(changeScopeId, language),
    onSuccess: (result) => {
      setDimensionCandidates((m) => ({ ...m, [result.changeScopeId]: result.candidates }));
      setBehaviorAnalyzeError(null);
    },
    onError: (error: unknown) => {
      setBehaviorAnalyzeError(error instanceof Error ? error.message : t('common.unexpectedError'));
    },
  });

  const deleteBehaviorMutation = useMutation({
    mutationFn: (id: string) => deleteTargetBehavior(id),
    onSuccess: () => void queryClient.invalidateQueries({ queryKey: ['target-behaviors', initiativeId] }),
  });

  const updateBehaviorMutation = useMutation({
    mutationFn: ({ targetBehaviorId, body }: { targetBehaviorId: string; body: SaveTargetBehaviorRequest }) =>
      updateTargetBehavior(targetBehaviorId, body),
    onSuccess: () => void queryClient.invalidateQueries({ queryKey: ['target-behaviors', initiativeId] }),
  });

  // BehaviorCode is an internal identifier not shown in the simplified form
  // (Actor role / Target behavior only) — generated as a short random suffix
  // rather than "count existing + 1", because the unique index on
  // (NarrativeVersionId, BehaviorCode) applies even to soft-deleted rows: once
  // any behavior is deleted, counting only the currently-visible list can
  // regenerate an already-used code and the save fails with a 500 (duplicate
  // key). A random suffix can never collide with a prior, now-invisible code.
  const nextBehaviorCode = () => `B-${Math.random().toString(36).slice(2, 10)}`;

  const addProcessPolicyScope = () => {
    if (!selectedProcessPolicy || !newProcessPolicyReason.trim()) return;
    createScopeMutation.mutate({
      scopeTypeId: scopeTypeIdFromCode(selectedProcessPolicy.typeCode),
      inclusionTypeId: inclusionTypeIdFromCode('IN_SCOPE'),
      scopeStatement: `${selectedProcessPolicy.title}: ${newProcessPolicyReason.trim()}`,
      referenceId: selectedProcessPolicy.id,
    });
    setNewProcessPolicyRefId('');
    setNewProcessPolicyReason('');
    setIsAddProcessModalOpen(false);
  };

  const addProcessCandidate = (candidate: ProcessPolicyCandidateProposalDto['candidates'][number]) => {
    createScopeMutation.mutate({
      scopeTypeId: scopeTypeIdFromCode(candidate.typeCode === 'Policy' ? 'POLICY' : 'PROCESS'),
      inclusionTypeId: inclusionTypeIdFromCode('IN_SCOPE'),
      scopeStatement: `${candidate.title}: ${candidate.whatChanges || candidate.reasonStatement}`,
      currentStateStatement: candidate.whyItChanges || null,
      referenceId: candidate.referenceId,
    });
    setProcessCandidates((prev) => prev.filter((c) => c.referenceId !== candidate.referenceId));
  };

  const addChangeItemCandidate = (index: number) => {
    const candidate = changeItemCandidates[index];
    if (!candidate) return;
    createChangeItemMutation.mutate(
      {
        changeTypeCode: candidate.changeTypeCode,
        title: candidate.title,
        reasonStatement: candidate.reasonStatement,
      },
      {
        onSuccess: (createdChangeItem) => {
          // Process/Application changes also need a cm.ChangeScope row (tabs
          // 2/3) — that's the only thing the Department/Role cascade agents
          // (tabs 4/5) read to know which processes/apps are in scope.
          // Without this, confirming a change here never surfaces downstream
          // role/department impact, even though the data is right there.
          const parsed = splitBeforeNow(candidate.reasonStatement);
          const scopeTypeCode =
            candidate.changeTypeCode === 'PROCESS'
              ? 'PROCESS'
              : candidate.changeTypeCode === 'APPLICATION' || candidate.changeTypeCode === 'TOOL'
                ? 'TECHNOLOGY'
                : null;
          if (scopeTypeCode) {
            createScopeMutation.mutate({
              scopeTypeId: scopeTypeIdFromCode(scopeTypeCode),
              inclusionTypeId: inclusionTypeIdFromCode('IN_SCOPE'),
              scopeStatement: `${candidate.title}: ${parsed?.now ?? candidate.reasonStatement}`,
              currentStateStatement: scopeTypeCode === 'PROCESS' ? (parsed?.before ?? null) : null,
              referenceId: candidate.matchedReferenceId,
              changeItemId: createdChangeItem.changeItemId,
            });
          }
        },
      },
    );
    setChangeItemCandidates((prev) => prev.filter((_, i) => i !== index));
  };

  const addTechnologyScope = () => {
    if (!selectedTechnology || !newTechnologyReason.trim()) return;
    const moduleTag = selectedTechnologyModule ? `[Module: ${selectedTechnologyModule.name}] ` : '';
    createScopeMutation.mutate({
      scopeTypeId: scopeTypeIdFromCode('TECHNOLOGY'),
      inclusionTypeId: inclusionTypeIdFromCode('IN_SCOPE'),
      scopeStatement: `${selectedTechnology.name}: ${moduleTag}${newTechnologyReason.trim()}`,
      referenceId: selectedTechnology.technologyApplicationId,
    });
    setNewTechnologyRefId('');
    setNewTechnologyModuleId('');
    setNewTechnologyReason('');
    setIsAddTechnologyModalOpen(false);
  };

  // Tools are a lightweight free-text alternative to the Technology
  // Application catalog combo — no catalog entry, no agent suggestion, just a
  // title + Today/Tomorrow pair. Tagged with TOOL_TAG_PREFIX (mirrors the
  // `[Module: X]` convention above) so saved rows can show a distinct "Tool"
  // badge and so splitScopeStatement()/isToolRow() can parse it back out.
  const addToolScope = () => {
    if (!newToolTitle.trim()) return;
    createScopeMutation.mutate({
      scopeTypeId: scopeTypeIdFromCode('TECHNOLOGY'),
      inclusionTypeId: inclusionTypeIdFromCode('IN_SCOPE'),
      scopeStatement: `${newToolTitle.trim()}: ${TOOL_TAG_PREFIX}${newToolTomorrow.trim()}`,
      currentStateStatement: newToolToday.trim() || null,
      referenceId: null,
    });
    setNewToolTitle('');
    setNewToolToday('');
    setNewToolTomorrow('');
    setIsAddTechnologyModalOpen(false);
  };

  const addTechnologyCandidate = (index: number) => {
    const candidate = technologyCandidates[index];
    if (!candidate) return;
    const moduleTag = candidate.moduleName ? `[Module: ${candidate.moduleName}] ` : '';
    createScopeMutation.mutate({
      scopeTypeId: scopeTypeIdFromCode('TECHNOLOGY'),
      inclusionTypeId: inclusionTypeIdFromCode('IN_SCOPE'),
      scopeStatement: `${candidate.title}: ${candidate.assessmentStatusCode === 'ReviewRequired' ? '[Review required] ' : ''}${moduleTag}${candidate.reasonStatement}`,
      referenceId: candidate.referenceId,
    });
    setTechnologyCandidates((prev) => prev.filter((_, i) => i !== index));
  };

  const addDepartmentScope = () => {
    if (!selectedDepartment || !newDepartmentReason.trim()) return;
    createScopeMutation.mutate({
      scopeTypeId: scopeTypeIdFromCode('DEPARTMENT'),
      inclusionTypeId: inclusionTypeIdFromCode('IN_SCOPE'),
      scopeStatement: `${selectedDepartment.name}: ${newDepartmentReason.trim()}`,
      referenceId: selectedDepartment.departmentId,
    });
    setNewDepartmentRefId('');
    setNewDepartmentReason('');
  };

  const addDepartmentCandidate = (index: number) => {
    const candidate = departmentCandidates[index];
    if (!candidate) return;
    createScopeMutation.mutate({
      scopeTypeId: scopeTypeIdFromCode('DEPARTMENT'),
      inclusionTypeId: inclusionTypeIdFromCode('IN_SCOPE'),
      scopeStatement: `${candidate.title}: ${candidate.reasonStatement}`,
      referenceId: candidate.referenceId,
    });
    setDepartmentCandidates((prev) => prev.filter((_, i) => i !== index));
  };

  const addRoleScope = () => {
    if (!selectedRole || !newRoleReason.trim()) return;
    createScopeMutation.mutate({
      scopeTypeId: scopeTypeIdFromCode('ROLE'),
      inclusionTypeId: inclusionTypeIdFromCode('IN_SCOPE'),
      scopeStatement: `${selectedRole.title}: ${newRoleReason.trim()}`,
      referenceId: selectedRole.jobRoleId,
    });
    setNewRoleRefId('');
    setNewRoleReason('');
  };

  const addRoleCandidate = (index: number) => {
    const candidate = roleCandidates[index];
    if (!candidate) return;
    createScopeMutation.mutate({
      scopeTypeId: scopeTypeIdFromCode('ROLE'),
      inclusionTypeId: inclusionTypeIdFromCode('IN_SCOPE'),
      scopeStatement: `${candidate.title}: ${candidate.reasonStatement}`,
      referenceId: candidate.referenceId,
    });
    setRoleCandidates((prev) => prev.filter((_, i) => i !== index));
  };

  // scopeStatement is stored as "{Title}: {reason}" for referenceable types
  // (PROCESS/POLICY/TECHNOLOGY/DEPARTMENT/ROLE) — split for display/editing;
  // non-referenceable rows (ORGANIZATION/LOCATION/...) have no title part, so
  // reason = whole string. Tool rows (no catalog referenceId) use the same
  // "{Title}: {reason}" shape but with reason prefixed by TOOL_TAG_PREFIX,
  // which is stripped here before display (see isToolRow()).
  const splitScopeStatement = (row: { scopeTypeCode: string; scopeStatement: string } ) => {
    const isReferenceable = ['PROCESS', 'POLICY', 'TECHNOLOGY', 'DEPARTMENT', 'ROLE'].includes(row.scopeTypeCode);
    if (!isReferenceable) return { title: null as string | null, reason: row.scopeStatement };
    const sepIndex = row.scopeStatement.indexOf(': ');
    if (sepIndex === -1) return { title: null as string | null, reason: row.scopeStatement };
    const title = row.scopeStatement.slice(0, sepIndex);
    const rawReason = row.scopeStatement.slice(sepIndex + 2);
    const reason = rawReason.startsWith(TOOL_TAG_PREFIX)
      ? rawReason.slice(TOOL_TAG_PREFIX.length)
      : rawReason.startsWith(IMPLEMENTATION_RELATIONSHIP_TAG_PREFIX)
        ? rawReason.slice(IMPLEMENTATION_RELATIONSHIP_TAG_PREFIX.length)
        : rawReason;
    return { title, reason };
  };

  // A Tool scope row has no catalog referenceId and its reason carries the
  // `[Type: Tool] ` tag — used to render the amber "Tool" badge and to widen
  // the Today/Tomorrow display (normally Process/Policy-only) to Tool rows too.
  const isToolRow = (row: { scopeTypeCode: string; referenceId: string | null; scopeStatement: string }): boolean =>
    row.scopeTypeCode === 'TECHNOLOGY' && !row.referenceId && row.scopeStatement.includes(`: ${TOOL_TAG_PREFIX}`);

  // A Role or Department scope row is "Implementation/Enabling" (owns/builds/
  // configures/deploys the change) when its reason carries the
  // `[Role: Implementation] ` tag; absence of the tag means "Impacted" (its
  // own day-to-day work/operations change) — the default and most common case.
  const isImplementationRelationship = (row: { scopeTypeCode: string; scopeStatement: string }): boolean =>
    (row.scopeTypeCode === 'ROLE' || row.scopeTypeCode === 'DEPARTMENT') &&
    row.scopeStatement.includes(`: ${IMPLEMENTATION_RELATIONSHIP_TAG_PREFIX}`);

  const startEditScopeReason = (row: { changeScopeId: string; scopeTypeCode: string; scopeStatement: string; currentStateStatement?: string | null; referenceId: string | null }) => {
    setEditingScopeId(row.changeScopeId);
    setEditScopeReasonDraft(splitScopeStatement(row).reason);
    setEditScopeCurrentStateDraft(row.currentStateStatement ?? '');
    setEditScopeReferenceIdDraft(row.referenceId ?? '');
  };

  // Where to send the user to view the real record a scope row references —
  // one route per referenceable ScopeTypeCode (null when there's nothing to link to).
  const viewRecordUrl = (row: { scopeTypeCode: string; referenceId: string | null }): string | null => {
    if (!row.referenceId) return null;
    if (row.scopeTypeCode === 'PROCESS' || row.scopeTypeCode === 'POLICY') {
      return `/enterprise-evolution/foundations/business-processes?id=${encodeURIComponent(row.referenceId)}`;
    }
    if (row.scopeTypeCode === 'TECHNOLOGY') {
      return `/enterprise-evolution/foundations/technology-applications/${encodeURIComponent(row.referenceId)}/edit`;
    }
    if (row.scopeTypeCode === 'DEPARTMENT') {
      return `/departamentos/${encodeURIComponent(row.referenceId)}`;
    }
    if (row.scopeTypeCode === 'ROLE') {
      return `/roles/${encodeURIComponent(row.referenceId)}`;
    }
    return null;
  };

  const saveEditScopeReason = (row: { changeScopeId: string; scopeTypeId: number; scopeTypeCode: string; referenceId: string | null; scopeStatement: string }) => {
    if (!editScopeReasonDraft.trim()) return;
    const isProcessOrPolicy = row.scopeTypeCode === 'PROCESS' || row.scopeTypeCode === 'POLICY';
    const isTechnologyApp = row.scopeTypeCode === 'TECHNOLOGY' && !isToolRow(row);
    const isReassignable = isProcessOrPolicy || isTechnologyApp;
    // For PROCESS/POLICY/TECHNOLOGY (app) rows the title shown is the linked
    // record's name — if the user picked a different record in the edit
    // form, re-derive the title/typeId from that new record instead of
    // keeping the old one.
    const reassignedProcessPolicy = isProcessOrPolicy
      ? processPolicyOptions.find((o) => o.id === editScopeReferenceIdDraft) ?? null
      : null;
    const reassignedTechnology = isTechnologyApp
      ? technologyApps.find((a) => a.technologyApplicationId === editScopeReferenceIdDraft) ?? null
      : null;
    const title = reassignedProcessPolicy
      ? reassignedProcessPolicy.title
      : reassignedTechnology
        ? reassignedTechnology.name
        : splitScopeStatement(row).title;
    const newStatement = title ? `${title}: ${editScopeReasonDraft.trim()}` : editScopeReasonDraft.trim();
    const referenceId = isReassignable ? editScopeReferenceIdDraft || null : row.referenceId;
    const scopeTypeId = reassignedProcessPolicy ? scopeTypeIdFromCode(reassignedProcessPolicy.typeCode) : row.scopeTypeId;
    updateScopeMutation.mutate({
      changeScopeId: row.changeScopeId,
      body: {
        scopeTypeId,
        referenceId,
        scopeStatement: newStatement,
        currentStateStatement: isProcessOrPolicy ? editScopeCurrentStateDraft.trim() || null : null,
      },
    });
  };

  // Target Behaviors is intentionally kept minimal for now (Actor role,
  // Related impact, Target behavior only) — Trigger/Expected output/Evidence
  // rule are deferred to a later, measurable-spec phase, so a neutral
  // placeholder is stored for the still-required backend fields instead of
  // asking the user to fill them in here.
  const PENDING_DEFINITION_PLACEHOLDER = 'Pending definition — to be refined in a later step.';

  // "Ask Behavior Agent" for one Role scope row — proposes candidate Target
  // Behaviors (Critical behaviors dimension) grounded in that role's own
  // already-accepted scope context. Candidates are never auto-saved; the
  // human accepts or discards each one.
  const askBehaviorAgent = (changeScopeId: string) => {
    setBehaviorAnalyzeError(null);
    analyzeRoleBehaviorMutation.mutate(changeScopeId);
  };

  const discardBehaviorCandidate = (changeScopeId: string, index: number) => {
    setDimensionCandidates((m) => ({
      ...m,
      [changeScopeId]: (m[changeScopeId] ?? []).filter((_, i) => i !== index),
    }));
  };

  const addBehaviorCandidate = (changeScopeId: string, actorRoleId: string | null, index: number) => {
    const candidate = dimensionCandidates[changeScopeId]?.[index];
    if (!candidate || !candidate.behaviorStatement.trim()) return;
    createBehaviorMutation.mutate(
      {
        behaviorCode: nextBehaviorCode(),
        actorRoleId,
        relatedImpactId: null,
        dimensionTypeCode: 'BEHAVIOR',
        triggerStatement: PENDING_DEFINITION_PLACEHOLDER,
        behaviorStatement: candidate.behaviorStatement.trim(),
        currentStateStatement: candidate.currentStateStatement?.trim() || null,
        evidenceRule: PENDING_DEFINITION_PLACEHOLDER,
      },
      { onSuccess: () => discardBehaviorCandidate(changeScopeId, index) },
    );
  };

  // The 7 Role Card dimensions shown as a checklist inside every saved Role
  // scope row — checking one reveals a Today/Tomorrow textarea pair, each
  // persisted as its own TargetBehavior row discriminated by dimensionTypeCode.
  const ROLE_DIMENSIONS: Array<{ code: string; labelKey: string }> = [
    { code: 'DAY_TO_DAY', labelKey: 'enterpriseEvolution.initiatives.wizard.scopeAndMetrics.dimensions.dayToDay' },
    { code: 'BEHAVIOR', labelKey: 'enterpriseEvolution.initiatives.wizard.scopeAndMetrics.dimensions.behaviors' },
    { code: 'MINDSET', labelKey: 'enterpriseEvolution.initiatives.wizard.scopeAndMetrics.dimensions.mindset' },
    { code: 'REPORTING', labelKey: 'enterpriseEvolution.initiatives.wizard.scopeAndMetrics.dimensions.reporting' },
    { code: 'PERFORMANCE_REVIEW', labelKey: 'enterpriseEvolution.initiatives.wizard.scopeAndMetrics.dimensions.performanceReview' },
    { code: 'COMPENSATION', labelKey: 'enterpriseEvolution.initiatives.wizard.scopeAndMetrics.dimensions.compensation' },
    { code: 'LOCATION', labelKey: 'enterpriseEvolution.initiatives.wizard.scopeAndMetrics.dimensions.location' },
  ];

  // Which role cards are expanded (collapsed by default so the Roles list
  // stays scannable when there are many roles).
  const [expandedRoleIds, setExpandedRoleIds] = useState<Record<string, boolean>>({});
  const toggleRoleExpanded = (changeScopeId: string) =>
    setExpandedRoleIds((m) => ({ ...m, [changeScopeId]: !m[changeScopeId] }));

  // Dimensions manually checked "on" by the user for a role that do not yet
  // have a saved TargetBehavior row — purely a UI reveal flag; unchecking
  // before saving just hides the textarea pair again (nothing to delete).
  const [manuallyCheckedDimensions, setManuallyCheckedDimensions] = useState<Record<string, Set<string>>>({});
  // Draft Today/Tomorrow text per role+dimension, keyed by `${changeScopeId}:${dimensionCode}`.
  const [dimensionDrafts, setDimensionDrafts] = useState<Record<string, { today: string; tomorrow: string }>>({});

  const draftKey = (changeScopeId: string, dimensionCode: string) => `${changeScopeId}:${dimensionCode}`;

  const behaviorsByScope = useMemo(() => {
    const map = new Map<string, TargetBehaviorDto[]>();
    for (const b of behaviorsQuery.data ?? []) {
      const key = b.actorRoleId ?? '';
      if (!map.has(key)) map.set(key, []);
      map.get(key)!.push(b);
    }
    return map;
  }, [behaviorsQuery.data]);

  const findSavedDimension = (actorRoleId: string | null, dimensionCode: string): TargetBehaviorDto | undefined =>
    (behaviorsByScope.get(actorRoleId ?? '') ?? []).find((b) => (b.dimensionTypeCode ?? null) === dimensionCode);

  // "Critical behaviors" is the one dimension that is naturally a LIST (a role
  // can have several distinct critical behaviors), unlike the other 6
  // dimensions which are a single Today/Tomorrow statement — so it needs every
  // saved row, not just the first match.
  const findSavedDimensions = (actorRoleId: string | null, dimensionCode: string): TargetBehaviorDto[] =>
    (behaviorsByScope.get(actorRoleId ?? '') ?? []).filter((b) => (b.dimensionTypeCode ?? null) === dimensionCode);

  const isDimensionVisible = (changeScopeId: string, actorRoleId: string | null, dimensionCode: string): boolean =>
    Boolean(findSavedDimension(actorRoleId, dimensionCode)) ||
    (manuallyCheckedDimensions[changeScopeId]?.has(dimensionCode) ?? false);

  const toggleDimension = (changeScopeId: string, actorRoleId: string | null, dimensionCode: string) => {
    const saved = findSavedDimension(actorRoleId, dimensionCode);
    if (saved) return; // never silently hide/delete saved data via the checkbox — use the delete button instead
    setManuallyCheckedDimensions((m) => {
      const next = new Set(m[changeScopeId] ?? []);
      if (next.has(dimensionCode)) {
        next.delete(dimensionCode);
      } else {
        next.add(dimensionCode);
      }
      return { ...m, [changeScopeId]: next };
    });
  };

  const updateDimensionDraft = (changeScopeId: string, dimensionCode: string, patch: Partial<{ today: string; tomorrow: string }>) => {
    const key = draftKey(changeScopeId, dimensionCode);
    setDimensionDrafts((m) => ({
      ...m,
      [key]: { today: m[key]?.today ?? '', tomorrow: m[key]?.tomorrow ?? '', ...patch },
    }));
  };

  // "Critical behaviors" (BEHAVIOR) always creates a NEW row — it's a list,
  // never a single row to overwrite — then clears the draft so the "add
  // another" box is blank and ready for the next one.
  const addBehaviorDimensionEntry = (changeScopeId: string, actorRoleId: string | null) => {
    const key = draftKey(changeScopeId, 'BEHAVIOR');
    const draft = dimensionDrafts[key];
    const today = (draft?.today ?? '').trim();
    const tomorrow = (draft?.tomorrow ?? '').trim();
    if (!today && !tomorrow) return;
    createBehaviorMutation.mutate(
      {
        behaviorCode: nextBehaviorCode(),
        actorRoleId,
        relatedImpactId: null,
        dimensionTypeCode: 'BEHAVIOR',
        triggerStatement: PENDING_DEFINITION_PLACEHOLDER,
        behaviorStatement: tomorrow || PENDING_DEFINITION_PLACEHOLDER,
        currentStateStatement: today || null,
        evidenceRule: PENDING_DEFINITION_PLACEHOLDER,
      },
      { onSuccess: () => setDimensionDrafts((m) => ({ ...m, [key]: { today: '', tomorrow: '' } })) },
    );
  };

  const saveDimension = (changeScopeId: string, actorRoleId: string | null, dimensionCode: string) => {
    const key = draftKey(changeScopeId, dimensionCode);
    const draft = dimensionDrafts[key];
    const existing = findSavedDimension(actorRoleId, dimensionCode);
    const today = (draft?.today ?? existing?.currentStateStatement ?? '').trim();
    const tomorrow = (draft?.tomorrow ?? existing?.behaviorStatement ?? '').trim();
    if (!today && !tomorrow) return;
    if (existing) {
      updateBehaviorMutation.mutate({
        targetBehaviorId: existing.targetBehaviorId,
        body: {
          behaviorCode: existing.behaviorCode,
          actorRoleId,
          relatedImpactId: null,
          dimensionTypeCode: dimensionCode,
          triggerStatement: existing.triggerStatement || PENDING_DEFINITION_PLACEHOLDER,
          behaviorStatement: tomorrow || PENDING_DEFINITION_PLACEHOLDER,
          currentStateStatement: today || null,
          evidenceRule: existing.evidenceRule || PENDING_DEFINITION_PLACEHOLDER,
        },
      });
    } else {
      createBehaviorMutation.mutate({
        behaviorCode: nextBehaviorCode(),
        actorRoleId,
        relatedImpactId: null,
        dimensionTypeCode: dimensionCode,
        triggerStatement: PENDING_DEFINITION_PLACEHOLDER,
        behaviorStatement: tomorrow || PENDING_DEFINITION_PLACEHOLDER,
        currentStateStatement: today || null,
        evidenceRule: PENDING_DEFINITION_PLACEHOLDER,
      });
    }
  };

  const deleteDimension = (changeScopeId: string, targetBehaviorId: string, dimensionCode: string) => {
    deleteBehaviorMutation.mutate(targetBehaviorId);
    setManuallyCheckedDimensions((m) => {
      const next = new Set(m[changeScopeId] ?? []);
      next.delete(dimensionCode);
      return { ...m, [changeScopeId]: next };
    });
  };

  const jobRoleLabel = useMemo(() => {
    const map = new Map<string, JobRoleDto>(jobRoles.map((r) => [r.jobRoleId, r]));
    return (id: string | null) => (id ? map.get(id)?.title ?? id : null);
  }, [jobRoles]);

  const visibleChangeItems = useMemo<ChangeItemDto[]>(() => {
    const saved = changeItemsQuery.data ?? [];
    if (saved.length > 0) return saved;
    return (scopesQuery.data ?? [])
      .filter((scope) =>
        scope.inclusionTypeCode === 'IN_SCOPE'
        && (scope.scopeTypeCode === 'PROCESS' || scope.scopeTypeCode === 'POLICY' || scope.scopeTypeCode === 'TECHNOLOGY'))
      .map((scope) => {
        const separator = scope.scopeStatement.indexOf(': ');
        const title = separator >= 0 ? scope.scopeStatement.slice(0, separator) : scope.scopeStatement;
        return {
          changeItemId: `derived:${scope.changeScopeId}`,
          tenantId: scope.tenantId,
          narrativeVersionId: scope.narrativeVersionId,
          changeTypeCode: scope.scopeTypeCode === 'PROCESS' || scope.scopeTypeCode === 'POLICY'
            ? 'PROCESS'
            : 'APPLICATION',
          title,
          reasonStatement: separator >= 0 ? scope.scopeStatement.slice(separator + 2) : scope.scopeStatement,
          statusCode: 'CONFIRMED' as const,
          createdAtUtc: scope.createdAtUtc,
          updatedAtUtc: scope.updatedAtUtc,
        };
      });
  }, [changeItemsQuery.data, scopesQuery.data]);

  // Item count per sub-step, used for the clickable progress indicator's
  // "N · Label (count)" badges — never used to block navigation.
  const itemCountBySubTab: Record<ScopeSubTab, number> = {
    processes: (scopesQuery.data ?? []).filter((r) => SCOPE_SUB_TAB_TYPE_CODES.processes.includes(r.scopeTypeCode)).length,
    applications: (scopesQuery.data ?? []).filter((r) => SCOPE_SUB_TAB_TYPE_CODES.applications.includes(r.scopeTypeCode)).length,
    departments: (scopesQuery.data ?? []).filter((r) => SCOPE_SUB_TAB_TYPE_CODES.departments.includes(r.scopeTypeCode)).length,
    roles: (scopesQuery.data ?? []).filter((r) => SCOPE_SUB_TAB_TYPE_CODES.roles.includes(r.scopeTypeCode)).length,
  };
  return (
    <div className="space-y-6">
      <section className="space-y-4 rounded-2xl border border-slate-200 bg-white p-6 dark:border-white/10 dark:bg-white/5">
        <div className="flex items-center gap-2">
          <span className="flex h-7 w-7 items-center justify-center rounded-lg bg-violet-100 text-violet-600 dark:bg-violet-500/15 dark:text-violet-300">
            <ScanSearch className="h-4 w-4" />
          </span>
          <h2 className="text-sm font-semibold text-slate-900 dark:text-white">
            {t('enterpriseEvolution.initiatives.wizard.steps.scopeAndMetrics.title')}
          </h2>
        </div>

        {/* Linear 5-step sub-wizard — every step is optional/skippable; all
            steps are directly clickable (no required-item gating) because
            the whole point of this redesign is "nothing is mandatory". */}
        <div className="flex flex-wrap gap-2">
          <button
            type="button"
            onClick={() => setScopeSubTab('changes')}
            className={`flex items-center gap-1.5 whitespace-nowrap rounded-full px-3 py-1.5 text-xs font-semibold transition ${
              scopeSubTab === 'changes'
                ? TYPE_BADGE_CLASS['fuchsia']
                : 'bg-slate-100 text-slate-500 hover:bg-slate-200 dark:bg-white/5 dark:text-white/50 dark:hover:bg-white/10'
            }`}
          >
            <GitBranch className="h-3.5 w-3.5" />
            {t('enterpriseEvolution.initiatives.wizard.scope.changes.title')}
            <span className="rounded-full bg-black/10 px-1.5 text-[10px] dark:bg-white/10">{visibleChangeItems.length}</span>
          </button>
          {SCOPE_SUB_TABS.map(({ key, icon: Icon, color, labelKey }) => (
            <button
              key={key}
              type="button"
              onClick={() => setScopeSubTab(key)}
              className={`flex items-center gap-1.5 whitespace-nowrap rounded-full px-3 py-1.5 text-xs font-semibold transition ${
                scopeSubTab === key
                  ? TYPE_BADGE_CLASS[color]
                  : 'bg-slate-100 text-slate-500 hover:bg-slate-200 dark:bg-white/5 dark:text-white/50 dark:hover:bg-white/10'
              }`}
            >
              <Icon className="h-3.5 w-3.5" />
              {t(labelKey)}
              <span className="rounded-full bg-black/10 px-1.5 text-[10px] dark:bg-white/10">{itemCountBySubTab[key]}</span>
            </button>
          ))}
          <button
            type="button"
            onClick={() => setScopeSubTab('metrics')}
            className={`flex items-center gap-1.5 whitespace-nowrap rounded-full px-3 py-1.5 text-xs font-semibold transition ${
              scopeSubTab === 'metrics'
                ? TYPE_BADGE_CLASS['emerald']
                : 'bg-slate-100 text-slate-500 hover:bg-slate-200 dark:bg-white/5 dark:text-white/50 dark:hover:bg-white/10'
            }`}
          >
            <Target className="h-3.5 w-3.5" />
            {t('enterpriseEvolution.initiatives.wizard.scopeAndMetrics.subSteps.metrics.title')}
          </button>
        </div>
      </section>

      {scopeSubTab === 'metrics' ? (
        <SuccessMetricsStep initiativeId={initiativeId} tenantId={tenantId} />
      ) : scopeSubTab === 'changes' ? (
        <section className="space-y-4 rounded-2xl border border-slate-200 bg-white p-6 dark:border-white/10 dark:bg-white/5">
          <h3 className="text-sm font-semibold text-slate-900 dark:text-white">
            {t('enterpriseEvolution.initiatives.wizard.scope.changes.listTitle')}
          </h3>
          <p className="text-xs text-slate-500 dark:text-white/50">
            {language?.startsWith('en')
              ? 'Summary of the actual Process and Application changes accepted in the other tabs. Roles and departments are affected populations, not originated changes.'
              : 'Resumen de los cambios reales de Proceso y Aplicación aceptados en las otras pestañas. Roles y departamentos son poblaciones afectadas, no cambios originados.'}
          </p>

          <div className="flex items-center justify-between gap-2 rounded-xl border border-fuchsia-200 bg-fuchsia-50/60 p-3 dark:border-fuchsia-500/20 dark:bg-fuchsia-500/5">
            <p className="flex-1 text-[11px] text-fuchsia-700 dark:text-fuchsia-300">
              {t('enterpriseEvolution.initiatives.wizard.scope.changes.candidatesHint')}
            </p>
            <button
              type="button"
              onClick={() => {
                setChangeItemCandidatesError(null);
                scopeCascadeMutation.mutate();
              }}
              disabled={scopeCascadeMutation.isPending}
              className="inline-flex shrink-0 items-center gap-1.5 rounded-full bg-fuchsia-600 px-3.5 py-1.5 text-[11px] font-semibold text-white hover:brightness-105 disabled:opacity-50"
            >
              <Sparkles className="h-3.5 w-3.5" />
              {scopeCascadeMutation.isPending
                ? t('enterpriseEvolution.initiatives.wizard.scope.assisting')
                : t('enterpriseEvolution.initiatives.wizard.scope.changes.askAgentButton')}
            </button>
          </div>

          {changeItemCandidatesError && (
            <div className="rounded-xl border border-rose-200 bg-rose-50 p-3 text-xs text-rose-700 dark:border-rose-500/20 dark:bg-rose-500/10 dark:text-rose-300">
              {changeItemCandidatesError}
            </div>
          )}

          {scopeCascadeMutation.isSuccess && !changeItemCandidatesError && (
            <div className="rounded-xl border border-emerald-200 bg-emerald-50 p-3 dark:border-emerald-500/20 dark:bg-emerald-500/10">
              <p className="text-xs font-semibold text-emerald-800 dark:text-emerald-200">
                {t('enterpriseEvolution.initiatives.wizard.scope.changes.cascadeComplete', {
                  processCount: processCandidates.length,
                  applicationCount: technologyCandidates.length,
                  departmentCount: departmentCandidates.length,
                  roleCount: roleCandidates.length,
                })}
              </p>
              <div className="mt-2 flex flex-wrap gap-1.5">
                {[
                  { step: 'processes' as const, count: processCandidates.length, label: t(SCOPE_SUB_TABS[0].labelKey) },
                  { step: 'applications' as const, count: technologyCandidates.length, label: t(SCOPE_SUB_TABS[1].labelKey) },
                  { step: 'departments' as const, count: departmentCandidates.length, label: t(SCOPE_SUB_TABS[2].labelKey) },
                  { step: 'roles' as const, count: roleCandidates.length, label: t(SCOPE_SUB_TABS[3].labelKey) },
                ].map(({ step, count, label }) => (
                  <button
                    key={step}
                    type="button"
                    onClick={() => setScopeSubTab(step)}
                    className="rounded-full bg-white px-2.5 py-1 text-[11px] font-semibold text-emerald-700 shadow-sm hover:bg-emerald-100 dark:bg-white/10 dark:text-emerald-200 dark:hover:bg-white/15"
                  >
                    {label}: {count}
                  </button>
                ))}
              </div>
              <p className="mt-2 text-[11px] text-emerald-700 dark:text-emerald-300">
                {t('enterpriseEvolution.initiatives.wizard.scope.changes.cascadeReviewHint')}
              </p>
            </div>
          )}

          {changeItemCandidates.length > 0 && (
            <div className="space-y-2">
              {changeItemCandidates.map((candidate, index) => {
                // "Grounded" = the agent matched this candidate to a real catalog
                // record (Process/Application/Job role) — mirrors the check the
                // individual Process/Role agents already show via referenceId.
                const isGrounded = Boolean(candidate.matchedReferenceId && candidate.matchedTitle);
                const causedBy = candidate.causedByChangeCode
                  ? changeItemCandidates.find((c) => c.changeCode === candidate.causedByChangeCode)
                  : undefined;
                return (
                  <div
                    key={`${candidate.changeCode}-${index}`}
                    className="flex items-start justify-between gap-2 rounded-lg border border-fuchsia-200 bg-white p-2.5 text-xs dark:border-fuchsia-500/20 dark:bg-white/5"
                  >
                    <span className="flex-1 space-y-1">
                      <span className="flex flex-wrap items-center gap-1.5">
                        <span className={`rounded px-1.5 py-0.5 text-[10px] font-semibold ${TYPE_BADGE_CLASS[changeItemTypeColor(candidate.changeTypeCode)]}`}>
                          {t(changeItemTypeLabelKey(candidate.changeTypeCode))}
                        </span>
                        <span className="font-semibold text-slate-800 dark:text-white">
                          {changeItemTitlePrefix(candidate.changeTypeCode) && (
                            <span className="font-normal text-slate-500 dark:text-white/50">
                              {changeItemTitlePrefix(candidate.changeTypeCode)}{' '}
                            </span>
                          )}
                          {candidate.title}
                          {candidate.matchedModuleName && (
                            <span className="font-normal text-slate-500 dark:text-white/50">
                              {', Module: '}
                              <span className="font-semibold text-slate-800 dark:text-white">{candidate.matchedModuleName}</span>
                            </span>
                          )}
                        </span>
                        {isGrounded && (
                          <span
                            title={candidate.matchedTitle ?? undefined}
                            className="inline-flex items-center gap-0.5 rounded bg-emerald-100 px-1.5 py-0.5 text-[10px] font-semibold text-emerald-700 dark:bg-emerald-500/10 dark:text-emerald-300"
                          >
                            <Check className="h-3 w-3" />
                            {t('enterpriseEvolution.initiatives.wizard.scope.changes.groundedTag')}
                          </span>
                        )}
                        {candidate.departmentName && (
                          <span className="rounded bg-slate-100 px-1.5 py-0.5 text-[10px] font-semibold text-slate-600 dark:bg-white/10 dark:text-white/60">
                            {candidate.departmentName}
                          </span>
                        )}
                      </span>
                      <BeforeNowText text={candidate.reasonStatement} className="text-slate-600 dark:text-white/60" />
                      {causedBy && (
                        <span className="flex items-center gap-1 text-[10px] text-fuchsia-600 dark:text-fuchsia-300">
                          <GitBranch className="h-3 w-3" />
                          {t('enterpriseEvolution.initiatives.wizard.scope.changes.causedByTag', { title: causedBy.title })}
                        </span>
                      )}
                    </span>
                    <button
                      type="button"
                      onClick={() => addChangeItemCandidate(index)}
                      className="shrink-0 rounded-full bg-indigo-600 px-2.5 py-1 text-[10px] font-semibold text-white hover:brightness-105"
                    >
                      {t('common.add')}
                    </button>
                  </div>
                );
              })}
            </div>
          )}

          <ul className="space-y-1.5">
            {visibleChangeItems.map((item: ChangeItemDto) => (
              <li
                key={item.changeItemId}
                className="flex items-start justify-between gap-2 rounded-lg border border-slate-200 bg-slate-50 px-3 py-2 text-sm text-slate-700 dark:border-white/10 dark:bg-white/5 dark:text-white/80"
              >
                <span className="flex-1 space-y-0.5">
                  <span className="flex flex-wrap items-center gap-1.5">
                    <span className={`rounded px-1.5 py-0.5 text-[10px] font-semibold ${TYPE_BADGE_CLASS[changeItemTypeColor(item.changeTypeCode)]}`}>
                      {t(changeItemTypeLabelKey(item.changeTypeCode))}
                    </span>
                    <span
                      className={
                        item.statusCode === 'CONFIRMED'
                          ? 'rounded bg-emerald-100 px-1.5 py-0.5 text-[10px] font-semibold text-emerald-700 dark:bg-emerald-500/10 dark:text-emerald-300'
                          : item.statusCode === 'REJECTED'
                            ? 'rounded bg-rose-100 px-1.5 py-0.5 text-[10px] font-semibold text-rose-700 dark:bg-rose-500/10 dark:text-rose-300'
                            : 'rounded bg-slate-200 px-1.5 py-0.5 text-[10px] font-semibold text-slate-600 dark:bg-white/10 dark:text-white/60'
                      }
                    >
                      {item.statusCode}
                    </span>
                    <span className="font-semibold text-slate-800 dark:text-white">
                      {changeItemTitlePrefix(item.changeTypeCode) && (
                        <span className="font-normal text-slate-500 dark:text-white/50">
                          {changeItemTitlePrefix(item.changeTypeCode)}{' '}
                        </span>
                      )}
                      {item.title}
                      {(() => {
                        const moduleName = extractModuleNameFromReason(item.reasonStatement);
                        return moduleName ? (
                          <span className="font-normal text-slate-500 dark:text-white/50">
                            {', Module: '}
                            <span className="font-semibold text-slate-800 dark:text-white">{moduleName}</span>
                          </span>
                        ) : null;
                      })()}
                    </span>
                  </span>
                  <span className="block text-xs text-slate-500 dark:text-white/50">
                    <BeforeNowText text={item.reasonStatement} />
                  </span>
                </span>
                <span className="flex shrink-0 items-center gap-1">
                  {item.changeItemId.startsWith('derived:') ? (
                    <span className="rounded-full bg-indigo-50 px-2 py-1 text-[10px] font-semibold text-indigo-600 dark:bg-indigo-500/10 dark:text-indigo-300">
                      {t('enterpriseEvolution.initiatives.wizard.scope.changes.groundedTag')}
                    </span>
                  ) : null}
                  {!item.changeItemId.startsWith('derived:') && item.statusCode !== 'CONFIRMED' && (
                    <button
                      type="button"
                      onClick={() => setChangeItemStatusMutation.mutate({ changeItemId: item.changeItemId, statusCode: 'CONFIRMED' })}
                      title={t('enterpriseEvolution.initiatives.wizard.scope.changes.confirmHint') ?? undefined}
                      className="rounded-full p-1 text-slate-400 hover:bg-emerald-100 hover:text-emerald-600 dark:text-white/40 dark:hover:bg-emerald-500/10 dark:hover:text-emerald-300"
                    >
                      <Check className="h-3.5 w-3.5" />
                    </button>
                  )}
                  {!item.changeItemId.startsWith('derived:') && item.statusCode !== 'REJECTED' && (
                    <button
                      type="button"
                      onClick={() => setChangeItemStatusMutation.mutate({ changeItemId: item.changeItemId, statusCode: 'REJECTED' })}
                      title={t('enterpriseEvolution.initiatives.wizard.scope.changes.rejectHint') ?? undefined}
                      className="rounded-full p-1 text-slate-400 hover:bg-rose-100 hover:text-rose-600 dark:text-white/40 dark:hover:bg-rose-500/10 dark:hover:text-rose-300"
                    >
                      <X className="h-3.5 w-3.5" />
                    </button>
                  )}
                  {!item.changeItemId.startsWith('derived:') && <button
                    type="button"
                    onClick={() => deleteChangeItemMutation.mutate(item.changeItemId)}
                    className="rounded-full p-1 text-slate-400 hover:bg-rose-100 hover:text-rose-600 dark:text-white/40 dark:hover:bg-rose-500/10 dark:hover:text-rose-300"
                  >
                    <Trash2 className="h-3.5 w-3.5" />
                  </button>}
                </span>
              </li>
            ))}
            {visibleChangeItems.length === 0 && (
              <p className="rounded-xl border border-dashed border-slate-200 bg-slate-50 p-3 text-xs text-slate-400 dark:border-white/10 dark:bg-white/5 dark:text-white/40">
                {t('enterpriseEvolution.initiatives.wizard.scope.changes.emptyState')}
              </p>
            )}
          </ul>

        </section>
      ) : (
      <section className="space-y-4 rounded-2xl border border-slate-200 bg-white p-6 dark:border-white/10 dark:bg-white/5">

        <h3 className="text-sm font-semibold text-slate-900 dark:text-white">
          {t('enterpriseEvolution.initiatives.wizard.scope.scopeListTitle')}
        </h3>

        <ul className="space-y-1.5">
          {(scopesQuery.data ?? [])
            .filter((row) => SCOPE_SUB_TAB_TYPE_CODES[scopeSubTab].includes(row.scopeTypeCode))
            .map((row) => (
            <li
              key={row.changeScopeId}
              className="rounded-lg border border-slate-200 bg-slate-50 px-3 py-2 text-sm text-slate-700 dark:border-white/10 dark:bg-white/5 dark:text-white/80"
            >
              <div className="flex items-start justify-between gap-2">
                <span className="flex-1">
                  <span className="mr-1.5 inline-flex items-center gap-1">
                    <TypeBadge code={row.scopeTypeCode} />
                    <span className="rounded bg-slate-200 px-1.5 py-0.5 text-[10px] font-semibold text-slate-600 dark:bg-white/10 dark:text-white/60">
                      {row.inclusionTypeCode}
                    </span>
                    {row.scopeTypeCode === 'ROLE' && (
                      <span className="rounded bg-emerald-100 px-1.5 py-0.5 text-[10px] font-semibold text-emerald-700 dark:bg-emerald-500/10 dark:text-emerald-300">
                        {t('enterpriseEvolution.initiatives.wizard.scope.subTabs.roleRelationshipImpacted')}
                      </span>
                    )}
                  </span>
                  {(() => {
                    const { title, reason } = splitScopeStatement(row);
                    const { titleKey, reasonKey } = scopeItemLabelKeys(row.scopeTypeCode, isImplementationRelationship(row));
                    const isProcessOrPolicy = row.scopeTypeCode === 'PROCESS' || row.scopeTypeCode === 'POLICY';
                    const isTechnologyApp = row.scopeTypeCode === 'TECHNOLOGY' && !isToolRow(row);
                    const isReassignable = isProcessOrPolicy || isTechnologyApp;
                    const showTodayTomorrow = isProcessOrPolicy || isToolRow(row);
                    if (editingScopeId === row.changeScopeId) {
                      return (
                        <span className="mt-1 block space-y-1.5">
                          {isReassignable ? (
                            <span className="block">
                              <span className="mb-0.5 block text-[10px] font-semibold text-slate-400 dark:text-white/40">
                                {t(titleKey)}
                              </span>
                              <select
                                value={editScopeReferenceIdDraft}
                                onChange={(e) => setEditScopeReferenceIdDraft(e.target.value)}
                                className={selectClass}
                              >
                                <option value="">{t('enterpriseEvolution.initiatives.wizard.scope.referenceRequired')}</option>
                                {isProcessOrPolicy
                                  ? processPolicyOptions.map((o) => (
                                      <option key={o.id} value={o.id}>
                                        [{o.typeCode === 'POLICY' ? t('enterpriseEvolution.initiatives.wizard.scope.subTabs.policyTag') : t('enterpriseEvolution.initiatives.wizard.scope.subTabs.processTag')}] {o.title}
                                      </option>
                                    ))
                                  : technologyApps.map((a) => (
                                      <option key={a.technologyApplicationId} value={a.technologyApplicationId}>
                                        {a.name}
                                      </option>
                                    ))}
                              </select>
                            </span>
                          ) : (
                            title && (
                              <span className="block text-xs font-semibold text-slate-500 dark:text-white/50">
                                {t(titleKey)}: {title}
                              </span>
                            )
                          )}
                          {showTodayTomorrow && (
                            <span className="block">
                              <span className="mb-0.5 block text-[10px] font-semibold text-slate-400 dark:text-white/40">
                                {t('enterpriseEvolution.initiatives.wizard.scope.currentStateStatementLabel')}
                              </span>
                              <textarea
                                value={editScopeCurrentStateDraft}
                                onChange={(e) => setEditScopeCurrentStateDraft(e.target.value)}
                                className={textareaClass}
                                placeholder={t('enterpriseEvolution.initiatives.wizard.scope.currentStateStatementPlaceholder') ?? undefined}
                              />
                            </span>
                          )}
                          <span className="block">
                            {showTodayTomorrow && (
                              <span className="mb-0.5 block text-[10px] font-semibold text-slate-400 dark:text-white/40">
                                {t('enterpriseEvolution.initiatives.wizard.scope.futureStateStatementLabel')}
                              </span>
                            )}
                            <textarea
                              value={editScopeReasonDraft}
                              onChange={(e) => setEditScopeReasonDraft(e.target.value)}
                              className={textareaClass}
                            />
                          </span>
                          <span className="flex justify-end gap-1.5">
                            <button
                              type="button"
                              onClick={() => setEditingScopeId(null)}
                              className="rounded-full px-2 py-0.5 text-[10px] font-semibold text-slate-500 hover:bg-slate-100 dark:text-white/50 dark:hover:bg-white/10"
                            >
                              {t('enterpriseEvolution.initiatives.wizard.scope.discard')}
                            </button>
                            <button
                              type="button"
                              onClick={() => saveEditScopeReason(row)}
                              disabled={!editScopeReasonDraft.trim() || updateScopeMutation.isPending}
                              className="rounded-full bg-indigo-600 px-2.5 py-0.5 text-[10px] font-semibold text-white hover:brightness-105 disabled:opacity-40"
                            >
                              {t('common.save')}
                            </button>
                          </span>
                        </span>
                      );
                    }
                    return (
                      <span className="block">
                        {title && (
                          <span className="block text-xs font-semibold text-slate-500 dark:text-white/50">
                            {t(titleKey)}: {title}
                          </span>
                        )}
                        {isProcessOrPolicy && (
                          <span className="mt-1 block space-y-0.5 rounded bg-slate-100 px-2 py-1 dark:bg-white/5">
                            <span className="block text-[11px] text-slate-600 dark:text-white/60">
                              <span className="font-semibold">
                                {t('enterpriseEvolution.initiatives.wizard.scope.currentStateStatementLabel')}:
                              </span>{' '}
                              {row.currentStateStatement || (
                                <span className="italic text-slate-400 dark:text-white/30">
                                  {t('enterpriseEvolution.initiatives.wizard.scope.currentStateStatementMissing')}
                                </span>
                              )}
                            </span>
                            <span className="block text-[11px] text-slate-600 dark:text-white/60">
                              <span className="font-semibold">
                                {t('enterpriseEvolution.initiatives.wizard.scope.futureStateStatementLabel')}:
                              </span>{' '}
                              {reason}
                            </span>
                          </span>
                        )}
                        {!isProcessOrPolicy && (
                          <span className="block">
                            {title && (
                              <span className="font-semibold text-slate-500 dark:text-white/50">
                                {t(reasonKey)}:{' '}
                              </span>
                            )}
                            {reason}
                          </span>
                        )}
                      </span>
                    );
                  })()}
                </span>
                <div className="flex shrink-0 items-center gap-1">
                  {row.scopeTypeCode === 'ROLE' && (
                    <button
                      type="button"
                      onClick={() => toggleRoleExpanded(row.changeScopeId)}
                      title={t('enterpriseEvolution.initiatives.wizard.scopeAndMetrics.dimensions.toggleButton') ?? undefined}
                      className="rounded-full p-1 text-slate-400 hover:bg-violet-100 hover:text-violet-600 dark:text-white/40 dark:hover:bg-violet-500/10 dark:hover:text-violet-300"
                    >
                      {expandedRoleIds[row.changeScopeId] ? (
                        <ChevronUp className="h-3.5 w-3.5" />
                      ) : (
                        <ChevronDown className="h-3.5 w-3.5" />
                      )}
                    </button>
                  )}
                  {viewRecordUrl(row) && (
                    <a
                      href={viewRecordUrl(row)!}
                      target="_blank"
                      rel="noreferrer"
                      title={t('enterpriseEvolution.initiatives.wizard.scope.subTabs.viewRecord')}
                      className="rounded-full p-1 text-slate-400 hover:bg-indigo-100 hover:text-indigo-600 dark:text-white/40 dark:hover:bg-indigo-500/10 dark:hover:text-indigo-300"
                    >
                      <ExternalLink className="h-3.5 w-3.5" />
                    </a>
                  )}
                  <button
                    type="button"
                    onClick={() => startEditScopeReason(row)}
                    title={t('common.edit')}
                    className="flex items-center gap-1 rounded-full px-2 py-1 text-[11px] font-semibold text-indigo-600 hover:bg-indigo-100 dark:text-indigo-300 dark:hover:bg-indigo-500/10"
                  >
                    <Pencil className="h-3.5 w-3.5" />
                    {t('common.edit')}
                  </button>
                  <button
                    type="button"
                    onClick={() => deleteScopeMutation.mutate(row.changeScopeId)}
                    className="rounded-full p-1 text-slate-400 hover:bg-rose-100 hover:text-rose-600 dark:text-white/40 dark:hover:bg-rose-500/10 dark:hover:text-rose-300"
                  >
                    <Trash2 className="h-3.5 w-3.5" />
                  </button>
                </div>
              </div>

              {row.scopeTypeCode === 'ROLE' && expandedRoleIds[row.changeScopeId] && (
                <div className="mt-3 space-y-2 rounded-lg border border-violet-200 bg-violet-50/40 p-3 dark:border-violet-500/20 dark:bg-violet-500/5">
                  <div className="flex items-center justify-between gap-2">
                    <h4 className="text-xs font-semibold text-violet-700 dark:text-violet-300">
                      {t('enterpriseEvolution.initiatives.wizard.scopeAndMetrics.dimensions.title')}
                      {jobRoleLabel(row.referenceId) ? ` — ${jobRoleLabel(row.referenceId)}` : ''}
                    </h4>
                    <button
                      type="button"
                      onClick={() => askBehaviorAgent(row.changeScopeId)}
                      disabled={analyzeRoleBehaviorMutation.isPending}
                      className="inline-flex shrink-0 items-center gap-1 rounded-full bg-violet-600 px-2.5 py-1 text-[10px] font-semibold text-white hover:brightness-105 disabled:opacity-50"
                    >
                      <Sparkles className="h-3 w-3" />
                      {analyzeRoleBehaviorMutation.isPending
                        ? t('enterpriseEvolution.initiatives.wizard.scope.assisting')
                        : t('enterpriseEvolution.initiatives.wizard.scopeAndMetrics.dimensions.askAgentButton')}
                    </button>
                  </div>

                  {behaviorAnalyzeError && (
                    <div className="rounded-lg border border-rose-200 bg-rose-50 p-2 text-[11px] text-rose-700 dark:border-rose-500/20 dark:bg-rose-500/10 dark:text-rose-300">
                      {behaviorAnalyzeError}
                    </div>
                  )}

                  {(dimensionCandidates[row.changeScopeId] ?? []).length > 0 && (
                    <div className="space-y-1.5">
                      {(dimensionCandidates[row.changeScopeId] ?? []).map((candidate, index) => (
                        <div
                          key={`${row.changeScopeId}-${index}`}
                          className="flex items-start justify-between gap-2 rounded-lg border border-violet-200 bg-white p-2 text-[11px] dark:border-violet-500/20 dark:bg-white/5"
                        >
                          <span className="flex-1">{candidate.behaviorStatement}</span>
                          <div className="flex shrink-0 items-center gap-1">
                            <button
                              type="button"
                              onClick={() => addBehaviorCandidate(row.changeScopeId, row.referenceId, index)}
                              title={t('common.add')}
                              className="rounded-full bg-indigo-600 p-1 text-white hover:brightness-105"
                            >
                              <Check className="h-3 w-3" />
                            </button>
                            <button
                              type="button"
                              onClick={() => discardBehaviorCandidate(row.changeScopeId, index)}
                              title={t('enterpriseEvolution.initiatives.wizard.scope.discard')}
                              className="rounded-full p-1 text-slate-400 hover:bg-rose-100 hover:text-rose-600 dark:text-white/40 dark:hover:bg-rose-500/10 dark:hover:text-rose-300"
                            >
                              <X className="h-3 w-3" />
                            </button>
                          </div>
                        </div>
                      ))}
                    </div>
                  )}

                  <ul className="space-y-1.5">
                    {ROLE_DIMENSIONS.map((dim) => {
                      const isListDimension = dim.code === 'BEHAVIOR';
                      const saved = findSavedDimension(row.referenceId, dim.code);
                      const savedList = isListDimension ? findSavedDimensions(row.referenceId, dim.code) : [];
                      const visible = isDimensionVisible(row.changeScopeId, row.referenceId, dim.code);
                      const draft = dimensionDrafts[draftKey(row.changeScopeId, dim.code)];
                      return (
                        <li
                          key={dim.code}
                          className="rounded-lg border border-slate-200 bg-white p-2 dark:border-white/10 dark:bg-white/5"
                        >
                          <label className="flex items-center gap-2 text-xs font-medium text-slate-700 dark:text-white/80">
                            <input
                              type="checkbox"
                              checked={visible}
                              disabled={Boolean(saved)}
                              onChange={() => toggleDimension(row.changeScopeId, row.referenceId, dim.code)}
                              className="h-3.5 w-3.5 rounded border-slate-300"
                            />
                            {t(dim.labelKey)}
                          </label>
                          {visible && isListDimension && (
                            <div className="mt-2 space-y-1.5 pl-5">
                              {savedList.length > 0 && (
                                <ul className="space-y-1">
                                  {savedList.map((entry) => (
                                    <li
                                      key={entry.targetBehaviorId}
                                      className="flex items-start justify-between gap-2 rounded-lg border border-slate-200 bg-slate-50 p-2 text-[11px] dark:border-white/10 dark:bg-white/5"
                                    >
                                      <div className="flex-1 space-y-0.5">
                                        {entry.currentStateStatement && (
                                          <p className="text-slate-500 dark:text-white/50">
                                            <span className="font-semibold">
                                              {t('enterpriseEvolution.initiatives.wizard.scope.currentStateStatementLabel')}:
                                            </span>{' '}
                                            {entry.currentStateStatement}
                                          </p>
                                        )}
                                        <p className="text-slate-700 dark:text-white/80">
                                          <span className="font-semibold">
                                            {t('enterpriseEvolution.initiatives.wizard.scope.futureStateStatementLabel')}:
                                          </span>{' '}
                                          {entry.behaviorStatement}
                                        </p>
                                      </div>
                                      <button
                                        type="button"
                                        onClick={() => deleteDimension(row.changeScopeId, entry.targetBehaviorId, dim.code)}
                                        className="shrink-0 rounded-full p-1 text-slate-400 hover:bg-rose-100 hover:text-rose-600 dark:text-white/40 dark:hover:bg-rose-500/10 dark:hover:text-rose-300"
                                      >
                                        <Trash2 className="h-3 w-3" />
                                      </button>
                                    </li>
                                  ))}
                                </ul>
                              )}
                              <div>
                                <label className="mb-0.5 block text-[10px] font-semibold text-slate-400 dark:text-white/40">
                                  {t('enterpriseEvolution.initiatives.wizard.scope.currentStateStatementLabel')}
                                </label>
                                <textarea
                                  value={draft?.today ?? ''}
                                  onChange={(e) => updateDimensionDraft(row.changeScopeId, dim.code, { today: e.target.value })}
                                  className={textareaClass}
                                />
                              </div>
                              <div>
                                <label className="mb-0.5 block text-[10px] font-semibold text-slate-400 dark:text-white/40">
                                  {t('enterpriseEvolution.initiatives.wizard.scope.futureStateStatementLabel')}
                                </label>
                                <textarea
                                  value={draft?.tomorrow ?? ''}
                                  onChange={(e) => updateDimensionDraft(row.changeScopeId, dim.code, { tomorrow: e.target.value })}
                                  className={textareaClass}
                                />
                              </div>
                              <div className="flex justify-end">
                                <button
                                  type="button"
                                  onClick={() => addBehaviorDimensionEntry(row.changeScopeId, row.referenceId)}
                                  className="rounded-full bg-indigo-600 px-2.5 py-0.5 text-[10px] font-semibold text-white hover:brightness-105"
                                >
                                  {t('enterpriseEvolution.initiatives.wizard.scopeAndMetrics.dimensions.addAnother')}
                                </button>
                              </div>
                            </div>
                          )}
                          {visible && !isListDimension && (
                            <div className="mt-2 space-y-1.5 pl-5">
                              <div>
                                <label className="mb-0.5 block text-[10px] font-semibold text-slate-400 dark:text-white/40">
                                  {t('enterpriseEvolution.initiatives.wizard.scope.currentStateStatementLabel')}
                                </label>
                                <textarea
                                  value={draft?.today ?? saved?.currentStateStatement ?? ''}
                                  onChange={(e) => updateDimensionDraft(row.changeScopeId, dim.code, { today: e.target.value })}
                                  className={textareaClass}
                                />
                              </div>
                              <div>
                                <label className="mb-0.5 block text-[10px] font-semibold text-slate-400 dark:text-white/40">
                                  {t('enterpriseEvolution.initiatives.wizard.scope.futureStateStatementLabel')}
                                </label>
                                <textarea
                                  value={draft?.tomorrow ?? saved?.behaviorStatement ?? ''}
                                  onChange={(e) => updateDimensionDraft(row.changeScopeId, dim.code, { tomorrow: e.target.value })}
                                  className={textareaClass}
                                />
                              </div>
                              <div className="flex justify-end gap-1.5">
                                {saved && (
                                  <button
                                    type="button"
                                    onClick={() => deleteDimension(row.changeScopeId, saved.targetBehaviorId, dim.code)}
                                    className="rounded-full px-2 py-0.5 text-[10px] font-semibold text-rose-600 hover:bg-rose-100 dark:text-rose-300 dark:hover:bg-rose-500/10"
                                  >
                                    {t('common.delete')}
                                  </button>
                                )}
                                <button
                                  type="button"
                                  onClick={() => saveDimension(row.changeScopeId, row.referenceId, dim.code)}
                                  className="rounded-full bg-indigo-600 px-2.5 py-0.5 text-[10px] font-semibold text-white hover:brightness-105"
                                >
                                  {t('common.save')}
                                </button>
                              </div>
                            </div>
                          )}
                        </li>
                      );
                    })}
                  </ul>
                </div>
              )}
            </li>
          ))}
        </ul>


        {scopeSubTab === 'processes' ? (
          <div className="space-y-3">
            {/* Drop any AI-suggested candidate that is already a saved scope
                row (same referenceId) — once a process/policy is added above,
                it's the same single change and shouldn't also show up as a
                pending "Add" suggestion below. */}
            {processCandidates.filter(
              (candidate) => !(scopesQuery.data ?? []).some((r) => r.referenceId === candidate.referenceId),
            ).length > 0 && (
              <div className="space-y-2">
                {processCandidates
                  .filter((candidate) => !(scopesQuery.data ?? []).some((r) => r.referenceId === candidate.referenceId))
                  .map((candidate, index) => (
                  <div
                    key={`${candidate.referenceId}-${index}`}
                    className="flex items-start justify-between gap-2 rounded-lg border border-fuchsia-200 bg-white p-2.5 text-xs dark:border-fuchsia-500/20 dark:bg-white/5"
                  >
                    <span className="flex-1 space-y-1.5">
                      <span className="flex flex-wrap items-center gap-1.5">
                        <span className="rounded bg-slate-100 px-1.5 py-0.5 text-[10px] font-semibold text-slate-600 dark:bg-white/10 dark:text-white/60">
                          {candidate.typeCode === 'Policy'
                            ? t('enterpriseEvolution.initiatives.wizard.scope.subTabs.policyTag')
                            : t('enterpriseEvolution.initiatives.wizard.scope.subTabs.processTag')}
                        </span>
                        <span className="font-semibold text-slate-800 dark:text-white">{candidate.title}</span>
                      </span>
                      {candidate.whyItChanges || candidate.whatChanges ? (
                        <span className="block space-y-1">
                          {candidate.whyItChanges && (
                            <span className="block text-slate-600 dark:text-white/60">
                              <span className="font-semibold text-slate-700 dark:text-white/80">
                                {t('enterpriseEvolution.initiatives.wizard.scope.subTabs.whyItChanges')}:
                              </span>{' '}
                              {candidate.whyItChanges}
                            </span>
                          )}
                          {candidate.whatChanges && (
                            <span className="block text-slate-600 dark:text-white/60">
                              <span className="font-semibold text-slate-700 dark:text-white/80">
                                {t('enterpriseEvolution.initiatives.wizard.scope.subTabs.whatChanges')}:
                              </span>{' '}
                              {candidate.whatChanges}
                            </span>
                          )}
                        </span>
                      ) : (
                        <span className="block text-slate-600 dark:text-white/60">{candidate.reasonStatement}</span>
                      )}
                    </span>
                    <button
                      type="button"
                      onClick={() => addProcessCandidate(candidate)}
                      className="shrink-0 rounded-full bg-indigo-600 px-2.5 py-1 text-[10px] font-semibold text-white hover:brightness-105"
                    >
                      {t('common.add')}
                    </button>
                  </div>
                ))}
              </div>
            )}

            <div className="border-t border-slate-200 pt-3 dark:border-white/10">
              <button
                type="button"
                onClick={() => setIsAddProcessModalOpen(true)}
                className="flex items-center gap-1 rounded-full border border-dashed border-indigo-300 px-3 py-1.5 text-xs font-semibold text-indigo-600 hover:bg-indigo-50 dark:border-indigo-500/30 dark:text-indigo-300 dark:hover:bg-indigo-500/10"
              >
                <Plus className="h-3.5 w-3.5" />
                {t('enterpriseEvolution.initiatives.wizard.scope.subTabs.addAnotherProcessHeading')}
              </button>
            </div>
          </div>
        ) : scopeSubTab === 'applications' ? (
          <div className="space-y-3">
            {technologyCandidates.length > 0 && (
              <div className="space-y-2">
                {technologyCandidates.map((candidate, index) => (
                  <div
                    key={`${candidate.referenceId}-${index}`}
                    className="flex items-start justify-between gap-2 rounded-lg border border-sky-200 bg-white p-2.5 text-xs dark:border-sky-500/20 dark:bg-white/5"
                  >
                    <span className="flex-1 space-y-1">
                      <span className="flex flex-wrap items-center gap-1.5">
                        <span className="rounded bg-slate-100 px-1.5 py-0.5 text-[10px] font-semibold text-slate-600 dark:bg-white/10 dark:text-white/60">
                          {t('enterpriseEvolution.initiatives.wizard.scope.subTabs.applicationTag')}
                        </span>
                        <span className="font-semibold text-slate-800 dark:text-white">{candidate.title}</span>
                        {candidate.moduleName ? (
                          <span className="rounded bg-indigo-100 px-1.5 py-0.5 text-[10px] font-semibold text-indigo-700 dark:bg-indigo-500/15 dark:text-indigo-300">
                            {t('enterpriseEvolution.initiatives.wizard.scope.subTabs.moduleTag')}: {candidate.moduleName}
                          </span>
                        ) : (
                          <span className="rounded bg-amber-100 px-1.5 py-0.5 text-[10px] font-semibold text-amber-700 dark:bg-amber-500/15 dark:text-amber-300">
                            {t('enterpriseEvolution.initiatives.wizard.scope.subTabs.moduleUnidentifiedTag')}
                          </span>
                        )}
                        <span className={`rounded px-1.5 py-0.5 text-[10px] font-semibold ${
                          candidate.assessmentStatusCode === 'ConfirmedChange'
                            ? 'bg-emerald-100 text-emerald-700 dark:bg-emerald-500/10 dark:text-emerald-300'
                            : 'bg-amber-100 text-amber-700 dark:bg-amber-500/10 dark:text-amber-300'
                        }`}>
                          {candidate.assessmentStatusCode === 'ConfirmedChange'
                            ? 'Cambio confirmado'
                            : 'Requiere revisión'}
                        </span>
                      </span>
                      <span className="block text-slate-600 dark:text-white/60">{candidate.reasonStatement}</span>
                    </span>
                    <button
                      type="button"
                      onClick={() => addTechnologyCandidate(index)}
                      className="shrink-0 rounded-full bg-indigo-600 px-2.5 py-1 text-[10px] font-semibold text-white hover:brightness-105"
                    >
                      {candidate.assessmentStatusCode === 'ConfirmedChange'
                        ? t('common.add')
                        : 'Agregar para revisar'}
                    </button>
                  </div>
                ))}
              </div>
            )}

            <div className="border-t border-slate-200 pt-3 dark:border-white/10">
              <button
                type="button"
                onClick={() => setIsAddTechnologyModalOpen(true)}
                className="flex items-center gap-1 rounded-full border border-dashed border-indigo-300 px-3 py-1.5 text-xs font-semibold text-indigo-600 hover:bg-indigo-50 dark:border-indigo-500/30 dark:text-indigo-300 dark:hover:bg-indigo-500/10"
              >
                <Plus className="h-3.5 w-3.5" />
                {t('enterpriseEvolution.initiatives.wizard.scope.subTabs.addAnotherApplicationHeading')}
              </button>
            </div>
          </div>
        ) : scopeSubTab === 'departments' ? (
          <div className="space-y-3">
            {departmentCandidates.length > 0 && (
              <div className="space-y-2">
                {departmentCandidates
                  .filter((candidate) => candidate.departmentRelationshipTypeCode !== 'Implementation')
                  .map((candidate, index) => (
                  <div
                    key={`${candidate.referenceId}-${index}`}
                    className="flex items-start justify-between gap-2 rounded-lg border border-teal-200 bg-white p-2.5 text-xs dark:border-teal-500/20 dark:bg-white/5"
                  >
                    <span className="flex-1 space-y-1">
                      <span className="flex flex-wrap items-center gap-1.5">
                        <span className="rounded bg-slate-100 px-1.5 py-0.5 text-[10px] font-semibold text-slate-600 dark:bg-white/10 dark:text-white/60">
                          {t('enterpriseEvolution.initiatives.wizard.scope.subTabs.departmentTag')}
                        </span>
                        <span className="font-semibold text-slate-800 dark:text-white">{candidate.title}</span>
                        <span
                          className={
                            candidate.departmentRelationshipTypeCode === 'Implementation'
                              ? 'rounded bg-amber-100 px-1.5 py-0.5 text-[10px] font-semibold text-amber-700 dark:bg-amber-500/10 dark:text-amber-300'
                              : 'rounded bg-emerald-100 px-1.5 py-0.5 text-[10px] font-semibold text-emerald-700 dark:bg-emerald-500/10 dark:text-emerald-300'
                          }
                        >
                          {candidate.departmentRelationshipTypeCode === 'Implementation'
                            ? t('enterpriseEvolution.initiatives.wizard.scope.subTabs.roleRelationshipImplementation')
                            : t('enterpriseEvolution.initiatives.wizard.scope.subTabs.roleRelationshipImpacted')}
                        </span>
                      </span>
                      <span className="block text-slate-600 dark:text-white/60">{candidate.reasonStatement}</span>
                    </span>
                    <button
                      type="button"
                      onClick={() => addDepartmentCandidate(index)}
                      className="shrink-0 rounded-full bg-indigo-600 px-2.5 py-1 text-[10px] font-semibold text-white hover:brightness-105"
                    >
                      {t('common.add')}
                    </button>
                  </div>
                ))}
              </div>
            )}

            <div className="border-t border-slate-200 pt-3 dark:border-white/10">
              <p className="mb-2 text-xs font-semibold text-slate-600 dark:text-white/70">
                {t('enterpriseEvolution.initiatives.wizard.scope.subTabs.addAnotherDepartmentHeading')}
              </p>
              <label className={labelClass}>{t('enterpriseEvolution.initiatives.wizard.scope.subTabs.departmentsPickerLabel')}</label>
              <select
                value={newDepartmentRefId}
                onChange={(e) => setNewDepartmentRefId(e.target.value)}
                className={selectClass}
              >
                <option value="">{t('enterpriseEvolution.initiatives.wizard.scope.referenceRequired')}</option>
                {departments.map((d) => (
                  <option key={d.departmentId} value={d.departmentId}>
                    {d.name}
                  </option>
                ))}
              </select>
              {departments.length === 0 && (
                <p className="mt-1 text-[11px] text-amber-600 dark:text-amber-300">
                  {t('enterpriseEvolution.initiatives.wizard.scope.noInventoryYet')}
                </p>
              )}
            </div>
            <div>
              <label className={labelClass}>{t('enterpriseEvolution.initiatives.wizard.scope.subTabs.departmentReasonLabel')}</label>
              <textarea
                value={newDepartmentReason}
                onChange={(e) => setNewDepartmentReason(e.target.value)}
                placeholder={t('enterpriseEvolution.initiatives.wizard.scope.subTabs.departmentReasonPlaceholder') ?? undefined}
                className={textareaClass}
              />
            </div>
            <div className="flex justify-end">
              <button
                type="button"
                onClick={addDepartmentScope}
                disabled={!selectedDepartment || !newDepartmentReason.trim() || createScopeMutation.isPending}
                className="flex h-[38px] items-center gap-1 rounded-lg bg-indigo-600 px-3 text-xs font-semibold text-white hover:brightness-105 disabled:opacity-40"
              >
                <Plus className="h-3.5 w-3.5" />
                {t('common.add')}
              </button>
            </div>
          </div>
        ) : scopeSubTab === 'roles' ? (
          <div className="space-y-3">
            {roleCandidates.length > 0 && (
              <div className="space-y-2">
                {roleCandidates
                  .filter((candidate) => candidate.roleRelationshipTypeCode !== 'Implementation')
                  .map((candidate, index) => (
                  <div
                    key={`${candidate.referenceId}-${index}`}
                    className="flex items-start justify-between gap-2 rounded-lg border border-violet-200 bg-white p-2.5 text-xs dark:border-violet-500/20 dark:bg-white/5"
                  >
                    <span className="flex-1 space-y-1">
                      <span className="flex flex-wrap items-center gap-1.5">
                        <span className="rounded bg-slate-100 px-1.5 py-0.5 text-[10px] font-semibold text-slate-600 dark:bg-white/10 dark:text-white/60">
                          {t('enterpriseEvolution.initiatives.wizard.scope.subTabs.roleTag')}
                        </span>
                        <span className="font-semibold text-slate-800 dark:text-white">{candidate.title}</span>
                        <span
                          className={
                            candidate.roleRelationshipTypeCode === 'Implementation'
                              ? 'rounded bg-amber-100 px-1.5 py-0.5 text-[10px] font-semibold text-amber-700 dark:bg-amber-500/10 dark:text-amber-300'
                              : 'rounded bg-emerald-100 px-1.5 py-0.5 text-[10px] font-semibold text-emerald-700 dark:bg-emerald-500/10 dark:text-emerald-300'
                          }
                        >
                          {candidate.roleRelationshipTypeCode === 'Implementation'
                            ? t('enterpriseEvolution.initiatives.wizard.scope.subTabs.roleRelationshipImplementation')
                            : t('enterpriseEvolution.initiatives.wizard.scope.subTabs.roleRelationshipImpacted')}
                        </span>
                      </span>
                      <span className="block text-slate-600 dark:text-white/60">{candidate.reasonStatement}</span>
                    </span>
                    <button
                      type="button"
                      onClick={() => addRoleCandidate(index)}
                      className="shrink-0 rounded-full bg-indigo-600 px-2.5 py-1 text-[10px] font-semibold text-white hover:brightness-105"
                    >
                      {t('common.add')}
                    </button>
                  </div>
                ))}
              </div>
            )}

            <div className="border-t border-slate-200 pt-3 dark:border-white/10">
              <p className="mb-2 text-xs font-semibold text-slate-600 dark:text-white/70">
                {t('enterpriseEvolution.initiatives.wizard.scope.subTabs.addAnotherRoleHeading')}
              </p>
              <label className={labelClass}>{t('enterpriseEvolution.initiatives.wizard.scope.subTabs.rolesPickerLabel')}</label>
              <select
                value={newRoleRefId}
                onChange={(e) => setNewRoleRefId(e.target.value)}
                className={selectClass}
              >
                <option value="">{t('enterpriseEvolution.initiatives.wizard.scope.referenceRequired')}</option>
                {jobRoles.map((r: JobRoleDto) => (
                  <option key={r.jobRoleId} value={r.jobRoleId}>
                    {r.title}
                  </option>
                ))}
              </select>
              {jobRoles.length === 0 && (
                <p className="mt-1 text-[11px] text-amber-600 dark:text-amber-300">
                  {t('enterpriseEvolution.initiatives.wizard.scope.noInventoryYet')}
                </p>
              )}
            </div>
            <div>
              <label className={labelClass}>{t('enterpriseEvolution.initiatives.wizard.scope.subTabs.roleReasonLabel')}</label>
              <textarea
                value={newRoleReason}
                onChange={(e) => setNewRoleReason(e.target.value)}
                placeholder={t('enterpriseEvolution.initiatives.wizard.scope.subTabs.roleReasonPlaceholder') ?? undefined}
                className={textareaClass}
              />
            </div>
            <div className="flex justify-end">
              <button
                type="button"
                onClick={addRoleScope}
                disabled={!selectedRole || !newRoleReason.trim() || createScopeMutation.isPending}
                className="flex h-[38px] items-center gap-1 rounded-lg bg-indigo-600 px-3 text-xs font-semibold text-white hover:brightness-105 disabled:opacity-40"
              >
                <Plus className="h-3.5 w-3.5" />
                {t('common.add')}
              </button>
            </div>
          </div>
        ) : (
          <p className="rounded-xl border border-dashed border-slate-200 bg-slate-50 p-4 text-center text-xs text-slate-400 dark:border-white/10 dark:bg-white/5 dark:text-white/40">
            {t('enterpriseEvolution.initiatives.wizard.scope.subTabs.comingSoon')}
          </p>
        )}
      </section>
      )}

      {isAddProcessModalOpen && (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-black/60 p-4 backdrop-blur-sm">
          <div className="w-full max-w-lg rounded-2xl border border-slate-200 bg-white p-5 shadow-2xl dark:border-white/10 dark:bg-slate-900">
            <div className="mb-3 flex items-center justify-between">
              <h3 className="text-sm font-semibold text-slate-800 dark:text-white">
                {t('enterpriseEvolution.initiatives.wizard.scope.subTabs.addAnotherProcessHeading')}
              </h3>
              <button
                type="button"
                onClick={() => setIsAddProcessModalOpen(false)}
                className="rounded-full p-1 text-slate-400 hover:bg-slate-100 dark:text-white/40 dark:hover:bg-white/10"
              >
                <X className="h-4 w-4" />
              </button>
            </div>
            <div className="space-y-3">
              <div>
                <label className={labelClass}>{t('enterpriseEvolution.initiatives.wizard.scope.subTabs.processesPickerLabel')}</label>
                <select
                  value={newProcessPolicyRefId}
                  onChange={(e) => setNewProcessPolicyRefId(e.target.value)}
                  className={selectClass}
                >
                  <option value="">{t('enterpriseEvolution.initiatives.wizard.scope.referenceRequired')}</option>
                  {processPolicyOptions.map((o) => (
                    <option key={o.id} value={o.id}>
                      [{o.typeCode === 'POLICY' ? t('enterpriseEvolution.initiatives.wizard.scope.subTabs.policyTag') : t('enterpriseEvolution.initiatives.wizard.scope.subTabs.processTag')}] {o.title}
                    </option>
                  ))}
                </select>
                {processPolicyOptions.length === 0 && (
                  <p className="mt-1 text-[11px] text-amber-600 dark:text-amber-300">
                    {t('enterpriseEvolution.initiatives.wizard.scope.noInventoryYet')}
                  </p>
                )}
              </div>
              <div>
                <label className={labelClass}>{t('enterpriseEvolution.initiatives.wizard.scope.subTabs.reasonLabel')}</label>
                <textarea
                  value={newProcessPolicyReason}
                  onChange={(e) => setNewProcessPolicyReason(e.target.value)}
                  placeholder={t('enterpriseEvolution.initiatives.wizard.scope.subTabs.reasonPlaceholder') ?? undefined}
                  className={textareaClass}
                />
              </div>
              <div className="flex justify-end gap-2">
                <button
                  type="button"
                  onClick={() => setIsAddProcessModalOpen(false)}
                  className="rounded-full px-3 py-1.5 text-xs font-semibold text-slate-500 hover:bg-slate-100 dark:text-white/50 dark:hover:bg-white/10"
                >
                  {t('enterpriseEvolution.initiatives.wizard.scope.discard')}
                </button>
                <button
                  type="button"
                  onClick={addProcessPolicyScope}
                  disabled={!selectedProcessPolicy || !newProcessPolicyReason.trim() || createScopeMutation.isPending}
                  className="flex items-center gap-1 rounded-lg bg-indigo-600 px-3 py-1.5 text-xs font-semibold text-white hover:brightness-105 disabled:opacity-40"
                >
                  <Plus className="h-3.5 w-3.5" />
                  {t('common.add')}
                </button>
              </div>
            </div>
          </div>
        </div>
      )}

      {isAddTechnologyModalOpen && (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-black/60 p-4 backdrop-blur-sm">
          <div className="w-full max-w-lg rounded-2xl border border-slate-200 bg-white p-5 shadow-2xl dark:border-white/10 dark:bg-slate-900">
            <div className="mb-3 flex items-center justify-between">
              <h3 className="text-sm font-semibold text-slate-800 dark:text-white">
                {t('enterpriseEvolution.initiatives.wizard.scope.subTabs.addAnotherApplicationHeading')}
              </h3>
              <button
                type="button"
                onClick={() => setIsAddTechnologyModalOpen(false)}
                className="rounded-full p-1 text-slate-400 hover:bg-slate-100 dark:text-white/40 dark:hover:bg-white/10"
              >
                <X className="h-4 w-4" />
              </button>
            </div>

            <div className="mb-3 flex gap-1.5 rounded-full bg-slate-100 p-1 dark:bg-white/5">
              <button
                type="button"
                onClick={() => setNewTechnologyItemType('application')}
                className={`flex flex-1 items-center justify-center gap-1.5 rounded-full px-3 py-1.5 text-xs font-semibold transition ${
                  newTechnologyItemType === 'application'
                    ? 'bg-sky-600 text-white'
                    : 'text-slate-500 hover:bg-slate-200 dark:text-white/50 dark:hover:bg-white/10'
                }`}
              >
                <Cpu className="h-3.5 w-3.5" />
                {t('enterpriseEvolution.initiatives.wizard.scope.subTabs.applicationTypeToggleLabel')}
              </button>
              <button
                type="button"
                onClick={() => setNewTechnologyItemType('tool')}
                className={`flex flex-1 items-center justify-center gap-1.5 rounded-full px-3 py-1.5 text-xs font-semibold transition ${
                  newTechnologyItemType === 'tool'
                    ? 'bg-amber-600 text-white'
                    : 'text-slate-500 hover:bg-slate-200 dark:text-white/50 dark:hover:bg-white/10'
                }`}
              >
                <Wrench className="h-3.5 w-3.5" />
                {t('enterpriseEvolution.initiatives.wizard.scope.subTabs.toolTypeToggleLabel')}
              </button>
            </div>

            {newTechnologyItemType === 'tool' ? (
              <div className="space-y-3">
                <p className="rounded-xl border border-amber-200 bg-amber-50/60 p-3 text-[11px] text-amber-700 dark:border-amber-500/20 dark:bg-amber-500/5 dark:text-amber-300">
                  {t('enterpriseEvolution.initiatives.wizard.scope.subTabs.toolHint')}
                </p>
                <div>
                  <label className={labelClass}>{t('enterpriseEvolution.initiatives.wizard.scope.subTabs.toolTitleLabel')}</label>
                  <input
                    type="text"
                    value={newToolTitle}
                    onChange={(e) => setNewToolTitle(e.target.value)}
                    placeholder={t('enterpriseEvolution.initiatives.wizard.scope.subTabs.toolTitlePlaceholder') ?? undefined}
                    className={inputClass}
                  />
                </div>
                <div>
                  <label className={labelClass}>{t('enterpriseEvolution.initiatives.wizard.scope.currentStateStatementLabel')}</label>
                  <textarea
                    value={newToolToday}
                    onChange={(e) => setNewToolToday(e.target.value)}
                    placeholder={t('enterpriseEvolution.initiatives.wizard.scope.subTabs.toolTodayPlaceholder') ?? undefined}
                    className={textareaClass}
                  />
                </div>
                <div>
                  <label className={labelClass}>{t('enterpriseEvolution.initiatives.wizard.scope.futureStateStatementLabel')}</label>
                  <textarea
                    value={newToolTomorrow}
                    onChange={(e) => setNewToolTomorrow(e.target.value)}
                    placeholder={t('enterpriseEvolution.initiatives.wizard.scope.subTabs.toolTomorrowPlaceholder') ?? undefined}
                    className={textareaClass}
                  />
                </div>
                <div className="flex justify-end gap-2">
                  <button
                    type="button"
                    onClick={() => setIsAddTechnologyModalOpen(false)}
                    className="rounded-full px-3 py-1.5 text-xs font-semibold text-slate-500 hover:bg-slate-100 dark:text-white/50 dark:hover:bg-white/10"
                  >
                    {t('enterpriseEvolution.initiatives.wizard.scope.discard')}
                  </button>
                  <button
                    type="button"
                    onClick={addToolScope}
                    disabled={!newToolTitle.trim() || createScopeMutation.isPending}
                    className="flex items-center gap-1 rounded-lg bg-amber-600 px-3 py-1.5 text-xs font-semibold text-white hover:brightness-105 disabled:opacity-40"
                  >
                    <Plus className="h-3.5 w-3.5" />
                    {t('common.add')}
                  </button>
                </div>
              </div>
            ) : (
              <div className="space-y-3">
                <div>
                  <label className={labelClass}>{t('enterpriseEvolution.initiatives.wizard.scope.subTabs.applicationsPickerLabel')}</label>
                  <select
                    value={newTechnologyRefId}
                    onChange={(e) => {
                      setNewTechnologyRefId(e.target.value);
                      setNewTechnologyModuleId('');
                    }}
                    className={selectClass}
                  >
                    <option value="">{t('enterpriseEvolution.initiatives.wizard.scope.referenceRequired')}</option>
                    {technologyApps.map((a) => (
                      <option key={a.technologyApplicationId} value={a.technologyApplicationId}>
                        {a.name}
                      </option>
                    ))}
                  </select>
                  {technologyApps.length === 0 && (
                    <p className="mt-1 text-[11px] text-amber-600 dark:text-amber-300">
                      {t('enterpriseEvolution.initiatives.wizard.scope.noInventoryYet')}
                    </p>
                  )}
                </div>
                {selectedTechnology && selectedTechnology.modules && selectedTechnology.modules.length > 0 && (
                  <div>
                    <label className={labelClass}>{t('enterpriseEvolution.initiatives.wizard.scope.subTabs.modulePickerLabel')}</label>
                    <select
                      value={newTechnologyModuleId}
                      onChange={(e) => setNewTechnologyModuleId(e.target.value)}
                      className={selectClass}
                    >
                      <option value="">{t('enterpriseEvolution.initiatives.wizard.scope.subTabs.moduleUnidentifiedTag')}</option>
                      {selectedTechnology.modules.map((m) => (
                        <option key={m.technologyApplicationModuleId} value={m.technologyApplicationModuleId}>
                          {m.name}
                        </option>
                      ))}
                    </select>
                  </div>
                )}
                <div>
                  <label className={labelClass}>{t('enterpriseEvolution.initiatives.wizard.scope.subTabs.reasonLabel')}</label>
                  <textarea
                    value={newTechnologyReason}
                    onChange={(e) => setNewTechnologyReason(e.target.value)}
                    placeholder={t('enterpriseEvolution.initiatives.wizard.scope.subTabs.reasonPlaceholder') ?? undefined}
                    className={textareaClass}
                  />
                </div>
                <div className="flex justify-end gap-2">
                  <button
                    type="button"
                    onClick={() => setIsAddTechnologyModalOpen(false)}
                    className="rounded-full px-3 py-1.5 text-xs font-semibold text-slate-500 hover:bg-slate-100 dark:text-white/50 dark:hover:bg-white/10"
                  >
                    {t('enterpriseEvolution.initiatives.wizard.scope.discard')}
                  </button>
                  <button
                    type="button"
                    onClick={addTechnologyScope}
                    disabled={!selectedTechnology || !newTechnologyReason.trim() || createScopeMutation.isPending}
                    className="flex items-center gap-1 rounded-lg bg-indigo-600 px-3 py-1.5 text-xs font-semibold text-white hover:brightness-105 disabled:opacity-40"
                  >
                    <Plus className="h-3.5 w-3.5" />
                    {t('common.add')}
                  </button>
                </div>
              </div>
            )}
          </div>
        </div>
      )}

    </div>
  );
}
