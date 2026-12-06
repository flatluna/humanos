import { useEffect, useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  AlertTriangle,
  ArrowRight,
  CheckCircle2,
  CircleDashed,
  LockKeyhole,
  Plus,
  Save,
  ShieldCheck,
  Sparkles,
  Trash2,
} from 'lucide-react';
import {
  getChangeDecisionReview,
  listChangeScopes,
  listOutcomeMetrics,
  saveChangeDecision,
  type ChangeDecisionDto,
  type DecisionTypeCode,
  type ReviewDecisionGapDto,
  type SaveChangeDecisionItemRequest,
} from '@/api/changeScopeBehaviorApi';

const inputClass =
  'mt-1 w-full rounded-lg border border-slate-200 bg-white px-3 py-2 text-sm text-slate-900 outline-none focus:border-brand-500 dark:border-white/10 dark:bg-white/5 dark:text-white';
const labelClass = 'block text-xs font-medium text-slate-500 dark:text-white/50';

interface ReviewDecisionStepProps {
  initiativeId: string;
  tenantId?: string;
  onNavigate: (step: 'change' | 'narrative' | 'scope' | 'metrics' | 'evidence') => void;
}

function scopeLabel(scopeTypeCode: string): string {
  return {
    PROCESS: 'Process',
    POLICY: 'Policy',
    TECHNOLOGY: 'System / tool',
    DEPARTMENT: 'Department',
    ROLE: 'Role',
  }[scopeTypeCode] ?? scopeTypeCode;
}

function scopeTitle(statement: string): string {
  const separator = statement.indexOf(': ');
  return separator >= 0 ? statement.slice(0, separator) : statement;
}

interface ItemForm extends SaveChangeDecisionItemRequest {
  key: number;
}

const sourceLabels = {
  change: 'Change',
  narrative: 'Narrative',
  scope: 'Scope & Behavior',
  metrics: 'Success Metrics',
  evidence: 'Measurement & Evidence Plan',
};

function readinessClass(code: string) {
  if (code === 'READY_FOR_DECISION') return 'bg-emerald-100 text-emerald-700 dark:bg-emerald-500/15 dark:text-emerald-300';
  if (code === 'READY_WITH_CONDITIONS') return 'bg-amber-100 text-amber-700 dark:bg-amber-500/15 dark:text-amber-300';
  return 'bg-rose-100 text-rose-700 dark:bg-rose-500/15 dark:text-rose-300';
}

function readinessLabel(code: string) {
  if (code === 'READY_FOR_DECISION') return 'Ready for decision';
  if (code === 'READY_WITH_CONDITIONS') return 'Ready with conditions';
  return 'Not ready for approval';
}

function plainText(value: string | null | undefined): string {
  if (!value) return '';
  const document = new DOMParser().parseFromString(value, 'text/html');
  return (document.body.textContent ?? '').replace(/\s+/g, ' ').trim();
}

function formatDecision(code: string) {
  return {
    APPROVE: 'Approve',
    CONDITIONALLY_APPROVE: 'Approve with conditions',
    RETURN_FOR_CHANGES: 'Request changes',
    REJECT: 'Reject',
  }[code] ?? code;
}

