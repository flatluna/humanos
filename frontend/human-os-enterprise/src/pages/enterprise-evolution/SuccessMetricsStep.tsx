import { useEffect, useRef, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { ChevronDown, ChevronUp, Link2, Pencil, Plus, Shield, Sparkles, Trash2, X } from 'lucide-react';
import {
  analyzeSuccessMetrics,
  createOutcomeMetric,
  deleteOutcomeMetric,
  listChangeScopes,
  listOutcomeMetrics,
  listTargetBehaviors,
  updateOutcomeMetric,
  type ChangeScopeDto,
  type OutcomeMetricAdoptionDimensionCode,
  type OutcomeMetricApprovalStatusCode,
  type OutcomeMetricCandidateDto,
  type OutcomeMetricCategoryCode,
  type OutcomeMetricDirectionCode,
  type OutcomeMetricDto,
  type OutcomeMetricFrequencyCode,
  type SaveOutcomeMetricRequest,
  type TargetBehaviorDto,
} from '@/api/changeScopeBehaviorApi';
import { getTenantPeople, type TenantPersonDto } from '@/api/orgStructureApi';
import { getTechnologyApplications } from '@/api/technologyApi';
import { useAuth } from '@/auth/AuthContext';

const inputClass =
  'mt-1 w-full rounded-lg border border-slate-200 bg-white px-3 py-2 text-sm text-slate-900 outline-none focus:border-brand-500 dark:border-white/10 dark:bg-white/5 dark:text-white';
const textareaClass = `${inputClass} min-h-[60px] resize-y`;
const labelClass = 'block text-xs font-medium text-slate-500 dark:text-white/50';
const selectClass = inputClass;

// BASELINE_STATUS/CONFIDENCE TypeIds are the seeded ref.* rows â€” hardcoded
// here (not fetched from a generic lookup endpoint) per the existing
// Enterprise Evolution UI convention for small, fixed, closed sets.
const BASELINE_STATUS_OPTIONS = [
  { id: 1, code: 'AVAILABLE', labelKey: 'baselineAvailable' },
  { id: 2, code: 'NEEDS_VALIDATION', labelKey: 'baselineNeedsValidation' },
  { id: 3, code: 'DOES_NOT_EXIST', labelKey: 'baselineDoesNotExist' },
  { id: 4, code: 'ESTABLISH_DURING_DISCOVERY', labelKey: 'baselineEstablishDuringDiscovery' },
] as const;

const CONFIDENCE_OPTIONS = [
  { id: 1, code: 'PRELIMINARY', labelKey: 'validationStatusPreliminary' },
  { id: 2, code: 'VALIDATED', labelKey: 'validationStatusValidated' },
] as const;

const APPROVAL_STATUS_OPTIONS: Array<{ value: OutcomeMetricApprovalStatusCode; labelKey: string }> = [
  { value: 'DRAFT', labelKey: 'approvalStatusDraft' },
  { value: 'APPROVED', labelKey: 'approvalStatusApproved' },
];

const DIRECTION_OPTIONS: Array<{ value: OutcomeMetricDirectionCode; labelKey: string }> = [
  { value: 'INCREASE', labelKey: 'directionIncrease' },
  { value: 'DECREASE', labelKey: 'directionDecrease' },
  { value: 'MAINTAIN', labelKey: 'directionMaintain' },
  { value: 'RANGE', labelKey: 'directionRange' },
];

const FREQUENCY_OPTIONS: Array<{ value: OutcomeMetricFrequencyCode; labelKey: string }> = [
  { value: 'DAILY', labelKey: 'frequencyDaily' },
  { value: 'WEEKLY', labelKey: 'frequencyWeekly' },
  { value: 'MONTHLY', labelKey: 'frequencyMonthly' },
  { value: 'QUARTERLY', labelKey: 'frequencyQuarterly' },
  { value: 'MILESTONE', labelKey: 'frequencyMilestone' },
];

const ADOPTION_DIMENSION_OPTIONS: Array<{ value: OutcomeMetricAdoptionDimensionCode | ''; labelKey: string }> = [
  { value: '', labelKey: 'adoptionDimensionNone' },
  { value: 'SPEED', labelKey: 'adoptionDimensionSpeed' },
  { value: 'UTILIZATION', labelKey: 'adoptionDimensionUtilization' },
  { value: 'PROFICIENCY', labelKey: 'adoptionDimensionProficiency' },
];

// NOTE: Metric name / expected outcome / how-it's-measured (formula) are
// intentionally plain free-text fields, not a canned catalog. An initiative
// can be about onboarding, a new technology rollout, an org restructure, a
// new policy, etc. â€” there is no fixed, universal set of "metric name" or
// "formula" values that fits every change type, so forcing a pre-agreed
// catalog here would silently bias every initiative toward whatever
// scenario the catalog was written for. Context-aware suggestions for these
// fields come from "Ask Insights Agent" (backend agent reads this
// initiative's actual Narrative/Scope/Behavior), not from a static list.
const OTHER_SENTINEL = '__OTHER__';

const UNIT_OF_MEASURE_OPTIONS = ['days', '%', 'score (1\u20135)', 'count', 'hours'];

const MEASUREMENT_TIMING_OPTIONS = [
  '30 days after go-live',
  '60 days after go-live',
  '90 days after go-live',
  '30, 60 and 90 days after go-live',
  'At go-live',
  'Monthly, ongoing',
  'Quarterly, ongoing',
];

// Adoption timing is anchored to the event that starts the expected
// behavior (when the person was assigned/started), not just "go-live" â€”
// go-live mostly matters for Business Success, which measures the
// organizational benefit, not individual behavior adoption.
const ADOPTION_MEASUREMENT_TIMING_OPTIONS = [
  '5 business days after pathway assignment',
  '30 days after employee start date',
  '60 days after employee start date',
  '90 days after employee start date',
  '30, 60 and 90 days after employee start date',
  'At the defined checkpoint',
  'Monthly, ongoing',
];

// Sentinels for the Adoption "Target Â· Optional" quick choices â€” a
// validated baseline/target rarely exists for a brand-new behavior, so the
// user can defer without blocking metric creation.
const TARGET_ESTABLISH_AFTER_BASELINE_SENTINEL = '__ESTABLISH_AFTER_BASELINE__';
const TARGET_PENDING_VALIDATION_SENTINEL = '__PENDING_VALIDATION__';

const POPULATION_OPTIONS = [
  'All in-scope employees',
  'All in-scope employees, by role',
  'All in-scope employees, by location',
  'All in-scope employees, by department',
  'All in-scope employees, by team',
  'All in-scope employees, by cohort',
];

// Sentinel stored directly in sourceRecordKey to represent "the business
// hasn't decided yet where the result will come from" â€” a valid, non-
// blocking answer per the Success & Measurement redesign (data source is a
// suggestion to confirm, not a mandatory technical config).
const DATA_SOURCE_NOT_SURE_SENTINEL = '__NOT_SURE_YET__';
/** A selectable "what changed" pointer option for a metric — now derived
 * from Processes/Policies, Systems & Tools, Departments (ChangeScope rows,
 * all non-role scope types) and Role + Dimension (TargetBehavior rows)
 * instead of the retired ChangeImpact tab, per the Scope+Metrics merge. */
export interface MetricLinkOption {
  id: string;
  label: string;
  impactStatement: string;
}

/** Breaks a dense "(1) ...; (2) ...; (3) ..." impact paragraph into a short
 * lead-in sentence plus a numbered list, so it reads as digestible steps
 * instead of one long wall of text — users found the raw paragraph (as
 * copied verbatim from the Change Scope "future state" field) too hard to
 * parse at a glance. */
function formatImpactStatement(text: string): { intro: string; points: string[] } {
  const firstItem = text.match(/\(1\)/);
  if (!firstItem || firstItem.index === undefined) {
    return { intro: text.trim(), points: [] };
  }
  const intro = text.slice(0, firstItem.index).trim();
  const rest = text.slice(firstItem.index);
  const points = rest
    .split(/;\s*(?=\(\d+\))|;\s+and\s+(?=\(\d+\))/)
    .map((part) => part.replace(/^\(\d+\)\s*/, '').trim())
    .filter(Boolean);
  return { intro, points };
}

function ImpactStatementBlock({ label, text }: { label: string; text: string }) {
  const { intro, points } = formatImpactStatement(text);
  return (
    <div className="rounded-lg border border-slate-200 bg-slate-50 px-3 py-2 dark:border-white/10 dark:bg-white/5">
      <p className="text-[10px] font-semibold uppercase tracking-wide text-slate-400 dark:text-white/40">{label}</p>
      {intro && <p className="mt-0.5 text-xs leading-relaxed text-slate-600 dark:text-white/65">{intro}</p>}
      {points.length > 0 ? (
        <ol className="mt-1 list-decimal space-y-1 pl-4 text-xs leading-relaxed text-slate-600 dark:text-white/65">
          {points.map((point, index) => (
            <li key={index}>{point}</li>
          ))}
        </ol>
      ) : (
        !intro && <p className="mt-0.5 text-xs leading-relaxed text-slate-600 dark:text-white/65">{text}</p>
      )}
    </div>
  );
}

function conciseLabel(text: string, maxLength = 72): string {
  const normalized = text.replace(/\s+/g, ' ').trim();
  if (normalized.length <= maxLength) return normalized;
  return `${normalized.slice(0, maxLength - 1).trimEnd()}…`;
}

function ImpactNarrative({ beforeAndAfter, impact }: { beforeAndAfter: string; impact?: string | null }) {
  const transitionIndex = beforeAndAfter.indexOf(' -> ');
  const rawBefore = transitionIndex >= 0 ? beforeAndAfter.slice(0, transitionIndex) : '';
  const rawAfter = transitionIndex >= 0 ? beforeAndAfter.slice(transitionIndex + 4) : beforeAndAfter;
  const titleIndex = rawAfter.indexOf(': ');
  const title = titleIndex >= 0 ? rawAfter.slice(0, titleIndex) : '';
  const after = titleIndex >= 0 ? rawAfter.slice(titleIndex + 2) : rawAfter;
  const impactText = impact?.replace(`${title}: `, '').trim();
  const showImpact = Boolean(impactText && impactText !== after);
  const numberedItems = after.split(/;\s*(?=\(\d+\))|;\s+and\s+(?=\(\d+\))/).filter((part) => part.trim());

  return (
    <div className="space-y-1.5 rounded-lg border border-indigo-100 bg-indigo-50/50 p-2 dark:border-indigo-500/20 dark:bg-indigo-500/5">
      {title && <p className="text-[11px] font-semibold text-indigo-700 dark:text-indigo-300">{title}</p>}
      {rawBefore && (
        <div>
          <p className="text-[10px] font-semibold uppercase tracking-wide text-slate-400 dark:text-white/40">Before</p>
          <p className="text-[11px] leading-relaxed text-slate-600 dark:text-white/65">{rawBefore}</p>
        </div>
      )}
      <div>
        <p className="text-[10px] font-semibold uppercase tracking-wide text-slate-400 dark:text-white/40">After</p>
        {numberedItems.length > 1 ? (
          <ul className="list-disc space-y-0.5 pl-4 text-[11px] leading-relaxed text-slate-600 dark:text-white/65">
            {numberedItems.map((item, index) => <li key={`${index}-${item.slice(0, 20)}`}>{item.trim()}</li>)}
          </ul>
        ) : (
          <p className="text-[11px] leading-relaxed text-slate-600 dark:text-white/65">{after}</p>
        )}
      </div>
      {showImpact && (
        <div>
          <p className="text-[10px] font-semibold uppercase tracking-wide text-slate-400 dark:text-white/40">Impact</p>
          <p className="text-[11px] leading-relaxed text-slate-600 dark:text-white/65">{impactText}</p>
        </div>
      )}
    </div>
  );
}

function scopeTypeLabel(scopeTypeCode: string): string {
  switch (scopeTypeCode.toUpperCase()) {
    case 'PROCESS':
      return 'Process';
    case 'POLICY':
      return 'Policy';
    case 'TECHNOLOGY':
      return 'System / tool';
    case 'DEPARTMENT':
      return 'Department';
    case 'ROLE':
      return 'Role';
    case 'ORGANIZATION':
      return 'Organization';
    case 'LOCATION':
      return 'Location';
    case 'POPULATION':
      return 'Population';
    default:
      return 'Change';
  }
}

export function buildMetricLinkOptions(changeScopes: ChangeScopeDto[], _targetBehaviors: TargetBehaviorDto[]): MetricLinkOption[] {
  return changeScopes
    .filter((s) => ['PROCESS', 'POLICY', 'TECHNOLOGY', 'DEPARTMENT', 'ROLE'].includes(s.scopeTypeCode.toUpperCase()))
    .map((s) => {
      const separatorIndex = s.scopeStatement.indexOf(': ');
      const title = separatorIndex >= 0 ? s.scopeStatement.slice(0, separatorIndex) : s.scopeStatement;
      const impactStatement = separatorIndex >= 0
        ? s.scopeStatement.slice(separatorIndex + 2).replace(/^\[(?:Module: [^\]]+|Role: Implementation|Type: Tool)\]\s*/, '')
        : '';
      return {
        id: s.changeScopeId,
        label: `${scopeTypeLabel(s.scopeTypeCode)} — ${conciseLabel(title)}`,
        impactStatement,
      };
    });
}

