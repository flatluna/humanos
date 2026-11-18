import { useEffect, useRef, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { X, Sparkles, Loader2, ChevronRight, ChevronLeft, GripVertical, Trash2, AlertTriangle, ImagePlus } from 'lucide-react';
import {
  previewCapabilityOutline,
  readFileAsBase64,
  type CapabilityOutlineNode,
} from '../lib/api/pdfPipelineApi';
import {
  startStructuredLearningModuleAddition,
  getStructuredLearningModuleAdditionStatus,
  type StructuredLearningModuleAdditionRunStatus,
} from '../lib/api/structuredLearningApi';
import FileDropzone from './FileDropzone';

const POLL_INTERVAL_MS = 2500;

type SourceType = 'text' | 'pdf';

/** A single row in the editable Engram-title outline, between the AI
 * proposal and the actual generation run — same shape as
 * CapabilityOutlineNode but flattened to just what this modal needs. */
interface EngramDraft {
  title: string;
  instruction: string;
  /** Real chart/data images (e.g. histograms) to attach to this specific
   * Engram (2026-11-12) — converted to base64 and sent alongside the
   * generation request; see structuredLearningApi's
   * StructuredLearningModuleEngramImageRequest doc comment. */
  chartImageFiles: File[];
}

/** Minimum instruction length (characters) below which we consider the
 * source text too thin to produce a well-developed Engram — below this we
 * fall back to the node's own slice/Content/Title instead of an even
 * shorter candidate. Purely a heuristic, not a hard validation rule. */
const MIN_RICH_INSTRUCTION_LENGTH = 200;

/**
 * Builds a per-node instruction with real substance (2026-11-13) instead
 * of just the node's bare Title or its (usually empty, for idea/text
 * input — see CapabilityOutlineNode.Content's own doc comment) `Content`
 * field. For the idea/text source, `previewCapabilityOutline` locates each
 * node's `StartMarker` inside the full `ExpandedDocumentText` it had
 * IdeaToDocumentAgent write — so the verbatim paragraph(s) between one
 * node's marker and the next node's marker is the actual rich text the
 * outline review step shows token/character counts for. Slicing it here
 * and sending it as the Engram's generation instruction (instead of a
 * one-line summary) is what makes the generated Engram content
 * substantial rather than a single thin sentence.
 */
function buildRichInstructions(nodes: CapabilityOutlineNode[], expandedDocumentText: string | null): string[] {
  if (!expandedDocumentText) {
    // PDF source (or no expanded text available): fall back to whatever
    // the backend gave us — Content when present, else the bare title.
    return nodes.map((n) => n.Content?.trim() || n.Title);
  }
  // Mirror the backend's own sequential marker search (CapabilityOutline
  // PreviewService advances `searchFrom` past each located marker) instead
  // of an independent `indexOf` per node. Plain independent `indexOf`
  // resolved every node's marker to the SAME earliest offset whenever two
  // nodes' StartMarker text collided/overlapped, which made every single
  // node's "next marker" lookup fail to find anything past that shared
  // offset — collapsing the slice for EVERY node to "offset 0 to end of
  // document", i.e. the full expanded text duplicated into every Engram's
  // instruction (2026-11-14 fix for "repite el mismo texto en todos los
  // engrams").
  let searchFrom = 0;
  const markerPositions = nodes.map((n) => {
    if (!n.StartMarker) return -1;
    let offset = expandedDocumentText.indexOf(n.StartMarker, searchFrom);
    if (offset < 0) offset = expandedDocumentText.indexOf(n.StartMarker);
    if (offset < 0) return -1;
    searchFrom = offset + 1;
    return offset;
  });
  return nodes.map((n, i) => {
    const existing = n.Content?.trim() ?? '';
    const start = markerPositions[i];
    if (start < 0) {
      return existing.length >= MIN_RICH_INSTRUCTION_LENGTH ? existing : existing || n.Title;
    }
    const nextStart = markerPositions.slice(i + 1).find((p) => p > start);
    const end = nextStart !== undefined ? nextStart : expandedDocumentText.length;
    const slice = expandedDocumentText.slice(start, end).trim();
    if (slice.length >= existing.length) {
      return slice || n.Title;
    }
    return existing || n.Title;
  });
}

/**
 * "Add AI module" wizard (2026-11-12) — mirrors /new-structured-learning's
 * own index-generation+approval flow, but scoped to adding ONE brand-new
 * chapter to an ALREADY EXISTING document: (1) chapter title + content
 * source (idea text or PDF) + where to insert it, (2) AI-proposed Engram
 * outline via previewCapabilityOutline (UNCHANGED, same call the main
 * wizard uses) shown for approval/editing, (3) kick off the background
 * run (startStructuredLearningModuleAddition) and poll its progress,
 * exactly like the pedagogy "Generating..." banners elsewhere in Studio.
 */
export default function AddStructuredLearningModuleModal({
  documentId,
  chapterTitles,
  languageCode,
  onClose,
  onCompleted,
}: {
  documentId: string;
  /** Existing chapter titles in document order — powers the "insert
   * after" position selector. */
  chapterTitles: string[];
  languageCode: 'es' | 'en';
  onClose: () => void;
  onCompleted: () => void;
}) {
  const { t } = useTranslation();
  const [step, setStep] = useState<1 | 2 | 3>(1);

  // Step 1 — module definition
  const [chapterTitle, setChapterTitle] = useState('');
  const [sourceType, setSourceType] = useState<SourceType>('text');
  const [ideaText, setIdeaText] = useState('');
  const [file, setFile] = useState<File | null>(null);
  const [insertPosition, setInsertPosition] = useState<string>('end');
  const [usePerplexitySearch, setUsePerplexitySearch] = useState(false);
  const [chapterLogoFile, setChapterLogoFile] = useState<File | null>(null);
  const [chapterImageStyleDescription, setChapterImageStyleDescription] = useState('');

  // Step 2 — outline preview/approval
  const [outlineLoading, setOutlineLoading] = useState(false);
  const [outlineError, setOutlineError] = useState<string | null>(null);
  const [engrams, setEngrams] = useState<EngramDraft[]>([]);

  // Step 3 — background run
  const [runStatus, setRunStatus] = useState<StructuredLearningModuleAdditionRunStatus | null>(null);
  const [startError, setStartError] = useState<string | null>(null);
  // Guards against a double-click (or double event fire) on "Approve and
  // generate module" sending two concurrent StartStructuredLearningModuleAddition
  // requests — each would create its OWN set of Engrams in the same new
  // chapter and race on SortOrder, producing duplicated/missing Engrams
  // (2026-11-12 fix).
  const [isStartingGeneration, setIsStartingGeneration] = useState(false);
  const pollRef = useRef<ReturnType<typeof setInterval> | null>(null);

  useEffect(() => {
    return () => {
      if (pollRef.current) clearInterval(pollRef.current);
    };
  }, []);

  const canAdvanceFromStep1 =
    chapterTitle.trim().length > 0 && (sourceType === 'pdf' ? !!file : ideaText.trim().length > 0);

  async function handleGenerateOutline() {
    setOutlineLoading(true);
    setOutlineError(null);
    try {
      let nodes: CapabilityOutlineNode[] = [];
      let expandedDocumentText: string | null = null;
      if (sourceType === 'pdf' && file) {
        const contentBase64 = await readFileAsBase64(file);
        const result = await previewCapabilityOutline({ fileName: file.name, contentBase64 });
        nodes = result.Chapters.flatMap((c) => c.Nodes);
      } else if (sourceType === 'text' && ideaText.trim()) {
        const trimmedIdeaText = ideaText.trim();
        // If the user already pasted a COMPLETE document with its own
        // explicit "## Heading" markdown structure (2+ matches), use the
        // alreadyExpandedText entry point instead of text+capabilityName:
        // the latter always runs the text through IdeaToDocumentAgent's
        // expansion FIRST, which can reword/merge the author's own
        // headings before detection ever sees them (reported 2026-11-14:
        // "no respeto las subsecciones invento todo"). alreadyExpandedText
        // skips that expansion entirely — detection runs directly against
        // the user's own text, verbatim, honoring every heading as a real
        // engram boundary.
        const hasExplicitMarkdownStructure = (trimmedIdeaText.match(/^ {0,3}#{2,4} +\S/gm)?.length ?? 0) >= 2;
        const result = hasExplicitMarkdownStructure
          ? await previewCapabilityOutline({ alreadyExpandedText: trimmedIdeaText })
          : await previewCapabilityOutline({
              text: trimmedIdeaText,
              capabilityName: chapterTitle.trim(),
              languageCode,
            });
        nodes = result.Chapters.flatMap((c) => c.Nodes);
        expandedDocumentText = result.ExpandedDocumentText;
      }
      if (nodes.length === 0) {
        setOutlineError(t('addStructuredLearningModuleModal.outlineEmpty'));
        return;
      }
      const instructions = buildRichInstructions(nodes, expandedDocumentText);
      setEngrams(
        nodes.map((n, i) => ({
          title: n.Title,
          instruction: instructions[i],
          chartImageFiles: [],
        }))
      );
      setStep(2);
    } catch (err) {
      setOutlineError(err instanceof Error ? err.message : String(err));
    } finally {
      setOutlineLoading(false);
    }
  }

  function updateEngram(index: number, patch: Partial<EngramDraft>) {
    setEngrams((prev) => prev.map((e, i) => (i === index ? { ...e, ...patch } : e)));
  }

  function addChartImages(index: number, files: FileList | null) {
    if (!files || files.length === 0) return;
    setEngrams((prev) =>
      prev.map((e, i) => (i === index ? { ...e, chartImageFiles: [...e.chartImageFiles, ...Array.from(files)] } : e))
    );
  }

  function removeChartImage(index: number, imageIndex: number) {
    setEngrams((prev) =>
      prev.map((e, i) => (i === index ? { ...e, chartImageFiles: e.chartImageFiles.filter((_, fi) => fi !== imageIndex) } : e))
    );
  }

  function removeEngram(index: number) {
    setEngrams((prev) => prev.filter((_, i) => i !== index));
  }

  function moveEngram(index: number, direction: -1 | 1) {
    setEngrams((prev) => {
      const target = index + direction;
      if (target < 0 || target >= prev.length) return prev;
      const next = [...prev];
      [next[index], next[target]] = [next[target], next[index]];
      return next;
    });
  }

  async function handleStartGeneration() {
    if (engrams.length === 0 || isStartingGeneration) return;
    setIsStartingGeneration(true);
    setStartError(null);
    try {
      const insertAtBeginning = insertPosition === 'beginning';
      const insertAfterChapterTitle = insertPosition !== 'beginning' && insertPosition !== 'end' ? insertPosition : null;
      const engramPayloads = await Promise.all(
        engrams.map(async (e) => ({
          title: e.title,
          instruction: e.instruction,
          chartImages: await Promise.all(
            e.chartImageFiles.map(async (file) => ({
              contentBase64: await readFileAsBase64(file),
              contentType: file.type || 'image/png',
            }))
          ),
        }))
      );
      const status = await startStructuredLearningModuleAddition(
        documentId,
        chapterTitle.trim(),
        engramPayloads,
        languageCode,
        insertAfterChapterTitle,
        insertAtBeginning,
        'AiGenerated',
        usePerplexitySearch,
        chapterImageStyleDescription.trim() || null,
        chapterLogoFile ? await readFileAsBase64(chapterLogoFile) : null
      );
      setRunStatus(status);
      setStep(3);
      pollRef.current = setInterval(async () => {
        try {
          const latest = await getStructuredLearningModuleAdditionStatus(status.RunId);
          setRunStatus(latest);
          if (latest.Stage === 'Completed' || latest.Stage === 'Failed') {
            if (pollRef.current) clearInterval(pollRef.current);
            if (latest.Stage === 'Completed') onCompleted();
          }
        } catch {
          // transient polling error — keep trying on the next tick.
        }
      }, POLL_INTERVAL_MS);
    } catch (err) {
      setStartError(err instanceof Error ? err.message : String(err));
    } finally {
      setIsStartingGeneration(false);
    }
  }

  function handleClose() {
    if (step === 3 && runStatus?.Stage === 'Running') return;
    onClose();
  }

  return (
    <div className="fixed inset-0 z-50 flex items-center justify-center bg-slate-950/70 p-4 backdrop-blur-sm" onClick={handleClose}>
      <div
        className="max-h-[90vh] w-full max-w-2xl overflow-y-auto rounded-2xl border border-white/10 bg-slate-950 p-6 shadow-2xl shadow-black/40"
        onClick={(e) => e.stopPropagation()}
      >
        <div className="mb-4 flex items-start justify-between gap-3">
          <h2 className="flex items-center gap-2 text-lg font-semibold text-white">
            <Sparkles className="h-5 w-5 text-brand-400" />
            {t('addStructuredLearningModuleModal.title')}
          </h2>
          <button
            type="button"
            onClick={handleClose}
            disabled={step === 3 && runStatus?.Stage === 'Running'}
            className="rounded-full p-1 text-slate-400 hover:bg-white/10 hover:text-white disabled:opacity-40"
          >
            <X className="h-5 w-5" />
          </button>
        </div>

        {step === 1 && (
          <div className="space-y-5">
            <div>
              <label className="mb-1.5 block text-xs font-medium text-slate-400">
                {t('addStructuredLearningModuleModal.chapterTitleLabel')}
              </label>
              <input
                type="text"
                value={chapterTitle}
                onChange={(e) => setChapterTitle(e.target.value)}
                placeholder={t('addStructuredLearningModuleModal.chapterTitlePlaceholder')}
                className="input w-full"
              />
            </div>

            <div>
              <p className="mb-2 text-xs font-medium uppercase tracking-wide text-slate-400">
                {t('addStructuredLearningModuleModal.sourceLabel')}
              </p>
              <div className="grid grid-cols-2 gap-2">
                <button
                  type="button"
                  onClick={() => setSourceType('text')}
                  className={`rounded-xl border px-3 py-2.5 text-sm font-medium transition-colors ${
                    sourceType === 'text' ? 'border-brand-500/50 bg-brand-500/10 text-white' : 'border-white/10 bg-white/[0.02] text-slate-300 hover:bg-white/[0.05]'
                  }`}
                >
                  {t('addStructuredLearningModuleModal.sourceText')}
                </button>
                <button
                  type="button"
                  onClick={() => setSourceType('pdf')}
                  className={`rounded-xl border px-3 py-2.5 text-sm font-medium transition-colors ${
                    sourceType === 'pdf' ? 'border-brand-500/50 bg-brand-500/10 text-white' : 'border-white/10 bg-white/[0.02] text-slate-300 hover:bg-white/[0.05]'
                  }`}
                >
                  {t('addStructuredLearningModuleModal.sourcePdf')}
                </button>
              </div>

              {sourceType === 'text' ? (
                <textarea
                  value={ideaText}
                  onChange={(e) => setIdeaText(e.target.value)}
                  rows={5}
                  placeholder={t('addStructuredLearningModuleModal.ideaPlaceholder')}
                  className="input mt-3 w-full"
                />
              ) : (
                <div className="mt-3">
                  <FileDropzone file={file} onFileSelected={setFile} />
                </div>
              )}
            </div>

            <div>
              <p className="mb-1.5 text-xs font-medium uppercase tracking-wide text-slate-400">
                {t('addStructuredLearningModuleModal.insertPositionLabel')}
              </p>
              <select value={insertPosition} onChange={(e) => setInsertPosition(e.target.value)} className="input w-full">
                <option value="beginning">{t('addStructuredLearningModuleModal.insertAtBeginning')}</option>
                {chapterTitles.map((title) => (
                  <option key={title} value={title}>
                    {t('addStructuredLearningModuleModal.insertAfter', { title })}
                  </option>
                ))}
                <option value="end">{t('addStructuredLearningModuleModal.insertAtEnd')}</option>
              </select>
            </div>

            <label className="flex items-start gap-2.5 rounded-xl border border-white/10 bg-white/[0.02] p-3 text-sm text-slate-300">
              <input
                type="checkbox"
                checked={usePerplexitySearch}
                onChange={(e) => setUsePerplexitySearch(e.target.checked)}
                className="mt-0.5 h-4 w-4 flex-none rounded border-white/20 bg-white/5 text-brand-500 focus:ring-brand-500"
              />
              <span>
                <span className="font-medium text-white">{t('addStructuredLearningModuleModal.enrichWithWebSearchLabel')}</span>
                <br />
                <span className="text-xs text-slate-400">{t('addStructuredLearningModuleModal.enrichWithWebSearchHint')}</span>
              </span>
            </label>

            <div className="rounded-xl border border-white/10 bg-white/[0.02] p-3">
              <p className="mb-2 text-xs font-medium uppercase tracking-wide text-slate-400">
                {t('addStructuredLearningModuleModal.chapterDesignSectionTitle')}
              </p>
              <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
                <div>
                  <label className="mb-1.5 block text-xs font-medium text-slate-200">
                    {t('addStructuredLearningModuleModal.chapterLogoLabel')}
                  </label>
                  <FileDropzone
                    file={chapterLogoFile}
                    onFileSelected={setChapterLogoFile}
                    accept="image/png"
                  />
                  <p className="mt-1 text-[11px] text-slate-500">{t('addStructuredLearningModuleModal.chapterLogoHint')}</p>
                </div>
                <div>
                  <label className="mb-1.5 block text-xs font-medium text-slate-200">
                    {t('addStructuredLearningModuleModal.chapterImageStyleLabel')}
                  </label>
                  <textarea
                    value={chapterImageStyleDescription}
                    onChange={(e) => setChapterImageStyleDescription(e.target.value)}
                    rows={3}
                    maxLength={2000}
                    placeholder={t('addStructuredLearningModuleModal.chapterImageStylePlaceholder')}
                    className="input w-full text-xs"
                  />
                  <p className="mt-1 text-[11px] text-slate-500">{t('addStructuredLearningModuleModal.chapterImageStyleHint')}</p>
                </div>
              </div>
            </div>

            {outlineError && (
              <p className="flex items-start gap-2 rounded-lg border border-red-500/30 bg-red-500/10 px-3 py-2 text-sm text-red-300">
                <AlertTriangle className="mt-0.5 h-4 w-4 flex-none" /> {outlineError}
              </p>
            )}

            <div className="flex items-center justify-end gap-3">
              <button
                type="button"
                onClick={handleClose}
                className="rounded-xl border border-white/10 bg-white/[0.03] px-4 py-2 text-sm font-medium text-slate-200 hover:bg-white/[0.06]"
              >
                {t('common.cancel')}
              </button>
              <button
                type="button"
                onClick={handleGenerateOutline}
                disabled={!canAdvanceFromStep1 || outlineLoading}
                className="inline-flex items-center gap-2 rounded-xl bg-gradient-to-r from-brand-500 to-accent-500 px-5 py-2 text-sm font-semibold text-white shadow-lg shadow-brand-500/25 disabled:cursor-not-allowed disabled:opacity-40"
              >
                {outlineLoading ? <Loader2 className="h-4 w-4 animate-spin" /> : null}
                {t('addStructuredLearningModuleModal.generateOutlineButton')} <ChevronRight className="h-4 w-4" />
              </button>
            </div>
          </div>
        )}

        {step === 2 && (
          <div className="space-y-4">
            <p className="text-sm text-slate-400">{t('addStructuredLearningModuleModal.outlineReviewHint')}</p>
            <ul className="space-y-2">
              {engrams.map((engram, index) => (
                <li key={index} className="rounded-xl border border-white/10 bg-white/[0.02] p-3">
                  <div className="flex items-start gap-2">
                    <GripVertical className="mt-2 h-4 w-4 flex-none text-slate-600" />
                    <div className="min-w-0 flex-1 space-y-2">
                      <input
                        type="text"
                        value={engram.title}
                        onChange={(e) => updateEngram(index, { title: e.target.value })}
                        className="input w-full font-medium"
                      />
                      <textarea
                        value={engram.instruction}
                        onChange={(e) => updateEngram(index, { instruction: e.target.value })}
                        rows={4}
                        className="input w-full text-xs text-slate-400"
                      />
                      {engram.instruction.trim().length < MIN_RICH_INSTRUCTION_LENGTH && (
                        <p className="flex items-center gap-1 text-[11px] text-amber-400">
                          <AlertTriangle className="h-3 w-3 flex-none" />
                          {t('addStructuredLearningModuleModal.thinContentWarning')}
                        </p>
                      )}
                      <div className="flex flex-wrap items-center gap-2">
                        {engram.chartImageFiles.map((file, imageIndex) => (
                          <div key={imageIndex} className="group relative h-12 w-12 flex-none overflow-hidden rounded-lg border border-white/10 bg-white/5">
                            <img
                              src={URL.createObjectURL(file)}
                              alt={file.name}
                              className="h-full w-full object-cover"
                            />
                            <button
                              type="button"
                              onClick={() => removeChartImage(index, imageIndex)}
                              className="absolute inset-0 hidden items-center justify-center bg-black/60 group-hover:flex"
                              aria-label={t('addStructuredLearningModuleModal.removeChartImage')}
                            >
                              <Trash2 className="h-4 w-4 text-red-300" />
                            </button>
                          </div>
                        ))}
                        <label className="inline-flex cursor-pointer items-center gap-1 rounded-lg border border-dashed border-white/15 px-2 py-1.5 text-[11px] font-medium text-slate-400 hover:border-brand-400/50 hover:text-slate-200">
                          <ImagePlus className="h-3.5 w-3.5" />
                          {t('addStructuredLearningModuleModal.addChartImage')}
                          <input
                            type="file"
                            accept="image/png,image/jpeg"
                            multiple
                            className="hidden"
                            onChange={(e) => {
                              addChartImages(index, e.target.files);
                              e.target.value = '';
                            }}
                          />
                        </label>
                      </div>
                    </div>
                    <div className="flex flex-none flex-col gap-1">
                      <button
                        type="button"
                        onClick={() => moveEngram(index, -1)}
                        disabled={index === 0}
                        className="rounded p-1 text-slate-400 hover:bg-white/10 hover:text-white disabled:opacity-30"
                      >
                        ▲
                      </button>
                      <button
                        type="button"
                        onClick={() => moveEngram(index, 1)}
                        disabled={index === engrams.length - 1}
                        className="rounded p-1 text-slate-400 hover:bg-white/10 hover:text-white disabled:opacity-30"
                      >
                        ▼
                      </button>
                      <button
                        type="button"
                        onClick={() => removeEngram(index)}
                        className="rounded p-1 text-slate-400 hover:bg-red-500/20 hover:text-red-300"
                      >
                        <Trash2 className="h-3.5 w-3.5" />
                      </button>
                    </div>
                  </div>
                </li>
              ))}
            </ul>

            {startError && (
              <p className="flex items-start gap-2 rounded-lg border border-red-500/30 bg-red-500/10 px-3 py-2 text-sm text-red-300">
                <AlertTriangle className="mt-0.5 h-4 w-4 flex-none" /> {startError}
              </p>
            )}

            <div className="flex items-center justify-between gap-3">
              <button
                type="button"
                onClick={() => setStep(1)}
                className="inline-flex items-center gap-2 rounded-xl border border-white/10 bg-white/[0.03] px-4 py-2 text-sm font-medium text-slate-200 hover:bg-white/[0.06]"
              >
                <ChevronLeft className="h-4 w-4" /> {t('common.back')}
              </button>
              <button
                type="button"
                onClick={handleStartGeneration}
                disabled={engrams.length === 0 || isStartingGeneration}
                className="inline-flex items-center gap-2 rounded-xl bg-gradient-to-r from-brand-500 to-accent-500 px-5 py-2 text-sm font-semibold text-white shadow-lg shadow-brand-500/25 disabled:cursor-not-allowed disabled:opacity-40"
              >
                {isStartingGeneration
                  ? <Loader2 className="h-4 w-4 animate-spin" />
                  : <>{t('addStructuredLearningModuleModal.approveAndGenerateButton')} <ChevronRight className="h-4 w-4" /></>}
              </button>
            </div>
          </div>
        )}

        {step === 3 && runStatus && (
          <div className="space-y-4">
            <div className="rounded-xl border border-white/10 bg-white/[0.02] p-4">
              <div className="mb-2 flex items-center justify-between text-sm">
                <span className="font-medium text-white">
                  {runStatus.Stage === 'Completed'
                    ? t('addStructuredLearningModuleModal.runCompleted')
                    : runStatus.Stage === 'Failed'
                      ? t('addStructuredLearningModuleModal.runFailed')
                      : t('addStructuredLearningModuleModal.runInProgress')}
                </span>
                <span className="text-slate-400">
                  {runStatus.CompletedEngrams}/{runStatus.TotalEngrams}
                </span>
              </div>
              <div className="h-2 w-full overflow-hidden rounded-full bg-white/10">
                <div
                  className="h-full rounded-full bg-gradient-to-r from-brand-500 to-accent-500 transition-all"
                  style={{ width: `${runStatus.TotalEngrams > 0 ? (runStatus.CompletedEngrams / runStatus.TotalEngrams) * 100 : 0}%` }}
                />
              </div>
              {runStatus.Stage === 'Running' && runStatus.CurrentEngramTitle && (
                <p className="mt-2 flex items-center gap-2 text-xs text-slate-400">
                  <Loader2 className="h-3.5 w-3.5 animate-spin" /> {runStatus.CurrentEngramTitle}
                </p>
              )}
              {runStatus.Stage === 'Failed' && runStatus.ErrorMessage && (
                <p className="mt-2 text-xs text-red-300">{runStatus.ErrorMessage}</p>
              )}
            </div>

            <div className="flex items-center justify-end gap-3">
              <button
                type="button"
                onClick={onClose}
                disabled={runStatus.Stage === 'Running'}
                className="rounded-xl border border-white/10 bg-white/[0.03] px-4 py-2 text-sm font-medium text-slate-200 hover:bg-white/[0.06] disabled:cursor-not-allowed disabled:opacity-40"
              >
                {t('common.close')}
              </button>
            </div>
          </div>
        )}
      </div>
    </div>
  );
}
