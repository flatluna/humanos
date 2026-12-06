import { useEffect, useState } from 'react';
import { Sparkles, Globe, Loader2, X } from 'lucide-react';
import {
  getStructuredLearningDocumentEntities,
  getOrGenerateStructuredLearningEntityDefinition,
  type StructuredLearningDocumentEntity,
} from '../api/structuredLearningRuntimeApi';

interface EntityGlossaryModalProps {
  documentId: string;
  sectionId: string;
  isEn: boolean;
  onClose: () => void;
}

/**
 * "¿Qué estás aprendiendo?" (2026-11-29, ported from Studio) — student-facing Learn entity
 * glossary. Shows every Knowledge Graph entity mentioned in THIS Engram as a clickable chip;
 * clicking one shows its cached definition instantly, or generates+caches one on first click
 * (tenant-wide, reused forever after by any other Engram/course). A "Web IQ" toggle lets the
 * student opt into live Bing-grounded research for an extra-enriched first-time definition.
 */
export function EntityGlossaryModal({ documentId, sectionId, isEn, onClose }: EntityGlossaryModalProps) {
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
        isEn
          ? "Couldn't generate a definition for this term. Please try again."
          : 'No se pudo generar la definición de este término. Intenta de nuevo.'
      );
    } finally {
      setGeneratingEntityId(null);
    }
  };

  const selectedEntity = entities.find((e) => e.EntityId === selectedEntityId) ?? null;

  return (
    <div className="fixed inset-0 z-50 flex items-center justify-center bg-black/70 p-4 backdrop-blur-sm" role="dialog" aria-modal="true" aria-label="Entity glossary">
      <div className="max-h-[90vh] w-full max-w-4xl overflow-y-auto rounded-2xl border border-indigo-200 bg-white p-4 shadow-2xl dark:border-fuchsia-400/25 dark:bg-slate-950 sm:p-6">
        <div className="mb-4 flex items-center justify-between gap-3">
          <div>
            <p className="text-xs font-semibold uppercase tracking-[0.18em] text-indigo-600 dark:text-fuchsia-400">
              {isEn ? 'Engram glossary' : 'Glosario del Engram'}
            </p>
            <h2 className="mt-1 text-lg font-semibold text-slate-900 dark:text-white">
              {isEn ? 'What are you learning?' : '¿Qué estás aprendiendo?'}
            </h2>
          </div>
          <button
            type="button"
            onClick={onClose}
            className="rounded-lg p-2 text-slate-500 transition hover:bg-slate-100 hover:text-slate-900 dark:text-slate-400 dark:hover:bg-white/10 dark:hover:text-white"
            aria-label={isEn ? 'Close glossary' : 'Cerrar glosario'}
          >
            <X className="h-5 w-5" />
          </button>
        </div>

        <label className="mb-4 flex w-fit cursor-pointer items-center gap-2 rounded-lg border border-teal-200 bg-teal-50 px-3 py-1.5 text-xs font-semibold text-teal-800 dark:border-teal-400/30 dark:bg-teal-500/10 dark:text-teal-200">
          <input type="checkbox" checked={useWebSearch} onChange={(e) => setUseWebSearch(e.target.checked)} className="h-3.5 w-3.5 accent-teal-500" />
          <Globe className="h-3.5 w-3.5" />
          {isEn ? 'Use Web IQ for new terms' : 'Usar Web IQ para términos nuevos'}
        </label>

        {loading ? (
          <p className="py-8 text-center text-sm text-slate-500 dark:text-slate-400">{isEn ? 'Loading terms…' : 'Cargando términos…'}</p>
        ) : entities.length === 0 ? (
          <p className="py-8 text-center text-sm text-slate-500 dark:text-slate-400">
            {isEn ? 'No terms identified for this Engram yet.' : 'Aún no hay términos identificados para este Engram.'}
          </p>
        ) : (
          <div className="flex flex-wrap gap-2">
            {entities.map((entity) => {
              const isSelected = selectedEntityId === entity.EntityId;
              return (
                <button
                  key={entity.EntityId}
                  type="button"
                  onClick={() => handleSelectEntity(entity)}
                  className={`rounded-full border px-3 py-1.5 text-xs font-semibold transition ${
                    isSelected
                      ? 'border-fuchsia-400 bg-fuchsia-100 text-fuchsia-800 ring-2 ring-fuchsia-300 dark:border-fuchsia-400/70 dark:bg-fuchsia-500/10 dark:text-fuchsia-200 dark:ring-fuchsia-400/70'
                      : 'border-slate-200 bg-slate-50 text-slate-700 hover:border-fuchsia-300 hover:bg-fuchsia-50 dark:border-white/10 dark:bg-white/5 dark:text-slate-200 dark:hover:border-fuchsia-400/50 dark:hover:bg-fuchsia-500/10'
                  }`}
                >
                  {entity.CanonicalName}
                </button>
              );
            })}
          </div>
        )}

        {selectedEntity && (
          <div className="mt-5 rounded-xl border border-fuchsia-200 bg-fuchsia-50/60 p-4 dark:border-fuchsia-400/20 dark:bg-fuchsia-500/[0.05]">
            <div className="flex items-center gap-2">
              <Sparkles className="h-4 w-4 text-fuchsia-500 dark:text-fuchsia-300" />
              <h3 className="text-sm font-semibold text-slate-900 dark:text-white">{selectedEntity.CanonicalName}</h3>
              <span className="rounded-full border border-slate-200 bg-white px-2 py-0.5 text-[10px] uppercase tracking-wide text-slate-500 dark:border-white/10 dark:bg-white/5 dark:text-slate-400">
                {selectedEntity.EntityType}
              </span>
            </div>
            <div className="mt-2 text-sm leading-relaxed text-slate-800 dark:text-slate-200">
              {generatingEntityId === selectedEntity.EntityId ? (
                <p className="flex items-center gap-2 text-slate-500 dark:text-slate-400">
                  <Loader2 className="h-4 w-4 animate-spin" />
                  {isEn ? 'Generating definition…' : 'Generando definición…'}
                </p>
              ) : error ? (
                <p className="text-rose-600 dark:text-rose-300">{error}</p>
              ) : (
                <p>{definitions[selectedEntity.EntityId] ?? ''}</p>
              )}
            </div>
            {citationsByEntity[selectedEntity.EntityId]?.length ? (
              <div className="mt-3 flex flex-wrap gap-1.5 text-[10px] text-teal-700 dark:text-teal-300/80">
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
