import { useCallback, useEffect, useRef, useState } from 'react';
import { Mic, PhoneOff, X } from 'lucide-react';
import {
  negotiateStructuredLearningWorkplacePracticeVoiceSdp,
  reportStructuredLearningWorkplacePracticeVoiceUsage,
  requestStructuredLearningWorkplacePracticeVoiceSession,
} from '../api/structuredLearningRuntimeApi';

type VoiceState = 'connecting' | 'connected' | 'listening' | 'speaking' | 'error';

interface TranscriptTurn {
  speaker: 'learner' | 'counterpart';
  text: string;
}

const STATE_LABELS_ES: Record<VoiceState, string> = {
  connecting: 'Conectando…',
  connected: 'Conectado — puedes hablar',
  listening: 'Escuchando…',
  speaking: 'Hablando…',
  error: 'No se pudo conectar',
};

const STATE_LABELS_EN: Record<VoiceState, string> = {
  connecting: 'Connecting…',
  connected: 'Connected — you can talk',
  listening: 'Listening…',
  speaking: 'Speaking…',
  error: 'Could not connect',
};

/**
 * Live, real-time voice practice (2026-11-24) — self-contained to Structured Learning Practice
 * (never SimulationLabs): mints its own ephemeral Azure OpenAI Realtime session scoped to ONE
 * Practice case (see PostStructuredLearningWorkplacePracticeVoiceSessionFunction.cs) and
 * negotiates WebRTC directly against Azure. Captures the FULL transcript (both the learner's own
 * speech and the AI counterpart's) via the Realtime data channel, and hands it back to the caller
 * as plain text ONLY once the call ends — the caller then submits it as practice evidence through
 * the exact same grading pipeline used for typed text.
 */
