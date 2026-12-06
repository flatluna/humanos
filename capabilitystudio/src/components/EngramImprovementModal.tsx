import { useEffect, useState } from 'react';
import {
  AlertTriangle,
  Check,
  ExternalLink,
  ImagePlus,
  Loader2,
  Search,
  Sparkles,
  WandSparkles,
  X,
} from 'lucide-react';
import {
  proposeEngramImprovement,
  type CapabilityOutlineChapter,
  type EngramImprovementProposal,
} from '../lib/api/pdfPipelineApi';

interface EngramImprovementModalProps {
  courseName: string;
  courseSummary: string;
  chapter: CapabilityOutlineChapter;
  chapterIndex: number;
  selectedEngramIndex: number;
  languageCode: 'es' | 'en';
  onClose: () => void;
  onSaveManual: (content: string) => void;
  onApplyProposal: (
    content: string,
    images: Array<{ Caption: string; ImageDataUrl: string; Prompt: string }>,
  ) => void;
}

export default function EngramImprovementModal({
  courseName,
  courseSummary,
  chapter,
  chapterIndex,
  selectedEngramIndex,
  languageCode,
  onClose,
  onSaveManual,
  onApplyProposal,
}: EngramImprovementModalProps) {
  const proposalCacheKey = `humanos.engramProposal.${chapter.Title}.${selectedEngramIndex}`;
  const node = chapter.Nodes[selectedEngramIndex];
  const english = languageCode === 'en';
  const [manualContent, setManualContent] = useState(node.Content ?? node.StartMarker ?? '');
  const [instruction, setInstruction] = useState('');
  const [useBingSearch, setUseBingSearch] = useState(false);
  const [generateImages, setGenerateImages] = useState(false);
  const [imageCount, setImageCount] = useState(1);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [proposal, setProposal] = useState<EngramImprovementProposal | null>(null);
  const [proposalContent, setProposalContent] = useState('');
  const [selectedImages, setSelectedImages] = useState<Record<number, boolean>>({});
  const [lightboxImage, setLightboxImage] = useState<{
    src: string;
    caption: string;
  } | null>(null);

  const originalContent = node.Content ?? node.StartMarker ?? '';

  useEffect(() => {
    const cached = sessionStorage.getItem(proposalCacheKey);
    if (!cached) return;
    try {
      const result = JSON.parse(cached) as EngramImprovementProposal;
      setProposal(result);
      setProposalContent(result.ProposedContent);
      setSelectedImages(
        Object.fromEntries(result.SuggestedImages.map((_, index) => [index, true])),
      );
    } catch {
      sessionStorage.removeItem(proposalCacheKey);
    }
  }, [proposalCacheKey]);

  async function generateProposal() {
    if (!instruction.trim()) return;
    setLoading(true);
    setError(null);
    setProposal(null);
    try {
      const result = await proposeEngramImprovement({
        CourseName: courseName,
        CourseSummary: courseSummary,
        ChapterTitle: chapter.Title,
        ChapterDescription: chapter.Description,
        ChapterEngrams: chapter.Nodes.map((item, index) => ({
          Index: index,
          Title: item.Title,
          Content: item.Content ?? item.StartMarker ?? '',
          IsDidacticContent: item.IsDidacticContent !== false,
          NonDidacticReason: item.NonDidacticReason,
        })),
        SelectedEngramIndex: selectedEngramIndex,
        UserInstruction: instruction.trim(),
        LanguageCode: languageCode,
        UseBingSearch: useBingSearch,
        GenerateImages: generateImages,
        ImageCount: imageCount,
      });
      setProposal(result);
      sessionStorage.setItem(proposalCacheKey, JSON.stringify(result));
      setProposalContent(result.ProposedContent);
      setSelectedImages(
        Object.fromEntries(result.SuggestedImages.map((_, index) => [index, true])),
      );
    } catch (err) {
      setError(err instanceof Error ? err.message : (english ? 'Could not generate a proposal.' : 'No se pudo generar la propuesta.'));
    } finally {
      setLoading(false);
    }
  }

  function applyProposal(includeImages: boolean) {
    if (!proposal || !proposalContent.trim()) return;
    onApplyProposal(
      proposalContent,
      includeImages
        ? proposal.SuggestedImages
            .filter((_, index) => selectedImages[index])
            .map((image) => ({
              Caption: image.Caption,
              ImageDataUrl: image.ImageDataUrl,
              Prompt: image.Prompt,
            }))
        : [],
    );
    sessionStorage.removeItem(proposalCacheKey);
  }

  return (
    <div
      className="fixed inset-0 z-[70] flex items-center justify-center bg-slate-950/80 p-4 backdrop-blur-sm"
      role="dialog"
      aria-modal="true"
      onClick={onClose}
    >
      <div
        className="flex max-h-[92vh] w-full max-w-6xl flex-col overflow-hidden rounded-2xl border border-white/10 bg-slate-900 shadow-2xl shadow-black/60"
        onClick={(event) => event.stopPropagation()}
      >
        <div className="flex items-center justify-between border-b border-white/10 px-5 py-4">
          <div className="min-w-0">
            <p className="text-[11px] font-semibold uppercase tracking-[0.14em] text-brand-300">
              {english ? `Chapter ${chapterIndex + 1} · Engram ${selectedEngramIndex + 1}` : `Capítulo ${chapterIndex + 1} · Engram ${selectedEngramIndex + 1}`}
            </p>
            <h2 className="truncate text-lg font-bold text-white">{node.Title}</h2>
          </div>
          <button type="button" onClick={onClose} className="rounded-lg p-2 text-slate-400 hover:bg-white/5 hover:text-white" aria-label={english ? 'Close' : 'Cerrar'}>
            <X className="h-5 w-5" />
          </button>
        </div>

        <div className="grid min-h-0 flex-1 grid-cols-1 overflow-y-auto lg:grid-cols-[minmax(0,1.05fr)_minmax(0,0.95fr)]">
          <section className="space-y-4 border-b border-white/10 p-5 lg:border-b-0 lg:border-r">
            <div>
              <label className="mb-1.5 block text-xs font-semibold text-slate-300">
                {english ? 'Engram content' : 'Contenido del Engram'}
              </label>
              <textarea
                value={manualContent}
                onChange={(event) => setManualContent(event.target.value)}
                rows={15}
                className="w-full resize-y rounded-xl border border-white/10 bg-black/20 p-3 text-sm leading-relaxed text-slate-100 outline-none focus:border-brand-400"
              />
            </div>

            <div className="flex flex-wrap items-center justify-between gap-3">
              <p className="text-xs text-slate-500">
                {english
                  ? 'Manual changes are applied only when you save.'
                  : 'Los cambios manuales se aplican únicamente al guardar.'}
              </p>
              <button
                type="button"
                onClick={() => onSaveManual(manualContent)}
                disabled={!manualContent.trim()}
                className="inline-flex items-center gap-2 rounded-lg bg-emerald-600 px-4 py-2 text-sm font-semibold text-white hover:bg-emerald-500 disabled:opacity-50"
              >
                <Check className="h-4 w-4" />
                {english ? 'Save manually' : 'Guardar manualmente'}
              </button>
            </div>
          </section>

          <section className="space-y-4 p-5">
            <div>
              <label className="mb-1.5 block text-xs font-semibold text-slate-300">
                {english ? 'Instruction for the AI' : 'Instrucción para la IA'}
              </label>
              <textarea
                value={instruction}
                onChange={(event) => setInstruction(event.target.value)}
                rows={4}
                placeholder={english
                  ? 'Improve clarity, add a practical example, focus on executive judgment...'
                  : 'Mejora la claridad, agrega un ejemplo práctico, enfócate en juicio ejecutivo...'}
                className="w-full resize-y rounded-xl border border-white/10 bg-black/20 p-3 text-sm text-slate-100 outline-none placeholder:text-slate-600 focus:border-violet-400"
              />
            </div>

            <div className="space-y-2 rounded-xl border border-white/10 bg-white/[0.03] p-3">
              <label className="flex cursor-pointer items-center gap-2 text-sm text-slate-200">
                <input
                  type="checkbox"
                  checked={useBingSearch}
                  onChange={(event) => setUseBingSearch(event.target.checked)}
                  className="rounded border-white/20 bg-slate-800 text-sky-500"
                />
                <Search className="h-4 w-4 text-sky-300" />
                {english ? 'Enrich with Bing Search and citations' : 'Enriquecer con Bing Search y citas'}
              </label>
              <label className="flex cursor-pointer items-center gap-2 text-sm text-slate-200">
                <input
                  type="checkbox"
                  checked={generateImages}
                  onChange={(event) => setGenerateImages(event.target.checked)}
                  className="rounded border-white/20 bg-slate-800 text-violet-500"
                />
                <ImagePlus className="h-4 w-4 text-violet-300" />
                {english ? 'Generate educational images' : 'Generar imágenes educativas'}
              </label>
              {generateImages && (
                <label className="flex items-center gap-2 pl-6 text-xs text-slate-400">
                  {english ? 'Images' : 'Imágenes'}
                  <select
                    value={imageCount}
                    onChange={(event) => setImageCount(Number(event.target.value))}
                    className="rounded-lg border border-white/10 bg-slate-800 px-2 py-1 text-white"
                  >
                    <option value={1}>1</option>
                    <option value={2}>2</option>
                    <option value={3}>3</option>
                  </select>
                </label>
              )}
            </div>

            <button
              type="button"
              onClick={() => void generateProposal()}
              disabled={loading || !instruction.trim()}
              className="inline-flex w-full items-center justify-center gap-2 rounded-xl bg-gradient-to-r from-violet-600 to-indigo-600 px-4 py-3 text-sm font-bold text-white shadow-lg shadow-violet-500/20 hover:from-violet-500 hover:to-indigo-500 disabled:opacity-50"
            >
              {loading ? <Loader2 className="h-4 w-4 animate-spin" /> : <WandSparkles className="h-4 w-4" />}
              {loading
                ? (english ? 'Creating proposal...' : 'Creando propuesta...')
                : (english ? 'Propose improvement with AI' : 'Proponer mejora con IA')}
            </button>

            {error && (
              <div className="flex items-start gap-2 rounded-xl border border-red-500/30 bg-red-500/10 p-3 text-sm text-red-300">
                <AlertTriangle className="mt-0.5 h-4 w-4 shrink-0" />
                {error}
              </div>
            )}

            {proposal && (
              <div className="space-y-4">
                {proposal.IsRejected ? (
                  <div className="rounded-xl border border-amber-500/30 bg-amber-500/10 p-4 text-sm text-amber-200">
                    <p className="font-semibold">{english ? 'Proposal rejected by safety rules' : 'Propuesta rechazada por reglas de seguridad'}</p>
                    <p className="mt-1">{proposal.RejectionReason}</p>
                  </div>
                ) : (
                  <>
                    <div className="rounded-xl border border-brand-400/25 bg-brand-500/5 p-4">
                      <div className="mb-2 flex items-center gap-2 text-sm font-semibold text-brand-200">
                        <Sparkles className="h-4 w-4" />
                        {english ? 'AI proposal — review before accepting' : 'Propuesta IA — revisa antes de aceptar'}
                      </div>
                      <ul className="space-y-1 text-xs text-slate-300">
                        {proposal.ChangeSummary.map((change, index) => (
                          <li key={index} className="flex gap-2">
                            <span className="text-brand-300">•</span>
                            <span>{change}</span>
                          </li>
                        ))}
                      </ul>
                    </div>

                    <div className="grid grid-cols-1 gap-3 xl:grid-cols-2">
                      <div>
                        <p className="mb-1.5 text-xs font-semibold text-slate-400">{english ? 'Original' : 'Original'}</p>
                        <div className="max-h-52 overflow-y-auto whitespace-pre-wrap rounded-lg border border-white/10 bg-black/20 p-3 text-xs text-slate-400">
                          {originalContent}
                        </div>
                      </div>
                      <div>
                        <p className="mb-1.5 text-xs font-semibold text-emerald-300">{english ? 'Proposed and editable' : 'Propuesta editable'}</p>
                        <textarea
                          value={proposalContent}
                          onChange={(event) => setProposalContent(event.target.value)}
                          rows={10}
                          className="w-full resize-y rounded-lg border border-emerald-500/30 bg-emerald-500/5 p-3 text-xs text-slate-100 outline-none focus:border-emerald-400"
                        />
                      </div>
                    </div>

                    {proposal.Citations.length > 0 && (
                      <div className="space-y-1 rounded-xl border border-sky-500/20 bg-sky-500/5 p-3">
                        <p className="text-xs font-semibold text-sky-300">{english ? 'Sources' : 'Fuentes'}</p>
                        {proposal.Citations.map((citation) => (
                          <a
                            key={citation.Url}
                            href={citation.Url}
                            target="_blank"
                            rel="noreferrer"
                            className="flex items-center gap-1.5 text-xs text-sky-200 hover:text-white"
                          >
                            <ExternalLink className="h-3 w-3" />
                            {citation.Title || citation.Url}
                          </a>
                        ))}
                      </div>
                    )}

                    {proposal.SuggestedImages.length > 0 && (
                      <div className="space-y-2">
                        <p className="text-xs font-semibold text-violet-300">
                          {english ? 'Suggested images' : 'Imágenes sugeridas'}
                        </p>
                        <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
                          {proposal.SuggestedImages.map((image, index) => (
                            <div key={index} className={`overflow-hidden rounded-xl border ${selectedImages[index] ? 'border-violet-400/60' : 'border-white/10 opacity-60'}`}>
                              <button
                                type="button"
                                onClick={() => setLightboxImage({ src: image.ImageDataUrl, caption: image.Caption })}
                                title={english ? 'Open full-size image' : 'Abrir imagen completa'}
                                className="block w-full cursor-zoom-in"
                              >
                                <img src={image.ImageDataUrl} alt={image.Caption} className="aspect-video w-full object-cover" />
                              </button>
                              <label className="flex cursor-pointer items-start gap-2 bg-white/[0.03] p-2 text-xs text-slate-300">
                                <input
                                  type="checkbox"
                                  checked={selectedImages[index] ?? false}
                                  onChange={(event) => setSelectedImages((current) => ({ ...current, [index]: event.target.checked }))}
                                  className="mt-0.5 rounded border-white/20 bg-slate-800 text-violet-500"
                                />
                                <span>{image.Caption}</span>
                              </label>
                            </div>
                          ))}
                        </div>
                      </div>
                    )}

                    <div className="flex flex-wrap justify-end gap-2 border-t border-white/10 pt-4">
                      <button
                        type="button"
                        onClick={() => {
                          sessionStorage.removeItem(proposalCacheKey);
                          setProposal(null);
                        }}
                        className="rounded-lg border border-white/10 px-3 py-2 text-sm text-slate-300 hover:bg-white/5"
                      >
                        {english ? 'Reject' : 'Rechazar'}
                      </button>
                      {proposal.SuggestedImages.length > 0 && (
                        <button
                          type="button"
                          onClick={() => applyProposal(false)}
                          disabled={!proposalContent.trim()}
                          className="rounded-lg border border-emerald-500/30 bg-emerald-500/10 px-3 py-2 text-sm font-semibold text-emerald-300 disabled:opacity-50"
                        >
                          {english ? 'Accept text only' : 'Aceptar solo texto'}
                        </button>
                      )}
                      <button
                        type="button"
                        onClick={() => applyProposal(true)}
                        disabled={!proposalContent.trim()}
                        className="rounded-lg bg-emerald-600 px-3 py-2 text-sm font-semibold text-white hover:bg-emerald-500 disabled:opacity-50"
                      >
                        {english ? 'Accept proposal' : 'Aceptar propuesta'}
                      </button>
                    </div>
                  </>
                )}
              </div>
            )}
          </section>
        </div>
      </div>

      {lightboxImage && (
        <div
          className="fixed inset-0 z-[80] flex items-center justify-center bg-black/90 p-6"
          role="dialog"
          aria-modal="true"
          onClick={() => setLightboxImage(null)}
        >
          <div className="relative max-h-full max-w-5xl" onClick={(event) => event.stopPropagation()}>
            <button
              type="button"
              onClick={() => setLightboxImage(null)}
              className="absolute -right-3 -top-3 rounded-full bg-slate-900 p-2 text-white shadow-xl ring-1 ring-white/20 hover:bg-slate-800"
              aria-label={english ? 'Close image' : 'Cerrar imagen'}
            >
              <X className="h-5 w-5" />
            </button>
            <img
              src={lightboxImage.src}
              alt={lightboxImage.caption}
              className="max-h-[82vh] max-w-[90vw] rounded-xl border border-white/15 object-contain shadow-2xl"
            />
            <p className="mx-auto mt-3 max-w-3xl text-center text-sm text-slate-200">
              {lightboxImage.caption}
            </p>
          </div>
        </div>
      )}
    </div>
  );
}
