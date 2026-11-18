import { useMemo, useState } from 'react';
import { useTranslation } from 'react-i18next';
import {
  X,
  PlusCircle,
  MinusCircle,
  PencilLine,
  CheckCircle2,
  Loader2,
  AlertTriangle,
} from 'lucide-react';
import {
  applyProcessDocumentNewVersion,
  readFileAsBase64,
  type ProcessDocumentStructureDto,
  type ProcessVersionCompareResponseDto,
  type ProcessVersionStepChangeDto,
} from '@/api/processDocumentsApi';

export interface ProcessVersionReviewModalProps {
  documentId: string;
  tenantId?: string;
  compareResult: ProcessVersionCompareResponseDto;
  /** The current (pre-apply) approved structure — used only to stabilize chapter_id across versions
   * by matching chapter titles, so Studio engram linkage (SourceProcessChapterId) survives re-extraction. */
  currentStructure?: ProcessDocumentStructureDto;
  /** The original uploaded PDF File for this new version — re-sent at apply time so the backend can
   * archive it to the Data Lake per-version (otherwise only the compare/preview step ever saw the bytes). */
  sourceFile?: File | null;
  onClose: () => void;
  onApplied: (mergedStructure: ProcessDocumentStructureDto, newVersion: string) => void;
}

const STATUS_CONFIG: Record<
  ProcessVersionStepChangeDto['status'],
  { icon: typeof PlusCircle; label: string; badgeClass: string }
> = {
  added: { icon: PlusCircle, label: 'Nuevo', badgeClass: 'bg-emerald-50 text-emerald-700 border-emerald-200 dark:bg-emerald-500/10 dark:text-emerald-400 dark:border-emerald-500/20' },
  modified: { icon: PencilLine, label: 'Modificado', badgeClass: 'bg-amber-50 text-amber-700 border-amber-200 dark:bg-amber-500/10 dark:text-amber-400 dark:border-amber-500/20' },
  removed: { icon: MinusCircle, label: 'Eliminado', badgeClass: 'bg-rose-50 text-rose-700 border-rose-200 dark:bg-rose-500/10 dark:text-rose-400 dark:border-rose-500/20' },
  unchanged: { icon: CheckCircle2, label: 'Sin cambios', badgeClass: 'bg-slate-50 text-slate-600 border-slate-200 dark:bg-white/5 dark:text-white/60 dark:border-white/10' },
};

/**
 * Builds the final structure to persist from the new (re-extracted) structure plus the user's
 * per-change accept/reject decisions. "added" steps the user rejects are dropped from the new
 * structure; "modified" steps the user rejects revert their content back to the old values (keeping
 * the new step's id so the chapter/step shape stays consistent); "removed" steps the user rejects
 * (i.e. the user wants to KEEP a step the new PDF no longer has) are re-appended to the matching
 * chapter using their original old content. "unchanged" steps never need any action.
 *
 * IMPORTANT: for any step that already existed before this version ("modified" or "unchanged"), the
 * re-extraction assigns it a brand-new step_id — but step-level data saved elsewhere (recommended
 * skills, skill requirements, learning assignments, etc.) is keyed by the OLD step_id. If we kept the
 * new id, that step-level data would silently become orphaned/invisible the moment this version is
 * applied. So we always rewrite step_id back to the old one for matched steps; only genuinely "added"
 * steps (which have no prior data to preserve) keep their freshly generated id.
 */