/** A select with fixed, curated options plus an "Other (custom)" option that
 * reveals a free-text input â€” used so fields like Metric/Unit/Population
 * aren't left fully open to arbitrary typing, while still allowing a custom
 * entry when the catalog doesn't yet cover a new metric. */
function ComboOrOtherField({
  value,
  onChange,
  options,
  multiline,
  otherPlaceholder,
}: {
  value: string;
  onChange: (next: string) => void;
  options: string[];
  multiline?: boolean;
  otherPlaceholder?: string;
}) {
  const { t } = useTranslation();
  const matched = options.includes(value);
  const [otherMode, setOtherMode] = useState(Boolean(value) && !matched);
  const selectValue = otherMode ? OTHER_SENTINEL : value;

  // The component stays mounted across "Ask Insights Agent" candidate
  // prefills (addMetricCandidate only calls setForm, it never remounts this
  // field), so otherMode â€” only computed once at mount â€” otherwise never
  // flips to true for a non-catalog value coming from the agent, leaving the
  // <select> silently showing the placeholder while the real value sits
  // unseen in state. Re-sync whenever an externally-set value arrives.
  useEffect(() => {
    if (value && options.includes(value)) {
      setOtherMode(false);
    } else if (value && !options.includes(value)) {
      setOtherMode(true);
    }
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [value]);

  return (
    <div className="space-y-1.5">
      <select
        value={selectValue}
        onChange={(e) => {
          if (e.target.value === OTHER_SENTINEL) {
            setOtherMode(true);
            onChange('');
          } else {
            setOtherMode(false);
            onChange(e.target.value);
          }
        }}
        className={selectClass}
      >
        <option value="">{t('enterpriseEvolution.initiatives.wizard.metrics.selectPlaceholder')}</option>
        {options.map((o) => (
          <option key={o} value={o}>
            {o}
          </option>
        ))}
        <option value={OTHER_SENTINEL}>{t('enterpriseEvolution.initiatives.wizard.metrics.otherOptionLabel')}</option>
      </select>
      {otherMode &&
        (multiline ? (
          <textarea
            value={value}
            onChange={(e) => onChange(e.target.value)}
            placeholder={otherPlaceholder}
            className={textareaClass}
          />
        ) : (
          <input
            value={value}
            onChange={(e) => onChange(e.target.value)}
            placeholder={otherPlaceholder}
            className={inputClass}
          />
        ))}
    </div>
  );
}

interface SuccessMetricsStepProps {
  initiativeId: string;
  tenantId?: string;
}

interface NewMetricForm {
  categoryCode: OutcomeMetricCategoryCode;
  outcomeStatement: string;
  metricName: string;
  formula: string;
  unitOfMeasure: string;
  directionCode: OutcomeMetricDirectionCode;
  baselineStatusTypeId: number;
  baselineTextValue: string;
  targetTextValue: string;
  frequencyCode: OutcomeMetricFrequencyCode;
  measurementTiming: string;
  populationDescription: string;
  adoptionDimensionCode: OutcomeMetricAdoptionDimensionCode | '';
  sourceRecordKey: string;
  dataOwnerPersonId: string;
  metricOwnerPersonId: string;
  validationOwnerPersonId: string;
  isGuardrail: boolean;
  guardrailMinValue: string;
  guardrailMaxValue: string;
  informationConfidenceTypeId: number;
  approvalStatusCode: OutcomeMetricApprovalStatusCode;
  /** The ChangeImpact this metric measures the success of — closes the
   * Scope -> Impact -> Metric traceability chain. Empty string = not linked. */
  relatedChangeImpactId: string;
}

function emptyForm(category: OutcomeMetricCategoryCode): NewMetricForm {
  return {
    categoryCode: category,
    outcomeStatement: '',
    metricName: '',
    formula: '',
    unitOfMeasure: '',
    directionCode: 'INCREASE',
    baselineStatusTypeId: 2, // NEEDS_VALIDATION
    baselineTextValue: '',
    targetTextValue: '',
    frequencyCode: 'MONTHLY',
    measurementTiming: '',
    populationDescription: '',
    adoptionDimensionCode: '',
    sourceRecordKey: '',
    dataOwnerPersonId: '',
    metricOwnerPersonId: '',
    validationOwnerPersonId: '',
    isGuardrail: false,
    guardrailMinValue: '',
    guardrailMaxValue: '',
    informationConfidenceTypeId: 1, // PRELIMINARY
    approvalStatusCode: 'DRAFT',
    relatedChangeImpactId: '',
  };
}

/** The full editable field set for a metric (name, outcome, formula, owners,
 * etc.). Extracted so every row gets its own independent, self-contained
 * form instance â€” used both for the bottom "add a new metric manually"
 * section and (with a separate local state) for each saved row's inline
 * "Edit" form â€” instead of sharing a single template form across rows. */
function MetricFieldsForm({
  form,
  setForm,
  category,
  people,
  technologyOptions,
  targetBehaviors,
  linkOptions,
  onAnalyzeLinkedChange,
  isAnalyzingLinkedChange = false,
  hideLinkedChangeSelector = false,
}: {
  form: NewMetricForm;
  setForm: (next: NewMetricForm) => void;
  category: OutcomeMetricCategoryCode;
  people: TenantPersonDto[];
  technologyOptions: string[];
  targetBehaviors: TargetBehaviorDto[];
  linkOptions: MetricLinkOption[];
  onAnalyzeLinkedChange?: (changeScopeId: string) => void;
  isAnalyzingLinkedChange?: boolean;
  hideLinkedChangeSelector?: boolean;
}) {
  const { t } = useTranslation();
  const isAdoption = category === 'ADOPTION';
  const [showAdvanced, setShowAdvanced] = useState(false);

  // Adoption's "Target behavior" field is backed by the accepted behaviors
  // from Scope & Behavior (no schema change yet â€” see TargetBehaviorId
  // follow-up): if the current text matches an accepted BehaviorStatement
  // verbatim we treat it as linked; otherwise (custom/legacy text) we show
  // "Needs Scope & Behavior review" instead of silently pretending it's
  // linked, per the redesign's traceability requirement.
  const linkedBehavior = targetBehaviors.find((b) => b.behaviorStatement === form.outcomeStatement);
  const linkedChange = linkOptions.find((option) => option.id === form.relatedChangeImpactId);
  const [behaviorPicking, setBehaviorPicking] = useState(!form.outcomeStatement && isAdoption);
  const [behaviorCustomMode, setBehaviorCustomMode] = useState(false);

  const sourceIsNotSure = form.sourceRecordKey === DATA_SOURCE_NOT_SURE_SENTINEL;
  // "Other" free-text mode for sourceRecordKey, mirroring ComboOrOtherField's
  // own logic (that generic component isn't reused directly here because this
  // field also needs the "Not sure yet" sentinel as a third option alongside
  // the catalog list and free text).
  const [sourceOtherMode, setSourceOtherMode] = useState(
    Boolean(form.sourceRecordKey) && !sourceIsNotSure && !technologyOptions.includes(form.sourceRecordKey),
  );
  useEffect(() => {
    if (!form.sourceRecordKey) return;
    if (form.sourceRecordKey === DATA_SOURCE_NOT_SURE_SENTINEL) return;
    setSourceOtherMode(!technologyOptions.includes(form.sourceRecordKey));
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [form.sourceRecordKey]);

  return (
    <div className="space-y-4">
      <div className="grid grid-cols-1 gap-2 sm:grid-cols-2">
        <div className={hideLinkedChangeSelector ? 'hidden' : 'sm:col-span-2'}>
          <label className={labelClass}>{t('enterpriseEvolution.initiatives.wizard.metrics.linkedChangeLabel')}</label>
          <p className="text-[11px] italic text-slate-400 dark:text-white/40">{t('enterpriseEvolution.initiatives.wizard.metrics.linkedChangeQuestion')}</p>
          <select
            value={form.relatedChangeImpactId}
            onChange={(e) => setForm({ ...form, relatedChangeImpactId: e.target.value })}
            className={selectClass}
          >
            <option value="">{t('enterpriseEvolution.initiatives.wizard.metrics.linkedChangeNone')}</option>
            {linkOptions.map((option) => (
              <option key={option.id} value={option.id}>
                {option.label}
              </option>
            ))}
          </select>
          {linkedChange?.impactStatement && (
            <div className="mt-2">
              <ImpactStatementBlock
                label={t('enterpriseEvolution.initiatives.wizard.metrics.linkedChangeImpactLabel')}
                text={linkedChange.impactStatement}
              />
            </div>
          )}
          {linkedChange && onAnalyzeLinkedChange && (
            <button
              type="button"
              onClick={() => onAnalyzeLinkedChange(linkedChange.id)}
              disabled={isAnalyzingLinkedChange}
              className="mt-2 inline-flex items-center gap-1 rounded-full bg-violet-600 px-3 py-1.5 text-[11px] font-semibold text-white hover:brightness-105 disabled:cursor-wait disabled:opacity-50"
            >
              <Sparkles className="h-3 w-3" />
              {isAnalyzingLinkedChange
                ? t('enterpriseEvolution.initiatives.wizard.scope.assisting')
                : t('enterpriseEvolution.initiatives.wizard.metrics.askInsightsForChangeButton')}
            </button>
          )}
        </div>
        {isAdoption ? (
          <div className="sm:col-span-2">
            <label className={labelClass}>{t('enterpriseEvolution.initiatives.wizard.metrics.targetBehaviorLabel')}</label>
            <p className="text-[11px] italic text-slate-400 dark:text-white/40">{t('enterpriseEvolution.initiatives.wizard.metrics.targetBehaviorQuestion')}</p>
            {behaviorPicking ? (
              <div className="mt-1 space-y-1.5">
                {targetBehaviors.length > 0 && !behaviorCustomMode && (
                  <select
                    value=""
                    onChange={(e) => {
                      if (e.target.value) {
                        setForm({ ...form, outcomeStatement: e.target.value });
                        setBehaviorPicking(false);
                      }
                    }}
                    className={selectClass}
                  >
                    <option value="">{t('enterpriseEvolution.initiatives.wizard.metrics.targetBehaviorSelectPlaceholder')}</option>
                    {targetBehaviors.map((b) => (
                      <option key={b.targetBehaviorId} value={b.behaviorStatement}>
                        {b.behaviorStatement}
                      </option>
                    ))}
                  </select>
                )}
                {targetBehaviors.length === 0 && !behaviorCustomMode && (
                  <p className="text-[11px] italic text-slate-400 dark:text-white/40">{t('enterpriseEvolution.initiatives.wizard.metrics.targetBehaviorNoneYet')}</p>
                )}
                {behaviorCustomMode ? (
                  <textarea
                    value={form.outcomeStatement}
                    onChange={(e) => setForm({ ...form, outcomeStatement: e.target.value })}
                    className={textareaClass}
                  />
                ) : (
                  <button
                    type="button"
                    onClick={() => setBehaviorCustomMode(true)}
                    className="text-[11px] font-semibold text-indigo-600 hover:underline dark:text-indigo-300"
                  >
                    {t('enterpriseEvolution.initiatives.wizard.metrics.targetBehaviorAddCustom')}
                  </button>
                )}
                {behaviorCustomMode && (
                  <button
                    type="button"
                    onClick={() => setBehaviorPicking(false)}
                    disabled={!form.outcomeStatement.trim()}
                    className="rounded-full bg-indigo-600 px-2.5 py-1 text-[11px] font-semibold text-white hover:brightness-105 disabled:opacity-40"
                  >
                    {t('enterpriseEvolution.initiatives.wizard.metrics.dataSourceConfirm')}
                  </button>
                )}
              </div>
            ) : (
              <div className="mt-1 space-y-1">
                <p className="rounded-lg border border-slate-200 bg-slate-50 px-3 py-2 text-sm text-slate-700 dark:border-white/10 dark:bg-white/5 dark:text-white/80">
                  {form.outcomeStatement}
                </p>
                <div className="flex flex-wrap items-center gap-2">
                  <span
                    className={`rounded-full px-2 py-0.5 text-[10px] font-semibold ${
                      linkedBehavior
                        ? 'bg-emerald-100 text-emerald-700 dark:bg-emerald-500/15 dark:text-emerald-300'
                        : 'bg-amber-100 text-amber-700 dark:bg-amber-500/15 dark:text-amber-300'
                    }`}
                  >
                    {linkedBehavior
                      ? t('enterpriseEvolution.initiatives.wizard.metrics.targetBehaviorFromLabel')
                      : t('enterpriseEvolution.initiatives.wizard.metrics.targetBehaviorNeedsReview')}
                  </span>
                  <button
                    type="button"
                    onClick={() => {
                      setBehaviorPicking(true);
                      setBehaviorCustomMode(false);
                    }}
                    className="text-[11px] font-semibold text-indigo-600 hover:underline dark:text-indigo-300"
                  >
                    {t('enterpriseEvolution.initiatives.wizard.metrics.targetBehaviorChooseAnother')}
                  </button>
                </div>
              </div>
            )}
          </div>
        ) : (
          <div className="sm:col-span-2">
            <label className={labelClass}>{t('enterpriseEvolution.initiatives.wizard.metrics.outcomeStatementLabel')}</label>
            <p className="text-[11px] italic text-slate-400 dark:text-white/40">{t('enterpriseEvolution.initiatives.wizard.metrics.outcomeStatementQuestion')}</p>
            <textarea
              value={form.outcomeStatement}
              onChange={(e) => setForm({ ...form, outcomeStatement: e.target.value })}
              className={textareaClass}
            />
          </div>
        )}
        <div className="sm:col-span-2">
          <label className={labelClass}>{t('enterpriseEvolution.initiatives.wizard.metrics.metricNameLabel')}</label>
          <p className="text-[11px] italic text-slate-400 dark:text-white/40">
            {t(`enterpriseEvolution.initiatives.wizard.metrics.metricNameQuestion${isAdoption ? 'Adoption' : ''}`)}
          </p>
          <input
            value={form.metricName}
            onChange={(e) => setForm({ ...form, metricName: e.target.value })}
            className={inputClass}
          />
        </div>
        <div>
          <label className={labelClass}>{t('enterpriseEvolution.initiatives.wizard.metrics.formulaLabel')}</label>
          <p className="text-[11px] italic text-slate-400 dark:text-white/40">{t('enterpriseEvolution.initiatives.wizard.metrics.formulaQuestion')}</p>
          <textarea
            value={form.formula}
            onChange={(e) => setForm({ ...form, formula: e.target.value })}
            placeholder={t('enterpriseEvolution.initiatives.wizard.metrics.formulaPlaceholder') ?? undefined}
            className={textareaClass}
          />
        </div>
        <div>
          <label className={labelClass}>{t('enterpriseEvolution.initiatives.wizard.metrics.unitOfMeasureLabel')}</label>
          <p className="text-[11px] italic text-slate-400 dark:text-white/40">{t('enterpriseEvolution.initiatives.wizard.metrics.unitOfMeasureQuestion')}</p>
          <ComboOrOtherField
            value={form.unitOfMeasure}
            onChange={(v) => setForm({ ...form, unitOfMeasure: v })}
            options={UNIT_OF_MEASURE_OPTIONS}
          />
        </div>
        <div>
          <label className={labelClass}>
            {t(`enterpriseEvolution.initiatives.wizard.metrics.targetValueLabel${isAdoption ? 'Adoption' : ''}`)}
          </label>
          <p className="text-[11px] italic text-slate-400 dark:text-white/40">
            {t(`enterpriseEvolution.initiatives.wizard.metrics.targetValueQuestion${isAdoption ? 'Adoption' : ''}`)}
          </p>
          {form.isGuardrail ? (
            <div className="mt-1 grid grid-cols-2 gap-2">
              <input
                value={form.guardrailMinValue}
                onChange={(e) => setForm({ ...form, guardrailMinValue: e.target.value })}
                placeholder={t('enterpriseEvolution.initiatives.wizard.metrics.guardrailMinLabel') ?? undefined}
                className={inputClass}
              />
              <input
                value={form.guardrailMaxValue}
                onChange={(e) => setForm({ ...form, guardrailMaxValue: e.target.value })}
                placeholder={t('enterpriseEvolution.initiatives.wizard.metrics.guardrailMaxLabel') ?? undefined}
                className={inputClass}
              />
            </div>
          ) : isAdoption &&
            (form.targetTextValue === TARGET_ESTABLISH_AFTER_BASELINE_SENTINEL ||
              form.targetTextValue === TARGET_PENDING_VALIDATION_SENTINEL) ? (
            <div className="mt-1 flex items-center gap-2">
              <span className="rounded-full bg-amber-100 px-2 py-1 text-[11px] font-medium text-amber-700 dark:bg-amber-500/15 dark:text-amber-300">
                {t(
                  `enterpriseEvolution.initiatives.wizard.metrics.${
                    form.targetTextValue === TARGET_ESTABLISH_AFTER_BASELINE_SENTINEL
                      ? 'targetEstablishAfterBaseline'
                      : 'targetPendingValidation'
                  }`,
                )}
              </span>
              <button
                type="button"
                onClick={() => setForm({ ...form, targetTextValue: '' })}
                className="text-[11px] font-semibold text-indigo-600 hover:underline dark:text-indigo-300"
              >
                {t('enterpriseEvolution.initiatives.wizard.metrics.dataSourceChange')}
              </button>
            </div>
          ) : (
            <div className="mt-1 space-y-1">
              <input
                value={form.targetTextValue}
                onChange={(e) => setForm({ ...form, targetTextValue: e.target.value })}
                placeholder={t('enterpriseEvolution.initiatives.wizard.metrics.targetValuePlaceholder') ?? undefined}
                className={inputClass}
              />
              {isAdoption && !form.targetTextValue && (
                <div className="flex flex-wrap gap-2">
                  <button
                    type="button"
                    onClick={() => setForm({ ...form, targetTextValue: TARGET_ESTABLISH_AFTER_BASELINE_SENTINEL })}
                    className="text-[11px] text-slate-400 hover:underline dark:text-white/40"
                  >
                    {t('enterpriseEvolution.initiatives.wizard.metrics.targetEstablishAfterBaseline')}
                  </button>
                  <button
                    type="button"
                    onClick={() => setForm({ ...form, targetTextValue: TARGET_PENDING_VALIDATION_SENTINEL })}
                    className="text-[11px] text-slate-400 hover:underline dark:text-white/40"
                  >
                    {t('enterpriseEvolution.initiatives.wizard.metrics.targetPendingValidation')}
                  </button>
                </div>
              )}
            </div>
          )}
        </div>
        <div>
          <label className={labelClass}>
            {t(`enterpriseEvolution.initiatives.wizard.metrics.${isAdoption ? 'ownerLabelAdoption' : 'dataOwnerLabel'}`)}
          </label>
          <p className="text-[11px] italic text-slate-400 dark:text-white/40">
            {t(`enterpriseEvolution.initiatives.wizard.metrics.ownerQuestion${isAdoption ? 'Adoption' : ''}`)}
          </p>
          <select
            value={form.dataOwnerPersonId}
            onChange={(e) => setForm({ ...form, dataOwnerPersonId: e.target.value })}
            className={selectClass}
          >
            <option value="">{t('enterpriseEvolution.initiatives.wizard.metrics.ownerPendingOption')}</option>
            {people.map((p) => (
              <option key={p.personId} value={p.personId}>
                {p.displayName ?? p.email}
              </option>
            ))}
          </select>
        </div>

        {!isAdoption && (
          <div className="flex items-center gap-2 pt-5">
            <input
              id={`guardrail-${category}-${form.metricName || 'new'}`}
              type="checkbox"
              checked={form.isGuardrail}
              onChange={(e) => setForm({ ...form, isGuardrail: e.target.checked })}
              className="h-4 w-4 rounded border-slate-300"
            />
            <label htmlFor={`guardrail-${category}-${form.metricName || 'new'}`} className="text-xs text-slate-600 dark:text-white/60">
              {t('enterpriseEvolution.initiatives.wizard.metrics.isGuardrailLabel')}
            </label>
          </div>
        )}
      </div>

      <div>
        <button
          type="button"
          onClick={() => setShowAdvanced((v) => !v)}
          className="text-xs font-semibold text-indigo-600 hover:underline dark:text-indigo-300"
        >
          {t(`enterpriseEvolution.initiatives.wizard.metrics.advancedDetails${showAdvanced ? 'Hide' : 'Show'}`)}
        </button>
        {!showAdvanced && (
          <p className="mt-0.5 text-[11px] text-slate-400 dark:text-white/40">{t('enterpriseEvolution.initiatives.wizard.metrics.advancedDetailsHint')}</p>
        )}
      </div>

      {showAdvanced && (
        <div className="grid grid-cols-1 gap-2 rounded-xl border border-dashed border-slate-200 p-3 dark:border-white/10 sm:grid-cols-2">
          <div>
            <label className={labelClass}>{t('enterpriseEvolution.initiatives.wizard.metrics.measurementTimingLabel')}</label>
            <p className="text-[11px] italic text-slate-400 dark:text-white/40">{t('enterpriseEvolution.initiatives.wizard.metrics.measurementTimingQuestion')}</p>
            <ComboOrOtherField
              value={form.measurementTiming}
              onChange={(v) => setForm({ ...form, measurementTiming: v })}
              options={isAdoption ? ADOPTION_MEASUREMENT_TIMING_OPTIONS : MEASUREMENT_TIMING_OPTIONS}
            />
          </div>
          <div>
            <label className={labelClass}>{t('enterpriseEvolution.initiatives.wizard.metrics.populationLabel')}</label>
            <p className="text-[11px] italic text-slate-400 dark:text-white/40">
              {t(`enterpriseEvolution.initiatives.wizard.metrics.populationQuestion${isAdoption ? 'Adoption' : ''}`)}
            </p>
            <ComboOrOtherField
              value={form.populationDescription}
              onChange={(v) => setForm({ ...form, populationDescription: v })}
              options={POPULATION_OPTIONS}
            />
          </div>
          <div>
            <label className={labelClass}>
              {t(`enterpriseEvolution.initiatives.wizard.metrics.sourceLabel${isAdoption ? 'Adoption' : ''}`)}
            </label>
            <p className="text-[11px] italic text-slate-400 dark:text-white/40">
              {t(`enterpriseEvolution.initiatives.wizard.metrics.sourceQuestion${isAdoption ? 'Adoption' : ''}`)}
            </p>
            <select
              value={sourceIsNotSure ? DATA_SOURCE_NOT_SURE_SENTINEL : sourceOtherMode ? OTHER_SENTINEL : form.sourceRecordKey}
              onChange={(e) => {
                if (e.target.value === OTHER_SENTINEL) {
                  setSourceOtherMode(true);
                  setForm({ ...form, sourceRecordKey: '' });
                } else {
                  setSourceOtherMode(false);
                  setForm({ ...form, sourceRecordKey: e.target.value });
                }
              }}
              className={selectClass}
            >
              <option value="">{t('enterpriseEvolution.initiatives.wizard.metrics.selectPlaceholder')}</option>
              {technologyOptions.map((o) => (
                <option key={o} value={o}>
                  {o}
                </option>
              ))}
              <option value={OTHER_SENTINEL}>{t('enterpriseEvolution.initiatives.wizard.metrics.otherOptionLabel')}</option>
              <option value={DATA_SOURCE_NOT_SURE_SENTINEL}>{t('enterpriseEvolution.initiatives.wizard.metrics.dataSourceNotSureYet')}</option>
            </select>
            {sourceOtherMode && (
              <input
                value={form.sourceRecordKey}
                onChange={(e) => setForm({ ...form, sourceRecordKey: e.target.value })}
                placeholder={t('enterpriseEvolution.initiatives.wizard.metrics.sourcePlaceholder') ?? undefined}
                className={`${inputClass} mt-1.5`}
              />
            )}
          </div>
          <div>
            <label className={labelClass}>{t('enterpriseEvolution.initiatives.wizard.metrics.directionLabel')}</label>
            <select
              value={form.directionCode}
              onChange={(e) => setForm({ ...form, directionCode: e.target.value as OutcomeMetricDirectionCode })}
              className={selectClass}
            >
              {DIRECTION_OPTIONS.map((o) => (
                <option key={o.value} value={o.value}>
                  {t(`enterpriseEvolution.initiatives.wizard.metrics.${o.labelKey}`)}
                </option>
              ))}
            </select>
          </div>
          <div>
            <label className={labelClass}>{t('enterpriseEvolution.initiatives.wizard.metrics.frequencyLabel')}</label>
            <select
              value={form.frequencyCode}
              onChange={(e) => setForm({ ...form, frequencyCode: e.target.value as OutcomeMetricFrequencyCode })}
              className={selectClass}
            >
              {FREQUENCY_OPTIONS.map((o) => (
                <option key={o.value} value={o.value}>
                  {t(`enterpriseEvolution.initiatives.wizard.metrics.${o.labelKey}`)}
                </option>
              ))}
            </select>
          </div>
          <div>
            <label className={labelClass}>{t('enterpriseEvolution.initiatives.wizard.metrics.baselineStatusLabel')}</label>
            <select
              value={form.baselineStatusTypeId}
              onChange={(e) => setForm({ ...form, baselineStatusTypeId: Number(e.target.value) })}
              className={selectClass}
            >
              {BASELINE_STATUS_OPTIONS.map((o) => (
                <option key={o.id} value={o.id}>
                  {t(`enterpriseEvolution.initiatives.wizard.metrics.${o.labelKey}`)}
                </option>
              ))}
            </select>
          </div>
          {form.baselineStatusTypeId === 1 && (
            <div>
              <label className={labelClass}>{t('enterpriseEvolution.initiatives.wizard.metrics.baselineValueLabel')}</label>
              <input
                value={form.baselineTextValue}
                onChange={(e) => setForm({ ...form, baselineTextValue: e.target.value })}
                placeholder={t('enterpriseEvolution.initiatives.wizard.metrics.baselineValuePlaceholder') ?? undefined}
                className={inputClass}
              />
            </div>
          )}
          {isAdoption && (
            <div>
              <label className={labelClass}>{t('enterpriseEvolution.initiatives.wizard.metrics.adoptionDimensionLabel')}</label>
              <select
                value={form.adoptionDimensionCode}
                onChange={(e) => setForm({ ...form, adoptionDimensionCode: e.target.value as OutcomeMetricAdoptionDimensionCode | '' })}
                className={selectClass}
              >
                {ADOPTION_DIMENSION_OPTIONS.map((o) => (
                  <option key={o.value} value={o.value}>
                    {t(`enterpriseEvolution.initiatives.wizard.metrics.${o.labelKey}`)}
                  </option>
                ))}
              </select>
            </div>
          )}
          <div>
            <label className={labelClass}>{t('enterpriseEvolution.initiatives.wizard.metrics.validationStatusLabel')}</label>
            <select
              value={form.informationConfidenceTypeId}
              onChange={(e) => setForm({ ...form, informationConfidenceTypeId: Number(e.target.value) })}
              className={selectClass}
            >
              {CONFIDENCE_OPTIONS.map((o) => (
                <option key={o.id} value={o.id}>
                  {t(`enterpriseEvolution.initiatives.wizard.metrics.${o.labelKey}`)}
                </option>
              ))}
            </select>
          </div>
          <div className="sm:col-span-2">
            <p className={labelClass}>{t('enterpriseEvolution.initiatives.wizard.metrics.governanceSectionTitle')}</p>
          </div>
          <div>
            <label className={labelClass}>{t('enterpriseEvolution.initiatives.wizard.metrics.ownerLabel')}</label>
            <select
              value={form.metricOwnerPersonId}
              onChange={(e) => setForm({ ...form, metricOwnerPersonId: e.target.value })}
              className={selectClass}
            >
              <option value="">â€”</option>
              {people.map((p) => (
                <option key={p.personId} value={p.personId}>
                  {p.displayName ?? p.email}
                </option>
              ))}
            </select>
          </div>
          <div>
            <label className={labelClass}>{t('enterpriseEvolution.initiatives.wizard.metrics.validationOwnerLabel')}</label>
            <select
              value={form.validationOwnerPersonId}
              onChange={(e) => setForm({ ...form, validationOwnerPersonId: e.target.value })}
              className={selectClass}
            >
              <option value="">â€”</option>
              {people.map((p) => (
                <option key={p.personId} value={p.personId}>
                  {p.displayName ?? p.email}
                </option>
              ))}
            </select>
          </div>
          <div className="sm:col-span-2">
            <label className={labelClass}>{t('enterpriseEvolution.initiatives.wizard.metrics.approvalStatusLabel')}</label>
            <p className="mt-1 text-xs text-slate-500 dark:text-white/50">
              {t(
                `enterpriseEvolution.initiatives.wizard.metrics.${
                  APPROVAL_STATUS_OPTIONS.find((o) => o.value === form.approvalStatusCode)?.labelKey ??
                  'approvalStatusDraft'
                }`,
              )}{' '}
              â€” {t('enterpriseEvolution.initiatives.wizard.metrics.approvalStatusSystemHint')}
            </p>
          </div>
        </div>
      )}
    </div>
  );
}

/** Builds the save/update payload from a NewMetricForm. */
function buildSaveRequest(form: NewMetricForm): SaveOutcomeMetricRequest {
  return {
    categoryCode: form.categoryCode,
    outcomeStatement: form.outcomeStatement.trim(),
    metricName: form.metricName.trim(),
    formula: form.formula.trim(),
    unitOfMeasure: form.unitOfMeasure.trim(),
    directionCode: form.directionCode,
    baselineStatusTypeId: form.baselineStatusTypeId,
    baselineTextValue: form.baselineTextValue.trim() || null,
    targetTextValue: form.targetTextValue.trim() || null,
    frequencyCode: form.frequencyCode,
    measurementTiming: form.measurementTiming.trim() || null,
    populationDescription: form.populationDescription.trim() || null,
    adoptionDimensionCode: form.adoptionDimensionCode || null,
    sourceRecordKey: form.sourceRecordKey.trim() || null,
    dataOwnerPersonId: form.dataOwnerPersonId,
    metricOwnerPersonId: form.metricOwnerPersonId || null,
    validationOwnerPersonId: form.validationOwnerPersonId || null,
    isGuardrail: form.isGuardrail,
    guardrailMinValue: form.isGuardrail ? form.guardrailMinValue.trim() || null : null,
    guardrailMaxValue: form.isGuardrail ? form.guardrailMaxValue.trim() || null : null,
    informationConfidenceTypeId: form.informationConfidenceTypeId,
    approvalStatusCode: form.approvalStatusCode,
    relatedChangeImpactId: form.relatedChangeImpactId || null,
  };
}

/** Converts a saved OutcomeMetricDto into the NewMetricForm shape used by
 * both the manual "add" form and each row's inline edit form. */
function toFormFromMetric(metric: OutcomeMetricDto): NewMetricForm {
  return {
    categoryCode: metric.categoryCode,
    outcomeStatement: metric.outcomeStatement ?? '',
    metricName: metric.metricName ?? '',
    formula: metric.formula ?? '',
    unitOfMeasure: metric.unitOfMeasure ?? '',
    directionCode: metric.directionCode,
    baselineStatusTypeId: metric.baselineStatusTypeId,
    baselineTextValue: metric.baselineTextValue ?? '',
    targetTextValue: metric.targetTextValue ?? '',
    frequencyCode: metric.frequencyCode,
    measurementTiming: metric.measurementTiming ?? '',
    populationDescription: metric.populationDescription ?? '',
    adoptionDimensionCode: metric.adoptionDimensionCode ?? '',
    sourceRecordKey: metric.sourceRecordKey ?? '',
    dataOwnerPersonId: metric.dataOwnerPersonId ?? '',
    metricOwnerPersonId: metric.metricOwnerPersonId ?? '',
    validationOwnerPersonId: metric.validationOwnerPersonId ?? '',
    isGuardrail: metric.isGuardrail,
    guardrailMinValue: metric.guardrailMinValue ?? '',
    guardrailMaxValue: metric.guardrailMaxValue ?? '',
    informationConfidenceTypeId: metric.informationConfidenceTypeId,
    approvalStatusCode: metric.approvalStatusCode,
    relatedChangeImpactId: metric.relatedChangeScopeId ?? metric.relatedChangeImpactId ?? '',
  };
}

/** Inline edit form for one saved metric row. Each row owns a fully
 * independent local form state (initialized from the row's own data when
 * "Edit" is clicked) so editing one row can never bleed into or get
 * clobbered by editing another row, or by the separate "add new" form. */
function EditableMetricRow({
  metric,
  people,
  technologyOptions,
  targetBehaviors,
  linkOptions,
  onSave,
  onCancel,
  isSaving,
}: {
  metric: OutcomeMetricDto;
  people: TenantPersonDto[];
  technologyOptions: string[];
  targetBehaviors: TargetBehaviorDto[];
  linkOptions: MetricLinkOption[];
  onSave: (body: SaveOutcomeMetricRequest) => void;
  onCancel: () => void;
  isSaving: boolean;
}) {
  const { t } = useTranslation();
  const [form, setForm] = useState<NewMetricForm>(() => toFormFromMetric(metric));
  const canSubmit = form.outcomeStatement.trim() && form.metricName.trim() && form.formula.trim() && form.unitOfMeasure.trim() && form.dataOwnerPersonId;
  const missingFieldLabels: string[] = [];
  if (!form.metricName.trim()) missingFieldLabels.push(t('enterpriseEvolution.initiatives.wizard.metrics.saveMetricMissingMetricName'));
  if (!form.outcomeStatement.trim()) missingFieldLabels.push(t(`enterpriseEvolution.initiatives.wizard.metrics.saveMetricMissingOutcomeStatement${metric.categoryCode === 'ADOPTION' ? 'Adoption' : ''}`));
  if (!form.formula.trim()) missingFieldLabels.push(t('enterpriseEvolution.initiatives.wizard.metrics.saveMetricMissingFormula'));
  if (!form.unitOfMeasure.trim()) missingFieldLabels.push(t('enterpriseEvolution.initiatives.wizard.metrics.saveMetricMissingUnit'));
  if (!form.dataOwnerPersonId) missingFieldLabels.push(t('enterpriseEvolution.initiatives.wizard.metrics.saveMetricMissingDataOwner'));

  return (
    <li className="rounded-lg border border-indigo-400 bg-indigo-50 p-3 ring-2 ring-indigo-200 dark:border-indigo-500/60 dark:bg-indigo-500/10 dark:ring-indigo-500/20">
      <div className="space-y-3">
        <span className="rounded-full bg-indigo-100 px-2 py-0.5 text-[10px] font-semibold text-indigo-700 dark:bg-indigo-500/15 dark:text-indigo-300">
          {t('enterpriseEvolution.initiatives.wizard.metrics.editingMetricBadge')}
        </span>
        <MetricFieldsForm form={form} setForm={setForm} category={metric.categoryCode} people={people} technologyOptions={technologyOptions} targetBehaviors={targetBehaviors} linkOptions={linkOptions} />
        <div className="flex flex-col items-end gap-1">
          {!canSubmit && missingFieldLabels.length > 0 && (
            <p className="text-xs text-amber-600 dark:text-amber-400">
              {t('enterpriseEvolution.initiatives.wizard.metrics.saveMetricMissingFieldsPrefix')} {missingFieldLabels.join(', ')}
            </p>
          )}
          <div className="flex items-center gap-2">
            <button
              type="button"
              onClick={onCancel}
              className="flex items-center gap-1 rounded-full border border-slate-300 px-3 py-2 text-xs font-semibold text-slate-600 hover:bg-slate-100 dark:border-white/20 dark:text-white/70 dark:hover:bg-white/10"
            >
              <X className="h-3.5 w-3.5" />
              {t('enterpriseEvolution.initiatives.wizard.metrics.cancelEdit')}
            </button>
            <button
              type="button"
              onClick={() => onSave(buildSaveRequest(form))}
              disabled={!canSubmit || isSaving}
              className="flex items-center gap-1 rounded-full bg-indigo-600 px-3.5 py-2 text-xs font-semibold text-white hover:brightness-105 disabled:opacity-40"
            >
              <Pencil className="h-3.5 w-3.5" />
              {t('enterpriseEvolution.initiatives.wizard.metrics.updateMetric')}
            </button>
          </div>
        </div>
      </div>
    </li>
  );
}

/** Step 4 of the wizard: Success Metrics (cm.OutcomeMetric) â€” Business vs.
 * Adoption outcome metrics that define what success looks like for the
 * initiative, with unvalidated baselines/targets clearly labeled as such. */
export function SuccessMetricsStep({ initiativeId, tenantId }: SuccessMetricsStepProps) {
  const { t, i18n } = useTranslation();
  const queryClient = useQueryClient();
  const language = i18n.language?.startsWith('en') ? 'en' : 'es';

  const { user } = useAuth();
  const [businessForm, setBusinessForm] = useState<NewMetricForm>(() => ({ ...emptyForm('BUSINESS'), dataOwnerPersonId: user?.personId ?? '' }));
  const [adoptionForm, setAdoptionForm] = useState<NewMetricForm>(() => ({ ...emptyForm('ADOPTION'), dataOwnerPersonId: user?.personId ?? '' }));
  const [metricCandidates, setMetricCandidates] = useState<OutcomeMetricCandidateDto[]>([]);
  const [analyzeError, setAnalyzeError] = useState<string | null>(null);
  const [selectedChangeScopeId, setSelectedChangeScopeId] = useState('');
  const [justAddedCategory, setJustAddedCategory] = useState<OutcomeMetricCategoryCode | null>(null);
  // Which saved row (if any) currently has its own inline edit form open â€”
  // each row's edit form keeps fully independent local state (see
  // EditableMetricRow); this only tracks which row should render as "in edit
  // mode" so at most one row's inline form is open at a time.
  const [editingMetricId, setEditingMetricId] = useState<string | null>(null);
  const [expandedMetricIds, setExpandedMetricIds] = useState<Record<string, boolean>>({});
  const [justSavedMetricId, setJustSavedMetricId] = useState<string | null>(null);
  const businessSectionRef = useRef<HTMLElement | null>(null);
  const adoptionSectionRef = useRef<HTMLElement | null>(null);
  const rowRefs = useRef<Map<string, HTMLLIElement | null>>(new Map());


  const metricsQuery = useQuery({
    queryKey: ['outcome-metrics', initiativeId],
    queryFn: () => listOutcomeMetrics(initiativeId),
    enabled: Boolean(initiativeId),
  });

  const peopleQuery = useQuery({
    queryKey: ['tenant-people', tenantId],
    queryFn: () => getTenantPeople(tenantId!),
    enabled: Boolean(tenantId),
  });

  const technologyApplicationsQuery = useQuery({
    queryKey: ['technology-applications', tenantId],
    queryFn: () => getTechnologyApplications(tenantId!),
    enabled: Boolean(tenantId),
  });

  // Accepted behaviors from Scope & Behavior feed Adoption's "Target
  // behavior" selector so metrics stay grounded in a real, reviewed
  // behavior instead of a freeform "expected outcome" guess.
  const targetBehaviorsQuery = useQuery({
    queryKey: ['target-behaviors', initiativeId],
    queryFn: () => listTargetBehaviors(initiativeId),
    enabled: Boolean(initiativeId),
  });

  // Processes/Policies, Systems & Tools and Departments (ChangeScope rows)
  // feed the "what changed" pointer selector so a metric can be linked back
  // to the specific scope element it measures the success of. ChangeImpact
  // is retired from this UI; see buildMetricLinkOptions.
  const changeScopesQuery = useQuery({
    queryKey: ['change-scopes', initiativeId],
    queryFn: () => listChangeScopes(initiativeId),
    enabled: Boolean(initiativeId),
  });

  const people = peopleQuery.data ?? [];
  const technologyOptions = (technologyApplicationsQuery.data ?? []).map((a) => a.name);
  const targetBehaviors = targetBehaviorsQuery.data ?? [];
  const changeScopes = changeScopesQuery.data ?? [];
  const linkOptions = buildMetricLinkOptions(changeScopes, targetBehaviors);
  const personLabel = (personId: string | null) => people.find((p) => p.personId === personId)?.displayName ?? 'â€”';

  const createMutation = useMutation({
    mutationFn: (body: SaveOutcomeMetricRequest) => createOutcomeMetric(initiativeId, body),
    onSuccess: () => void queryClient.invalidateQueries({ queryKey: ['outcome-metrics', initiativeId] }),
  });

  const updateMutation = useMutation({
    mutationFn: ({ id, body }: { id: string; body: SaveOutcomeMetricRequest }) => updateOutcomeMetric(id, body),
    onSuccess: () => void queryClient.invalidateQueries({ queryKey: ['outcome-metrics', initiativeId] }),
  });

  const deleteMutation = useMutation({
    mutationFn: (id: string) => deleteOutcomeMetric(id),
    onSuccess: () => void queryClient.invalidateQueries({ queryKey: ['outcome-metrics', initiativeId] }),
  });

  const deleteAllMutation = useMutation({
    mutationFn: async (ids: string[]) => {
      await Promise.all(ids.map((id) => deleteOutcomeMetric(id)));
    },
    onSuccess: () => void queryClient.invalidateQueries({ queryKey: ['outcome-metrics', initiativeId] }),
  });

  const deleteAllMetrics = () => {
    const ids = (metricsQuery.data ?? [])
      .filter((metric) =>
        (metric.relatedChangeScopeId ?? metric.relatedChangeImpactId) === selectedChangeScopeId)
      .map((metric) => metric.outcomeMetricId);
    if (ids.length === 0) return;
    if (!window.confirm(t('enterpriseEvolution.initiatives.wizard.metrics.deleteAllConfirm'))) return;
    deleteAllMutation.mutate(ids);
  };

  const analyzeMetricsMutation = useMutation({
    mutationFn: (changeScopeId: string) => analyzeSuccessMetrics(initiativeId, language, changeScopeId),
    onSuccess: (result) => {
      setMetricCandidates(result.candidates);
      setAnalyzeError(null);
    },
    onError: (error: unknown) => {
      setAnalyzeError(error instanceof Error ? error.message : t('common.unexpectedError'));
    },
  });

  const askInsightsAgent = (changeScopeId: string) => {
    setAnalyzeError(null);
    analyzeMetricsMutation.mutate(changeScopeId);
  };

  const selectChange = (changeScopeId: string) => {
    setSelectedChangeScopeId(changeScopeId);
    setBusinessForm((form) => ({ ...form, relatedChangeImpactId: changeScopeId }));
    setAdoptionForm((form) => ({ ...form, relatedChangeImpactId: changeScopeId }));
    setMetricCandidates([]);
    setAnalyzeError(null);
  };

  const discardMetricCandidate = (index: number) => {
    setMetricCandidates((list) => list.filter((_, i) => i !== index));
  };

  // "Add" immediately persists the candidate (matching the Scope/Behavior
  // pattern), defaulting Data owner to the acting user so the required
  // DB-level NOT NULL FK is satisfied (this still applies to Adoption too â€”
  // making ownership truly optional needs a backend/schema change, which is
  // out of scope for this pass). The user can reassign the real
  // accountable owner afterwards via "Edit".
  const addMetricCandidate = (index: number) => {
    const candidate = metricCandidates[index];
    if (!candidate) return;
    const ownerPersonId = user?.personId ?? '';
    const body: SaveOutcomeMetricRequest = {
      categoryCode: candidate.categoryCode,
      outcomeStatement: candidate.outcomeStatement,
      metricName: candidate.metricName,
      formula: candidate.formula,
      unitOfMeasure: candidate.unitOfMeasure,
      directionCode: candidate.directionCode,
      baselineStatusTypeId: 2, // NEEDS_VALIDATION
      baselineTextValue: null,
      targetTextValue: null,
      frequencyCode: candidate.frequencyCode,
      measurementTiming: candidate.measurementTiming ?? null,
      populationDescription: candidate.populationDescription ?? null,
      adoptionDimensionCode: candidate.adoptionDimensionCode ?? null,
      sourceRecordKey: candidate.suggestedDataSource ?? null,
      dataOwnerPersonId: ownerPersonId,
      metricOwnerPersonId: null,
      validationOwnerPersonId: null,
      isGuardrail: candidate.isGuardrail,
      guardrailMinValue: null,
      guardrailMaxValue: null,
      informationConfidenceTypeId: 1, // PRELIMINARY
      approvalStatusCode: 'DRAFT',
      relatedChangeImpactId: candidate.sourceChangeImpactId ?? null,
    };

    createMutation.mutate(body, {
      onSuccess: (saved) => {
        discardMetricCandidate(index);
        // Give visible feedback that the candidate was saved below â€” scroll to
        // and highlight the new row in the saved list.
        setJustAddedCategory(candidate.categoryCode);
        setJustSavedMetricId(saved.outcomeMetricId);
        window.setTimeout(() => {
          rowRefs.current.get(saved.outcomeMetricId)?.scrollIntoView({ behavior: 'smooth', block: 'center' });
        }, 50);
        window.setTimeout(() => {
          setJustAddedCategory((current) => (current === candidate.categoryCode ? null : current));
          setJustSavedMetricId((current) => (current === saved.outcomeMetricId ? null : current));
        }, 1800);
      },
    });
  };

  // Opens a row's own inline edit form (EditableMetricRow owns its own local
  // state once mounted â€” this only tracks which single row is in edit mode).
  const startEditMetric = (metric: OutcomeMetricDto) => {
    setEditingMetricId(metric.outcomeMetricId);
  };

  const cancelEditMetric = () => {
    setEditingMetricId(null);
  };

  const saveEditedMetric = (id: string, body: SaveOutcomeMetricRequest) => {
    updateMutation.mutate(
      { id, body },
      {
        onSuccess: () => setEditingMetricId(null),
      },
    );
  };

  // The bottom form is dedicated solely to manually adding a brand-new
  // metric â€” it is never reused to edit an existing saved row (see
  // EditableMetricRow for that).
  const submitForm = (form: NewMetricForm, reset: (next: NewMetricForm) => void, category: OutcomeMetricCategoryCode) => {
    createMutation.mutate(buildSaveRequest(form));
    reset({ ...emptyForm(category), dataOwnerPersonId: user?.personId ?? '' });
  };

  const renderGroup = (category: OutcomeMetricCategoryCode) => {
    const isAdoption = category === 'ADOPTION';
    const form = isAdoption ? adoptionForm : businessForm;
    const setForm = isAdoption ? setAdoptionForm : setBusinessForm;
    const sectionRef = isAdoption ? adoptionSectionRef : businessSectionRef;
    const justAdded = justAddedCategory === category;
    const rows = (metricsQuery.data ?? []).filter(
      (m) =>
        m.categoryCode === category &&
        (m.relatedChangeScopeId ?? m.relatedChangeImpactId) === selectedChangeScopeId,
    );
    const canSubmit = form.outcomeStatement.trim() && form.metricName.trim() && form.formula.trim() && form.unitOfMeasure.trim() && form.dataOwnerPersonId;
    const missingFieldLabels: string[] = [];
    if (!form.metricName.trim()) missingFieldLabels.push(t('enterpriseEvolution.initiatives.wizard.metrics.saveMetricMissingMetricName'));
    if (!form.outcomeStatement.trim()) missingFieldLabels.push(t(`enterpriseEvolution.initiatives.wizard.metrics.saveMetricMissingOutcomeStatement${category === 'ADOPTION' ? 'Adoption' : ''}`));
    if (!form.formula.trim()) missingFieldLabels.push(t('enterpriseEvolution.initiatives.wizard.metrics.saveMetricMissingFormula'));
    if (!form.unitOfMeasure.trim()) missingFieldLabels.push(t('enterpriseEvolution.initiatives.wizard.metrics.saveMetricMissingUnit'));
    if (!form.dataOwnerPersonId) missingFieldLabels.push(t('enterpriseEvolution.initiatives.wizard.metrics.saveMetricMissingDataOwner'));

    return (
      <section
        ref={sectionRef}
        className={`space-y-4 rounded-2xl border bg-white p-6 transition-colors dark:bg-white/5 ${
          justAdded ? 'border-emerald-400 ring-2 ring-emerald-200 dark:border-emerald-500/60 dark:ring-emerald-500/20' : 'border-slate-200 dark:border-white/10'
        }`}
      >
        <div className="flex items-center gap-2">
          <div>
            <h3 className="text-sm font-semibold text-slate-900 dark:text-white">
              {t(`enterpriseEvolution.initiatives.wizard.metrics.category${isAdoption ? 'Adoption' : 'Business'}`)}
            </h3>
            <p className="mt-0.5 text-xs text-slate-500 dark:text-white/50">
              {t(`enterpriseEvolution.initiatives.wizard.metrics.${isAdoption ? 'adoptionHint' : 'businessHint'}`)}
            </p>
          </div>
          {justAdded && (
            <span className="rounded-full bg-emerald-100 px-2 py-0.5 text-[10px] font-semibold text-emerald-700 dark:bg-emerald-500/15 dark:text-emerald-300">
              {t('enterpriseEvolution.initiatives.wizard.metrics.candidateAddedBadge')}
            </span>
          )}
        </div>

        <ul className="space-y-1.5">
          {rows.length === 0 && (
            <li className="rounded-lg border border-dashed border-slate-200 px-3 py-2 text-xs text-slate-400 dark:border-white/10 dark:text-white/40">
              {t('enterpriseEvolution.initiatives.wizard.metrics.noMetricsYet')}
            </li>
          )}
          {rows.map((row) => {
            if (editingMetricId === row.outcomeMetricId) {
              return (
                <EditableMetricRow
                  key={row.outcomeMetricId}
                  metric={row}
                  people={people}
                  technologyOptions={technologyOptions}
                  targetBehaviors={targetBehaviors}
                  linkOptions={linkOptions}
                  isSaving={updateMutation.isPending}
                  onSave={(body) => saveEditedMetric(row.outcomeMetricId, body)}
                  onCancel={cancelEditMetric}
                />
              );
            }
            const baselineStatus = BASELINE_STATUS_OPTIONS.find((o) => o.id === row.baselineStatusTypeId);
            const confidence = CONFIDENCE_OPTIONS.find((o) => o.id === row.informationConfidenceTypeId);
            const justSaved = justSavedMetricId === row.outcomeMetricId;
            const isExpanded = expandedMetricIds[row.outcomeMetricId] ?? false;
            return (
              <li
                key={row.outcomeMetricId}
                ref={(el) => {
                  rowRefs.current.set(row.outcomeMetricId, el);
                }}
                className={`rounded-lg border px-3 py-2 text-sm text-slate-700 transition-colors dark:text-white/80 ${
                  justSaved
                    ? 'border-emerald-400 bg-emerald-50 ring-2 ring-emerald-200 dark:border-emerald-500/60 dark:bg-emerald-500/10 dark:ring-emerald-500/20'
                    : 'border-slate-200 bg-slate-50 dark:border-white/10 dark:bg-white/5'
                }`}
              >
                <div className="flex items-start justify-between gap-2">
                  <button
                    type="button"
                    onClick={() =>
                      setExpandedMetricIds((current) => ({
                        ...current,
                        [row.outcomeMetricId]: !isExpanded,
                      }))
                    }
                    aria-expanded={isExpanded}
                    className="flex min-w-0 flex-1 items-start gap-2 text-left"
                  >
                    {isExpanded ? (
                      <ChevronUp className="mt-0.5 h-3.5 w-3.5 shrink-0 text-slate-400" />
                    ) : (
                      <ChevronDown className="mt-0.5 h-3.5 w-3.5 shrink-0 text-slate-400" />
                    )}
                    <span className="min-w-0">
                      <span className="block font-medium">{row.metricName}</span>
                      <span className="block truncate text-xs text-slate-500 dark:text-white/50">{row.outcomeStatement}</span>
                    </span>
                  </button>
                  {!isExpanded && (
                    <span className="shrink-0 rounded-full bg-slate-100 px-2 py-0.5 text-[10px] font-semibold text-slate-500 dark:bg-white/10 dark:text-white/50">
                      {row.approvalStatusCode === 'APPROVED'
                        ? t('enterpriseEvolution.initiatives.wizard.metrics.approvalStatusApproved')
                        : t('enterpriseEvolution.initiatives.wizard.metrics.approvalStatusDraft')}
                    </span>
                  )}
                </div>
                {isExpanded && (
                  <div className="mt-2 flex items-start justify-between gap-2 border-t border-slate-200 pt-2 dark:border-white/10">
                  <div className="flex-1 space-y-1">
                    {row.relatedScopeStatement && (
                      <ImpactNarrative
                        beforeAndAfter={row.relatedScopeStatement}
                        impact={row.relatedImpactStatement}
                      />
                    )}
                    <p className="font-medium">{row.outcomeStatement}</p>
                    <p className="text-xs text-slate-500 dark:text-white/50">{row.metricName}</p>
                    <div className="flex flex-wrap gap-1.5 pt-0.5">
                      {isAdoption && (
                        <span
                          className={`rounded-full px-1.5 py-0.5 text-[10px] font-semibold ${
                            targetBehaviors.some((b) => b.behaviorStatement === row.outcomeStatement)
                              ? 'bg-emerald-100 text-emerald-700 dark:bg-emerald-500/15 dark:text-emerald-300'
                              : 'bg-amber-100 text-amber-700 dark:bg-amber-500/15 dark:text-amber-300'
                          }`}
                        >
                          {targetBehaviors.some((b) => b.behaviorStatement === row.outcomeStatement)
                            ? t('enterpriseEvolution.initiatives.wizard.metrics.targetBehaviorFromLabel')
                            : t('enterpriseEvolution.initiatives.wizard.metrics.targetBehaviorNeedsReview')}
                        </span>
                      )}
                      {row.isGuardrail && (
                        <span className="flex items-center gap-1 rounded bg-amber-100 px-1.5 py-0.5 text-[10px] font-semibold text-amber-700 dark:bg-amber-500/15 dark:text-amber-300">
                          <Shield className="h-3 w-3" />
                          {t('enterpriseEvolution.initiatives.wizard.metrics.guardrailBadge')}
                        </span>
                      )}
                      <span className="rounded bg-slate-200 px-1.5 py-0.5 text-[10px] font-semibold text-slate-600 dark:bg-white/10 dark:text-white/60">
                        {t('enterpriseEvolution.initiatives.wizard.metrics.baselineStatusLabel')}:{' '}
                        {baselineStatus ? t(`enterpriseEvolution.initiatives.wizard.metrics.${baselineStatus.labelKey}`) : row.baselineStatusTypeCode}
                        {row.baselineTextValue ? ` (${row.baselineTextValue})` : ''}
                      </span>
                      {row.targetTextValue && (
                        <span className="rounded bg-indigo-100 px-1.5 py-0.5 text-[10px] font-semibold text-indigo-700 dark:bg-indigo-500/15 dark:text-indigo-300">
                          {t('enterpriseEvolution.initiatives.wizard.metrics.targetValueLabel')}: {row.targetTextValue}
                        </span>
                      )}
                      <span className="rounded bg-slate-200 px-1.5 py-0.5 text-[10px] font-semibold text-slate-600 dark:bg-white/10 dark:text-white/60">
                        {confidence ? t(`enterpriseEvolution.initiatives.wizard.metrics.${confidence.labelKey}`) : row.informationConfidenceTypeCode}
                      </span>
                      <span
                        className={`rounded px-1.5 py-0.5 text-[10px] font-semibold ${
                          row.approvalStatusCode === 'APPROVED'
                            ? 'bg-emerald-100 text-emerald-700 dark:bg-emerald-500/15 dark:text-emerald-300'
                            : 'bg-slate-200 text-slate-600 dark:bg-white/10 dark:text-white/60'
                        }`}
                      >
                        {t(
                          `enterpriseEvolution.initiatives.wizard.metrics.approvalStatus${
                            row.approvalStatusCode.charAt(0) + row.approvalStatusCode.slice(1).toLowerCase()
                          }`,
                        )}
                      </span>
                      {row.measurementTiming && (
                        <span className="rounded bg-slate-200 px-1.5 py-0.5 text-[10px] text-slate-600 dark:bg-white/10 dark:text-white/60">
                          {row.measurementTiming}
                        </span>
                      )}
                      {row.populationDescription && (
                        <span className="rounded bg-slate-200 px-1.5 py-0.5 text-[10px] text-slate-600 dark:bg-white/10 dark:text-white/60">
                          {row.populationDescription}
                        </span>
                      )}
                      {row.adoptionDimensionCode && (
                        <span className="rounded bg-violet-100 px-1.5 py-0.5 text-[10px] font-semibold text-violet-700 dark:bg-violet-500/15 dark:text-violet-300">
                          {t(
                            `enterpriseEvolution.initiatives.wizard.metrics.adoptionDimension${
                              row.adoptionDimensionCode.charAt(0) + row.adoptionDimensionCode.slice(1).toLowerCase()
                            }`,
                          )}
                        </span>
                      )}
                      {row.isGuardrail && (row.guardrailMinValue || row.guardrailMaxValue) && (
                        <span className="rounded bg-amber-100 px-1.5 py-0.5 text-[10px] text-amber-700 dark:bg-amber-500/15 dark:text-amber-300">
                          {row.guardrailMinValue && `Min: ${row.guardrailMinValue}`}
                          {row.guardrailMinValue && row.guardrailMaxValue && ' Â· '}
                          {row.guardrailMaxValue && `Max: ${row.guardrailMaxValue}`}
                        </span>
                      )}
                      {isAdoption && row.sourceRecordKey && (
                        <span className="rounded bg-sky-100 px-1.5 py-0.5 text-[10px] text-sky-700 dark:bg-sky-500/15 dark:text-sky-300">
                          {t('enterpriseEvolution.initiatives.wizard.metrics.verificationSourceLabel')}: {row.sourceRecordKey}
                        </span>
                      )}
                      {isAdoption ? (
                        <span className="rounded bg-slate-200 px-1.5 py-0.5 text-[10px] text-slate-600 dark:bg-white/10 dark:text-white/60">
                          {t('enterpriseEvolution.initiatives.wizard.metrics.accountableLabel')}: {row.dataOwnerPersonId ? personLabel(row.dataOwnerPersonId) : t('enterpriseEvolution.initiatives.wizard.metrics.ownerPendingOption')}
                        </span>
                      ) : (
                        <>
                          <span className="rounded bg-slate-200 px-1.5 py-0.5 text-[10px] text-slate-600 dark:bg-white/10 dark:text-white/60">
                            {t('enterpriseEvolution.initiatives.wizard.metrics.ownerLabel')}: {row.metricOwnerPersonId ? personLabel(row.metricOwnerPersonId) : 'â€”'}
                          </span>
                          <span className="rounded bg-slate-200 px-1.5 py-0.5 text-[10px] text-slate-600 dark:bg-white/10 dark:text-white/60">
                            {t('enterpriseEvolution.initiatives.wizard.metrics.dataOwnerLabel')}: {personLabel(row.dataOwnerPersonId)}
                          </span>
                        </>
                      )}
                    </div>
                  </div>
                  <div className="flex shrink-0 items-center gap-1">
                    <button
                      type="button"
                      onClick={() => startEditMetric(row)}
                      className="rounded-full p-1 text-slate-400 hover:bg-indigo-100 hover:text-indigo-600 dark:text-white/40 dark:hover:bg-indigo-500/10 dark:hover:text-indigo-300"
                      title={t('enterpriseEvolution.initiatives.wizard.metrics.editMetric')}
                    >
                      <Pencil className="h-3.5 w-3.5" />
                    </button>
                    <button
                      type="button"
                      onClick={() => {
                        if (window.confirm(t('enterpriseEvolution.initiatives.wizard.metrics.confirmDelete'))) {
                          deleteMutation.mutate(row.outcomeMetricId);
                        }
                      }}
                      className="rounded-full p-1 text-slate-400 hover:bg-rose-100 hover:text-rose-600 dark:text-white/40 dark:hover:bg-rose-500/10 dark:hover:text-rose-300"
                    >
                      <Trash2 className="h-3.5 w-3.5" />
                    </button>
                  </div>
                </div>
                )}
              </li>
            );
          })}
        </ul>

        <div className="rounded-xl border-2 border-dashed border-sky-200 bg-sky-50/50 p-4 dark:border-sky-500/25 dark:bg-sky-500/5">
          <div className="mb-4 flex items-center gap-2 border-b border-sky-200 pb-3 dark:border-sky-500/20">
            <span className="flex h-7 w-7 items-center justify-center rounded-lg bg-sky-100 text-sky-700 dark:bg-sky-500/15 dark:text-sky-300">
              <Plus className="h-4 w-4" />
            </span>
            <div>
              <p className="text-sm font-semibold text-sky-800 dark:text-sky-200">
                {t('enterpriseEvolution.initiatives.wizard.metrics.addManualMetricLabel')}
              </p>
              <p className="text-[11px] text-sky-600 dark:text-sky-300/70">
                {t('enterpriseEvolution.initiatives.wizard.metrics.manualMetricHint')}
              </p>
            </div>
          </div>
          <MetricFieldsForm
            form={form}
            setForm={setForm}
            category={category}
            people={people}
            technologyOptions={technologyOptions}
            targetBehaviors={targetBehaviors}
            linkOptions={linkOptions}
            onAnalyzeLinkedChange={askInsightsAgent}
            isAnalyzingLinkedChange={analyzeMetricsMutation.isPending}
            hideLinkedChangeSelector
          />

          <div className="mt-4 flex flex-col items-end gap-1 border-t border-sky-200 pt-3 dark:border-sky-500/20">
            {!canSubmit && missingFieldLabels.length > 0 && (
              <p className="text-xs text-amber-600 dark:text-amber-400">
                {t('enterpriseEvolution.initiatives.wizard.metrics.saveMetricMissingFieldsPrefix')} {missingFieldLabels.join(', ')}
              </p>
            )}
            <button
              type="button"
              onClick={() => submitForm(form, setForm, category)}
              disabled={!canSubmit || createMutation.isPending}
              className="flex items-center gap-1 rounded-full bg-sky-600 px-3.5 py-2 text-xs font-semibold text-white hover:bg-sky-700 disabled:opacity-40"
            >
              <Plus className="h-3.5 w-3.5" />
              {t('enterpriseEvolution.initiatives.wizard.metrics.saveMetric')}
            </button>
          </div>
        </div>
      </section>
    );
  };

  return (
    <div className="space-y-6">
      <div className="flex items-center justify-between gap-2">
        <h2 className="text-base font-semibold text-slate-900 dark:text-white">
          {t('enterpriseEvolution.initiatives.wizard.metrics.listTitle')}
        </h2>
        <div className="flex items-center gap-2">
          {selectedChangeScopeId &&
            metricsQuery.data?.some(
              (metric) =>
                (metric.relatedChangeScopeId ?? metric.relatedChangeImpactId) === selectedChangeScopeId,
            ) && (
            <button
              type="button"
              onClick={deleteAllMetrics}
              disabled={deleteAllMutation.isPending}
              className="flex items-center gap-1 rounded-full border border-rose-300 bg-white px-3 py-1.5 text-xs font-semibold text-rose-600 hover:bg-rose-50 disabled:opacity-40 dark:border-rose-500/30 dark:bg-transparent dark:text-rose-300 dark:hover:bg-rose-500/10"
            >
              <Trash2 className="h-3.5 w-3.5" />
              {t('enterpriseEvolution.initiatives.wizard.metrics.deleteAllButton')}
            </button>
            )}
        </div>
      </div>

      <section className="space-y-3 rounded-2xl border border-indigo-200 bg-indigo-50/40 p-4 dark:border-indigo-500/20 dark:bg-indigo-500/5">
        <label className={labelClass}>{t('enterpriseEvolution.initiatives.wizard.metrics.linkedChangeLabel')}</label>
        <p className="text-[11px] italic text-slate-400 dark:text-white/40">
          {t('enterpriseEvolution.initiatives.wizard.metrics.linkedChangeQuestion')}
        </p>
        <select
          value={selectedChangeScopeId}
          onChange={(event) => selectChange(event.target.value)}
          disabled={analyzeMetricsMutation.isPending}
          className={selectClass}
        >
          <option value="">{t('enterpriseEvolution.initiatives.wizard.metrics.linkedChangeSelect')}</option>
          {linkOptions.map((option) => (
            <option key={option.id} value={option.id}>{option.label}</option>
          ))}
        </select>
        {selectedChangeScopeId && (() => {
          const selected = linkOptions.find((option) => option.id === selectedChangeScopeId);
          if (!selected) return null;
          return (
            <>
              {selected.impactStatement && (
                <ImpactStatementBlock
                  label={t('enterpriseEvolution.initiatives.wizard.metrics.linkedChangeImpactLabel')}
                  text={selected.impactStatement}
                />
              )}
              <button
                type="button"
                onClick={() => askInsightsAgent(selectedChangeScopeId)}
                disabled={analyzeMetricsMutation.isPending}
                className="inline-flex items-center gap-1 rounded-full bg-violet-600 px-3 py-1.5 text-[11px] font-semibold text-white hover:brightness-105 disabled:cursor-wait disabled:opacity-50"
              >
                <Sparkles className="h-3 w-3" />
                {analyzeMetricsMutation.isPending
                  ? t('enterpriseEvolution.initiatives.wizard.scope.assisting')
                  : t('enterpriseEvolution.initiatives.wizard.metrics.askInsightsForChangeButton')}
              </button>
            </>
          );
        })()}
      </section>

      {(metricCandidates.length > 0 || analyzeError) && (
        <section className="space-y-2 rounded-2xl border border-violet-200 bg-violet-50/50 p-4 dark:border-violet-500/20 dark:bg-violet-500/5">
          {analyzeError && <p className="text-xs text-rose-600 dark:text-rose-300">{analyzeError}</p>}
          {metricCandidates.length > 0 && (
            <ul className="space-y-1.5">
              {metricCandidates.map((candidate, index) => (
                <li
                  key={`${candidate.metricName}-${index}`}
                  className="rounded-lg border border-violet-200 bg-white px-3 py-2 text-xs text-slate-700 dark:border-violet-500/20 dark:bg-white/5 dark:text-white/80"
                >
                  <div className="flex flex-wrap items-center gap-1.5">
                    <span className="rounded bg-slate-200 px-1.5 py-0.5 text-[10px] font-semibold text-slate-600 dark:bg-white/10 dark:text-white/60">
                      {t(`enterpriseEvolution.initiatives.wizard.metrics.category${candidate.categoryCode === 'ADOPTION' ? 'Adoption' : 'Business'}`)}
                    </span>
                    {candidate.isGuardrail && (
                      <span className="flex items-center gap-1 rounded bg-amber-100 px-1.5 py-0.5 text-[10px] font-semibold text-amber-700 dark:bg-amber-500/15 dark:text-amber-300">
                        <Shield className="h-3 w-3" />
                        {t('enterpriseEvolution.initiatives.wizard.metrics.guardrailBadge')}
                      </span>
                    )}
                  </div>
                  <p className="mt-1 font-medium">{candidate.metricName}</p>
                  <p className="text-slate-500 dark:text-white/50">{candidate.outcomeStatement}</p>
                  {candidate.sourceChangeImpactId && (
                    <p className="mt-1 flex items-start gap-1 text-[11px] text-indigo-600 dark:text-indigo-300">
                      <Link2 className="mt-0.5 h-3 w-3 flex-shrink-0" />
                      <span>
                        {t('enterpriseEvolution.initiatives.wizard.metrics.linkedChangeBadge')}:{' '}
                        {linkOptions.find((o) => o.id === candidate.sourceChangeImpactId)?.label ??
                          candidate.sourceChangeImpactId}
                      </span>
                    </p>
                  )}
                  <details className="mt-1">
                    <summary className="cursor-pointer text-[10px] text-slate-400 hover:text-slate-600 dark:text-white/40 dark:hover:text-white/60">
                      {t('enterpriseEvolution.initiatives.wizard.metrics.whyThisMetric')}
                    </summary>
                    <p className="mt-1 text-[10px] text-slate-400 dark:text-white/40">{candidate.reasoningStatement}</p>
                  </details>
                  <div className="mt-1.5 flex justify-end gap-1.5">
                    <button
                      type="button"
                      onClick={() => discardMetricCandidate(index)}
                      className="rounded-full px-2 py-0.5 text-[10px] font-semibold text-slate-500 hover:bg-slate-100 dark:text-white/50 dark:hover:bg-white/10"
                    >
                      {t('enterpriseEvolution.initiatives.wizard.scope.discard')}
                    </button>
                    <button
                      type="button"
                      onClick={() => addMetricCandidate(index)}
                      className="rounded-full bg-indigo-600 px-2.5 py-0.5 text-[10px] font-semibold text-white hover:brightness-105"
                    >
                      {t('common.add')}
                    </button>
                  </div>
                </li>
              ))}
            </ul>
          )}
        </section>
      )}

      {selectedChangeScopeId ? (
        <>
          {renderGroup('BUSINESS')}
          {renderGroup('ADOPTION')}
        </>
      ) : (
        <p className="rounded-xl border border-dashed border-slate-200 bg-slate-50 p-4 text-center text-xs text-slate-400 dark:border-white/10 dark:bg-white/5 dark:text-white/40">
          {t('enterpriseEvolution.initiatives.wizard.metrics.selectLinkedChangeFirst')}
        </p>
      )}
    </div>
  );
}