export function ReviewDecisionStep({ initiativeId, onNavigate }: ReviewDecisionStepProps) {
  const queryClient = useQueryClient();
  const [decisionTypeCode, setDecisionTypeCode] = useState<DecisionTypeCode | ''>('');
  const [decisionOwnerId, setDecisionOwnerId] = useState('');
  const [notes, setNotes] = useState('');
  const [resubmissionAllowed, setResubmissionAllowed] = useState(true);
  const [items, setItems] = useState<ItemForm[]>([]);
  const [validationError, setValidationError] = useState<string | null>(null);
  const [agentReviewAt, setAgentReviewAt] = useState<Date | null>(null);

  const reviewQuery = useQuery({
    queryKey: ['change-decision-review', initiativeId],
    queryFn: () => getChangeDecisionReview(initiativeId),
  });
  const scopesQuery = useQuery({
    queryKey: ['change-scopes', initiativeId],
    queryFn: () => listChangeScopes(initiativeId),
  });
  const metricsQuery = useQuery({
    queryKey: ['outcome-metrics', initiativeId],
    queryFn: () => listOutcomeMetrics(initiativeId),
  });

  useEffect(() => {
    const draft = reviewQuery.data?.draft;
    if (!draft) return;
    setDecisionTypeCode(draft.decisionTypeCode || '');
    setDecisionOwnerId(draft.decisionOwnerPersonId ?? '');
    setNotes(draft.decisionReason ?? '');
    setResubmissionAllowed(draft.resubmissionAllowed ?? true);
    setItems(draft.items.map((item, index) => ({
      key: Date.now() + index,
      description: item.description,
      sourceStepCode: item.sourceStepCode,
      assignedOwnerPersonId: item.assignedOwnerPersonId,
      dueAtUtc: item.dueAtUtc,
      resolutionRequirementCode: item.resolutionRequirementCode,
    })));
  }, [reviewQuery.data?.draft]);

  const saveMutation = useMutation({
    mutationFn: (isDraft: boolean) => saveChangeDecision(initiativeId, {
      decisionTypeCode: decisionTypeCode || null,
      decisionOwnerPersonId: decisionOwnerId || null,
      notes: notes.trim() || null,
      resubmissionAllowed: decisionTypeCode === 'REJECT' ? resubmissionAllowed : null,
      items: items.map(({ key: _key, ...item }) => item),
      isDraft,
    }),
    onSuccess: () => {
      setValidationError(null);
      queryClient.invalidateQueries({ queryKey: ['change-decision-review', initiativeId] });
      queryClient.invalidateQueries({ queryKey: ['transformation-initiative', initiativeId] });
    },
    onError: (error: unknown) => setValidationError(error instanceof Error ? error.message : 'The decision could not be saved.'),
  });

  if (reviewQuery.isLoading) {
    return <div className="rounded-3xl border border-dashed border-slate-200 p-10 text-center text-sm text-slate-400">Loading review…</div>;
  }
  if (reviewQuery.isError || !reviewQuery.data) {
    return (
      <div className="rounded-3xl border border-rose-200 bg-rose-50 p-6 text-sm text-rose-700 dark:border-rose-500/20 dark:bg-rose-500/10 dark:text-rose-200">
        The review could not be loaded. Verify that Steps 1–5 are saved.
      </div>
    );
  }

  const review = reviewQuery.data;
  const scopes = scopesQuery.data ?? [];
  const metrics = metricsQuery.data ?? [];
  const recorded = review.decisions[0];
  const hasBlocking = review.gaps.some((gap) => gap.severity === 'BLOCKING');
  const needsItems = decisionTypeCode === 'CONDITIONALLY_APPROVE' || decisionTypeCode === 'RETURN_FOR_CHANGES';
  const recommendedDecision = review.readinessCode === 'READY_FOR_DECISION'
    ? 'Approve'
    : hasBlocking
      ? 'Request changes'
      : 'Approve with conditions';

  const addItem = () => setItems((current) => [...current, {
    key: Date.now(),
    description: '',
    sourceStepCode: decisionTypeCode === 'RETURN_FOR_CHANGES' ? 'evidence' : null,
    assignedOwnerPersonId: decisionOwnerId || null,
    dueAtUtc: null,
    resolutionRequirementCode: decisionTypeCode === 'CONDITIONALLY_APPROVE' ? 'BEFORE_NEXT_REVIEW' : null,
  }]);

  const updateItem = (key: number, patch: Partial<ItemForm>) =>
    setItems((current) => current.map((item) => item.key === key ? { ...item, ...patch } : item));

  const validateAndSave = (isDraft: boolean) => {
    setValidationError(null);
    if (!isDraft) {
      if (!decisionTypeCode) return setValidationError('Select a decision.');
      if (!decisionOwnerId) return setValidationError('Select an authorized decision owner.');
      if ((decisionTypeCode === 'RETURN_FOR_CHANGES' || decisionTypeCode === 'REJECT') && !notes.trim())
        return setValidationError('Notes are required for this decision.');
      if (needsItems && (items.length === 0 || items.some((item) => !item.description.trim())))
        return setValidationError('Add a complete condition or requested change.');
      if (decisionTypeCode === 'CONDITIONALLY_APPROVE' &&
        items.some((item) => !item.assignedOwnerPersonId || !item.resolutionRequirementCode))
        return setValidationError('Every condition requires an owner and a resolution point.');
    }
    saveMutation.mutate(isDraft);
  };

  const selectDecision = (code: DecisionTypeCode) => {
    setDecisionTypeCode(code);
    setValidationError(null);
    if ((code === 'CONDITIONALLY_APPROVE' || code === 'RETURN_FOR_CHANGES') && items.length === 0) {
      setItems([{
        key: Date.now(),
        description: '',
        sourceStepCode: code === 'RETURN_FOR_CHANGES' ? 'evidence' : null,
        assignedOwnerPersonId: decisionOwnerId || null,
        dueAtUtc: null,
        resolutionRequirementCode: code === 'CONDITIONALLY_APPROVE' ? 'BEFORE_NEXT_REVIEW' : null,
      }]);
    }
  };

  const summaryRows = [
    ['change', review.change],
    ['narrative', review.narrative],
    ['scope', review.scopeAndBehavior],
    ['metrics', review.successMetrics],
  ] as const;

  return (
    <div className="space-y-5">
      <div className="rounded-3xl border border-slate-200 bg-white p-6 shadow-sm dark:border-white/10 dark:bg-white/5">
        <div className="flex flex-wrap items-start justify-between gap-4">
          <div>
            <div className="flex items-center gap-2 text-xs font-semibold uppercase tracking-wide text-fuchsia-600 dark:text-fuchsia-300">
              <ShieldCheck className="h-4 w-4" />
              Governance Agent
            </div>
            <h2 className="mt-2 text-xl font-semibold text-slate-900 dark:text-white">Review & Decision</h2>
            <p className="mt-1 text-sm text-slate-500 dark:text-white/50">
              Review the initiative, identify unresolved gaps, and record whether it can move forward.
            </p>
            <p className="mt-2 text-sm font-medium text-slate-700 dark:text-white/75">
              {plainText(review.initiativeName)} · v{review.narrativeVersionNumber || '—'}
            </p>
          </div>
          <div className="flex flex-col items-end gap-3">
            <span className={`rounded-full px-3 py-1.5 text-xs font-semibold ${readinessClass(review.readinessCode)}`}>
              {readinessLabel(review.readinessCode)}
            </span>
            <button
              type="button"
              disabled={reviewQuery.isFetching}
              onClick={async () => {
                const result = await reviewQuery.refetch();
                if (result.isSuccess) setAgentReviewAt(new Date());
              }}
              className="inline-flex items-center gap-2 rounded-xl bg-fuchsia-600 px-4 py-2 text-sm font-semibold text-white shadow-sm transition hover:bg-fuchsia-700 disabled:cursor-wait disabled:opacity-60"
            >
              <Sparkles className="h-4 w-4" />
              {reviewQuery.isFetching ? 'Asking Governance Agent…' : 'Ask Governance Agent'}
            </button>
          </div>
        </div>

        {review.approvedVersionChanged && (
          <div className="mt-4 flex gap-3 rounded-2xl border border-amber-200 bg-amber-50 p-4 text-sm text-amber-800 dark:border-amber-500/20 dark:bg-amber-500/10 dark:text-amber-200">
            <AlertTriangle className="mt-0.5 h-4 w-4 shrink-0" />
            Approved version changed. A new review decision is required.
          </div>
        )}
      </div>

      {agentReviewAt && (
        <section className="rounded-3xl border border-fuchsia-200 bg-fuchsia-50/70 p-5 dark:border-fuchsia-500/20 dark:bg-fuchsia-500/10">
          <div className="flex items-start gap-3">
            <span className="flex h-9 w-9 shrink-0 items-center justify-center rounded-xl bg-fuchsia-100 text-fuchsia-600 dark:bg-fuchsia-500/15 dark:text-fuchsia-300">
              <Sparkles className="h-4 w-4" />
            </span>
            <div>
              <div className="text-sm font-semibold text-slate-900 dark:text-white">Governance Agent recommendation</div>
              <p className="mt-1 text-sm text-slate-600 dark:text-white/65">
                Recommended next decision: <strong>{recommendedDecision}</strong>. {plainText(review.readinessExplanation)}
              </p>
              <p className="mt-2 text-xs text-slate-500 dark:text-white/40">
                Context reviewed: {scopes.length} accepted changes, {metrics.length} metrics,
                {' '}{scopes.filter((scope) =>
                  metrics.some((metric) =>
                    (metric.relatedChangeScopeId ?? metric.relatedChangeImpactId) === scope.changeScopeId)
                ).length} changes with measurement coverage.
              </p>
              <p className="mt-2 text-xs text-slate-500 dark:text-white/40">
                Reviewed at {agentReviewAt.toLocaleTimeString()}. This is advisory only; no decision has been selected or recorded.
              </p>
            </div>
          </div>
        </section>
      )}

      <section className="rounded-3xl border border-slate-200 bg-white p-6 dark:border-white/10 dark:bg-white/5">
        <div className="flex items-center justify-between">
          <h3 className="text-sm font-semibold text-slate-900 dark:text-white">1. Executive summary</h3>
          <span className="text-xs text-slate-400">{metrics.length} metrics · {scopes.length} changes</span>
        </div>
        <div className="mt-4 grid gap-3 sm:grid-cols-2 lg:grid-cols-4">
          {summaryRows.map(([step, value]) => (
            <button
              key={step}
              type="button"
              onClick={() => onNavigate(step)}
              className="rounded-2xl border border-slate-200 p-4 text-left transition hover:border-brand-300 hover:bg-slate-50 dark:border-white/10 dark:hover:bg-white/5"
            >
              <span className="flex items-center justify-between">
                <span className="text-sm font-semibold text-slate-800 dark:text-white">{sourceLabels[step]}</span>
                <span className={`rounded-full px-2 py-0.5 text-[10px] font-semibold ${
                  value.statusCode === 'COMPLETE' ? 'bg-emerald-100 text-emerald-700' : 'bg-rose-100 text-rose-700'
                }`}>
                  {value.statusCode === 'COMPLETE' ? 'Complete' : 'Incomplete'}
                </span>
              </span>
              <span className="mt-2 block space-y-0.5 text-xs text-slate-500 dark:text-white/50">
                {value.details.slice(0, 2).map((detail) => <span key={detail} className="block truncate">{plainText(detail)}</span>)}
              </span>
              <span className="mt-3 flex items-center gap-1 text-xs font-medium text-brand-600">
                View {sourceLabels[step]} <ArrowRight className="h-3 w-3" />
              </span>
            </button>
          ))}
        </div>
      </section>

      <section className="rounded-3xl border border-slate-200 bg-white p-6 dark:border-white/10 dark:bg-white/5">
        <div className="flex items-center justify-between gap-3">
          <div>
            <h3 className="text-sm font-semibold text-slate-900 dark:text-white">2. Success measurement by change</h3>
            <p className="mt-1 text-xs text-slate-500 dark:text-white/50">Review one clear row per accepted change.</p>
          </div>
          <button type="button" onClick={() => onNavigate('metrics')} className="text-xs font-semibold text-brand-600">
            Open Success Metrics
          </button>
        </div>
        <div className="mt-4 grid grid-cols-2 gap-3 sm:grid-cols-4">
          {([
            { label: 'Business Success', count: review.metrics.business, optional: false },
            { label: 'Adoption', count: review.metrics.adoption, optional: false },
            { label: 'Guardrails', count: review.metrics.guardrail, optional: true },
            { label: 'Ready metrics', count: review.metrics.ready, optional: false },
          ] as const).map(({ label, count, optional }) => (
            <div key={label} className="rounded-2xl bg-slate-50 p-4 dark:bg-white/[0.04]">
              <div className="text-2xl font-semibold text-slate-900 dark:text-white">
                {optional && count === 0 ? 'Optional' : count}
              </div>
              <div className="mt-1 text-xs text-slate-500 dark:text-white/40">{label}</div>
              {optional && count === 0 && (
                <div className="mt-1 text-[10px] text-slate-400 dark:text-white/30">
                  No protection risk identified
                </div>
              )}
            </div>
          ))}
        </div>
        <div className="mt-4 overflow-hidden rounded-2xl border border-slate-200 dark:border-white/10">
          <div className="grid grid-cols-[minmax(0,1fr)_90px_90px] bg-slate-50 px-4 py-2 text-[10px] font-semibold uppercase tracking-wide text-slate-400 dark:bg-white/5 dark:text-white/40">
            <span>Accepted change</span>
            <span className="text-center">Metrics</span>
            <span className="text-center">Status</span>
          </div>
          {scopes.map((scope) => {
            const scopeMetrics = metrics.filter(
              (metric) => (metric.relatedChangeScopeId ?? metric.relatedChangeImpactId) === scope.changeScopeId,
            );
            return (
              <div key={scope.changeScopeId} className="grid grid-cols-[minmax(0,1fr)_90px_90px] items-center gap-2 border-t border-slate-100 px-4 py-3 dark:border-white/5">
                <div className="min-w-0">
                  <p className="text-[10px] font-semibold uppercase tracking-wide text-slate-400 dark:text-white/40">{scopeLabel(scope.scopeTypeCode)}</p>
                  <p className="truncate text-sm font-medium text-slate-800 dark:text-white">{scopeTitle(scope.scopeStatement)}</p>
                </div>
                <span className="text-center text-sm font-semibold text-slate-700 dark:text-white/70">{scopeMetrics.length}</span>
                <span className={`rounded-full px-2 py-1 text-center text-[10px] font-semibold ${
                  scopeMetrics.length > 0
                    ? 'bg-emerald-100 text-emerald-700 dark:bg-emerald-500/15 dark:text-emerald-300'
                    : 'bg-amber-100 text-amber-700 dark:bg-amber-500/15 dark:text-amber-300'
                }`}>
                  {scopeMetrics.length > 0 ? 'Defined' : 'Missing'}
                </span>
              </div>
            );
          })}
        </div>
      </section>

      <section className="rounded-3xl border border-slate-200 bg-white p-6 dark:border-white/10 dark:bg-white/5">
        <h3 className="text-sm font-semibold text-slate-900 dark:text-white">3. Attention items</h3>
        {review.gaps.length === 0 ? (
          <div className="mt-4 flex items-center gap-2 rounded-2xl bg-emerald-50 p-4 text-sm text-emerald-700 dark:bg-emerald-500/10 dark:text-emerald-200">
            <CheckCircle2 className="h-4 w-4" /> No unresolved gaps were identified.
          </div>
        ) : (
          <details className="mt-4" open={review.gaps.some((gap) => gap.severity === 'BLOCKING')}>
            <summary className="cursor-pointer text-xs font-semibold text-slate-600 dark:text-white/60">
              {review.gaps.length} items · expand for details
            </summary>
            <div className="mt-4 space-y-4">
            {(['BLOCKING', 'CONDITION', 'ADVISORY'] as const).map((severity) => (
              <GapGroup key={severity} severity={severity} gaps={review.gaps.filter((gap) => gap.severity === severity)} onNavigate={onNavigate} />
            ))}
            </div>
          </details>
        )}
      </section>

      <section className="rounded-3xl border border-slate-200 bg-white p-6 dark:border-white/10 dark:bg-white/5">
        <h3 className="text-sm font-semibold text-slate-900 dark:text-white">4. Decision</h3>
        {recorded ? (
          <RecordedDecision decision={recorded} />
        ) : (
          <>
            <div className="mt-4 grid gap-2 sm:grid-cols-2">
              <DecisionButton
                label="Approve"
                description="Sufficiently defined and measurable."
                selected={decisionTypeCode === 'APPROVE'}
                disabled={review.readinessCode !== 'READY_FOR_DECISION'}
                disabledReason="Only available when the readiness is Ready for decision."
                onClick={() => selectDecision('APPROVE')}
              />
              <DecisionButton
                label="Approve with conditions"
                description="May proceed if the conditions are accepted."
                selected={decisionTypeCode === 'CONDITIONALLY_APPROVE'}
                disabled={hasBlocking}
                disabledReason="Blocking items cannot be bypassed."
                onClick={() => selectDecision('CONDITIONALLY_APPROVE')}
              />
              <DecisionButton
                label="Request changes"
                description={hasBlocking ? 'Recommended while blocking gaps remain; recording it is optional.' : 'Specific changes are required before re-review.'}
                recommended={hasBlocking}
                selected={decisionTypeCode === 'RETURN_FOR_CHANGES'}
                onClick={() => selectDecision('RETURN_FOR_CHANGES')}
              />
              <DecisionButton
                label="Reject"
                description="The initiative will not proceed in this form."
                selected={decisionTypeCode === 'REJECT'}
                onClick={() => selectDecision('REJECT')}
              />
            </div>

            {decisionTypeCode && (
              <div className="mt-5 space-y-4 border-t border-slate-100 pt-5 dark:border-white/10">
                <label className={labelClass}>
                  Decision owner
                  <select
                    className={inputClass}
                    value={decisionOwnerId}
                    onChange={(event) => {
                      const ownerId = event.target.value;
                      setDecisionOwnerId(ownerId);
                      setItems((current) =>
                        current.map((item) => ({
                          ...item,
                          assignedOwnerPersonId: item.assignedOwnerPersonId ?? ownerId ?? null,
                        })),
                      );
                    }}
                  >
                    <option value="">Select authorized reviewer</option>
                    {review.authorizedReviewers.map((reviewer) => (
                      <option key={reviewer.personId} value={reviewer.personId}>{reviewer.displayName} · {reviewer.role}</option>
                    ))}
                  </select>
                </label>
                {review.authorizedReviewers.length === 0 && (
                  <div className="flex gap-2 rounded-xl bg-amber-50 p-3 text-xs text-amber-800 dark:bg-amber-500/10 dark:text-amber-200">
                    <LockKeyhole className="h-4 w-4 shrink-0" />
                    An authorized decision owner must be assigned before recording the decision.
                  </div>
                )}

                {needsItems && (
                  <div className="space-y-3">
                    <div className="flex items-center justify-between">
                      <span className={labelClass}>{decisionTypeCode === 'CONDITIONALLY_APPROVE' ? 'Approval conditions' : 'Requested changes'}</span>
                      <button type="button" onClick={addItem} className="inline-flex items-center gap-1 text-xs font-semibold text-brand-600">
                        <Plus className="h-3.5 w-3.5" /> Add
                      </button>
                    </div>
                    {items.map((item, index) => (
                      <div key={item.key} className="space-y-3 rounded-2xl border border-slate-200 p-4 dark:border-white/10">
                        <div className="flex items-start gap-2">
                          <label className={`${labelClass} flex-1`}>
                            {decisionTypeCode === 'CONDITIONALLY_APPROVE' ? `Condition ${index + 1}` : `Requested change ${index + 1}`}
                            <textarea
                              className={`${inputClass} min-h-[70px] resize-y`}
                              value={item.description}
                              onChange={(event) => updateItem(item.key, { description: event.target.value })}
                            />
                          </label>
                          <button type="button" onClick={() => setItems((current) => current.filter((row) => row.key !== item.key))} className="mt-5 text-slate-400 hover:text-rose-500">
                            <Trash2 className="h-4 w-4" />
                          </button>
                        </div>
                        <label className={labelClass}>
                          Due date (optional)
                          <input
                            type="date"
                            className={inputClass}
                            value={item.dueAtUtc?.slice(0, 10) ?? ''}
                            onChange={(event) => updateItem(item.key, { dueAtUtc: event.target.value ? `${event.target.value}T23:59:59Z` : null })}
                          />
                        </label>
                        <p className="text-[11px] text-slate-400 dark:text-white/35">
                          Assigned to the decision owner and expected before the next review.
                        </p>
                      </div>
                    ))}
                  </div>
                )}

                <label className={labelClass}>
                  Decision note {decisionTypeCode === 'RETURN_FOR_CHANGES' || decisionTypeCode === 'REJECT' ? '(required)' : '(optional)'}
                  <textarea className={`${inputClass} min-h-[90px] resize-y`} value={notes} onChange={(event) => setNotes(event.target.value)} />
                </label>

                {decisionTypeCode === 'REJECT' && (
                  <label className="flex items-center gap-2 text-sm text-slate-600 dark:text-white/60">
                    <input type="checkbox" checked={resubmissionAllowed} onChange={(event) => setResubmissionAllowed(event.target.checked)} />
                    Resubmission is allowed
                  </label>
                )}

                <div className="rounded-xl bg-slate-50 p-3 text-xs text-slate-500 dark:bg-white/[0.03] dark:text-white/40">
                  Decision date: {new Date().toLocaleString()}
                </div>
              </div>
            )}

            {(validationError || saveMutation.isError) && (
              <div className="mt-4 rounded-xl bg-rose-50 p-3 text-sm text-rose-700 dark:bg-rose-500/10 dark:text-rose-200">{validationError}</div>
            )}
            <div className="mt-5 flex flex-wrap justify-end gap-2">
              <button
                type="button"
                disabled={saveMutation.isPending}
                onClick={() => validateAndSave(true)}
                className="inline-flex items-center gap-2 rounded-xl border border-slate-200 px-4 py-2 text-sm font-medium text-slate-600 disabled:opacity-50 dark:border-white/10 dark:text-white/60"
              >
                <Save className="h-4 w-4" /> Save draft
              </button>
              <button
                type="button"
                disabled={saveMutation.isPending || review.authorizedReviewers.length === 0}
                onClick={() => validateAndSave(false)}
                className="inline-flex items-center gap-2 rounded-xl bg-indigo-600 px-4 py-2 text-sm font-semibold text-white disabled:opacity-50"
              >
                <ShieldCheck className="h-4 w-4" /> Record decision
              </button>
            </div>
          </>
        )}
      </section>
    </div>
  );
}

