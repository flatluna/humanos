import { useEffect, useRef, useState } from 'react';
import { createPortal } from 'react-dom';
import { Bot, Download, Loader2, Maximize2, Pause, Play, Send, User, X } from 'lucide-react';
import { apiImageUrl } from '../api/httpClient';
import {
  postStructuredLearningImageQaChat,
  type ImageQaChatHistoryEntry,
} from '../api/structuredLearningRuntimeApi';
import VoiceTextModeToggle, { type QaInteractionMode } from './VoiceTextModeToggle';
import VoiceTutorAgent from './VoiceTutorAgent';

interface ChatTurn {
  role: 'Student' | 'Professor';
  text: string;
}

/** Minimal play/pause + progress bar for this image's own explanation audio
 * (same pattern as TeachingQaModal's CompactAudioPlayer). */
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

async function downloadImageFile(url: string, filename = 'illustration.png') {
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
 * "Ask about this image" modal — view-only equivalent of capabilitystudio's
 * ImageQaModal, ported for the real student app. Shows the attached source
 * image large, with its own standalone AI explanation + citations + audio,
 * plus a focused Q&A scoped to just this image (grounded server-side in the
 * same explanation + full Engram text, see
 * StructuredLearningImageQaChatService) — either typed text or, via
 * VoiceTextModeToggle, a realtime voice Agent (VoiceTutorAgent's
 * `illustrationId` target), same pattern as Studio's version.
 */
export default function ImageQaModal({
  illustrationId,
  explanationText,
  citations,
  hasExplanationAudio,
  personId,
  personName,
  isEn,
  onClose,
}: {
  illustrationId: string;
  explanationText: string;
  citations?: string[] | null;
  hasExplanationAudio?: boolean;
  personId?: string;
  personName?: string;
  isEn: boolean;
  onClose: () => void;
}) {
  const [zoomed, setZoomed] = useState(false);
  const [mode, setMode] = useState<QaInteractionMode>('text');
  const [turns, setTurns] = useState<ChatTurn[]>([]);
  const [input, setInput] = useState('');
  const [sending, setSending] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const listRef = useRef<HTMLDivElement>(null);

  const src = apiImageUrl(`/illustrations/structured-learning/${illustrationId}/image`);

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

  useEffect(() => {
    listRef.current?.scrollTo({ top: listRef.current.scrollHeight });
  }, [turns, sending]);

  const handleSend = async () => {
    const message = input.trim();
    if (!message || sending) return;
    setInput('');
    setError(null);
    const history: ImageQaChatHistoryEntry[] = turns.map((turn) => ({ Role: turn.role, Text: turn.text }));
    setTurns((prev) => [...prev, { role: 'Student', text: message }]);
    setSending(true);
    try {
      const result = await postStructuredLearningImageQaChat(illustrationId, message, history, personId);
      setTurns((prev) => [...prev, { role: 'Professor', text: result.Message }]);
    } catch (err) {
      setError(err instanceof Error ? err.message : String(err));
    } finally {
      setSending(false);
    }
  };

  return createPortal(
    <div
      className="fixed inset-0 z-[80] flex items-center justify-center bg-black/85 p-4 backdrop-blur-sm"
      role="dialog"
      aria-modal="true"
      aria-label={isEn ? 'Ask about this image' : 'Pregunta sobre esta imagen'}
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

        {/* Left: the image, large, with its own explanation + audio + sources. */}
        <div className="flex w-full flex-col gap-2 overflow-y-auto border-b border-white/10 bg-black/30 p-4 md:w-1/2 md:border-b-0 md:border-r">
          <div className="group relative flex items-center justify-center rounded-xl bg-black/40">
            <button type="button" onClick={() => setZoomed(true)} title={isEn ? 'Enlarge' : 'Agrandar'} className="block w-full cursor-zoom-in">
              <img src={src} alt="" className="max-h-[60vh] w-full rounded-xl object-contain transition group-hover:brightness-90" />
              <span className="pointer-events-none absolute inset-0 flex items-center justify-center opacity-0 transition group-hover:opacity-100">
                <span className="flex items-center gap-1.5 rounded-full bg-black/60 px-3 py-1.5 text-xs font-medium text-white">
                  <Maximize2 className="h-3.5 w-3.5" />
                  {isEn ? 'Enlarge' : 'Agrandar'}
                </span>
              </span>
            </button>
            <button
              type="button"
              onClick={() => void downloadImageFile(src, 'illustration.png')}
              title={isEn ? 'Save image' : 'Guardar imagen'}
              className="absolute right-2 top-2 flex items-center gap-1.5 rounded-lg border border-white/20 bg-slate-900/85 px-2.5 py-1 text-[11px] font-medium text-slate-200 shadow-md hover:bg-slate-800 hover:text-white"
            >
              <Download className="h-3.5 w-3.5" />
            </button>
          </div>
          {hasExplanationAudio && (
            <CompactAudioPlayer src={apiImageUrl(`/studio/structured-learning/source-frames/${illustrationId}/explanation-audio`)} />
          )}
          <p className="whitespace-pre-line text-base leading-relaxed text-slate-200">{explanationText}</p>
          {citations && citations.length > 0 && (
            <div className="flex flex-wrap gap-1.5">
              {citations.map((url, i) => {
                try {
                  const host = new URL(url).hostname.replace(/^www\./, '');
                  return (
                    <a
                      key={i}
                      href={url}
                      target="_blank"
                      rel="noopener noreferrer"
                      title={url}
                      className="rounded bg-indigo-500/15 px-1.5 py-0.5 text-xs text-indigo-300 hover:bg-indigo-500/25 hover:underline"
                    >
                      🔗 {host}
                    </a>
                  );
                } catch {
                  return null;
                }
              })}
            </div>
          )}
        </div>

        {/* Right: ask about this image, text or voice. */}
        <div className="flex w-full flex-col gap-3 p-4 md:w-1/2">
          <div className="flex items-center justify-between gap-2">
            <p className="text-base font-semibold text-indigo-300">{isEn ? 'Ask about this image' : 'Pregunta sobre esta imagen'}</p>
            <VoiceTextModeToggle mode={mode} onChange={setMode} isEn={isEn} />
          </div>

          {mode === 'voice' ? (
            <div className="flex flex-1 items-center justify-center rounded-xl border border-white/10 bg-white/[0.02] p-4">
              <VoiceTutorAgent illustrationId={illustrationId} personId={personId} personName={personName} autoConnect={false} />
            </div>
          ) : (
          <div className="flex flex-1 flex-col gap-2">
            <div ref={listRef} className="flex-1 space-y-2 overflow-y-auto rounded-xl border border-white/10 bg-black/20 p-3">
              {turns.length === 0 && (
                <p className="text-sm text-slate-400">
                  {isEn ? 'Ask anything about this specific image…' : 'Pregunta lo que quieras sobre esta imagen…'}
                </p>
              )}
              {turns.map((turn, i) => (
                <div key={i} className={`flex items-start gap-2 ${turn.role === 'Student' ? 'flex-row-reverse' : ''}`}>
                  <div
                    className={`flex h-7 w-7 shrink-0 items-center justify-center rounded-full ${
                      turn.role === 'Student' ? 'bg-blue-500/20 text-blue-300' : 'bg-indigo-500/20 text-indigo-300'
                    }`}
                  >
                    {turn.role === 'Student' ? <User className="h-4 w-4" /> : <Bot className="h-4 w-4" />}
                  </div>
                  <p
                    className={`max-w-[85%] whitespace-pre-wrap rounded-xl px-3 py-2 text-base leading-relaxed ${
                      turn.role === 'Student' ? 'bg-blue-500/15 text-blue-50' : 'bg-indigo-500/10 text-slate-200'
                    }`}
                  >
                    {turn.text}
                  </p>
                </div>
              ))}
              {sending && (
                <div className="flex items-center gap-1.5 text-sm text-slate-400">
                  <Loader2 className="h-4 w-4 animate-spin" /> {isEn ? 'Professor is typing…' : 'El profesor está escribiendo…'}
                </div>
              )}
            </div>

            {error && <p className="text-sm text-red-400">{error}</p>}

            <div className="flex items-center gap-2">
              <input
                type="text"
                value={input}
                onChange={(e) => setInput(e.target.value)}
                onKeyDown={(e) => {
                  if (e.key === 'Enter' && !e.shiftKey) {
                    e.preventDefault();
                    void handleSend();
                  }
                }}
                placeholder={isEn ? 'Ask about this image…' : 'Pregunta sobre esta imagen…'}
                className="flex-1 rounded-lg border border-white/10 bg-white/5 px-3 py-2 text-base text-white placeholder:text-slate-500 focus:border-indigo-400 focus:outline-none"
              />
              <button
                type="button"
                onClick={() => void handleSend()}
                disabled={sending || !input.trim()}
                className="inline-flex shrink-0 items-center gap-1.5 rounded-lg bg-gradient-to-r from-blue-500 to-indigo-500 px-3 py-2 text-sm font-semibold text-white disabled:opacity-50"
              >
                {sending ? <Loader2 className="h-4 w-4 animate-spin" /> : <Send className="h-4 w-4" />}
              </button>
            </div>
          </div>
          )}
        </div>
      </div>

      {zoomed && (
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
          <img src={src} alt="" className="h-[94vh] w-[96vw] rounded-lg object-contain shadow-2xl" onClick={(event) => event.stopPropagation()} />
        </div>
      )}
    </div>,
    document.body
  );
}
