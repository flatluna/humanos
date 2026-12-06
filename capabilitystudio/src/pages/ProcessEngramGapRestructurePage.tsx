import { useEffect, useMemo, useRef, useState } from 'react';
import { Link, useParams, useSearchParams } from 'react-router-dom';
import {
  ArrowLeft,
  AlertTriangle,
  CheckCircle2,
  PencilLine,
  MinusCircle,
  PlusCircle,
  ChevronDown,
  ChevronUp,
  Loader2,
  Circle,
  Sparkles,
  Settings2,
} from 'lucide-react';
import {
  getEnterpriseGapAnalysis,
  getProcessEngramGapRestructureProposal,
  getCachedProcessEngramGapRestructureProposal,
  getProcessStudioCourseConfigSummary,
  applyProcessEngramGapRestructure,
  type EngramGapRestructureItemDto,
  type EngramGapRestructureResponse,
  type EnterpriseGapAnalysisResponseDto,
  type ProcessStudioCourseConfigSummaryDto,
} from '../lib/api/processDocumentsApi';
import { getStructuredLearningPedagogyStatus, type StructuredLearningPedagogyRunStatus } from '../lib/api/structuredLearningApi';
import LoadingSpinner from '../components/LoadingSpinner';

const ACTION_CONFIG: Record<
  EngramGapRestructureItemDto['Action'],
  { icon: typeof PlusCircle; label: string; badgeClass: string }
> = {
  Unchanged: { icon: CheckCircle2, label: 'Sin cambios', badgeClass: 'bg-white/5 text-white/60 border-white/10' },
  Modified: { icon: PencilLine, label: 'Modificado', badgeClass: 'bg-amber-500/15 text-amber-300 border-amber-500/30' },
  Removed: { icon: MinusCircle, label: 'Eliminado', badgeClass: 'bg-rose-500/15 text-rose-300 border-rose-500/30' },
  New: { icon: PlusCircle, label: 'Nuevo', badgeClass: 'bg-emerald-500/15 text-emerald-300 border-emerald-500/30' },
};

const ACTION_ORDER: EngramGapRestructureItemDto['Action'][] = ['New', 'Modified', 'Removed', 'Unchanged'];

const IMAGE_NOTE_MARKER = '[Imagen real adjunta a esta sección — descripción visual]:';

/** Splits stored Engram text into (visibleText, imageNotes[]) — the inline image-description
 * blocks the extraction pipeline appends are internal context for downstream agents, not part of
 * the instructional content a reviewer needs to read to judge a change, so they're pulled out into
 * a separate collapsible instead of cluttering the diff. */
function splitImageNotes(text: string): { body: string; imageNotes: string[] } {
  const parts = text.split(IMAGE_NOTE_MARKER);
  const body = parts[0].trim();
  const imageNotes = parts.slice(1).map((p) => p.trim()).filter(Boolean);
  return { body, imageNotes };
}

function splitParagraphs(text: string): string[] {
  return text
    .split(/\n\s*\n/)
    .map((p) => p.trim())
    .filter(Boolean);
}

type DiffBlock = { type: 'unchanged' | 'added' | 'removed'; text: string };

/** Paragraph-level LCS diff — cheap (paragraph counts per Engram are small) and answers "qué
 * cambió" directly: paragraphs present in both stay muted/plain, paragraphs only in the proposed
 * text are highlighted as additions, paragraphs only in the original are shown as removed. */
function diffParagraphs(originalText: string, proposedText: string): RenderBlock[] {
  const a = splitParagraphs(originalText);
  const b = splitParagraphs(proposedText);
  const n = a.length;
  const m = b.length;
  const lcs: number[][] = Array.from({ length: n + 1 }, () => new Array(m + 1).fill(0));
  for (let i = n - 1; i >= 0; i--) {
    for (let j = m - 1; j >= 0; j--) {
      lcs[i][j] = a[i] === b[j] ? lcs[i + 1][j + 1] + 1 : Math.max(lcs[i + 1][j], lcs[i][j + 1]);
    }
  }
  const blocks: DiffBlock[] = [];
  let i = 0;
  let j = 0;
  while (i < n && j < m) {
    if (a[i] === b[j]) {
      blocks.push({ type: 'unchanged', text: a[i] });
      i++;
      j++;
    } else if (lcs[i + 1][j] >= lcs[i][j + 1]) {
      blocks.push({ type: 'removed', text: a[i] });
      i++;
    } else {
      blocks.push({ type: 'added', text: b[j] });
      j++;
    }
  }
  while (i < n) { blocks.push({ type: 'removed', text: a[i] }); i++; }
  while (j < m) { blocks.push({ type: 'added', text: b[j] }); j++; }
  return mergeReplacedPairs(blocks);
}

type WordSegment = { type: 'same' | 'add' | 'del'; text: string };
type RenderBlock =
  | { type: 'unchanged'; text: string }
  | { type: 'added'; text: string }
  | { type: 'removed'; text: string }
  | { type: 'changed'; segments: WordSegment[] };

