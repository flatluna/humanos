import { useMemo, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Check, ChevronDown, Pencil, Sparkles, ShieldAlert } from 'lucide-react';
import {
  analyzeMetricEvidencePlan,
  listMetricEvidencePlans,
  saveMetricEvidencePlan,
  type MetricEvidencePlanCandidateDto,
  type MetricEvidencePlanCollectionMethodCode,
  type MetricEvidencePlanDto,
  type MetricEvidencePlanReadinessStatusCode,
  type SaveMetricEvidencePlanRequest,
} from '@/api/changeScopeBehaviorApi';

const inputClass =
  'mt-1 w-full rounded-lg border border-slate-200 bg-white px-3 py-2 text-sm text-slate-900 outline-none focus:border-brand-500 dark:border-white/10 dark:bg-white/5 dark:text-white';
const textareaClass = `${inputClass} min-h-[60px] resize-y`;
const labelClass = 'block text-xs font-medium text-slate-500 dark:text-white/50';
const selectClass = inputClass;

const COLLECTION_METHOD_OPTIONS: Array<{ value: MetricEvidencePlanCollectionMethodCode; labelKey: string }> = [
  { value: 'system_report', labelKey: 'collectionMethodSystemReport' },
  { value: 'dashboard_export', labelKey: 'collectionMethodDashboardExport' },
  { value: 'manual_survey', labelKey: 'collectionMethodManualSurvey' },
  { value: 'manager_observation', labelKey: 'collectionMethodManagerObservation' },
  { value: 'interview', labelKey: 'collectionMethodInterview' },
  { value: 'other', labelKey: 'collectionMethodOther' },
  { value: 'to_be_determined', labelKey: 'collectionMethodToBeDetermined' },
];

const READINESS_STATUS_OPTIONS: Array<{ value: MetricEvidencePlanReadinessStatusCode; labelKey: string }> = [
  { value: 'ready', labelKey: 'readinessStatus_ready' },
  { value: 'needs_setup', labelKey: 'readinessStatus_needs_setup' },
  { value: 'needs_validation', labelKey: 'readinessStatus_needs_validation' },
  { value: 'manual_collection_required', labelKey: 'readinessStatus_manual_collection_required' },
  { value: 'source_not_identified', labelKey: 'readinessStatus_source_not_identified' },
  { value: 'not_measurable_yet', labelKey: 'readinessStatus_not_measurable_yet' },
];

const READINESS_BADGE_CLASS: Record<string, string> = {
  ready: 'bg-emerald-100 text-emerald-700 dark:bg-emerald-500/15 dark:text-emerald-300',
  needs_setup: 'bg-slate-100 text-slate-500 dark:bg-white/10 dark:text-white/40',
  needs_validation: 'bg-amber-100 text-amber-700 dark:bg-amber-500/15 dark:text-amber-300',
  manual_collection_required: 'bg-amber-100 text-amber-700 dark:bg-amber-500/15 dark:text-amber-300',
  source_not_identified: 'bg-rose-100 text-rose-700 dark:bg-rose-500/15 dark:text-rose-300',
  not_measurable_yet: 'bg-rose-100 text-rose-700 dark:bg-rose-500/15 dark:text-rose-300',
};

interface MeasurementEvidencePlanStepProps {
  initiativeId: string;
}

interface PlanFormState {
  collectionMethodCode: MetricEvidencePlanCollectionMethodCode;
  collectionMethodNotes: string;
  expectedEvidence: string;
  readinessStatusCode: MetricEvidencePlanReadinessStatusCode;
  readinessNotes: string;
}

function toFormState(row: MetricEvidencePlanDto): PlanFormState {
  return {
    collectionMethodCode: row.collectionMethodCode,
    collectionMethodNotes: row.collectionMethodNotes ?? '',
    expectedEvidence: row.expectedEvidence ?? '',
    readinessStatusCode: row.readinessStatusCode,
    readinessNotes: row.readinessNotes ?? '',
  };
}

function formatTarget(row: MetricEvidencePlanDto): string | null {
  if (row.targetNumericValue != null) return `${row.targetNumericValue} ${row.unitOfMeasure}`;
  if (row.targetTextValue) return row.targetTextValue;
  return null;
}

