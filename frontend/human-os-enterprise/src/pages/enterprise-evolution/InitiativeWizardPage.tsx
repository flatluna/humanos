import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { useQuery } from '@tanstack/react-query';
import { useNavigate, useParams } from 'react-router';
import { ArrowLeft, Check, Download, FileDown, FileText, GitBranch, Lock, Palette, ScanSearch, Sparkles } from 'lucide-react';
import { clsx } from 'clsx';
import { InitiativeChangeStep } from './TransformationInitiativeDetailPage';
import { NarrativeStep } from './NarrativeStep';
import { ScopeBehaviorStep } from './ScopeBehaviorStep';
import { MeasurementEvidencePlanStep } from './MeasurementEvidencePlanStep';
import { ReviewDecisionStep } from './ReviewDecisionStep';
import { getTransformationInitiativeById, type TransformationInitiativeDto } from '@/api/transformationInitiativesApi';
import { downloadEnterpriseEvolutionJourneyPdf } from '@/api/changeScopeBehaviorApi';

interface WizardStep {
  id: string;
  icon: typeof GitBranch;
  phase: 'initiate' | 'design' | 'deploy';
  agentName?: string;
}

const STEPS: WizardStep[] = [
  { id: 'change', icon: GitBranch, phase: 'initiate' },
  { id: 'narrative', icon: FileText, phase: 'initiate', agentName: 'Narrative Architect' },
  { id: 'scopeAndMetrics', icon: ScanSearch, phase: 'design', agentName: 'Process & Role Impact Agents' },
  { id: 'evidence', icon: Sparkles, phase: 'design', agentName: 'Assessment & Evidence Agent' },
  { id: 'decision', icon: Check, phase: 'deploy', agentName: 'Governance Agent' },
  { id: 'evidenceCollection', icon: Sparkles, phase: 'deploy', agentName: 'Assessment & Evidence Agent' },
];

const PHASE_STYLES: Record<WizardStep['phase'], string> = {
  initiate: 'bg-indigo-100 text-indigo-700 dark:bg-indigo-500/15 dark:text-indigo-300',
  design: 'bg-violet-100 text-violet-700 dark:bg-violet-500/15 dark:text-violet-300',
  deploy: 'bg-amber-100 text-amber-700 dark:bg-amber-500/15 dark:text-amber-300',
};

