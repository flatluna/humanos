import { useMemo, useState, type Dispatch, type SetStateAction } from 'react';
import { useTranslation } from 'react-i18next';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useNavigate, useParams } from 'react-router';
import { ArrowLeft, Heart, Plus, Pencil, Trash2, Sparkles, Wand2 } from 'lucide-react';
import { clsx } from 'clsx';
import { useAuth } from '@/auth/AuthContext';
import { getTransformationInitiativeById } from '@/api/transformationInitiativesApi';
import { getCulturePrinciples } from '@/api/culturePrinciplesApi';
import {
  createChangeCultureContext,
  deleteChangeCultureContext,
  listChangeCultureContexts,
  suggestChangeCultureContexts,
  updateChangeCultureContext,
  type ChangeCultureContextDto,
  type ChangeCultureContextInfluence,
  type CultureAgentSuggestionDto,
  type SaveChangeCultureContextRequest,
} from '@/api/changeCultureContextApi';

const inputClass =
  'mt-1 w-full rounded-lg border border-slate-200 bg-white px-3 py-2 text-sm text-slate-900 outline-none focus:border-brand-500 dark:border-white/10 dark:bg-white/5 dark:text-white';
const labelClass = 'block text-xs font-medium text-slate-500 dark:text-white/50';

const INFLUENCE_OPTIONS: ChangeCultureContextInfluence[] = ['Enabler', 'Friction', 'Both'];

const INFLUENCE_BADGE_CLASS: Record<ChangeCultureContextInfluence, string> = {
  Enabler: 'bg-emerald-50 text-emerald-700 dark:bg-emerald-500/15 dark:text-emerald-300',
  Friction: 'bg-rose-50 text-rose-700 dark:bg-rose-500/15 dark:text-rose-300',
  Both: 'bg-amber-50 text-amber-700 dark:bg-amber-500/15 dark:text-amber-300',
};

interface ContextForm {
  influence: ChangeCultureContextInfluence;
  changeImpactSummary: string;
}

const emptyForm: ContextForm = {
  influence: 'Enabler',
  changeImpactSummary: '',
};