/** A paragraph that was entirely replaced shows up as a 'removed' block immediately followed by an
 * 'added' block — pair those up and run a word-level diff between them so the reviewer sees exactly
 * which words changed inside the paragraph, instead of two full paragraphs to compare by eye. */
function mergeReplacedPairs(blocks: DiffBlock[]): RenderBlock[] {
  const result: RenderBlock[] = [];
  let i = 0;
  while (i < blocks.length) {
    const current = blocks[i];
    const next = blocks[i + 1];
    if (current.type === 'removed' && next?.type === 'added') {
      result.push({ type: 'changed', segments: diffWords(current.text, next.text) });
      i += 2;
    } else {
      result.push(current);
      i += 1;
    }
  }
  return result;
}

/** Word-level LCS diff. Each token keeps its trailing whitespace attached (instead of whitespace
 * being its own token) — otherwise a bare " " token is identical everywhere in the text, so the
 * LCS matches spaces across unrelated positions and interleaves unrelated words from the two
 * versions into unreadable output (e.g. "confirmsconfirma"). */
function diffWords(original: string, proposed: string): WordSegment[] {
  const a = original.split(/(?<=\s)/).filter((t) => t.length > 0);
  const b = proposed.split(/(?<=\s)/).filter((t) => t.length > 0);
  const n = a.length;
  const m = b.length;
  // Compare by trimEnd() so the same word matches whether or not it happens to sit at the end of
  // a paragraph (no trailing whitespace token attached) vs. mid-paragraph (trailing "\n"/" "
  // attached) — otherwise "continues.\n" and "continues." are treated as different tokens and the
  // LCS splits what should be one matching word into a spurious del+add pair.
  const key = (t: string) => t.trimEnd();
  const lcs: number[][] = Array.from({ length: n + 1 }, () => new Array(m + 1).fill(0));
  for (let i = n - 1; i >= 0; i--) {
    for (let j = m - 1; j >= 0; j--) {
      lcs[i][j] = key(a[i]) === key(b[j]) ? lcs[i + 1][j + 1] + 1 : Math.max(lcs[i + 1][j], lcs[i][j + 1]);
    }
  }
  const raw: WordSegment[] = [];
  let i = 0;
  let j = 0;
  while (i < n && j < m) {
    if (key(a[i]) === key(b[j])) {
      raw.push({ type: 'same', text: a[i] });
      i++;
      j++;
    } else if (lcs[i + 1][j] >= lcs[i][j + 1]) {
      raw.push({ type: 'del', text: a[i] });
      i++;
    } else {
      raw.push({ type: 'add', text: b[j] });
      j++;
    }
  }
  while (i < n) { raw.push({ type: 'del', text: a[i] }); i++; }
  while (j < m) { raw.push({ type: 'add', text: b[j] }); j++; }

  // Collapse consecutive same-type segments so plain whitespace doesn't fragment the output.
  const merged: WordSegment[] = [];
  for (const seg of raw) {
    const last = merged[merged.length - 1];
    if (last && last.type === seg.type) {
      last.text += seg.text;
    } else {
      merged.push({ ...seg });
    }
  }
  return merged;
}

/**
 * AI-driven process-change review screen (2026-12-03): grounded in the SAME Gap Analysis already
 * generated/approved in the milestone's Develop step (fetched read-only, never regenerated here),
 * it reads every current Engram of this course's text and proposes a full Chapter + Engram diff —
 * which Engrams stay Unchanged, which need their content Modified (drafted replacement text shown
 * inline), which are no longer needed (Removed), and which brand-new Engrams the process change
 * requires (New, with drafted content) — a proposal only; applying it (full pedagogy regeneration
 * per approved Engram) is a separate follow-up action, not yet wired here.
 */