export function InitiativeWizardPage() {
  const { t } = useTranslation();
  const navigate = useNavigate();
  const params = useParams<{ initiativeId?: string }>();

  const [initiativeId, setInitiativeId] = useState<string | undefined>(params.initiativeId);
  const [initiative, setInitiative] = useState<TransformationInitiativeDto | undefined>(undefined);
  const [activeStepId, setActiveStepId] = useState<string>('change');
  const [isPdfPending, setIsPdfPending] = useState(false);
  const [pdfError, setPdfError] = useState<string | null>(null);

  const initiativeQuery = useQuery({
    queryKey: ['transformation-initiative', initiativeId],
    queryFn: () => getTransformationInitiativeById(initiativeId!),
    enabled: Boolean(initiativeId) && !initiative,
  });

  const displayInitiative = initiative ?? initiativeQuery.data;
  const activeIndex = STEPS.findIndex((s) => s.id === activeStepId);
  const hasInitiative = Boolean(initiativeId);

  const handleChangeSaved = (saved: TransformationInitiativeDto, isFirstSave: boolean) => {
    setInitiative(saved);
    setInitiativeId(saved.initiativeId);
    if (isFirstSave) {
      navigate(`/enterprise-evolution/initiatives/${saved.initiativeId}/wizard`, { replace: true });
    }
  };

  return (
    <div className="mx-auto max-w-6xl space-y-6">
      <div>
        <button
          type="button"
          onClick={() =>
            navigate(
              initiativeId
                ? `/enterprise-evolution/initiatives/${initiativeId}`
                : '/enterprise-evolution/initiatives',
            )
          }
          className="inline-flex items-center gap-1.5 text-xs font-medium text-slate-400 hover:text-slate-600 dark:text-white/40 dark:hover:text-white/70"
        >
          <ArrowLeft className="h-3.5 w-3.5" />
          {initiativeId ? 'Initiative workspace' : t('enterpriseEvolution.initiatives.backToList')}
        </button>
        <div className="mt-3 flex flex-wrap items-start justify-between gap-4">
          <div>
            <h1 className="text-2xl font-semibold text-slate-900 dark:text-white">
              {displayInitiative ? displayInitiative.initiativeName : t('enterpriseEvolution.initiatives.formTitleNew')}
            </h1>
            <p className="mt-1 text-sm text-slate-500 dark:text-white/50">
              {t('enterpriseEvolution.initiatives.wizardSubtitle')}
            </p>
            {displayInitiative && (
              <div className="mt-2 flex flex-wrap items-center gap-2">
                <span className="rounded-full bg-slate-100 px-2.5 py-1 text-[10px] font-semibold text-slate-600 dark:bg-white/10 dark:text-white/60">
                  {displayInitiative.initiativeNumber}
                </span>
                <span className="rounded-full bg-indigo-100 px-2.5 py-1 text-[10px] font-semibold text-indigo-700 dark:bg-indigo-500/15 dark:text-indigo-300">
                  {displayInitiative.statusName}
                </span>
                <span className="rounded-full bg-violet-100 px-2.5 py-1 text-[10px] font-semibold text-violet-700 dark:bg-violet-500/15 dark:text-violet-300">
                  {displayInitiative.lifecycleStageName}
                </span>
              </div>
            )}
          </div>
          {initiativeId && (
            <div className="relative min-w-[310px] overflow-hidden rounded-2xl border border-fuchsia-200 bg-gradient-to-br from-indigo-50 via-fuchsia-50 to-amber-50 p-4 shadow-sm dark:border-fuchsia-400/20 dark:from-indigo-500/10 dark:via-fuchsia-500/10 dark:to-amber-500/10">
              <div className="pointer-events-none absolute -right-6 -top-8 h-24 w-24 rounded-full bg-fuchsia-300/20 blur-xl dark:bg-fuchsia-400/10" />
              <div className="relative flex items-center gap-3">
                <div className="flex h-11 w-11 shrink-0 items-center justify-center rounded-2xl bg-gradient-to-br from-indigo-600 to-fuchsia-500 text-white shadow-md shadow-fuchsia-500/20">
                  <FileDown className="h-5 w-5" />
                </div>
                <div className="min-w-0 flex-1">
                  <div className="flex items-center gap-1.5 text-sm font-semibold text-slate-900 dark:text-white">
                    Journey PDF
                    <Palette className="h-3.5 w-3.5 text-fuchsia-500" />
                  </div>
                  <p className="mt-0.5 text-xs text-slate-500 dark:text-white/45">
                    All saved steps, colorful index and executive layout.
                  </p>
                </div>
                <button
                  type="button"
                  disabled={isPdfPending}
                  onClick={async () => {
                    setIsPdfPending(true);
                    setPdfError(null);
                    try {
                      await downloadEnterpriseEvolutionJourneyPdf(initiativeId);
                    } catch (error) {
                      setPdfError(error instanceof Error ? error.message : 'The journey PDF could not be generated.');
                    } finally {
                      setIsPdfPending(false);
                    }
                  }}
                  className="inline-flex shrink-0 items-center gap-1.5 rounded-xl bg-slate-900 px-3 py-2 text-xs font-semibold text-white shadow-sm transition hover:bg-indigo-700 disabled:cursor-wait disabled:opacity-60 dark:bg-white dark:text-slate-900 dark:hover:bg-indigo-100"
                >
                  <Download className="h-3.5 w-3.5" />
                  {isPdfPending ? 'Creating…' : 'Download'}
                </button>
              </div>
            </div>
          )}
        </div>
        {pdfError && (
          <div className="mt-3 rounded-xl bg-rose-50 px-4 py-2 text-sm text-rose-700 dark:bg-rose-500/10 dark:text-rose-200">
            {pdfError}
          </div>
        )}
      </div>

      <div className="grid grid-cols-1 gap-6 lg:grid-cols-[260px_1fr]">
        <nav className="space-y-1.5">
          {STEPS.filter((step) => step.id !== 'evidence' && step.id !== 'evidenceCollection').map((step, index) => {
            const Icon = step.icon;
            const isActive = step.id === activeStepId;
            const isBuilt = index <= 5;
            const isUnlocked = (index === 0 || hasInitiative) && isBuilt;
            const isDone = index === 0 && hasInitiative;
            const isDisabled = !isUnlocked;

            return (
              <button
                key={step.id}
                type="button"
                disabled={isDisabled}
                onClick={() => isUnlocked && setActiveStepId(step.id)}
                title={!isBuilt ? t('enterpriseEvolution.initiatives.wizard.comingSoon') : undefined}
                className={clsx(
                  'flex w-full items-start gap-3 rounded-2xl border px-3.5 py-3 text-left transition',
                  isActive
                    ? 'border-indigo-300 bg-indigo-50/70 dark:border-indigo-400/30 dark:bg-indigo-500/10'
                    : 'border-transparent hover:bg-slate-50 dark:hover:bg-white/5',
                  isDisabled ? 'cursor-not-allowed opacity-50' : 'cursor-pointer',
                )}
              >
                <span
                  className={clsx(
                    'mt-0.5 flex h-8 w-8 shrink-0 items-center justify-center rounded-xl',
                    isDone
                      ? 'bg-emerald-100 text-emerald-600 dark:bg-emerald-500/15 dark:text-emerald-300'
                      : isActive
                        ? 'bg-indigo-600 text-white'
                        : 'bg-slate-100 text-slate-400 dark:bg-white/10 dark:text-white/40',
                  )}
                >
                  {isDone ? <Check className="h-4 w-4" /> : isDisabled ? <Lock className="h-3.5 w-3.5" /> : <Icon className="h-4 w-4" />}
                </span>
                <span className="min-w-0 flex-1">
                  <span className="flex items-center gap-1.5">
                    <span className="text-sm font-medium text-slate-900 dark:text-white">
                      {index + 1}. {t(`enterpriseEvolution.initiatives.wizard.steps.${step.id}.title`)}
                    </span>
                  </span>
                  <span className={clsx('mt-1 inline-block rounded-md px-1.5 py-0.5 text-[10px] font-semibold uppercase tracking-wide', PHASE_STYLES[step.phase])}>
                    {t(`enterpriseEvolution.initiatives.wizard.phases.${step.phase}`)}
                  </span>
                  <p className="mt-1 text-[11px] leading-snug text-slate-400 dark:text-white/40">
                    {t(`enterpriseEvolution.initiatives.wizard.steps.${step.id}.description`)}
                  </p>
                  {step.agentName && (
                    <span className="mt-1 inline-flex items-center gap-1 text-[10px] font-medium text-fuchsia-600 dark:text-fuchsia-300">
                      <Sparkles className="h-3 w-3" />
                      {step.agentName}
                    </span>
                  )}
                </span>
              </button>
            );
          })}
        </nav>

        <div className="min-w-0">
          {activeStepId === 'change' && <InitiativeChangeStep initiativeId={initiativeId} onSaved={handleChangeSaved} />}

          {activeStepId === 'narrative' && initiativeId && <NarrativeStep initiativeId={initiativeId} />}

          {activeStepId === 'scopeAndMetrics' && initiativeId && (
            <ScopeBehaviorStep initiativeId={initiativeId} tenantId={displayInitiative?.tenantId} />
          )}

          {activeStepId === 'evidence' && initiativeId && (
            <MeasurementEvidencePlanStep initiativeId={initiativeId} />
          )}

          {activeStepId === 'decision' && initiativeId && (
            <ReviewDecisionStep
              initiativeId={initiativeId}
              tenantId={displayInitiative?.tenantId}
              onNavigate={(step) =>
                setActiveStepId(step === 'scope' || step === 'metrics' || step === 'evidence'
                  ? 'scopeAndMetrics'
                  : step)
              }
            />
          )}

          {activeIndex > 5 && (
            <div className="flex min-h-[320px] flex-col items-center justify-center rounded-3xl border border-dashed border-slate-200 bg-slate-50/60 p-10 text-center dark:border-white/10 dark:bg-white/[0.02]">
              <span className="flex h-12 w-12 items-center justify-center rounded-2xl bg-fuchsia-100 text-fuchsia-600 dark:bg-fuchsia-500/15 dark:text-fuchsia-300">
                <Sparkles className="h-6 w-6" />
              </span>
              <h3 className="mt-4 text-sm font-semibold text-slate-900 dark:text-white">
                {t('enterpriseEvolution.initiatives.wizard.comingSoonTitle')}
              </h3>
              <p className="mx-auto mt-2 max-w-sm text-xs text-slate-500 dark:text-white/50">
                {t('enterpriseEvolution.initiatives.wizard.comingSoonDescription', {
                  agent: STEPS[activeIndex]?.agentName,
                })}
              </p>
            </div>
          )}
        </div>
      </div>
    </div>
  );
}
