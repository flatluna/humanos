import { useEffect, useRef, useState } from 'react';
import { createPortal } from 'react-dom';
import { useTranslation } from 'react-i18next';
import { Bot, Download, Maximize2, Pause, Play, X } from 'lucide-react';
import VoiceTextModeToggle, { type QaInteractionMode } from './VoiceTextModeToggle';
import VoiceTutorAgent from './VoiceTutorAgent';
import QaProfessorTextChat from './QaProfessorTextChat';
import { apiImageUrl } from '../lib/api/httpClient';

/** Minimal play/pause + progress bar, mirrors the page's own CompactAudioPlayer
 * (kept as a page-local component there, so duplicated here as in
 * ImageQaModal — more reliable than a second native `<audio controls>`
 * pointed at the same lesson audio URL as the Listen tab's own player). */
function CompactAudioPlayer({ src }: { src: string }) {
  const audioRef = useRef<HTMLAudioElement | null>(null);
  const [isPlaying, setIsPlaying] = useState(false);
  const [progress, setProgress] = useState(0);

  return (
    <div className="flex items-center gap-2 rounded-lg border border-emerald-500/20 bg-emerald-500/10 px-3 py-2">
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
        className="flex h-8 w-8 flex-shrink-0 items-center justify-center rounded-full bg-emerald-500/30 text-emerald-200 hover:bg-emerald-500/50"
      >
        {isPlaying ? <Pause className="h-4 w-4" /> : <Play className="h-4 w-4 translate-x-px" />}
      </button>
      <div className="h-1.5 flex-1 overflow-hidden rounded-full bg-emerald-900/40">
        <div className="h-full bg-emerald-400" style={{ width: `${Math.round(progress * 100)}%` }} />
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
 * "Talk to Professor" full modal (2026-11-14) — the Teaching/Listen step's
 * equivalent of ImageQaModal: clicking the lesson illustration opens the
 * ORIGINAL lesson image + the lesson narration text + its audio player on
 * one side, and the EXISTING "Q&A with Professor" text-or-voice surface
 * (QaProfessorTextChat / VoiceTutorAgent, both already grounded in this
 * Teaching step server-side) on the other — same layout as ImageQaModal,
 * just pointed at the whole step instead of one attached source image.
 */
export default function TeachingQaModal({
  illustrationId,
  lessonText,
  audioUrl,
  structuredLearningSectionStepId,
  enableVoice,
  personId,
  personName,
  onClose,
}: {
  illustrationId: string | null;
  lessonText: string;
  audioUrl?: string;
  structuredLearningSectionStepId: string;
  enableVoice: boolean;
  personId?: string;
  personName?: string;
  onClose: () => void;
}) {
  const { t } = useTranslation();
  const [mode, setMode] = useState<QaInteractionMode>('text');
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
      aria-label={t('structuredLearningCourse.teachingQaTitle') as string}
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
          aria-label={t('structuredLearningCourse.closeIllustration') as string}
        >
          <X className="h-4 w-4" />
        </button>

        {/* Left: the original lesson image, its narration text, and its own audio player. */}
        <div className="flex w-full flex-col gap-2 overflow-y-auto border-b border-white/10 bg-black/30 p-4 md:w-1/2 md:border-b-0 md:border-r">
          {src && (
            <div className="group relative flex items-center justify-center rounded-xl bg-black/40">
              <button type="button" onClick={() => setZoomed(true)} title={t('structuredLearningCourse.enlargeIllustration') as string} className="block w-full cursor-zoom-in">
                <img
                  src={src}
                  alt={t('structuredLearningCourse.sourceImagesBadge') as string}
                  className="max-h-[60vh] w-full rounded-xl object-contain transition group-hover:brightness-90"
                />
                <span className="pointer-events-none absolute inset-0 flex items-center justify-center opacity-0 transition group-hover:opacity-100">
                  <span className="flex items-center gap-1.5 rounded-full bg-black/60 px-3 py-1.5 text-xs font-medium text-white">
                    <Maximize2 className="h-3.5 w-3.5" />
                    {t('structuredLearningCourse.enlargeIllustration')}
                  </span>
                </span>
              </button>
              <button
                type="button"
                onClick={() => void downloadImageFile(src)}
                title={t('structuredLearningCourse.saveImageTitle') as string}
                className="absolute right-2 top-2 flex items-center gap-1.5 rounded-lg border border-white/20 bg-slate-900/85 px-2.5 py-1 text-[11px] font-medium text-slate-200 shadow-md hover:bg-slate-800 hover:text-white"
              >
                <Download className="h-3.5 w-3.5" />
              </button>
            </div>
          )}
          {audioUrl && <CompactAudioPlayer src={audioUrl} />}
          <p className="whitespace-pre-line text-base leading-relaxed text-slate-200">{lessonText}</p>
        </div>

        {/* Right: ask the Professor, text or voice — same component this Teaching step already uses. */}
        <div className="flex w-full flex-col gap-3 p-4 md:w-1/2">
          <div className="flex items-center gap-3">
            <div className="flex h-9 w-9 shrink-0 items-center justify-center rounded-xl bg-indigo-500/20 text-indigo-300">
              <Bot className="h-4.5 w-4.5" />
            </div>
            <div className="flex flex-1 items-center justify-between gap-2">
              <p className="text-base font-semibold text-indigo-300">{t('structuredLearningCourse.teachingQaTitle')}</p>
              {enableVoice && <VoiceTextModeToggle mode={mode} onChange={setMode} />}
            </div>
          </div>

          <div className="flex flex-1 flex-col">
            {enableVoice && mode === 'voice' ? (
              <div className="flex flex-1 items-center justify-center rounded-xl border border-white/10 bg-white/[0.02] p-4">
                <VoiceTutorAgent
                  structuredLearningSectionStepId={structuredLearningSectionStepId}
                  personId={personId}
                  personName={personName}
                  isQaMode={true}
                  autoConnect={false}
                />
              </div>
            ) : (
              <QaProfessorTextChat structuredLearningSectionStepId={structuredLearningSectionStepId} personId={personId} />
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
            aria-label={t('structuredLearningCourse.closeIllustration') as string}
          >
            <X className="h-5 w-5" />
          </button>
          <img
            src={src}
            alt={t('structuredLearningCourse.sourceImagesBadge') as string}
            className="h-[94vh] w-[96vw] rounded-lg object-contain shadow-2xl"
            onClick={(event) => event.stopPropagation()}
          />
        </div>
      )}
    </div>,
    document.body
  );
}