export default function ProcessEngramGapRestructurePage() {
  const { documentId } = useParams<{ documentId: string }>();
  const [searchParams] = useSearchParams();
  const processDocumentId = searchParams.get('processDocumentId');
  const gapAnalysisActionItemId = searchParams.get('gapAnalysisActionItemId');

  const [gapAnalysis, setGapAnalysis] = useState<EnterpriseGapAnalysisResponseDto | null>(null);
  const [proposal, setProposal] = useState<EngramGapRestructureResponse | null>(null);
  const [loadingGapAnalysis, setLoadingGapAnalysis] = useState(true);
  const [loadingProposal, setLoadingProposal] = useState(false);
  const [checkingCache, setCheckingCache] = useState(true);
  const [proposalGeneratedAtUtc, setProposalGeneratedAtUtc] = useState<string | null>(null);
  const [alreadyApplied, setAlreadyApplied] = useState(false);
  const [alreadyAppliedAtUtc, setAlreadyAppliedAtUtc] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [expandedKeys, setExpandedKeys] = useState<Set<string>>(new Set());

  // Which Modified/Removed/New items the reviewer has approved to apply — default-checked so a
  // reviewer who agrees with everything just has to click Apply, but any item can be unchecked to
  // leave that one Engram untouched. Unchanged items never appear here (nothing to apply).
  const [approvedKeys, setApprovedKeys] = useState<Set<string>>(new Set());
  const toggleApproved = (key: string) =>
    setApprovedKeys((prev) => {
      const next = new Set(prev);
      if (next.has(key)) next.delete(key);
      else next.add(key);
      return next;
    });

  const [configSummary, setConfigSummary] = useState<ProcessStudioCourseConfigSummaryDto | null>(null);
  const [confirmConfig, setConfirmConfig] = useState(false);
  const [applying, setApplying] = useState(false);
  const [applyResult, setApplyResult] = useState<{ modified: number; added: number; removed: number } | null>(null);
  const [pedagogyRun, setPedagogyRun] = useState<StructuredLearningPedagogyRunStatus | null>(null);
  const pedagogyPollCancelledRef = useRef(false);

  useEffect(() => () => { pedagogyPollCancelledRef.current = true; }, []);

  async function waitForPedagogyRun(runId: string): Promise<void> {
    while (!pedagogyPollCancelledRef.current) {
      try {
        const status = await getStructuredLearningPedagogyStatus(runId);
        if (pedagogyPollCancelledRef.current) return;
        setPedagogyRun(status);
        if (status.Stage !== 'Running') return;
      } catch {
        return;
      }
      await new Promise((resolve) => setTimeout(resolve, 1500));
    }
  }

  const toggleExpanded = (key: string) =>
    setExpandedKeys((prev) => {
      const next = new Set(prev);
      if (next.has(key)) next.delete(key);
      else next.add(key);
      return next;
    });

  useEffect(() => {
    if (!gapAnalysisActionItemId) {
      setLoadingGapAnalysis(false);
      setError('No se encontró el Gap Analysis vinculado a este curso.');
      return;
    }
    let cancelled = false;
    setLoadingGapAnalysis(true);
    getEnterpriseGapAnalysis(gapAnalysisActionItemId)
      .then((data) => { if (!cancelled) setGapAnalysis(data); })
      .catch((err) => { if (!cancelled) setError(err instanceof Error ? err.message : 'No se pudo cargar el Gap Analysis.'); })
      .finally(() => { if (!cancelled) setLoadingGapAnalysis(false); });
    return () => { cancelled = true; };
  }, [gapAnalysisActionItemId]);

  // Deliberately NOT auto-run the AI agent on load (2026-12-03): it reads every current Engram's
  // full text at real LLM cost, so it only runs when the reviewer explicitly asks for it via the
  // button below — UNLESS a cached proposal already exists for this same Gap Analysis action item
  // (2026-12-04), in which case we just load that cached result for free.
  const itemKey = (item: EngramGapRestructureItemDto) => `${item.ChapterTitle}::${item.SectionId ?? item.Title}`;

  const applyProposalResult = (data: EngramGapRestructureResponse) => {
    setProposal(data);
    // Default-approve every actionable item (Modified/Removed/New) so a reviewer who agrees
    // with the whole proposal just has to confirm config and click Apply.
    setApprovedKeys(new Set(
      data.Items.filter((i) => i.Action !== 'Unchanged').map((i) => itemKey(i)),
    ));
  };

  const handleRunAnalysis = () => {
    if (!processDocumentId || !gapAnalysis) return;
    setLoadingProposal(true);
    setError(null);
    // Use the course's OWN language (2026-12-04) — this used to be hardcoded to 'es', which
    // silently produced Spanish-language Modified/New Engram text even for English-authored
    // courses, since the proposal is applied verbatim as the Engram's new text.
    const restructureLanguageCode = configSummary?.LanguageCode || 'es';
    getProcessEngramGapRestructureProposal(
      processDocumentId,
      gapAnalysis.Changes.map((c) => ({ StatusCode: c.StatusCode, Topic: c.Topic, ChangeSummary: c.ChangeSummary })),
      restructureLanguageCode,
      gapAnalysisActionItemId,
    )
      .then((data) => {
        applyProposalResult(data);
        setProposalGeneratedAtUtc(new Date().toISOString());
      })
      .catch((err) => setError(err instanceof Error ? err.message : 'No se pudo generar la propuesta de restructuración.'))
      .finally(() => setLoadingProposal(false));
  };

  // Check for a cached proposal (saved server-side the last time this action item was analyzed)
  // before ever showing the "run analysis" button, so reloading this page never silently re-burns
  // LLM cost.
  useEffect(() => {
    if (!processDocumentId || !gapAnalysisActionItemId) {
      setCheckingCache(false);
      return;
    }
    let cancelled = false;
    setCheckingCache(true);
    getCachedProcessEngramGapRestructureProposal(processDocumentId, gapAnalysisActionItemId)
      .then((data) => {
        if (cancelled) return;
        if (data.Cached && data.Proposal) {
          applyProposalResult(data.Proposal);
          setProposalGeneratedAtUtc(data.GeneratedAtUtc ?? null);
        }
        if (data.AlreadyApplied) {
          setAlreadyApplied(true);
          setAlreadyAppliedAtUtc(data.AppliedAtUtc ?? null);
        }
      })
      .catch(() => { /* best-effort — fall back to showing the run-analysis button */ })
      .finally(() => { if (!cancelled) setCheckingCache(false); });
    return () => { cancelled = true; };
  }, [processDocumentId, gapAnalysisActionItemId]);

  useEffect(() => {
    if (!processDocumentId) return;
    getProcessStudioCourseConfigSummary(processDocumentId).then(setConfigSummary).catch(() => { /* best-effort */ });
  }, [processDocumentId]);

  const groupedByChapter = useMemo(() => {
    if (!proposal) return [];
    const byChapter = new Map<string, EngramGapRestructureItemDto[]>();
    for (const item of proposal.Items) {
      const list = byChapter.get(item.ChapterTitle) ?? [];
      list.push(item);
      byChapter.set(item.ChapterTitle, list);
    }
    return Array.from(byChapter.entries());
  }, [proposal]);

  const counts = useMemo(() => {
    if (!proposal) return null;
    const by = (action: EngramGapRestructureItemDto['Action']) => proposal.Items.filter((i) => i.Action === action).length;
    return { unchanged: by('Unchanged'), modified: by('Modified'), removed: by('Removed'), added: by('New') };
  }, [proposal]);

  const approvedCount = useMemo(() => {
    if (!proposal) return 0;
    return proposal.Items.filter((i) => i.Action !== 'Unchanged' && approvedKeys.has(itemKey(i))).length;
  }, [proposal, approvedKeys]);

  const handleApply = () => {
    if (!processDocumentId || !proposal) return;
    const approvedItems = proposal.Items.filter((i) => i.Action !== 'Unchanged' && approvedKeys.has(itemKey(i)));
    if (approvedItems.length === 0) return;
    setApplying(true);
    setError(null);
    setPedagogyRun(null);
    pedagogyPollCancelledRef.current = false;
    applyProcessEngramGapRestructure(processDocumentId, approvedItems, gapAnalysisActionItemId)
      .then(async (result) => {
        setApplyResult({ modified: result.ModifiedCount, added: result.NewCount, removed: result.RemovedCount });
        setAlreadyApplied(true);
        setAlreadyAppliedAtUtc(new Date().toISOString());
        if (result.PedagogyRunId) {
          await waitForPedagogyRun(result.PedagogyRunId);
        }
      })
      .catch((err) => setError(err instanceof Error ? err.message : 'No se pudo aplicar la restructuración.'))
      .finally(() => setApplying(false));
  };

  const loading = loadingGapAnalysis || checkingCache;

  return (
    <div className="min-h-screen bg-slate-950 px-4 py-8 text-white sm:px-8">
      <div className="mx-auto max-w-5xl">
        <Link
          to={`/structured-learning/${documentId}`}
          className="mb-4 inline-flex items-center gap-1.5 text-sm text-white/60 hover:text-white"
        >
          <ArrowLeft className="h-4 w-4" /> Volver al curso
        </Link>

        <h1 className="text-2xl font-bold">Revisión de impacto del cambio de proceso</h1>
        <p className="mt-1 text-sm text-white/60">
          Basado en el Gap Analysis ya generado para este proceso, el agente clasificó cada Engram
          actual y propuso los Engrams nuevos que el cambio requiere. Es solo una propuesta — nada
          se aplica todavía.
        </p>

        {error && (
          <div className="mt-4 flex items-center gap-2 rounded-xl border border-rose-500/30 bg-rose-500/10 px-4 py-3 text-sm text-rose-200">
            <AlertTriangle className="h-4 w-4 shrink-0" /> {error}
          </div>
        )}

        {gapAnalysis && (
          <div className="mt-6 rounded-2xl border border-white/10 bg-white/[0.03] p-4">
            <p className="text-xs font-semibold uppercase tracking-wide text-white/40">Gap Analysis (heredado de Develop)</p>
            <p className="mt-2 text-sm text-white/80">{gapAnalysis.SummaryText}</p>
          </div>
        )}

        {gapAnalysis && !proposal && !checkingCache && (
          <div className="mt-6 flex flex-wrap items-center gap-3 rounded-2xl border border-indigo-500/30 bg-indigo-500/10 p-4">
            <button
              type="button"
              onClick={handleRunAnalysis}
              disabled={loadingProposal || gapAnalysis.Changes.length === 0}
              className="inline-flex items-center gap-2 rounded-xl bg-indigo-500 px-4 py-2.5 text-sm font-semibold text-white hover:bg-indigo-400 disabled:cursor-not-allowed disabled:opacity-60"
            >
              {loadingProposal ? <LoadingSpinner /> : null}
              {loadingProposal ? 'Analizando Engrams…' : 'Ejecutar análisis con IA'}
            </button>
            <p className="text-xs text-white/50">
              {gapAnalysis.Changes.length === 0
                ? 'Este Gap Analysis no registró cambios — no hay nada que analizar.'
                : 'El agente leerá el texto completo de cada Engram actual y propondrá qué cambia, qué se elimina y qué Engrams nuevos hacen falta. Puede tardar un momento.'}
            </p>
          </div>
        )}

        {proposal && (
          <div className="mt-6 flex flex-wrap items-center justify-between gap-3 rounded-xl border border-emerald-500/20 bg-emerald-500/5 px-4 py-2.5 text-xs text-emerald-200">
            <span>
              {proposalGeneratedAtUtc
                ? `Propuesta guardada — generada el ${new Date(proposalGeneratedAtUtc).toLocaleString('es-MX')}. No se volvió a llamar al agente de IA.`
                : 'Propuesta generada.'}
            </span>
            <button
              type="button"
              onClick={handleRunAnalysis}
              disabled={loadingProposal}
              className="inline-flex items-center gap-1.5 rounded-lg border border-emerald-400/30 px-2.5 py-1 font-semibold text-emerald-100 hover:bg-emerald-500/10 disabled:cursor-not-allowed disabled:opacity-60"
            >
              {loadingProposal ? <LoadingSpinner /> : null}
              {loadingProposal ? 'Regenerando…' : 'Regenerar análisis (vuelve a llamar al agente)'}
            </button>
          </div>
        )}

        {loading && (
          <div className="mt-8 flex items-center justify-center">
            <LoadingSpinner />
          </div>
        )}

        {proposal && counts && (
          <>
            <div className="mt-6 rounded-2xl border border-indigo-500/20 bg-indigo-500/5 p-4">
              <p className="text-xs font-semibold uppercase tracking-wide text-indigo-300">Resumen de la propuesta</p>
              <p className="mt-2 text-sm text-white/80">{proposal.Summary}</p>
              <div className="mt-3 flex flex-wrap gap-2 text-xs">
                <span className="rounded-full border border-white/10 bg-white/5 px-2.5 py-1 text-white/60">{counts.unchanged} sin cambios</span>
                <span className="rounded-full border border-amber-500/30 bg-amber-500/15 px-2.5 py-1 text-amber-300">{counts.modified} modificados</span>
                <span className="rounded-full border border-rose-500/30 bg-rose-500/15 px-2.5 py-1 text-rose-300">{counts.removed} eliminados</span>
                <span className="rounded-full border border-emerald-500/30 bg-emerald-500/15 px-2.5 py-1 text-emerald-300">{counts.added} nuevos</span>
              </div>
            </div>

            <div className="mt-6 space-y-6">
              {groupedByChapter.map(([chapterTitle, items]) => (
                <div key={chapterTitle} className="rounded-2xl border border-white/10 bg-white/[0.02] p-4">
                  <h2 className="text-sm font-semibold text-white/90">{chapterTitle}</h2>
                  <ul className="mt-3 space-y-2">
                    {items
                      .slice()
                      .sort((a, b) => ACTION_ORDER.indexOf(a.Action) - ACTION_ORDER.indexOf(b.Action))
                      .map((item) => {
                        const config = ACTION_CONFIG[item.Action];
                        const Icon = config.icon;
                        const key = `${chapterTitle}::${item.SectionId ?? item.Title}`;
                        const expanded = expandedKeys.has(key);
                        const hasDetail = Boolean(item.ProposedText) || items.length > 0;
                        return (
                          <li key={key} className="rounded-xl border border-white/10 bg-white/[0.03] p-3">
                            <button
                              type="button"
                              onClick={() => toggleExpanded(key)}
                              className="flex w-full items-center justify-between gap-2 text-left"
                            >
                              <span className="flex items-center gap-2">
                                {item.Action !== 'Unchanged' && (
                                  <input
                                    type="checkbox"
                                    checked={approvedKeys.has(key)}
                                    onClick={(e) => e.stopPropagation()}
                                    onChange={() => toggleApproved(key)}
                                    className="h-4 w-4 rounded border-white/30 bg-transparent accent-indigo-500"
                                    title="Aprobar este cambio para aplicarlo"
                                  />
                                )}
                                <span className={`inline-flex items-center gap-1 rounded-full border px-2 py-0.5 text-xs font-semibold ${config.badgeClass}`}>
                                  <Icon className="h-3 w-3" /> {config.label}
                                </span>
                                <span className="text-sm text-white/90">{item.Title}</span>
                              </span>
                              {hasDetail ? (expanded ? <ChevronUp className="h-4 w-4 text-white/40" /> : <ChevronDown className="h-4 w-4 text-white/40" />) : null}
                            </button>
                            {expanded && (
                              <div className="mt-2 space-y-2 text-sm">
                                <p className="text-white/60">{item.Rationale}</p>
                                {item.RelatedChangeTopics.length > 0 && (
                                  <p className="text-xs text-white/40">
                                    Cambios relacionados: {item.RelatedChangeTopics.join(', ')}
                                  </p>
                                )}
                                <EngramChangeDetail item={item} />
                              </div>
                            )}
                          </li>
                        );
                      })}
                  </ul>
                </div>
              ))}
            </div>

            <div className="mt-8 rounded-2xl border border-fuchsia-500/20 bg-gradient-to-br from-fuchsia-500/10 via-indigo-500/5 to-sky-500/10 p-5">
              <p className="flex items-center gap-2 text-xs font-semibold uppercase tracking-wide text-fuchsia-300">
                <Settings2 className="h-4 w-4" /> Configuración con la que se generarán los Engrams
              </p>
              {!configSummary ? (
                <p className="mt-2 text-sm text-white/50">Cargando configuración del curso…</p>
              ) : (
                <>
                  <p className="mt-2 text-sm text-white/70">
                    Confirma que esta es la configuración correcta antes de regenerar los Engrams aprobados —
                    Teaching, Recall, Assessment, Workplace/Hipótesis y Knowledge Graph (cuando aplique) se
                    regeneran desde cero con estos ajustes. <span className="text-emerald-300 font-semibold">Ya no existe DeepDive</span> — fue
                    reemplazado por "Aplica tu conocimiento".
                  </p>
                  <div className="mt-4 grid grid-cols-1 gap-3 text-sm sm:grid-cols-2 lg:grid-cols-3">
                    <ConfigChip label="Recall" value={configSummary.IncludeRecallStep ? `Sí · ${configSummary.RecallItemsRequired ?? '—'} ítems` : 'No'} />
                    <ConfigChip
                      label="Assessment"
                      value={
                        configSummary.IncludeAssessmentStep
                          ? `Sí · ${configSummary.AssessmentQuestionsPerRound ?? '—'} preguntas (${configSummary.AssessmentQuestionType ?? '—'})`
                          : 'No'
                      }
                    />
                    <ConfigChip label="Aplica tu conocimiento" value={`Máx. ${configSummary.MaxApplyYourKnowledgeCardsPerNode ?? '—'} tarjetas/nodo`} />
                    <ConfigChip
                      label="Knowledge Graph"
                      value={
                        configSummary.IncludeKnowledgeGraphEntities || configSummary.IncludeKnowledgeGraphConnections
                          ? `Entidades: ${configSummary.IncludeKnowledgeGraphEntities ? 'sí' : 'no'} · Conexiones: ${configSummary.IncludeKnowledgeGraphConnections ? 'sí' : 'no'}`
                          : 'Desactivado'
                      }
                    />
                    <ConfigChip label="Estilo de imágenes" value={configSummary.ImageStyleDescription || 'Predeterminado'} />
                    <ConfigChip label="Logo de marca" value={configSummary.BrandLogoStoragePath ? 'Configurado' : 'Ninguno'} />
                    <ConfigChip label="Lección con escenas" value={configSummary.UseScenedLecture ? 'Sí' : 'No'} />
                    <ConfigChip label="Aplicación en el trabajo" value={configSummary.IncludeWorkplaceApplicationStep ? 'Sí' : 'No'} />
                    <ConfigChip label="Hipótesis" value={configSummary.IncludeHypothesisStep ? 'Sí' : 'No'} />
                    <ConfigChip label="Profesor Q&A" value={configSummary.ShowQaProfessorStep ? (configSummary.EnableQaProfessorVoice ? 'Sí · con voz' : 'Sí · sin voz') : 'No'} />
                  </div>
                  <label className="mt-4 flex items-start gap-2 text-sm text-white/80">
                    <input
                      type="checkbox"
                      checked={confirmConfig}
                      onChange={(e) => setConfirmConfig(e.target.checked)}
                      className="mt-0.5 h-4 w-4 rounded border-white/30 bg-transparent accent-fuchsia-500"
                    />
                    Confirmo que esta configuración es correcta para regenerar los Engrams aprobados.
                  </label>
                </>
              )}
            </div>

            {alreadyApplied && !applyResult && (
              <div className="mt-4 flex items-center gap-2 rounded-xl border border-emerald-500/30 bg-emerald-500/10 px-4 py-3 text-sm text-emerald-200">
                <CheckCircle2 className="h-4 w-4 shrink-0" />
                Estos cambios ya fueron aplicados{alreadyAppliedAtUtc ? ` el ${new Date(alreadyAppliedAtUtc).toLocaleString()}` : ''}. Puedes volver a aplicarlos si lo necesitas (por ejemplo, tras ajustar la propuesta).
              </div>
            )}

            <div className="mt-6 flex flex-wrap items-center gap-3 rounded-2xl border border-emerald-500/30 bg-gradient-to-r from-emerald-500/10 via-indigo-500/10 to-fuchsia-500/10 p-4">
              <button
                type="button"
                onClick={handleApply}
                disabled={applying || approvedCount === 0 || !confirmConfig}
                className="inline-flex items-center gap-2 rounded-xl bg-gradient-to-r from-emerald-500 to-fuchsia-500 px-5 py-2.5 text-sm font-bold text-white shadow-lg shadow-fuchsia-500/20 hover:brightness-110 disabled:cursor-not-allowed disabled:opacity-50 disabled:brightness-75"
              >
                <Sparkles className="h-4 w-4" />
                {applying
                  ? 'Aplicando y regenerando…'
                  : alreadyApplied
                    ? `Volver a aplicar cambios aprobados (${approvedCount})`
                    : `Aplicar cambios aprobados (${approvedCount})`}
              </button>
              <p className="text-xs text-white/50">
                {!confirmConfig
                  ? 'Primero confirma la configuración de arriba.'
                  : approvedCount === 0
                    ? 'Selecciona al menos un cambio para aplicar.'
                    : 'Se aplicarán los cambios seleccionados y se regenerará todo (Teaching/Recall/Assessment/Knowledge Graph/imágenes) para esos Engrams en una sola corrida.'}
              </p>
            </div>

            {applyResult && !applying && (
              <div className="mt-4 flex items-center gap-2 rounded-xl border border-emerald-500/30 bg-emerald-500/10 px-4 py-3 text-sm text-emerald-200">
                <CheckCircle2 className="h-4 w-4 shrink-0" />
                Aplicado: {applyResult.modified} modificados, {applyResult.added} nuevos, {applyResult.removed} eliminados.
                {pedagogyRun?.Stage === 'Completed' && ' Regeneración completada.'}
                {pedagogyRun?.Stage === 'Failed' && ` Regeneración falló: ${pedagogyRun.ErrorMessage ?? ''}`}
              </div>
            )}
          </>
        )}
      </div>

      {applying && (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-slate-950/90 backdrop-blur-sm">
          <div className="w-full max-w-lg rounded-xl border border-white/10 bg-slate-900 p-8 shadow-2xl">
            <div className="flex flex-col items-center gap-2 text-center">
              <Loader2 className="h-10 w-10 animate-spin text-fuchsia-400" />
              <p className="text-lg font-semibold">Aplicando y regenerando Engrams…</p>
              <p className="text-sm text-white/60">
                No cierres ni navegues fuera de esta pantalla. Se están regenerando Teaching, Recall,
                Assessment, Workplace/Hipótesis y Knowledge Graph (cuando aplique) para cada Engram
                modificado o nuevo.
              </p>
            </div>
            <div className="mt-6 space-y-3 text-left">
              <PedagogyProgressStep status={applyResult ? 'done' : 'active'} title="Aplicar texto aprobado" detail="Modificando, creando y marcando como eliminados los Engrams aprobados." />
              <PedagogyProgressStep
                status={!pedagogyRun ? 'pending' : pedagogyRun.Stage === 'Completed' ? 'done' : pedagogyRun.Stage === 'Failed' ? 'failed' : 'active'}
                title="Generación académica (Teaching, Recall, Assessment, Workplace, Hipótesis, Knowledge Graph)"
                detail={pedagogyRun?.Stage === 'Failed' ? pedagogyRun.ErrorMessage ?? 'Falló la generación.' : pedagogyRun?.CurrentStepDescription || 'Esperando a que inicie…'}
              />
            </div>
          </div>
        </div>
      )}
    </div>
  );
}

