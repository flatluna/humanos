import { useMemo, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useNavigate } from 'react-router';
import { ArrowLeft, GitBranch, Plus, Pencil, Trash2, Search } from 'lucide-react';
import { clsx } from 'clsx';
import { useAuth } from '@/auth/AuthContext';
import {
  deleteTransformationInitiative,
  getTransformationInitiatives,
  type TransformationInitiativeDto,
} from '@/api/transformationInitiativesApi';

const STATUS_STYLES: Record<string, string> = {
  DRAFT: 'bg-slate-100 text-slate-600 dark:bg-white/10 dark:text-white/60',
  SPONSORSHIP_REVIEW: 'bg-amber-100 text-amber-700 dark:bg-amber-500/15 dark:text-amber-300',
  DISCOVERY_AUTHORIZED: 'bg-sky-100 text-sky-700 dark:bg-sky-500/15 dark:text-sky-300',
  ACTIVE: 'bg-emerald-100 text-emerald-700 dark:bg-emerald-500/15 dark:text-emerald-300',
  ON_HOLD: 'bg-orange-100 text-orange-700 dark:bg-orange-500/15 dark:text-orange-300',
  CLOSED: 'bg-slate-200 text-slate-600 dark:bg-white/10 dark:text-white/50',
  CANCELLED: 'bg-rose-100 text-rose-700 dark:bg-rose-500/15 dark:text-rose-300',
};

const PRIORITY_STYLES: Record<string, string> = {
  LOW: 'bg-slate-100 text-slate-500 dark:bg-white/10 dark:text-white/50',
  MEDIUM: 'bg-sky-100 text-sky-700 dark:bg-sky-500/15 dark:text-sky-300',
  HIGH: 'bg-amber-100 text-amber-700 dark:bg-amber-500/15 dark:text-amber-300',
  CRITICAL: 'bg-rose-100 text-rose-700 dark:bg-rose-500/15 dark:text-rose-300',
};

