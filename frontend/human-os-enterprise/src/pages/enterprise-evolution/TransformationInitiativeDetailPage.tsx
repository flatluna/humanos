import { useEffect, useState, type FormEvent } from 'react';
import { useTranslation } from 'react-i18next';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { GitBranch } from 'lucide-react';
import { useAuth } from '@/auth/AuthContext';
import { getDepartments, getTenantPeople } from '@/api/orgStructureApi';
import {
  createTransformationInitiative,
  getTransformationInitiativeById,
  updateTransformationInitiative,
  type SaveTransformationInitiativeRequest,
  type TransformationInitiativeDto,
} from '@/api/transformationInitiativesApi';

const inputClass =
  'mt-1 w-full rounded-lg border border-slate-200 bg-white px-3 py-2 text-sm text-slate-900 outline-none focus:border-brand-500 dark:border-white/10 dark:bg-white/5 dark:text-white';
const labelClass = 'block text-xs font-medium text-slate-500 dark:text-white/50';

const PRIORITY_OPTIONS = [
  { typeId: 1, code: 'LOW' },
  { typeId: 2, code: 'MEDIUM' },
  { typeId: 3, code: 'HIGH' },
  { typeId: 4, code: 'CRITICAL' },
];

interface InitiativeChangeStepProps {
  initiativeId?: string;
  onSaved?: (initiative: TransformationInitiativeDto, isFirstSave: boolean) => void;
}

