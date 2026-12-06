import { useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Sparkles, Globe, Loader2, X } from 'lucide-react';
import {
  getStructuredLearningDocumentEntities,
  getOrGenerateStructuredLearningEntityDefinition,
  type StructuredLearningDocumentEntity,
} from '../lib/api/structuredLearningApi';
import { getNodeKind, NODE_KIND_STYLES } from './KnowledgeGraphSection';

interface EntityGlossaryModalProps {
  documentId: string;
  sectionId: string;
  onClose: () => void;
}

/**
 * "¿Qué estás aprendiendo?" (2026-11-28) — student-facing Learn/Real entity glossary. Shows
 * every Knowledge Graph entity mentioned in THIS Engram as a clickable chip/card; clicking one
 * shows its cached definition instantly, or generates+caches one on first click (tenant-wide,
 * reused forever after by any other Engram). A "Web IQ" toggle lets the student opt into live
 * Bing-grounded research for an extra-enriched first-time definition.
 */
export function EntityGlossaryModal({ documentId, sectionId, onClose }: EntityGlossaryModalProps) {
  const { i18n } = useTranslation();
  const isSpanish = i18n.language?.startsWith('es');
  const [entities, setEntities] = useState<StructuredLearningDocumentEntity[]>([]);
  const [loading, setLoading] = useState(true);
  const [selectedEntityId, setSelectedEntityId] = useState<string | null>(null);
  const [definitions, setDefinitions] = useState<Record<string, string>>({});
  const [citationsByEntity, setCitationsByEntity] = useState<Record<string, string[]>>({});
  const [generatingEntityId, setGeneratingEntityId] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [useWebSearch, setUseWebSearch] = useState(false);

  useEffect(() => {
    let cancelled = false;
    setLoading(true);
    getStructuredLearningDocumentEntities(documentId)
      .then((allEntities) => {
        if (cancelled) return;
        const sectionEntities = allEntities
          .filter((e) => e.Occurrences.some((o) => o.EngramId === sectionId))
          .sort((a, b) => a.CanonicalName.localeCompare(b.CanonicalName));
        setEntities(sectionEntities);
        const initialDefinitions: Record<string, string> = {};
        for (const entity of sectionEntities) {
          if (entity.Description?.trim()) initialDefinitions[entity.EntityId] = entity.Description;
        }
        setDefinitions(initialDefinitions);
      })
      .finally(() => {
        if (!cancelled) setLoading(false);
      });
    return () => {
      cancelled = true;
    };
  }, [documentId, sectionId]);

  const handleSelectEntity = async (entity: StructuredLearningDocumentEntity) => {
    setSelectedEntityId(entity.EntityId);
    setError(null);
    if (definitions[entity.EntityId]) return;

    setGeneratingEntityId(entity.EntityId);
    try {
      const result = await getOrGenerateStructuredLearningEntityDefinition(entity.EntityId, sectionId, useWebSearch);
      setDefinitions((prev) => ({ ...prev, [entity.EntityId]: result.Definition }));
      if (result.Citations.length > 0) {
        setCitationsByEntity((prev) => ({ ...prev, [entity.EntityId]: result.Citations }));
      }
    } catch {
      setError(
        isSpanish
          ? 'No se pudo generar la definición de este término. Intenta de nuevo.'
          : "Couldn't generate a definition for this term. Please try again."
      );
    } finally {
      setGeneratingEntityId(null);
    }
  };

  const selectedEntity = entities.find((e) => e.EntityId === selectedEntityId) ?? null;

  return (
    <div className="fixed inset-0 z-50 flex items-center justify-center bg-black/70 p-4 backdrop-blur-sm" role="dialog" aria-modal="true" aria-label="Entity glossary">
      <div className="max-h-[90vh] w-full max-w-4xl overflow-y-auto rounded-2xl border border-fuchsia-400/25 bg-slate-950 p-4 shadow-2xl sm:p-6">
        <div className="mb-4 flex items-center justify-between gap-3">
          <div>
            <p className="text-xs font-semibold uppercase tracking-[0.18em] text-fuchsia-400">
              {isSpanish ? 'Glosario del Engram' : 'Engram glossary'}
            </p>
            <h2 className="mt-1 text-lg font-semibold text-white">
              {isSpanish ? '¿Qué estás aprendiendo?' : 'What are you learning?'}
            </h2>
          </div>
          <button
            type="button"
            onClick={onClose}
            className="rounded-lg p-2 text-slate-400 transition hover:bg-white/10 hover:text-white"
            aria-label={isSpanish ? 'Cerrar glosario' : 'Close glossary'}
          >
            <X className="h-5 w-5" />
          </button>
        </div>

        <label className="mb-4 flex w-fit cursor-pointer items-center gap-2 rounded-lg border border-teal-400/30 bg-teal-500/10 px-3 py-1.5 text-xs font-semibold text-teal-200">
          <input type="checkbox" checked={useWebSearch} onChange={(e) => setUseWebSearch(e.target.checked)} className="h-3.5 w-3.5 accent-teal-400" />
          <Globe className="h-3.5 w-3.5" />
          {isSpanish ? 'Usar Web IQ para términos nuevos' : 'Use Web IQ for new terms'}
        </label>

        {loading ? (
          <p className="py-8 text-center text-sm text-slate-400">{isSpanish ? 'Cargando términos…' : 'Loading terms…'}</p>
        ) : entities.length === 0 ? (
          <p className="py-8 text-center text-sm text-slate-400">
            {isSpanish ? 'Aún no hay términos identificados para este Engram.' : 'No terms identified for this Engram yet.'}
          </p>
        ) : (
          <div className="flex flex-wrap gap-2">
            {entities.map((entity) => {
              const kind = getNodeKind(entity.EntityType);
              const isSelected = selectedEntityId === entity.EntityId;
              return (
                <button
                  key={entity.EntityId}
                  type="button"
                  onClick={() => handleSelectEntity(entity)}
                  className={`rounded-full border px-3 py-1.5 text-xs font-semibold transition ${NODE_KIND_STYLES[kind]} ${
                    isSelected ? 'ring-2 ring-fuchsia-400/70' : 'hover:brightness-125'
                  }`}
                >
                  {entity.CanonicalName}
                </button>
              );
            })}
          </div>
        )}

        {selectedEntity && (
          <div className="mt-5 rounded-xl border border-fuchsia-400/20 bg-fuchsia-500/[0.05] p-4">
            <div className="flex items-center gap-2">
              <Sparkles className="h-4 w-4 text-fuchsia-300" />
              <h3 className="text-sm font-semibold text-white">{selectedEntity.CanonicalName}</h3>
              <span className="rounded-full border border-white/10 bg-white/5 px-2 py-0.5 text-[10px] uppercase tracking-wide text-slate-400">
                {selectedEntity.EntityType}
              </span>
            </div>
            <div className="mt-2 text-sm leading-relaxed text-slate-200">
              {generatingEntityId === selectedEntity.EntityId ? (
                <p className="flex items-center gap-2 text-slate-400">
                  <Loader2 className="h-4 w-4 animate-spin" />
                  {isSpanish ? 'Generando definición…' : 'Generating definition…'}
                </p>
              ) : error ? (
                <p className="text-rose-300">{error}</p>
              ) : (
                <p>{definitions[selectedEntity.EntityId] ?? ''}</p>
              )}
            </div>
            {citationsByEntity[selectedEntity.EntityId]?.length ? (
              <div className="mt-3 flex flex-wrap gap-1.5 text-[10px] text-teal-300/80">
                <Globe className="h-3 w-3" />
                {citationsByEntity[selectedEntity.EntityId].join(' · ')}
              </div>
            ) : null}
          </div>
        )}
      </div>
    </div>
  );
}
