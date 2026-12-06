import { useEffect, useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { BadgeCheck, BookOpen, CheckCircle2, HelpCircle, Inbox, Loader2, MessageCircle, Send } from 'lucide-react';
import { getMyRoleCommunications, openRoleCommunication, acknowledgeRoleCommunication, requestCommunicationClarification } from './roleCommunicationApi';
import { MotivationQuestionnaire } from './MotivationQuestionnaire';
import { useI18n } from '@/features/capabilities/i18n/useI18n';

export function RoleCommunicationsPage() {
  const { language } = useI18n();
  const queryClient = useQueryClient();
  const [selectedId, setSelectedId] = useState<string | null>(null);
  const [question, setQuestion] = useState('');
  const [showMotivation, setShowMotivation] = useState(false);
  const query = useQuery({ queryKey: ['my-role-communications'], queryFn: getMyRoleCommunications });
  const selected = query.data?.find((item) => item.communicationAssignmentId === selectedId) ?? query.data?.[0] ?? null;
  const isEnglish = (selected?.languageCode ?? language).startsWith('en');
  const open = useMutation({
    mutationFn: openRoleCommunication,
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ['my-role-communications'] }),
  });
  const acknowledge = useMutation({
    mutationFn: acknowledgeRoleCommunication,
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ['my-role-communications'] }),
  });
  const clarify = useMutation({
    mutationFn: ({ id, text }: { id: string; text: string }) => requestCommunicationClarification(id, text),
    onSuccess: () => {
      setQuestion('');
      queryClient.invalidateQueries({ queryKey: ['my-role-communications'] });
    },
  });

  useEffect(() => {
    if (selected && selected.status === 'Sent') open.mutate(selected.communicationAssignmentId);
  }, [selected?.communicationAssignmentId, selected?.status]);

  if (query.isPending) {
    return <div className="flex justify-center py-24"><Loader2 className="h-8 w-8 animate-spin text-indigo-500" /></div>;
  }

  return (
    <div className="mx-auto max-w-5xl space-y-6">
      <header className="rounded-3xl border border-indigo-200 bg-gradient-to-br from-indigo-50 to-violet-50 p-7 dark:border-indigo-400/20 dark:from-indigo-500/10 dark:to-violet-500/10">
        <p className="text-xs font-semibold uppercase tracking-[0.16em] text-indigo-600">{isEnglish ? 'My work evolution' : 'Mi evolución laboral'}</p>
        <h1 className="mt-2 text-3xl font-semibold text-slate-900 dark:text-white">{isEnglish ? 'Changes that evolve your work' : 'Cambios que hacen evolucionar tu trabajo'}</h1>
        <p className="mt-2 max-w-2xl text-base leading-6 text-slate-600 dark:text-white/60">
          {isEnglish ? 'Review approved process, technology, learning, or role changes and confirm receipt.' : 'Revisa los cambios aprobados en procesos, tecnología, aprendizaje o en tu rol, y confirma que los recibiste.'}
        </p>
      </header>

      {!selected ? (
        <div className="rounded-3xl border border-dashed border-slate-300 p-12 text-center">
          <Inbox className="mx-auto h-8 w-8 text-slate-300" />
          <p className="mt-3 text-slate-500">{isEnglish ? 'You have no pending communications.' : 'No tienes comunicaciones pendientes.'}</p>
        </div>
      ) : (
        <>
          {(query.data?.length ?? 0) > 1 ? (
            <select value={selected.communicationAssignmentId} onChange={(e) => setSelectedId(e.target.value)} className="w-full rounded-xl border border-slate-200 p-3 text-sm dark:border-white/10 dark:bg-white/5">
              {query.data?.map((item) => <option key={item.communicationAssignmentId} value={item.communicationAssignmentId}>{item.content.initiativeName} · {item.roleName}</option>)}
            </select>
          ) : null}

          <article className="overflow-hidden rounded-3xl border border-slate-200 bg-white shadow-sm dark:border-white/10 dark:bg-white/5">
            <div className="border-b border-slate-100 bg-gradient-to-r from-slate-50 to-indigo-50 p-6 dark:border-white/10 dark:from-white/5 dark:to-indigo-500/10">
              <p className="text-xs font-semibold uppercase tracking-wide text-indigo-600">{selected.content.initiativeNumber} · {selected.roleName}</p>
              <h2 className="mt-2 text-2xl font-semibold text-slate-900 dark:text-white">{selected.content.title}</h2>
              {selected.content.sourceName ? <p className="mt-1 text-sm text-indigo-700">{selected.content.sourceType} · {selected.content.sourceName}</p> : null}
              {selected.content.milestoneName ? <p className="mt-1 text-xs text-slate-500">Milestone: {selected.content.milestoneName}</p> : null}
              <p className="mt-2 text-sm text-slate-500">Role Card v{selected.roleCardVersion} · Comunicación v{selected.communicationVersion}</p>
            </div>

            <div className="space-y-6 p-6">
              {selected.managerMessage ? (
                <section className="rounded-2xl border border-sky-200 bg-sky-50 p-5 dark:border-sky-400/20 dark:bg-sky-500/10">
                  <p className="text-xs font-semibold uppercase tracking-wide text-sky-700 dark:text-sky-200">{isEnglish ? 'Message from your manager' : 'Mensaje de tu manager'}</p>
                  <p className="mt-2 whitespace-pre-line text-base leading-7 text-slate-700 dark:text-white/75">{selected.managerMessage}</p>
                </section>
              ) : null}
              <section>
                <h3 className="text-lg font-semibold text-slate-900 dark:text-white">{isEnglish ? 'What changes in your work' : 'Qué cambia en tu trabajo'}</h3>
                <p className="mt-2 whitespace-pre-line text-base leading-7 text-slate-700 dark:text-white/75">{selected.content.whatIsChanging}</p>
              </section>
              <section className="space-y-2">
                {selected.content.newEngramTitles.map((title) => <p key={`new-${title}`} className="rounded-xl bg-emerald-50 px-3 py-2 text-sm text-slate-700"><span className="mr-2 font-semibold text-emerald-700">{isEnglish ? 'Learn' : 'Aprender'}</span>{title}</p>)}
                {selected.content.modifiedEngramTitles.map((title) => <p key={`modified-${title}`} className="rounded-xl bg-amber-50 px-3 py-2 text-sm text-slate-700"><span className="mr-2 font-semibold text-amber-700">{isEnglish ? 'Review' : 'Repasar'}</span>{title}</p>)}
              </section>
              {selected.content.whatIsNotChanging ? (
                <section className="rounded-2xl bg-slate-50 p-5 dark:bg-white/5">
                  <h3 className="font-semibold text-slate-900 dark:text-white">{isEnglish ? 'What does not change' : 'Qué no cambia'}</h3>
                  <p className="mt-2 text-base leading-7 text-slate-600 dark:text-white/65">{selected.content.whatIsNotChanging}</p>
                </section>
              ) : null}
              <section className="grid gap-3 sm:grid-cols-3">
                {selected.content.lessonsImpacted > 0 ? <>
                  <div className="rounded-2xl bg-emerald-50 p-4"><p className="text-2xl font-bold text-emerald-700">{selected.content.newEngramCount}</p><p className="text-sm text-emerald-800">{isEnglish ? 'New Engrams' : 'Engrams nuevos'}</p></div>
                  <div className="rounded-2xl bg-amber-50 p-4"><p className="text-2xl font-bold text-amber-700">{selected.content.modifiedEngramCount}</p><p className="text-sm text-amber-800">{isEnglish ? 'Engrams to review' : 'Engrams a repasar'}</p></div>
                  <div className="rounded-2xl bg-indigo-50 p-4"><p className="text-2xl font-bold text-indigo-700">{selected.content.lessonsImpacted}</p><p className="text-sm text-indigo-800">{isEnglish ? 'Impacted lessons' : 'Lecciones con impacto'}</p></div>
                </> : (
                  <div className="rounded-2xl bg-slate-50 p-4 sm:col-span-3 dark:bg-white/5">
                    <p className="text-sm text-slate-600 dark:text-white/60">Este cambio no requiere aprendizaje adicional en este momento.</p>
                  </div>
                )}
              </section>
              {selected.content.publishedCourseUrl ? (
                <a href={selected.content.publishedCourseUrl} className="inline-flex items-center gap-2 rounded-xl bg-indigo-600 px-4 py-2.5 text-sm font-semibold text-white"><BookOpen className="h-4 w-4" />{isEnglish ? 'Open published learning' : 'Abrir aprendizaje publicado'}</a>
              ) : null}
              {selected.content.managerName ? <p className="text-sm text-slate-500">{isEnglish ? 'Responsible manager:' : 'Manager responsable:'} <span className="font-semibold text-slate-700">{selected.content.managerName}</span></p> : null}
            </div>
          </article>

          {selected.status !== 'Acknowledged' ? (
            <section className="rounded-3xl border border-indigo-200 bg-white p-6 dark:border-indigo-400/20 dark:bg-white/5">
              <p className="text-base font-semibold text-slate-900 dark:text-white">{isEnglish ? 'I acknowledge that I received and reviewed this communication about the change.' : 'Confirmo que recibí y revisé esta comunicación sobre el cambio en mi rol.'}</p>
              <p className="mt-2 text-sm leading-6 text-slate-500 dark:text-white/50">{isEnglish ? 'This confirms receipt and review. It does not mean that you agree or that everything is clear.' : 'Esta confirmación acredita recepción y revisión. No significa que estés de acuerdo ni que todo esté claro.'}</p>
              <button disabled={acknowledge.isPending} onClick={() => acknowledge.mutate(selected.communicationAssignmentId)} className="mt-4 inline-flex items-center gap-2 rounded-xl bg-emerald-600 px-5 py-3 text-sm font-semibold text-white hover:bg-emerald-700 disabled:opacity-50">
                {acknowledge.isPending ? <Loader2 className="h-4 w-4 animate-spin" /> : <BadgeCheck className="h-4 w-4" />} {isEnglish ? 'Acknowledge receipt' : 'Acusar recibo'}
              </button>
            </section>
          ) : (
            <div className="space-y-4">
              <div className="rounded-2xl border border-emerald-200 bg-emerald-50 p-5 text-emerald-800 dark:border-emerald-400/20 dark:bg-emerald-500/10 dark:text-emerald-200">
                <p className="flex items-center gap-2 font-semibold"><CheckCircle2 className="h-5 w-5" /> {isEnglish ? 'Receipt acknowledged' : 'Recepción confirmada'}</p>
                <p className="mt-1 text-sm">{new Date(selected.acknowledgedAtUtc!).toLocaleString()}</p>
              </div>
              {selected.motivationQuestionnaireId ? (
                showMotivation ? (
                  <MotivationQuestionnaire
                    questionnaireId={selected.motivationQuestionnaireId}
                    communicationAssignmentId={selected.communicationAssignmentId}
                    isEnglish={isEnglish}
                  />
                ) : (
                  <button onClick={() => setShowMotivation(true)} className="inline-flex items-center gap-2 rounded-xl bg-violet-600 px-5 py-3 text-sm font-semibold text-white hover:bg-violet-700">
                    <BadgeCheck className="h-4 w-4" /> {isEnglish ? 'Continue to Motivation' : 'Continuar a Motivation'}
                  </button>
                )
              ) : null}
            </div>
          )}

          {!selected.openClarification ? (
            <section className="rounded-3xl border border-amber-200 bg-amber-50/60 p-6 dark:border-amber-400/20 dark:bg-amber-500/5">
              <p className="flex items-center gap-2 font-semibold text-amber-800 dark:text-amber-200"><HelpCircle className="h-5 w-5" /> {isEnglish ? 'I need manager clarification' : 'Necesito que mi manager aclare algo'}</p>
              <p className="mt-2 text-sm text-amber-700/80 dark:text-amber-200/70">{isEnglish ? 'You may request follow-up without a question. If you add one, your manager sees it exactly as written and it is not scored.' : 'Puedes solicitar seguimiento sin escribir una pregunta. Tu mensaje, si lo añades, lo verá el manager exactamente como lo escribas y no será calificado.'}</p>
              <textarea value={question} onChange={(e) => setQuestion(e.target.value)} placeholder={isEnglish ? 'Optional question for your manager' : 'Pregunta opcional para tu manager'} rows={3} className="mt-3 w-full rounded-xl border border-amber-200 bg-white p-3 text-sm dark:border-white/10 dark:bg-white/5" />
              <button disabled={clarify.isPending} onClick={() => clarify.mutate({ id: selected.communicationAssignmentId, text: question })} className="mt-3 inline-flex items-center gap-2 rounded-xl bg-amber-600 px-4 py-2.5 text-sm font-semibold text-white hover:bg-amber-700">
                <MessageCircle className="h-4 w-4" /> {isEnglish ? 'Request clarification' : 'Solicitar aclaración'}
              </button>
            </section>
          ) : (
            <div className="rounded-2xl bg-amber-50 p-5 text-sm text-amber-800"><Send className="mr-2 inline h-4 w-4" />{isEnglish ? 'Clarification sent to your manager.' : 'Aclaración enviada al manager.'}</div>
          )}
        </>
      )}
    </div>
  );
}
