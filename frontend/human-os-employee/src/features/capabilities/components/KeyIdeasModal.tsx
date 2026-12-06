import { useEffect, useState } from 'react';
import { Lightbulb, Map, X, ChevronDown, ChevronUp, Network } from 'lucide-react';
import {
  getStructuredLearningKnowledgeFacts,
  type StructuredLearningKnowledgeFact,
} from '../api/structuredLearningRuntimeApi';

interface KeyIdeasModalProps {
  sectionId: string;
  isEn: boolean;
  onClose: () => void;
  /** Opens the full Knowledge Graph modal for the curious/advanced student — only offered as an
   * optional link at the very end, never shown up front with Studio jargon. */
  onViewFullMap: () => void;
}

/** Plain-language, no-jargon FactType → short label shown as a pill on each card. */
function factTypeLabel(factType: string, isEn: boolean): string {
  const normalized = factType?.toLowerCase() ?? '';
  if (normalized.includes('core')) return isEn ? 'Main point' : 'Punto principal';
  if (normalized.includes('support')) return isEn ? 'Supporting detail' : 'Detalle de apoyo';
  return isEn ? 'Point' : 'Punto';
}

/**
 * "Puntos clave" (2026-11-29, ported from Studio) — student-facing Learn plain-language view of
 * this Engram's Knowledge Facts. Deliberately avoids the jargon "Knowledge Facts"/"Knowledge
 * Graph": each fact's already-plain-language `Statement` is shown as a simple card; an optional
 * "View on the map" toggle reveals that one fact's own small chain of terms (its `GraphPath`),
 * never the whole graph. A single link at the end offers the full map for students who want to
 * go deeper.
 */
