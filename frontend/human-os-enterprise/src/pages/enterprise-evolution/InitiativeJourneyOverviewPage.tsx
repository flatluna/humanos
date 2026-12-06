import { useTranslation } from 'react-i18next';
import { useQuery } from '@tanstack/react-query';
import { useNavigate, useParams } from 'react-router';
import { ArrowLeft, ArrowRight, BarChart3, Brain, BriefcaseBusiness, GitBranch, Layers3, MessageSquare, Network, Palette, Sparkles } from 'lucide-react';
import { getTransformationInitiativeById } from '@/api/transformationInitiativesApi';
import { getChangeDecisionReview } from '@/api/changeScopeBehaviorApi';

export function InitiativeJourneyOverviewPage() {
  const { t } = useTranslation();
  const navigate = useNavigate();
  const { initiativeId } = useParams<{ initiativeId: string }>();
  const query = useQuery({
    queryKey: ['transformation-initiative', initiativeId],
    queryFn: () => getTransformationInitiativeById(initiativeId!),
    enabled: Boolean(initiativeId),
  });
  const reviewQuery = useQuery({
    queryKey: ['change-decision-review', initiativeId],
    queryFn: () => getChangeDecisionReview(initiativeId!),
    enabled: Boolean(initiativeId),
  });

  const changeReview = reviewQuery.data;
  const recordedDecision = changeReview?.decisions[0]?.decisionTypeCode;
  const changeStatus = recordedDecision === 'APPROVE' || recordedDecision === 'CONDITIONALLY_APPROVE'
    ? recordedDecision === 'APPROVE' ? 'Approved' : 'Approved with conditions'
    : recordedDecision === 'RETURN_FOR_CHANGES' || recordedDecision === 'REJECT'
      ? 'Changes required'
      : changeReview?.readinessCode === 'READY_FOR_DECISION'
        ? 'Ready for decision'
        : changeReview?.readinessCode === 'READY_WITH_CONDITIONS'
          ? 'Ready with conditions'
          : changeReview
            ? 'In progress'
            : 'Draft';
  const changeStatusClass = changeStatus === 'Approved'
    ? 'bg-emerald-100 text-emerald-700 dark:bg-emerald-500/15 dark:text-emerald-300'
    : changeStatus === 'Approved with conditions' || changeStatus === 'Ready with conditions'
      ? 'bg-amber-100 text-amber-700 dark:bg-amber-500/15 dark:text-amber-300'
      : changeStatus === 'Changes required'
        ? 'bg-rose-100 text-rose-700 dark:bg-rose-500/15 dark:text-rose-300'
        : 'bg-indigo-100 text-indigo-700 dark:bg-indigo-500/15 dark:text-indigo-300';

  const cards = [
    {
      title: '1. Change',
      subtitle: 'Change Narrative',
      description: 'Define the change, narrative, scope, metrics, evidence plan, and review decision.',
      icon: GitBranch,
      gradient: 'from-indigo-600 to-violet-500',
      soft: 'bg-indigo-50 text-indigo-600 dark:bg-indigo-500/15 dark:text-indigo-300',
      href: `/enterprise-evolution/initiatives/${initiativeId}/wizard`,
      available: true,
    },
    {
      title: '2. Culture',
      subtitle: 'Culture & Behaviors',
      description: 'Connect organizational principles, desired behaviors, and the culture implications of the change.',
      icon: Palette,
      gradient: 'from-rose-500 to-fuchsia-500',
      soft: 'bg-rose-50 text-rose-600 dark:bg-rose-500/15 dark:text-rose-300',
      href: `/enterprise-evolution/initiatives/${initiativeId}/culture`,
      available: true,
    },
    {
      title: '3. Project Plan',
      subtitle: 'Delivery & Value',
      description: 'Define the delivery approach and the milestones that drive change, culture, and adoption activities.',
      icon: BriefcaseBusiness,
      gradient: 'from-emerald-600 to-teal-500',
      soft: 'bg-emerald-50 text-emerald-600 dark:bg-emerald-500/15 dark:text-emerald-300',
      href: `/enterprise-evolution/initiatives/${initiativeId}/project-portfolio`,
      available: true,
    },
    {
      title: '4. Capability Building',
      subtitle: 'Capabilities',
      description: 'Connect the capabilities required by the change with the EngramsIQ experiences that develop them.',
      icon: Layers3,
      gradient: 'from-cyan-500 to-indigo-500',
      soft: 'bg-cyan-50 text-cyan-600 dark:bg-cyan-500/15 dark:text-cyan-300',
      href: `/enterprise-evolution/initiatives/${initiativeId}/capabilities`,
      available: true,
    },
    {
      title: '5. Organization',
      subtitle: 'Role Cards',
      description: 'One card per impacted role: Today/Tomorrow behaviors, Expected Actions, and who occupies the role.',
      icon: Network,
      gradient: 'from-amber-500 to-orange-500',
      soft: 'bg-amber-50 text-amber-600 dark:bg-amber-500/15 dark:text-amber-300',
      href: `/enterprise-evolution/initiatives/${initiativeId}/organization`,
      available: true,
    },
    {
      title: '6. Motivation',
      subtitle: 'Role readiness questionnaire',
      description: 'Design and approve a grounded questionnaire from each published Role Card before communication is sent.',
      icon: Brain,
      gradient: 'from-violet-500 to-fuchsia-600',
      soft: 'bg-violet-50 text-violet-600 dark:bg-violet-500/15 dark:text-violet-300',
      href: `/enterprise-evolution/initiatives/${initiativeId}/motivation`,
      available: true,
    },
    {
      title: '7. Communication',
      subtitle: 'Role Communication',
      description: 'Deliver the approved role change and locked Motivation link, then confirm receipt and unlock participation.',
      icon: MessageSquare,
      gradient: 'from-sky-500 to-blue-600',
      soft: 'bg-sky-50 text-sky-600 dark:bg-sky-500/15 dark:text-sky-300',
      href: `/enterprise-evolution/initiatives/${initiativeId}/communication`,
      available: true,
    },
    {
      title: '8. Change Tracking',
      subtitle: 'Employee progress & totals',
      description: 'Monitor delivery, acknowledgement, questionnaire completion, and follow-up needs across every affected employee.',
      icon: BarChart3,
      gradient: 'from-teal-500 to-emerald-600',
      soft: 'bg-teal-50 text-teal-600 dark:bg-teal-500/15 dark:text-teal-300',
      href: `/enterprise-evolution/initiatives/${initiativeId}/change-tracking`,
      available: true,
    },
  ];

  return (
    <div className="mx-auto max-w-6xl space-y-6">
      <button
        type="button"
        onClick={() => navigate('/enterprise-evolution/initiatives')}
        className="inline-flex items-center gap-1.5 text-xs font-medium text-slate-400 hover:text-slate-600 dark:text-white/40 dark:hover:text-white/70"
      >
        <ArrowLeft className="h-3.5 w-3.5" />
        {t('enterpriseEvolution.initiatives.backToList')}
      </button>

      <div className="rounded-3xl border border-slate-200 bg-gradient-to-br from-white via-indigo-50/50 to-fuchsia-50/50 p-7 dark:border-white/10 dark:from-white/5 dark:via-indigo-500/5 dark:to-fuchsia-500/5">
        <div className="flex items-center gap-2 text-xs font-semibold uppercase tracking-[0.18em] text-indigo-600 dark:text-indigo-300">
          <Sparkles className="h-4 w-4" />
          Initiative workspace
        </div>
        <h1 className="mt-2 text-3xl font-semibold text-slate-900 dark:text-white">
          {query.data?.initiativeName ?? 'Evolution Initiative'}
        </h1>
        <p className="mt-2 max-w-3xl text-sm leading-relaxed text-slate-500 dark:text-white/50">
          Choose the domain you want to work on. Each card opens its own focused workspace for this initiative.
        </p>
      </div>

      <div className="grid gap-5 md:grid-cols-2 xl:grid-cols-4">
        {cards.map((card) => {
          const Icon = card.icon;
          return (
            <button
              key={card.title}
              type="button"
              onClick={() => navigate(card.href)}
              className="group relative overflow-hidden rounded-3xl border border-slate-200 bg-white p-6 text-left shadow-sm transition hover:-translate-y-1 hover:shadow-xl hover:shadow-slate-200/60 dark:border-white/10 dark:bg-white/5 dark:hover:shadow-none"
            >
              <span className={`absolute inset-x-0 top-0 h-1.5 bg-gradient-to-r ${card.gradient}`} />
              <span className={`flex h-12 w-12 items-center justify-center rounded-2xl ${card.soft}`}>
                <Icon className="h-6 w-6" />
              </span>
              <p className="mt-5 text-xs font-semibold uppercase tracking-wider text-slate-400 dark:text-white/35">
                {card.subtitle}
              </p>
              <h2 className="mt-1 text-xl font-semibold text-slate-900 dark:text-white">{card.title}</h2>
              {card.title === '1. Change' && (
                <div className="mt-2 flex flex-wrap items-center gap-1.5">
                  <span className={`rounded-full px-2.5 py-1 text-[10px] font-semibold ${changeStatusClass}`}>
                    {changeStatus}
                  </span>
                  {changeReview && (
                    <span className="rounded-full bg-slate-100 px-2.5 py-1 text-[10px] font-semibold text-slate-500 dark:bg-white/10 dark:text-white/50">
                      {changeReview.metrics.total} metrics
                    </span>
                  )}
                </div>
              )}
              <p className="mt-3 min-h-[64px] text-sm leading-relaxed text-slate-500 dark:text-white/45">
                {card.description}
              </p>
              <span className="mt-5 inline-flex items-center gap-1.5 text-sm font-semibold text-indigo-600 dark:text-indigo-300">
                Open workspace
                <ArrowRight className="h-4 w-4 transition group-hover:translate-x-1" />
              </span>
            </button>
          );
        })}
      </div>
    </div>
  );
}

