import { useEffect, useRef, useState } from 'react';
import { createPortal } from 'react-dom';
import { Bot, Download, Maximize2, Pause, Play, X } from 'lucide-react';
import VoiceTutorAgent from './VoiceTutorAgent';
import ProfessorTextChat from './ProfessorTextChat';
import { apiImageUrl } from '../api/httpClient';

/** Minimal play/pause + progress bar, mirrors capabilitystudio's TeachingQaModal
 * CompactAudioPlayer — more reliable than a second native `<audio controls>`
 * pointed at the same lesson audio URL as the Listen tab's own player. */
function CompactAudioPlayer({ src }: { src: string }) {
  const audioRef = useRef<HTMLAudioElement | null>(null);
  const [isPlaying, setIsPlaying] = useState(false);
  const [progress, setProgress] = useState(0);

  return (
    <div className="flex items-center gap-2 rounded-lg border border-blue-500/20 bg-blue-500/10 px-3 py-2">
      <audio
        ref={audioRef}
        src={src}
        preload="none"
        onEnded={() => {
          setIsPlaying(false);
          setProgress(0);
        }}
        onTimeUpdate={(e) => {
          const el = e.currentTarget;
          if (el.duration > 0) setProgress(el.currentTime / el.duration);
        }}
        className="hidden"
      />
      <button
        type="button"
        onClick={() => {
          const el = audioRef.current;
          if (!el) return;
          if (isPlaying) {
            el.pause();
            setIsPlaying(false);
          } else {
            void el.play();
            setIsPlaying(true);
          }
        }}
        className="flex h-8 w-8 flex-shrink-0 items-center justify-center rounded-full bg-blue-500/30 text-blue-200 hover:bg-blue-500/50"
      >
        {isPlaying ? <Pause className="h-4 w-4" /> : <Play className="h-4 w-4 translate-x-px" />}
      </button>
      <div className="h-1.5 flex-1 overflow-hidden rounded-full bg-blue-900/40">
        <div className="h-full bg-blue-400" style={{ width: `${Math.round(progress * 100)}%` }} />
      </div>
    </div>
  );
}

async function downloadImageFile(url: string, filename = 'lesson-illustration.png') {
  try {
    const res = await fetch(url);
    if (!res.ok) throw new Error('Fetch failed');
    const blob = await res.blob();
    const blobUrl = URL.createObjectURL(blob);
    const link = document.createElement('a');
    link.href = blobUrl;
    link.download = filename;
    document.body.appendChild(link);
    link.click();
    document.body.removeChild(link);
    URL.revokeObjectURL(blobUrl);
  } catch {
    const link = document.createElement('a');
    link.href = url;
    link.download = filename;
    link.target = '_blank';
    document.body.appendChild(link);
    link.click();
    document.body.removeChild(link);
  }
}

/**
 * "Talk to Your Professor" full modal for the Teaching/Listen step — ported
 * from capabilitystudio's TeachingQaModal (2026-11 review session). Clicking
 * the lesson illustration (or the renamed Listen tab button) opens the
 * ORIGINAL lesson image + narration text + audio player on one side, and the
 * Q&A-with-Professor surface (text or voice, student's choice) on the other.
 */
