import { useEffect, useState } from 'react';
import { Link, useNavigate, useParams } from 'react-router-dom';
import { ArrowLeft, BookOpen, FileText, Layers, Calendar, Plus, Trash2, Pencil, Check, X, Loader2, Sparkles, Building2, Award, GraduationCap, RotateCcw, RefreshCw, UploadCloud } from 'lucide-react';
import { useTranslation } from 'react-i18next';
import {
  addStructuredLearningDocumentToProgram,
  deleteStructuredLearningDocument,
  getProgramsForStructuredLearningDocument,
  getStructuredLearningDocument,
  updateStructuredLearningClassification,
  updateStructuredLearningDocumentName,
  removeStructuredLearningDocumentFromProgram,
  updateStructuredLearningVisibility,
  startStructuredLearningPedagogy,
  getActiveStructuredLearningPedagogyRun,
  getActiveStructuredLearningExtractionRunForDocument,
  updateStructuredLearningPedagogyConfig,
  getStructuredLearningSourcePdfUrl,
  attachStructuredLearningSourcePdf,
  generateStructuredLearningCoursePdf,
  getStructuredLearningKnowledgeFacts,
  generateStructuredLearningKnowledgeFacts,
  type StructuredLearningDocumentDetail,
  type StructuredLearningDocumentProgramMembership,
  type StructuredLearningPedagogyRunStatus,
  type StructuredLearningExtractionRunStatus,
  type StructuredLearningSectionDetail,
} from '../lib/api/structuredLearningApi';
import { startVideoStructuredLearningPedagogy, getActiveVideoStructuredLearningPedagogyRun } from '../lib/api/videoStructuredLearningApi';
import { getPrograms, type BackendProgram } from '../lib/api/programsApi';
import { readFileAsBase64 } from '../lib/api/pdfPipelineApi';
import { getSubjects, type Subject } from '../lib/api/subjectsApi';
import { getStructuredLearningTopics, type StructuredLearningTopic } from '../lib/api/structuredLearningTopicsApi';
import { getSkills, type SkillDto } from '../lib/api/skillsApi';
import SearchableCombobox from '../components/SearchableCombobox';
import { DEFAULT_STUDIO_TENANT_ID } from '../lib/api/pdfPipelineApi';
import { useAuth } from '../auth/AuthContext';
import { apiImageUrl } from '../lib/api/httpClient';
import { getProcessStudioCourseVersionTimeline, getProcessDocumentVersionPdfUrl, getProcessDocumentPdfUrl, regenerateProcessStudioCourseFull, type ProcessVersionTimelineDto } from '../lib/api/processDocumentsApi';
import LoadingSpinner from '../components/LoadingSpinner';
import DeleteCapabilityModal from '../components/DeleteCapabilityModal';
import FichaTecnicaModal from '../components/FichaTecnicaModal';

