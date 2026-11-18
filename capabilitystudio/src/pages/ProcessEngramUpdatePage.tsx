import { useEffect, useRef, useState } from 'react';
import { Link, useParams, useSearchParams } from 'react-router-dom';
import { ArrowLeft, PlusCircle, MinusCircle, PencilLine, Loader2, RefreshCw, CheckCircle2, AlertTriangle, Flag, Sparkles, FileText, Columns2, Circle } from 'lucide-react';
import { useTranslation } from 'react-i18next';
import {
  getProcessEngramUpdateImpact,
  applyProcessEngramFase1Updates,
  getProcessEngramUpdateImpactV2,
  getProcessDocumentPdfUrl,
  getProcessDocumentVersionPdfUrl,
  getProcessStudioCourseVersionTimeline,
  type ProcessEngramUpdateImpactDto,
  type ProcessEngramUpdateImpactV2Dto,
  type EngramUpdateImpactSectionDto,
  type ProcessVersionTimelineDto,
} from '../lib/api/processDocumentsApi';
import { getStructuredLearningPedagogyStatus, type StructuredLearningPedagogyRunStatus } from '../lib/api/structuredLearningApi';
import { useAuth } from '../auth/AuthContext';
import { DEFAULT_STUDIO_TENANT_ID } from '../lib/api/pdfPipelineApi';
import LoadingSpinner from '../components/LoadingSpinner';
import PdfPagesViewer from '../components/PdfPagesViewer';

const V2_STATUS_CONFIG: Record<
  EngramUpdateImpactSectionDto['Classification'],
  { icon: typeof PlusCircle; label: string; badgeClass: string }
> = {
  modified: { icon: PencilLine, label: 'Modificado', badgeClass: 'bg-amber-500/15 text-amber-300 border-amber-500/30' },
  removed: { icon: MinusCircle, label: 'Eliminado', badgeClass: 'bg-rose-500/15 text-rose-300 border-rose-500/30' },
  unchanged: { icon: CheckCircle2, label: 'Sin cambios', badgeClass: 'bg-white/5 text-white/60 border-white/10' },
};

/**
 * "Mega challenge" review screen: when a course's business process has moved on (gap detected on the
 * course detail page's version timeline), this page shows the old vs new process version, every
 * step-level change between them (git-style added/modified/removed, reusing the same archived diff
 * records Enterprise already shows), and exactly which Engrams (course sections) are affected — then
 * lets the reviewer trigger the existing stale-regeneration pipeline in one click (2026-11-18).
 */
