import { useMemo, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { useQuery } from '@tanstack/react-query';
import { useNavigate } from 'react-router';
import { ArrowLeft, Cpu, Plus, Search, ShieldAlert, Boxes, Building2, Database, ServerCog } from 'lucide-react';
import { clsx } from 'clsx';
import { useAuth } from '@/auth/AuthContext';
import { getTechnologyApplications, type TechnologyApplicationSummaryDto } from '@/api/technologyApi';

const CRITICALITY_STYLES: Record<string, string> = {
  Low: 'bg-slate-100 text-slate-600 dark:bg-white/10 dark:text-white/60',
  Medium: 'bg-sky-100 text-sky-700 dark:bg-sky-500/15 dark:text-sky-300',
  High: 'bg-amber-100 text-amber-700 dark:bg-amber-500/15 dark:text-amber-300',
  Critical: 'bg-rose-100 text-rose-700 dark:bg-rose-500/15 dark:text-rose-300',
};

const STATUS_STYLES: Record<string, string> = {
  Active: 'bg-emerald-100 text-emerald-700 dark:bg-emerald-500/15 dark:text-emerald-300',
  Deprecated: 'bg-slate-100 text-slate-500 dark:bg-white/10 dark:text-white/50',
  PlannedReplacement: 'bg-violet-100 text-violet-700 dark:bg-violet-500/15 dark:text-violet-300',
  UnderEvaluation: 'bg-amber-100 text-amber-700 dark:bg-amber-500/15 dark:text-amber-300',
};

const CATEGORY_OPTIONS = [
  'ERP',
  'CRM',
  'HRIS',
  'Communication',
  'Finance',
  'Productivity',
  'CustomInHouse',
  'Infrastructure',
  'Other',
];

const STATUS_OPTIONS = ['Active', 'Deprecated', 'PlannedReplacement', 'UnderEvaluation'];

export function TechnologyApplicationsPage() {
  const { t } = useTranslation();
  const { user } = useAuth();
  // Technologies & Applications is scoped per-tenant: each company only sees and manages its own inventory.
  const tenantId = user!.tenantId;
  const navigate = useNavigate();

  const [searchTerm, setSearchTerm] = useState('');
  const [categoryFilter, setCategoryFilter] = useState<string>('all');
  const [statusFilter, setStatusFilter] = useState<string>('all');
  const [criticalityFilter, setCriticalityFilter] = useState<string>('all');

  const applicationsQuery = useQuery({
    queryKey: ['technology-applications', tenantId],
    queryFn: () => getTechnologyApplications(tenantId),
  });

  const all = applicationsQuery.data ?? [];

  const stats = useMemo(() => {
    const totalModules = all.reduce((sum, a) => sum + a.moduleCount, 0);
    const critical = all.filter((a) => a.criticality === 'Critical' || a.criticality === 'High').length;
    const systemsOfRecord = all.filter((a) => a.isSystemOfRecord).length;
    return { total: all.length, totalModules, critical, systemsOfRecord };
  }, [all]);

  const filtered = useMemo(() => {
    const term = searchTerm.toLowerCase();
    return all.filter((a) => {
      const matchesTerm =
        !term || a.name.toLowerCase().includes(term) || (a.vendor ?? '').toLowerCase().includes(term);
      const matchesCategory = categoryFilter === 'all' || a.category === categoryFilter;
      const matchesStatus = statusFilter === 'all' || a.status === statusFilter;
      const matchesCriticality = criticalityFilter === 'all' || a.criticality === criticalityFilter;
      return matchesTerm && matchesCategory && matchesStatus && matchesCriticality;
    });
  }, [all, searchTerm, categoryFilter, statusFilter, criticalityFilter]);

  return (
    <div className="mx-auto max-w-7xl space-y-6">
      <div>
        <a
          href="/enterprise-evolution/foundations"
          className="inline-flex items-center gap-1.5 text-xs font-medium text-slate-400 hover:text-slate-600 dark:text-white/40 dark:hover:text-white/70"
        >
          <ArrowLeft className="h-3.5 w-3.5" />
          {t('enterpriseEvolution.technology.backToFoundations')}
        </a>
      </div>

      <div className="flex flex-col gap-4 sm:flex-row sm:items-center sm:justify-between">
        <div>
          <p className="text-xs font-semibold uppercase tracking-widest text-violet-600 dark:text-violet-400">
            {t('enterpriseEvolution.technology.eyebrow')}
          </p>
          <h1 className="mt-1 text-2xl font-semibold text-slate-900 dark:text-white">
            {t('enterpriseEvolution.technology.title')}
          </h1>
          <p className="mt-1 max-w-2xl text-sm text-slate-500 dark:text-white/50">
            {t('enterpriseEvolution.technology.subtitle')}
          </p>
        </div>
        <button
          type="button"
          onClick={() => navigate('/enterprise-evolution/foundations/technology-applications/nuevo')}
          className="inline-flex shrink-0 items-center gap-1.5 rounded-full bg-gradient-to-r from-violet-500 to-indigo-500 px-4 py-2 text-xs font-semibold text-white shadow-md shadow-violet-500/20 transition hover:brightness-105"
        >
          <Plus className="h-4 w-4" />
          {t('enterpriseEvolution.technology.newApplication')}
        </button>
      </div>

      {/* KPI strip */}
      <div className="grid grid-cols-2 gap-4 sm:grid-cols-4">
        <StatCard
          icon={Cpu}
          label={t('enterpriseEvolution.technology.stats.totalApps')}
          value={stats.total}
          accent="text-violet-600 dark:text-violet-300"
        />
        <StatCard
          icon={Boxes}
          label={t('enterpriseEvolution.technology.stats.totalModules')}
          value={stats.totalModules}
          accent="text-sky-600 dark:text-sky-300"
        />
        <StatCard
          icon={ShieldAlert}
          label={t('enterpriseEvolution.technology.stats.highCriticality')}
          value={stats.critical}
          accent="text-rose-600 dark:text-rose-300"
        />
        <StatCard
          icon={Database}
          label={t('enterpriseEvolution.technology.stats.systemsOfRecord')}
          value={stats.systemsOfRecord}
          accent="text-emerald-600 dark:text-emerald-300"
        />
      </div>

      {/* Filters */}
      <div className="flex flex-col gap-3 sm:flex-row sm:items-center">
        <div className="relative flex-1">
          <Search className="absolute left-3.5 top-1/2 h-4 w-4 -translate-y-1/2 text-slate-400" />
          <input
            type="text"
            value={searchTerm}
            onChange={(e) => setSearchTerm(e.target.value)}
            placeholder={t('enterpriseEvolution.technology.searchPlaceholder')}
            className="w-full rounded-xl border border-slate-200 bg-white py-2 pl-10 pr-4 text-sm text-slate-900 outline-none focus:border-brand-500 dark:border-white/10 dark:bg-white/5 dark:text-white"
          />
        </div>
        <select
          value={categoryFilter}
          onChange={(e) => setCategoryFilter(e.target.value)}
          className="rounded-xl border border-slate-200 bg-white px-3 py-2 text-xs font-medium text-slate-600 outline-none dark:border-white/10 dark:bg-white/5 dark:text-white/70"
        >
          <option value="all">{t('enterpriseEvolution.technology.filters.allCategories')}</option>
          {CATEGORY_OPTIONS.map((c) => (
            <option key={c} value={c}>
              {t(`enterpriseEvolution.technology.category.${c}`)}
            </option>
          ))}
        </select>
        <select
          value={criticalityFilter}
          onChange={(e) => setCriticalityFilter(e.target.value)}
          className="rounded-xl border border-slate-200 bg-white px-3 py-2 text-xs font-medium text-slate-600 outline-none dark:border-white/10 dark:bg-white/5 dark:text-white/70"
        >
          <option value="all">{t('enterpriseEvolution.technology.filters.allCriticalities')}</option>
          {['Low', 'Medium', 'High', 'Critical'].map((c) => (
            <option key={c} value={c}>
              {t(`enterpriseEvolution.technology.criticality.${c}`)}
            </option>
          ))}
        </select>
        <select
          value={statusFilter}
          onChange={(e) => setStatusFilter(e.target.value)}
          className="rounded-xl border border-slate-200 bg-white px-3 py-2 text-xs font-medium text-slate-600 outline-none dark:border-white/10 dark:bg-white/5 dark:text-white/70"
        >
          <option value="all">{t('enterpriseEvolution.technology.filters.allStatuses')}</option>
          {STATUS_OPTIONS.map((s) => (
            <option key={s} value={s}>
              {t(`enterpriseEvolution.technology.status.${s}`)}
            </option>
          ))}
        </select>
      </div>

      {/* Inventory table */}
      <div className="overflow-hidden rounded-2xl border border-slate-200 bg-white shadow-sm dark:border-white/10 dark:bg-white/[0.03]">
        <table className="w-full text-left text-sm">
          <thead>
            <tr className="border-b border-slate-200 bg-slate-50 text-xs font-semibold uppercase tracking-wide text-slate-500 dark:border-white/10 dark:bg-white/[0.02] dark:text-white/40">
              <th className="px-5 py-3">{t('enterpriseEvolution.technology.table.application')}</th>
              <th className="px-5 py-3">{t('enterpriseEvolution.technology.table.category')}</th>
              <th className="px-5 py-3">{t('enterpriseEvolution.technology.table.modules')}</th>
              <th className="px-5 py-3">{t('enterpriseEvolution.technology.table.criticality')}</th>
              <th className="px-5 py-3">{t('enterpriseEvolution.technology.table.status')}</th>
              <th className="px-5 py-3">{t('enterpriseEvolution.technology.table.lastReviewed')}</th>
            </tr>
          </thead>
          <tbody>
            {filtered.map((app) => (
              <ApplicationRow key={app.technologyApplicationId} app={app} />
            ))}
            {filtered.length === 0 && !applicationsQuery.isLoading && (
              <tr>
                <td colSpan={6} className="px-5 py-12 text-center text-sm text-slate-400 dark:text-white/40">
                  <ServerCog className="mx-auto mb-2 h-8 w-8 text-slate-300 dark:text-white/20" />
                  {t('enterpriseEvolution.technology.empty')}
                </td>
              </tr>
            )}
          </tbody>
        </table>
      </div>
    </div>
  );
}

function StatCard({
  icon: Icon,
  label,
  value,
  accent,
}: {
  icon: typeof Cpu;
  label: string;
  value: number;
  accent: string;
}) {
  return (
    <div className="rounded-2xl border border-slate-200 bg-white px-4 py-3.5 shadow-sm dark:border-white/10 dark:bg-white/[0.03]">
      <div className="flex items-center gap-2">
        <Icon className={clsx('h-4 w-4', accent)} />
        <span className="text-[11px] font-medium uppercase tracking-wide text-slate-400 dark:text-white/40">
          {label}
        </span>
      </div>
      <p className="mt-1.5 text-2xl font-semibold text-slate-900 dark:text-white">{value}</p>
    </div>
  );
}

function ApplicationRow({ app }: { app: TechnologyApplicationSummaryDto }) {
  const { t } = useTranslation();
  const navigate = useNavigate();

  return (
    <tr
      onClick={() =>
        navigate(`/enterprise-evolution/foundations/technology-applications/${app.technologyApplicationId}/edit`)
      }
      className="cursor-pointer border-b border-slate-100 transition hover:bg-slate-50 dark:border-white/5 dark:hover:bg-white/[0.04]"
    >
      <td className="px-5 py-3.5">
        <div className="flex items-center gap-3">
          <div className="flex h-9 w-9 shrink-0 items-center justify-center rounded-xl bg-violet-100 text-violet-600 dark:bg-violet-500/15 dark:text-violet-300">
            <Cpu className="h-4 w-4" />
          </div>
          <div>
            <p className="font-medium text-slate-900 dark:text-white">{app.name}</p>
            <p className="text-xs text-slate-400 dark:text-white/40">
              {app.isInternal
                ? t('enterpriseEvolution.technology.internalBuild')
                : app.vendor || t('enterpriseEvolution.technology.noVendor')}
            </p>
          </div>
        </div>
      </td>
      <td className="px-5 py-3.5">
        <span className="inline-flex items-center gap-1 rounded-full bg-slate-100 px-2.5 py-1 text-xs font-medium text-slate-600 dark:bg-white/10 dark:text-white/60">
          {t(`enterpriseEvolution.technology.category.${app.category}`, app.category)}
        </span>
        {app.isSystemOfRecord && (
          <span className="ml-1.5 inline-flex items-center gap-1 rounded-full bg-emerald-100 px-2.5 py-1 text-[11px] font-medium text-emerald-700 dark:bg-emerald-500/15 dark:text-emerald-300">
            <Building2 className="h-3 w-3" />
            {t('enterpriseEvolution.technology.systemOfRecordBadge')}
          </span>
        )}
      </td>
      <td className="px-5 py-3.5 text-slate-600 dark:text-white/60">{app.moduleCount}</td>
      <td className="px-5 py-3.5">
        <span
          className={clsx(
            'inline-flex rounded-full px-2.5 py-1 text-xs font-medium',
            CRITICALITY_STYLES[app.criticality] ?? CRITICALITY_STYLES.Medium,
          )}
        >
          {t(`enterpriseEvolution.technology.criticality.${app.criticality}`)}
        </span>
      </td>
      <td className="px-5 py-3.5">
        <span
          className={clsx(
            'inline-flex rounded-full px-2.5 py-1 text-xs font-medium',
            STATUS_STYLES[app.status] ?? STATUS_STYLES.Active,
          )}
        >
          {t(`enterpriseEvolution.technology.status.${app.status}`)}
        </span>
      </td>
      <td className="px-5 py-3.5 text-xs text-slate-400 dark:text-white/40">
        {app.lastReviewedDate ? new Date(app.lastReviewedDate).toLocaleDateString() : '—'}
      </td>
    </tr>
  );
}
