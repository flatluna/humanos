import { useEffect, useMemo, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Plus, ScanSearch, Sparkles, Trash2 } from 'lucide-react';
import {
  analyzeScopeImpact,
  createChangeImpact,
  createChangeScope,
  createTargetBehavior,
  deleteChangeImpact,
  deleteChangeScope,
  deleteTargetBehavior,
  listChangeImpacts,
  listChangeScopes,
  listTargetBehaviors,
  type ProcessRoleImpactProposalDto,
  type ScopeImpactCandidateDto,
  type SaveChangeImpactRequest,
  type SaveChangeScopeRequest,
  type SaveTargetBehaviorRequest,
} from '@/api/changeScopeBehaviorApi';
import { assistWithOrchestrator } from '@/api/changeNarrativeApi';
import { getJobRoles, type JobRoleDto } from '@/api/orgStructureApi';

const inputClass =
  'mt-1 w-full rounded-lg border border-slate-200 bg-white px-3 py-2 text-sm text-slate-900 outline-none focus:border-brand-500 dark:border-white/10 dark:bg-white/5 dark:text-white';
const textareaClass = `${inputClass} min-h-[70px] resize-y`;
const labelClass = 'block text-xs font-medium text-slate-500 dark:text-white/50';
const selectClass = inputClass;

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

const IMPACT_TYPE_OPTIONS: Array<{ id: number; code: string; label: string }> = [
  { id: 1, code: 'PROCESS', label: 'Process' },
  { id: 2, code: 'ROLE', label: 'Role' },
  { id: 3, code: 'CAPABILITY', label: 'Capability' },
  { id: 4, code: 'TECHNOLOGY', label: 'Technology' },
  { id: 5, code: 'POLICY', label: 'Policy' },
  { id: 6, code: 'DEPARTMENT', label: 'Department' },
  { id: 7, code: 'METRIC', label: 'Metric' },
  { id: 8, code: 'COMMUNICATION', label: 'Communication' },
  { id: 9, code: 'CULTURE', label: 'Culture' },
];

