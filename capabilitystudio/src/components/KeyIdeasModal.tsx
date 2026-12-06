import { useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Lightbulb, Map, X, ChevronDown, ChevronUp, Network } from 'lucide-react';
import {
  getStructuredLearningKnowledgeFacts,
  type StructuredLearningKnowledgeFact,
} from '../lib/api/structuredLearningApi';

interface KeyIdeasModalProps {
  sectionId: string;
  onClose: () => void;
  /** Opens the full Knowledge Graph modal for the curious/advanced student — only offered as an
   * optional link at the very end, never shown up front with Studio jargon. */
  onViewFullMap: () => void;
}

/** Plain-language, no-jargon FactType → short label shown as a pill on each card. */
function factTypeLabel(factType: string, isSpanish: boolean): string {
  const normalized = factType?.toLowerCase() ?? '';
  if (normalized.includes('core')) return isSpanish ? 'Punto principal' : 'Main point';
  if (normalized.includes('support')) return isSpanish ? 'Detalle de apoyo' : 'Supporting detail';
  return isSpanish ? 'Punto' : 'Point';
}

/**
 * "Ideas clave" (2026-11-29) — student-facing Learn/Real plain-language view of this Engram's
 * Knowledge Facts. Deliberately avoids the Studio jargon "Knowledge Facts"/"Knowledge Graph":
 * each fact's already-plain-language `Statement` is shown as a simple card; an optional
 * "Ver en el mapa" toggle reveals that one fact's own small chain of terms (its `GraphPath`),
 * never the whole graph. A single link at the end offers the full map for students who want to
 * go deeper.
 */
export function KeyIdeasModal({ sectionId, onClose, onViewFullMap }: KeyIdeasModalProps) {
  const { i18n } = useTranslation();
  const isSpanish = i18n.language?.startsWith('es');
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
            isSpanish
              ? 'No se pudieron cargar los puntos clave de este Engram.'
              : "Couldn't load this Engram's key points."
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
      <div className="max-h-[90vh] w-full max-w-3xl overflow-y-auto rounded-2xl border border-indigo-400/25 bg-slate-950 p-4 shadow-2xl sm:p-6">
        <div className="mb-4 flex items-center justify-between gap-3">
          <div>
            <p className="text-xs font-semibold uppercase tracking-[0.18em] text-indigo-300">
              {isSpanish ? 'Engram' : 'Engram'}
            </p>
            <h2 className="mt-1 text-lg font-semibold text-white">
              {isSpanish ? 'Puntos clave' : 'Key points'}
            </h2>
          </div>
          <button
            type="button"
            onClick={onClose}
            className="rounded-lg p-2 text-slate-400 transition hover:bg-white/10 hover:text-white"
            aria-label={isSpanish ? 'Cerrar puntos clave' : 'Close key points'}
          >
            <X className="h-5 w-5" />
          </button>
        </div>

        {loading ? (
          <p className="py-8 text-center text-sm text-slate-400">
            {isSpanish ? 'Cargando puntos clave…' : 'Loading key points…'}
          </p>
        ) : error ? (
          <p className="py-8 text-center text-sm text-rose-300">{error}</p>
        ) : facts.length === 0 ? (
          <p className="py-8 text-center text-sm text-slate-400">
            {isSpanish ? 'Aún no hay puntos clave para este Engram.' : 'No key points for this Engram yet.'}
          </p>
        ) : (
          <div className="flex flex-col gap-3">
            {facts.map((fact) => {
              const isExpanded = expandedFactId === fact.KnowledgeFactId;
              return (
                <div
                  key={fact.KnowledgeFactId}
                  className="rounded-xl border border-indigo-400/20 bg-indigo-500/[0.04] p-4"
                >
                  <div className="flex items-start gap-3">
                    <Lightbulb className="mt-0.5 h-4 w-4 shrink-0 text-indigo-300" />
                    <div className="min-w-0 flex-1">
                      <span className="mb-1 inline-block rounded-full border border-white/10 bg-white/5 px-2 py-0.5 text-[10px] font-semibold uppercase tracking-wide text-indigo-200/80">
                        {factTypeLabel(fact.FactType, isSpanish)}
                      </span>
                      <p className="text-sm leading-relaxed text-slate-100">{fact.Statement}</p>

                      {fact.GraphPath.length > 0 && (
                        <button
                          type="button"
                          onClick={() => setExpandedFactId(isExpanded ? null : fact.KnowledgeFactId)}
                          className="mt-2 inline-flex items-center gap-1.5 text-xs font-semibold text-indigo-300 transition hover:text-indigo-200"
                        >
                          <Map className="h-3.5 w-3.5" />
                          {isSpanish ? 'Ver en el mapa' : 'View on the map'}
                          {isExpanded ? <ChevronUp className="h-3.5 w-3.5" /> : <ChevronDown className="h-3.5 w-3.5" />}
                        </button>
                      )}

                      {isExpanded && (
                        <div className="mt-3 flex flex-wrap items-center gap-1.5 rounded-lg border border-dashed border-indigo-400/30 bg-black/20 p-3">
                          {fact.GraphPath.map((step, i) => (
                            <div key={step.ConnectionId} className="flex items-center gap-1.5">
                              {i === 0 && (
                                <span className="rounded-full border border-indigo-400/30 bg-indigo-500/10 px-2.5 py-1 text-xs font-semibold text-indigo-100">
                                  {step.SourceEntityName}
                                </span>
                              )}
                              <span className="text-xs text-slate-400">→ {step.RelationshipLabel} →</span>
                              <span className="rounded-full border border-indigo-400/30 bg-indigo-500/10 px-2.5 py-1 text-xs font-semibold text-indigo-100">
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
            className="inline-flex items-center gap-1.5 text-xs font-semibold text-slate-400 underline-offset-2 transition hover:text-white hover:underline"
          >
            <Network className="h-3.5 w-3.5" />
            {isSpanish ? 'Ver el mapa completo de este Engram' : 'View this Engram\'s full map'}
          </button>
        </div>
      </div>
    </div>
  );
}