function GapGroup({
  severity,
  gaps,
  onNavigate,
}: {
  severity: ReviewDecisionGapDto['severity'];
  gaps: ReviewDecisionGapDto[];
  onNavigate: (step: ReviewDecisionGapDto['sourceStepCode']) => void;
}) {
  if (gaps.length === 0) return null;
  const title = severity === 'BLOCKING' ? 'Blocking' : severity === 'CONDITION' ? 'Conditions' : 'Advisories';
  const color = severity === 'BLOCKING' ? 'text-rose-600' : severity === 'CONDITION' ? 'text-amber-600' : 'text-slate-500';
  return (
    <div>
      <div className={`flex items-center gap-2 text-xs font-semibold uppercase tracking-wide ${color}`}>
        <CircleDashed className="h-3.5 w-3.5" /> {title} · {gaps.length}
      </div>
      <div className="mt-2 space-y-2">
        {gaps.map((gap, index) => (
          <div key={`${gap.title}-${index}`} className="rounded-2xl border border-slate-100 p-4 dark:border-white/10">
            <div className="text-sm font-medium text-slate-800 dark:text-white">{plainText(gap.title)}</div>
            <p className="mt-1 text-xs text-slate-500 dark:text-white/45">{plainText(gap.explanation)}</p>
            {(gap.verificationSource || gap.collectionMethod) && (
              <div className="mt-3 grid gap-2 rounded-xl bg-slate-50 p-3 text-xs dark:bg-white/[0.03] sm:grid-cols-2">
                <div>
                  <div className="font-medium text-slate-600 dark:text-white/60">Verification source</div>
                  <div className="mt-0.5 text-slate-500 dark:text-white/45">{plainText(gap.verificationSource) || 'Not configured'}</div>
                </div>
                <div>
                  <div className="font-medium text-slate-600 dark:text-white/60">Collection method</div>
                  <div className="mt-0.5 text-slate-500 dark:text-white/45">{plainText(gap.collectionMethod) || 'Not configured'}</div>
                </div>
              </div>
            )}
            <div className="mt-2 text-xs text-slate-500">
              <strong className="font-medium text-slate-600 dark:text-white/60">Suggested resolution:</strong> {plainText(gap.suggestedResolution)}
            </div>
            <button type="button" onClick={() => onNavigate(gap.sourceStepCode)} className="mt-3 inline-flex items-center gap-1 text-xs font-semibold text-brand-600">
              Review {sourceLabels[gap.sourceStepCode]} <ArrowRight className="h-3 w-3" />
            </button>
          </div>
        ))}
      </div>
    </div>
  );
}