export function InitiativeCultureContextPage() {
  const { t, i18n } = useTranslation();
  const isSpanish = i18n.language.startsWith('es');
  const { user } = useAuth();
  const navigate = useNavigate();
  const { initiativeId } = useParams<{ initiativeId: string }>();
  const queryClient = useQueryClient();

  const [selectedPrincipleId, setSelectedPrincipleId] = useState('');
  const [editingId, setEditingId] = useState<string | null>(null);
  const [isAdding, setIsAdding] = useState(false);
  const [isLibraryPickerOpen, setIsLibraryPickerOpen] = useState(false);
  const [form, setForm] = useState<ContextForm>(emptyForm);
  const [error, setError] = useState<string | null>(null);
  const [suggestions, setSuggestions] = useState<CultureAgentSuggestionDto[] | null>(null);
  const [suggestionsError, setSuggestionsError] = useState<string | null>(null);

  const initiativeQuery = useQuery({
    queryKey: ['transformation-initiative', initiativeId],
    queryFn: () => getTransformationInitiativeById(initiativeId!),
    enabled: Boolean(initiativeId),
  });

  const contextsQuery = useQuery({
    queryKey: ['change-culture-contexts', initiativeId],
    queryFn: () => listChangeCultureContexts(initiativeId!),
    enabled: Boolean(initiativeId),
  });

  const principlesQuery = useQuery({
    queryKey: ['culture-principles', user?.tenantId],
    queryFn: () => getCulturePrinciples(user?.tenantId),
  });

  const hasDraftNarrative = Boolean(initiativeQuery.data?.currentDraftNarrativeVersionId);

  const linkedPrincipleIds = useMemo(
    () => new Set((contextsQuery.data ?? []).map((c) => c.culturePrincipleId)),
    [contextsQuery.data],
  );

  const availablePrinciples = useMemo(
    () =>
      (principlesQuery.data ?? []).filter(
        (p) => p.status === 'Approved' && !linkedPrincipleIds.has(p.culturePrincipleId),
      ),
    [principlesQuery.data, linkedPrincipleIds],
  );

  const invalidate = () => queryClient.invalidateQueries({ queryKey: ['change-culture-contexts', initiativeId] });

  const createMutation = useMutation({
    mutationFn: (body: SaveChangeCultureContextRequest) => createChangeCultureContext(initiativeId!, body),
    onSuccess: () => {
      invalidate();
      resetForm();
    },
    onError: (err: any) => setError(err?.response?.data?.message ?? err.message),
  });

  const updateMutation = useMutation({
    mutationFn: ({ id, body }: { id: string; body: SaveChangeCultureContextRequest }) =>
      updateChangeCultureContext(id, body),
    onSuccess: () => {
      invalidate();
      resetForm();
    },
    onError: (err: any) => setError(err?.response?.data?.message ?? err.message),
  });

  const deleteMutation = useMutation({
    mutationFn: (id: string) => deleteChangeCultureContext(id),
    onSuccess: () => invalidate(),
  });

  const suggestMutation = useMutation({
    mutationFn: () => suggestChangeCultureContexts(initiativeId!, i18n.language),
    onSuccess: (data) => {
      setSuggestions(data);
      setSuggestionsError(null);
    },
    onError: (err: any) => {
      setSuggestions(null);
      setSuggestionsError(err?.response?.data?.message ?? err.message);
    },
  });

  function resetForm() {
    setIsAdding(false);
    setIsLibraryPickerOpen(false);
    setEditingId(null);
    setSelectedPrincipleId('');
    setForm(emptyForm);
    setError(null);
  }

  function startEdit(ctx: ChangeCultureContextDto) {
    setEditingId(ctx.changeCultureContextId);
    setIsAdding(false);
    setIsLibraryPickerOpen(false);
    setForm({
      influence: ctx.influence,
      changeImpactSummary: ctx.changeImpactSummary ?? '',
    });
  }

  function startAddFromSuggestion(suggestion: CultureAgentSuggestionDto) {
    setSuggestions((prev) => (prev ?? []).filter((s) => s.culturePrincipleId !== suggestion.culturePrincipleId));
    setEditingId(null);
    setIsLibraryPickerOpen(false);
    setIsAdding(true);
    setSelectedPrincipleId(suggestion.culturePrincipleId);
    setForm({
      influence: suggestion.suggestedInfluence,
      changeImpactSummary: suggestion.suggestedChangeImpactSummary,
    });
  }

  function dismissSuggestion(culturePrincipleId: string) {
    setSuggestions((prev) => (prev ?? []).filter((s) => s.culturePrincipleId !== culturePrincipleId));
  }

  function handleSubmit() {
    setError(null);
    if (!INFLUENCE_OPTIONS.includes(form.influence)) {
      setError(t('enterpriseEvolution.cultureContext.influenceRequired'));
      return;
    }
    if (!form.changeImpactSummary.trim()) {
      setError(t('enterpriseEvolution.cultureContext.changeImpactRequired'));
      return;
    }

    const body: SaveChangeCultureContextRequest = {
      influence: form.influence,
      changeImpactSummary: form.changeImpactSummary,
    };

    if (editingId) {
      updateMutation.mutate({ id: editingId, body });
    } else {
      if (!selectedPrincipleId) return;
      createMutation.mutate({ ...body, culturePrincipleId: selectedPrincipleId });
    }
  }

  return (
    <div className="mx-auto max-w-5xl space-y-6">
      <button
        type="button"
        onClick={() => navigate(`/enterprise-evolution/initiatives/${initiativeId}`)}
        className="inline-flex items-center gap-1.5 text-xs font-medium text-slate-400 hover:text-slate-600 dark:text-white/40 dark:hover:text-white/70"
      >
        <ArrowLeft className="h-3.5 w-3.5" />
        {t('enterpriseEvolution.cultureContext.backToWorkspace')}
      </button>

      <div className="rounded-3xl border border-slate-200 bg-gradient-to-br from-white via-rose-50/50 to-fuchsia-50/50 p-7 dark:border-white/10 dark:from-white/5 dark:via-rose-500/5 dark:to-fuchsia-500/5">
        <div className="flex items-center gap-2 text-xs font-semibold uppercase tracking-[0.18em] text-rose-600 dark:text-rose-300">
          <Sparkles className="h-4 w-4" />
          {t('enterpriseEvolution.cultureContext.title')}
        </div>
        <h1 className="mt-2 text-2xl font-semibold text-slate-900 dark:text-white">
          {initiativeQuery.data?.initiativeName ?? 'Evolution Initiative'}
        </h1>
        {initiativeQuery.data && (
          <div className="mt-2 flex flex-wrap items-center gap-2">
            <span className="rounded-full bg-slate-100 px-2.5 py-1 text-[10px] font-semibold text-slate-600 dark:bg-white/10 dark:text-white/60">
              {initiativeQuery.data.initiativeNumber}
            </span>
            <span className="rounded-full bg-rose-100 px-2.5 py-1 text-[10px] font-semibold text-rose-700 dark:bg-rose-500/15 dark:text-rose-300">
              {initiativeQuery.data.statusName}
            </span>
            <span className="rounded-full bg-fuchsia-100 px-2.5 py-1 text-[10px] font-semibold text-fuchsia-700 dark:bg-fuchsia-500/15 dark:text-fuchsia-300">
              {initiativeQuery.data.lifecycleStageName}
            </span>
          </div>
        )}
        <p className="mt-2 max-w-3xl text-sm leading-relaxed text-slate-500 dark:text-white/50">
          {t('enterpriseEvolution.cultureContext.subtitle')}
        </p>
      </div>

      {!hasDraftNarrative && !initiativeQuery.isLoading && (
        <div className="rounded-2xl border border-amber-200 bg-amber-50 p-4 text-sm text-amber-700 dark:border-amber-500/20 dark:bg-amber-500/10 dark:text-amber-300">
          {t('enterpriseEvolution.cultureContext.saveNarrativeFirst')}
        </div>
      )}

      {hasDraftNarrative && (
        <div className="flex flex-wrap gap-2">
          <button
            type="button"
            disabled={suggestMutation.isPending}
            onClick={() => {
              setSuggestionsError(null);
              suggestMutation.mutate();
            }}
            className="inline-flex items-center gap-2 rounded-xl bg-rose-600 px-4 py-2.5 text-sm font-semibold text-white hover:bg-rose-500 disabled:opacity-50"
          >
            <Wand2 className="h-4 w-4" />
            {t('enterpriseEvolution.cultureContext.askCultureAgent')}
          </button>
          <button
            type="button"
            onClick={() => {
              setIsLibraryPickerOpen(true);
              setIsAdding(true);
              setEditingId(null);
              setSelectedPrincipleId('');
              setForm(emptyForm);
            }}
            className="inline-flex items-center gap-2 rounded-xl border border-dashed border-rose-300 px-4 py-2.5 text-sm font-semibold text-rose-600 hover:bg-rose-50 dark:border-rose-500/30 dark:text-rose-300 dark:hover:bg-rose-500/10"
          >
            <Plus className="h-4 w-4" />
            {t('enterpriseEvolution.cultureContext.addFromLibrary')}
          </button>
        </div>
      )}

      {suggestMutation.isPending && (
        <p className="text-sm text-slate-400 dark:text-white/40">
          {t('enterpriseEvolution.cultureContext.suggestionsLoading')}
        </p>
      )}

      {suggestionsError && (
        <div className="rounded-2xl border border-rose-200 bg-rose-50 p-4 text-sm text-rose-700 dark:border-rose-500/20 dark:bg-rose-500/10 dark:text-rose-300">
          {t('enterpriseEvolution.cultureContext.suggestionsError')}
        </div>
      )}

      {suggestions !== null && !suggestMutation.isPending && (
        <div className="space-y-3">
          <h2 className="text-sm font-semibold text-slate-900 dark:text-white">
            {t('enterpriseEvolution.cultureContext.suggestionsTitle')}
          </h2>
          {suggestions.length === 0 ? (
            <p className="rounded-2xl border border-dashed border-slate-200 p-4 text-center text-sm text-slate-400 dark:border-white/10 dark:text-white/40">
              {t('enterpriseEvolution.cultureContext.suggestionsEmpty')}
            </p>
          ) : (
            suggestions.map((s) => (
              <div
                key={s.culturePrincipleId}
                className="rounded-2xl border border-rose-100 bg-rose-50/40 p-5 dark:border-rose-500/20 dark:bg-rose-500/5"
              >
                <h3 className="text-sm font-semibold text-slate-900 dark:text-white">
                  {isSpanish && s.principleNameEs ? s.principleNameEs : s.principleNameEn}
                </h3>
                <p className="mt-2 text-sm text-slate-600 dark:text-white/60">
                  <span className="font-medium">{t('enterpriseEvolution.cultureContext.whyItMatters')}:</span>{' '}
                  {s.whyItMatters}
                </p>
                <div className="mt-3 flex flex-wrap items-center gap-2">
                  <button
                    type="button"
                    onClick={() => startAddFromSuggestion(s)}
                    className="rounded-lg bg-rose-600 px-3 py-1.5 text-xs font-semibold text-white hover:bg-rose-500"
                  >
                    {t('enterpriseEvolution.cultureContext.addToChange')}
                  </button>
                  <button
                    type="button"
                    onClick={() => dismissSuggestion(s.culturePrincipleId)}
                    className="rounded-lg px-3 py-1.5 text-xs font-medium text-slate-500 hover:bg-slate-100 dark:text-white/50 dark:hover:bg-white/10"
                  >
                    {t('enterpriseEvolution.cultureContext.notRelevant')}
                  </button>
                  <button
                    type="button"
                    onClick={() => navigate(`/enterprise-evolution/foundations/culture-principles/${s.culturePrincipleId}/edit`)}
                    className="rounded-lg px-3 py-1.5 text-xs font-medium text-slate-500 hover:bg-slate-100 dark:text-white/50 dark:hover:bg-white/10"
                  >
                    {t('enterpriseEvolution.cultureContext.viewPrinciple')}
                  </button>
                </div>
              </div>
            ))
          )}
        </div>
      )}

      <div className="space-y-4">
        {(contextsQuery.data ?? []).map((ctx) => (
          <div
            key={ctx.changeCultureContextId}
            className="rounded-2xl border border-slate-200 bg-white p-5 dark:border-white/10 dark:bg-white/5"
          >
            {editingId === ctx.changeCultureContextId ? (
              <ContextFormFields
                form={form}
                setForm={setForm}
                error={error}
                onCancel={resetForm}
                onSave={handleSubmit}
                saving={updateMutation.isPending}
                t={t}
              />
            ) : (
              <div className="space-y-2">
                <div className="flex items-start justify-between gap-3">
                  <div className="flex items-center gap-2">
                    <Heart className="h-4 w-4 text-rose-500" />
                    <h3 className="text-sm font-semibold text-slate-900 dark:text-white">
                      {isSpanish && ctx.principleNameEs ? ctx.principleNameEs : ctx.principleNameEn}
                    </h3>
                  </div>
                  <div className="flex items-center gap-1">
                    <button
                      type="button"
                      onClick={() => startEdit(ctx)}
                      className="rounded-lg p-1.5 text-slate-400 hover:bg-slate-100 hover:text-slate-700 dark:text-white/40 dark:hover:bg-white/10 dark:hover:text-white"
                    >
                      <Pencil className="h-3.5 w-3.5" />
                    </button>
                    <button
                      type="button"
                      onClick={() => {
                        if (window.confirm(t('enterpriseEvolution.cultureContext.confirmDelete'))) {
                          deleteMutation.mutate(ctx.changeCultureContextId);
                        }
                      }}
                      className="rounded-lg p-1.5 text-slate-400 hover:bg-rose-50 hover:text-rose-600 dark:text-white/40 dark:hover:bg-rose-500/10 dark:hover:text-rose-300"
                    >
                      <Trash2 className="h-3.5 w-3.5" />
                    </button>
                    <button
                      type="button"
                      onClick={() => navigate(`/enterprise-evolution/foundations/culture-principles/${ctx.culturePrincipleId}/edit`)}
                      className="rounded-lg px-2 py-1 text-[11px] font-medium text-slate-400 hover:bg-slate-100 hover:text-slate-700 dark:text-white/40 dark:hover:bg-white/10 dark:hover:text-white"
                    >
                      {t('enterpriseEvolution.cultureContext.viewPrinciple')}
                    </button>
                  </div>
                </div>
                <p className="text-sm">
                  <span
                    className={clsx(
                      'inline-block rounded-full px-2 py-0.5 text-[11px] font-semibold',
                      INFLUENCE_BADGE_CLASS[ctx.influence],
                    )}
                  >
                    {t(`enterpriseEvolution.cultureContext.influence.${ctx.influence}` as const)}
                  </span>
                </p>
                <p className="text-sm text-slate-600 dark:text-white/60">{ctx.changeImpactSummary}</p>
              </div>
            )}
          </div>
        ))}

        {(contextsQuery.data ?? []).length === 0 && !isAdding && (
          <p className="rounded-2xl border border-dashed border-slate-200 p-5 text-center text-sm text-slate-400 dark:border-white/10 dark:text-white/40">
            {t('enterpriseEvolution.cultureContext.empty')}
          </p>
        )}
      </div>

      {isAdding && (
        <div className="rounded-2xl border border-rose-100 bg-rose-50/40 p-5 dark:border-rose-500/20 dark:bg-rose-500/5">
          {isLibraryPickerOpen && (
            <div className="mb-3">
              <label className={labelClass}>{t('enterpriseEvolution.cultureContext.choosePrincipleLabel')}</label>
              <select
                value={selectedPrincipleId}
                onChange={(e) => setSelectedPrincipleId(e.target.value)}
                className={inputClass}
              >
                <option value="">{t('enterpriseEvolution.cultureContext.choosePrinciple')}</option>
                {availablePrinciples.map((p) => (
                  <option key={p.culturePrincipleId} value={p.culturePrincipleId}>
                    {isSpanish && p.nameEs ? p.nameEs : p.nameEn}
                  </option>
                ))}
              </select>
              {availablePrinciples.length === 0 && (
                <p className="mt-1 text-xs text-slate-400 dark:text-white/40">
                  {t('enterpriseEvolution.cultureContext.noPrinciplesAvailable')}
                </p>
              )}
            </div>
          )}
          <ContextFormFields
            form={form}
            setForm={setForm}
            error={error}
            onCancel={resetForm}
            onSave={handleSubmit}
            saving={createMutation.isPending}
            disabled={!selectedPrincipleId}
            t={t}
          />
        </div>
      )}
    </div>
  );
}