export default function StructuredLearningDocumentDetailPage() {
  const { t, i18n } = useTranslation();
  const { documentId } = useParams<{ documentId: string }>();
  const { user } = useAuth();
  const effectiveTenantId = user?.tenantId ?? DEFAULT_STUDIO_TENANT_ID;
  const navigate = useNavigate();
  const [document, setDocument] = useState<StructuredLearningDocumentDetail | null>(null);
  const [programs, setPrograms] = useState<BackendProgram[]>([]);
  const [memberships, setMemberships] = useState<StructuredLearningDocumentProgramMembership[]>([]);
  const [subjects, setSubjects] = useState<Subject[]>([]);
  const [topics, setTopics] = useState<StructuredLearningTopic[]>([]);
  const [selectedProgramId, setSelectedProgramId] = useState('');
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [linkBusy, setLinkBusy] = useState(false);
  const [linkError, setLinkError] = useState<string | null>(null);
  const [deleting, setDeleting] = useState(false);
  const [showDeleteModal, setShowDeleteModal] = useState(false);
  const [showFichaTecnicaModal, setShowFichaTecnicaModal] = useState(false);
  const [sourcePdfBusy, setSourcePdfBusy] = useState(false);
  const [sourcePdfError, setSourcePdfError] = useState<string | null>(null);
  const [generatePdfBusy, setGeneratePdfBusy] = useState(false);
  const [generatePdfError, setGeneratePdfError] = useState<string | null>(null);
  const [visibility, setVisibility] = useState({ isGlobal: false, isPublished: false, showKnowledgeGraphToLearners: true });
  const [visibilityBusy, setVisibilityBusy] = useState(false);
  const [visibilityMessage, setVisibilityMessage] = useState<string | null>(null);
  const [selectedSubjectId, setSelectedSubjectId] = useState('');
  const [selectedTopicId, setSelectedTopicId] = useState('');
  const [classificationType, setClassificationType] = useState<'enterprise' | 'academic'>('enterprise');
  const [selectedCategory, setSelectedCategory] = useState<string>('job-skills');
  const [selectedTargetSkill, setSelectedTargetSkill] = useState<string>('');
  const [allCompanySkills, setAllCompanySkills] = useState<SkillDto[]>([]);
  const [classificationBusy, setClassificationBusy] = useState(false);
  const [classificationMessage, setClassificationMessage] = useState<string | null>(null);
  const [editingTitle, setEditingTitle] = useState(false);
  const [titleDraft, setTitleDraft] = useState('');
  const [titleSaving, setTitleSaving] = useState(false);
  const [titleError, setTitleError] = useState<string | null>(null);
  // Pedagogy generation resume (2026-08-30) — lets a designer who lost the
  // original run's page (or whose func host restarted mid-run, orphaning any
  // in-flight sections) find their way back and continue where it left off,
  // instead of the document being silently stuck forever with no visible way
  // to finish it. Polls the SAME active-run endpoint the global banner uses.
  const [pedagogyRun, setPedagogyRun] = useState<StructuredLearningPedagogyRunStatus | null>(null);
  const [pedagogyStarting, setPedagogyStarting] = useState(false);
  const [pedagogyError, setPedagogyError] = useState<string | null>(null);
  const [pedagogyRefreshing, setPedagogyRefreshing] = useState(false);

  // Step 2 (extraction/knowledge-graph build) in-progress indicator
  // (2026-10-27) — distinct from pedagogyRun above, which only tracks Step 3.
  // Without this, a document whose Sections rows already exist mid-Step-2
  // (e.g. while the knowledge graph's entity relations are still being built)
  // misleadingly showed "N of N sections still need pedagogy content /
  // Continue generating" even though nothing has stalled — Step 2 simply
  // hasn't finished yet.
  const [extractionRun, setExtractionRun] = useState<StructuredLearningExtractionRunStatus | null>(null);

  // "Verificar Knowledge Facts" (2026-11-30 request) — manual, on-demand
  // check (not auto-polled) for Engrams with zero Knowledge Facts, with a
  // one-click "fix all" that regenerates them one by one.
  const [checkingFacts, setCheckingFacts] = useState(false);
  const [sectionsMissingFacts, setSectionsMissingFacts] = useState<StructuredLearningSectionDetail[] | null>(null);
  const [fixingAllFacts, setFixingAllFacts] = useState(false);
  const [fixAllProgress, setFixAllProgress] = useState<{ done: number; total: number } | null>(null);

  const handleVerifyKnowledgeFacts = async () => {
    if (!document) return;
    setCheckingFacts(true);
    try {
      const results = await Promise.all(
        document.Sections.map(async (s) => {
          const facts = await getStructuredLearningKnowledgeFacts(s.StructuredLearningDocumentSectionId).catch(() => null);
          return { section: s, totalFacts: facts?.TotalFacts ?? null };
        })
      );
      setSectionsMissingFacts(results.filter((r) => r.totalFacts === 0).map((r) => r.section));
    } finally {
      setCheckingFacts(false);
    }
  };

  const handleFixAllMissingFacts = async () => {
    if (!sectionsMissingFacts || sectionsMissingFacts.length === 0) return;
    setFixingAllFacts(true);
    setFixAllProgress({ done: 0, total: sectionsMissingFacts.length });
    for (let i = 0; i < sectionsMissingFacts.length; i++) {
      const section = sectionsMissingFacts[i];
      try {
        await generateStructuredLearningKnowledgeFacts(section.StructuredLearningDocumentSectionId);
      } catch {
        // Ignore individual failures — keep going; re-verify at the end
        // reveals what's left instead of aborting the whole batch.
      }
      setFixAllProgress({ done: i + 1, total: sectionsMissingFacts.length });
    }
    setFixingAllFacts(false);
    setFixAllProgress(null);
    await handleVerifyKnowledgeFacts();
  };

  // "Restart engrams" (2026-09-19) — forces a full regeneration of EVERY
  // section, or just a chosen From/To engram range, while letting the
  // designer fix the language and optionally upload a company logo/reference
  // image reused across every generated illustration. Backend now deletes
  // each section's old steps/illustrations/hypothesis/assessment history
  // atomically before writing the fresh content (StructuredLearningPedagogyService).
  const [showRestartModal, setShowRestartModal] = useState(false);
  const [restartLanguage, setRestartLanguage] = useState<'es' | 'en'>('es');
  const [restartImageFile, setRestartImageFile] = useState<File | null>(null);
  const [restartImagePreviewUrl, setRestartImagePreviewUrl] = useState<string | null>(null);
  const [restartImageInstruction, setRestartImageInstruction] = useState('');
  const [restartFromEngram, setRestartFromEngram] = useState('');
  const [restartToEngram, setRestartToEngram] = useState('');
  const [restartRecallGenerationMode, setRestartRecallGenerationMode] = useState<'Static' | 'Dynamic'>('Dynamic');
  const [restartUseScenedLecture, setRestartUseScenedLecture] = useState(true);
  const [restarting, setRestarting] = useState(false);
  const [restartError, setRestartError] = useState<string | null>(null);
  const [versionTimeline, setVersionTimeline] = useState<ProcessVersionTimelineDto | null>(null);
  const [regeneratingFull, setRegeneratingFull] = useState(false);
  const [regenerateFullError, setRegenerateFullError] = useState<string | null>(null);
  const [regenerateFullLanguageCode, setRegenerateFullLanguageCode] = useState(document?.CourseLanguageCode || 'es');

  useEffect(() => {
    if (!documentId) {
      setError('Document not found.');
      setLoading(false);
      return;
    }

    let cancelled = false;
    setLoading(true);
    setError(null);

    Promise.all([
      getStructuredLearningDocument(documentId),
      getProgramsForStructuredLearningDocument(documentId),
      getPrograms(),
      getSubjects(),
      getSkills(effectiveTenantId).catch(() => []),
    ])
      .then(([detail, currentMemberships, allPrograms, allSubjects, companySkills]) => {
        if (cancelled) return;
        setDocument(detail);
        setVisibility({ isGlobal: detail.IsGlobal, isPublished: detail.IsPublished, showKnowledgeGraphToLearners: detail.ShowKnowledgeGraphToLearners });
        setMemberships(currentMemberships);
        setPrograms(allPrograms);
        setSubjects(allSubjects);
        setAllCompanySkills(companySkills);

        const isEnterprise = !!(detail.Category || detail.TargetSkill);
        setClassificationType(isEnterprise ? 'enterprise' : 'academic');
        setSelectedCategory(detail.Category || 'job-skills');
        setSelectedTargetSkill(detail.TargetSkill || '');

        const initialSubjectId = detail.SubjectId ?? '';
        setSelectedSubjectId(initialSubjectId);
        setSelectedTopicId(detail.TopicId ?? '');
        getStructuredLearningTopics(effectiveTenantId, initialSubjectId || undefined)
          .then(setTopics)
          .catch(() => setTopics([]));
      })
      .catch((err) => {
        if (!cancelled) setError(err instanceof Error ? err.message : 'Could not load this document.');
      })
      .finally(() => {
        if (!cancelled) setLoading(false);
      });

    return () => {
      cancelled = true;
    };
  }, [documentId]);

  // Business-process linkage (2026-11-17): once we know which company
  // skill this course maps to, resolve its source process document's
  // CURRENT version + completion status — shown as a badge + "View
  // original PDF" link so a designer can tell this course apart from an
  // outdated one without leaving Studio.
  const matchedProcessDocumentId = document
    ? allCompanySkills.find((s) => s.Name === document.TargetSkill)?.SourceProcessDocumentId
    : null;

  useEffect(() => {
    if (!matchedProcessDocumentId) {
      setVersionTimeline(null);
      return;
    }
    let cancelled = false;
    getProcessStudioCourseVersionTimeline(matchedProcessDocumentId)
      .then((timeline) => { if (!cancelled) setVersionTimeline(timeline); })
      .catch(() => { if (!cancelled) setVersionTimeline(null); });
    return () => { cancelled = true; };
  }, [matchedProcessDocumentId]);

  // "Regenerar curso completo desde PDF nuevo" (2026-12-03): alternative to the Engram-by-Engram
  // review flows — discards the old Engram mapping entirely and builds a brand-new course from the
  // process' CURRENT structure. Costlier, but the only safe option when the process changed too
  // deeply for an Engram-to-Engram diff to make sense. Navigates to the new course on success; the
  // old one is left untouched in storage.
  const handleRegenerateFullCourse = async () => {
    if (!matchedProcessDocumentId) return;
    const confirmed = window.confirm(
      isSpanish
        ? '¿Regenerar el curso completo desde la versión actual del PDF del proceso? Esto crea un curso NUEVO desde cero (todos los Engrams, Knowledge Graph, imágenes, etc. se vuelven a generar) — el curso actual NO se borra, pero dejará de ser el curso activo de esta capability.'
        : 'Regenerate the entire course from the process PDF\'s current version? This creates a BRAND-NEW course from scratch (every Engram, Knowledge Graph, image, etc. is regenerated) — the current course is NOT deleted, but it will stop being this capability\'s active course.'
    );
    if (!confirmed) return;
    setRegeneratingFull(true);
    setRegenerateFullError(null);
    try {
      const { studioDocumentId } = await regenerateProcessStudioCourseFull(matchedProcessDocumentId, regenerateFullLanguageCode);
      navigate(`/structured-learning/${studioDocumentId}`);
    } catch (err) {
      setRegenerateFullError(err instanceof Error ? err.message : 'No se pudo regenerar el curso.');
    } finally {
      setRegeneratingFull(false);
    }
  };


  useEffect(() => {
    if (!documentId) return;
    const docId = documentId;
    let cancelled = false;
    let timer: ReturnType<typeof setTimeout>;
    let wasRunning = false;

    async function poll() {
      // Checks BOTH the traditional (PDF) and video-specific active-run
      // endpoints (2026-11-06) — a video-sourced document's "Restart
      // engrams" now starts a run tracked by the SEPARATE video orchestrator
      // (see handleRestart below), so this same banner/progress UI must
      // also recognize that run instead of only ever finding it via the
      // traditional endpoint (which would never see it) and silently
      // showing nothing/going stale.
      const [traditionalRun, videoRun] = await Promise.all([
        getActiveStructuredLearningPedagogyRun().catch(() => null),
        getActiveVideoStructuredLearningPedagogyRun(docId).catch(() => null),
      ]);
      if (cancelled) return;
      const run = (traditionalRun?.DocumentId === docId ? traditionalRun : null)
        ?? (videoRun?.DocumentId === docId ? videoRun : null);
      setPedagogyRun(run as StructuredLearningPedagogyRunStatus | null);
      if (run?.Stage === 'Running') {
        wasRunning = true;
        // Poll faster than the extraction-run loop below (1s instead of 3s)
        // — a "Restart engrams…" run can cover just 1-2 sections and finish
        // in a few seconds, so a 3s cadence could miss ever showing which
        // Engram's title was active (2026-11-04).
        timer = setTimeout(poll, 1000);
      } else {
        if (wasRunning && documentId) {
          wasRunning = false;
          getStructuredLearningDocument(documentId)
            .then((detail) => { if (!cancelled) setDocument(detail); })
            .catch(() => {});
        }
      }
    }

    poll();
    return () => {
      cancelled = true;
      clearTimeout(timer);
    };
  }, [documentId]);

  useEffect(() => {
    if (!documentId) return;
    let cancelled = false;
    let timer: ReturnType<typeof setTimeout>;
    let wasRunning = false;

    async function poll() {
      const run = await getActiveStructuredLearningExtractionRunForDocument(documentId!).catch(() => null);
      if (cancelled) return;
      setExtractionRun(run);
      if (run?.Stage === 'Running') {
        wasRunning = true;
        timer = setTimeout(poll, 3000);
      } else if (wasRunning && documentId) {
        wasRunning = false;
        getStructuredLearningDocument(documentId)
          .then((detail) => { if (!cancelled) setDocument(detail); })
          .catch(() => {});
      }
    }

    poll();
    return () => {
      cancelled = true;
      clearTimeout(timer);
    };
  }, [documentId]);

  async function handleResumePedagogy() {
    if (!documentId || pedagogyStarting) return;
    setPedagogyStarting(true);
    setPedagogyError(null);
    try {
      const run = await startStructuredLearningPedagogy(documentId);
      setPedagogyRun(run);
    } catch (err) {
      setPedagogyError(err instanceof Error ? err.message : 'Could not start pedagogy generation.');
    } finally {
      setPedagogyStarting(false);
    }
  }

  // Manual refresh for the "Redoing engrams…"/"Generating pedagogy…" banner
  // — lets a designer force an immediate status check instead of waiting on
  // the background poll, in case a fast single-engram run finished between
  // poll ticks (2026-11-04).
  async function handleRefreshPedagogyRun() {
    if (!documentId || pedagogyRefreshing) return;
    setPedagogyRefreshing(true);
    try {
      // Must check BOTH the traditional (PDF) and video-specific active-run
      // endpoints, same as the background poll above — otherwise, for a
      // video-sourced document, this only ever queried the traditional
      // endpoint, found nothing belonging to this document, and incorrectly
      // cleared the in-progress banner / replaced it with stale document
      // content even while the video run was still actively generating
      // (2026-11-06 bug).
      const [traditionalRun, videoRun] = await Promise.all([
        getActiveStructuredLearningPedagogyRun().catch(() => null),
        getActiveVideoStructuredLearningPedagogyRun(documentId).catch(() => null),
      ]);
      const run = (traditionalRun?.DocumentId === documentId ? traditionalRun : null)
        ?? (videoRun?.DocumentId === documentId ? videoRun : null);
      setPedagogyRun(run as StructuredLearningPedagogyRunStatus | null);
      if (!run || run.Stage !== 'Running') {
        const detail = await getStructuredLearningDocument(documentId).catch(() => null);
        if (detail) setDocument(detail);
      }
    } finally {
      setPedagogyRefreshing(false);
    }
  }

  function openRestartModal() {
    if (document) {
      try {
        const snapshot = document.ConfigSnapshotJson ? JSON.parse(document.ConfigSnapshotJson) : null;
        const savedLanguage = snapshot?.LanguageCode ?? snapshot?.languageCode;
        if (savedLanguage === 'es' || savedLanguage === 'en') setRestartLanguage(savedLanguage);
      } catch {
        // Keep the current default.
      }
      setRestartRecallGenerationMode(document.RecallGenerationMode ?? 'Dynamic');
      setRestartUseScenedLecture(document.UseScenedLecture ?? true);
    }
    setRestartError(null);
    setShowRestartModal(true);
  }

  function closeRestartModal() {
    if (restarting) return;
    setShowRestartModal(false);
    setRestartError(null);
    if (restartImagePreviewUrl) URL.revokeObjectURL(restartImagePreviewUrl);
    setRestartImagePreviewUrl(null);
    setRestartImageFile(null);
    setRestartImageInstruction('');
  }

  async function handleRestartFromFirstEngram() {
    if (!documentId || restarting) return;
    if (restartImageFile && !restartImageInstruction.trim()) {
      setRestartError('Describe how the logo/reference image should be used (e.g. "use this logo on clothing/signage in every illustration").');
      return;
    }
    const fromNum = restartFromEngram.trim() ? Number(restartFromEngram.trim()) : null;
    const toNum = restartToEngram.trim() ? Number(restartToEngram.trim()) : null;
    if ((fromNum != null && (!Number.isInteger(fromNum) || fromNum < 1)) || (toNum != null && (!Number.isInteger(toNum) || toNum < 1))) {
      setRestartError('Engram range must be positive whole numbers (e.g. 1 to 10).');
      return;
    }
    if (fromNum != null && toNum != null && fromNum > toNum) {
      setRestartError('"From" engram must be less than or equal to "To" engram.');
      return;
    }
    setRestarting(true);
    setRestartError(null);
    try {
      // Persist the chosen Recall generation mode AND Learn-step scened-
      // lecture toggle BEFORE restarting (2026-10-30) — same reasoning as
      // the original Recall-mode save below: StructuredLearningPedagogyService
      // reads these straight off the document row, so a designer flipping
      // either value here needs it saved first or the restart silently uses
      // the OLD value.
      if (document && (restartRecallGenerationMode !== (document.RecallGenerationMode ?? 'Dynamic') || restartUseScenedLecture !== (document.UseScenedLecture ?? true))) {
        // Cast to loosely-typed access for a few learner-facing-agent toggle
        // fields the shared StructuredLearningDocumentDetail type doesn't
        // declare yet (pre-existing gap, same one CourseDesignSummaryPanel
        // already works around) — read them back unchanged so this save
        // only actually changes RecallGenerationMode.
        const doc = document as unknown as Record<string, unknown>;
        await updateStructuredLearningPedagogyConfig(documentId, {
          pedagogicalAudience: document.PedagogicalAudience,
          maxDeepDiveCardsPerNode: document.MaxDeepDiveCardsPerNode,
          includeProductionStep: document.IncludeProductionStep,
          includeRecallStep: document.IncludeRecallStep,
          recallItemsRequired: document.RecallItemsRequired,
          includeAssessmentStep: document.IncludeAssessmentStep,
          assessmentQuestionType: document.AssessmentQuestionType,
          assessmentQuestionsPerRound: document.AssessmentQuestionsPerRound,
          recallGenerationMode: restartRecallGenerationMode,
          assessmentGenerationMode: document.AssessmentGenerationMode,
          useScenedLecture: restartUseScenedLecture,
          showQaProfessorStep: (doc.ShowQaProfessorStep as boolean | undefined) ?? true,
          showDeepDiveAgentChat: (doc.ShowDeepDiveAgentChat as boolean | undefined) ?? true,
          enableQaProfessorVoice: (doc.EnableQaProfessorVoice as boolean | undefined) ?? true,
          enableDeepDiveAgentVoice: (doc.EnableDeepDiveAgentVoice as boolean | undefined) ?? true,
          includeWorkplaceApplicationStep: (doc.IncludeWorkplaceApplicationStep as boolean | undefined) ?? true,
        });
      }
      const uploadedImageBase64 = restartImageFile ? await readFileAsBase64(restartImageFile) : null;

      // Video-sourced documents (2026-11-06 fix): this generic restart panel
      // previously ALWAYS called the traditional PDF pedagogy endpoint, which
      // runs the AI-image-per-scene path and completely ignores the real
      // extracted video frames — silently replacing them with imagined
      // illustrations (e.g. "a female lecturer standing..."). Detect a
      // video-sourced document (any section has real SourceIllustrations) and
      // route it through the video-specific orchestrator instead, which
      // reuses/enhances the real frames and builds one Scene per frame.
      // IMPORTANT (2026-11-06): stay on THIS page exactly like the
      // traditional path below — do NOT navigate away. The polling effect
      // above now also recognizes a running video run, so the same
      // "N of N sections still need pedagogy content / Continue
      // generating…" banner keeps working for video-sourced documents too.
      const isVideoSourced = (document?.Sections ?? []).some(s => (s.SourceIllustrations?.length ?? 0) > 0);

      const run = isVideoSourced
        ? await startVideoStructuredLearningPedagogy(
            documentId,
            restartLanguage === 'en' ? 'en' : 'es',
            true,
            undefined,
            fromNum,
            toNum,
          )
        : await startStructuredLearningPedagogy(
            documentId,
            restartLanguage,
            true,
            uploadedImageBase64,
            restartImageFile?.type ?? null,
            restartImageFile ? restartImageInstruction.trim() || null : null,
            undefined,
            fromNum,
            toNum,
          );
      setPedagogyRun(run as StructuredLearningPedagogyRunStatus);
      setShowRestartModal(false);
      if (restartImagePreviewUrl) URL.revokeObjectURL(restartImagePreviewUrl);
      setRestartImagePreviewUrl(null);
      setRestartImageFile(null);
      setRestartImageInstruction('');
      setRestartFromEngram('');
      setRestartToEngram('');
    } catch (err) {
      setRestartError(err instanceof Error ? err.message : 'Could not start the full regeneration.');
    } finally {
      setRestarting(false);
    }
  }

  async function handleSaveVisibility() {
    if (!documentId || visibilityBusy) return;
    setVisibilityBusy(true);
    setVisibilityMessage(null);
    try {
      const saved = await updateStructuredLearningVisibility(documentId, visibility);
      setVisibility({ isGlobal: saved.IsGlobal, isPublished: saved.IsPublished, showKnowledgeGraphToLearners: saved.ShowKnowledgeGraphToLearners });
      setVisibilityMessage(t('structuredLearningVisibility.saved'));
    } catch {
      setVisibilityMessage(t('structuredLearningVisibility.error'));
    } finally {
      setVisibilityBusy(false);
    }
  }

  function handleSubjectChange(newSubjectId: string) {
    setSelectedSubjectId(newSubjectId);
    setSelectedTopicId('');
    getStructuredLearningTopics(effectiveTenantId, newSubjectId || undefined)
      .then(setTopics)
      .catch(() => setTopics([]));
  }

  async function handleSaveClassification() {
    if (!documentId || classificationBusy) return;
    setClassificationBusy(true);
    setClassificationMessage(null);
    try {
      const isEnterprise = classificationType === 'enterprise';
      const saved = await updateStructuredLearningClassification(
        documentId,
        isEnterprise ? null : (selectedSubjectId || null),
        isEnterprise ? null : (selectedTopicId || null),
        isEnterprise ? (selectedCategory || null) : null,
        isEnterprise ? (selectedTargetSkill.trim() || null) : null,
      );
      setDocument((current) =>
        current
          ? {
              ...current,
              SubjectId: saved.SubjectId,
              TopicId: saved.TopicId,
              Category: saved.Category,
              TargetSkill: saved.TargetSkill,
            }
          : current,
      );
      setClassificationMessage(t('structuredLearningDetail.classificationSuccess'));
    } catch (err) {
      setClassificationMessage(err instanceof Error ? err.message : t('structuredLearningDetail.classificationError'));
    } finally {
      setClassificationBusy(false);
    }
  }

  function startEditingTitle() {
    if (!document) return;
    setTitleDraft(document.DocumentName);
    setTitleError(null);
    setEditingTitle(true);
  }

  async function handleSaveTitle() {
    if (!documentId || titleSaving) return;
    const trimmed = titleDraft.trim();
    if (!trimmed) {
      setTitleError(t('structuredLearningDetail.titleEmptyError'));
      return;
    }
    setTitleSaving(true);
    setTitleError(null);
    try {
      const saved = await updateStructuredLearningDocumentName(documentId, trimmed);
      setDocument((current) => current ? { ...current, DocumentName: saved.DocumentName } : current);
      setEditingTitle(false);
    } catch (err) {
      setTitleError(err instanceof Error ? err.message : t('structuredLearningDetail.titleUpdateError'));
    } finally {
      setTitleSaving(false);
    }
  }

  async function handleAttachSourcePdf(file: File) {
    if (!documentId || sourcePdfBusy) return;
    setSourcePdfBusy(true);
    setSourcePdfError(null);

    try {
      const contentBase64 = await readFileAsBase64(file);
      const saved = await attachStructuredLearningSourcePdf(documentId, file.name, contentBase64);
      setDocument((current) => current ? { ...current, SourceDocumentFileName: saved.SourceDocumentFileName } : current);
    } catch (err) {
      setSourcePdfError(err instanceof Error ? err.message : 'Could not attach this PDF to the course.');
    } finally {
      setSourcePdfBusy(false);
    }
  }

  async function handleGenerateCoursePdf() {
    if (!documentId || generatePdfBusy) return;
    setGeneratePdfBusy(true);
    setGeneratePdfError(null);

    try {
      const saved = await generateStructuredLearningCoursePdf(documentId);
      setDocument((current) => current ? { ...current, SourceDocumentFileName: saved.SourceDocumentFileName } : current);
    } catch (err) {
      setGeneratePdfError(err instanceof Error ? err.message : 'Could not generate a PDF from this course.');
    } finally {
      setGeneratePdfBusy(false);
    }
  }

  async function handleAddToProgram() {
    if (!documentId || !selectedProgramId || linkBusy) return;
    setLinkBusy(true);
    setLinkError(null);

    try {
      await addStructuredLearningDocumentToProgram(documentId, selectedProgramId);
      const refreshed = await getProgramsForStructuredLearningDocument(documentId);
      setMemberships(refreshed);
      setSelectedProgramId('');
    } catch (err) {
      setLinkError(err instanceof Error ? err.message : 'Could not attach this document to the selected program.');
    } finally {
      setLinkBusy(false);
    }
  }

  async function handleRemoveFromProgram(programId: string) {
    if (!documentId || linkBusy) return;
    setLinkBusy(true);
    setLinkError(null);

    try {
      await removeStructuredLearningDocumentFromProgram(documentId, programId);
      setMemberships((prev) => prev.filter((m) => m.ProgramId !== programId));
    } catch (err) {
      setLinkError(err instanceof Error ? err.message : 'Could not remove this document from the program.');
    } finally {
      setLinkBusy(false);
    }
  }

  async function handleDeleteDocument() {
    if (!documentId || !document || deleting) return;

    setDeleting(true);
    setError(null);

    try {
      await deleteStructuredLearningDocument(documentId);
      setShowDeleteModal(false);
      navigate('/');
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Could not delete this structured learning course.');
    } finally {
      setDeleting(false);
    }
  }

  if (loading) return <LoadingSpinner label="Loading structured learning document..." />;

  if (error || !document) {
    return (
      <div className="mx-auto max-w-3xl px-6 py-16 text-center">
        <p className="text-red-300">{error ?? 'This structured learning document could not be found.'}</p>
        <Link to="/" className="mt-4 inline-flex items-center gap-1.5 text-sm text-brand-400 hover:text-brand-300">
          <ArrowLeft className="h-4 w-4" /> Back to catalog
        </Link>
      </div>
    );
  }

  const createdDate = new Date().toLocaleDateString();
  const isSpanish = i18n.language?.startsWith('es');
  // Studio's own Subject/Topic taxonomy fields are a separate classification
  // from the Family-origin data (country/education system/stage) a course may
  // have been created from. When nobody has manually assigned a Subject/Topic
  // here, fall back to showing where the course actually came from (e.g. a
  // Family course has no Subject/Topic but DOES have a known stage/grade) so
  // this never reads as a dead-end "Unassigned" when the origin is known.
  const subjectName = subjects.find((subject) => subject.SubjectId === document.SubjectId)?.Name
    ?? (document.FamilyOrigin ? t('structuredLearningDetail.familyOriginLabel') : t('structuredLearningDetail.unassigned'));
  const topicName = topics.find((topic) => topic.StructuredLearningTopicId === document.TopicId)?.Name
    ?? (document.FamilyOrigin ? (isSpanish ? document.FamilyOrigin.StageNameEs : document.FamilyOrigin.StageNameEn) ?? t('structuredLearningDetail.unassigned') : t('structuredLearningDetail.unassigned'));
  const isEnterpriseCourse = !!(document.TargetSkill || document.Category);
  // Once this course is already classified (linked to a company skill), the
  // classification UI below is a read-only summary — never let an editor
  // accidentally flip it back to "Academic" or change the skill/category
  // after the fact (2026-11-03): this course's identity (department, skill,
  // category) is already locked in by whatever created it (e.g. Enterprise's
  // "Generate course" action), so re-classifying it here would silently
  // detach it from its original company skill.
  const classificationLocked = isEnterpriseCourse;
  const matchedSkill = allCompanySkills.find((s) => s.Name === document.TargetSkill);
  const departmentName = matchedSkill?.SourceProcessDepartmentName;

  return (
    <div>
      <div className="relative h-56 w-full overflow-hidden bg-gradient-to-br from-teal-500/30 to-emerald-500/20">
        {document.CoverIllustrationId && (
          <img
            src={apiImageUrl(`/illustrations/structured-learning/${document.CoverIllustrationId}/image`)}
            alt=""
            className="absolute inset-0 h-full w-full object-cover opacity-70"
          />
        )}
        <div className="absolute inset-0 bg-gradient-to-t from-black via-black/40 to-transparent" />
        <div className="absolute inset-x-0 bottom-0 mx-auto max-w-7xl px-6 pb-6">
          <Link to="/" className="mb-3 inline-flex items-center gap-1.5 text-sm text-[#fff]/80 hover:text-[#fff]">
            <ArrowLeft className="h-4 w-4" /> Back to catalog
          </Link>
          {editingTitle ? (
            <div className="flex flex-wrap items-center gap-2">
              <input
                autoFocus
                value={titleDraft}
                onChange={(event) => setTitleDraft(event.target.value)}
                onKeyDown={(event) => { if (event.key === 'Enter') void handleSaveTitle(); if (event.key === 'Escape') setEditingTitle(false); }}
                className="rounded-lg border border-white/20 bg-black/40 px-3 py-1.5 text-2xl font-bold text-white outline-none focus:border-brand-400"
              />
              <button type="button" onClick={handleSaveTitle} disabled={titleSaving} title="Save" className="rounded-lg bg-brand-500 p-2 text-white hover:bg-brand-400 disabled:opacity-60">
                <Check className="h-4 w-4" />
              </button>
              <button type="button" onClick={() => setEditingTitle(false)} title="Cancel" className="rounded-lg bg-white/10 p-2 text-white hover:bg-white/20">
                <X className="h-4 w-4" />
              </button>
            </div>
          ) : (
            <h1 className="group flex items-center gap-2 text-3xl font-bold text-[#fff]">
              {document.DocumentName}
              <button type="button" onClick={startEditingTitle} title="Edit title" className="rounded-lg p-1.5 text-white/60 opacity-0 transition group-hover:opacity-100 hover:bg-white/10 hover:text-white">
                <Pencil className="h-4 w-4" />
              </button>
            </h1>
          )}
          {titleError && <p className="mt-1 text-sm text-red-300">{titleError}</p>}
          <span className="mt-2 inline-flex items-center gap-1.5 rounded-full bg-black/30 px-3 py-1 text-xs font-medium text-[#fff] backdrop-blur-sm">
            <FileText className="h-3.5 w-3.5" /> Structured section document
          </span>
          <span className="mt-2 ml-2 inline-flex items-center gap-2 rounded-full border border-sky-300/70 bg-sky-100 px-4 py-2 text-sm font-bold text-sky-900 shadow-sm dark:border-amber-300/70 dark:bg-amber-400 dark:text-amber-950">
            Language: {document.LanguageCode === 'en' ? 'English' : 'Spanish'}
          </span>
        </div>
      </div>

      <div className="mx-auto max-w-7xl px-6 py-10">
        <div className="rounded-2xl border-2 border-amber-400/60 bg-amber-400/10 px-5 py-4 text-center">
          <p className="text-xl font-extrabold tracking-tight text-amber-300 sm:text-2xl">
            {isSpanish
              ? 'Cursos generados con AI pueden tener errores siempre verifica contenido'
              : 'AI-generated courses may contain errors — always verify the content'}
          </p>
        </div>

        <div className="mt-8 grid grid-cols-2 gap-4 sm:grid-cols-3">
          {isEnterpriseCourse ? (
            <>
              <InfoCard icon={Building2} label={t('structuredLearningDetail.skillLabel')} value={document.TargetSkill || t('structuredLearningDetail.unassigned')} />
              <InfoCard icon={Award} label={t('structuredLearningDetail.skillCategoryLabel')} value={getCategoryLabel(document.Category, t) || t('structuredLearningDetail.unassigned')} />
              {departmentName && (
                <InfoCard icon={Building2} label={isSpanish ? 'Departamento' : 'Department'} value={departmentName} />
              )}
            </>
          ) : (
            <>
              <InfoCard icon={BookOpen} label={t('structuredLearningDetail.domainLabel')} value={subjectName} />
              <InfoCard icon={Layers} label={t('structuredLearningDetail.domainTypeLabel')} value={topicName} />
            </>
          )}
          <InfoCard icon={Layers} label="Sections" value={document.Sections.length} />
          <InfoCard icon={BookOpen} label="Mode" value="Structured learning" />
          <InfoCard icon={Calendar} label="Created" value={createdDate} />
        </div>

        <div
          className={
            document.ExecutiveSummary
              ? 'mt-8 rounded-2xl border border-brand-500/20 bg-gradient-to-br from-brand-500/10 via-white/[0.02] to-accent-500/10 p-6'
              : 'mt-8 rounded-2xl border border-white/10 bg-white/[0.02] p-6'
          }
        >
          <div className="flex flex-wrap items-start justify-between gap-3">
            <h2 className="text-lg font-semibold text-white">Document summary</h2>
            <button
              type="button"
              onClick={() => setShowFichaTecnicaModal(true)}
              className="inline-flex items-center gap-2 rounded-lg bg-indigo-600 px-3 py-1.5 text-xs font-semibold text-white hover:bg-indigo-500"
            >
              <GraduationCap className="h-3.5 w-3.5" />
              {isSpanish ? 'Generar Ficha Técnica (Tec de Monterrey)' : 'Generate Ficha Técnica (Tec de Monterrey)'}
            </button>
          </div>
          {document.ExecutiveSummary ? (
            <p className="mt-3 whitespace-pre-line text-sm leading-relaxed text-slate-300">{document.ExecutiveSummary}</p>
          ) : (
            <p className="mt-3 text-slate-300">
              This document contains {document.Sections.length} section{document.Sections.length === 1 ? '' : 's'} ready to be reviewed and studied in order.
            </p>
          )}
          {document.PedagogicalAudience && (
            <p className="mt-2 text-sm text-slate-400">Audience: {document.PedagogicalAudience}</p>
          )}
          {document.AssessmentQuestionType && (
            <p className="mt-2 text-sm text-slate-400">Assessment: {document.AssessmentQuestionType}</p>
          )}
        </div>

        <div className="mt-8 rounded-2xl border border-white/10 bg-white/[0.02] p-6">
          <h2 className="text-lg font-semibold text-white">{isSpanish ? 'PDF original' : 'Original PDF'}</h2>
          <p className="mt-1 text-sm text-slate-400">
            {isSpanish
              ? 'El documento PDF que originó este curso.'
              : 'The source PDF this course was generated from.'}
          </p>
          {/* 2026-11-18: this PDF is read-only — editing a course is never done by
              replacing this file. Content changes must be made directly on each
              Engram (see the course map / section editor) so the underlying data
              stays consistent and quality-reviewed, instead of a PDF upload silently
              drifting out of sync with what's actually stored for each Engram. */}
          <p className="mt-1 text-xs italic text-slate-500">
            {isSpanish
              ? 'Este PDF es solo de referencia. La edición del curso no se hace reemplazando este PDF — se hace directamente en cada Engram generado, para mantener consistencia y calidad de la información.'
              : 'This PDF is for reference only. Course edits are not made by replacing this PDF — they are made directly on each generated Engram, to keep the information consistent and high quality.'}
          </p>

          {document.SourceDocumentFileName ? (
            <div className="mt-3 flex flex-wrap items-center gap-3">
              <span className="inline-flex items-center gap-2 rounded-lg bg-white/5 px-3 py-2 text-sm text-slate-200">
                <FileText className="h-4 w-4 text-brand-300" />
                {document.SourceDocumentFileName}
              </span>
              <a
                href={getStructuredLearningSourcePdfUrl(documentId!)}
                target="_blank"
                rel="noreferrer"
                className="inline-flex items-center gap-1 rounded-lg bg-indigo-500 px-2.5 py-1.5 text-xs font-semibold text-white hover:bg-indigo-400"
              >
                <FileText className="h-3.5 w-3.5" /> {isSpanish ? 'Ver PDF' : 'View PDF'}
              </a>
              <button
                type="button"
                onClick={() => void handleGenerateCoursePdf()}
                disabled={generatePdfBusy}
                className="inline-flex items-center gap-1 rounded-lg border border-white/10 px-2.5 py-1.5 text-xs font-semibold text-slate-200 hover:border-white/30 disabled:opacity-60"
              >
                <FileText className="h-3.5 w-3.5" />
                {generatePdfBusy
                  ? (isSpanish ? 'Generando...' : 'Generating...')
                  : (isSpanish ? 'Regenerar PDF del contenido' : 'Regenerate PDF from content')}
              </button>
            </div>
          ) : (
            <div className="mt-3">
              <p className="mb-2 text-sm text-slate-400">
                {isSpanish
                  ? 'Este curso todavía no tiene un PDF original adjunto.'
                  : 'This course has no original PDF attached yet.'}
              </p>
              <label className="inline-flex cursor-pointer items-center gap-1 rounded-lg bg-brand-500 px-3 py-2 text-xs font-semibold text-white hover:bg-brand-400">
                <UploadCloud className="h-3.5 w-3.5" />
                {sourcePdfBusy ? (isSpanish ? 'Subiendo...' : 'Uploading...') : (isSpanish ? 'Adjuntar PDF original' : 'Attach original PDF')}
                <input
                  type="file"
                  accept="application/pdf"
                  className="hidden"
                  disabled={sourcePdfBusy}
                  onChange={(e) => {
                    const file = e.target.files?.[0];
                    e.target.value = '';
                    if (file) void handleAttachSourcePdf(file);
                  }}
                />
              </label>
              <button
                type="button"
                onClick={() => void handleGenerateCoursePdf()}
                disabled={generatePdfBusy}
                className="inline-flex items-center gap-1 rounded-lg border border-white/10 px-3 py-2 text-xs font-semibold text-slate-200 hover:border-white/30 disabled:opacity-60"
              >
                <FileText className="h-3.5 w-3.5" />
                {generatePdfBusy
                  ? (isSpanish ? 'Generando...' : 'Generating...')
                  : (isSpanish ? 'Generar PDF del contenido del curso' : 'Generate PDF from course content')}
              </button>
            </div>
          )}

          {sourcePdfError && <p className="mt-2 text-sm text-red-300">{sourcePdfError}</p>}
          {generatePdfError && <p className="mt-2 text-sm text-red-300">{generatePdfError}</p>}
        </div>

        {matchedProcessDocumentId && versionTimeline && (
          <div className="mt-4 rounded-2xl border border-indigo-400/40 bg-slate-900 p-4">
            <div className="flex flex-wrap items-center justify-between gap-3">
              <div className="flex items-center gap-2 text-sm font-semibold text-white">
                <Building2 className="h-5 w-5 text-indigo-300" />
                {isSpanish ? 'Este curso proviene de un proceso de negocio' : 'This course comes from a business process'}
              </div>
              {versionTimeline.Versions.find((v) => v.VersionLabel === versionTimeline.CurrentVersion)?.IsGap && (
                <Link
                  to={`/structured-learning/${documentId}/process-update?processDocumentId=${matchedProcessDocumentId}`}
                  className="inline-flex items-center gap-1.5 rounded-lg bg-amber-500 px-3 py-1.5 text-xs font-bold text-amber-950 hover:bg-amber-400"
                >
                  <RefreshCw className="h-3.5 w-3.5" />
                  {isSpanish ? 'El proceso cambió — Actualizar Engrams' : 'Process changed — Update Engrams'}
                </Link>
              )}
            </div>
            {versionTimeline.Versions.find((v) => v.VersionLabel === versionTimeline.CurrentVersion)?.IsGap && (
              <div className="mt-3 flex flex-wrap items-center gap-2">
                <span className="text-xs text-slate-400">
                  {isSpanish ? 'o, si el cambio fue demasiado profundo para mapear Engram por Engram:' : 'or, if the change was too deep to map Engram-by-Engram:'}
                </span>
                <label className="flex items-center gap-1.5 text-xs text-slate-300">
                  {isSpanish ? 'Idioma del curso:' : 'Course language:'}
                  <select
                    value={regenerateFullLanguageCode}
                    onChange={(e) => setRegenerateFullLanguageCode(e.target.value)}
                    disabled={regeneratingFull}
                    className="rounded-lg border border-white/20 bg-slate-800 px-2 py-1 text-xs text-white disabled:opacity-60"
                  >
                    <option value="es">Español</option>
                    <option value="en">English</option>
                  </select>
                </label>
                <button
                  type="button"
                  onClick={() => void handleRegenerateFullCourse()}
                  disabled={regeneratingFull}
                  className="inline-flex items-center gap-1.5 rounded-lg border border-indigo-400/50 bg-indigo-500/10 px-3 py-1.5 text-xs font-bold text-indigo-200 hover:bg-indigo-500/20 disabled:cursor-not-allowed disabled:opacity-60"
                >
                  {regeneratingFull ? <Loader2 className="h-3.5 w-3.5 animate-spin" /> : <RotateCcw className="h-3.5 w-3.5" />}
                  {regeneratingFull
                    ? (isSpanish ? 'Regenerando…' : 'Regenerating…')
                    : (isSpanish ? 'Regenerar curso completo desde PDF nuevo' : 'Regenerate full course from new PDF')}
                </button>
                {regenerateFullError && <span className="text-xs text-red-300">{regenerateFullError}</span>}
              </div>
            )}
            <div className="mt-3 space-y-2">
              {versionTimeline.Versions.map((v) => {
                const isCurrent = v.VersionLabel === versionTimeline.CurrentVersion;
                return (
                  <div
                    key={v.VersionLabel}
                    className="flex flex-wrap items-center gap-2 rounded-lg bg-white/5 px-3 py-2 text-sm text-white"
                  >
                    <span className="font-semibold">v{v.VersionLabel}</span>
                    {v.IsCreationVersion && (
                      <span className="rounded-full bg-sky-500/90 px-2 py-0.5 text-xs font-bold text-white">
                        {isSpanish ? 'Creado con esta versión' : 'Created with this version'}
                      </span>
                    )}
                    {!v.IsCreationVersion && v.IsIncorporated && (
                      <span className="rounded-full bg-emerald-500/90 px-2 py-0.5 text-xs font-bold text-white">
                        {isSpanish ? 'Ya actualizado' : 'Already updated'}
                      </span>
                    )}
                    {v.IsGap && (
                      <span className="rounded-full bg-red-500/90 px-2 py-0.5 text-xs font-bold text-white">
                        {isSpanish ? 'Gap — no actualizado' : 'Gap — not updated'}
                      </span>
                    )}
                    {isCurrent && (
                      <span className="rounded-full border border-indigo-300 px-2 py-0.5 text-xs font-semibold text-indigo-200">
                        {isSpanish ? 'Versión actual del proceso' : 'Current process version'}
                      </span>
                    )}
                    {v.ArchivedAtUtc && (
                      <span className="text-xs text-slate-300">{new Date(v.ArchivedAtUtc).toLocaleDateString()}</span>
                    )}
                    <a
                      href={isCurrent
                        ? getProcessDocumentPdfUrl(matchedProcessDocumentId, effectiveTenantId)
                        : getProcessDocumentVersionPdfUrl(matchedProcessDocumentId, v.VersionLabel, effectiveTenantId)}
                      target="_blank"
                      rel="noreferrer"
                      className="ml-auto inline-flex items-center gap-1 rounded-lg bg-indigo-500 px-2.5 py-1 text-xs font-semibold text-white hover:bg-indigo-400"
                    >
                      <FileText className="h-3.5 w-3.5" /> {isSpanish ? 'Ver PDF' : 'View PDF'}
                    </a>
                  </div>
                );
              })}
            </div>
          </div>
        )}

        <div className="mt-8 rounded-2xl border border-white/10 bg-white/[0.02] p-6">
          <h3 className="text-lg font-semibold text-white">{t('structuredLearningDetail.classificationTitle')}</h3>
          <p className="mt-1 text-sm text-slate-400">{t('structuredLearningDetail.classificationSubtitle')}</p>

          {/* Mode Switch Cards */}
          <div className="mt-4 grid grid-cols-1 gap-3 sm:grid-cols-2">
            <button
              type="button"
              onClick={() => setClassificationType('enterprise')}
              className={`flex items-start gap-3 rounded-xl border p-4 text-left transition-all ${
                classificationType === 'enterprise'
                  ? 'border-brand-400 bg-brand-500/10 text-white shadow-lg shadow-brand-500/10'
                  : 'border-white/10 bg-white/[0.02] text-slate-400 hover:border-white/20 hover:bg-white/[0.04]'
              }`}
            >
              <div className="flex h-9 w-9 shrink-0 items-center justify-center rounded-lg bg-brand-500/20 text-brand-300">
                <Building2 className="h-4 w-4" />
              </div>
              <div>
                <p className="font-semibold text-white">{t('newStructuredLearning.enterpriseCourseTitle')}</p>
                <p className="mt-0.5 text-xs text-slate-400">{t('newStructuredLearning.enterpriseCourseDesc')}</p>
              </div>
            </button>

            <button
              type="button"
              onClick={() => !classificationLocked && setClassificationType('academic')}
              disabled={classificationLocked}
              title={classificationLocked ? (isSpanish ? 'Este curso ya está vinculado a una Skill empresarial y no se puede cambiar a Académico' : 'This course is already linked to an enterprise Skill and cannot be switched to Academic') : undefined}
              className={`flex items-start gap-3 rounded-xl border p-4 text-left transition-all ${
                classificationLocked
                  ? 'cursor-not-allowed border-white/5 bg-white/[0.01] text-slate-600 opacity-50'
                  : classificationType === 'academic'
                  ? 'border-cyan-400 bg-cyan-500/10 text-white shadow-lg shadow-cyan-500/10'
                  : 'border-white/10 bg-white/[0.02] text-slate-400 hover:border-white/20 hover:bg-white/[0.04]'
              }`}
            >
              <div className="flex h-9 w-9 shrink-0 items-center justify-center rounded-lg bg-cyan-500/20 text-cyan-300">
                <GraduationCap className="h-4 w-4" />
              </div>
              <div>
                <p className="font-semibold text-white">{t('newStructuredLearning.academicCourseTitle')}</p>
                <p className="mt-0.5 text-xs text-slate-400">{t('newStructuredLearning.academicCourseDesc')}</p>
              </div>
            </button>
          </div>

          {/* ENTERPRISE CLASSIFICATION FORM */}
          {classificationType === 'enterprise' && (
            <div className="mt-5 space-y-4 rounded-xl border border-brand-500/20 bg-brand-500/[0.03] p-4">
              <div>
                <label className="mb-2 block text-xs font-medium text-slate-400">{t('newStructuredLearning.filterSkillsLabel')}</label>
                <div className="flex flex-wrap gap-2">
                  {[
                    { id: 'job-skills', label: t('newStructuredLearning.categoryFilterTechnical') },
                    { id: 'soft-skills', label: t('newStructuredLearning.categoryFilterSoft') },
                    { id: 'department-processes', label: t('newStructuredLearning.categoryFilterDept') },
                    { id: 'hr-processes', label: t('newStructuredLearning.categoryFilterHR') },
                  ].map((cat) => (
                    <button
                      key={cat.id}
                      type="button"
                      disabled={classificationLocked}
                      onClick={() => !classificationLocked && setSelectedCategory(cat.id)}
                      className={`rounded-full px-3 py-1 text-xs font-medium transition-colors ${
                        classificationLocked
                          ? 'cursor-not-allowed border border-transparent bg-white/5 text-slate-600 opacity-50'
                          : selectedCategory === cat.id
                          ? 'bg-brand-500/20 text-brand-300 border border-brand-400/40'
                          : 'bg-white/5 text-slate-400 hover:bg-white/10 hover:text-white border border-transparent'
                      }`}
                    >
                      {cat.label}
                    </button>
                  ))}
                </div>
              </div>

              <div>
                <label className="mb-1.5 block text-xs font-medium text-slate-300">
                  {t('newStructuredLearning.companyCatalogSkillLabel')}
                </label>
                <SearchableCombobox
                  value={selectedTargetSkill}
                  onChange={(val) => setSelectedTargetSkill(val)}
                  disabled={classificationLocked}
                  onSelect={(option) => {
                    const skill = allCompanySkills.find((s) => s.SkillId === option.id || s.Name === option.label);
                    if (skill) {
                      setSelectedTargetSkill(skill.Name);
                      setSelectedCategory(skill.Category);
                    }
                  }}
                  options={allCompanySkills
                    .filter((s) => !selectedCategory || s.Category === selectedCategory)
                    .map((s) => ({
                      id: s.SkillId,
                      label: s.Name,
                      meta: getCategoryBadgeText(s.Category),
                    }))}
                  placeholder={t('newStructuredLearning.companyCatalogSkillPlaceholder')}
                  emptyOptionsText={t('newStructuredLearning.companyCatalogSkillEmpty')}
                />
              </div>

              <div className="flex items-center gap-2 text-xs font-medium text-emerald-400">
                <Check className="h-4 w-4" />
                <span>{t('newStructuredLearning.domainSubjectNotRequired')}</span>
              </div>
            </div>
          )}

          {/* ACADEMIC CLASSIFICATION FORM */}
          {classificationType === 'academic' && (
            <div className="mt-5 flex flex-wrap items-end gap-3">
              <label className="min-w-64 flex-1 text-sm text-slate-300">
                {t('structuredLearningDetail.domainSubjectLabel')}
                <select
                  value={selectedSubjectId}
                  onChange={(event) => handleSubjectChange(event.target.value)}
                  className="input mt-2"
                >
                  <option value="">{t('structuredLearningDetail.unassigned')}</option>
                  {subjects.map((subject) => (
                    <option key={subject.SubjectId} value={subject.SubjectId}>
                      {subject.Name}
                    </option>
                  ))}
                </select>
              </label>
              <label className="min-w-64 flex-1 text-sm text-slate-300">
                {t('structuredLearningDetail.domainTypeLabel')}
                <select
                  value={selectedTopicId}
                  onChange={(event) => setSelectedTopicId(event.target.value)}
                  className="input mt-2"
                >
                  <option value="">{t('structuredLearningDetail.unassigned')}</option>
                  {topics.map((topic) => (
                    <option key={topic.StructuredLearningTopicId} value={topic.StructuredLearningTopicId}>
                      {topic.Name}
                    </option>
                  ))}
                </select>
              </label>
            </div>
          )}

          <div className="mt-5 flex items-center gap-3">
            {classificationLocked ? (
              <span className="flex items-center gap-2 text-xs font-medium text-slate-500">
                <Check className="h-4 w-4 text-emerald-500" />
                {isSpanish ? 'Clasificación bloqueada: este curso ya está vinculado a una Skill empresarial.' : 'Classification locked: this course is already linked to an enterprise Skill.'}
              </span>
            ) : (
              <button
                type="button"
                onClick={handleSaveClassification}
                disabled={classificationBusy}
                className="rounded-xl bg-brand-500 px-4 py-2.5 text-sm font-medium text-white hover:bg-brand-400 disabled:cursor-not-allowed disabled:opacity-60"
              >
                {classificationBusy ? t('structuredLearningDetail.updating') : t('structuredLearningDetail.update')}
              </button>
            )}
            {classificationMessage && <span className="text-sm text-slate-300">{classificationMessage}</span>}
          </div>
        </div>

        {(() => {
          const totalSections = document.Sections.length;
          const pendingSections = document.Sections.filter((s) => s.PedagogyStatus !== 'Completed').length;
          const isExtractionRunningHere = extractionRun?.Stage === 'Running';
          if (isExtractionRunningHere) {
            // Step 2 (extraction/knowledge-graph build) hasn't finished yet —
            // show its own progress instead of the "needs pedagogy" banner
            // below, which would otherwise be misleading (and whose
            // "Continue generating"/"Restart" actions aren't safe to run
            // while Step 2 is still writing to these same Sections rows).
            return (
              <div className="mt-8 flex items-center gap-3 rounded-xl border border-sky-400/30 bg-sky-500/10 px-5 py-3 text-sm text-sky-100">
                <Loader2 className="h-4 w-4 flex-none animate-spin text-sky-400" />
                <div className="min-w-0 flex-1">
                  <span>
                    Extraction still in progress — {extractionRun?.CurrentStepDescription || 'processing sections'}
                    {extractionRun?.TotalSections != null && extractionRun?.CompletedSections != null
                      ? ` (${extractionRun.CompletedSections}/${extractionRun.TotalSections})`
                      : ''}
                  </span>
                </div>
              </div>
            );
          }
          const isRunningHere = pedagogyRun?.Stage === 'Running';
          if (isRunningHere) {
            const targetCount = pedagogyRun?.TotalSections ?? (pendingSections > 0 ? pendingSections : totalSections);
            const doneCount = pedagogyRun?.CompletedSections ?? 0;
            const isRangeRedo = pedagogyRun?.FromEngramNumber != null || pedagogyRun?.ToEngramNumber != null;
            const rangeFrom = pedagogyRun?.FromEngramNumber ?? 1;
            const rangeTo = pedagogyRun?.ToEngramNumber ?? totalSections;
            const activeTitles = pedagogyRun?.ActiveSectionTitles ?? [];
            return (
              <div className="mt-8 flex items-center gap-3 rounded-xl border border-emerald-400/30 bg-emerald-500/10 px-5 py-3 text-sm text-emerald-100">
                <Loader2 className="h-4 w-4 flex-none animate-spin text-emerald-400" />
                <div className="min-w-0 flex-1">
                  <span>
                    {isRangeRedo
                      ? `Redoing engrams ${rangeFrom} to ${rangeTo}… ${doneCount}/${targetCount} done`
                      : `Generating pedagogy… ${doneCount}/${targetCount} remaining sections done`}
                  </span>
                  <p className="mt-0.5 truncate text-xs font-medium text-white/90">
                    {activeTitles.length > 0
                      ? (isSpanish
                          ? `Generando Engram${activeTitles.length > 1 ? 's' : ''}: ${activeTitles.join(', ')}`
                          : `Generating Engram${activeTitles.length > 1 ? 's' : ''}: ${activeTitles.join(', ')}`)
                      : (isSpanish
                          ? 'Preparando el siguiente Engram…'
                          : 'Preparing the next Engram…')}
                  </p>
                </div>
                <button
                  type="button"
                  onClick={handleRefreshPedagogyRun}
                  disabled={pedagogyRefreshing}
                  title={isSpanish ? 'Actualizar estado' : 'Refresh status'}
                  className="flex-none rounded-lg border border-emerald-400/30 p-1.5 text-emerald-100 transition hover:bg-emerald-500/20 disabled:opacity-50"
                >
                  <RefreshCw className={`h-4 w-4 ${pedagogyRefreshing ? 'animate-spin' : ''}`} />
                </button>
              </div>
            );
          }
          if (totalSections > 0 && pendingSections > 0) {
            return (
              <div className="mt-8 flex flex-wrap items-center gap-3 rounded-xl border border-amber-400/30 bg-amber-500/10 px-5 py-3 text-sm text-amber-100">
                <span>
                  {pendingSections} of {totalSections} sections still need pedagogy content.
                </span>
                <button
                  type="button"
                  onClick={handleResumePedagogy}
                  disabled={pedagogyStarting}
                  className="inline-flex items-center gap-2 rounded-lg bg-amber-500 px-3 py-1.5 text-xs font-semibold text-slate-950 hover:bg-amber-400 disabled:cursor-not-allowed disabled:opacity-60"
                >
                  <Sparkles className="h-3.5 w-3.5" />
                  {pedagogyStarting ? 'Starting…' : 'Continue generating'}
                </button>
                <button
                  type="button"
                  onClick={openRestartModal}
                  className="inline-flex items-center gap-2 rounded-lg border border-amber-400/40 bg-transparent px-3 py-1.5 text-xs font-semibold text-amber-100 hover:bg-amber-500/10"
                >
                  <RotateCcw className="h-3.5 w-3.5" />
                  Restart engrams…
                </button>
                {pedagogyError && <span className="text-red-300">{pedagogyError}</span>}
              </div>
            );
          }
          return null;
        })()}

        <div className="mt-8 flex flex-wrap gap-3">
          <button
            type="button"
            onClick={() => navigate(`/structured-learning/${document.StructuredLearningDocumentId}/course`)}
            className="inline-flex items-center gap-2 rounded-xl bg-brand-500 px-5 py-3 font-medium text-white shadow-lg shadow-brand-500/20 transition hover:bg-brand-400"
          >
            <BookOpen className="h-4 w-4" /> View course
          </button>
          <button
            type="button"
            onClick={() => setShowDeleteModal(true)}
            disabled={deleting}
            className="inline-flex items-center gap-2 rounded-xl border border-red-500/30 bg-red-500/10 px-5 py-3 font-medium text-red-200 transition hover:border-red-400/60 hover:bg-red-500/15 disabled:cursor-not-allowed disabled:opacity-60"
          >
            <Trash2 className="h-4 w-4" />
            {deleting ? 'Deleting...' : 'Delete course'}
          </button>
          <button
            type="button"
            onClick={openRestartModal}
            disabled={pedagogyRun?.Stage === 'Running'}
            className="inline-flex items-center gap-2 rounded-xl border border-white/10 bg-white/[0.03] px-5 py-3 font-medium text-slate-200 transition hover:border-white/20 hover:bg-white/[0.06] disabled:cursor-not-allowed disabled:opacity-40"
          >
            <RotateCcw className="h-4 w-4" /> Restart engrams…
          </button>
          <button
            type="button"
            onClick={handleVerifyKnowledgeFacts}
            disabled={checkingFacts}
            className="inline-flex items-center gap-2 rounded-xl border border-white/10 bg-white/[0.03] px-5 py-3 font-medium text-slate-200 transition hover:border-white/20 hover:bg-white/[0.06] disabled:cursor-not-allowed disabled:opacity-40"
          >
            {checkingFacts ? <Loader2 className="h-4 w-4 animate-spin" /> : <Sparkles className="h-4 w-4" />}
            {checkingFacts ? 'Verificando…' : 'Verificar Knowledge Facts'}
          </button>
          <Link
            to="/"
            className="inline-flex items-center gap-2 rounded-xl border border-white/10 bg-white/[0.03] px-5 py-3 font-medium text-slate-200 transition hover:border-white/20 hover:bg-white/[0.06]"
          >
            <ArrowLeft className="h-4 w-4" /> Keep browsing catalog
          </Link>
        </div>

        {sectionsMissingFacts && (
          sectionsMissingFacts.length > 0 ? (
            <div className="mt-4 flex flex-col gap-3 rounded-2xl border border-amber-400/40 bg-amber-500/10 p-4 sm:flex-row sm:items-center sm:justify-between">
              <p className="text-sm text-amber-100">
                <strong>{sectionsMissingFacts.length}</strong> Engram{sectionsMissingFacts.length === 1 ? '' : 's'} sin Knowledge Facts generados. La Pedagogía usará solo el texto base para {sectionsMissingFacts.length === 1 ? 'ese Engram' : 'esos Engrams'} hasta que se generen.
              </p>
              <button
                type="button"
                onClick={handleFixAllMissingFacts}
                disabled={fixingAllFacts}
                className="inline-flex flex-shrink-0 items-center justify-center gap-1.5 rounded-xl border border-amber-400/50 bg-amber-500/20 px-4 py-2 text-xs font-semibold text-amber-100 hover:bg-amber-500/30 disabled:cursor-not-allowed disabled:opacity-60"
              >
                {fixingAllFacts ? (
                  <>
                    <Loader2 className="h-3.5 w-3.5 animate-spin" />
                    Arreglando {fixAllProgress ? `${fixAllProgress.done}/${fixAllProgress.total}` : '…'}
                  </>
                ) : (
                  <>Arreglarlos todos</>
                )}
              </button>
            </div>
          ) : (
            <div className="mt-4 rounded-2xl border border-emerald-400/30 bg-emerald-500/10 p-4 text-sm text-emerald-100">
              Todos los Engrams tienen Knowledge Facts generados.
            </div>
          )
        )}

        {showRestartModal && (
          <div
            className="fixed inset-0 z-50 flex items-center justify-center bg-black/60 p-4 backdrop-blur-sm"
            onClick={closeRestartModal}
          >
            <div
              className="max-h-[85vh] w-full max-w-lg overflow-y-auto rounded-2xl border border-white/10 bg-slate-950 p-6 shadow-2xl"
              onClick={(e) => e.stopPropagation()}
            >
              <div className="flex items-start justify-between gap-3">
                <div>
                  <h2 className="text-lg font-semibold text-white">Restart engrams</h2>
                  <p className="mt-1 text-sm text-slate-400">
                    Regenerates every section from scratch — or just a chosen range below — the old cards,
                    illustrations, hypothesis answers and assessment/recall history for each engram are deleted and
                    replaced atomically.
                  </p>
                </div>
                <button onClick={closeRestartModal} className="rounded-full p-1 text-slate-400 hover:bg-white/10 hover:text-white" aria-label="Close">
                  <X className="h-5 w-5" />
                </button>
              </div>

              <div className="mt-5 space-y-4">
                <div>
                  <label className="mb-1.5 block text-xs font-medium text-slate-400">Language</label>
                  <select
                    value={restartLanguage}
                    onChange={(e) => setRestartLanguage(e.target.value as 'es' | 'en')}
                    className="input"
                  >
                    <option value="es">Español</option>
                    <option value="en">English</option>
                  </select>
                </div>

                <div>
                  <label className="mb-1.5 block text-xs font-medium text-slate-400">Engram range (optional)</label>
                  <div className="flex items-center gap-2">
                    <input
                      type="number"
                      min={1}
                      value={restartFromEngram}
                      onChange={(e) => setRestartFromEngram(e.target.value)}
                      placeholder="From (e.g. 1)"
                      className="input"
                    />
                    <span className="text-slate-500">to</span>
                    <input
                      type="number"
                      min={1}
                      value={restartToEngram}
                      onChange={(e) => setRestartToEngram(e.target.value)}
                      placeholder="To (e.g. 10)"
                      className="input"
                    />
                  </div>
                  <p className="mt-1 text-[11px] text-slate-500">Leave both blank to restart every engram in the course.</p>
                </div>

                <div>
                  <label className="mb-1.5 block text-xs font-medium text-slate-400">Recall cards</label>
                  <select
                    value={restartRecallGenerationMode}
                    onChange={(e) => setRestartRecallGenerationMode(e.target.value as 'Static' | 'Dynamic')}
                    className="input"
                  >
                    <option value="Static">Static (pre-generated image + question per card, graded instantly by voice)</option>
                    <option value="Dynamic">Dynamic (the AI agent improvises each question live)</option>
                  </select>
                  <p className="mt-1 text-[11px] text-slate-500">
                    Switching this here saves it to the course before restarting, so the new cards are
                    actually generated in the mode you pick — not just whatever mode the course already had.
                  </p>
                </div>

                <div>
                  <label className="mb-1.5 block text-xs font-medium text-slate-400">Learn narration</label>
                  <select
                    value={restartUseScenedLecture ? 'scenes' : 'single'}
                    onChange={(e) => setRestartUseScenedLecture(e.target.value === 'scenes')}
                    className="input"
                  >
                    <option value="single">Single illustration (1 image + full lecture audio, fast)</option>
                    <option value="scenes">Synced scenes (image + audio per scene, up to 6x slower)</option>
                  </select>
                  <p className="mt-1 text-[11px] text-slate-500">
                    Switching this here saves it to the course before restarting, so the new Learn step
                    actually uses the option you pick here, not whatever the course already had.
                  </p>
                </div>

                <div className="space-y-3 rounded-xl border border-white/10 bg-white/[0.02] p-3">
                  <label className="block text-xs font-medium text-slate-400">Company logo / reference image (optional)</label>
                  {restartImagePreviewUrl ? (
                    <div className="flex items-center gap-3">
                      <img src={restartImagePreviewUrl} alt="reference" className="h-16 w-16 rounded-lg object-cover" />
                      <div className="min-w-0 flex-1">
                        <p className="truncate text-sm text-slate-300">{restartImageFile?.name}</p>
                        <button
                          type="button"
                          onClick={() => {
                            if (restartImagePreviewUrl) URL.revokeObjectURL(restartImagePreviewUrl);
                            setRestartImagePreviewUrl(null);
                            setRestartImageFile(null);
                          }}
                          className="mt-1 text-xs font-medium text-brand-400 hover:text-brand-300"
                        >
                          Remove
                        </button>
                      </div>
                    </div>
                  ) : (
                    <label className="flex w-full cursor-pointer items-center justify-center gap-2 rounded-lg border border-dashed border-white/15 py-3 text-sm text-slate-400 hover:border-white/25 hover:text-slate-300">
                      <UploadCloud className="h-4 w-4" />
                      Upload logo / reference image
                      <input
                        type="file"
                        accept="image/png,image/jpeg,image/webp"
                        className="hidden"
                        onChange={(e) => {
                          const file = e.target.files?.[0] ?? null;
                          setRestartImageFile(file);
                          setRestartImagePreviewUrl((prev) => {
                            if (prev) URL.revokeObjectURL(prev);
                            return file ? URL.createObjectURL(file) : null;
                          });
                        }}
                      />
                    </label>
                  )}
                  {restartImageFile && (
                    <div>
                      <label className="mb-1.5 block text-xs font-medium text-slate-400">How should this image be used?</label>
                      <textarea
                        value={restartImageInstruction}
                        onChange={(e) => setRestartImageInstruction(e.target.value)}
                        rows={2}
                        placeholder="e.g. use this exact logo on clothing/signage in every illustration"
                        className="input w-full"
                      />
                    </div>
                  )}
                </div>

                {restartError && (
                  <div className="rounded-xl border border-red-500/20 bg-red-500/5 p-3 text-sm text-red-300">{restartError}</div>
                )}

                <button
                  type="button"
                  onClick={handleRestartFromFirstEngram}
                  disabled={restarting}
                  className="flex w-full items-center justify-center gap-2 rounded-xl bg-gradient-to-r from-brand-500 to-accent-500 px-5 py-3 text-sm font-semibold text-white shadow-lg shadow-brand-500/25 transition-transform enabled:hover:scale-[1.02] disabled:cursor-not-allowed disabled:opacity-40"
                >
                  <RotateCcw className="h-4 w-4" />
                  {restarting
                    ? 'Starting…'
                    : restartFromEngram.trim() || restartToEngram.trim()
                    ? 'Restart selected engrams now'
                    : 'Restart all sections now'}
                </button>
              </div>
            </div>
          </div>
        )}

        <div className="mt-8 rounded-2xl border border-white/10 bg-white/[0.02] p-6">
          <h3 className="text-lg font-semibold text-white">{t('structuredLearningVisibility.title')}</h3>
          <p className="mt-1 text-sm text-slate-400">{t('structuredLearningVisibility.description')}</p>

          <div className="mt-5 grid gap-3 sm:grid-cols-2">
            <label className="flex cursor-pointer items-start gap-3 rounded-xl border border-white/10 bg-white/[0.03] p-4">
              <input
                type="checkbox"
                checked={visibility.isGlobal}
                onChange={(event) => setVisibility((current) => ({ ...current, isGlobal: event.target.checked }))}
                className="mt-1 h-4 w-4 accent-cyan-400"
              />
              <span>
                <span className="block font-medium text-white">{t('structuredLearningVisibility.global')}</span>
                <span className="mt-1 block text-sm text-slate-400">{t('structuredLearningVisibility.globalHint')}</span>
              </span>
            </label>
            <label className="flex cursor-pointer items-start gap-3 rounded-xl border border-white/10 bg-white/[0.03] p-4">
              <input
                type="checkbox"
                checked={visibility.isPublished}
                onChange={(event) => setVisibility((current) => ({ ...current, isPublished: event.target.checked }))}
                className="mt-1 h-4 w-4 accent-emerald-400"
              />
              <span>
                <span className="block font-medium text-white">{t('structuredLearningVisibility.published')}</span>
                <span className="mt-1 block text-sm text-slate-400">{t('structuredLearningVisibility.publishedHint')}</span>
              </span>
            </label>
            <label className="flex cursor-pointer items-start gap-3 rounded-xl border border-white/10 bg-white/[0.03] p-4">
              <input
                type="checkbox"
                checked={visibility.showKnowledgeGraphToLearners}
                onChange={(event) => setVisibility((current) => ({ ...current, showKnowledgeGraphToLearners: event.target.checked }))}
                className="mt-1 h-4 w-4 accent-violet-400"
              />
              <span>
                <span className="block font-medium text-white">{t('structuredLearningVisibility.showKnowledgeGraph')}</span>
                <span className="mt-1 block text-sm text-slate-400">{t('structuredLearningVisibility.showKnowledgeGraphHint')}</span>
              </span>
            </label>
          </div>

          <div className="mt-4 flex flex-wrap items-center gap-3">
            <button
              type="button"
              onClick={handleSaveVisibility}
              disabled={visibilityBusy}
              className="rounded-xl bg-brand-500 px-4 py-2.5 text-sm font-medium text-white transition hover:bg-brand-400 disabled:cursor-not-allowed disabled:opacity-60"
            >
              {visibilityBusy ? t('structuredLearningVisibility.saving') : t('structuredLearningVisibility.save')}
            </button>
            {visibilityMessage && <span className="text-sm text-slate-300">{visibilityMessage}</span>}
          </div>
        </div>

        <div className="mt-8 rounded-2xl border border-white/10 bg-white/[0.02] p-6">
          <h3 className="text-lg font-semibold text-white">Add to program</h3>

          {memberships.length > 0 && (
            <div className="mt-3 flex flex-wrap gap-2">
              {memberships.map((membership) => (
                <span
                  key={membership.ProgramId}
                  className="inline-flex items-center gap-2 rounded-full border border-white/10 bg-white/[0.03] py-1.5 pl-3 pr-1.5 text-sm text-slate-200"
                >
                  <Link to={`/programs/${membership.ProgramId}`} className="hover:text-white">
                    {membership.ProgramName}
                    {membership.SortOrder ? ` (#${membership.SortOrder})` : ''}
                  </Link>
                  <button
                    type="button"
                    onClick={() => handleRemoveFromProgram(membership.ProgramId)}
                    className="inline-flex items-center gap-1 rounded-full border border-red-500/20 bg-red-500/5 px-2 py-1 text-[11px] font-medium text-red-200 transition hover:border-red-400/50 hover:bg-red-500/10"
                    aria-label={`Delete ${membership.ProgramName}`}
                  >
                    <Trash2 className="h-3.5 w-3.5" />
                    Delete
                  </button>
                </span>
              ))}
            </div>
          )}

          <div className="mt-4 flex flex-col gap-3 sm:flex-row sm:items-center">
            <select
              value={selectedProgramId}
              onChange={(e) => setSelectedProgramId(e.target.value)}
              className="input w-auto min-w-[260px] max-w-sm"
            >
              <option value="">Select a program</option>
              {programs
                .filter((program) => !memberships.some((m) => m.ProgramId === program.ProgramId))
                .filter((program) => !effectiveTenantId || !program.TenantId || program.TenantId.toLowerCase() === effectiveTenantId.toLowerCase())
                .map((program) => (
                  <option key={program.ProgramId} value={program.ProgramId}>
                    {program.Name}
                  </option>
                ))}
            </select>

            <button
              type="button"
              onClick={handleAddToProgram}
              disabled={!selectedProgramId || linkBusy}
              className="inline-flex items-center justify-center gap-2 rounded-xl bg-brand-500 px-4 py-2.5 font-medium text-white transition hover:bg-brand-400 disabled:cursor-not-allowed disabled:opacity-50"
            >
              <Plus className="h-4 w-4" />
              {linkBusy ? 'Saving...' : 'Add to program'}
            </button>
          </div>

          {linkError && <p className="mt-3 text-sm text-red-300">{linkError}</p>}
        </div>
      </div>

      {showDeleteModal && (
        <DeleteCapabilityModal
          capabilityName={document.DocumentName}
          capabilityId={document.StructuredLearningDocumentId}
          onConfirm={handleDeleteDocument}
          onCancel={() => setShowDeleteModal(false)}
        />
      )}

      {showFichaTecnicaModal && (
        <FichaTecnicaModal document={document} onClose={() => setShowFichaTecnicaModal(false)} />
      )}
    </div>
  );
}