export function InitiativeCulturePlaceholderPage() {
  return <InitiativeDomainPlaceholder domain="Culture" />;
}

export function InitiativeProjectPortfolioPlaceholderPage() {
  return <InitiativeDomainPlaceholder domain="Project & Portfolio" />;
}

function InitiativeDomainPlaceholder({ domain }: { domain: string }) {
  const navigate = useNavigate();
  const { initiativeId } = useParams<{ initiativeId: string }>();
  return (
    <div className="mx-auto max-w-5xl space-y-6">
      <button
        type="button"
        onClick={() => navigate(`/enterprise-evolution/initiatives/${initiativeId}`)}
        className="inline-flex items-center gap-1.5 text-xs font-medium text-slate-400 hover:text-slate-600 dark:text-white/40 dark:hover:text-white/70"
      >
        <ArrowLeft className="h-3.5 w-3.5" />
        Initiative workspace
      </button>
      <div className="flex min-h-[420px] flex-col items-center justify-center rounded-3xl border border-dashed border-slate-200 bg-gradient-to-br from-slate-50 to-indigo-50/50 p-10 text-center dark:border-white/10 dark:from-white/[0.02] dark:to-indigo-500/5">
        <span className="flex h-14 w-14 items-center justify-center rounded-2xl bg-indigo-100 text-indigo-600 dark:bg-indigo-500/15 dark:text-indigo-300">
          <Sparkles className="h-7 w-7" />
        </span>
        <h1 className="mt-5 text-2xl font-semibold text-slate-900 dark:text-white">{domain}</h1>
        <p className="mt-2 max-w-md text-sm text-slate-500 dark:text-white/50">
          This workspace is ready as a separate domain and its detailed design will be added next.
        </p>
      </div>
    </div>
  );
}