function buildMergedStructure(
  newStructure: ProcessDocumentStructureDto,
  changes: ProcessVersionStepChangeDto[],
  currentStructure?: ProcessDocumentStructureDto,
): ProcessDocumentStructureDto {
  const merged: ProcessDocumentStructureDto = JSON.parse(JSON.stringify(newStructure));

  // Preserve the old chapter_id for every chapter whose title matches a chapter that already existed
  // (chapters are not re-matched by the AI diff like steps are, so without this the re-extraction's
  // fresh "ch-1", "ch-2"... ids would silently orphan the Studio engram linkage (SourceProcessChapterId)
  // on every single applied version, even for chapters with zero actual content changes).
  if (currentStructure) {
    for (const chapter of merged.chapters) {
      const oldChapter = currentStructure.chapters.find((c) => c.title === chapter.title);
      if (oldChapter && oldChapter.chapter_id !== chapter.chapter_id) {
        chapter.chapter_id = oldChapter.chapter_id;
      }
    }
  }

  // Preserve the old step_id for every matched step (modified/unchanged) BEFORE anything else runs,
  // so downstream step-keyed data (skills, requirements, assignments) keeps resolving correctly.
  for (const change of changes) {
    if ((change.status === 'modified' || change.status === 'unchanged') && change.newStepId && change.oldStepId && change.newStepId !== change.oldStepId) {
      for (const chapter of merged.chapters) {
        const step = chapter.steps.find((s) => s.step_id === change.newStepId);
        if (step) {
          step.step_id = change.oldStepId;
          break;
        }
      }
    }
  }

  for (const change of changes) {
    if (change.status === 'modified' && !change.accepted && change.newStepId) {
      // step_id was already rewritten back to oldStepId above, so look it up by whichever id is now live.
      const lookupId = change.oldStepId ?? change.newStepId;
      for (const chapter of merged.chapters) {
        const step = chapter.steps.find((s) => s.step_id === lookupId);
        if (step) {
          step.step_name = change.oldStepName ?? step.step_name;
          step.source_content = change.oldSourceContent ?? step.source_content;
            step.step_images = change.oldStepImages ?? step.step_images;
            break;
          }
      }
    } else if (change.status === 'added' && !change.accepted && change.newStepId) {
      for (const chapter of merged.chapters) {
        chapter.steps = chapter.steps.filter((s) => s.step_id !== change.newStepId);
      }
    } else if (change.status === 'removed' && !change.accepted) {
      const targetChapter = merged.chapters.find((c) => c.title === change.chapterTitle) ?? merged.chapters[0];
      if (targetChapter && change.oldStepId) {
        const alreadyThere = targetChapter.steps.some((s) => s.step_id === change.oldStepId);
        if (!alreadyThere) {
          targetChapter.steps.push({
            step_id: change.oldStepId,
            step_code: '',
            step_number: change.oldStepNumber ?? '',
            step_name: change.oldStepName ?? '',
            objective: '',
            primary_responsible_role: '',
            supporting_roles: [],
            systems_and_tools: [],
            trigger: '',
            required_inputs: [],
            required_activities: [],
            required_skills: [],
            deliverables: [],
            decisions_and_human_judgment: [],
            business_rules_and_controls: [],
            exceptions_and_escalations: [],
            evidence_produced_or_required: [],
            completion_condition: '',
            missing_information: [],
            activities: [],
            substeps: [],
            checklists: [],
            source_pages: [],
            source_content: change.oldSourceContent ?? '',
            step_images: change.oldStepImages ?? [],
            business_requirements_analyzed: false,
            owner_role: '',
            owner_status: 'ToBeConfirmed',
            classified_inputs: [],
            classified_systems: [],
            classified_dependencies: [],
            classified_business_rules: [],
            classified_exceptions: [],
            classified_outputs: [],
            process_classified: false,
          });
        }
      }
    }
  }

  return merged;
}