/** Renders the "qué cambió" evidence for one proposal item:
 * - Modified: a paragraph-level diff of OriginalText vs ProposedText (unchanged paragraphs muted,
 *   additions highlighted green, removed paragraphs struck through red) — directly answers "en
 *   qué se modificó" instead of dumping the whole drafted replacement text.
 * - Removed: the current text that would go away, muted.
 * - New: the drafted new Engram content, plain (nothing to diff against).
 * - Unchanged: nothing to show beyond the rationale already rendered by the caller.
 * Inline "[Imagen real adjunta...]" description blocks (internal vision-pipeline context, not
 * instructional content) are pulled out of both texts and shown in a separate collapsible so they
 * don't clutter the diff. */
function EngramChangeDetail({ item }: { item: EngramGapRestructureItemDto }) {
  const [showImageNotes, setShowImageNotes] = useState(false);

  if (item.Action === 'Unchanged') return null;

  if (item.Action === 'New') {
    const { body, imageNotes } = splitImageNotes(item.ProposedText ?? '');
    return (
      <div className="space-y-2">
        <div className="rounded-lg border border-emerald-500/20 bg-emerald-500/[0.06] p-3 text-white/80 whitespace-pre-wrap">
          {body}
        </div>
        <ImageNotesToggle notes={imageNotes} show={showImageNotes} onToggle={() => setShowImageNotes((v) => !v)} />
      </div>
    );
  }

  if (item.Action === 'Removed') {
    const { body, imageNotes } = splitImageNotes(item.OriginalText ?? '');
    return (
      <div className="space-y-2">
        <div className="rounded-lg border border-rose-500/20 bg-rose-500/[0.06] p-3 text-white/50 line-through whitespace-pre-wrap">
          {body}
        </div>
        <ImageNotesToggle notes={imageNotes} show={showImageNotes} onToggle={() => setShowImageNotes((v) => !v)} />
      </div>
    );
  }

  // Modified
  if (!item.OriginalText || !item.ProposedText) {
    // Shouldn't happen for a well-formed Modified item, but fall back to showing whatever we have.
    const { body, imageNotes } = splitImageNotes(item.ProposedText ?? item.OriginalText ?? '');
    return (
      <div className="space-y-2">
        <div className="rounded-lg border border-white/10 bg-black/20 p-3 text-white/80 whitespace-pre-wrap">{body}</div>
        <ImageNotesToggle notes={imageNotes} show={showImageNotes} onToggle={() => setShowImageNotes((v) => !v)} />
      </div>
    );
  }

  const { body: originalBody, imageNotes: originalNotes } = splitImageNotes(item.OriginalText);
  const { body: proposedBody, imageNotes: proposedNotes } = splitImageNotes(item.ProposedText);
  const imageNotes = proposedNotes.length > 0 ? proposedNotes : originalNotes;
  const blocks = diffParagraphs(originalBody, proposedBody);
  const hasChange = blocks.some((b) => b.type !== 'unchanged');

  return (
    <div className="space-y-2">
      {!hasChange && (
        <p className="text-xs text-amber-300/80">
          El agente marcó este Engram como modificado pero el texto propuesto es idéntico al actual —
          revisa con atención antes de aprobar.
        </p>
      )}
      <div className="rounded-lg border border-white/10 bg-black/20 p-3 space-y-2">
        {blocks.map((block, idx) => {
          if (block.type === 'unchanged') {
            return (
              <p key={idx} className="whitespace-pre-wrap text-white/40">
                {block.text}
              </p>
            );
          }
          if (block.type === 'added') {
            return (
              <p key={idx} className="whitespace-pre-wrap rounded border-l-2 border-emerald-400 bg-emerald-500/10 px-2 py-1 text-emerald-200">
                + {block.text}
              </p>
            );
          }
          if (block.type === 'removed') {
            return (
              <p key={idx} className="whitespace-pre-wrap rounded border-l-2 border-rose-400 bg-rose-500/10 px-2 py-1 text-rose-300 line-through">
                − {block.text}
              </p>
            );
          }
          // 'changed' — a replaced paragraph, diffed word-by-word so only the actual edit stands out.
          return (
            <p key={idx} className="whitespace-pre-wrap rounded border-l-2 border-amber-400 bg-amber-500/5 px-2 py-1 text-white/70">
              {block.segments.map((seg, segIdx) => {
                if (seg.type === 'same') return <span key={segIdx}>{seg.text}</span>;
                if (seg.type === 'add') {
                  return (
                    <span key={segIdx} className="rounded bg-emerald-500/20 text-emerald-200">
                      {seg.text}
                    </span>
                  );
                }
                return (
                  <span key={segIdx} className="rounded bg-rose-500/20 text-rose-300 line-through">
                    {seg.text}
                  </span>
                );
              })}
            </p>
          );
        })}
      </div>
      <ImageNotesToggle notes={imageNotes} show={showImageNotes} onToggle={() => setShowImageNotes((v) => !v)} />
    </div>
  );
}

function ImageNotesToggle({ notes, show, onToggle }: { notes: string[]; show: boolean; onToggle: () => void }) {
  if (notes.length === 0) return null;
  return (
    <div className="text-xs">
      <button type="button" onClick={onToggle} className="text-white/40 hover:text-white/70 underline">
        {show ? 'Ocultar' : 'Ver'} descripción de imagen ({notes.length}) — contexto interno, no es contenido instruccional
      </button>
      {show && (
        <div className="mt-1 space-y-1 rounded-lg border border-white/10 bg-white/[0.02] p-2 text-white/50 whitespace-pre-wrap">
          {notes.map((note, idx) => (
            <p key={idx}>{note}</p>
          ))}
        </div>
      )}
    </div>
  );
}

/** Small read-only key/value pill used in the config-confirmation panel. */
function ConfigChip({ label, value }: { label: string; value: string }) {
  return (
    <div className="rounded-xl border border-white/10 bg-black/20 px-3 py-2">
      <p className="text-[11px] uppercase tracking-wide text-white/40">{label}</p>
      <p className="mt-0.5 text-sm font-medium text-white/90">{value}</p>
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
