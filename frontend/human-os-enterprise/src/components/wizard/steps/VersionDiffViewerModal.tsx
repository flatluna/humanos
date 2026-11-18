import { useState } from 'react';
import { X, PlusCircle, MinusCircle, PencilLine, CheckCircle2 } from 'lucide-react';
import type { ProcessDocumentVersionDiffRecordDto, ProcessVersionStepChangeDto } from '@/api/processDocumentsApi';

const STATUS_CONFIG: Record<
  ProcessVersionStepChangeDto['status'],
  { icon: typeof PlusCircle; label: string; badgeClass: string }
> = {
  added: { icon: PlusCircle, label: 'Nuevo', badgeClass: 'bg-emerald-50 text-emerald-700 border-emerald-200 dark:bg-emerald-500/10 dark:text-emerald-400 dark:border-emerald-500/20' },
  modified: { icon: PencilLine, label: 'Modificado', badgeClass: 'bg-amber-50 text-amber-700 border-amber-200 dark:bg-amber-500/10 dark:text-amber-400 dark:border-amber-500/20' },
  removed: { icon: MinusCircle, label: 'Eliminado', badgeClass: 'bg-rose-50 text-rose-700 border-rose-200 dark:bg-rose-500/10 dark:text-rose-400 dark:border-rose-500/20' },
  unchanged: { icon: CheckCircle2, label: 'Sin cambios', badgeClass: 'bg-slate-50 text-slate-600 border-slate-200 dark:bg-white/5 dark:text-white/60 dark:border-white/10' },
};

export interface VersionDiffViewerModalProps {
  diff: ProcessDocumentVersionDiffRecordDto;
  onClose: () => void;
}

/**
 * Read-only viewer for one archived version-to-version diff (e.g. "1.0 -> 2.0", "2.0 -> 3.0") —
 * shows every changed step (added/modified/removed), including the real step images captured at
 * extraction time, so HR can answer "¿qué cambió entre la versión N y la N-1, paso por paso?"
 * without opening the raw JSON structure viewer. Mirrors ProcessVersionReviewModal's card layout
 * but has no accept/apply controls since this is purely historical (2026-11-16).
 */
export function VersionDiffViewerModal({ diff, onClose }: VersionDiffViewerModalProps) {
  const [filter, setFilter] = useState<'all' | 'added' | 'modified' | 'removed'>('all');

  const relevantChanges = diff.changes.filter((c) => c.status !== 'unchanged');
  const visibleChanges = filter === 'all' ? relevantChanges : relevantChanges.filter((c) => c.status === filter);

  const counts = {
    added: diff.changes.filter((c) => c.status === 'added').length,
    modified: diff.changes.filter((c) => c.status === 'modified').length,
    removed: diff.changes.filter((c) => c.status === 'removed').length,
  };

  return (
    <div className="fixed inset-0 z-50 flex items-center justify-center bg-black/60 p-4 backdrop-blur-sm">
      <div className="flex max-h-[92vh] w-full max-w-6xl flex-col rounded-2xl border border-slate-200 bg-white shadow-2xl dark:border-white/10 dark:bg-slate-900">
        <div className="flex items-center justify-between border-b border-slate-200 p-4 dark:border-white/10">
          <div>
            <h3 className="text-base font-bold text-slate-900 dark:text-white">
              Cambios: V{diff.fromVersion} → V{diff.toVersion}
            </h3>
            <p className="text-xs text-slate-500 dark:text-white/60">
              {counts.added} nuevos · {counts.modified} modificados · {counts.removed} eliminados ·{' '}
              {new Date(diff.archivedAtUtc).toLocaleString()}
            </p>
          </div>
          <button
            type="button"
            onClick={onClose}
            className="rounded-lg p-1.5 text-slate-400 hover:bg-slate-100 dark:hover:bg-white/10"
          >
            <X className="h-4 w-4" />
          </button>
        </div>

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
                className="rounded-xl border border-slate-200 p-3.5 dark:border-white/10"
              >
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

                {change.changeSummary && (
                  <p className="mt-2 text-xs italic text-amber-700 dark:text-amber-400">{change.changeSummary}</p>
                )}

                {change.status === 'modified' && (
                  <div className="mt-2 grid grid-cols-1 gap-2 md:grid-cols-2">
                    <div className="rounded-lg bg-rose-50/40 p-2.5 text-sm text-slate-600 dark:bg-rose-500/5 dark:text-white/60">
                      <p className="mb-1 font-bold uppercase tracking-wide text-rose-600 dark:text-rose-400">Antes (V{diff.fromVersion})</p>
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
                      <p className="mb-1 font-bold uppercase tracking-wide text-emerald-600 dark:text-emerald-400">Después (V{diff.toVersion})</p>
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

        <div className="flex justify-end border-t border-slate-200 p-3 dark:border-white/10">
          <button
            type="button"
            onClick={onClose}
            className="rounded-xl bg-slate-900 px-4 py-2 text-xs font-semibold text-white dark:bg-white dark:text-slate-900"
          >
            Cerrar
          </button>
        </div>
      </div>
    </div>
  );
}
