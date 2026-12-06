import { Mic, MessageSquareText } from 'lucide-react';

export type QaInteractionMode = 'text' | 'voice';

/**
 * "Voz en tiempo real vs. Texto" switch — ported from capabilitystudio's
 * VoiceTextModeToggle. Lets the student choose, per visit, whether a
 * Q&A surface uses the realtime voice Agent or a plain text chat. Text is
 * always the default; voice is always an explicit opt-in (never auto-started).
 */
export default function VoiceTextModeToggle({
  mode,
  onChange,
  isEn,
}: {
  mode: QaInteractionMode;
  onChange: (mode: QaInteractionMode) => void;
  isEn: boolean;
}) {
  return (
    <div className="inline-flex items-center gap-1 rounded-xl border border-white/10 bg-white/[0.03] p-1">
      <button
        type="button"
        onClick={() => onChange('text')}
        className={`flex items-center gap-1.5 rounded-lg px-3 py-1.5 text-xs font-semibold transition-all ${
          mode === 'text'
            ? 'bg-gradient-to-r from-indigo-500 to-blue-500 text-white shadow-md shadow-indigo-500/20'
            : 'text-slate-400 hover:text-white hover:bg-white/[0.05]'
        }`}
      >
        <MessageSquareText className="h-3.5 w-3.5" />
        {isEn ? 'Text' : 'Texto'}
      </button>
      <button
        type="button"
        onClick={() => onChange('voice')}
        className={`flex items-center gap-1.5 rounded-lg px-3 py-1.5 text-xs font-semibold transition-all ${
          mode === 'voice'
            ? 'bg-gradient-to-r from-fuchsia-500 to-indigo-500 text-white shadow-md shadow-fuchsia-500/20'
            : 'text-slate-400 hover:text-white hover:bg-white/[0.05]'
        }`}
      >
        <Mic className="h-3.5 w-3.5" />
        {isEn ? 'Voice' : 'Voz'}
      </button>
    </div>
  );
}