export function KeyIdeasModal({ sectionId, isEn, onClose, onViewFullMap }: KeyIdeasModalProps) {
  const [facts, setFacts] = useState<StructuredLearningKnowledgeFact[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [expandedFactId, setExpandedFactId] = useState<string | null>(null);

  useEffect(() => {
    let cancelled = false;
    setLoading(true);
    setError(null);
    getStructuredLearningKnowledgeFacts(sectionId)
      .then((response) => {
        if (cancelled) return;
        setFacts(response.KnowledgeFacts);
      })
      .catch(() => {
        if (!cancelled) {
          setError(
            isEn ? "Couldn't load this Engram's key points." : 'No se pudieron cargar los puntos clave de este Engram.'
          );
        }
      })
      .finally(() => {
        if (!cancelled) setLoading(false);
      });
    return () => {
      cancelled = true;
    };
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [sectionId]);

  return (
    <div className="fixed inset-0 z-50 flex items-center justify-center bg-black/70 p-4 backdrop-blur-sm" role="dialog" aria-modal="true" aria-label="Key points">
      <div className="max-h-[90vh] w-full max-w-3xl overflow-y-auto rounded-2xl border border-amber-200 bg-white p-4 shadow-2xl dark:border-amber-400/25 dark:bg-slate-950 sm:p-6">
        <div className="mb-4 flex items-center justify-between gap-3">
          <div>
            <p className="text-xs font-semibold uppercase tracking-[0.18em] text-amber-600 dark:text-amber-400">Engram</p>
            <h2 className="mt-1 text-lg font-semibold text-slate-900 dark:text-white">
              {isEn ? 'Key points' : 'Puntos clave'}
            </h2>
          </div>
          <button
            type="button"
            onClick={onClose}
            className="rounded-lg p-2 text-slate-500 transition hover:bg-slate-100 hover:text-slate-900 dark:text-slate-400 dark:hover:bg-white/10 dark:hover:text-white"
            aria-label={isEn ? 'Close key points' : 'Cerrar puntos clave'}
          >
            <X className="h-5 w-5" />
          </button>
        </div>

        {loading ? (
          <p className="py-8 text-center text-sm text-slate-500 dark:text-slate-400">
            {isEn ? 'Loading key points…' : 'Cargando puntos clave…'}
          </p>
        ) : error ? (
          <p className="py-8 text-center text-sm text-rose-600 dark:text-rose-300">{error}</p>
        ) : facts.length === 0 ? (
          <p className="py-8 text-center text-sm text-slate-500 dark:text-slate-400">
            {isEn ? 'No key points for this Engram yet.' : 'Aún no hay puntos clave para este Engram.'}
          </p>
        ) : (
          <div className="flex flex-col gap-3">
            {facts.map((fact) => {
              const isExpanded = expandedFactId === fact.KnowledgeFactId;
              return (
                <div
                  key={fact.KnowledgeFactId}
                  className="rounded-xl border border-amber-200 bg-amber-50/60 p-4 dark:border-amber-400/20 dark:bg-amber-500/[0.04]"
                >
                  <div className="flex items-start gap-3">
                    <Lightbulb className="mt-0.5 h-4 w-4 shrink-0 text-amber-500 dark:text-amber-300" />
                    <div className="min-w-0 flex-1">
                      <span className="mb-1 inline-block rounded-full border border-slate-200 bg-white px-2 py-0.5 text-[10px] font-semibold uppercase tracking-wide text-amber-700 dark:border-white/10 dark:bg-white/5 dark:text-amber-200/80">
                        {factTypeLabel(fact.FactType, isEn)}
                      </span>
                      <p className="text-sm leading-relaxed text-slate-800 dark:text-slate-100">{fact.Statement}</p>

                      {fact.GraphPath.length > 0 && (
                        <button
                          type="button"
                          onClick={() => setExpandedFactId(isExpanded ? null : fact.KnowledgeFactId)}
                          className="mt-2 inline-flex items-center gap-1.5 text-xs font-semibold text-amber-700 transition hover:text-amber-900 dark:text-amber-300 dark:hover:text-amber-200"
                        >
                          <Map className="h-3.5 w-3.5" />
                          {isEn ? 'View on the map' : 'Ver en el mapa'}
                          {isExpanded ? <ChevronUp className="h-3.5 w-3.5" /> : <ChevronDown className="h-3.5 w-3.5" />}
                        </button>
                      )}

                      {isExpanded && (
                        <div className="mt-3 flex flex-wrap items-center gap-1.5 rounded-lg border border-dashed border-amber-300 bg-amber-50/40 p-3 dark:border-amber-400/30 dark:bg-black/20">
                          {fact.GraphPath.map((step, i) => (
                            <div key={step.ConnectionId} className="flex items-center gap-1.5">
                              {i === 0 && (
                                <span className="rounded-full border border-amber-300 bg-white px-2.5 py-1 text-xs font-semibold text-amber-900 dark:border-amber-400/30 dark:bg-amber-500/10 dark:text-amber-100">
                                  {step.SourceEntityName}
                                </span>
                              )}
                              <span className="text-xs text-slate-500 dark:text-slate-400">→ {step.RelationshipLabel} →</span>
                              <span className="rounded-full border border-amber-300 bg-white px-2.5 py-1 text-xs font-semibold text-amber-900 dark:border-amber-400/30 dark:bg-amber-500/10 dark:text-amber-100">
                                {step.TargetEntityName}
                              </span>
                            </div>
                          ))}
                        </div>
                      )}
                    </div>
                  </div>
                </div>
              );
            })}
          </div>
        )}

        <div className="mt-5 flex justify-center">
          <button
            type="button"
            onClick={onViewFullMap}
            className="inline-flex items-center gap-1.5 text-xs font-semibold text-slate-500 underline-offset-2 transition hover:text-slate-900 hover:underline dark:text-slate-400 dark:hover:text-white"
          >
            <Network className="h-3.5 w-3.5" />
            {isEn ? "View this Engram's full map" : 'Ver el mapa completo de este Engram'}
          </button>
        </div>
      </div>
    </div>
  );
}