export default function ProcessEngramUpdatePage() {
  const { t } = useTranslation();
  const { user } = useAuth();
  const effectiveTenantId = user?.tenantId ?? DEFAULT_STUDIO_TENANT_ID;
  const { documentId } = useParams<{ documentId: string }>();
  // The route param is the STUDIO document id; the update-impact API needs the underlying
  // business-PROCESS document id instead, passed as a query param by the banner link on the
  // course detail page (which already resolved it via the course's matched company skill).
  const [searchParams] = useSearchParams();
  const processDocumentId = searchParams.get('processDocumentId');
  const [impact, setImpact] = useState<ProcessEngramUpdateImpactDto | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [regenerating, setRegenerating] = useState(false);
  const [regenerateResult, setRegenerateResult] = useState<number | null>(null);
  // Per-Engram apply state: lets the reviewer run the update one Engram at a time, for a hand-picked
  // selection, or for everything pending at once — instead of being forced into an all-or-nothing click.
  const [applyingSectionId, setApplyingSectionId] = useState<string | null>(null);
  const [applyingSelected, setApplyingSelected] = useState(false);
  const [selectedSectionIds, setSelectedSectionIds] = useState<Set<string>>(new Set());
  const toggleSectionSelected = (sectionId: string) =>
    setSelectedSectionIds((prev) => {
      const next = new Set(prev);
      if (next.has(sectionId)) next.delete(sectionId);
      else next.add(sectionId);
      return next;
    });

  // Live progress of the pedagogy run kicked off by the apply — the SAME run/poll mechanism Step 3
  // of "Create Knowledge from PDF" uses, so the overlay shows the real current step (not a fake
  // generic spinner) while the full-screen lock is up (2026-11-18).
  const [pedagogyRun, setPedagogyRun] = useState<StructuredLearningPedagogyRunStatus | null>(null);
  const [knowledgeGraphFlags, setKnowledgeGraphFlags] = useState<{ entities: boolean; connections: boolean } | null>(null);
  const pedagogyPollCancelledRef = useRef(false);

  // Polls a just-started pedagogy run every 1.5s, updating pedagogyRun on every tick so the overlay's
  // step list reflects the real backend state, and resolves only once the run reaches a terminal
  // stage (Completed/Failed) — the caller awaits this before unblocking the screen / refreshing data.
  async function waitForPedagogyRun(runId: string): Promise<StructuredLearningPedagogyRunStatus | null> {
    while (!pedagogyPollCancelledRef.current) {
      try {
        const status = await getStructuredLearningPedagogyStatus(runId);
        if (pedagogyPollCancelledRef.current) return status;
        setPedagogyRun(status);
        if (status.Stage !== 'Running') return status;
      } catch {
        return null; // best-effort — the apply() flow still unblocks even if polling itself fails
      }
      await new Promise((resolve) => setTimeout(resolve, 1500));
    }
    return null;
  }

  useEffect(() => {
    return () => {
      pedagogyPollCancelledRef.current = true;
    };
  }, []);

  // Fase 1 (vector + LLM arbiter) preview — a separate, read-only classification of the same
  // Engrams, loaded alongside the existing title/chapter-diff based impact above.
  const [impactV2, setImpactV2] = useState<ProcessEngramUpdateImpactV2Dto | null>(null);
  const [loadingV2, setLoadingV2] = useState(true);
  const [errorV2, setErrorV2] = useState<string | null>(null);
  const [recheckingSectionId, setRecheckingSectionId] = useState<string | null>(null);
  // Which Fase-1 rows have their Antes/Después (before/after) detail expanded — per Engram, so the
  // reviewer can see exactly what they're approving instead of trusting the classification label alone.
  const [expandedDiffKeys, setExpandedDiffKeys] = useState<Set<string>>(new Set());
  const toggleDiff = (key: string) =>
    setExpandedDiffKeys((prev) => {
      const next = new Set(prev);
      if (next.has(key)) next.delete(key);
      else next.add(key);
      return next;
    });

  // Side-by-side PDF comparison: lets the reviewer physically open both the PDF that generated the
  // course's Engrams and the new/current PDF being analyzed, so they feel comfortable approving the
  // change instead of trusting the diff text alone. Lazy-rendered (only after the user asks for it)
  // since embedding two PDFs is heavy.
  const [showPdfCompare, setShowPdfCompare] = useState(false);
  const [oldPdfAvailable, setOldPdfAvailable] = useState<'checking' | 'yes' | 'no'>('checking');
  // The "old PDF" for a physical side-by-side comparison must be the course's actual CREATION
  // version (the one the Studio content was really first written from), not impact.OldVersion
  // (which mirrors StudioCourseGeneratedFromVersion and can be stale/wrong on legacy/test data — e.g.
  // it can equal the current version even though the archived v1.0 PDF is the real original). The
  // version-timeline endpoint already does this inference correctly for the course detail page.
  const [timeline, setTimeline] = useState<ProcessVersionTimelineDto | null>(null);

  useEffect(() => {
    if (!processDocumentId) {
      setLoading(false);
      setError('No se encontró el proceso de negocio asociado a este curso.');
      return;
    }
    let cancelled = false;
    setLoading(true);
    getProcessEngramUpdateImpact(processDocumentId)
      .then((data) => { if (!cancelled) setImpact(data); })
      .catch((err) => { if (!cancelled) setError(err instanceof Error ? err.message : 'No se pudo cargar el impacto del cambio.'); })
      .finally(() => { if (!cancelled) setLoading(false); });
    return () => { cancelled = true; };
  }, [processDocumentId]);

  useEffect(() => {
    if (!processDocumentId) return;
    let cancelled = false;
    getProcessStudioCourseVersionTimeline(processDocumentId)
      .then((data) => { if (!cancelled) setTimeline(data); })
      .catch(() => { /* non-critical: PDF compare just falls back to impact.OldVersion/NewVersion */ });
    return () => { cancelled = true; };
  }, [processDocumentId]);

  const pdfOldVersion = timeline?.CreationVersion ?? impact?.OldVersion ?? null;
  const pdfNewVersion = timeline?.CurrentVersion ?? impact?.NewVersion ?? null;

  // Probe whether the OLD version's PDF was actually archived before rendering it in an <iframe> —
  // legacy courses can be missing it (e.g. VersionSourcePdfNotFound), in which case we show a clear
  // explanation instead of a raw JSON error inside the viewer.
  useEffect(() => {
    if (!showPdfCompare || !processDocumentId || !pdfOldVersion) return;
    let cancelled = false;
    setOldPdfAvailable('checking');
    // GET, not HEAD: the backend's HttpTrigger only declares the "get" method, so a HEAD request
    // never reaches the handler (Functions routing 404s it before our code runs) even though the
    // archived PDF genuinely exists. Cancel the body read immediately since we only need the headers.
    fetch(getProcessDocumentVersionPdfUrl(processDocumentId, pdfOldVersion, effectiveTenantId), { method: 'GET' })
      .then((res) => {
        if (cancelled) return;
        const contentType = res.headers.get('content-type') ?? '';
        res.body?.cancel().catch(() => {});
        setOldPdfAvailable(res.ok && contentType.includes('pdf') ? 'yes' : 'no');
      })
      .catch(() => { if (!cancelled) setOldPdfAvailable('no'); });
    return () => { cancelled = true; };
  }, [showPdfCompare, processDocumentId, pdfOldVersion, effectiveTenantId]);

  useEffect(() => {
    if (!processDocumentId) {
      setLoadingV2(false);
      return;
    }
    let cancelled = false;
    setLoadingV2(true);
    getProcessEngramUpdateImpactV2(processDocumentId)
      .then((data) => { if (!cancelled) setImpactV2(data); })
      .catch((err) => { if (!cancelled) setErrorV2(err instanceof Error ? err.message : 'No se pudo cargar la vista previa por vectores/IA.'); })
      .finally(() => { if (!cancelled) setLoadingV2(false); });
    return () => { cancelled = true; };
  }, [processDocumentId]);

  // Shared "apply" core: sends back the EXACT Fase 1 text/images already shown in the Antes/Después
  // preview (never re-derived server-side) so the same "Create Knowledge from PDF" / Studio edit-mode
  // pipeline (pedagogy orchestrator, course's own language/config) regenerates exactly what the
  // reviewer approved. Used by all three reviewer flows: one Engram at a time, a hand-picked
  // selection, or everything pending.
  async function applySections(sectionIds: string[]) {
    if (!processDocumentId || sectionIds.length === 0) return;
    const sectionById = new Map((impactV2?.Sections ?? []).map((s) => [s.SectionId, s]));
    const updates = sectionIds
      .map((id) => sectionById.get(id))
      .filter((s): s is EngramUpdateImpactSectionDto => !!s && !!s.NewText)
      .map((s) => ({ sectionId: s.SectionId, newText: s.NewText!, newStepImages: s.NewStepImages ?? [] }));
    if (updates.length === 0) return;
    setPedagogyRun(null);
    setKnowledgeGraphFlags(null);
    const result = await applyProcessEngramFase1Updates(processDocumentId, updates);
    setRegenerateResult(result.UpdatedCount);
    setKnowledgeGraphFlags({
      entities: !!result.IncludeKnowledgeGraphEntities,
      connections: !!result.IncludeKnowledgeGraphConnections,
    });
    if (result.PedagogyRunId) {
      await waitForPedagogyRun(result.PedagogyRunId);
    }
    const [refreshedImpact, refreshedV2] = await Promise.all([
      getProcessEngramUpdateImpact(processDocumentId),
      getProcessEngramUpdateImpactV2(processDocumentId),
    ]);
    setImpact(refreshedImpact);
    setImpactV2(refreshedV2);
  }

  function confirmApply(count: number): boolean {
    const plural = count === 1 ? 'este Engram' : `estos ${count} Engrams`;
    return window.confirm(
      `Se actualizará el contenido completo del ciclo (todos los pasos) de ${plural} con la versión ` +
        'nueva del proceso; el contenido anterior se reemplazará y no podrá recuperarse. ¿Deseas continuar?',
    );
  }

  async function handleRegenerate() {
    if (!processDocumentId) return;
    const sectionIdsToUpdate = (impactV2?.Sections ?? [])
      .filter((s) => s.Classification === 'modified' || s.Classification === 'removed')
      .map((s) => s.SectionId);
    if (sectionIdsToUpdate.length === 0 || !confirmApply(sectionIdsToUpdate.length)) return;
    setRegenerating(true);
    setError(null);
    try {
      await applySections(sectionIdsToUpdate);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'No se pudieron actualizar los engrams.');
    } finally {
      setRegenerating(false);
    }
  }

  // "Actualizar este Engram": applies the update to exactly one row, for reviewers who want to go
  // one at a time instead of all-or-nothing.
  async function handleApplyOne(sectionId: string) {
    if (!processDocumentId || !confirmApply(1)) return;
    setApplyingSectionId(sectionId);
    setError(null);
    try {
      await applySections([sectionId]);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'No se pudo actualizar este Engram.');
    } finally {
      setApplyingSectionId(null);
    }
  }

  // "Actualizar seleccionados": applies the update only to the Engrams the reviewer hand-picked via
  // the row checkboxes.
  async function handleApplySelected() {
    if (!processDocumentId) return;
    const ids = [...selectedSectionIds];
    if (ids.length === 0 || !confirmApply(ids.length)) return;
    setApplyingSelected(true);
    setError(null);
    try {
      await applySections(ids);
      setSelectedSectionIds(new Set());
    } catch (err) {
      setError(err instanceof Error ? err.message : 'No se pudieron actualizar los engrams seleccionados.');
    } finally {
      setApplyingSelected(false);
    }
  }

  // "Marcar como incorrecto": forces a fresh LLM recheck for just this section, regardless of what
  // the rule/vector layers decided, then merges its (possibly updated) verdict back into the preview.
  async function handleMarkIncorrect(sectionId: string) {
    if (!processDocumentId) return;
    setRecheckingSectionId(sectionId);
    try {
      const refreshed = await getProcessEngramUpdateImpactV2(processDocumentId, [sectionId]);
      setImpactV2(refreshed);
    } catch (err) {
      setErrorV2(err instanceof Error ? err.message : 'No se pudo re-evaluar con IA esta sección.');
    } finally {
      setRecheckingSectionId(null);
    }
  }

  if (loading) {
    return (
      <div className="flex min-h-screen items-center justify-center bg-slate-950">
        <LoadingSpinner />
      </div>
    );
  }

  return (
    <div className="min-h-screen bg-slate-950 px-4 py-8 text-white sm:px-8">
      <div className="mx-auto max-w-5xl">
        <Link
          to={`/structured-learning/${documentId}`}
          className="mb-4 inline-flex items-center gap-1.5 text-sm text-white/60 hover:text-white"
        >
          <ArrowLeft className="h-4 w-4" /> {t('common.back', 'Volver al curso')}
        </Link>

        <h1 className="text-2xl font-bold">Actualizar Engrams del proceso</h1>
        <p className="mt-1 text-sm text-white/60">
          El proceso de negocio de este curso cambió. Revisa qué cambió y qué Engrams quedaron
          desactualizados antes de regenerarlos.
        </p>

        {error && (
          <div className="mt-4 flex items-center gap-2 rounded-xl border border-rose-500/30 bg-rose-500/10 px-4 py-3 text-sm text-rose-200">
            <AlertTriangle className="h-4 w-4 shrink-0" /> {error}
          </div>
        )}

        {impact && (
          <>
            {/* Old vs new version header */}
            <div className="mt-6 grid grid-cols-1 gap-3 sm:grid-cols-2">
              <div className="rounded-2xl border border-white/10 bg-white/[0.03] p-4">
                <p className="text-xs font-semibold uppercase tracking-wide text-white/40">Versión anterior (usada por el curso)</p>
                <p className="mt-1 text-xl font-bold">v{pdfOldVersion ?? '—'}</p>
                {processDocumentId && pdfOldVersion && (
                  <a
                    href={getProcessDocumentVersionPdfUrl(processDocumentId, pdfOldVersion, effectiveTenantId)}
                    target="_blank"
                    rel="noreferrer"
                    className="mt-2 inline-flex items-center gap-1.5 rounded-lg bg-white/10 px-2.5 py-1 text-xs font-semibold text-white/80 hover:bg-white/20"
                  >
                    <FileText className="h-3.5 w-3.5" /> Abrir PDF v{pdfOldVersion}
                  </a>
                )}
              </div>
              <div className="rounded-2xl border border-indigo-400/30 bg-indigo-500/10 p-4">
                <p className="text-xs font-semibold uppercase tracking-wide text-indigo-200/70">Versión nueva (actual del proceso)</p>
                <p className="mt-1 text-xl font-bold text-indigo-200">v{pdfNewVersion ?? '—'}</p>
                {processDocumentId && pdfNewVersion && (
                  <a
                    href={getProcessDocumentPdfUrl(processDocumentId, effectiveTenantId)}
                    target="_blank"
                    rel="noreferrer"
                    className="mt-2 inline-flex items-center gap-1.5 rounded-lg bg-indigo-500 px-2.5 py-1 text-xs font-semibold text-white hover:bg-indigo-400"
                  >
                    <FileText className="h-3.5 w-3.5" /> Abrir PDF v{pdfNewVersion}
                  </a>
                )}
              </div>
            </div>

            {processDocumentId && pdfOldVersion && pdfNewVersion && (
              <div className="mt-3">
                <button
                  type="button"
                  onClick={() => setShowPdfCompare((v) => !v)}
                  className="inline-flex items-center gap-2 rounded-lg border border-white/15 bg-white/[0.03] px-3 py-2 text-sm font-semibold text-white/80 hover:bg-white/10"
                >
                  <Columns2 className="h-4 w-4" />
                  {showPdfCompare ? 'Ocultar comparación de PDFs' : 'Ver PDF anterior y PDF nuevo lado a lado'}
                </button>
                <p className="mt-1 text-xs text-white/40">
                  Compara físicamente los dos documentos para confirmar qué cambió antes de aprobar la actualización de los Engrams.
                </p>
                {showPdfCompare && (
                  <div className="mt-3 grid grid-cols-1 gap-3 lg:grid-cols-2">
                    <div className="overflow-hidden rounded-xl border border-white/10">
                      <div className="flex items-center justify-between bg-white/5 px-3 py-1.5 text-xs font-semibold text-white/60">
                        <span>PDF original (v{pdfOldVersion}) — con esto se generaron los Engrams</span>
                      </div>
                      {oldPdfAvailable === 'checking' && (
                        <div className="flex h-[560px] items-center justify-center gap-2 bg-white/[0.02] text-sm text-white/40">
                          <Loader2 className="h-4 w-4 animate-spin" /> Verificando PDF archivado...
                        </div>
                      )}
                      {oldPdfAvailable === 'no' && (
                        <div className="flex h-[560px] flex-col items-center justify-center gap-2 bg-white/[0.02] px-6 text-center text-sm text-white/50">
                          <AlertTriangle className="h-5 w-5 text-amber-300" />
                          <p>No hay un PDF archivado para la versión v{pdfOldVersion} de este curso.</p>
                          <p className="text-xs text-white/30">Este curso es legacy y no guardó el PDF original al crearse; solo puedes ver el PDF nuevo (derecha) para esta comparación.</p>
                        </div>
                      )}
                      {oldPdfAvailable === 'yes' && (
                        <PdfPagesViewer
                          url={getProcessDocumentVersionPdfUrl(processDocumentId, pdfOldVersion, effectiveTenantId)}
                        />
                      )}
                    </div>
                    <div className="overflow-hidden rounded-xl border border-indigo-400/30">
                      <div className="flex items-center justify-between bg-indigo-500/15 px-3 py-1.5 text-xs font-semibold text-indigo-100">
                        <span>PDF nuevo (v{pdfNewVersion}) — en análisis</span>
                      </div>
                      <PdfPagesViewer url={getProcessDocumentPdfUrl(processDocumentId, effectiveTenantId)} />
                    </div>
                  </div>
                )}
              </div>
            )}

            {/* Fase 1 preview: vector + LLM arbiter classification (read-only) */}
            <div className="mt-6 rounded-2xl border border-indigo-400/30 bg-indigo-500/[0.04] p-4">
              <div className="flex flex-wrap items-center justify-between gap-3">
                <div className="flex items-center gap-2">
                  <Sparkles className="h-4 w-4 text-indigo-300" />
                  <h2 className="text-base font-bold">Qué cambió entre el PDF anterior y el nuevo</h2>
                </div>
                {impactV2 && (impactV2.ModifiedCount + impactV2.RemovedCount) > 0 && (
                  <div className="flex flex-wrap items-center gap-2">
                    {selectedSectionIds.size > 0 && (
                      <button
                        type="button"
                        onClick={handleApplySelected}
                        disabled={applyingSelected || regenerating || applyingSectionId !== null}
                        className="inline-flex items-center gap-2 rounded-lg bg-amber-500 px-3 py-2 text-sm font-semibold text-white hover:bg-amber-400 disabled:opacity-60"
                      >
                        {applyingSelected ? <Loader2 className="h-4 w-4 animate-spin" /> : <RefreshCw className="h-4 w-4" />}
                        Actualizar seleccionados ({selectedSectionIds.size})
                      </button>
                    )}
                    <button
                      type="button"
                      onClick={handleRegenerate}
                      disabled={regenerating || applyingSelected || applyingSectionId !== null}
                      className="inline-flex items-center gap-2 rounded-lg bg-indigo-500 px-4 py-2 text-sm font-semibold text-white hover:bg-indigo-400 disabled:opacity-60"
                    >
                      {regenerating ? <Loader2 className="h-4 w-4 animate-spin" /> : <RefreshCw className="h-4 w-4" />}
                      Actualizar todos los pendientes
                    </button>
                  </div>
                )}
              </div>
              {impactV2 && (impactV2.ModifiedCount + impactV2.RemovedCount) > 0 && (
                <p className="mt-1 text-xs font-semibold text-amber-300">
                  El curso actual está desactualizado: {impactV2.ModifiedCount + impactV2.RemovedCount} Engram(s)
                  ya no coinciden con el proceso de negocio actual. Puedes actualizar uno a la vez (botón en
                  cada fila), marcar varios con la casilla y usar "Actualizar seleccionados", o actualizar
                  todos los pendientes de una vez.
                </p>
              )}
              {regenerateResult !== null && (
                <div className="mt-3 flex items-center gap-2 rounded-lg border border-emerald-500/30 bg-emerald-500/10 px-3 py-2 text-sm text-emerald-200">
                  <CheckCircle2 className="h-4 w-4" /> {regenerateResult} Engram(s) actualizados correctamente.
                </div>
              )}
              <p className="mt-1 text-xs text-white/40">
                Compara cada Engram existente contra el contenido real del proceso actual (mismo
                proceso de extracción/embeddings usado al crear Engrams). Solo lectura — no cambia nada todavía.
              </p>

              {loadingV2 && (
                <div className="mt-3 flex items-center gap-2 text-sm text-white/50">
                  <Loader2 className="h-4 w-4 animate-spin" /> Analizando con vectores + IA...
                </div>
              )}
              {errorV2 && (
                <div className="mt-3 flex items-center gap-2 rounded-lg border border-rose-500/30 bg-rose-500/10 px-3 py-2 text-sm text-rose-200">
                  <AlertTriangle className="h-4 w-4 shrink-0" /> {errorV2}
                </div>
              )}

              {impactV2 && (
                <>
                  <div className="mt-3 grid grid-cols-2 gap-2 sm:grid-cols-4">
                    <div className="rounded-lg border border-white/10 bg-white/[0.02] p-2 text-center">
                      <p className="text-lg font-bold text-white/80">{impactV2.UnchangedCount}</p>
                      <p className="text-[10px] uppercase tracking-wide text-white/40">Sin cambios</p>
                    </div>
                    <div className="rounded-lg border border-amber-500/20 bg-amber-500/5 p-2 text-center">
                      <p className="text-lg font-bold text-amber-300">{impactV2.ModifiedCount}</p>
                      <p className="text-[10px] uppercase tracking-wide text-white/40">Modificados</p>
                    </div>
                    <div className="rounded-lg border border-rose-500/20 bg-rose-500/5 p-2 text-center">
                      <p className="text-lg font-bold text-rose-300">{impactV2.RemovedCount}</p>
                      <p className="text-[10px] uppercase tracking-wide text-white/40">Eliminados</p>
                    </div>
                    <div className="rounded-lg border border-emerald-500/20 bg-emerald-500/5 p-2 text-center">
                      <p className="text-lg font-bold text-emerald-300">{impactV2.NewCount}</p>
                      <p className="text-[10px] uppercase tracking-wide text-white/40">Contenido nuevo</p>
                    </div>
                  </div>
                  <p className="mt-2 text-[11px] text-white/30">
                    {impactV2.LlmReviewedCount} sección(es) revisadas por IA para confirmar la clasificación.
                  </p>
                  <ul className="mt-3 space-y-2">
                    {impactV2.Sections.filter((s) => s.Classification !== 'unchanged').map((s) => {
                      const cfg = V2_STATUS_CONFIG[s.Classification];
                      const Icon = cfg.icon;
                      return (
                        <li key={s.SectionId} className="rounded-xl border border-white/10 p-3">
                          <div className="flex flex-wrap items-center justify-between gap-2">
                            <div className="flex items-center gap-2">
                              <input
                                type="checkbox"
                                checked={selectedSectionIds.has(s.SectionId)}
                                onChange={() => toggleSectionSelected(s.SectionId)}
                                className="h-4 w-4 rounded border-white/20 bg-transparent"
                                aria-label={`Seleccionar ${s.SubchapterTitle || s.ChapterTitle}`}
                              />
                              <span className={`inline-flex items-center gap-1 rounded-full border px-2 py-0.5 text-[10px] font-bold uppercase tracking-wide ${cfg.badgeClass}`}>
                                <Icon className="h-3 w-3" />
                                {cfg.label}
                              </span>
                              <span className="text-sm font-semibold">{s.SubchapterTitle || s.Capability || s.ChapterTitle}</span>
                              <span className="text-[10px] uppercase tracking-wide text-white/30">
                                {s.ClassificationSource === 'llm' ? 'IA' : s.ClassificationSource === 'rule' ? 'regla' : 'sin IA configurada'}
                              </span>
                            </div>
                            <div className="flex items-center gap-2">
                              <button
                                type="button"
                                onClick={() => handleApplyOne(s.SectionId)}
                                disabled={applyingSectionId === s.SectionId || regenerating || applyingSelected}
                                className="inline-flex items-center gap-1.5 rounded-lg bg-indigo-500/80 px-2.5 py-1 text-xs font-semibold text-white hover:bg-indigo-400 disabled:opacity-60"
                              >
                                {applyingSectionId === s.SectionId ? <Loader2 className="h-3 w-3 animate-spin" /> : <RefreshCw className="h-3 w-3" />}
                                Actualizar este Engram
                              </button>
                              <button
                                type="button"
                                onClick={() => handleMarkIncorrect(s.SectionId)}
                                disabled={recheckingSectionId === s.SectionId}
                                className="inline-flex items-center gap-1.5 rounded-lg bg-white/5 px-2.5 py-1 text-xs font-semibold text-white/70 hover:bg-white/10 disabled:opacity-60"
                              >
                                {recheckingSectionId === s.SectionId ? <Loader2 className="h-3 w-3 animate-spin" /> : <Flag className="h-3 w-3" />}
                                Marcar como incorrecto
                              </button>
                            </div>
                          </div>
                          {s.Reason && <p className="mt-1.5 text-xs italic text-white/50">{s.Reason}</p>}
                          <p className="mt-1 text-[11px] text-white/30">
                            similitud {s.Similarity.toFixed(3)} vs. candidato "{s.BestMatchTitle ?? '—'}"
                          </p>
                          {(s.OldText || s.NewText) && (
                            <>
                              <button
                                type="button"
                                onClick={() => toggleDiff(s.SectionId)}
                                className="mt-2 inline-flex items-center gap-1.5 rounded-lg bg-white/5 px-2.5 py-1 text-[11px] font-semibold text-white/70 hover:bg-white/10"
                              >
                                <Columns2 className="h-3 w-3" />
                                {expandedDiffKeys.has(s.SectionId) ? 'Ocultar' : 'Ver'} Antes/Después de este Engram
                              </button>
                              {expandedDiffKeys.has(s.SectionId) && (
                                <div className="mt-2 grid grid-cols-1 gap-3 md:grid-cols-2">
                                  <div className="rounded-lg border border-white/10 bg-black/20 p-2">
                                    <p className="mb-1 text-[10px] font-bold uppercase tracking-wide text-white/40">
                                      Antes (este Engram hoy)
                                    </p>
                                    <p className="max-h-48 overflow-auto whitespace-pre-wrap text-[11px] text-white/70">
                                      {s.OldText || '(sin texto)'}
                                    </p>
                                  </div>
                                  <div className="rounded-lg border border-white/10 bg-black/20 p-2">
                                    <p className="mb-1 text-[10px] font-bold uppercase tracking-wide text-white/40">
                                      Después (lo que tendría el Engram actualizado)
                                    </p>
                                    {s.NewText ? (
                                      <p className="max-h-48 overflow-auto whitespace-pre-wrap text-[11px] text-white/70">
                                        {s.NewText}
                                      </p>
                                    ) : (
                                      <p className="text-[11px] italic text-white/40">
                                        Este Engram sería eliminado; no hay contenido nuevo que lo reemplace.
                                      </p>
                                    )}
                                    {s.NewStepImages && s.NewStepImages.length > 0 && (
                                      <div className="mt-2 flex flex-wrap gap-2">
                                        {s.NewStepImages.map((img, idx) => (
                                          <img
                                            key={idx}
                                            src={img.DataUrl}
                                            alt={`Imagen nueva página ${img.SourcePage}`}
                                            className="h-20 w-20 rounded border border-white/10 object-cover"
                                          />
                                        ))}
                                      </div>
                                    )}
                                  </div>
                                </div>
                              )}
                            </>
                          )}
                        </li>
                      );
                    })}
                    {impactV2.NewCandidates.map((c) => {
                      const candidateKey = `new-${c.ChapterId}-${c.StepId ?? ''}`;
                      return (
                      <li key={candidateKey} className="rounded-xl border border-emerald-500/20 p-3">
                        <span className="inline-flex items-center gap-1 rounded-full border border-emerald-500/30 bg-emerald-500/15 px-2 py-0.5 text-[10px] font-bold uppercase tracking-wide text-emerald-300">
                          <PlusCircle className="h-3 w-3" /> Nuevo
                        </span>
                        <span className="ml-2 text-sm font-semibold">{c.Title}</span>
                        <p className="mt-1 text-[11px] text-white/30">No corresponde a ningún Engram existente.</p>
                        {c.NewText && (
                          <>
                            <button
                              type="button"
                              onClick={() => toggleDiff(candidateKey)}
                              className="mt-2 inline-flex items-center gap-1.5 rounded-lg bg-white/5 px-2.5 py-1 text-[11px] font-semibold text-white/70 hover:bg-white/10"
                            >
                              <Columns2 className="h-3 w-3" />
                              {expandedDiffKeys.has(candidateKey) ? 'Ocultar' : 'Ver'} contenido nuevo
                            </button>
                            {expandedDiffKeys.has(candidateKey) && (
                              <div className="mt-2 rounded-lg border border-white/10 bg-black/20 p-2">
                                <p className="max-h-48 overflow-auto whitespace-pre-wrap text-[11px] text-white/70">{c.NewText}</p>
                                {c.NewStepImages && c.NewStepImages.length > 0 && (
                                  <div className="mt-2 flex flex-wrap gap-2">
                                    {c.NewStepImages.map((img, idx) => (
                                      <img
                                        key={idx}
                                        src={img.DataUrl}
                                        alt={`Imagen nueva página ${img.SourcePage}`}
                                        className="h-20 w-20 rounded border border-white/10 object-cover"
                                      />
                                    ))}
                                  </div>
                                )}
                              </div>
                            )}
                          </>
                        )}
                      </li>
                      );
                    })}
                  </ul>
                  {impactV2.Sections.every((s) => s.Classification === 'unchanged') && impactV2.NewCandidates.length === 0 && (
                    <p className="mt-3 text-sm text-emerald-300">Sin diferencias detectadas por vectores/IA.</p>
                  )}
                </>
              )}
            </div>

          </>
        )}
      </div>

      {(regenerating || applyingSelected || applyingSectionId !== null) && (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-slate-950/90 backdrop-blur-sm">
          <div className="w-full max-w-lg rounded-xl border border-white/10 bg-slate-900 p-8 shadow-2xl">
            <div className="flex flex-col items-center gap-2 text-center">
              <Loader2 className="h-10 w-10 animate-spin text-sky-400" />
              <p className="text-lg font-semibold">Actualizando Engram{applyingSectionId ? '' : 's'}…</p>
              <p className="text-sm text-white/60">
                No cierres ni navegues fuera de esta pantalla. El ciclo completo (todos los pasos) se está
                regenerando con el texto y las imágenes nuevas del proceso, siguiendo el mismo proceso que
                "Crear conocimiento desde PDF".
              </p>
            </div>

            <div className="mt-6 space-y-3 text-left">
              <PedagogyProgressStep
                status="done"
                title="Texto e imágenes del Engram"
                detail="Se guardó el nuevo texto y la nueva imagen aprobados en el Antes/Después."
              />
              <PedagogyProgressStep
                status={
                  !knowledgeGraphFlags
                    ? 'pending'
                    : !knowledgeGraphFlags.entities && !knowledgeGraphFlags.connections
                      ? 'skipped'
                      : !pedagogyRun
                        ? 'pending'
                        : pedagogyRun.Stage === 'Completed'
                          ? 'done'
                          : pedagogyRun.Stage === 'Failed'
                            ? 'failed'
                            : 'active'
                }
                title="Conocimiento: entidades y conexiones (Knowledge graph)"
                detail={
                  knowledgeGraphFlags && !knowledgeGraphFlags.entities && !knowledgeGraphFlags.connections
                    ? 'No aplica — este curso se creó sin extracción de entidades/conexiones.'
                    : 'Extrae entidades y conexiones del nuevo texto, igual que al crear el curso.'
                }
              />
              <PedagogyProgressStep
                status={
                  !pedagogyRun
                    ? 'pending'
                    : pedagogyRun.Stage === 'Completed'
                      ? 'done'
                      : pedagogyRun.Stage === 'Failed'
                        ? 'failed'
                        : 'active'
                }
                title="Generación académica (Teaching, Production, Recall, Assessment, Workplace, Hipótesis)"
                detail={
                  pedagogyRun?.Stage === 'Failed'
                    ? pedagogyRun.ErrorMessage ?? 'Falló la generación.'
                    : pedagogyRun?.CurrentStepDescription || 'Esperando a que inicie…'
                }
              />
            </div>
          </div>
        </div>
      )}
    </div>
  );
}

type PedagogyProgressStepStatus = 'pending' | 'active' | 'done' | 'skipped' | 'failed';

function PedagogyProgressStep({ status, title, detail }: { status: PedagogyProgressStepStatus; title: string; detail: string }) {
  const icon =
    status === 'done' ? (
      <CheckCircle2 className="h-5 w-5 flex-shrink-0 text-emerald-400" />
    ) : status === 'active' ? (
      <Loader2 className="h-5 w-5 flex-shrink-0 animate-spin text-sky-400" />
    ) : status === 'failed' ? (
      <AlertTriangle className="h-5 w-5 flex-shrink-0 text-rose-400" />
    ) : status === 'skipped' ? (
      <Circle className="h-5 w-5 flex-shrink-0 text-white/20" />
    ) : (
      <Circle className="h-5 w-5 flex-shrink-0 text-white/30" />
    );
  return (
    <div className={`flex items-start gap-3 rounded-lg border border-white/10 bg-white/[0.02] p-3 ${status === 'skipped' ? 'opacity-50' : ''}`}>
      {icon}
      <div className="min-w-0">
        <p className="text-sm font-semibold text-white">{title}</p>
        <p className="mt-0.5 truncate text-xs text-white/60">{detail}</p>
      </div>
    </div>
  );
}