export function EvolutionInitiativesPage() {
  const { t } = useTranslation();
  const { user } = useAuth();
  const tenantId = user!.tenantId;
  const queryClient = useQueryClient();
  const navigate = useNavigate();

  const [searchTerm, setSearchTerm] = useState('');

  const initiativesQuery = useQuery({
    queryKey: ['transformation-initiatives', tenantId],
    queryFn: () => getTransformationInitiatives(tenantId),
  });

  const deleteMutation = useMutation({
    mutationFn: (initiativeId: string) => deleteTransformationInitiative(initiativeId),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['transformation-initiatives', tenantId] });
    },
  });

  const all = initiativesQuery.data ?? [];

  const filtered = useMemo(() => {
    const term = searchTerm.toLowerCase();
    if (!term) return all;
    return all.filter(
      (i) =>
        i.initiativeNumber.toLowerCase().includes(term) ||
        i.initiativeName.toLowerCase().includes(term) ||
        (i.summary && i.summary.toLowerCase().includes(term)),
    );
  }, [all, searchTerm]);

  const handleDelete = (initiative: TransformationInitiativeDto) => {
    if (!window.confirm(t('enterpriseEvolution.initiatives.confirmDelete', { name: initiative.initiativeName }))) return;
    deleteMutation.mutate(initiative.initiativeId, {
      onError: () => {
        window.alert(t('enterpriseEvolution.initiatives.deleteBlocked'));
      },
    });
  };

  return (
    <div className="mx-auto max-w-6xl space-y-6">
      <div>
        <a
          href="/enterprise-evolution"
          className="inline-flex items-center gap-1.5 text-xs font-medium text-slate-400 hover:text-slate-600 dark:text-white/40 dark:hover:text-white/70"
        >
          <ArrowLeft className="h-3.5 w-3.5" />
          {t('enterpriseEvolution.home.title')}
        </a>
      </div>

      <div className="flex flex-col gap-4 sm:flex-row sm:items-center sm:justify-between">
        <div>
          <p className="text-xs font-semibold uppercase tracking-widest text-indigo-600 dark:text-indigo-400">
            {t('enterpriseEvolution.initiatives.eyebrow')}
          </p>
          <h1 className="mt-1 text-2xl font-semibold text-slate-900 dark:text-white">
            {t('enterpriseEvolution.initiatives.title')}
          </h1>
          <p className="mt-1 max-w-2xl text-sm text-slate-500 dark:text-white/50">
            {t('enterpriseEvolution.initiatives.subtitle')}
          </p>
        </div>
        <button
          type="button"
          onClick={() => navigate('/enterprise-evolution/initiatives/nuevo')}
          className="inline-flex shrink-0 items-center gap-1.5 rounded-full bg-gradient-to-r from-indigo-600 to-violet-500 px-4 py-2 text-xs font-semibold text-white shadow-md shadow-indigo-500/20 transition hover:brightness-105"
        >
          <Plus className="h-4 w-4" />
          {t('enterpriseEvolution.initiatives.newInitiative')}
        </button>
      </div>

      <div className="relative">
        <Search className="absolute left-3.5 top-1/2 h-4 w-4 -translate-y-1/2 text-slate-400" />
        <input
          type="text"
          value={searchTerm}
          onChange={(e) => setSearchTerm(e.target.value)}
          placeholder={t('enterpriseEvolution.initiatives.searchPlaceholder')}
          className="w-full rounded-xl border border-slate-200 bg-white py-2 pl-10 pr-4 text-sm text-slate-900 outline-none focus:border-brand-500 dark:border-white/10 dark:bg-white/5 dark:text-white"
        />
      </div>

      {initiativesQuery.isLoading && (
        <p className="py-10 text-center text-xs text-slate-400 dark:text-white/40">{t('common.loading')}</p>
      )}

      {initiativesQuery.isSuccess && filtered.length === 0 && (
        <div className="rounded-3xl border border-dashed border-slate-200 bg-gradient-to-br from-indigo-50/60 to-white p-8 text-center dark:border-white/10 dark:from-indigo-500/5 dark:to-white/[0.02]">
          <span className="mx-auto flex h-12 w-12 items-center justify-center rounded-2xl bg-indigo-100 text-indigo-600 dark:bg-indigo-500/15 dark:text-indigo-300">
            <GitBranch className="h-6 w-6" />
          </span>
          <h2 className="mt-4 text-sm font-semibold text-slate-900 dark:text-white">
            {searchTerm ? t('enterpriseEvolution.initiatives.noResults') : t('enterpriseEvolution.initiatives.emptyTitle')}
          </h2>
          {!searchTerm && (
            <p className="mx-auto mt-2 max-w-md text-xs text-slate-500 dark:text-white/50">
              {t('enterpriseEvolution.initiatives.emptyDescription')}
            </p>
          )}
        </div>
      )}

      {filtered.length > 0 && (
        <div className="grid grid-cols-1 gap-5 sm:grid-cols-2 lg:grid-cols-3">
          {filtered.map((i) => (
            <div
              key={i.initiativeId}
              onClick={() => navigate(`/enterprise-evolution/initiatives/${i.initiativeId}/wizard`)}
              className="group relative cursor-pointer overflow-hidden rounded-3xl border border-slate-200 bg-white p-6 transition hover:-translate-y-1 hover:shadow-xl hover:shadow-slate-200/60 dark:border-white/10 dark:bg-white/5 dark:hover:shadow-none"
            >
              <span className="absolute inset-x-0 top-0 h-1.5 bg-gradient-to-r from-indigo-600 to-violet-500" />

              <div className="flex items-start justify-between">
                <span className="flex h-11 w-11 items-center justify-center rounded-2xl bg-indigo-100 text-indigo-600 dark:bg-indigo-500/15 dark:text-indigo-300">
                  <GitBranch className="h-5 w-5" />
                </span>
                <div className="flex shrink-0 items-center gap-1 opacity-0 transition group-hover:opacity-100">
                  <button
                    type="button"
                    onClick={(e) => {
                      e.stopPropagation();
                      navigate(`/enterprise-evolution/initiatives/${i.initiativeId}/wizard`);
                    }}
                    className="rounded-lg p-1.5 text-slate-400 hover:bg-slate-100 hover:text-slate-700 dark:hover:bg-white/10 dark:hover:text-white"
                    title={t('common.edit')}
                  >
                    <Pencil className="h-4 w-4" />
                  </button>
                  <button
                    type="button"
                    onClick={(e) => {
                      e.stopPropagation();
                      handleDelete(i);
                    }}
                    disabled={deleteMutation.isPending}
                    className="rounded-lg p-1.5 text-slate-400 hover:bg-rose-50 hover:text-rose-600 dark:hover:bg-rose-500/10 dark:hover:text-rose-400"
                    title={t('common.delete')}
                  >
                    <Trash2 className="h-4 w-4" />
                  </button>
                </div>
              </div>

              <h3 className="mt-4 text-lg font-semibold text-slate-900 dark:text-white">{i.initiativeName}</h3>
              {i.summary && (
                <p className="mt-2 line-clamp-2 text-sm leading-relaxed text-slate-500 dark:text-white/50">{i.summary}</p>
              )}

              <div className="mt-4 flex flex-wrap items-center gap-2">
                <span className="rounded-md bg-slate-100 px-1.5 py-0.5 font-mono text-[10px] text-slate-500 dark:bg-white/10 dark:text-white/40">
                  {i.initiativeNumber}
                </span>
                <span className={clsx('rounded-md px-2 py-0.5 text-[11px] font-medium', STATUS_STYLES[i.statusCode])}>
                  {t(`enterpriseEvolution.initiatives.status.${i.statusCode}` as const)}
                </span>
                {i.priorityCode && (
                  <span className={clsx('rounded-md px-2 py-0.5 text-[11px] font-medium', PRIORITY_STYLES[i.priorityCode])}>
                    {t(`enterpriseEvolution.initiatives.priority.${i.priorityCode}` as const)}
                  </span>
                )}
              </div>

              {(i.sponsorDisplayName || i.transformationLeadDisplayName) && (
                <div className="mt-3 space-y-0.5 text-[11px] text-slate-400 dark:text-white/30">
                  {i.sponsorDisplayName && (
                    <p>
                      {t('enterpriseEvolution.initiatives.sponsorLabel')}: {i.sponsorDisplayName}
                    </p>
                  )}
                  {i.transformationLeadDisplayName && (
                    <p>
                      {t('enterpriseEvolution.initiatives.transformationLeadLabel')}: {i.transformationLeadDisplayName}
                    </p>
                  )}
                </div>
              )}
            </div>
          ))}
        </div>
      )}
    </div>
  );
}
