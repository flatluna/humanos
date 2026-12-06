import { ExternalLink, BookOpen, GraduationCap } from 'lucide-react';
import type { CrossCourseEntityItem, CrossCourseEntityOccurrence } from './api/crossCourseEntitiesApi';

export interface EntityDetailPanelProps {
  entity: CrossCourseEntityItem | null;
  isEn: boolean;
  onOpenEngram: (occ: CrossCourseEntityOccurrence) => void;
}

/** Shared "entity detail" card — occurrences grouped by course, each with a
 * verbatim quote and a "View Engram" button that opens the engram in the
 * existing EngramDetailPanel modal. Used by both the list view and the
 * knowledge graph view (compact and fullscreen) so selecting an entity
 * always looks and behaves the same regardless of which view found it. */
export function EntityDetailPanel({ entity, isEn, onOpenEngram }: EntityDetailPanelProps) {
  if (!entity) {
    return (
      <div className="rounded-3xl border border-slate-200 dark:border-white/10 bg-slate-50 dark:bg-slate-900/40 p-12 text-center text-sm text-slate-500">
        {isEn
          ? 'Select an entity to view its occurrences and verbatim source quotes.'
          : 'Selecciona una entidad para ver sus apariciones y citas textuales de origen.'}
      </div>
    );
  }

  return (
    <div className="rounded-3xl border border-slate-200 dark:border-white/10 bg-white dark:bg-slate-900/70 p-6 sm:p-7 shadow-lg space-y-6">
      <div className="flex flex-col gap-3 sm:flex-row sm:items-start sm:justify-between border-b border-slate-200 dark:border-white/10 pb-5">
        <div className="space-y-2">
          <div className="flex items-center gap-2">
            <span className="rounded-lg bg-sky-500/15 px-2.5 py-1 text-xs font-semibold uppercase tracking-wider text-sky-700 dark:text-sky-300 border border-sky-500/30">
              {entity.entityType || 'Entity'}
            </span>
          </div>
          <h2 className="text-xl sm:text-2xl font-bold text-slate-900 dark:text-white">{entity.canonicalName}</h2>
          {entity.description && (
            <p className="text-sm text-slate-600 dark:text-slate-300 leading-relaxed">{entity.description}</p>
          )}
        </div>
        <div className="shrink-0 rounded-2xl bg-sky-500/10 dark:bg-sky-500/15 border border-sky-500/20 p-4 text-center sm:text-right min-w-[130px]">
          <div className="text-3xl sm:text-4xl font-extrabold text-sky-600 dark:text-sky-400">
            {entity.totalOccurrences}
          </div>
          <div className="text-xs text-slate-600 dark:text-slate-400 font-medium">
            {isEn ? 'total citations' : 'menciones en total'}
          </div>
          <div className="mt-1 text-[11px] text-purple-700 dark:text-purple-300 font-semibold">
            {entity.distinctCoursesCount} {isEn ? 'crossed courses' : 'cursos cruzados'}
          </div>
        </div>
      </div>

      <div>
        <h3 className="text-xs font-semibold uppercase tracking-wider text-slate-500 dark:text-slate-400 mb-4">
          {isEn ? 'Occurrences by Course & Engram' : 'Apariciones por Curso y Engrama'}
        </h3>
        <div className="space-y-6">
          {Array.from(new Set(entity.occurrences.map((o) => o.courseId))).map((courseId) => {
            const courseOccs = entity.occurrences.filter((o) => o.courseId === courseId);
            const courseName = courseOccs[0]?.courseName ?? 'Course';
            return (
              <div
                key={courseId}
                className="rounded-2xl border border-slate-200 dark:border-white/10 bg-slate-50 dark:bg-slate-950/60 p-4 sm:p-5"
              >
                <div className="flex items-center justify-between border-b border-slate-200 dark:border-white/10 pb-3 mb-3">
                  <div className="flex items-center gap-2">
                    <GraduationCap className="h-4 w-4 text-purple-600 dark:text-purple-400" />
                    <span className="font-bold text-slate-900 dark:text-white text-sm sm:text-base">
                      {courseName}
                    </span>
                  </div>
                  <span className="text-xs text-sky-700 dark:text-sky-300 font-bold bg-sky-100 dark:bg-sky-500/10 px-2.5 py-0.5 rounded-full border border-sky-300/60 dark:border-sky-500/20">
                    {courseOccs.length} {courseOccs.length === 1 ? (isEn ? 'citation' : 'aparición') : isEn ? 'citations' : 'apariciones'}
                  </span>
                </div>
                <div className="space-y-3">
                  {courseOccs.map((occ, idx) => (
                    <div
                      key={`${occ.engramId}-${idx}`}
                      className="rounded-xl border border-slate-200/80 dark:border-white/5 bg-white dark:bg-white/[0.02] p-3.5 transition-colors hover:border-slate-300 dark:hover:border-white/10"
                    >
                      <div className="flex items-start justify-between gap-3">
                        <button
                          type="button"
                          onClick={() => onOpenEngram(occ)}
                          className="group flex items-start gap-2.5 text-left text-xs sm:text-sm font-semibold text-slate-800 dark:text-slate-200 hover:text-sky-600 dark:hover:text-white cursor-pointer"
                        >
                          <BookOpen className="h-4 w-4 shrink-0 text-emerald-600 dark:text-emerald-400 mt-0.5 group-hover:scale-110 transition-transform" />
                          <div>
                            <span className="group-hover:text-sky-600 dark:group-hover:text-sky-300 transition-colors">
                              {occ.engramTitle}
                            </span>
                            {occ.chapterTitle && (
                              <div className="text-[11px] font-normal text-slate-500 dark:text-slate-400">
                                {occ.chapterTitle}
                              </div>
                            )}
                          </div>
                        </button>
                        <button
                          type="button"
                          onClick={() => onOpenEngram(occ)}
                          className="shrink-0 inline-flex items-center gap-1 rounded-lg bg-purple-50 dark:bg-purple-500/10 px-2.5 py-1 text-[11px] font-semibold text-purple-700 dark:text-purple-300 hover:bg-purple-100 dark:hover:bg-purple-500/20 transition cursor-pointer"
                        >
                          <span>{isEn ? 'View Engram' : 'Ver Engrama'}</span>
                          <ExternalLink className="h-3 w-3" />
                        </button>
                      </div>
                      {occ.sourceText && (
                        <div className="mt-2.5 rounded-lg bg-slate-100 dark:bg-black/40 p-3 border-l-2 border-sky-500 text-xs italic text-slate-700 dark:text-slate-300 leading-relaxed">
                          "{occ.sourceText}"
                        </div>
                      )}
                    </div>
                  ))}
                </div>
              </div>
            );
          })}
        </div>
      </div>
    </div>
  );
}
