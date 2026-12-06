import { useEffect, useState, type FormEvent, type KeyboardEvent } from 'react';
import { useTranslation } from 'react-i18next';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  FileText,
  Plus,
  Sparkles,
  X,
  RefreshCw,
  ShieldCheck,
  Clock,
  Lightbulb,
  MessageCircle,
  AlertTriangle,
  Check,
} from 'lucide-react';
import {
  assistWithOrchestrator,
  getChangeNarrativeDraft,
  improveNarrativeField,
  saveChangeNarrativeDraft,
  type SaveChangeNarrativeVersionRequest,
} from '@/api/changeNarrativeApi';

const inputClass =
  'mt-1 w-full rounded-lg border border-slate-200 bg-white px-3 py-2 text-sm text-slate-900 outline-none focus:border-brand-500 dark:border-white/10 dark:bg-white/5 dark:text-white';
const tabTextareaClass = `${inputClass} min-h-[320px] resize-y`;
const labelClass = 'block text-xs font-medium text-slate-500 dark:text-white/50';

function toJsonArray(items: string[]): string | null {
  return items.length > 0 ? JSON.stringify(items) : null;
}

function fromJsonArray(json: string | null | undefined): string[] {
  if (!json) return [];
  try {
    const parsed = JSON.parse(json);
    return Array.isArray(parsed) ? parsed.filter((x): x is string => typeof x === 'string') : [];
  } catch {
    return [];
  }
}

/** Add/remove list editor for Assumptions/Constraints/OpenQuestions — each
 * item is its own row (a "chip"), stored underneath as a JSON array string
 * column (no separate SQL table). Clearer to read/edit than a free textarea
 * with "one per line" instructions. */
function TagListEditor({
  label,
  items,
  onChange,
  placeholder,
  addLabel,
}: {
  label: string;
  items: string[];
  onChange: (items: string[]) => void;
  placeholder?: string;
  addLabel: string;
}) {
  const [draft, setDraft] = useState('');

  const addItem = () => {
    const value = draft.trim();
    if (!value) return;
    onChange([...items, value]);
    setDraft('');
  };

  const removeItem = (index: number) => {
    onChange(items.filter((_, i) => i !== index));
  };

  const handleKeyDown = (e: KeyboardEvent<HTMLInputElement>) => {
    if (e.key === 'Enter') {
      e.preventDefault();
      addItem();
    }
  };

  return (
    <div>
      <label className={labelClass}>{label}</label>
      <ul className="mt-1 space-y-1.5">
        {items.map((item, index) => (
          <li
            key={index}
            className="flex items-start justify-between gap-2 rounded-lg border border-slate-200 bg-slate-50 px-3 py-1.5 text-sm text-slate-700 dark:border-white/10 dark:bg-white/5 dark:text-white/80"
          >
            <span className="flex-1">{item}</span>
            <button
              type="button"
              onClick={() => removeItem(index)}
              className="shrink-0 rounded-full p-0.5 text-slate-400 hover:bg-slate-200 hover:text-slate-600 dark:text-white/40 dark:hover:bg-white/10 dark:hover:text-white"
            >
              <X className="h-3.5 w-3.5" />
            </button>
          </li>
        ))}
      </ul>
      <div className="mt-1.5 flex gap-1.5">
        <input
          type="text"
          value={draft}
          onChange={(e) => setDraft(e.target.value)}
          onKeyDown={handleKeyDown}
          placeholder={placeholder}
          className={inputClass + ' mt-0'}
        />
        <button
          type="button"
          onClick={addItem}
          disabled={!draft.trim()}
          className="mt-0 flex shrink-0 items-center gap-1 rounded-lg border border-slate-200 px-2.5 py-2 text-xs font-medium text-slate-600 hover:bg-slate-50 disabled:opacity-40 dark:border-white/10 dark:text-white/70 dark:hover:bg-white/5"
        >
          <Plus className="h-3.5 w-3.5" />
          {addLabel}
        </button>
      </div>
    </div>
  );
}

interface NarrativeStepProps {
  initiativeId: string;
}

/** Step 2 of the wizard: the Change Narrative (cm.ChangeNarrativeVersion draft).
 * Offers an "Ask Narrative Architect" AI assist (via the Transformation Orchestrator
 * Agent) that pre-fills the fields below as an editable suggestion — never saved
 * automatically; the user always reviews/edits and explicitly clicks Save. */