export default function TeachingQaModal({
  illustrationId,
  lessonText,
  audioUrl,
  structuredLearningSectionStepId,
  enableVoice,
  personId,
  isEn,
  engramSessionId,
  onClose,
}: {
  illustrationId: string | null;
  lessonText: string;
  audioUrl?: string;
  structuredLearningSectionStepId: string;
  enableVoice: boolean;
  personId: string;
  isEn: boolean;
  engramSessionId?: string;
  onClose: () => void;
}) {
  const [mode, setMode] = useState<'voice' | 'text'>(enableVoice ? 'voice' : 'text');
  const [zoomed, setZoomed] = useState(false);

  const src = illustrationId ? apiImageUrl(`/illustrations/structured-learning/${illustrationId}/image`) : null;

  useEffect(() => {
    const handleKeyDown = (event: KeyboardEvent) => {
      if (event.key === 'Escape') {
        if (zoomed) setZoomed(false);
        else onClose();
      }
    };
    window.addEventListener('keydown', handleKeyDown);
    return () => window.removeEventListener('keydown', handleKeyDown);
  }, [onClose, zoomed]);

  return createPortal(
    <div
      className="fixed inset-0 z-[80] flex items-center justify-center bg-black/85 p-4 backdrop-blur-sm"
      role="dialog"
      aria-modal="true"
      aria-label={isEn ? 'Talk to Your Professor' : 'Habla con tu Profesor'}
      onClick={onClose}
    >
      <div
        className="relative flex max-h-[92vh] w-full max-w-5xl flex-col overflow-hidden rounded-2xl border border-white/10 bg-slate-950 shadow-2xl md:flex-row"
        onClick={(event) => event.stopPropagation()}
      >
        <button
          type="button"
          onClick={onClose}
          className="absolute right-3 top-3 z-10 rounded-full border border-white/20 bg-slate-900/85 p-2 text-white shadow-lg hover:bg-slate-800"
          aria-label={isEn ? 'Close' : 'Cerrar'}
        >
          <X className="h-4 w-4" />
        </button>

        {/* Left: the original lesson image, its narration text, and its own audio player. */}
        <div className="flex w-full flex-col gap-2 overflow-y-auto border-b border-white/10 bg-black/30 p-4 md:w-1/2 md:border-b-0 md:border-r">
          {src && (
            <div className="group relative flex items-center justify-center rounded-xl bg-black/40">
              <button
                type="button"
                onClick={() => setZoomed(true)}
                title={isEn ? 'Enlarge image' : 'Agrandar imagen'}
                className="block w-full cursor-zoom-in"
              >
                <img
                  src={src}
                  alt={isEn ? 'Lesson illustration' : 'Ilustración de la lección'}
                  className="max-h-[60vh] w-full rounded-xl object-contain transition group-hover:brightness-90"
                />
                <span className="pointer-events-none absolute inset-0 flex items-center justify-center opacity-0 transition group-hover:opacity-100">
                  <span className="flex items-center gap-1.5 rounded-full bg-black/60 px-3 py-1.5 text-xs font-medium text-white">
                    <Maximize2 className="h-3.5 w-3.5" />
                    {isEn ? 'Enlarge image' : 'Agrandar imagen'}
                  </span>
                </span>
              </button>
              <button
                type="button"
                onClick={() => void downloadImageFile(src)}
                title={isEn ? 'Save image' : 'Guardar imagen'}
                className="absolute right-2 top-2 flex items-center gap-1.5 rounded-lg border border-white/20 bg-slate-900/85 px-2.5 py-1 text-[11px] font-medium text-slate-200 shadow-md hover:bg-slate-800 hover:text-white"
              >
                <Download className="h-3.5 w-3.5" />
              </button>
            </div>
          )}
          {audioUrl && <CompactAudioPlayer src={audioUrl} />}
          <p className="whitespace-pre-line text-base leading-relaxed text-slate-200">{lessonText}</p>
        </div>

        {/* Right: ask the Professor, text or voice. */}
        <div className="flex w-full flex-col gap-3 p-4 pr-12 md:w-1/2">
          <div className="flex items-center gap-3">
            <div className="flex h-9 w-9 shrink-0 items-center justify-center rounded-xl bg-blue-500/20 text-blue-300">
              <Bot className="h-[18px] w-[18px]" />
            </div>
            <div className="flex flex-1 items-center justify-between gap-2">
              <p className="text-base font-semibold text-blue-300">{isEn ? 'Talk to Your Professor' : 'Habla con tu Profesor'}</p>
              {enableVoice && (
                <div className="flex gap-1.5">
                  <button
                    type="button"
                    onClick={() => setMode('voice')}
                    className={`rounded-lg px-3 py-1.5 text-xs font-semibold transition-all ${
                      mode === 'voice'
                        ? 'bg-gradient-to-r from-blue-600 to-indigo-600 text-white shadow-md shadow-blue-500/20'
                        : 'border border-blue-500/20 text-slate-300 hover:bg-blue-500/10'
                    }`}
                  >
                    {isEn ? 'Voice' : 'Voz'}
                  </button>
                  <button
                    type="button"
                    onClick={() => setMode('text')}
                    className={`rounded-lg px-3 py-1.5 text-xs font-semibold transition-all ${
                      mode === 'text'
                        ? 'bg-gradient-to-r from-blue-600 to-indigo-600 text-white shadow-md shadow-blue-500/20'
                        : 'border border-blue-500/20 text-slate-300 hover:bg-blue-500/10'
                    }`}
                  >
                    {isEn ? 'Text' : 'Texto'}
                  </button>
                </div>
              )}
            </div>
          </div>

          <div className="flex flex-1 flex-col">
            {enableVoice && mode === 'voice' ? (
              <div className="flex flex-1 items-center justify-center rounded-xl border border-white/10 bg-white/[0.02] p-4">
                <VoiceTutorAgent
                  structuredLearningSectionStepId={structuredLearningSectionStepId}
                  personId={personId}
                  isQaMode={true}
                  autoConnect={false}
                  engramSessionId={engramSessionId}
                />
              </div>
            ) : (
              <ProfessorTextChat
                structuredLearningSectionStepId={structuredLearningSectionStepId}
                personId={personId}
                isEn={isEn}
                engramSessionId={engramSessionId}
              />
            )}
          </div>
        </div>
      </div>

      {zoomed && src && (
        <div
          className="fixed inset-0 z-[90] flex items-center justify-center bg-black/95 p-4"
          onClick={(event) => {
            event.stopPropagation();
            setZoomed(false);
          }}
        >
          <button
            type="button"
            onClick={() => setZoomed(false)}
            className="absolute right-4 top-4 rounded-full border border-white/20 bg-slate-900/85 p-2 text-white shadow-lg hover:bg-slate-800"
            aria-label={isEn ? 'Close' : 'Cerrar'}
          >
            <X className="h-5 w-5" />
          </button>
          <img
            src={src}
            alt={isEn ? 'Lesson illustration' : 'Ilustración de la lección'}
            className="h-[94vh] w-[96vw] rounded-lg object-contain shadow-2xl"
            onClick={(event) => event.stopPropagation()}
          />
        </div>
      )}
    </div>,
    document.body
  );
}
