import { useCallback, useEffect, useRef, useState } from 'react';
import { Mic, Bot, Sparkles } from 'lucide-react';
import { requestVoiceTutorSession, reportStructuredLearningVoiceUsage, reportAiAgentVoiceUsage, negotiateStructuredLearningVoiceSdp } from '../api/runtimeSessionApi';
import { useI18n } from '../i18n/useI18n';

type VoiceState = 'idle' | 'connecting' | 'connected' | 'listening' | 'speaking' | 'error';

/**
 * "Agente de voz" — a real-time WebRTC voice presence for the Instructor
 * Runtime (Azure OpenAI GPT Realtime, see VoiceTutorSessionFunction.cs and
 * /memories/repo/voice-tutor-realtime-design.md), ported from Capability
 * Studio's VoiceTutorAgent.tsx (2026-07-22) — deliberately styled as a
 * standalone AI AGENT — a glowing orb avatar with its own state — instead
 * of a plain button, per explicit product direction.
 *
 * Scope in the real student app: only rendered on Hypothesis/Teaching
 * steps (see NodeWorkflowPage.tsx). NEVER on Recall — a live conversational
 * voice agent would let the student ask it questions or fish for hints/
 * answers mid-recall, which defeats unaided retrieval (the whole point of
 * that stage). Grading/recall verification always happens through the
 * existing TutorService text-submit path regardless. Never rendered on
 * Production/Assessment either. This component owns the ENTIRE WebRTC
 * lifecycle itself: it mints the ephemeral token, negotiates the SDP
 * offer/answer directly against Azure (browser ↔ Azure, never proxied
 * through our own backend), plays the remote audio, and derives a
 * lightweight "listening"/"speaking" visual state purely from the remote
 * audio stream's volume (via Web Audio's AnalyserNode).
 */