export default function WorkplacePracticeVoiceModal({
  practiceId,
  personId,
  isEn,
  onClose,
  onTranscriptReady,
}: {
  practiceId: string;
  personId: string;
  isEn: boolean;
  onClose: () => void;
  /** Called with the assembled transcript once the learner hangs up — only when at least one
   * learner turn was captured (never called for an empty/aborted call). */
  onTranscriptReady: (transcriptText: string) => void;
}) {
  const isEs = !isEn;
  const STATE_LABELS = isEs ? STATE_LABELS_ES : STATE_LABELS_EN;
  const [state, setState] = useState<VoiceState>('connecting');
  const [errorMessage, setErrorMessage] = useState<string | null>(null);
  const [transcript, setTranscript] = useState<TranscriptTurn[]>([]);

  const peerConnectionRef = useRef<RTCPeerConnection | null>(null);
  const localStreamRef = useRef<MediaStream | null>(null);
  const audioElementRef = useRef<HTMLAudioElement | null>(null);
  const audioContextRef = useRef<AudioContext | null>(null);
  const animationFrameRef = useRef<number | null>(null);
  const transcriptRef = useRef<TranscriptTurn[]>([]);
  const callStartedAtRef = useRef<number | null>(null);
  const voiceCallIdRef = useRef<string | undefined>(undefined);
  const usageReportedRef = useRef(false);

  const teardown = useCallback(() => {
    if (callStartedAtRef.current !== null && !usageReportedRef.current) {
      usageReportedRef.current = true;
      const durationSeconds = Math.max(0, Math.round((Date.now() - callStartedAtRef.current) / 1000));
      void reportStructuredLearningWorkplacePracticeVoiceUsage(
        practiceId,
        personId,
        durationSeconds,
        voiceCallIdRef.current
      ).catch(() => undefined);
    }
    if (animationFrameRef.current !== null) {
      cancelAnimationFrame(animationFrameRef.current);
      animationFrameRef.current = null;
    }
    peerConnectionRef.current?.close();
    peerConnectionRef.current = null;
    localStreamRef.current?.getTracks().forEach((track) => track.stop());
    localStreamRef.current = null;
    audioContextRef.current?.close().catch(() => undefined);
    audioContextRef.current = null;
  }, [practiceId, personId]);

  const monitorRemoteAudioLevel = useCallback((stream: MediaStream) => {
    const audioContext = new AudioContext();
    audioContextRef.current = audioContext;
    const source = audioContext.createMediaStreamSource(stream);
    const analyser = audioContext.createAnalyser();
    analyser.fftSize = 512;
    source.connect(analyser);

    const buffer = new Uint8Array(analyser.frequencyBinCount);
    const tick = () => {
      analyser.getByteFrequencyData(buffer);
      let sum = 0;
      for (let i = 0; i < buffer.length; i += 1) sum += buffer[i];
      const average = sum / buffer.length;
      const isAgentSpeaking = average > 12;
      // Resilient resume (matches VoiceTutorAgent.tsx): the analyser reads directly from the
      // raw remote MediaStream, independent of whether <audio> playback is paused, so this
      // keeps nudging `.play()` whenever real audio is detected on the wire but the element got
      // left paused (e.g. after a barge-in `input_audio_buffer.speech_started` pause) — instead
      // of relying on matching the exact data-channel event-type name, which can silently stop
      // firing if the Realtime API renames/relocates an event.
      if (isAgentSpeaking && audioElementRef.current?.paused) {
        audioElementRef.current.play().catch(() => undefined);
      }
      setState((current) => {
        if (current === 'connecting' || current === 'error') return current;
        return isAgentSpeaking ? 'speaking' : 'listening';
      });
      animationFrameRef.current = requestAnimationFrame(tick);
    };
    tick();
  }, []);

  function appendTurn(speaker: TranscriptTurn['speaker'], text: string) {
    const trimmed = text.trim();
    if (!trimmed) return;
    transcriptRef.current = [...transcriptRef.current, { speaker, text: trimmed }];
    setTranscript(transcriptRef.current);
  }

  useEffect(() => {
    let cancelled = false;

    async function connect() {
      try {
        const session = await requestStructuredLearningWorkplacePracticeVoiceSession(practiceId, personId);

        const micStream = await navigator.mediaDevices.getUserMedia({
          audio: { echoCancellation: true, noiseSuppression: true, autoGainControl: true },
        });
        if (cancelled) {
          micStream.getTracks().forEach((track) => track.stop());
          return;
        }
        localStreamRef.current = micStream;

        const peerConnection = new RTCPeerConnection();
        peerConnectionRef.current = peerConnection;
        micStream.getTracks().forEach((track) => peerConnection.addTrack(track, micStream));

        peerConnection.ontrack = (event) => {
          const [remoteStream] = event.streams;
          if (audioElementRef.current) audioElementRef.current.srcObject = remoteStream;
          monitorRemoteAudioLevel(remoteStream);
        };

        const dataChannel = peerConnection.createDataChannel('oai-events');
        dataChannel.onopen = () => {
          dataChannel.send(JSON.stringify({ type: 'response.create' }));
        };
        dataChannel.onmessage = (event) => {
          let payload: Record<string, unknown>;
          try {
            payload = JSON.parse(event.data as string);
          } catch {
            return;
          }
          if (payload.type === 'input_audio_buffer.speech_started') {
            audioElementRef.current?.pause();
          } else if (payload.type === 'response.audio_transcript.delta' || payload.type === 'response.created') {
            if (audioElementRef.current?.paused) audioElementRef.current.play().catch(() => undefined);
          } else if (payload.type === 'conversation.item.input_audio_transcription.completed') {
            appendTurn('learner', (payload.transcript as string | undefined) ?? '');
            // Structural anti-role-drift reinforcement (2026-11-24): prompt wording alone
            // (5 layers of instructions) has repeatedly failed to keep the model in its
            // counterpart role over a multi-turn call. Re-asserting the exact same session
            // instructions via `session.update` after every learner turn — not just once at
            // call start — forces the model to re-read its role right before generating each
            // response, instead of relying on it remembering across a drifting context window.
            if (dataChannel.readyState === 'open' && session.Instructions) {
              dataChannel.send(JSON.stringify({ type: 'session.update', session: { instructions: session.Instructions } }));
            }
          } else if (payload.type === 'response.audio_transcript.done' || payload.type === 'response.output_audio_transcript.done') {
            appendTurn('counterpart', (payload.transcript as string | undefined) ?? '');
          }
        };

        const offer = await peerConnection.createOffer();
        await peerConnection.setLocalDescription(offer);

        const sdpResult = await negotiateStructuredLearningWorkplacePracticeVoiceSdp(
          practiceId,
          personId,
          session.ClientSecret,
          offer.sdp ?? ''
        );
        voiceCallIdRef.current = sdpResult.CallId ?? undefined;
        await peerConnection.setRemoteDescription({ type: 'answer', sdp: sdpResult.Sdp });
        callStartedAtRef.current = Date.now();
        usageReportedRef.current = false;

        if (!cancelled) setState('connected');
      } catch (err) {
        if (!cancelled) {
          setErrorMessage(err instanceof Error ? err.message : (isEs ? 'Error desconocido al conectar.' : 'Unknown connection error.'));
          setState('error');
        }
      }
    }

    connect();
    return () => {
      cancelled = true;
      teardown();
    };
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [practiceId, personId]);

  const handleEndCall = useCallback(() => {
    teardown();
    const learnerSpoke = transcriptRef.current.some((turn) => turn.speaker === 'learner');
    if (learnerSpoke) {
      const assembled = transcriptRef.current
        .map((turn) => `${turn.speaker === 'learner' ? (isEs ? 'Estudiante' : 'Student') : (isEs ? 'Contraparte' : 'Counterpart')}: ${turn.text}`)
        .join('\n');
      onTranscriptReady(assembled);
    } else {
      onClose();
    }
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [teardown, onTranscriptReady, onClose, isEs]);

  return (
    <div className="fixed inset-0 z-50 flex items-center justify-center bg-black/70 px-4">
      <div className="grid w-full max-w-3xl grid-cols-1 overflow-hidden rounded-2xl border border-white/10 bg-slate-900 shadow-2xl sm:grid-cols-[minmax(0,320px)_1fr]">
        <div className="relative p-6 text-center">
          <button
            type="button"
            onClick={handleEndCall}
            className="absolute right-3 top-3 rounded-full p-1 text-slate-400 hover:bg-white/10 hover:text-white"
            aria-label={isEs ? 'Cerrar' : 'Close'}
          >
            <X className="h-5 w-5" />
          </button>

          <div
            className={`mx-auto flex h-24 w-24 items-center justify-center rounded-full border-2 transition-colors ${
              state === 'speaking'
                ? 'border-indigo-400 bg-indigo-400/20 shadow-[0_0_30px_rgba(99,102,241,0.5)]'
                : state === 'listening'
                ? 'border-amber-400 bg-amber-400/10'
                : state === 'error'
                ? 'border-red-500 bg-red-500/10'
                : 'border-slate-500 bg-slate-500/10'
            }`}
          >
            <Mic className={`h-10 w-10 ${state === 'error' ? 'text-red-400' : 'text-indigo-200'}`} />
          </div>

          <h2 className="mt-5 text-lg font-semibold text-white">{isEs ? 'Práctica con voz' : 'Voice practice'}</h2>
          <p className="mt-2 text-sm text-slate-400">{errorMessage ?? STATE_LABELS[state]}</p>
          <p className="mt-4 text-xs text-slate-500">
            {isEs
              ? 'Al colgar, la transcripción completa se enviará como tu evidencia para calificar.'
              : 'When you hang up, the full transcript is submitted as your graded evidence.'}
          </p>

          <button
            type="button"
            onClick={handleEndCall}
            className="mt-6 inline-flex items-center gap-2 rounded-lg bg-red-500/90 px-4 py-2 text-sm font-medium text-white hover:bg-red-500"
          >
            <PhoneOff className="h-4 w-4" /> {isEs ? 'Colgar' : 'Hang up'}
          </button>

          <audio ref={audioElementRef} autoPlay />
        </div>

        <div className="relative max-h-[80vh] overflow-y-auto border-t border-white/10 bg-slate-950/40 p-5 sm:max-h-[85vh] sm:border-l sm:border-t-0">
          <h3 className="text-sm font-semibold uppercase tracking-wide text-slate-400">
            {isEs ? 'Transcripción en vivo' : 'Live transcript'}
          </h3>
          <div className="mt-3 space-y-2">
            {transcript.length === 0 && (
              <p className="text-xs text-slate-500">{isEs ? 'Aún no hay nada que mostrar.' : 'Nothing to show yet.'}</p>
            )}
            {transcript.map((turn, index) => (
              <div
                key={index}
                className={`rounded-lg border p-2 text-xs ${
                  turn.speaker === 'learner'
                    ? 'border-indigo-400/30 bg-indigo-500/10 text-indigo-100'
                    : 'border-white/10 bg-white/[0.03] text-slate-300'
                }`}
              >
                <span className="font-semibold">
                  {turn.speaker === 'learner' ? (isEs ? 'Tú' : 'You') : isEs ? 'Contraparte' : 'Counterpart'}:
                </span>{' '}
                {turn.text}
              </div>
            ))}
          </div>
        </div>
      </div>
    </div>
  );
}