export function NarrativeStep({ initiativeId }: NarrativeStepProps) {
  const { t, i18n } = useTranslation();
  const queryClient = useQueryClient();

  const [changeStatement, setChangeStatement] = useState('');
  const [notChangingStatement, setNotChangingStatement] = useState('');
  const [whyNow, setWhyNow] = useState('');
  const [problemOpportunity, setProblemOpportunity] = useState('');
  const [audienceMessage, setAudienceMessage] = useState('');
  const [assumptions, setAssumptions] = useState<string[]>([]);
  const [constraints, setConstraints] = useState<string[]>([]);
  const [openQuestions, setOpenQuestions] = useState<string[]>([]);
  const [errorMessage, setErrorMessage] = useState<string | null>(null);
  const [assistError, setAssistError] = useState<string | null>(null);
  const [activeTab, setActiveTab] = useState<'story' | 'assumptionsConstraints' | 'openQuestions'>('story');
  const [activeStoryTab, setActiveStoryTab] = useState<
    'changeStatement' | 'notChangingStatement' | 'whyNow' | 'problemOpportunity' | 'audienceMessage'
  >('changeStatement');
  const [improveError, setImproveError] = useState<string | null>(null);
  const [pendingSuggestion, setPendingSuggestion] = useState<{
    fieldKey: 'changeStatement' | 'notChangingStatement' | 'whyNow' | 'problemOpportunity' | 'audienceMessage';
    suggestedText: string;
  } | null>(null);

  const storyFieldMeta: Record<
    typeof activeStoryTab,
    { label: string; value: string; setValue: (v: string) => void }
  > = {
    changeStatement: {
      label: t('enterpriseEvolution.initiatives.wizard.narrative.changeStatementLabel'),
      value: changeStatement,
      setValue: setChangeStatement,
    },
    notChangingStatement: {
      label: t('enterpriseEvolution.initiatives.wizard.narrative.notChangingStatementLabel'),
      value: notChangingStatement,
      setValue: setNotChangingStatement,
    },
    whyNow: {
      label: t('enterpriseEvolution.initiatives.wizard.narrative.whyNowLabel'),
      value: whyNow,
      setValue: setWhyNow,
    },
    problemOpportunity: {
      label: t('enterpriseEvolution.initiatives.wizard.narrative.problemOpportunityLabel'),
      value: problemOpportunity,
      setValue: setProblemOpportunity,
    },
    audienceMessage: {
      label: t('enterpriseEvolution.initiatives.wizard.narrative.audienceMessageLabel'),
      value: audienceMessage,
      setValue: setAudienceMessage,
    },
  };

  const draftQuery = useQuery({
    queryKey: ['change-narrative-draft', initiativeId],
    queryFn: () => getChangeNarrativeDraft(initiativeId),
    enabled: Boolean(initiativeId),
  });

  useEffect(() => {
    const draft = draftQuery.data;
    if (draft) {
      setChangeStatement(draft.changeStatement);
      setNotChangingStatement(draft.notChangingStatement ?? '');
      setWhyNow(draft.whyNow);
      setProblemOpportunity(draft.problemOpportunity);
      setAudienceMessage(draft.audienceMessage ?? '');
      setAssumptions(fromJsonArray(draft.assumptionsJson));
      setConstraints(fromJsonArray(draft.constraintsJson));
      setOpenQuestions(fromJsonArray(draft.openQuestionsJson));
    }
  }, [draftQuery.data]);

  const assistMutation = useMutation({
    mutationFn: () => assistWithOrchestrator(initiativeId, 'narrative', i18n.language?.startsWith('en') ? 'en' : 'es'),
    onSuccess: (result) => {
      const p = result.proposal;
      setChangeStatement(p.changeStatement);
      setNotChangingStatement(p.notChangingStatement);
      setWhyNow(p.whyNow);
      setProblemOpportunity(p.problemOpportunity);
      setAudienceMessage(p.audienceMessage);
      setAssumptions((p.assumptions ?? []).filter((x): x is string => typeof x === 'string'));
      setConstraints((p.constraints ?? []).filter((x): x is string => typeof x === 'string'));
      setOpenQuestions((p.openQuestions ?? []).filter((x): x is string => typeof x === 'string'));
    },
    onError: (error: unknown) => {
      setAssistError(error instanceof Error ? error.message : t('common.unexpectedError'));
    },
  });

  const improveFieldMutation = useMutation({
    mutationFn: (fieldKey: typeof activeStoryTab) => {
      const otherFields = (Object.keys(storyFieldMeta) as Array<typeof activeStoryTab>)
        .filter((key) => key !== fieldKey)
        .map((key) => ({ label: storyFieldMeta[key].label, text: storyFieldMeta[key].value }));
      return improveNarrativeField(
        initiativeId,
        storyFieldMeta[fieldKey].label,
        storyFieldMeta[fieldKey].value,
        i18n.language?.startsWith('en') ? 'en' : 'es',
        otherFields,
      );
    },
    onSuccess: (result, fieldKey) => {
      setPendingSuggestion({ fieldKey, suggestedText: result.proposal.improvedText });
    },
    onError: (error: unknown) => {
      setImproveError(error instanceof Error ? error.message : t('common.unexpectedError'));
    },
  });

  const saveMutation = useMutation({
    mutationFn: (body: SaveChangeNarrativeVersionRequest) => saveChangeNarrativeDraft(initiativeId, body),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['change-narrative-draft', initiativeId] });
    },
    onError: (error: unknown) => {
      setErrorMessage(error instanceof Error ? error.message : t('common.unexpectedError'));
    },
  });

  const handleSubmit = (e: FormEvent) => {
    e.preventDefault();
    setErrorMessage(null);

    if (changeStatement.trim().length < 20) {
      setErrorMessage(t('enterpriseEvolution.initiatives.wizard.narrative.changeStatementTooShort'));
      return;
    }
    if (whyNow.trim().length < 20) {
      setErrorMessage(t('enterpriseEvolution.initiatives.wizard.narrative.whyNowTooShort'));
      return;
    }
    if (problemOpportunity.trim().length < 20) {
      setErrorMessage(t('enterpriseEvolution.initiatives.wizard.narrative.problemOpportunityTooShort'));
      return;
    }

    saveMutation.mutate({
      changeStatement: changeStatement.trim(),
      notChangingStatement: notChangingStatement.trim() || null,
      whyNow: whyNow.trim(),
      problemOpportunity: problemOpportunity.trim(),
      audienceMessage: audienceMessage.trim() || null,
      assumptionsJson: toJsonArray(assumptions),
      constraintsJson: toJsonArray(constraints),
      openQuestionsJson: toJsonArray(openQuestions),
      // ^ saved as a JSON array in one column (no separate SQL table); the
      // editor above just makes each item an individually add/remove-able row.
    });
  };

  return (
    <div className="space-y-6">
      <form onSubmit={handleSubmit} className="space-y-6">
        <section className="space-y-4 rounded-2xl border border-slate-200 bg-white p-6 dark:border-white/10 dark:bg-white/5">
          <div className="flex items-center justify-between gap-2 border-b border-slate-100 pb-3 dark:border-white/5">
            <div className="flex items-center gap-2">
              <span className="flex h-7 w-7 items-center justify-center rounded-lg bg-indigo-100 text-indigo-600 dark:bg-indigo-500/15 dark:text-indigo-300">
                <FileText className="h-4 w-4" />
              </span>
              <h2 className="text-sm font-semibold text-slate-900 dark:text-white">
                {t('enterpriseEvolution.initiatives.wizard.steps.narrative.title')}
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
                ? t('enterpriseEvolution.initiatives.wizard.narrative.assisting')
                : t('enterpriseEvolution.initiatives.wizard.narrative.assistButton')}
            </button>
          </div>

          {assistError && (
            <div className="rounded-xl border border-rose-200 bg-rose-50 p-3 text-xs text-rose-700 dark:border-rose-500/20 dark:bg-rose-500/10 dark:text-rose-300">
              {assistError}
            </div>
          )}

          <div className="flex gap-1 border-b border-slate-100 dark:border-white/5" role="tablist">
            {(
              [
                { key: 'story', label: t('enterpriseEvolution.initiatives.wizard.narrative.tabs.story') },
                {
                  key: 'assumptionsConstraints',
                  label: t('enterpriseEvolution.initiatives.wizard.narrative.tabs.assumptionsConstraints'),
                },
                { key: 'openQuestions', label: t('enterpriseEvolution.initiatives.wizard.narrative.tabs.openQuestions') },
              ] as const
            ).map((tab) => (
              <button
                key={tab.key}
                type="button"
                role="tab"
                aria-selected={activeTab === tab.key}
                onClick={() => setActiveTab(tab.key)}
                className={`-mb-px rounded-t-lg border-b-2 px-3.5 py-2 text-xs font-semibold transition-colors ${
                  activeTab === tab.key
                    ? 'border-indigo-500 text-indigo-600 dark:border-indigo-400 dark:text-indigo-300'
                    : 'border-transparent text-slate-500 hover:text-slate-700 dark:text-white/50 dark:hover:text-white/80'
                }`}
              >
                {tab.label}
              </button>
            ))}
          </div>

          {activeTab === 'story' && (
            <div className="space-y-4">
              <div className="flex flex-wrap gap-2">
                {(
                  [
                    {
                      key: 'changeStatement',
                      label: t('enterpriseEvolution.initiatives.wizard.narrative.changeStatementLabel'),
                      icon: RefreshCw,
                      color: 'indigo',
                    },
                    {
                      key: 'notChangingStatement',
                      label: t('enterpriseEvolution.initiatives.wizard.narrative.notChangingStatementLabel'),
                      icon: ShieldCheck,
                      color: 'slate',
                    },
                    {
                      key: 'whyNow',
                      label: t('enterpriseEvolution.initiatives.wizard.narrative.whyNowLabel'),
                      icon: Clock,
                      color: 'amber',
                    },
                    {
                      key: 'problemOpportunity',
                      label: t('enterpriseEvolution.initiatives.wizard.narrative.problemOpportunityLabel'),
                      icon: Lightbulb,
                      color: 'emerald',
                    },
                    {
                      key: 'audienceMessage',
                      label: t('enterpriseEvolution.initiatives.wizard.narrative.audienceMessageLabel'),
                      icon: MessageCircle,
                      color: 'sky',
                    },
                  ] as const
                ).map((subTab) => {
                  const Icon = subTab.icon;
                  const isActive = activeStoryTab === subTab.key;
                  const colorClasses: Record<string, string> = {
                    indigo: isActive
                      ? 'bg-indigo-600 text-white shadow-md shadow-indigo-500/25'
                      : 'bg-indigo-50 text-indigo-700 hover:bg-indigo-100 dark:bg-indigo-500/10 dark:text-indigo-300 dark:hover:bg-indigo-500/20',
                    slate: isActive
                      ? 'bg-slate-600 text-white shadow-md shadow-slate-500/25'
                      : 'bg-slate-100 text-slate-600 hover:bg-slate-200 dark:bg-white/5 dark:text-white/60 dark:hover:bg-white/10',
                    amber: isActive
                      ? 'bg-amber-500 text-white shadow-md shadow-amber-500/25'
                      : 'bg-amber-50 text-amber-700 hover:bg-amber-100 dark:bg-amber-500/10 dark:text-amber-300 dark:hover:bg-amber-500/20',
                    emerald: isActive
                      ? 'bg-emerald-600 text-white shadow-md shadow-emerald-500/25'
                      : 'bg-emerald-50 text-emerald-700 hover:bg-emerald-100 dark:bg-emerald-500/10 dark:text-emerald-300 dark:hover:bg-emerald-500/20',
                    sky: isActive
                      ? 'bg-sky-600 text-white shadow-md shadow-sky-500/25'
                      : 'bg-sky-50 text-sky-700 hover:bg-sky-100 dark:bg-sky-500/10 dark:text-sky-300 dark:hover:bg-sky-500/20',
                  };
                  return (
                    <button
                      key={subTab.key}
                      type="button"
                      onClick={() => {
                        setActiveStoryTab(subTab.key);
                        setPendingSuggestion(null);
                        setImproveError(null);
                      }}
                      className={`inline-flex items-center gap-1.5 rounded-full px-3 py-1.5 text-xs font-semibold transition-colors ${colorClasses[subTab.color]}`}
                    >
                      <Icon className="h-3.5 w-3.5" />
                      {subTab.label}
                    </button>
                  );
                })}
              </div>

              {activeStoryTab === 'changeStatement' && (
                <textarea value={changeStatement} onChange={(e) => setChangeStatement(e.target.value)} className={tabTextareaClass} />
              )}

              {activeStoryTab === 'notChangingStatement' && (
                <textarea
                  value={notChangingStatement}
                  onChange={(e) => setNotChangingStatement(e.target.value)}
                  className={tabTextareaClass}
                />
              )}

              {activeStoryTab === 'whyNow' && (
                <textarea value={whyNow} onChange={(e) => setWhyNow(e.target.value)} className={tabTextareaClass} />
              )}

              {activeStoryTab === 'problemOpportunity' && (
                <textarea
                  value={problemOpportunity}
                  onChange={(e) => setProblemOpportunity(e.target.value)}
                  className={tabTextareaClass}
                />
              )}

              {activeStoryTab === 'audienceMessage' && (
                <textarea value={audienceMessage} onChange={(e) => setAudienceMessage(e.target.value)} className={tabTextareaClass} />
              )}

              <div className="flex items-center justify-between gap-2">
                {improveError && (
                  <p className="text-xs text-rose-600 dark:text-rose-400">{improveError}</p>
                )}
                <button
                  type="button"
                  onClick={() => {
                    setImproveError(null);
                    setPendingSuggestion(null);
                    improveFieldMutation.mutate(activeStoryTab);
                  }}
                  disabled={improveFieldMutation.isPending}
                  className="ml-auto inline-flex items-center gap-1.5 rounded-full bg-fuchsia-50 px-3 py-1.5 text-[11px] font-semibold text-fuchsia-700 hover:bg-fuchsia-100 disabled:opacity-50 dark:bg-fuchsia-500/10 dark:text-fuchsia-300 dark:hover:bg-fuchsia-500/20"
                >
                  <Sparkles className="h-3.5 w-3.5" />
                  {improveFieldMutation.isPending
                    ? t('enterpriseEvolution.initiatives.wizard.narrative.improving')
                    : t('enterpriseEvolution.initiatives.wizard.narrative.improveField')}
                </button>
              </div>

              {pendingSuggestion && pendingSuggestion.fieldKey === activeStoryTab && (
                <div className="space-y-2 rounded-lg border border-fuchsia-200 bg-fuchsia-50/60 p-3 dark:border-fuchsia-500/30 dark:bg-fuchsia-500/10">
                  <div className="flex items-start gap-2 text-[11px] font-medium text-amber-700 dark:text-amber-300">
                    <AlertTriangle className="mt-0.5 h-3.5 w-3.5 flex-shrink-0" />
                    <span>{t('enterpriseEvolution.initiatives.wizard.narrative.aiWarning')}</span>
                  </div>
                  <p className="text-xs font-semibold text-fuchsia-700 dark:text-fuchsia-300">
                    {t('enterpriseEvolution.initiatives.wizard.narrative.suggestedText')}
                  </p>
                  <p className="whitespace-pre-wrap rounded-md bg-white/70 p-2 text-sm text-slate-800 dark:bg-black/20 dark:text-white">
                    {pendingSuggestion.suggestedText}
                  </p>
                  <div className="flex items-center justify-end gap-2">
                    <button
                      type="button"
                      onClick={() => setPendingSuggestion(null)}
                      className="inline-flex items-center gap-1.5 rounded-full bg-slate-100 px-3 py-1.5 text-[11px] font-semibold text-slate-600 hover:bg-slate-200 dark:bg-white/10 dark:text-white/70 dark:hover:bg-white/20"
                    >
                      <X className="h-3.5 w-3.5" />
                      {t('enterpriseEvolution.initiatives.wizard.narrative.discardSuggestion')}
                    </button>
                    <button
                      type="button"
                      onClick={() => {
                        storyFieldMeta[pendingSuggestion.fieldKey].setValue(pendingSuggestion.suggestedText);
                        setPendingSuggestion(null);
                      }}
                      className="inline-flex items-center gap-1.5 rounded-full bg-emerald-600 px-3 py-1.5 text-[11px] font-semibold text-white hover:bg-emerald-700"
                    >
                      <Check className="h-3.5 w-3.5" />
                      {t('enterpriseEvolution.initiatives.wizard.narrative.acceptSuggestion')}
                    </button>
                  </div>
                </div>
              )}
            </div>
          )}

          {activeTab === 'assumptionsConstraints' && (
            <div className="space-y-4">
              <TagListEditor
                label={t('enterpriseEvolution.initiatives.wizard.narrative.assumptionsLabel')}
                items={assumptions}
                onChange={setAssumptions}
                placeholder={t('enterpriseEvolution.initiatives.wizard.narrative.addItemPlaceholder')}
                addLabel={t('enterpriseEvolution.initiatives.wizard.narrative.addItem')}
              />
              <TagListEditor
                label={t('enterpriseEvolution.initiatives.wizard.narrative.constraintsLabel')}
                items={constraints}
                onChange={setConstraints}
                placeholder={t('enterpriseEvolution.initiatives.wizard.narrative.addItemPlaceholder')}
                addLabel={t('enterpriseEvolution.initiatives.wizard.narrative.addItem')}
              />
            </div>
          )}

          {activeTab === 'openQuestions' && (
            <div className="space-y-4">
              <TagListEditor
                label={t('enterpriseEvolution.initiatives.wizard.narrative.openQuestionsLabel')}
                items={openQuestions}
                onChange={setOpenQuestions}
                placeholder={t('enterpriseEvolution.initiatives.wizard.narrative.addItemPlaceholder')}
                addLabel={t('enterpriseEvolution.initiatives.wizard.narrative.addItem')}
              />
            </div>
          )}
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