function DecisionButton({
  label,
  description,
  selected,
  disabled = false,
  disabledReason,
  recommended = false,
  onClick,
}: {
  label: string;
  description: string;
  selected: boolean;
  disabled?: boolean;
  disabledReason?: string;
  recommended?: boolean;
  onClick: () => void;
}) {
  return (
    <button
      type="button"
      disabled={disabled}
      title={disabled ? disabledReason : undefined}
      onClick={onClick}
      className={`rounded-2xl border p-4 text-left transition ${
        selected ? 'border-indigo-400 bg-indigo-50 dark:bg-indigo-500/10' : 'border-slate-200 dark:border-white/10'
      } ${disabled ? 'cursor-not-allowed opacity-45' : 'hover:border-indigo-300'}`}
    >
      <span className="flex items-center justify-between gap-2 text-sm font-semibold text-slate-800 dark:text-white">
        {label}
        {recommended && <span className="rounded-full bg-amber-100 px-2 py-0.5 text-[10px] text-amber-700 dark:bg-amber-500/15 dark:text-amber-200">Recommended</span>}
      </span>
      <span className="mt-1 block text-xs text-slate-500 dark:text-white/45">{description}</span>
    </button>
  );
}

function RecordedDecision({ decision }: { decision: ChangeDecisionDto }) {
  return (
    <div className="mt-4 rounded-2xl border border-emerald-200 bg-emerald-50/60 p-5 dark:border-emerald-500/20 dark:bg-emerald-500/10">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div>
          <div className="text-base font-semibold text-slate-900 dark:text-white">{formatDecision(decision.decisionTypeCode)}</div>
          <div className="mt-1 text-xs text-slate-500 dark:text-white/50">
            {decision.decisionOwnerDisplayName} · {new Date(decision.decisionAtUtc).toLocaleString()} · v{decision.narrativeVersionNumber}
          </div>
        </div>
        <LockKeyhole className="h-5 w-5 text-emerald-600" />
      </div>
      {decision.decisionReason && <p className="mt-3 text-sm text-slate-600 dark:text-white/65">{plainText(decision.decisionReason)}</p>}
      {decision.items.length > 0 && (
        <div className="mt-4 space-y-2">
          {decision.items.map((item) => (
            <div key={item.changeDecisionItemId} className="rounded-xl bg-white/70 p-3 text-sm dark:bg-white/5">
              <div className="font-medium text-slate-800 dark:text-white">{plainText(item.description)}</div>
              <div className="mt-1 text-xs text-slate-500 dark:text-white/40">
                {item.assignedOwnerDisplayName ?? 'Owner pending'} · {item.resolutionRequirementCode?.replaceAll('_', ' ').toLowerCase() ?? 'Resolution point pending'}
              </div>
            </div>
          ))}
        </div>
      )}
      <p className="mt-4 text-xs text-slate-500 dark:text-white/40">
        This version-specific decision is recorded and immutable. A material change requires a new review.
      </p>
    </div>
  );
}