export function ProcessVersionReviewModal({
  documentId,
  tenantId,
  compareResult,
  currentStructure,
  sourceFile,
  onClose,
  onApplied,
}: ProcessVersionReviewModalProps) {
  const { t } = useTranslation();
  const [changes, setChanges] = useState<ProcessVersionStepChangeDto[]>(compareResult.changes);
  const [filter, setFilter] = useState<'all' | 'added' | 'modified' | 'removed'>('all');
  const [isApplying, setIsApplying] = useState(false);
  const [applyError, setApplyError] = useState<string | null>(null);
  const [showConfirm, setShowConfirm] = useState(false);

  const visibleChanges = useMemo(() => {
    const relevant = changes.filter((c) => c.status !== 'unchanged');
    if (filter === 'all') return relevant;
    return relevant.filter((c) => c.status === filter);
  }, [changes, filter]);

  const counts = {
    added: changes.filter((c) => c.status === 'added').length,
    modified: changes.filter((c) => c.status === 'modified').length,
    removed: changes.filter((c) => c.status === 'removed').length,
    unchanged: changes.filter((c) => c.status === 'unchanged').length,
  };

  const toggleAcceptedForChange = (change: ProcessVersionStepChangeDto) => {
    setChanges((prev) =>
      prev.map((c) => (c === change ? { ...c, accepted: !c.accepted } : c)),
    );
  };

  const handleApply = async () => {
    setIsApplying(true);
    setApplyError(null);
    try {
      const merged = buildMergedStructure(compareResult.newStructure, changes, currentStructure);
      const acceptedCount = changes.filter((c) => c.accepted && c.status !== 'unchanged').length;
      const sourceFilePayload = sourceFile
        ? { fileName: sourceFile.name, contentBase64: await readFileAsBase64(sourceFile) }
        : undefined;
      const result = await applyProcessDocumentNewVersion(documentId, merged, acceptedCount, tenantId, changes, sourceFilePayload);
      onApplied(merged, result.newVersion);
    } catch (err: any) {
      setApplyError(err?.response?.data?.message || err?.message || 'Error al aplicar la nueva versión.');
    } finally {
      setIsApplying(false);
    }
  };

  return (
    <div className="fixed inset-0 z-50 flex items-center justify-center bg-black/60 p-4 backdrop-blur-sm">
      <div className="flex max-h-[92vh] w-full max-w-6xl flex-col rounded-2xl border border-slate-200 bg-white shadow-2xl dark:border-white/10 dark:bg-slate-900">
        <div className="flex items-center justify-between border-b border-slate-200 p-4 dark:border-white/10">
          <div>
            <h3 className="text-base font-bold text-slate-900 dark:text-white">
              Revisar cambios de la nueva versión
            </h3>
            <p className="text-xs text-slate-500 dark:text-white/60">
              {counts.added} nuevos · {counts.modified} modificados · {counts.removed} eliminados · {counts.unchanged} sin cambios
            </p>
          </div>
          <button
            type="button"
            onClick={onClose}
            disabled={isApplying}
            className="rounded-lg p-1.5 text-slate-400 hover:bg-slate-100 dark:hover:bg-white/10"
          >
            <X className="h-4 w-4" />
          </button>
        </div>

        {/* Filter tabs */}
        <div className="flex gap-2 border-b border-slate-200 px-4 py-2 dark:border-white/10">
          {(['all', 'added', 'modified', 'removed'] as const).map((f) => (
            <button
              key={f}
              type="button"
              onClick={() => setFilter(f)}
              className={`rounded-lg px-3 py-1.5 text-xs font-semibold transition ${
                filter === f
                  ? 'bg-brand-600 text-white'
                  : 'bg-slate-100 text-slate-600 hover:bg-slate-200 dark:bg-white/5 dark:text-white/60'
              }`}
            >
              {f === 'all' ? 'Todos' : STATUS_CONFIG[f].label}
            </button>
          ))}
        </div>

        <div className="flex-1 space-y-3 overflow-auto p-4">
          {visibleChanges.length === 0 && (
            <p className="py-8 text-center text-sm text-slate-400 dark:text-white/40">
              No hay cambios en esta categoría.
            </p>
          )}
          {visibleChanges.map((change, idx) => {
            const cfg = STATUS_CONFIG[change.status];
            const Icon = cfg.icon;
            return (
              <div
                key={`${change.oldStepId ?? ''}-${change.newStepId ?? ''}-${idx}`}
                className={`rounded-xl border p-3.5 ${
                  change.accepted ? 'border-slate-200 dark:border-white/10' : 'border-slate-200/50 opacity-60 dark:border-white/5'
                }`}
              >
                <div className="flex items-start justify-between gap-3">
                  <div className="flex items-start gap-2">
                    <span className={`inline-flex items-center gap-1 rounded-full border px-2 py-0.5 text-[10px] font-bold uppercase tracking-wide ${cfg.badgeClass}`}>
                      <Icon className="h-3 w-3" />
                      {cfg.label}
                    </span>
                    <div>
                      <p className="text-xs font-semibold text-slate-500 dark:text-white/50">{change.chapterTitle}</p>
                      <p className="text-sm font-bold text-slate-900 dark:text-white">
                        {change.newStepName ?? change.oldStepName}
                      </p>
                    </div>
                  </div>
                  <label className="flex shrink-0 items-center gap-1.5 text-xs font-semibold text-slate-600 dark:text-white/70">
                    <input
                      type="checkbox"
                      checked={change.accepted}
                      onChange={() => toggleAcceptedForChange(change)}
                    />
                    Aceptar
                  </label>
                </div>

                {change.changeSummary && (
                  <p className="mt-2 text-xs italic text-amber-700 dark:text-amber-400">{change.changeSummary}</p>
                )}

                {change.status === 'modified' && (
                  <div className="mt-2 grid grid-cols-1 gap-2 md:grid-cols-2">
                    <div className="rounded-lg bg-rose-50/40 p-2.5 text-sm text-slate-600 dark:bg-rose-500/5 dark:text-white/60">
                      <p className="mb-1 font-bold uppercase tracking-wide text-rose-600 dark:text-rose-400">Antes</p>
                      <p className="whitespace-pre-wrap">{change.oldSourceContent || '—'}</p>
                      {(change.oldStepImages?.length ?? 0) > 0 && (
                        <div className="mt-2 flex flex-wrap gap-2">
                          {change.oldStepImages!.map((img, i) => (
                            <img key={i} src={img.data_url} alt="" className="h-24 rounded border border-rose-200 object-contain dark:border-rose-500/20" />
                          ))}
                        </div>
                      )}
                    </div>
                    <div className="rounded-lg bg-emerald-50/40 p-2.5 text-sm text-slate-600 dark:bg-emerald-500/5 dark:text-white/60">
                      <p className="mb-1 font-bold uppercase tracking-wide text-emerald-600 dark:text-emerald-400">Ahora</p>
                      <p className="whitespace-pre-wrap">{change.newSourceContent || '—'}</p>
                      {(change.newStepImages?.length ?? 0) > 0 && (
                        <div className="mt-2 flex flex-wrap gap-2">
                          {change.newStepImages!.map((img, i) => (
                            <img key={i} src={img.data_url} alt="" className="h-24 rounded border border-emerald-200 object-contain dark:border-emerald-500/20" />
                          ))}
                        </div>
                      )}
                    </div>
                  </div>
                )}
                {change.status === 'added' && (
                  <div className="mt-2 rounded-lg bg-emerald-50/40 p-2.5 text-sm text-slate-600 dark:bg-emerald-500/5 dark:text-white/60">
                    <p className="whitespace-pre-wrap">{change.newSourceContent || '—'}</p>
                    {(change.newStepImages?.length ?? 0) > 0 && (
                      <div className="mt-2 flex flex-wrap gap-2">
                        {change.newStepImages!.map((img, i) => (
                          <img key={i} src={img.data_url} alt="" className="h-24 rounded border border-emerald-200 object-contain dark:border-emerald-500/20" />
                        ))}
                      </div>
                    )}
                  </div>
                )}
                {change.status === 'removed' && (
                  <div className="mt-2 rounded-lg bg-rose-50/40 p-2.5 text-sm text-slate-600 dark:bg-rose-500/5 dark:text-white/60">
                    <p className="whitespace-pre-wrap">{change.oldSourceContent || '—'}</p>
                    {(change.oldStepImages?.length ?? 0) > 0 && (
                      <div className="mt-2 flex flex-wrap gap-2">
                        {change.oldStepImages!.map((img, i) => (
                          <img key={i} src={img.data_url} alt="" className="h-24 rounded border border-rose-200 object-contain dark:border-rose-500/20" />
                        ))}
                      </div>
                    )}
                  </div>
                )}
              </div>
            );
          })}
        </div>

        {applyError && (
          <div className="mx-4 mb-2 flex items-center gap-2 rounded-xl bg-rose-50 p-3 text-xs text-rose-700 dark:bg-rose-500/10 dark:text-rose-400">
            <AlertTriangle className="h-4 w-4 shrink-0" />
            <span>{applyError}</span>
          </div>
        )}

        <div className="flex justify-end gap-2 border-t border-slate-200 p-3 dark:border-white/10">
          <button
            type="button"
            onClick={onClose}
            disabled={isApplying}
            className="rounded-xl border border-slate-300 bg-white px-4 py-2 text-xs font-semibold text-slate-700 dark:border-white/10 dark:bg-white/5 dark:text-white"
          >
            {t('processLearning.common.close', 'Cerrar')}
          </button>
          <button
            type="button"
            onClick={() => setShowConfirm(true)}
            disabled={isApplying}
            className="inline-flex items-center gap-2 rounded-xl bg-gradient-to-r from-brand-600 to-indigo-600 px-5 py-2 text-xs font-semibold text-white shadow-sm hover:from-brand-500 hover:to-indigo-500 disabled:opacity-50"
          >
            {isApplying ? <Loader2 className="h-4 w-4 animate-spin" /> : <CheckCircle2 className="h-4 w-4" />}
            <span>Aplicar cambios aceptados</span>
          </button>
        </div>

        {showConfirm && (
          <div className="fixed inset-0 z-[60] flex items-center justify-center bg-black/60 p-4">
            <div className="w-full max-w-md rounded-2xl border border-slate-200 bg-white p-5 shadow-2xl dark:border-white/10 dark:bg-slate-900">
              <div className="mb-3 flex items-center gap-2">
                <AlertTriangle className="h-5 w-5 shrink-0 text-amber-500" />
                <h4 className="text-sm font-bold text-slate-900 dark:text-white">
                  ¿Confirmar nueva versión del proceso?
                </h4>
              </div>
              <p className="mb-4 text-xs text-slate-600 dark:text-white/70">
                Esto guardará la versión actual en el historial, aplicará los {changes.filter((c) => c.accepted && c.status !== 'unchanged').length} cambios
                aceptados como el nuevo proceso vigente, y marcará los capítulos afectados para revisión en Studio.
                Esta acción no se puede deshacer desde esta pantalla.
              </p>
              <div className="flex justify-end gap-2">
                <button
                  type="button"
                  onClick={() => setShowConfirm(false)}
                  disabled={isApplying}
                  className="rounded-xl border border-slate-300 bg-white px-4 py-2 text-xs font-semibold text-slate-700 dark:border-white/10 dark:bg-white/5 dark:text-white"
                >
                  Cancelar
                </button>
                <button
                  type="button"
                  onClick={() => {
                    setShowConfirm(false);
                    handleApply();
                  }}
                  disabled={isApplying}
                  className="inline-flex items-center gap-2 rounded-xl bg-gradient-to-r from-brand-600 to-indigo-600 px-4 py-2 text-xs font-semibold text-white shadow-sm hover:from-brand-500 hover:to-indigo-500 disabled:opacity-50"
                >
                  {isApplying ? <Loader2 className="h-4 w-4 animate-spin" /> : <CheckCircle2 className="h-4 w-4" />}
                  <span>Sí, aplicar como proceso vigente</span>
                </button>
              </div>
            </div>
          </div>
        )}
      </div>
    </div>
  );
}