function ContextFormFields({
  form,
  setForm,
  error,
  onCancel,
  onSave,
  saving,
  disabled,
  t,
}: {
  form: ContextForm;
  setForm: Dispatch<SetStateAction<ContextForm>>;
  error: string | null;
  onCancel: () => void;
  onSave: () => void;
  saving: boolean;
  disabled?: boolean;
  t: (key: string) => string;
}) {
  return (
    <div className="space-y-3">
      <div>
        <label className={labelClass}>{t('enterpriseEvolution.cultureContext.influenceLabel')}</label>
        <select
          value={form.influence}
          onChange={(e) => setForm((f) => ({ ...f, influence: e.target.value as ChangeCultureContextInfluence }))}
          className={inputClass}
        >
          {INFLUENCE_OPTIONS.map((opt) => (
            <option key={opt} value={opt}>
              {t(`enterpriseEvolution.cultureContext.influence.${opt}`)}
            </option>
          ))}
        </select>
      </div>
      <div>
        <label className={labelClass}>{t('enterpriseEvolution.cultureContext.changeImpactLabel')}</label>
        <textarea
          rows={3}
          value={form.changeImpactSummary}
          onChange={(e) => setForm((f) => ({ ...f, changeImpactSummary: e.target.value }))}
          placeholder={t('enterpriseEvolution.cultureContext.changeImpactPlaceholder')}
          className={inputClass}
        />
      </div>
      {error && <p className="text-xs text-rose-600 dark:text-rose-300">{error}</p>}
      <div className="flex items-center gap-2 pt-1">
        <button
          type="button"
          disabled={disabled || saving}
          onClick={onSave}
          className="rounded-lg bg-rose-600 px-4 py-2 text-sm font-semibold text-white hover:bg-rose-500 disabled:opacity-50"
        >
          {t('enterpriseEvolution.cultureContext.save')}
        </button>
        <button
          type="button"
          onClick={onCancel}
          className="rounded-lg px-4 py-2 text-sm font-medium text-slate-500 hover:bg-slate-100 dark:text-white/50 dark:hover:bg-white/10"
        >
          {t('enterpriseEvolution.cultureContext.cancel')}
        </button>
      </div>
    </div>
  );
}