export function MeasurementEvidencePlanStep({ initiativeId }: MeasurementEvidencePlanStepProps) {
  const { t, i18n } = useTranslation();
  const queryClient = useQueryClient();
  const tr = (key: string, fallback: string) => {
    const value = t(`enterpriseEvolution.initiatives.wizard.measurementEvidencePlan.${key}`);
    return value === `enterpriseEvolution.initiatives.wizard.measurementEvidencePlan.${key}` ? fallback : value;
  };
  const language = i18n.language?.startsWith('en') ? 'en' : 'es';

  const [expandedMetricId, setExpandedMetricId] = useState<string | null>(null);
  const [formState, setFormState] = useState<PlanFormState | null>(null);
  const [prefilledFromAgentMetricId, setPrefilledFromAgentMetricId] = useState<string | null>(null);
  const [appliedMetricIds, setAppliedMetricIds] = useState<Set<string>>(new Set());
  const [agentConfirmedMetricIds, setAgentConfirmedMetricIds] = useState<Set<string>>(new Set());
  const [candidatesByMetric, setCandidatesByMetric] = useState<Record<string, MetricEvidencePlanCandidateDto>>({});
  const [analyzeError, setAnalyzeError] = useState<string | null>(null);

  const plansQuery = useQuery({
    queryKey: ['metric-evidence-plans', initiativeId],
    queryFn: () => listMetricEvidencePlans(initiativeId),
  });

  const analyzeMutation = useMutation({
    mutationFn: () => analyzeMetricEvidencePlan(initiativeId, language),
    onSuccess: (result) => {
      setCandidatesByMetric(Object.fromEntries(result.candidates.map((c) => [c.outcomeMetricId, c])));
      setAnalyzeError(null);
    },
    onError: (error: unknown) => {
      setAnalyzeError(error instanceof Error ? error.message : tr('agentUnexpectedError', 'The Assessment & Evidence Agent could not be reached.'));
    },
  });

  const askAssessmentEvidenceAgent = () => {
    setAnalyzeError(null);
    analyzeMutation.mutate();
  };

  const saveMutation = useMutation({
    mutationFn: ({ outcomeMetricId, body }: { outcomeMetricId: string; body: SaveMetricEvidencePlanRequest }) =>
      saveMetricEvidencePlan(initiativeId, outcomeMetricId, body),
    onSuccess: (_data, variables) => {
      queryClient.invalidateQueries({ queryKey: ['metric-evidence-plans', initiativeId] });
      setExpandedMetricId(null);
      setFormState(null);
      setPrefilledFromAgentMetricId(null);
      setAppliedMetricIds((current) => {
        if (current.has(variables.outcomeMetricId)) {
          setAgentConfirmedMetricIds((confirmed) => new Set(confirmed).add(variables.outcomeMetricId));
        }
        const next = new Set(current);
        next.delete(variables.outcomeMetricId);
        return next;
      });
    },
  });

  const rows = plansQuery.data?.rows ?? [];
  const sortedRows = useMemo(() => {
    const rank: Record<string, number> = {
      source_not_identified: 0,
      not_measurable_yet: 0,
      needs_setup: 1,
      needs_validation: 1,
      manual_collection_required: 1,
      ready: 2,
    };
    return [...rows].sort((a, b) => (rank[a.readinessStatusCode] ?? 1) - (rank[b.readinessStatusCode] ?? 1));
  }, [rows]);

  if (plansQuery.isLoading) {
    return (
      <div className="rounded-3xl border border-dashed border-slate-200 p-10 text-center text-sm text-slate-400 dark:border-white/10 dark:text-white/40">
        {tr('loading', 'Loading measurement & evidence plan…')}
      </div>
    );
  }

  if (rows.length === 0) {
    return (
      <div className="rounded-3xl border border-dashed border-slate-200 bg-slate-50/60 p-10 text-center dark:border-white/10 dark:bg-white/[0.02]">
        <p className="text-sm text-slate-500 dark:text-white/50">{tr('noMetricsYet', 'No metrics have been defined yet. Go back to Success Metrics to add some.')}</p>
      </div>
    );
  }

  function startEditing(row: MetricEvidencePlanDto) {
    setExpandedMetricId(row.outcomeMetricId);
    setFormState(toFormState(row));
    setPrefilledFromAgentMetricId(null);
  }

  function applyCandidate(row: MetricEvidencePlanDto, candidate: MetricEvidencePlanCandidateDto) {
    setExpandedMetricId(row.outcomeMetricId);
    setFormState({
      collectionMethodCode: candidate.collectionMethodCode,
      collectionMethodNotes: candidate.collectionMethodNotes ?? '',
      expectedEvidence: candidate.expectedEvidence ?? '',
      readinessStatusCode: candidate.readinessStatusCode,
      readinessNotes: candidate.readinessNotes ?? '',
    });
    setPrefilledFromAgentMetricId(row.outcomeMetricId);
    setAppliedMetricIds((current) => new Set(current).add(row.outcomeMetricId));
    // The suggestion has now been moved into the editable form — hide the
    // banner so it never reappears asking to "Apply" the same thing again.
    dismissCandidate(row.outcomeMetricId);
  }

  function dismissCandidate(outcomeMetricId: string) {
    setCandidatesByMetric((current) => {
      const next = { ...current };
      delete next[outcomeMetricId];
      return next;
    });
  }

  function handleSave(row: MetricEvidencePlanDto) {
    if (!formState) return;
    const body: SaveMetricEvidencePlanRequest = {
      collectionMethodCode: formState.collectionMethodCode,
      collectionMethodNotes: formState.collectionMethodNotes.trim() || null,
      expectedEvidence: formState.expectedEvidence.trim() || null,
      readinessStatusCode: formState.readinessStatusCode,
      readinessNotes: formState.readinessNotes.trim() || null,
    };
    saveMutation.mutate({ outcomeMetricId: row.outcomeMetricId, body });
  }

  return (
    <div className="space-y-5">
      <div className="rounded-2xl border border-slate-200 bg-white px-5 py-4 dark:border-white/10 dark:bg-white/[0.02]">
        <div className="flex items-start justify-between gap-3">
          <div>
            <h2 className="text-sm font-semibold text-slate-900 dark:text-white">{tr('summaryTitle', 'Measurement & Evidence Plan')}</h2>
            <p className="mt-1 text-xs text-slate-500 dark:text-white/60">{tr('summaryDescription', 'Confirm how each success and adoption metric will be evidenced.')}</p>
            <p className="mt-0.5 text-xs italic text-slate-400 dark:text-white/40">{tr('summaryHelper', 'No actual results are collected at this stage.')}</p>
          </div>
          <button
            type="button"
            onClick={askAssessmentEvidenceAgent}
            disabled={analyzeMutation.isPending}
            className="flex shrink-0 items-center gap-1 rounded-full bg-violet-600 px-3 py-1.5 text-xs font-semibold text-white hover:brightness-105 disabled:opacity-40"
          >
            <Sparkles className="h-3.5 w-3.5" />
            {analyzeMutation.isPending ? tr('agentThinking', 'Asking agent…') : tr('askAgentButton', 'Ask Assessment & Evidence Agent')}
          </button>
        </div>
        {analyzeError && <p className="mt-2 text-xs text-rose-600 dark:text-rose-300">{analyzeError}</p>}
        <p className="mt-2 text-xs text-slate-500 dark:text-white/50">
          {tr('summaryCount', '{{total}} metrics').replace('{{total}}', String(rows.length))}
          {' · '}
          <span className="text-emerald-600 dark:text-emerald-300">{rows.filter((r) => r.readinessStatusCode === 'ready').length} {tr('readyLabel', 'ready')}</span>
          {' · '}
          <span className="text-amber-600 dark:text-amber-300">
            {rows.filter((r) => ['needs_setup', 'needs_validation', 'manual_collection_required'].includes(r.readinessStatusCode)).length} {tr('needsSetupOrValidationLabel', 'needs setup or validation')}
          </span>
          {' · '}
          <span className="text-rose-600 dark:text-rose-300">
            {rows.filter((r) => ['source_not_identified', 'not_measurable_yet'].includes(r.readinessStatusCode)).length} {tr('withoutSourceLabel', 'without source')}
          </span>
        </p>
      </div>

      <div className="space-y-3">
        {sortedRows.map((row) => {
          const isExpanded = expandedMetricId === row.outcomeMetricId;
          const target = formatTarget(row);
          const candidate = candidatesByMetric[row.outcomeMetricId];
          return (
            <div
              key={row.outcomeMetricId}
              className="rounded-2xl border border-slate-200 bg-white p-4 dark:border-white/10 dark:bg-white/[0.02]"
            >
              <div className="flex items-start justify-between gap-3">
                <div className="min-w-0 flex-1">
                  <div className="flex flex-wrap items-center gap-2">
                    <span className="text-[10px] font-semibold uppercase tracking-wide text-slate-400 dark:text-white/40">
                      {row.categoryCode === 'ADOPTION' ? tr('categoryAdoption', 'Adoption metric') : tr('categoryBusiness', 'Business success metric')}
                    </span>
                    {row.isGuardrail && (
                      <span className="rounded-md bg-slate-100 px-1.5 py-0.5 text-[10px] font-medium text-slate-500 dark:bg-white/10 dark:text-white/50">
                        {tr('guardrailBadge', 'Guardrail')}
                      </span>
                    )}
                    <span className={`rounded-md px-1.5 py-0.5 text-[10px] font-semibold uppercase tracking-wide ${READINESS_BADGE_CLASS[row.readinessStatusCode]}`}>
                      {tr(`readinessStatus_${row.readinessStatusCode}`, row.readinessStatusCode)}
                    </span>
                    {appliedMetricIds.has(row.outcomeMetricId) && (
                      <span className="inline-flex items-center gap-1 rounded-md bg-amber-100 px-1.5 py-0.5 text-[10px] font-semibold uppercase tracking-wide text-amber-700 dark:bg-amber-500/15 dark:text-amber-300">
                        <Sparkles className="h-3 w-3" /> {tr('appliedPendingSaveBadge', 'Applied — not saved')}
                      </span>
                    )}
                    {!appliedMetricIds.has(row.outcomeMetricId) && agentConfirmedMetricIds.has(row.outcomeMetricId) && (
                      <span className="inline-flex items-center gap-1 rounded-md bg-emerald-100 px-1.5 py-0.5 text-[10px] font-semibold uppercase tracking-wide text-emerald-700 dark:bg-emerald-500/15 dark:text-emerald-300">
                        <Sparkles className="h-3 w-3" /> {tr('appliedSavedBadge', 'Applied by agent')}
                      </span>
                    )}
                  </div>
                  <p className="mt-1 text-sm font-medium text-slate-900 dark:text-white">{row.metricName}</p>
                  {row.outcomeName && row.outcomeName !== row.metricName && (
                    <p className="text-xs text-slate-400 dark:text-white/40">{row.outcomeName}</p>
                  )}

                  <div className="mt-3 grid grid-cols-1 gap-3 sm:grid-cols-4">
                    <div>
                      <p className={labelClass}>{tr('targetLabel', 'Target')}</p>
                      <p className="mt-0.5 text-sm text-slate-700 dark:text-white/70">{target ?? tr('targetNotQuantified', 'Not quantified yet')}</p>
                      {row.measurementTiming && <p className="text-xs text-slate-400 dark:text-white/40">{row.measurementTiming}</p>}
                    </div>
                    <div>
                      <p className={labelClass}>{tr('verificationSourceLabel', 'Verification source')}</p>
                      {row.sourceSystemName && row.sourceSystemName !== 'Other' ? (
                        <>
                          <p className="mt-0.5 text-sm text-slate-700 dark:text-white/70">{row.sourceSystemName}</p>
                          {row.sourceRecordKey && <p className="text-xs text-slate-400 dark:text-white/40">{row.sourceRecordKey}</p>}
                        </>
                      ) : row.sourceRecordKey ? (
                        <p className="mt-0.5 text-sm text-slate-700 dark:text-white/70">{row.sourceRecordKey}</p>
                      ) : (
                        <p className="mt-0.5 text-sm text-slate-700 dark:text-white/70">{row.sourceSystemName ?? tr('sourceNotIdentifiedLabel', 'Not identified')}</p>
                      )}
                    </div>
                    <div>
                      <p className={labelClass}>{tr('collectionMethodLabel', 'Collection method')}</p>
                      <p className="mt-0.5 text-sm text-slate-700 dark:text-white/70">
                        {tr(`collectionMethod_${row.collectionMethodCode}`, row.collectionMethodCode)}
                      </p>
                    </div>
                    <div>
                      <p className={labelClass}>{tr('expectedEvidenceLabel', 'Expected evidence')}</p>
                      {row.expectedEvidence ? (
                        <p className="mt-0.5 text-sm text-slate-700 dark:text-white/70">{row.expectedEvidence}</p>
                      ) : (
                        <p className="mt-0.5 flex items-center gap-1 text-xs text-amber-600 dark:text-amber-300">
                          <ShieldAlert className="h-3.5 w-3.5" /> {tr('noEvidenceDefined', 'Not defined yet.')}
                        </p>
                      )}
                    </div>
                  </div>

                  <div className="mt-2 text-xs text-slate-400 dark:text-white/40">
                    {tr('ownerPrefix', 'Owner:')} {row.metricOwnerPersonName ?? tr('ownerUnassigned', 'Unassigned')}
                    {row.populationDescription && <> {' · '} {tr('populationPrefix', 'Population:')} {row.populationDescription}</>}
                  </div>

                  {row.categoryCode === 'ADOPTION' && (
                    <div className="mt-2 text-xs text-slate-400 dark:text-white/40">
                      {tr('linkedBehaviorsPrefix', 'Linked behaviors:')}{' '}
                      {row.linkedTargetBehaviorStatements.length > 0
                        ? row.linkedTargetBehaviorStatements.join('; ')
                        : tr('noLinkedBehaviors', 'No linked behaviors yet')}
                    </div>
                  )}

                  {candidate && !isExpanded && (
                    <div className="mt-3 rounded-xl border border-violet-200 bg-violet-50/60 p-3 dark:border-violet-500/20 dark:bg-violet-500/5">
                      <div className="flex items-center gap-1.5 text-[10px] font-semibold uppercase tracking-wide text-violet-600 dark:text-violet-300">
                        <Sparkles className="h-3 w-3" /> {tr('agentSuggestionLabel', 'Agent suggestion')}
                      </div>
                      <p className="mt-1 text-xs text-slate-600 dark:text-white/70">
                        {tr(`collectionMethod_${candidate.collectionMethodCode}`, candidate.collectionMethodCode)}
                        {candidate.expectedEvidence ? ` — ${candidate.expectedEvidence}` : ''}
                        {' · '}
                        {tr(`readinessStatus_${candidate.readinessStatusCode}`, candidate.readinessStatusCode)}
                      </p>
                      {candidate.reasoningStatement && (
                        <p className="mt-0.5 text-xs italic text-slate-400 dark:text-white/40">{candidate.reasoningStatement}</p>
                      )}
                      <div className="mt-2 flex gap-2">
                        <button
                          type="button"
                          onClick={() => applyCandidate(row, candidate)}
                          className="rounded-lg bg-violet-600 px-2.5 py-1 text-xs font-semibold text-white hover:brightness-105"
                        >
                          {tr('applySuggestionAction', 'Apply suggestion')}
                        </button>
                        <button
                          type="button"
                          onClick={() => dismissCandidate(row.outcomeMetricId)}
                          className="rounded-lg border border-slate-200 px-2.5 py-1 text-xs font-medium text-slate-600 dark:border-white/10 dark:text-white/60"
                        >
                          {tr('dismissAction', 'Dismiss')}
                        </button>
                      </div>
                    </div>
                  )}
                </div>

                <button
                  type="button"
                  onClick={() => {
                    if (isExpanded) {
                      setExpandedMetricId(null);
                      setFormState(null);
                      setPrefilledFromAgentMetricId(null);
                    } else if (candidate) {
                      applyCandidate(row, candidate);
                    } else {
                      startEditing(row);
                    }
                  }}
                  className="inline-flex shrink-0 items-center gap-1 rounded-lg border border-slate-200 px-2.5 py-1.5 text-xs font-medium text-slate-600 hover:bg-slate-50 dark:border-white/10 dark:text-white/60 dark:hover:bg-white/5"
                >
                  {isExpanded ? <ChevronDown className="h-3.5 w-3.5" /> : <Pencil className="h-3.5 w-3.5" />}
                  {isExpanded ? tr('closeAction', 'Close') : tr('adjustAction', 'Adjust')}
                </button>
              </div>

              {isExpanded && formState && (
                <div className="mt-4 space-y-4 border-t border-slate-100 pt-4 dark:border-white/10">
                  {prefilledFromAgentMetricId === row.outcomeMetricId && (
                    <div className="flex items-center gap-1.5 rounded-lg bg-violet-50 px-3 py-2 text-xs font-medium text-violet-700 dark:bg-violet-500/10 dark:text-violet-300">
                      <Sparkles className="h-3.5 w-3.5 shrink-0" />
                      {tr('prefilledFromAgentNotice', "Fields below were pre-filled from the agent's suggestion. Review and edit as needed, then Confirm plan to save.")}
                    </div>
                  )}
                  <div>
                    <label className={labelClass}>{tr('collectionMethodQuestion', 'How will the evidence for this metric be collected?')}</label>
                    <select
                      className={selectClass}
                      value={formState.collectionMethodCode}
                      onChange={(e) => setFormState({ ...formState, collectionMethodCode: e.target.value as MetricEvidencePlanCollectionMethodCode })}
                    >
                      {COLLECTION_METHOD_OPTIONS.map((opt) => (
                        <option key={opt.value} value={opt.value}>{tr(opt.labelKey, opt.value)}</option>
                      ))}
                    </select>
                    <textarea
                      className={textareaClass}
                      placeholder={tr('collectionMethodNotesPlaceholder', 'e.g. Monthly export from PowerBI dashboard XYZ')}
                      value={formState.collectionMethodNotes}
                      onChange={(e) => setFormState({ ...formState, collectionMethodNotes: e.target.value })}
                    />
                  </div>

                  <div>
                    <label className={labelClass}>{tr('expectedEvidenceQuestion', 'What evidence will demonstrate this result?')}</label>
                    <textarea
                      className={textareaClass}
                      placeholder={tr('expectedEvidencePlaceholder', 'e.g. Completion timestamps per learner from the LMS')}
                      value={formState.expectedEvidence}
                      onChange={(e) => setFormState({ ...formState, expectedEvidence: e.target.value })}
                    />
                  </div>

                  <div>
                    <label className={labelClass}>{tr('readinessQuestion', 'How ready are we to measure this?')}</label>
                    <select
                      className={selectClass}
                      value={formState.readinessStatusCode}
                      onChange={(e) => setFormState({ ...formState, readinessStatusCode: e.target.value as MetricEvidencePlanReadinessStatusCode })}
                    >
                      {READINESS_STATUS_OPTIONS.map((opt) => (
                        <option key={opt.value} value={opt.value}>{tr(opt.labelKey, opt.value)}</option>
                      ))}
                    </select>
                    <textarea
                      className={textareaClass}
                      placeholder={tr('readinessNotesPlaceholder', 'Optional notes on readiness')}
                      value={formState.readinessNotes}
                      onChange={(e) => setFormState({ ...formState, readinessNotes: e.target.value })}
                    />
                  </div>

                  <div className="flex justify-end gap-2">
                    <button
                      type="button"
                      onClick={() => {
                        setExpandedMetricId(null);
                        setFormState(null);
                        setPrefilledFromAgentMetricId(null);
                        setAppliedMetricIds((current) => {
                          const next = new Set(current);
                          next.delete(row.outcomeMetricId);
                          return next;
                        });
                      }}
                      className="rounded-lg border border-slate-200 px-3 py-1.5 text-xs font-medium text-slate-600 dark:border-white/10 dark:text-white/60"
                    >
                      {tr('cancelAction', 'Cancel')}
                    </button>
                    <button
                      type="button"
                      onClick={() => handleSave(row)}
                      disabled={saveMutation.isPending}
                      className="inline-flex items-center gap-1 rounded-lg bg-brand-600 px-3 py-1.5 text-xs font-semibold text-white hover:bg-brand-700 disabled:opacity-60"
                    >
                      <Check className="h-3.5 w-3.5" /> {tr('confirmAction', 'Confirm plan')}
                    </button>
                  </div>
                </div>
              )}
            </div>
          );
        })}
      </div>
    </div>
  );
}