function impactTypeIdFromCode(code: string): number {
  return IMPACT_TYPE_OPTIONS.find((o) => o.code === code)?.id ?? IMPACT_TYPE_OPTIONS[0].id;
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

  const [assistError, setAssistError] = useState<string | null>(null);
  const [proposal, setProposal] = useState<ProcessRoleImpactProposalDto | null>(null);
  // Maps the AI's short proposal codes ("S1", "I1") to the real row ids once the
  // human clicks "Add" on that proposed row — needed so dependent proposed rows
  // (an Impact that references a ScopeCode, a Behavior that references an
  // ImpactCode) can be saved with the real foreign key afterwards.
  const [scopeCodeToId, setScopeCodeToId] = useState<Record<string, string>>({});
  const [impactCodeToId, setImpactCodeToId] = useState<Record<string, string>>({});

  const [newScopeStatement, setNewScopeStatement] = useState('');
  const [newScopeTypeId, setNewScopeTypeId] = useState(SCOPE_TYPE_OPTIONS[0].id);
  const [newInclusionTypeId, setNewInclusionTypeId] = useState(INCLUSION_TYPE_OPTIONS[0].id);

  const [newImpactStatement, setNewImpactStatement] = useState('');
  const [newImpactTypeId, setNewImpactTypeId] = useState(IMPACT_TYPE_OPTIONS[0].id);
  const [newImpactScopeId, setNewImpactScopeId] = useState('');

  // Per-scope "Analyze Impact with AI" — which Scope row's candidates are
  // currently expanded, the editable candidate rows themselves (the human can
  // tweak type/statement or discard before adding), and any error.
  const [analyzingScopeId, setAnalyzingScopeId] = useState<string | null>(null);
  const [scopeCandidates, setScopeCandidates] = useState<Record<string, ScopeImpactCandidateDto[]>>({});
  const [analyzeError, setAnalyzeError] = useState<string | null>(null);

  const [newBehaviorCode, setNewBehaviorCode] = useState('');
  const [newTrigger, setNewTrigger] = useState('');
  const [newBehaviorStatement, setNewBehaviorStatement] = useState('');
  const [newExpectedOutput, setNewExpectedOutput] = useState('');
  const [newEvidenceRule, setNewEvidenceRule] = useState('');
  const [newActorRoleId, setNewActorRoleId] = useState('');
  const [newRelatedImpactId, setNewRelatedImpactId] = useState('');

  const language = i18n.language?.startsWith('en') ? 'en' : 'es';

  const scopesQuery = useQuery({
    queryKey: ['change-scopes', initiativeId],
    queryFn: () => listChangeScopes(initiativeId),
    enabled: Boolean(initiativeId),
  });

  const behaviorsQuery = useQuery({
    queryKey: ['target-behaviors', initiativeId],
    queryFn: () => listTargetBehaviors(initiativeId),
    enabled: Boolean(initiativeId),
  });

  const impactsQuery = useQuery({
    queryKey: ['change-impacts', initiativeId],
    queryFn: () => listChangeImpacts(initiativeId),
    enabled: Boolean(initiativeId),
  });

  const jobRolesQuery = useQuery({
    queryKey: ['job-roles', tenantId],
    queryFn: () => getJobRoles(tenantId!),
    enabled: Boolean(tenantId),
  });

  const jobRoles = jobRolesQuery.data ?? [];

  const assistMutation = useMutation({
    mutationFn: () => assistWithOrchestrator<ProcessRoleImpactProposalDto>(initiativeId, 'scope-behavior', language),
    onSuccess: (result) => {
      setProposal(result.proposal);
      setScopeCodeToId({});
      setImpactCodeToId({});
    },
    onError: (error: unknown) => {
      setAssistError(error instanceof Error ? error.message : t('common.unexpectedError'));
    },
  });

  const createScopeMutation = useMutation({
    mutationFn: (body: SaveChangeScopeRequest) => createChangeScope(initiativeId, body),
    onSuccess: () => void queryClient.invalidateQueries({ queryKey: ['change-scopes', initiativeId] }),
  });

  const deleteScopeMutation = useMutation({
    mutationFn: (id: string) => deleteChangeScope(id),
    onSuccess: () => void queryClient.invalidateQueries({ queryKey: ['change-scopes', initiativeId] }),
  });

  const createImpactMutation = useMutation({
    mutationFn: (body: SaveChangeImpactRequest) => createChangeImpact(initiativeId, body),
    onSuccess: () => void queryClient.invalidateQueries({ queryKey: ['change-impacts', initiativeId] }),
  });

  const deleteImpactMutation = useMutation({
    mutationFn: (id: string) => deleteChangeImpact(id),
    onSuccess: () => void queryClient.invalidateQueries({ queryKey: ['change-impacts', initiativeId] }),
  });

  const analyzeScopeImpactMutation = useMutation({
    mutationFn: (changeScopeId: string) => analyzeScopeImpact(changeScopeId, language),
    onSuccess: (result) => {
      setScopeCandidates((m) => ({ ...m, [result.changeScopeId]: result.candidates }));
      setAnalyzeError(null);
    },
    onError: (error: unknown) => {
      setAnalyzeError(error instanceof Error ? error.message : t('common.unexpectedError'));
    },
  });

  const createBehaviorMutation = useMutation({
    mutationFn: (body: SaveTargetBehaviorRequest) => createTargetBehavior(initiativeId, body),
    onSuccess: () => void queryClient.invalidateQueries({ queryKey: ['target-behaviors', initiativeId] }),
  });

  const deleteBehaviorMutation = useMutation({
    mutationFn: (id: string) => deleteTargetBehavior(id),
    onSuccess: () => void queryClient.invalidateQueries({ queryKey: ['target-behaviors', initiativeId] }),
  });

  useEffect(() => {
    // Suggest the next free behavior code ("B1", "B2", ...) for the add form.
    const existing = behaviorsQuery.data ?? [];
    let n = existing.length + 1;
    let code = `B${n}`;
    while (existing.some((b) => b.behaviorCode === code)) {
      n += 1;
      code = `B${n}`;
    }
    setNewBehaviorCode((prev) => (prev ? prev : code));
  }, [behaviorsQuery.data]);

  const addScope = () => {
    if (!newScopeStatement.trim()) return;
    createScopeMutation.mutate({
      scopeTypeId: newScopeTypeId,
      inclusionTypeId: newInclusionTypeId,
      scopeStatement: newScopeStatement.trim(),
    });
    setNewScopeStatement('');
  };

  const addImpact = () => {
    if (!newImpactStatement.trim() || !newImpactScopeId) return;
    createImpactMutation.mutate({
      changeScopeId: newImpactScopeId,
      impactTypeId: newImpactTypeId,
      impactStatement: newImpactStatement.trim(),
    });
    setNewImpactStatement('');
  };

  const toggleAnalyzeScope = (changeScopeId: string) => {
    setAnalyzeError(null);
    if (analyzingScopeId === changeScopeId) {
      setAnalyzingScopeId(null);
      return;
    }
    setAnalyzingScopeId(changeScopeId);
    if (!scopeCandidates[changeScopeId]) {
      analyzeScopeImpactMutation.mutate(changeScopeId);
    }
  };

  const updateCandidate = (changeScopeId: string, index: number, patch: Partial<ScopeImpactCandidateDto>) => {
    setScopeCandidates((m) => ({
      ...m,
      [changeScopeId]: m[changeScopeId].map((c, i) => (i === index ? { ...c, ...patch } : c)),
    }));
  };

  const discardCandidate = (changeScopeId: string, index: number) => {
    setScopeCandidates((m) => ({
      ...m,
      [changeScopeId]: m[changeScopeId].filter((_, i) => i !== index),
    }));
  };

  const addCandidate = (changeScopeId: string, index: number) => {
    const candidate = scopeCandidates[changeScopeId]?.[index];
    if (!candidate || !candidate.impactStatement.trim()) return;
    createImpactMutation.mutate(
      {
        changeScopeId,
        impactTypeId: impactTypeIdFromCode(candidate.impactTypeCode),
        impactStatement: candidate.impactStatement.trim(),
        sourceNarrativeElement: candidate.sourceNarrativeElement || null,
        confidenceLevel: candidate.confidenceLevel || null,
        reasoningStatement: candidate.reasoningStatement || null,
      },
      { onSuccess: () => discardCandidate(changeScopeId, index) },
    );
  };

  const addBehavior = () => {
    if (!newBehaviorCode.trim() || !newTrigger.trim() || !newBehaviorStatement.trim() || !newEvidenceRule.trim()) return;
    createBehaviorMutation.mutate({
      behaviorCode: newBehaviorCode.trim(),
      actorRoleId: newActorRoleId || null,
      relatedImpactId: newRelatedImpactId || null,
      triggerStatement: newTrigger.trim(),
      behaviorStatement: newBehaviorStatement.trim(),
      expectedOutput: newExpectedOutput.trim() || null,
      evidenceRule: newEvidenceRule.trim(),
    });
    setNewBehaviorCode('');
    setNewTrigger('');
    setNewBehaviorStatement('');
    setNewExpectedOutput('');
    setNewEvidenceRule('');
    setNewActorRoleId('');
    setNewRelatedImpactId('');
  };

  const addProposedScope = (index: number) => {
    const row = proposal?.scopeElements[index];
    if (!row) return;
    createScopeMutation.mutate(
      {
        scopeTypeId: scopeTypeIdFromCode(row.scopeTypeCode),
        inclusionTypeId: inclusionTypeIdFromCode(row.inclusionTypeCode),
        scopeStatement: row.scopeStatement,
      },
      {
        onSuccess: (created) => setScopeCodeToId((m) => ({ ...m, [row.scopeCode]: created.changeScopeId })),
      },
    );
    setProposal((p) => (p ? { ...p, scopeElements: p.scopeElements.filter((_, i) => i !== index) } : p));
  };

  const addProposedImpact = (index: number) => {
    const row = proposal?.impactElements[index];
    if (!row) return;
    const changeScopeId = scopeCodeToId[row.scopeCode];
    if (!changeScopeId) return;
    createImpactMutation.mutate(
      {
        changeScopeId,
        impactTypeId: impactTypeIdFromCode(row.impactTypeCode),
        impactStatement: row.impactStatement,
        sourceNarrativeElement: row.sourceNarrativeElement || null,
      },
      {
        onSuccess: (created) => setImpactCodeToId((m) => ({ ...m, [row.impactCode]: created.changeImpactId })),
      },
    );
    setProposal((p) => (p ? { ...p, impactElements: p.impactElements.filter((_, i) => i !== index) } : p));
  };

  const addProposedBehavior = (index: number) => {
    const row = proposal?.targetBehaviors[index];
    if (!row) return;
    const relatedImpactId = impactCodeToId[row.relatedImpactCode] ?? null;
    createBehaviorMutation.mutate({
      behaviorCode: row.behaviorCode,
      relatedImpactId,
      triggerStatement: row.triggerStatement,
      behaviorStatement: row.behaviorStatement,
      expectedOutput: row.expectedOutput || null,
      evidenceRule: row.evidenceRule,
    });
    setProposal((p) => (p ? { ...p, targetBehaviors: p.targetBehaviors.filter((_, i) => i !== index) } : p));
  };

  const jobRoleLabel = useMemo(() => {
    const map = new Map<string, JobRoleDto>(jobRoles.map((r) => [r.jobRoleId, r]));
    return (id: string | null) => (id ? map.get(id)?.title ?? id : null);
  }, [jobRoles]);

  return (
    <div className="space-y-6">
      <section className="space-y-4 rounded-2xl border border-slate-200 bg-white p-6 dark:border-white/10 dark:bg-white/5">
        <div className="flex items-center justify-between gap-2 border-b border-slate-100 pb-3 dark:border-white/5">
          <div className="flex items-center gap-2">
            <span className="flex h-7 w-7 items-center justify-center rounded-lg bg-violet-100 text-violet-600 dark:bg-violet-500/15 dark:text-violet-300">
              <ScanSearch className="h-4 w-4" />
            </span>
            <h2 className="text-sm font-semibold text-slate-900 dark:text-white">
              {t('enterpriseEvolution.initiatives.wizard.steps.scope.title')}
            </h2>
          </div>
          <button
            type="button"
            onClick={() => {
              setAssistError(null);
              assistMutation.mutate();
            }}
            disabled={assistMutation.isPending}
            className="inline-flex items-center gap-1.5 rounded-full bg-fuchsia-50 px-3.5 py-1.5 text-[11px] font-semibold text-fuchsia-700 hover:bg-fuchsia-100 disabled:opacity-50 dark:bg-fuchsia-500/10 dark:text-fuchsia-300 dark:hover:bg-fuchsia-500/20"
          >
            <Sparkles className="h-3.5 w-3.5" />
            {assistMutation.isPending
              ? t('enterpriseEvolution.initiatives.wizard.scope.assisting')
              : t('enterpriseEvolution.initiatives.wizard.scope.assistButton')}
          </button>
        </div>

        {assistError && (
          <div className="rounded-xl border border-rose-200 bg-rose-50 p-3 text-xs text-rose-700 dark:border-rose-500/20 dark:bg-rose-500/10 dark:text-rose-300">
            {assistError}
          </div>
        )}

        {proposal && (proposal.scopeElements.length > 0 || proposal.impactElements.length > 0 || proposal.targetBehaviors.length > 0) && (
          <div className="space-y-3 rounded-xl border border-fuchsia-200 bg-fuchsia-50/60 p-4 dark:border-fuchsia-500/20 dark:bg-fuchsia-500/5">
            <p className="text-[11px] font-semibold uppercase tracking-wide text-fuchsia-700 dark:text-fuchsia-300">
              {t('enterpriseEvolution.initiatives.wizard.scope.proposalTitle')}
            </p>
            {proposal.scopeElements.map((row, index) => (
              <div key={`scope-proposal-${index}`} className="flex items-start justify-between gap-2 rounded-lg bg-white p-2.5 text-xs dark:bg-white/5">
                <span className="flex-1">
                  <span className="mr-1.5 rounded bg-slate-100 px-1.5 py-0.5 text-[10px] font-semibold text-slate-600 dark:bg-white/10 dark:text-white/60">
                    {row.scopeCode} · {row.scopeTypeCode} · {row.inclusionTypeCode}
                  </span>
                  {row.scopeStatement}
                </span>
                <button
                  type="button"
                  onClick={() => addProposedScope(index)}
                  className="shrink-0 rounded-full bg-indigo-600 px-2.5 py-1 text-[10px] font-semibold text-white hover:brightness-105"
                >
                  {t('common.add')}
                </button>
              </div>
            ))}
            {proposal.impactElements.map((row, index) => {
              const scopeReady = Boolean(scopeCodeToId[row.scopeCode]);
              return (
                <div key={`impact-proposal-${index}`} className="flex items-start justify-between gap-2 rounded-lg bg-white p-2.5 text-xs dark:bg-white/5">
                  <span className="flex-1">
                    <span className="mr-1.5 rounded bg-slate-100 px-1.5 py-0.5 text-[10px] font-semibold text-slate-600 dark:bg-white/10 dark:text-white/60">
                      {row.impactCode} · {row.impactTypeCode} · ({row.scopeCode})
                    </span>
                    {row.impactStatement}
                  </span>
                  <button
                    type="button"
                    onClick={() => addProposedImpact(index)}
                    disabled={!scopeReady}
                    title={scopeReady ? undefined : t('enterpriseEvolution.initiatives.wizard.scope.addScopeFirst')}
                    className="shrink-0 rounded-full bg-indigo-600 px-2.5 py-1 text-[10px] font-semibold text-white hover:brightness-105 disabled:opacity-40"
                  >
                    {t('common.add')}
                  </button>
                </div>
              );
            })}
            {proposal.targetBehaviors.map((row, index) => {
              const impactReady = Boolean(impactCodeToId[row.relatedImpactCode]);
              return (
                <div key={`behavior-proposal-${index}`} className="flex items-start justify-between gap-2 rounded-lg bg-white p-2.5 text-xs dark:bg-white/5">
                  <span className="flex-1">
                    <span className="mr-1.5 rounded bg-slate-100 px-1.5 py-0.5 text-[10px] font-semibold text-slate-600 dark:bg-white/10 dark:text-white/60">
                      {row.behaviorCode} · ({row.relatedImpactCode})
                    </span>
                    {row.triggerStatement} → {row.behaviorStatement}
                  </span>
                  <button
                    type="button"
                    onClick={() => addProposedBehavior(index)}
                    disabled={!impactReady}
                    title={impactReady ? undefined : t('enterpriseEvolution.initiatives.wizard.scope.addImpactFirst')}
                    className="shrink-0 rounded-full bg-indigo-600 px-2.5 py-1 text-[10px] font-semibold text-white hover:brightness-105 disabled:opacity-40"
                  >
                    {t('common.add')}
                  </button>
                </div>
              );
            })}
          </div>
        )}
      </section>

      <section className="space-y-4 rounded-2xl border border-slate-200 bg-white p-6 dark:border-white/10 dark:bg-white/5">
        <h3 className="text-sm font-semibold text-slate-900 dark:text-white">
          {t('enterpriseEvolution.initiatives.wizard.scope.scopeListTitle')}
        </h3>

        <ul className="space-y-1.5">
          {(scopesQuery.data ?? []).map((row) => (
            <li
              key={row.changeScopeId}
              className="rounded-lg border border-slate-200 bg-slate-50 px-3 py-2 text-sm text-slate-700 dark:border-white/10 dark:bg-white/5 dark:text-white/80"
            >
              <div className="flex items-start justify-between gap-2">
                <span className="flex-1">
                  <span className="mr-1.5 rounded bg-slate-200 px-1.5 py-0.5 text-[10px] font-semibold text-slate-600 dark:bg-white/10 dark:text-white/60">
                    {row.scopeTypeCode} · {row.inclusionTypeCode}
                  </span>
                  {row.scopeStatement}
                </span>
                <div className="flex shrink-0 items-center gap-1">
                  <button
                    type="button"
                    onClick={() => toggleAnalyzeScope(row.changeScopeId)}
                    title={t('enterpriseEvolution.initiatives.wizard.scope.analyzeImpactButton')}
                    className="rounded-full p-1 text-indigo-500 hover:bg-indigo-100 dark:text-indigo-300 dark:hover:bg-indigo-500/10"
                  >
                    <Sparkles className="h-3.5 w-3.5" />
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

              {analyzingScopeId === row.changeScopeId && (
                <div className="mt-2 space-y-2 rounded-lg border border-indigo-200 bg-indigo-50/60 p-2.5 dark:border-indigo-500/20 dark:bg-indigo-500/5">
                  <p className="flex items-center gap-1.5 text-[11px] font-semibold text-indigo-600 dark:text-indigo-300">
                    <Sparkles className="h-3 w-3" />
                    {t('enterpriseEvolution.initiatives.wizard.scope.analyzeImpactTitle')}
                  </p>

                  {analyzeScopeImpactMutation.isPending && (
                    <p className="text-xs text-indigo-500 dark:text-indigo-300">{t('enterpriseEvolution.initiatives.wizard.scope.analyzing')}</p>
                  )}
                  {analyzeError && <p className="text-xs text-rose-600 dark:text-rose-300">{analyzeError}</p>}

                  {(scopeCandidates[row.changeScopeId] ?? []).map((candidate, index) => (
                    <div
                      key={`candidate-${row.changeScopeId}-${index}`}
                      className="space-y-1.5 rounded-lg bg-white p-2 dark:bg-white/5"
                    >
                      <div className="flex items-center gap-1.5">
                        <select
                          value={candidate.impactTypeCode}
                          onChange={(e) => updateCandidate(row.changeScopeId, index, { impactTypeCode: e.target.value })}
                          className="rounded border border-slate-200 bg-white px-1.5 py-1 text-[11px] dark:border-white/10 dark:bg-white/5 dark:text-white"
                        >
                          {IMPACT_TYPE_OPTIONS.map((o) => (
                            <option key={o.code} value={o.code}>
                              {o.label}
                            </option>
                          ))}
                        </select>
                        <span
                          className={`rounded px-1.5 py-0.5 text-[10px] font-semibold ${
                            candidate.confidenceLevel === 'HIGH'
                              ? 'bg-emerald-100 text-emerald-700 dark:bg-emerald-500/10 dark:text-emerald-300'
                              : candidate.confidenceLevel === 'LOW'
                                ? 'bg-slate-200 text-slate-500 dark:bg-white/10 dark:text-white/50'
                                : 'bg-amber-100 text-amber-700 dark:bg-amber-500/10 dark:text-amber-300'
                          }`}
                        >
                          {candidate.confidenceLevel}
                        </span>
                      </div>
                      <textarea
                        value={candidate.impactStatement}
                        onChange={(e) => updateCandidate(row.changeScopeId, index, { impactStatement: e.target.value })}
                        className="w-full rounded border border-slate-200 bg-white px-2 py-1 text-xs text-slate-800 outline-none focus:border-indigo-400 dark:border-white/10 dark:bg-white/5 dark:text-white"
                      />
                      {candidate.reasoningStatement && (
                        <p className="text-[11px] italic text-slate-400 dark:text-white/40">{candidate.reasoningStatement}</p>
                      )}
                      <div className="flex justify-end gap-1.5">
                        <button
                          type="button"
                          onClick={() => discardCandidate(row.changeScopeId, index)}
                          className="rounded-full px-2 py-0.5 text-[10px] font-semibold text-slate-500 hover:bg-slate-100 dark:text-white/50 dark:hover:bg-white/10"
                        >
                          {t('enterpriseEvolution.initiatives.wizard.scope.discard')}
                        </button>
                        <button
                          type="button"
                          onClick={() => addCandidate(row.changeScopeId, index)}
                          className="rounded-full bg-indigo-600 px-2.5 py-0.5 text-[10px] font-semibold text-white hover:brightness-105"
                        >
                          {t('common.add')}
                        </button>
                      </div>
                    </div>
                  ))}

                  {!analyzeScopeImpactMutation.isPending && (scopeCandidates[row.changeScopeId]?.length ?? 0) === 0 && (
                    <p className="text-xs text-slate-400 dark:text-white/40">{t('enterpriseEvolution.initiatives.wizard.scope.noCandidates')}</p>
                  )}
                </div>
              )}
            </li>
          ))}
        </ul>


        <div className="grid grid-cols-1 gap-2 sm:grid-cols-[150px_150px_1fr_auto] sm:items-end">
          <div>
            <label className={labelClass}>{t('enterpriseEvolution.initiatives.wizard.scope.scopeTypeLabel')}</label>
            <select value={newScopeTypeId} onChange={(e) => setNewScopeTypeId(Number(e.target.value))} className={selectClass}>
              {SCOPE_TYPE_OPTIONS.map((o) => (
                <option key={o.id} value={o.id}>
                  {o.label}
                </option>
              ))}
            </select>
          </div>
          <div>
            <label className={labelClass}>{t('enterpriseEvolution.initiatives.wizard.scope.inclusionTypeLabel')}</label>
            <select value={newInclusionTypeId} onChange={(e) => setNewInclusionTypeId(Number(e.target.value))} className={selectClass}>
              {INCLUSION_TYPE_OPTIONS.map((o) => (
                <option key={o.id} value={o.id}>
                  {o.label}
                </option>
              ))}
            </select>
          </div>
          <div>
            <label className={labelClass}>{t('enterpriseEvolution.initiatives.wizard.scope.scopeStatementLabel')}</label>
            <input
              type="text"
              value={newScopeStatement}
              onChange={(e) => setNewScopeStatement(e.target.value)}
              className={inputClass}
            />
          </div>
          <button
            type="button"
            onClick={addScope}
            disabled={!newScopeStatement.trim() || createScopeMutation.isPending}
            className="mt-1 flex h-[38px] items-center gap-1 rounded-lg bg-indigo-600 px-3 text-xs font-semibold text-white hover:brightness-105 disabled:opacity-40"
          >
            <Plus className="h-3.5 w-3.5" />
            {t('common.add')}
          </button>
        </div>
      </section>

      <section className="space-y-4 rounded-2xl border border-slate-200 bg-white p-6 dark:border-white/10 dark:bg-white/5">
        <h3 className="text-sm font-semibold text-slate-900 dark:text-white">
          {t('enterpriseEvolution.initiatives.wizard.scope.impactListTitle')}
        </h3>

        <ul className="space-y-1.5">
          {(impactsQuery.data ?? []).map((row) => (
            <li
              key={row.changeImpactId}
              className="flex items-start justify-between gap-2 rounded-lg border border-slate-200 bg-slate-50 px-3 py-2 text-sm text-slate-700 dark:border-white/10 dark:bg-white/5 dark:text-white/80"
            >
              <span className="flex-1">
                <span className="mr-1.5 rounded bg-slate-200 px-1.5 py-0.5 text-[10px] font-semibold text-slate-600 dark:bg-white/10 dark:text-white/60">
                  {row.impactTypeCode}
                </span>
                {row.confidenceLevel && (
                  <span
                    className={`mr-1.5 rounded px-1.5 py-0.5 text-[10px] font-semibold ${
                      row.confidenceLevel === 'HIGH'
                        ? 'bg-emerald-100 text-emerald-700 dark:bg-emerald-500/10 dark:text-emerald-300'
                        : row.confidenceLevel === 'LOW'
                          ? 'bg-slate-200 text-slate-500 dark:bg-white/10 dark:text-white/50'
                          : 'bg-amber-100 text-amber-700 dark:bg-amber-500/10 dark:text-amber-300'
                    }`}
                    title={row.reasoningStatement ?? undefined}
                  >
                    ✨ {row.confidenceLevel}
                  </span>
                )}
                {row.impactStatement}
                {row.sourceNarrativeElement && (
                  <span className="ml-1.5 text-[11px] text-slate-400 dark:text-white/40">
                    ({t('enterpriseEvolution.initiatives.wizard.scope.sourceNarrativeLabel')}: {row.sourceNarrativeElement})
                  </span>
                )}
              </span>
              <button
                type="button"
                onClick={() => deleteImpactMutation.mutate(row.changeImpactId)}
                className="shrink-0 rounded-full p-1 text-slate-400 hover:bg-rose-100 hover:text-rose-600 dark:text-white/40 dark:hover:bg-rose-500/10 dark:hover:text-rose-300"
              >
                <Trash2 className="h-3.5 w-3.5" />
              </button>
            </li>
          ))}
        </ul>

        <div className="grid grid-cols-1 gap-2 sm:grid-cols-[180px_180px_1fr_auto] sm:items-end">
          <div>
            <label className={labelClass}>{t('enterpriseEvolution.initiatives.wizard.scope.impactScopeLabel')}</label>
            <select value={newImpactScopeId} onChange={(e) => setNewImpactScopeId(e.target.value)} className={selectClass}>
              <option value="">—</option>
              {(scopesQuery.data ?? []).map((s) => (
                <option key={s.changeScopeId} value={s.changeScopeId}>
                  {s.scopeStatement.slice(0, 48)}
                </option>
              ))}
            </select>
          </div>
          <div>
            <label className={labelClass}>{t('enterpriseEvolution.initiatives.wizard.scope.impactTypeLabel')}</label>
            <select value={newImpactTypeId} onChange={(e) => setNewImpactTypeId(Number(e.target.value))} className={selectClass}>
              {IMPACT_TYPE_OPTIONS.map((o) => (
                <option key={o.id} value={o.id}>
                  {o.label}
                </option>
              ))}
            </select>
          </div>
          <div>
            <label className={labelClass}>{t('enterpriseEvolution.initiatives.wizard.scope.impactStatementLabel')}</label>
            <input
              type="text"
              value={newImpactStatement}
              onChange={(e) => setNewImpactStatement(e.target.value)}
              className={inputClass}
            />
          </div>
          <button
            type="button"
            onClick={addImpact}
            disabled={!newImpactStatement.trim() || !newImpactScopeId || createImpactMutation.isPending}
            className="mt-1 flex h-[38px] items-center gap-1 rounded-lg bg-indigo-600 px-3 text-xs font-semibold text-white hover:brightness-105 disabled:opacity-40"
          >
            <Plus className="h-3.5 w-3.5" />
            {t('common.add')}
          </button>
        </div>
      </section>

      <section className="space-y-4 rounded-2xl border border-slate-200 bg-white p-6 dark:border-white/10 dark:bg-white/5">
        <h3 className="text-sm font-semibold text-slate-900 dark:text-white">
          {t('enterpriseEvolution.initiatives.wizard.scope.behaviorListTitle')}
        </h3>

        <ul className="space-y-1.5">
          {(behaviorsQuery.data ?? []).map((row) => (
            <li
              key={row.targetBehaviorId}
              className="rounded-lg border border-slate-200 bg-slate-50 px-3 py-2 text-sm text-slate-700 dark:border-white/10 dark:bg-white/5 dark:text-white/80"
            >
              <div className="flex items-start justify-between gap-2">
                <span className="flex-1">
                  <span className="mr-1.5 rounded bg-slate-200 px-1.5 py-0.5 text-[10px] font-semibold text-slate-600 dark:bg-white/10 dark:text-white/60">
                    {row.behaviorCode}
                  </span>
                  {row.triggerStatement} → {row.behaviorStatement}
                  {row.actorRoleId && (
                    <span className="ml-1.5 text-[11px] text-slate-400 dark:text-white/40">({jobRoleLabel(row.actorRoleId)})</span>
                  )}
                </span>
                <button
                  type="button"
                  onClick={() => deleteBehaviorMutation.mutate(row.targetBehaviorId)}
                  className="shrink-0 rounded-full p-1 text-slate-400 hover:bg-rose-100 hover:text-rose-600 dark:text-white/40 dark:hover:bg-rose-500/10 dark:hover:text-rose-300"
                >
                  <Trash2 className="h-3.5 w-3.5" />
                </button>
              </div>
              {row.relatedImpactStatement && (
                <p className="mt-1 text-[11px] text-slate-400 dark:text-white/40">
                  {t('enterpriseEvolution.initiatives.wizard.scope.relatedImpactLabel')}: {row.relatedImpactStatement}
                </p>
              )}
              {row.evidenceRule && (
                <p className="mt-1 text-[11px] text-slate-400 dark:text-white/40">
                  {t('enterpriseEvolution.initiatives.wizard.scope.evidenceRuleLabel')}: {row.evidenceRule}
                </p>
              )}
            </li>
          ))}
        </ul>

        <div className="grid grid-cols-1 gap-2 sm:grid-cols-2">
          <div>
            <label className={labelClass}>{t('enterpriseEvolution.initiatives.wizard.scope.behaviorCodeLabel')}</label>
            <input type="text" value={newBehaviorCode} onChange={(e) => setNewBehaviorCode(e.target.value)} className={inputClass} />
          </div>
          <div>
            <label className={labelClass}>{t('enterpriseEvolution.initiatives.wizard.scope.actorRoleLabel')}</label>
            <select value={newActorRoleId} onChange={(e) => setNewActorRoleId(e.target.value)} className={selectClass}>
              <option value="">—</option>
              {jobRoles.map((r) => (
                <option key={r.jobRoleId} value={r.jobRoleId}>
                  {r.title}
                </option>
              ))}
            </select>
          </div>
          <div>
            <label className={labelClass}>{t('enterpriseEvolution.initiatives.wizard.scope.relatedImpactLabel')}</label>
            <select value={newRelatedImpactId} onChange={(e) => setNewRelatedImpactId(e.target.value)} className={selectClass}>
              <option value="">—</option>
              {(impactsQuery.data ?? []).map((i) => (
                <option key={i.changeImpactId} value={i.changeImpactId}>
                  {i.impactStatement.slice(0, 48)}
                </option>
              ))}
            </select>
          </div>
          <div>
            <label className={labelClass}>{t('enterpriseEvolution.initiatives.wizard.scope.triggerStatementLabel')}</label>
            <textarea value={newTrigger} onChange={(e) => setNewTrigger(e.target.value)} className={textareaClass} />
          </div>
          <div>
            <label className={labelClass}>{t('enterpriseEvolution.initiatives.wizard.scope.behaviorStatementLabel')}</label>
            <textarea value={newBehaviorStatement} onChange={(e) => setNewBehaviorStatement(e.target.value)} className={textareaClass} />
          </div>
          <div>
            <label className={labelClass}>{t('enterpriseEvolution.initiatives.wizard.scope.expectedOutputLabel')}</label>
            <textarea value={newExpectedOutput} onChange={(e) => setNewExpectedOutput(e.target.value)} className={textareaClass} />
          </div>
          <div>
            <label className={labelClass}>{t('enterpriseEvolution.initiatives.wizard.scope.evidenceRuleLabel')}</label>
            <textarea value={newEvidenceRule} onChange={(e) => setNewEvidenceRule(e.target.value)} className={textareaClass} />
          </div>
        </div>
        <div className="flex justify-end">
          <button
            type="button"
            onClick={addBehavior}
            disabled={
              !newBehaviorCode.trim() ||
              !newTrigger.trim() ||
              !newBehaviorStatement.trim() ||
              !newEvidenceRule.trim() ||
              createBehaviorMutation.isPending
            }
            className="flex items-center gap-1 rounded-full bg-indigo-600 px-3.5 py-2 text-xs font-semibold text-white hover:brightness-105 disabled:opacity-40"
          >
            <Plus className="h-3.5 w-3.5" />
            {t('common.add')}
          </button>
        </div>
      </section>
    </div>
  );
}