/** Step 1 of the Transformation Initiative wizard: the "Change" record itself (cm.TransformationInitiative). */
export function InitiativeChangeStep({ initiativeId, onSaved }: InitiativeChangeStepProps) {
  const { t } = useTranslation();
  const { user } = useAuth();
  const tenantId = user!.tenantId;
  const queryClient = useQueryClient();

  const [initiativeName, setInitiativeName] = useState('');
  const [summary, setSummary] = useState('');
  const [priorityTypeId, setPriorityTypeId] = useState<number | ''>('');
  const [sponsorPersonId, setSponsorPersonId] = useState('');
  const [transformationLeadPersonId, setTransformationLeadPersonId] = useState('');
  const [requestingDepartmentId, setRequestingDepartmentId] = useState('');
  const [proposedStartDate, setProposedStartDate] = useState('');
  const [targetEffectiveDate, setTargetEffectiveDate] = useState('');
  const [benefitRealizationDate, setBenefitRealizationDate] = useState('');
  const [errorMessage, setErrorMessage] = useState<string | null>(null);

  const initiativeQuery = useQuery({
    queryKey: ['transformation-initiative', initiativeId],
    queryFn: () => getTransformationInitiativeById(initiativeId!),
    enabled: Boolean(initiativeId),
  });

  const peopleQuery = useQuery({
    queryKey: ['tenant-people', tenantId],
    queryFn: () => getTenantPeople(tenantId),
  });

  const departmentsQuery = useQuery({
    queryKey: ['departments', tenantId],
    queryFn: () => getDepartments(tenantId),
  });

  useEffect(() => {
    const initiative = initiativeQuery.data;
    if (initiative) {
      setInitiativeName(initiative.initiativeName);
      setSummary(initiative.summary ?? '');
      setPriorityTypeId(initiative.priorityTypeId ?? '');
      setSponsorPersonId(initiative.sponsorPersonId ?? '');
      setTransformationLeadPersonId(initiative.transformationLeadPersonId ?? '');
      setRequestingDepartmentId(initiative.requestingDepartmentId ?? '');
      setProposedStartDate(initiative.proposedStartDate ?? '');
      setTargetEffectiveDate(initiative.targetEffectiveDate ?? '');
      setBenefitRealizationDate(initiative.benefitRealizationDate ?? '');
    }
  }, [initiativeQuery.data]);

  const saveMutation = useMutation({
    mutationFn: (body: SaveTransformationInitiativeRequest) =>
      initiativeId ? updateTransformationInitiative(initiativeId, body) : createTransformationInitiative(tenantId, body),
    onSuccess: (saved) => {
      void queryClient.invalidateQueries({ queryKey: ['transformation-initiatives', tenantId] });
      if (!initiativeId) {
        onSaved?.(saved, true);
      } else {
        void queryClient.invalidateQueries({ queryKey: ['transformation-initiative', initiativeId] });
        onSaved?.(saved, false);
      }
    },
    onError: (error: unknown) => {
      setErrorMessage(error instanceof Error ? error.message : t('common.unexpectedError'));
    },
  });

  const handleSubmit = (e: FormEvent) => {
    e.preventDefault();
    setErrorMessage(null);

    if (initiativeName.trim().length < 5) {
      setErrorMessage(t('enterpriseEvolution.initiatives.nameRequired'));
      return;
    }

    if (
      proposedStartDate &&
      targetEffectiveDate &&
      proposedStartDate > targetEffectiveDate
    ) {
      setErrorMessage(t('enterpriseEvolution.initiatives.dateOrderError'));
      return;
    }
    if (
      targetEffectiveDate &&
      benefitRealizationDate &&
      targetEffectiveDate > benefitRealizationDate
    ) {
      setErrorMessage(t('enterpriseEvolution.initiatives.dateOrderError'));
      return;
    }

    saveMutation.mutate({
      initiativeName: initiativeName.trim(),
      summary: summary.trim() || null,
      priorityTypeId: priorityTypeId === '' ? null : priorityTypeId,
      sponsorPersonId: sponsorPersonId || null,
      transformationLeadPersonId: transformationLeadPersonId || null,
      requestingDepartmentId: requestingDepartmentId || null,
      proposedStartDate: proposedStartDate || null,
      targetEffectiveDate: targetEffectiveDate || null,
      benefitRealizationDate: benefitRealizationDate || null,
    });
  };

  const people = peopleQuery.data ?? [];
  const departments = departmentsQuery.data ?? [];
  const initiative = initiativeQuery.data;

  return (
    <div className="space-y-6">
      <form onSubmit={handleSubmit} className="space-y-6">
        <section className="space-y-4 rounded-2xl border border-slate-200 bg-white p-6 dark:border-white/10 dark:bg-white/5">
          <div className="flex items-center gap-2 border-b border-slate-100 pb-3 dark:border-white/5">
            <span className="flex h-7 w-7 items-center justify-center rounded-lg bg-indigo-100 text-indigo-600 dark:bg-indigo-500/15 dark:text-indigo-300">
              <GitBranch className="h-4 w-4" />
            </span>
            <h2 className="text-sm font-semibold text-slate-900 dark:text-white">
              {t('enterpriseEvolution.initiatives.infoTitle')}
            </h2>
          </div>

          {initiative && (
            <div className="grid grid-cols-1 gap-4 sm:grid-cols-3">
              <div>
                <label className={labelClass}>{t('enterpriseEvolution.initiatives.initiativeNumberLabel')}</label>
                <input type="text" disabled value={initiative.initiativeNumber} className={inputClass} />
              </div>
              <div>
                <label className={labelClass}>{t('enterpriseEvolution.initiatives.statusLabel')}</label>
                <input
                  type="text"
                  disabled
                  value={t(`enterpriseEvolution.initiatives.status.${initiative.statusCode}` as const)}
                  className={inputClass}
                />
              </div>
              <div>
                <label className={labelClass}>{t('enterpriseEvolution.initiatives.lifecycleStageLabel')}</label>
                <input type="text" disabled value={initiative.lifecycleStageName} className={inputClass} />
              </div>
            </div>
          )}

          <div>
            <label className={labelClass}>{t('enterpriseEvolution.initiatives.nameLabel')} *</label>
            <input
              type="text"
              required
              value={initiativeName}
              onChange={(e) => setInitiativeName(e.target.value)}
              placeholder={t('enterpriseEvolution.initiatives.namePlaceholder')}
              className={inputClass}
            />
          </div>

          <div>
            <label className={labelClass}>{t('enterpriseEvolution.initiatives.summaryLabel')}</label>
            <textarea
              rows={3}
              value={summary}
              onChange={(e) => setSummary(e.target.value)}
              placeholder={t('enterpriseEvolution.initiatives.summaryPlaceholder')}
              className={inputClass}
            />
          </div>

          <div>
            <label className={labelClass}>{t('enterpriseEvolution.initiatives.priorityLabel')}</label>
            <select
              value={priorityTypeId}
              onChange={(e) => setPriorityTypeId(e.target.value === '' ? '' : Number(e.target.value))}
              className={inputClass}
            >
              <option value="">{t('enterpriseEvolution.initiatives.priority.none')}</option>
              {PRIORITY_OPTIONS.map((p) => (
                <option key={p.typeId} value={p.typeId}>
                  {t(`enterpriseEvolution.initiatives.priority.${p.code}` as const)}
                </option>
              ))}
            </select>
          </div>

          <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
            <div>
              <label className={labelClass}>{t('enterpriseEvolution.initiatives.sponsorLabel')}</label>
              <select value={sponsorPersonId} onChange={(e) => setSponsorPersonId(e.target.value)} className={inputClass}>
                <option value="">{t('enterpriseEvolution.initiatives.personPlaceholder')}</option>
                {people.map((p) => (
                  <option key={p.personId} value={p.personId}>
                    {p.displayName ?? p.email}
                  </option>
                ))}
              </select>
            </div>
            <div>
              <label className={labelClass}>{t('enterpriseEvolution.initiatives.transformationLeadLabel')}</label>
              <select
                value={transformationLeadPersonId}
                onChange={(e) => setTransformationLeadPersonId(e.target.value)}
                className={inputClass}
              >
                <option value="">{t('enterpriseEvolution.initiatives.personPlaceholder')}</option>
                {people.map((p) => (
                  <option key={p.personId} value={p.personId}>
                    {p.displayName ?? p.email}
                  </option>
                ))}
              </select>
            </div>
          </div>

          <div>
            <label className={labelClass}>{t('enterpriseEvolution.initiatives.requestingDepartmentLabel')}</label>
            <select
              value={requestingDepartmentId}
              onChange={(e) => setRequestingDepartmentId(e.target.value)}
              className={inputClass}
            >
              <option value="">{t('enterpriseEvolution.initiatives.departmentPlaceholder')}</option>
              {departments.map((d) => (
                <option key={d.departmentId} value={d.departmentId}>
                  {d.name}
                </option>
              ))}
            </select>
          </div>

          <div className="grid grid-cols-1 gap-4 sm:grid-cols-3">
            <div>
              <label className={labelClass}>{t('enterpriseEvolution.initiatives.proposedStartDateLabel')}</label>
              <input
                type="date"
                value={proposedStartDate}
                onChange={(e) => setProposedStartDate(e.target.value)}
                className={inputClass}
              />
            </div>
            <div>
              <label className={labelClass}>{t('enterpriseEvolution.initiatives.targetEffectiveDateLabel')}</label>
              <input
                type="date"
                value={targetEffectiveDate}
                onChange={(e) => setTargetEffectiveDate(e.target.value)}
                className={inputClass}
              />
            </div>
            <div>
              <label className={labelClass}>{t('enterpriseEvolution.initiatives.benefitRealizationDateLabel')}</label>
              <input
                type="date"
                value={benefitRealizationDate}
                onChange={(e) => setBenefitRealizationDate(e.target.value)}
                className={inputClass}
              />
            </div>
          </div>
        </section>

        {errorMessage && (
          <div className="rounded-xl border border-rose-200 bg-rose-50 p-3 text-xs text-rose-700 dark:border-rose-500/20 dark:bg-rose-500/10 dark:text-rose-300">
            {errorMessage}
          </div>
        )}

        <div className="flex justify-end gap-2">
          <button
            type="submit"
            disabled={saveMutation.isPending}
            className="rounded-full bg-gradient-to-r from-indigo-600 to-violet-500 px-5 py-2 text-xs font-semibold text-white shadow-md shadow-indigo-500/20 hover:brightness-105 disabled:opacity-50"
          >
            {saveMutation.isPending ? t('common.saving') : t('common.save')}
          </button>
        </div>
      </form>
    </div>
  );
}
