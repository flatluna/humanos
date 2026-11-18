import { useEffect, useRef, useState } from 'react';
import { Document, Page, pdfjs } from 'react-pdf';
import 'react-pdf/dist/Page/AnnotationLayer.css';
import 'react-pdf/dist/Page/TextLayer.css';
import { ChevronLeft, ChevronRight, ZoomIn, ZoomOut, Loader2, AlertTriangle } from 'lucide-react';

// react-pdf ships pdfjs-dist; point the worker at the same version via Vite's `?url` import
// so PDF parsing happens off the main thread (required by pdf.js, otherwise it throws).
pdfjs.GlobalWorkerOptions.workerSrc = new URL(
  'pdfjs-dist/build/pdf.worker.min.mjs',
  import.meta.url,
).toString();

interface PdfPagesViewerProps {
  url: string;
  heightClassName?: string;
}

/** Real paginated PDF viewer (page-by-page navigation + zoom) used to replace raw <iframe src="..."> embeds,
 * which render blank/black and offer no page controls when the PDF endpoint doesn't send inline-friendly headers. */
export default function PdfPagesViewer({ url, heightClassName = 'h-[560px]' }: PdfPagesViewerProps) {
  const [numPages, setNumPages] = useState<number | null>(null);
  const [pageNumber, setPageNumber] = useState(1);
  // `zoom` is a multiplier on top of the fit-to-width page size (1 = 100% = fits the panel exactly),
  // so the page never overflows the container horizontally and clips the left/right text.
  const [zoom, setZoom] = useState(1);
  const [error, setError] = useState<string | null>(null);
  const [containerWidth, setContainerWidth] = useState(0);
  const containerRef = useRef<HTMLDivElement | null>(null);

  useEffect(() => {
    const el = containerRef.current;
    if (!el) return;
    const observer = new ResizeObserver((entries) => {
      const width = entries[0]?.contentRect.width;
      if (width) setContainerWidth(width);
    });
    observer.observe(el);
    return () => observer.disconnect();
  }, []);

  return (
    <div className={`flex flex-col bg-white/[0.02] ${heightClassName}`}>
      <div className="flex items-center justify-between gap-2 border-b border-white/10 bg-black/20 px-2 py-1.5">
        <div className="flex items-center gap-1">
          <button
            type="button"
            onClick={() => setPageNumber((p) => Math.max(1, p - 1))}
            disabled={pageNumber <= 1}
            className="rounded p-1 text-white/60 hover:bg-white/10 disabled:opacity-30"
            aria-label="Página anterior"
          >
            <ChevronLeft className="h-4 w-4" />
          </button>
          <span className="min-w-[70px] text-center text-xs text-white/60">
            {numPages ? `${pageNumber} / ${numPages}` : '—'}
          </span>
          <button
            type="button"
            onClick={() => setPageNumber((p) => (numPages ? Math.min(numPages, p + 1) : p))}
            disabled={!numPages || pageNumber >= numPages}
            className="rounded p-1 text-white/60 hover:bg-white/10 disabled:opacity-30"
            aria-label="Página siguiente"
          >
            <ChevronRight className="h-4 w-4" />
          </button>
        </div>
        <div className="flex items-center gap-1">
          <button
            type="button"
            onClick={() => setZoom((z) => Math.max(0.5, +(z - 0.15).toFixed(2)))}
            className="rounded p-1 text-white/60 hover:bg-white/10"
            aria-label="Reducir zoom"
          >
            <ZoomOut className="h-4 w-4" />
          </button>
          <span className="min-w-[42px] text-center text-xs text-white/60">{Math.round(zoom * 100)}%</span>
          <button
            type="button"
            onClick={() => setZoom((z) => Math.min(2.5, +(z + 0.15).toFixed(2)))}
            className="rounded p-1 text-white/60 hover:bg-white/10"
            aria-label="Aumentar zoom"
          >
            <ZoomIn className="h-4 w-4" />
          </button>
        </div>
      </div>
      <div ref={containerRef} className="flex-1 overflow-auto">
        {error ? (
          <div className="flex h-full flex-col items-center justify-center gap-2 px-6 text-center text-sm text-white/50">
            <AlertTriangle className="h-5 w-5 text-amber-300" />
            <p>No se pudo cargar el PDF.</p>
            <p className="text-xs text-white/30">{error}</p>
          </div>
        ) : (
          <Document
            file={url}
            onLoadSuccess={({ numPages: n }) => {
              setNumPages(n);
              setPageNumber(1);
            }}
            onLoadError={(err) => setError(err.message)}
            loading={
              <div className="flex h-full items-center justify-center gap-2 text-sm text-white/40">
                <Loader2 className="h-4 w-4 animate-spin" /> Cargando PDF...
              </div>
            }
            // justify-center only when the page fits (zoom <= 1): once zoomed in past the
            // container width, a centered flex child overflowing both sides becomes unreachable
            // by scroll on the left (the browser clips content before the scroll start at 0), so
            // we switch to justify-start so the whole zoomed page stays scrollable in both directions.
            className={`flex py-3 ${zoom > 1 ? 'justify-start' : 'justify-center'}`}
          >
            {containerWidth > 0 && (
              <Page
                pageNumber={pageNumber}
                width={Math.max(100, (containerWidth - 24) * zoom)}
                renderAnnotationLayer={false}
                renderTextLayer={false}
              />
            )}
          </Document>
        )}
      </div>
    </div>
  );
}