export default function VoiceTutorAgent({
  learningSessionStepId,
  capabilityGraphNodeId,
  stepType,
  isReviewOnly,
  reviewOnly,
  structuredLearningSectionStepId,
  aiAgentQuestion,
  personName,
  personId,
  startLabel,
  promptText,
  onTranscript,
  onExplanationAccepted,
  exampleCardIndex,
  isQaMode = false,
  autoConnect = true,
  compact = false,
  engramSessionId,
  illustrationId,
}: {
  /** Live-session path: the student is actually on (or has already completed) this step. */
  learningSessionStepId?: string;
  /** Blueprint-only path (no LearningSessionStep row exists yet/anymore for this
   * step, e.g. free DeepDive practice from the stepper) — reads straight from
   * the node's blueprint instead. Provide this pair INSTEAD of learningSessionStepId. */
  capabilityGraphNodeId?: string;
  stepType?: 'Hypothesis' | 'Teaching' | 'DeepDive';
  /** Blueprint-only DeepDive only: no grading tool is offered, the Agent just talks about the card. */
  isReviewOnly?: boolean;
  reviewOnly?: boolean;
  /** Structured Learning path — a single StructuredLearningSectionStep id */
  structuredLearningSectionStepId?: string;
  /** AI Agents course chat's "Talk about this" path — grounds the voice session
   * in the SAME question/answer/engrams the text chat already produced, no
   * separate retrieval call. Provide this ALONE, instead of every other target. */
  aiAgentQuestion?: { documentId?: string; question: string; answer: string; engrams: { title: string; text: string }[] };
  personName?: string;
  personId?: string;
  startLabel?: string;
  promptText?: string;
  onTranscript?: (transcript: string) => void;
  onExplanationAccepted?: (explanation: string) => void;
  exampleCardIndex?: number;
  isQaMode?: boolean;
  autoConnect?: boolean;
  compact?: boolean;
  /** The real engram visit (StructuredLearningEngramSession) this voice
   * call is happening during (2026-10-02) — attaches reported usage to
   * that session instead of a lifetime-per-person bucket. */
  engramSessionId?: string;
  /** "Ask about this image" voice path (ported from Studio) — a single
   * StructuredLearningIllustration id. Provide this ALONE instead of every
   * other target prop; the voice Agent greets once then waits silently for
   * spoken questions about THAT image, grounded server-side the same way
   * as the text version (StructuredLearningImageQaChatService). */
  illustrationId?: string;
}) {
  const { t, language } = useI18n();

  const stateLabels: Record<VoiceState, string> = {
    idle: t.voiceIdle,
    connecting: t.voiceConnecting,
    connected: t.voiceConnected,
    listening: t.voiceListening,
    speaking: t.voiceSpeaking,
    error: t.voiceError,
  };
  const targetKey =
    (structuredLearningSectionStepId ?? learningSessionStepId ?? illustrationId ?? (aiAgentQuestion ? `aiAgentQuestion:${aiAgentQuestion.question}` : `${capabilityGraphNodeId}:${stepType}`)) +
    (exampleCardIndex !== undefined ? ':' + exampleCardIndex : '') +
    (isQaMode ? ':qa' : '');

  const [state, setState] = useState<VoiceState>('idle');
  const [errorMessage, setErrorMessage] = useState<string | null>(null);

  const stateRef = useRef(state);
  useEffect(() => {
    stateRef.current = state;
  }, [state]);

  const peerConnectionRef = useRef<RTCPeerConnection | null>(null);
  const localStreamRef = useRef<MediaStream | null>(null);
  const audioElementRef = useRef<HTMLAudioElement | null>(null);
  const audioContextRef = useRef<AudioContext | null>(null);
  const animationFrameRef = useRef<number | null>(null);
  const dataChannelRef = useRef<RTCDataChannel | null>(null);
  // Dedup guard for the Deep Dive `mark_explanation_understood` tool call —
  // Azure can legitimately report the SAME completed function call via both
  // `response.output_item.done` and `response.done`; only ever act on a
  // given call_id once, and only ever send its function_call_output once
  // (double-answering re-triggers the model into generating extra
  // responses).
  const handledToolCallIdsRef = useRef<Set<string>>(new Set());
  // Cost-tracking (2026-10-01) — wall-clock call start, used to report real
  // voice duration to the backend on teardown (see
  // StructuredLearningEngramUsageService). Only meaningful for the
  // Structured Learning Q&A path (structuredLearningSectionStepId set).
  const connectedAtRef = useRef<number | null>(null);
  const voiceCallIdRef = useRef<string | undefined>(undefined);

  const teardown = useCallback(() => {
    if (animationFrameRef.current !== null) {
      cancelAnimationFrame(animationFrameRef.current);
      animationFrameRef.current = null;
    }
    dataChannelRef.current = null;
    peerConnectionRef.current?.close();
    peerConnectionRef.current = null;
    localStreamRef.current?.getTracks().forEach((track) => track.stop());
    localStreamRef.current = null;
    audioContextRef.current?.close().catch(() => undefined);
    audioContextRef.current = null;
    if (structuredLearningSectionStepId && connectedAtRef.current !== null) {
      const durationSeconds = Math.round((Date.now() - connectedAtRef.current) / 1000);
      connectedAtRef.current = null;
      if (durationSeconds > 0) {
        reportStructuredLearningVoiceUsage(
          structuredLearningSectionStepId,
          durationSeconds,
          personId,
          engramSessionId,
          voiceCallIdRef.current
        ).catch(() => undefined);
        voiceCallIdRef.current = undefined;
      }
    } else if (aiAgentQuestion && connectedAtRef.current !== null) {
      // Free-roaming /ai-agents "Talk about this" voice call — no step to
      // anchor on, so it reports to its own endpoint instead (2026-10-04
      // fix — this branch previously didn't exist, so this usage was never
      // recorded at all).
      const durationSeconds = Math.round((Date.now() - connectedAtRef.current) / 1000);
      connectedAtRef.current = null;
      if (durationSeconds > 0) {
        reportAiAgentVoiceUsage(durationSeconds, personId, aiAgentQuestion.documentId).catch(() => undefined);
      }
    }
    setState('idle');
  }, [structuredLearningSectionStepId, personId, engramSessionId, aiAgentQuestion]);

  useEffect(() => teardown, [teardown]);

  // The parent page reuses this same component instance across steps
  // (Hipótesis → Enseñanza) without remounting it. If a voice session is
  // active/connecting for the PREVIOUS step when the student advances, it
  // must be torn down here — otherwise the student keeps talking to an
  // Agent still holding the old step's context.
  const previousTargetKeyRef = useRef(targetKey);
  useEffect(() => {
    if (previousTargetKeyRef.current !== targetKey) {
      previousTargetKeyRef.current = targetKey;
      teardown();
    }
  }, [targetKey, teardown]);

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

      // CHANGED 2026-07-25 (explicit user request: "quiero que cuando el
      // usuario hable el agente se calle, que permita yo interrumpa") — the
      // mic stays live the ENTIRE time, including while the Agent is
      // speaking, so the server's own VAD (`turn_detection: server_vad`,
      // `interrupt_response: true`, configured in the data channel's
      // `session.update` below) can detect real speech and auto-cancel/
      // truncate the Agent's in-progress response — true voice barge-in.
      // `input_audio_buffer.speech_started` (handled in the data channel's
      // onmessage below) pauses local playback immediately for a snappy
      // felt interruption as soon as the server detects it. A prior
      // GainNode-based mic-ducking approach was removed (2026-08-05) — it
      // suppressed the student's real voice enough that the server's VAD
      // never crossed threshold, so real interruption stopped working
      // entirely (regression vs. Capability Studio's already-fixed
      // behavior). Trade-off accepted: speaker+mic setups without
      // headphones can occasionally self-interrupt on acoustic echo.

      // If the agent's audio resumes (a new response), make sure local
      // playback isn't left paused from a previous manual/auto interrupt.
      if (isAgentSpeaking && audioElementRef.current?.paused) {
        audioElementRef.current.play().catch(() => undefined);
      }

      setState((current) => {
        if (current === 'idle' || current === 'connecting' || current === 'error') return current;
        return isAgentSpeaking ? 'speaking' : 'listening';
      });
      animationFrameRef.current = requestAnimationFrame(tick);
    };
    tick();
  }, []);

  const connect = useCallback(async () => {
    setErrorMessage(null);
    setState('connecting');
    handledToolCallIdsRef.current.clear();
    try {
      const session = structuredLearningSectionStepId
        ? await requestVoiceTutorSession({
            structuredLearningSectionStepId,
            personName,
            personId,
            exampleCardIndex,
            isReviewOnly: isReviewOnly || reviewOnly,
            isQaMode,
          })
        : aiAgentQuestion
        ? await requestVoiceTutorSession({ aiAgentQuestion, personName, personId })
        : illustrationId
        ? await requestVoiceTutorSession({ illustrationId, personName, personId })
        : learningSessionStepId
        ? await requestVoiceTutorSession({
            learningSessionStepId,
            promptText,
            personName,
            personId,
            exampleCardIndex,
          })
        : await requestVoiceTutorSession({
            capabilityGraphNodeId: capabilityGraphNodeId!,
            stepType: stepType!,
            personName,
            personId,
            exampleCardIndex,
            isReviewOnly: isReviewOnly || reviewOnly,
          });

      // Explicit (not just `true`) so the browser can't skip echo
      // cancellation — without it, the mic picks up the Agent's own voice
      // from the speakers and the model ends up "talking to itself".
      // Headphones are still strongly recommended for best results,
      // especially on laptops with the mic close to the speakers.
      const micStream = await navigator.mediaDevices.getUserMedia({
        audio: {
          echoCancellation: true,
          noiseSuppression: true,
          autoGainControl: true,
        },
      });
      localStreamRef.current = micStream;

      const peerConnection = new RTCPeerConnection();
      peerConnectionRef.current = peerConnection;

      micStream.getTracks().forEach((track) => peerConnection.addTrack(track, micStream));

      peerConnection.ontrack = (event) => {
        const [remoteStream] = event.streams;
        if (audioElementRef.current) {
          audioElementRef.current.srcObject = remoteStream;
        }
        monitorRemoteAudioLevel(remoteStream);
      };

      const dataChannel = peerConnection.createDataChannel('oai-events');
      dataChannelRef.current = dataChannel;
      dataChannel.onmessage = (event) => {
        let payload: Record<string, unknown>;
        try {
          payload = JSON.parse(event.data as string);
        } catch {
          return; // Not JSON — ignore.
        }

        // Real voice barge-in: the server detected the student talking over
        // the Agent and is cancelling/truncating its response server-side.
        // Pause local playback immediately for a snappy felt interruption
        // instead of waiting for the audio track itself to go quiet.
        if (payload.type === 'input_audio_buffer.speech_started') {
          audioElementRef.current?.pause();
        }

        if (
          onTranscript &&
          payload.type === 'conversation.item.input_audio_transcription.completed' &&
          typeof payload.transcript === 'string' &&
          payload.transcript.trim()
        ) {
          onTranscript(payload.transcript.trim());
        }

        // Deep Dive's `mark_explanation_understood` tool call — same
        // "check both possible completed-item events" defensiveness as
        // the transcript handling above, since it's unclear ahead of time
        // which one Azure will use for a given session.
        if (onExplanationAccepted) {
          const items =
            payload.type === 'response.output_item.done' && payload.item
              ? [payload.item as Record<string, unknown>]
              : payload.type === 'response.done'
                ? (((payload.response as Record<string, unknown> | undefined)?.output as
                    | Record<string, unknown>[]
                    | undefined) ?? [])
                : [];
          for (const item of items) {
            if (item.type !== 'function_call' || item.name !== 'mark_explanation_understood') continue;
            const callId = item.call_id as string;
            if (handledToolCallIdsRef.current.has(callId)) continue;
            handledToolCallIdsRef.current.add(callId);
            let explanation = '';
            try {
              const args = JSON.parse((item.arguments as string) ?? '{}') as { explanation?: string };
              explanation = args.explanation?.trim() ?? '';
            } catch {
              explanation = '';
            }
            if (explanation) onExplanationAccepted(explanation);
            if (dataChannelRef.current?.readyState === 'open') {
              dataChannelRef.current.send(
                JSON.stringify({
                  type: 'conversation.item.create',
                  item: { type: 'function_call_output', call_id: callId, output: 'Explicación registrada para calificación real.' },
                })
              );
              dataChannelRef.current.send(JSON.stringify({ type: 'response.create' }));
            }
          }
        }
      };
      dataChannel.onopen = () => {
        // FIXED 2026-08-05 (matches Capability Studio's 2026-07-25 fix,
        // never ported here): this GA Realtime session schema nests
        // turn_detection under `session.audio.input.turn_detection` (same
        // place as transcription), NOT at the top level like the legacy
        // Realtime API. The previous top-level `session: { turn_detection }`
        // sent here was silently ignored by the server, so this redundant
        // client-side reinforcement never actually did anything — the
        // backend already sets this correctly at session creation (see
        // RealtimeVoiceSessionService.cs), so real barge-in still worked,
        // but this client-side override was dead code. Kept for clarity/
        // defensiveness, now with the correct nested shape.
        dataChannel.send(
          JSON.stringify({
            type: 'session.update',
            session: {
              audio: {
                input: {
                  turn_detection: {
                    type: 'server_vad',
                    // Matches RealtimeVoiceSessionService.cs's 2026-08-27 tuning — this
                    // client-side session.update fires AFTER the session is created and
                    // was overriding the backend's correct 0.65 back to a stale 0.85 that
                    // never detected interruptions. Keep these two in sync.
                    threshold: 0.65,
                    prefix_padding_ms: 300,
                    silence_duration_ms: 650,
                    create_response: true,
                    interrupt_response: true,
                  },
                  noise_reduction: { type: 'near_field' },
                },
              },
            },
          })
        );

        // The Realtime model otherwise waits silently for the student to
        // speak first. Trigger its first turn WITHOUT overriding
        // `instructions` here — a `response.create.response.instructions`
        // override REPLACES the session's grounded system prompt for that
        // turn, which is what caused the Agent to open with a generic
        // "¿en qué puedo ayudarte?" instead of diving into the actual
        // lesson content. The real "start immediately, no generic
        // greeting" instruction lives in the session's own instructions
        // (see VoiceTutorSessionFunction.BuildInstructions), so it stays in
        // effect for the whole session, not just this call.
        dataChannel.send(JSON.stringify({ type: 'response.create' }));
      };

      const offer = await peerConnection.createOffer();
      await peerConnection.setLocalDescription(offer);

      // Structured Learning voice paths (2026-10-02) proxy the SDP offer
      // through our backend instead of straight to Azure, so the backend
      // learns the call's call_id and can open its own token-usage
      // observer (see RealtimeVoiceUsageObserverService). Every other
      // voice path (Graph blueprint, AI Agents "talk about this") still
      // negotiates directly against Azure, unchanged.
      let answerSdp: string;
      if (structuredLearningSectionStepId) {
        // Mirrors VoiceTutorSessionFunction's own DeepDive-tools rule —
        // only a non-review DeepDive card gets the mark_explanation_understood tool.
        const usesTools = exampleCardIndex !== undefined && !(isReviewOnly || reviewOnly);
        const sdpResult = await negotiateStructuredLearningVoiceSdp(
          structuredLearningSectionStepId, session.ClientSecret, offer.sdp!, usesTools, personId, engramSessionId
        );
        answerSdp = sdpResult.Sdp;
        voiceCallIdRef.current = sdpResult.CallId ?? undefined;
      } else {
        const sdpResponse = await fetch(session.RealtimeCallsUrl, {
          method: 'POST',
          body: offer.sdp,
          headers: {
            Authorization: `Bearer ${session.ClientSecret}`,
            'Content-Type': 'application/sdp',
          },
        });

        if (!sdpResponse.ok) {
          throw new Error(`No se pudo negociar la sesión de voz (status ${sdpResponse.status}).`);
        }

        answerSdp = await sdpResponse.text();
      }

      await peerConnection.setRemoteDescription({ type: 'answer', sdp: answerSdp });

      connectedAtRef.current = Date.now();
      setState('connected');
    } catch (err) {
      console.error('VoiceTutorAgent: connection failed', err);
      setErrorMessage('No se pudo conectar con el Agente de voz. Verifica el micrófono e intenta de nuevo.');
      teardown();
      setState('error');
    }
  }, [
    learningSessionStepId,
    capabilityGraphNodeId,
    stepType,
    isReviewOnly,
    reviewOnly,
    structuredLearningSectionStepId,
    aiAgentQuestion,
    personName,
    personId,
    promptText,
    onTranscript,
    onExplanationAccepted,
    exampleCardIndex,
    isQaMode,
    engramSessionId,
    monitorRemoteAudioLevel,
    teardown,
  ]);

  const isActive = state === 'connected' || state === 'listening' || state === 'speaking';
  const isBusy = state === 'connecting';

  // Full stop: tapping the orb while it's connected/listening/speaking
  // always ends the conversation entirely (closes the RTCPeerConnection,
  // stops the mic, loses the session context) — a single, predictable
  // "stop" action instead of a two-tier interrupt-vs-stop distinction the
  // student had no reliable way to control. Automatic barge-in (the
  // server's own VAD cancelling/truncating an in-progress response the
  // moment the student starts talking, via `interrupt_response: true`
  // below) still happens on its own and needs no button press.
  const stopConversation = useCallback(() => {
    const dataChannel = dataChannelRef.current;
    if (dataChannel?.readyState === 'open') {
      dataChannel.send(JSON.stringify({ type: 'response.cancel' }));
    }
    teardown();
  }, [teardown]);

  // Auto-start: rather than making the student click the orb, connect the
  // Agent on its own shortly after landing on a step so it starts reading
  // the instructions right away — this reads as more intuitive than a
  // silent, inert button. A short delay (instead of instant) avoids firing
  // while the step's own content/audio setup is still settling in, and
  // gives the student a beat to see the orb appear before it starts
  // talking. Only fires if nothing else has already put the agent into a
  // non-idle state (e.g. the student clicked it manually before the timer,
  // or a previous attempt is already connecting/connected/errored).
  const connectRef = useRef(connect);
  useEffect(() => {
    connectRef.current = connect;
  }, [connect]);

  useEffect(() => {
    if (!autoConnect) return undefined;
    const timer = setTimeout(() => {
      if (stateRef.current === 'idle') {
        connectRef.current();
      }
    }, 3000);
    return () => clearTimeout(timer);
  }, [targetKey, autoConnect]);

  if (compact) {
    return (
      <div className="mt-2 flex flex-col items-start gap-1">
        <button
          type="button"
          onClick={isActive ? stopConversation : connect}
          disabled={isBusy}
          className="flex items-center gap-1.5 rounded-full border border-accent-300 bg-accent-50 px-3 py-1.5 text-xs font-semibold text-accent-700 transition hover:bg-accent-100 disabled:opacity-50 dark:border-accent-400/30 dark:bg-accent-500/10 dark:text-accent-300 dark:hover:bg-accent-500/20"
        >
          {isBusy ? (
            <Sparkles className="h-3.5 w-3.5 animate-spin" />
          ) : isActive ? (
            <Mic className="h-3.5 w-3.5" />
          ) : (
            <Bot className="h-3.5 w-3.5" />
          )}
          {isActive ? stateLabels[state] : startLabel ?? (language === 'en' ? 'Speak with your agent about this example' : 'Habla con tu maestro sobre este ejemplo')}
        </button>
        {errorMessage && <p className="text-[11px] text-red-600 dark:text-red-400">{errorMessage}</p>}
        {/* eslint-disable-next-line jsx-a11y/media-has-caption */}
        <audio ref={audioElementRef} autoPlay />
      </div>
    );
  }

  return (
    <div className="mt-6 flex flex-col items-center gap-3 rounded-2xl border border-accent-200 bg-gradient-to-b from-accent-50 to-white p-6 dark:border-accent-400/20 dark:from-accent-500/[0.08] dark:to-transparent">
      <p className="flex items-center gap-1.5 text-[11px] font-bold uppercase tracking-wider text-transparent bg-clip-text bg-gradient-to-r from-brand-600 to-accent-600 dark:from-brand-400 dark:to-accent-400">
        <Sparkles className="h-3.5 w-3.5 text-accent-600 dark:text-accent-400" />
        {language === 'en' ? 'AI Engram Agent' : 'Agente Engram de IA'}
      </p>

      <button
        type="button"
        onClick={isActive ? stopConversation : connect}
        disabled={isBusy}
        className="group relative flex h-20 w-20 items-center justify-center rounded-full outline-none"
        aria-label={isActive ? (language === 'en' ? 'Stop voice Agent' : 'Detener al Agente de voz') : (language === 'en' ? 'Talk to voice Agent' : 'Hablar con el Agente de voz')}
      >
        {(state === 'listening' || state === 'speaking' || state === 'connecting') && (
          <span className="absolute inset-0 animate-ping rounded-full bg-accent-400/30" />
        )}
        <span
          className={`absolute inset-0 rounded-full bg-gradient-to-br from-brand-400 via-accent-400 to-brand-600 shadow-lg shadow-accent-500/30 transition-transform duration-300 ${
            state === 'speaking' ? 'scale-110' : state === 'listening' ? 'scale-105' : 'scale-100'
          }`}
        />
        <span className="relative flex h-[72px] w-[72px] items-center justify-center rounded-full border border-white/20 bg-slate-950/50">
          {isBusy ? (
            <Sparkles className="h-7 w-7 animate-spin text-white" />
          ) : isActive ? (
            <Mic className="h-7 w-7 text-white" />
          ) : (
            <Bot className="h-7 w-7 text-white/80" />
          )}
        </span>
      </button>

      {startLabel && state === 'idle' ? (
        <p className="text-xs font-semibold text-slate-300">{startLabel}</p>
      ) : (
        <p className="text-xs font-semibold uppercase tracking-wide text-accent-600 dark:text-accent-300">{stateLabels[state]}</p>
      )}
      {errorMessage && <p className="text-xs text-red-600 dark:text-red-400">{errorMessage}</p>}

      {/* eslint-disable-next-line jsx-a11y/media-has-caption */}
      <audio ref={audioElementRef} autoPlay />
    </div>
  );
}