function getCategoryBadgeText(category: string): string {
  switch (category) {
    case 'job-skills':
      return 'Técnica';
    case 'soft-skills':
      return 'Blanda';
    case 'department-processes':
      return 'Proceso Dpto';
    case 'hr-processes':
      return 'Proceso RRHH';
    default:
      return category;
  }
}

function getCategoryLabel(category: string | null | undefined, t: (key: string) => string): string {
  if (!category) return '';
  switch (category) {
    case 'job-skills':
      return t('newStructuredLearning.categoryFilterTechnical');
    case 'soft-skills':
      return t('newStructuredLearning.categoryFilterSoft');
    case 'department-processes':
      return t('newStructuredLearning.categoryFilterDept');
    case 'hr-processes':
      return t('newStructuredLearning.categoryFilterHR');
    default:
      return category;
  }
}

function InfoCard({ icon: Icon, label, value }: { icon: typeof Layers; label: string; value: string | number }) {
  return (
    <div className="rounded-2xl border border-white/10 bg-white/[0.02] p-4">
      <div className="flex items-center gap-2 text-slate-400">
        <Icon className="h-4 w-4" />
        <span className="text-xs uppercase tracking-wide">{label}</span>
      </div>
      <div className="mt-3 text-xl font-semibold text-white">{value}</div>
    </div>
  );
}
