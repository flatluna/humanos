import { useEffect, useMemo, useRef, useState, type ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import { useNavigate, useSearchParams } from 'react-router-dom';
import {
  ArrowLeft,
  ArrowRight,
  Building2,
  CheckCircle2,
  FileText,
  Globe,
  GraduationCap,
  MessageSquareText,
  RefreshCw,
  Sparkles,
  Trash2,
  Settings,
  Lightbulb,
  BookOpenText,
  Briefcase,
  RotateCcw,
  ClipboardCheck,
  Download,
  X,
  AlertTriangle,
  PencilLine,
  Wrench,
} from 'lucide-react';
import {
  startStructuredLearningExtraction,
  type StructuredLearningAssessmentQuestionType,
  type StructuredLearningGenerationMode,
  type StructuredLearningExtractionRunStatus,
} from '../lib/api/structuredLearningApi';
import {
  readFileAsBase64,
  DEFAULT_STUDIO_TENANT_ID,
  previewCapabilityOutline,
  refineOutlineTitles,
  generateOutlinePreviewPdf,
  optimizeOutline,
  type CapabilityOutlineChapter,
  type CapabilityOutlineNode,
  type CapabilityOutlineSource,
  type CapabilityOutlineCoverageReport,
  type DocumentTypeName,
  type OptimizeOutlineResponse,
} from '../lib/api/pdfPipelineApi';
import { getSubjects, type Subject } from '../lib/api/subjectsApi';
import { getStructuredLearningTopics, type StructuredLearningTopic } from '../lib/api/structuredLearningTopicsApi';
import { getSkills, replaceSkillDocument, type SkillDto } from '../lib/api/skillsApi';
import StepIndicator from '../components/StepIndicator';
import TypeOptionCard from '../components/TypeOptionCard';
import FileDropzone from '../components/FileDropzone';
import SearchableCombobox from '../components/SearchableCombobox';
import { useAuth } from '../auth/AuthContext';
import EngramImprovementModal from '../components/EngramImprovementModal';

const STEPS_KEY = 'newStructuredLearning.steps';

/** Minimal shape of HumanOS Enterprise's `GET /process-documents/{id}` response that this page
 * reads — raw snake_case wire keys (see backend's ProcessDocumentStructure, which overrides the
 * default camelCase naming via explicit JsonPropertyName attributes), fetched directly instead of
 * through httpClient's apiGet so its camelCase-to-PascalCase conversion doesn't mangle them. */
interface ProcessDocumentStructureRaw {
  chapters?: Array<{
    chapter_number?: string;
    title?: string;
    description?: string;
    steps?: Array<{
      step_number?: string;
      step_name?: string;
      source_content?: string;
      step_images?: Array<{ data_url?: string }>;
    }>;
  }>;
}

function getCategoryBadgeText(category: string): string {
  switch (category) {
    case 'job-skills':
      return 'Habilidades Técnicas';
    case 'soft-skills':
      return 'Habilidades Blandas';
    case 'department-processes':
      return 'Procesos de Departamento';
    case 'hr-processes':
      return 'Procesos de RRHH';
    default:
      return category;
  }
}

/** (2026-11-26) Pulls the real filename out of a `Content-Disposition:
 * inline; filename="whatever.pdf"` header value. Returns null when the
 * header is missing/unparseable (e.g. CORS stripped it) so the caller can
 * fall back to its own best guess instead of showing `null`. */
function extractFileNameFromContentDisposition(headerValue: string | null): string | null {
  if (!headerValue) return null;
  const match = /filename\*?=(?:UTF-8''|")?([^";]+)"?/i.exec(headerValue);
  return match ? decodeURIComponent(match[1].replace(/"$/, '')) : null;
}

/**
 * Studio's THIRD course-creation method (2026-08-10), Step 2 only so far:
 * new, standalone page — mirrors NewCapabilityPage.tsx's exact 5 steps
 * (Basic info / Material type / Upload content / Review / Learning path
 * design) visually, but is a SEPARATE component that never touches
 * NewCapabilityPage.tsx/NewTraditionalCoursePage.tsx. Calls the new
 * structuredLearningApi endpoints instead of the Graph/Traditional ones.
 */
export default function NewStructuredLearningPage() {
  const { t } = useTranslation();
  const navigate = useNavigate();
  const { user } = useAuth();
  const effectiveTenantId = user?.tenantId ?? DEFAULT_STUDIO_TENANT_ID;
  // Tec de Monterrey demo partnership (2026-11-30): greets professors from
  // this tenant at the top of the course-authoring wizard so they know this
  // flow is their own content-creation tool, not a generic internal page.
  const isTecDeMonterrey = /tecnol[oó]gico de monterrey|\bitesm\b/i.test(user?.tenantName ?? '');

  const [step, setStep] = useState(1);

  const [documentName, setDocumentName] = useState('');
  const [authorName, setAuthorName] = useState('');
  const [contentOwnershipDisclosureAccepted, setContentOwnershipDisclosureAccepted] = useState(false);
  const [languageCode, setLanguageCode] = useState<'es' | 'en'>('es');

  // Step 1 config (2026-08-14): domain/subject + career-skill linking and
  // initial pedagogy defaults — same fields/conventions as NewCapabilityPage,
  // now available up front instead of only after Step 2 extraction.
  const isCompanyAccount = !!user?.tenantId;
  // Enterprise (corporate-employee) launches must never offer the Academic/
  // General course type — that path is for K-12/university content only
  // (2026-11-04, same rule as the "New Academic Learning" sidebar button).
  const isEnterpriseSource = user?.sourceAppType === 'Enterprise';
  // University launches (sourceAppType "University", 2026-11-08) have a
  // tenantId like Enterprise does, but must only offer the Academic course
  // type — the "enterprise skill course" path doesn't apply to universities.
  const isUniversitySource = user?.sourceAppType === 'University';
  // Global/personal visibility (2026-08-19) — same convention as
  // NewCapabilityPage's isGlobal: defaults to false (Personal/tenant-only).
  const [isGlobal, setIsGlobal] = useState(false);
  const [subjects, setSubjects] = useState<Subject[]>([]);
  const [subjectId, setSubjectId] = useState<string>('');
  const [topics, setTopics] = useState<StructuredLearningTopic[]>([]);
  const [topicId, setTopicId] = useState<string>('');
  const [pedagogicalAudience, setPedagogicalAudience] = useState<'Standard' | 'YoungLearner'>('Standard');
  // Content depth — L100 (foundational) / L200 (intermediate) / L300
  // (advanced), same convention Microsoft Learn uses for course levels.
  // No longer selectable in the UI (removed 2026-11-03, confusing for
  // authors); fixed at L200 (intermediate) as a sensible default.
  const courseLevel: 'L100' | 'L200' | 'L300' = 'L200';
  const [maxDeepDiveCardsPerNode] = useState<number>(1);
  // Designer-controlled Learn-step illustration toggle (2026-10-30) — scened
  // (multi image+audio per lecture) is visually richer but up to 6x slower
  // to generate; defaults OFF for new courses so generation stays fast.
  const [useScenedLecture, setUseScenedLecture] = useState(false);
  const [includeProductionStep, setIncludeProductionStep] = useState(true);
  const [includeHypothesisStep, setIncludeHypothesisStep] = useState(true);
  const [includeRecallStep, setIncludeRecallStep] = useState(true);
  const [recallItemsRequired, setRecallItemsRequired] = useState('1');
  const [includeAssessmentStep, setIncludeAssessmentStep] = useState(true);
  const [assessmentQuestionType, setAssessmentQuestionType] = useState<StructuredLearningAssessmentQuestionType>('MultipleChoice');
  const [assessmentQuestionsPerRound, setAssessmentQuestionsPerRound] = useState('1');

  // Course design toggles (2026-10-06) — learner-facing features the
  // designer can turn on/off per course, plus the Static/Dynamic
  // Recall+Assessment generation-cost lever.
  const [showQaProfessorStep, setShowQaProfessorStep] = useState(true);
  // Deep Dive is hidden from generation (2026-11-30, replaced by "Apply Your
  // Knowledge") and its UI toggle was removed from this wizard, so default
  // these to off rather than the old true default.
  const [showDeepDiveAgentChat] = useState(false);
  // Cost levers (2026-10-06): designer-only, NOT student-facing — lets
  // the designer offer only the cheap text chat (no realtime voice option
  // at all) to save the voice session cost. Defaults true (existing
  // behavior: voice offered alongside text) for backward compatibility.
  const [enableQaProfessorVoice, setEnableQaProfessorVoice] = useState(true);
  const [enableDeepDiveAgentVoice] = useState(false);
  const [recallGenerationMode, setRecallGenerationMode] = useState<StructuredLearningGenerationMode>('Dynamic');
  const [assessmentGenerationMode, setAssessmentGenerationMode] = useState<StructuredLearningGenerationMode>('Dynamic');

  // Course design tabs (2026-10-06) — the flat wall of fields was confusing;
  // split into one tab per pedagogical step so designers configure each
  // piece (Hypothesis / Learn / In your role / Recall / Assessment) in
  // isolation, plus a General tab for the settings that aren't tied to a
  // single step.
  type CourseDesignTab = 'general' | 'hypothesis' | 'learn' | 'inYourRole' | 'recall' | 'assessment';
  const [courseDesignTab, setCourseDesignTab] = useState<CourseDesignTab>('general');
  const ALL_COURSE_DESIGN_TABS: CourseDesignTab[] = ['general', 'hypothesis', 'learn', 'inYourRole', 'recall', 'assessment'];
  // Forces designers to at least open every tab (especially Recall/Assessment,
  // whose Static/Dynamic choice affects generation cost) before they can
  // leave Course design — 'general' starts pre-visited since it's the
  // default landing tab.
  const [visitedCourseDesignTabs, setVisitedCourseDesignTabs] = useState<Set<CourseDesignTab>>(new Set(['general']));
  const hasVisitedAllCourseDesignTabs = ALL_COURSE_DESIGN_TABS.every((tab) => visitedCourseDesignTabs.has(tab));

  // Knowledge Graph opt-in (2026-08-14): split into two independent
  // phases — entities (nodes) and connections (edges) — the designer can
  // skip either from Step 1 instead of it always running automatically.
  const [includeKnowledgeGraphEntities, setIncludeKnowledgeGraphEntities] = useState(true);
  const [includeKnowledgeGraphConnections, setIncludeKnowledgeGraphConnections] = useState(true);

  // Perplexity AI web search opt-in — grounds each engram in real-time
  // web findings and saves source citations into the engram metadata.
  const [usePerplexitySearch, setUsePerplexitySearch] = useState(false);

  const [searchParams] = useSearchParams();
  const [autoLoadedPdfStatus, setAutoLoadedPdfStatus] = useState<string | null>(null);
  // (2026-11-26) "Replace document" guardrail: only set when the PDF currently
  // loaded really came from THIS skill's own Data Lake document (not the
  // process-generated "enriched PDF" path, which belongs to a different
  // entity) — gates whether picking a new file here should ask the designer
  // to confirm replacing (and deleting) that stored document.
  const [skillIdForDocumentReplace, setSkillIdForDocumentReplace] = useState<string | null>(null);
  const [documentLoadedFromDataLake, setDocumentLoadedFromDataLake] = useState(false);
  const [replacingDocument, setReplacingDocument] = useState(false);
  // (2026-11-26) The file picked in Step 8's dropzone while a confirmation
  // modal is pending — holds it until the designer explicitly approves or
  // cancels the Data Lake replacement, instead of blocking with a native
  // window.confirm().
  const [pendingReplaceFile, setPendingReplaceFile] = useState<File | null>(null);
  const [replaceDocumentError, setReplaceDocumentError] = useState<string | null>(null);

  const [careerCategory, setCareerCategory] = useState<string>('');
  const [targetSkill, setTargetSkill] = useState<string>('');
  const [ownerDepartment, setOwnerDepartment] = useState<string>('');
  // Captured once at mount: when this page is opened from HumanOS Enterprise with a
  // skillId (via "Generate course"), Step 1's course-type/category/skill selection must
  // stay fixed — the user already chose all of that in Enterprise, so re-editing it here
  // would desync Studio from the Capability it's generating a course for.
  const [lockedFromEnterprise] = useState<boolean>(() => !!new URLSearchParams(window.location.search).get('skillId'));
  const [allCompanySkills, setAllCompanySkills] = useState<SkillDto[]>([]);
  const [selectedCategoryFilter, setSelectedCategoryFilter] = useState<string>('all');
  const [courseType, setCourseType] = useState<'enterprise' | 'academic'>(
    isCompanyAccount && !isUniversitySource ? 'enterprise' : 'academic',
  );
  const autoSetDocumentNameRef = useRef<string | null>(null);

  useEffect(() => {
    const urlSkillId = searchParams.get('skillId');
    const urlName = searchParams.get('name') || searchParams.get('targetSkill');
    const urlCategory = searchParams.get('category') || searchParams.get('careerCategory');
    const urlDocFileName = searchParams.get('docFileName') || 'document.pdf';
    const urlDepartment = searchParams.get('department');
    const urlProcessDocumentId = searchParams.get('processDocumentId');
    const urlOrganizationId = searchParams.get('organizationId');

    if (urlName || urlSkillId) {
      setCourseType('enterprise');
      if (urlCategory) {
        setCareerCategory(urlCategory);
        setSelectedCategoryFilter(urlCategory);
      }
      if (urlDepartment) {
        setOwnerDepartment(urlDepartment);
      }
      if (urlName) {
        setTargetSkill(urlName);
        setDocumentName(urlName);
        autoSetDocumentNameRef.current = urlName;
      }

      if (urlSkillId) {
        // Prefer the HR-reviewed "enriched PDF" (title/summary/index/content/images,
        // generated at Step 5 "Approve & Save Process to Database") over the raw
        // uploaded source document, when this course comes from a saved process.
        const isRawSkillDocument = !(urlProcessDocumentId && urlOrganizationId);
        const pdfSourceUrl = isRawSkillDocument
          ? `http://localhost:7071/api/skills/${urlSkillId}/document`
          : `http://localhost:7071/api/process-documents/${urlProcessDocumentId}/enriched-pdf?organizationId=${encodeURIComponent(urlOrganizationId)}`;
        setAutoLoadedPdfStatus(`Cargando documento PDF desde el Data Lake para "${urlName || 'Skill'}"...`);
        fetch(pdfSourceUrl)
          .then(async (res) => {
            if (!res.ok) throw new Error('No PDF found');
            const blob = await res.blob();
            if (blob && blob.size > 0) {
              // (2026-11-26) Trust the backend's real, CURRENT filename
              // (Content-Disposition header — set from skill.DocumentFileName,
              // always up to date after a replace) over the URL's own
              // `docFileName` query param, which is a STALE snapshot frozen
              // at whatever moment this link was generated/bookmarked and
              // never updates after the document is replaced in the Data Lake.
              const actualFileName = extractFileNameFromContentDisposition(res.headers.get('content-disposition')) ?? urlDocFileName;
              const pdfFile = new File([blob], actualFileName, { type: 'application/pdf' });
              setFile(pdfFile);
              setSourceType('pdf');
              setAutoLoadedPdfStatus(`PDF "${actualFileName}" cargado automáticamente desde el Data Lake.`);
              if (isRawSkillDocument) {
                setSkillIdForDocumentReplace(urlSkillId);
                setDocumentLoadedFromDataLake(true);
              }
            } else {
              setAutoLoadedPdfStatus(null);
            }
          })
          .catch(() => {
            setAutoLoadedPdfStatus(null);
          });
      }
    }
  }, [searchParams]);

  // Reuse the already-extracted process index (2026 "Generar curso" feature): when this
  // Capability came from HumanOS Enterprise's "Save as Capability" (Skill.SourceProcessDocumentId
  // set), fetch that ProcessDocument's real, HR-reviewed chapters/steps — including each step's
  // verbatim source_content excerpt — and seed the outline directly from it instead of letting
  // Studio's own AI outline-detection re-guess chapter boundaries from the raw PDF. This both
  // saves an AI call and guarantees Studio's outline matches what HR already approved.
  useEffect(() => {
    const urlSkillId = searchParams.get('skillId');
    const tenantId = user?.tenantId ?? DEFAULT_STUDIO_TENANT_ID;
    if (!urlSkillId || !tenantId) return;
    let cancelled = false;

    (async () => {
      try {
        const skillsRes = await fetch(`http://localhost:7071/api/tenants/${tenantId}/skills`);
        if (!skillsRes.ok) return;
        const skills = (await skillsRes.json()) as Array<{ skillId?: string; sourceProcessDocumentId?: string | null }>;
        const matched = skills.find((s) => s.skillId === urlSkillId);
        const processDocumentId = matched?.sourceProcessDocumentId;
        if (!processDocumentId || cancelled) return;

        const structRes = await fetch(
          `http://localhost:7071/api/process-documents/${processDocumentId}?organizationId=${encodeURIComponent(tenantId)}`,
        );
        if (!structRes.ok || cancelled) return;
        const struct = (await structRes.json()) as ProcessDocumentStructureRaw;

        const chapters: CapabilityOutlineChapter[] = (struct.chapters ?? []).map((chapter) => {
          const nodes: CapabilityOutlineNode[] = (chapter.steps ?? []).map((step) => {
            const content = step.source_content?.trim() || step.step_name || '';
            const images = (step.step_images ?? [])
              .map((img) => img.data_url)
              .filter((url): url is string => !!url);
            return {
              Title: `${step.step_number ? `${step.step_number}. ` : ''}${step.step_name}`,
              StartMarker: content.slice(0, 80),
              TotalCharacters: content.length,
              TotalTokens: Math.max(1, Math.round(content.length / 4)),
              HasSparseContent: content.length < 40,
              Content: content,
              ImageDataUrls: images.length > 0 ? images : undefined,
            };
          });
          return {
            Title: `${chapter.chapter_number ? `${chapter.chapter_number}. ` : ''}${chapter.title}`,
            StartMarker: (chapter.description || chapter.title || '').slice(0, 80),
            Nodes: nodes,
            TotalCharacters: nodes.reduce((sum, n) => sum + n.TotalCharacters, 0),
            TotalTokens: nodes.reduce((sum, n) => sum + n.TotalTokens, 0),
          };
        });

        if (chapters.length === 0 || cancelled) return;

        setOutline(chapters);
        setOutlineSource('Detected');
        setOutlineTotalCharacters(chapters.reduce((sum, c) => sum + c.TotalCharacters, 0));
        setOutlineTotalTokens(chapters.reduce((sum, c) => sum + c.TotalTokens, 0));
        setOutlineError(null);
        setAutoLoadedPdfStatus(
          `Índice de proceso reutilizado (${chapters.length} capítulos, ya revisado en HumanOS) — no es necesario volver a analizar el PDF.`,
        );
      } catch {
        // Silent fallback: if this fails, the normal "Upload content" PDF re-analysis path
        // (previewCapabilityOutline) still runs when the designer reaches Course design.
      }
    })();

    return () => {
      cancelled = true;
    };
  }, [searchParams, user?.tenantId]);

  useEffect(() => {
    getSubjects().then(setSubjects).catch(() => setSubjects([]));
  }, []);

  useEffect(() => {
    if (!isCompanyAccount) return;
    let cancelled = false;
    getSkills(effectiveTenantId)
      .then((skills) => {
        if (!cancelled) setAllCompanySkills(skills);
      })
      .catch(() => {
        if (!cancelled) setAllCompanySkills([]);
      });
    return () => {
      cancelled = true;
    };
  }, [effectiveTenantId, isCompanyAccount]);

  const filteredCompanySkills = useMemo(() => {
    if (selectedCategoryFilter === 'all') return allCompanySkills;
    return allCompanySkills.filter((s) => s.Category === selectedCategoryFilter);
  }, [allCompanySkills, selectedCategoryFilter]);

  // Load the types belonging to the selected domain, matching the domain
  // detail page's catalog.
  useEffect(() => {
    setTopicId('');
    if (!subjectId) {
      setTopics([]);
      return;
    }
    let cancelled = false;
    getStructuredLearningTopics(effectiveTenantId, subjectId)
      .then((list) => { if (!cancelled) setTopics(list); })
      .catch(() => { if (!cancelled) setTopics([]); });
    return () => { cancelled = true; };
  }, [effectiveTenantId, subjectId]);

  const [sourceType, setSourceType] = useState<'pdf' | 'text'>('pdf');
  const [file, setFile] = useState<File | null>(null);
  const [ideaText, setIdeaText] = useState('');
  // Mirrors the Graph/Traditional wizards' "strictly follow the pasted
  // index" toggle (2026-08-03 design) — without it, pasting an explicit
  // numbered Module/subsection outline here still gets rewritten/collapsed
  // by IdeaToDocumentAgent instead of mirrored verbatim one chapter per
  // module and one node per subsection.
  const [strictSyllabusMode, setStrictSyllabusMode] = useState(false);

  // Same "Learning path design" outline preview the Graph/Traditional
  // wizards already use — reused as-is, no changes to that endpoint.
  const [outline, setOutline] = useState<CapabilityOutlineChapter[] | null>(null);
  const [outlineSource, setOutlineSource] = useState<CapabilityOutlineSource | null>(null);
  const [outlineLoading, setOutlineLoading] = useState(false);
  const [outlineError, setOutlineError] = useState<string | null>(null);
  const [expandedDocumentText, setExpandedDocumentText] = useState<string | null>(null);

  // Rotating sub-status for the "Analyzing the document..." wait (2026-11-05)
  // — a PDF with many embedded images can take 1-2+ minutes here (text
  // extraction, then an AI vision call per embedded image, then chapter/
  // section detection), and the old static spinner gave no sense of what
  // was actually happening or whether it was stuck. These messages don't
  // reflect real backend progress (the preview endpoint is a single
  // blocking call with no progress events) — they just cycle through the
  // pipeline's real phases in order so the wait feels explained instead of
  // silent. Index advances every few seconds while outlineLoading is true.
  const [outlineLoadingPhaseIndex, setOutlineLoadingPhaseIndex] = useState(0);
  const outlineLoadingPhaseKeys = [
    'newStructuredLearning.outlineLoadingPhase1',
    'newStructuredLearning.outlineLoadingPhase2',
    'newStructuredLearning.outlineLoadingPhase3',
    'newStructuredLearning.outlineLoadingPhase4',
  ];
  useEffect(() => {
    if (!outlineLoading) {
      setOutlineLoadingPhaseIndex(0);
      return;
    }
    const interval = setInterval(() => {
      setOutlineLoadingPhaseIndex((previous) => Math.min(previous + 1, outlineLoadingPhaseKeys.length - 1));
    }, 6000);
    return () => clearInterval(interval);
  }, [outlineLoading]); // eslint-disable-line react-hooks/exhaustive-deps

  // Document Type Detection Engine (2026-08-17, Paso 3a) — the engine's
  // recommendation from the same outline-preview call, plus the
  // designer's own final choice (defaults to the recommendation, editable
  // via a dropdown; re-fetches the outline using that type's dedicated
  // splitting strategy when changed).
  const [detectedDocumentType, setDetectedDocumentType] = useState<DocumentTypeName | null>(null);
  const [confirmedDocumentType, setConfirmedDocumentType] = useState<DocumentTypeName | null>(null);

  // Opt-in "Generar contenido con IA" (2026-08-17) — for sections flagged
  // HasSparseContent (bare outline entries with no real developed
  // content). Never automatic; the designer must explicitly opt in.
  const [expandSparseContent, setExpandSparseContent] = useState(false);
  const [contentExpansionModel, setContentExpansionModel] = useState<'Main' | 'Economy'>('Main');
  const [useWebGroundingForExpansion, setUseWebGroundingForExpansion] = useState(false);

  // Size estimate (2026-08-17) — document-wide totals from the same
  // outline-preview call, shown so the designer can gauge cost/scope
  // before approving and paying for real generation.
  const [outlineTotalCharacters, setOutlineTotalCharacters] = useState<number | null>(null);
  const [outlineTotalTokens, setOutlineTotalTokens] = useState<number | null>(null);
  const [outlineCoverageReport, setOutlineCoverageReport] = useState<CapabilityOutlineCoverageReport | null>(null);
  // (2026-11-26) "Descargar PDF del índice" button state — lets the
  // designer read 100% of the extracted content end-to-end before
  // approving the outline and moving on to real course generation.
  const [downloadingOutlinePdf, setDownloadingOutlinePdf] = useState(false);
  const [downloadOutlinePdfError, setDownloadOutlinePdfError] = useState<string | null>(null);
  // (2026-11-26) See loadOutlinePreview's own doc comment — guards against
  // an older, slower-to-resolve preview call overwriting a newer one.
  const outlinePreviewRequestTokenRef = useRef(0);
  const [refiningTitles, setRefiningTitles] = useState(false);
  const [refineTitlesError, setRefineTitlesError] = useState<string | null>(null);
  const [refineTitlesInstruction, setRefineTitlesInstruction] = useState('');
  const [editingEngram, setEditingEngram] = useState<{ chapterIndex: number; nodeIndex: number } | null>(() => {
    const saved = sessionStorage.getItem('humanos.editingEngram');
    if (!saved) return null;
    try {
      return JSON.parse(saved) as { chapterIndex: number; nodeIndex: number };
    } catch {
      sessionStorage.removeItem('humanos.editingEngram');
      return null;
    }
  });

  const [submitting, setSubmitting] = useState(false);
  const [submitError, setSubmitError] = useState<string | null>(null);

  const canAdvanceFromStep1 =
    (courseType === 'enterprise'
      ? documentName.trim().length > 0 && targetSkill.trim().length > 0
      : documentName.trim().length > 0 && !!subjectId && !!topicId) &&
    contentOwnershipDisclosureAccepted;
  const canAdvanceFromStep8 = sourceType === 'pdf' ? !!file : ideaText.trim().length > 0;

  /** Handles picking a new PDF in Step 8's dropzone. When the currently
   * loaded document really is this Skill's own Data Lake document (not
   * just a local draft), replacing it is a DESTRUCTIVE, cross-session
   * action — it permanently deletes the old stored PDF for this
   * Capability — so it opens a confirmation modal instead of happening
   * silently. Picking a file with nothing stored yet (a brand-new
   * capability, or a text/idea-based draft) just updates the local
   * wizard state as before. */
  function handleReplaceFile(newFile: File | null) {
    if (!newFile || !skillIdForDocumentReplace || !documentLoadedFromDataLake) {
      setFile(newFile);
      return;
    }
    setReplaceDocumentError(null);
    setPendingReplaceFile(newFile);
  }

  function cancelReplaceDocument() {
    setPendingReplaceFile(null);
  }

  async function confirmReplaceDocument() {
    const newFile = pendingReplaceFile;
    if (!newFile || !skillIdForDocumentReplace) return;

    setPendingReplaceFile(null);
    setFile(newFile);
    setReplacingDocument(true);
    setAutoLoadedPdfStatus(null);
    setReplaceDocumentError(null);
    try {
      await replaceSkillDocument(skillIdForDocumentReplace, newFile);
      setAutoLoadedPdfStatus(`PDF "${newFile.name}" reemplazado en el Data Lake — el documento anterior fue eliminado.`);
    } catch (err) {
      setAutoLoadedPdfStatus(null);
      setReplaceDocumentError(
        err instanceof Error
          ? `No se pudo reemplazar el documento en el Data Lake: ${err.message}`
          : 'No se pudo reemplazar el documento en el Data Lake.',
      );
    } finally {
      setReplacingDocument(false);
    }
  }

  /** Runs the cheap detection-only outline preview — same generic
   * endpoint the Graph/Traditional wizards use. Passes documentType when
   * the designer already picked one (overrideDocumentType, e.g. from the
   * Step 5 dropdown) so the backend uses that type's dedicated
   * chapter-splitting strategy instead of re-classifying. */
  async function loadOutlinePreview(overrideDocumentType?: DocumentTypeName) {
    // (2026-11-26) Guard against two overlapping calls (e.g. a double
    // click on "Regenerar" or a React effect re-firing while a request is
    // still in flight) applying their results out of order — each call
    // gets its own token, and only the LATEST call's result is ever
    // written to state, even if an older call's request happens to
    // resolve last.
    const requestToken = ++outlinePreviewRequestTokenRef.current;
    setOutlineLoading(true);
    setOutlineError(null);
    setExpandedDocumentText(null);
    try {
      let result;
      if (sourceType === 'pdf' && file) {
        const contentBase64 = await readFileAsBase64(file);
        result = await previewCapabilityOutline({
          fileName: file.name,
          contentBase64,
          languageCode,
          documentType: overrideDocumentType,
        });
      } else if (sourceType === 'text' && ideaText.trim()) {
        result = await previewCapabilityOutline({
          text: ideaText.trim(),
          capabilityName: documentName.trim(),
          languageCode,
          strictSyllabusMode,
          documentType: overrideDocumentType,
        });
        setExpandedDocumentText(result.ExpandedDocumentText ?? null);
      } else {
        setOutline(null);
        setOutlineSource(null);
        return;
      }

      if (requestToken !== outlinePreviewRequestTokenRef.current) {
        // A newer call started while this one was in flight — discard
        // this (now stale) result entirely.
        return;
      }

      setOutlineSource(result.Source);
      if (result.DetectedDocumentType) {
        setDetectedDocumentType(result.DetectedDocumentType);
        setConfirmedDocumentType((previous) => previous ?? result.DetectedDocumentType);
      } else if (overrideDocumentType) {
        setConfirmedDocumentType(overrideDocumentType);
      }
      if (result.Source === 'None' || result.Chapters.length === 0) {
        setOutline(null);
        setOutlineError(result.RejectionReason ?? t('newStructuredLearning.outlineNotFound'));
        setOutlineTotalCharacters(null);
        setOutlineTotalTokens(null);
        setOutlineCoverageReport(null);
      } else {
        setOutline(result.Chapters);
        setOutlineTotalCharacters(result.TotalCharacters);
        setOutlineTotalTokens(result.TotalTokens);
        setOutlineCoverageReport(result.CoverageReport ?? null);
      }
    } catch (err) {
      if (requestToken !== outlinePreviewRequestTokenRef.current) {
        return; // a newer call superseded this one — don't clobber its state with our error
      }
      setOutline(null);
      setOutlineSource(null);
      setOutlineError(err instanceof Error ? err.message : t('newStructuredLearning.outlineLoadError'));
    } finally {
      if (requestToken === outlinePreviewRequestTokenRef.current) {
        setOutlineLoading(false);
      }
    }
  }

  async function goToDesignStep() {
    setStep(6);
    if (outline === null && outlineSource === null && !outlineLoading) {
      await loadOutlinePreview();
    }
  }

  /** Lets the designer hand-edit a detected/proposed chapter title (2026-08-17) —
   * safe because StartMarker (used to locate the real text) is stored
   * separately from Title and never touched here; the backend uses
   * whatever Title is approved VERBATIM regardless of edits. */
  function updateChapterTitle(chapterIndex: number, title: string) {
    setOutline((previous) =>
      previous
        ? previous.map((chapter, index) => (index === chapterIndex ? { ...chapter, Title: title } : chapter))
        : previous,
    );
  }

  function updateNodeTitle(chapterIndex: number, nodeIndex: number, title: string) {
    setOutline((previous) =>
      previous
        ? previous.map((chapter, cIndex) =>
            cIndex === chapterIndex
              ? { ...chapter, Nodes: chapter.Nodes.map((node, nIndex) => (nIndex === nodeIndex ? { ...node, Title: title } : node)) }
              : chapter,
          )
        : previous,
    );
  }

  /** Lets the designer remove a whole chapter/level (2026-08-17) — for
   * building a shorter course than what was auto-detected. Never touches
   * the backend directly; just removes it from the outline the designer
   * will approve. */
  function deleteChapter(chapterIndex: number) {
    setOutline((previous) => (previous ? previous.filter((_, index) => index !== chapterIndex) : previous));
  }

  /** Removes one section/article/node from its chapter — same rationale
   * as deleteChapter, at finer granularity. */
  function deleteNode(chapterIndex: number, nodeIndex: number) {
    setOutline((previous) =>
      previous
        ? previous.map((chapter, cIndex) =>
            cIndex === chapterIndex ? { ...chapter, Nodes: chapter.Nodes.filter((_, nIndex) => nIndex !== nodeIndex) } : chapter,
          )
        : previous,
    );
  }

  /** Lets the designer correct a reused process index's verbatim Content
   * (2026-11-02) before approving — e.g. when the HumanOS extraction
   * captured too little real text, they can paste/complete it here so
   * generation has real content to work from instead of inventing it. */
  function updateNodeContent(chapterIndex: number, nodeIndex: number, content: string) {
    setOutline((previous) =>
      previous
        ? previous.map((chapter, cIndex) =>
            cIndex === chapterIndex
              ? {
                  ...chapter,
                  Nodes: chapter.Nodes.map((node, nIndex) =>
                    nIndex === nodeIndex
                      ? {
                          ...node,
                          Content: content,
                          TotalCharacters: content.length,
                          TotalTokens: Math.max(1, Math.round(content.length / 4)),
                          HasSparseContent: content.trim().length < 40,
                        }
                      : node,
                  ),
                }
              : chapter,
          )
        : previous,
    );
  }

  const [expandedContentNodes, setExpandedContentNodes] = useState<Set<string>>(new Set());
  const [lightboxImage, setLightboxImage] = useState<string | null>(null);
  function toggleNodeContent(chapterIndex: number, nodeIndex: number) {
    const key = `${chapterIndex}-${nodeIndex}`;
    setExpandedContentNodes((previous) => {
      const next = new Set(previous);
      if (next.has(key)) next.delete(key);
      else next.add(key);
      return next;
    });
  }


  /** "Course Structure Optimizer" (2026-12-01) — `optimizerScope === 'Course'`
   * for the whole outline, or a chapter index number to scope the proposal
   * to one chapter's "Optimizar capítulo" button. Null means the panel is
   * closed. The agent only ever proposes groupings/split-points; it never
   * rewrites content — see optimizeOutline's doc comment. */
  const [optimizerScope, setOptimizerScope] = useState<'Course' | number | null>(null);
  const [optimizerTargetCount, setOptimizerTargetCount] = useState(20);
  const [optimizerPreserveChapters, setOptimizerPreserveChapters] = useState(true);
  const [optimizerAllowConsolidation, setOptimizerAllowConsolidation] = useState(false);
  const [optimizerAllowExpansion, setOptimizerAllowExpansion] = useState(false);
  const [optimizerGranularity, setOptimizerGranularity] = useState<'Detailed' | 'Balanced' | 'Condensed'>('Balanced');
  const [optimizerLoading, setOptimizerLoading] = useState(false);
  const [optimizerError, setOptimizerError] = useState<string | null>(null);
  const [optimizerProposal, setOptimizerProposal] = useState<OptimizeOutlineResponse | null>(null);

  function openOptimizer(scope: 'Course' | number) {
    setOptimizerScope(scope);
    setOptimizerProposal(null);
    setOptimizerError(null);
    const currentEngramCount =
      scope === 'Course'
        ? (outline ?? []).reduce((sum, c) => sum + c.Nodes.length, 0)
        : (outline?.[scope]?.Nodes.length ?? 0);
    setOptimizerTargetCount(Math.max(1, currentEngramCount));
  }

  async function handleGenerateOptimizationProposal() {
    if (!outline || outline.length === 0 || optimizerScope === null) return;
    setOptimizerLoading(true);
    setOptimizerError(null);
    setOptimizerProposal(null);
    try {
      const result = await optimizeOutline({
        scope: optimizerScope === 'Course' ? 'Course' : 'Chapter',
        chapterIndex: typeof optimizerScope === 'number' ? optimizerScope : undefined,
        targetEngramCount: optimizerTargetCount,
        preserveChapters: optimizerPreserveChapters,
        allowChapterConsolidation: optimizerAllowConsolidation,
        allowChapterExpansion: optimizerAllowExpansion,
        granularity: optimizerGranularity,
        languageCode,
        chapters: outline,
      });
      setOptimizerProposal(result);
    } catch (err) {
      setOptimizerError(err instanceof Error ? err.message : t('newStructuredLearning.optimizerError'));
    } finally {
      setOptimizerLoading(false);
    }
  }

  function handleApplyOptimizationProposal() {
    if (!optimizerProposal?.ProposedChapters) return;
    setOutline(optimizerProposal.ProposedChapters);
    setOutlineTotalCharacters(optimizerProposal.ProposedChapters.reduce((sum, c) => sum + c.TotalCharacters, 0));
    setOutlineTotalTokens(optimizerProposal.ProposedChapters.reduce((sum, c) => sum + c.TotalTokens, 0));
    setOptimizerScope(null);
    setOptimizerProposal(null);
  }

  /** Opt-in "Mejorar títulos con IA" (2026-08-17) — the only LLM call in
   * this otherwise-free Paso 5 flow, only when the designer clicks it.
   * One batched call regardless of chapter/node count. */
  async function handleRefineTitles() {
    if (!outline || outline.length === 0) return;
    setRefiningTitles(true);
    setRefineTitlesError(null);
    try {
      const refined = await refineOutlineTitles(
        confirmedDocumentType ?? detectedDocumentType,
        outline,
        refineTitlesInstruction,
        languageCode,
      );
      setOutline(refined);
    } catch (err) {
      setRefineTitlesError(err instanceof Error ? err.message : t('newStructuredLearning.refineTitlesError'));
    } finally {
      setRefiningTitles(false);
    }
  }

  async function handleDownloadOutlinePdf() {
    if (!outline || outline.length === 0) return;
    setDownloadingOutlinePdf(true);
    setDownloadOutlinePdfError(null);
    try {
      const blob = await generateOutlinePreviewPdf(
        documentName.trim() || (languageCode === 'en' ? 'Course' : 'Curso'),
        outline,
        languageCode,
      );
      const url = URL.createObjectURL(blob);
      const link = document.createElement('a');
      link.href = url;
      link.download = `${(documentName.trim() || 'curso').replace(/[^a-z0-9-_ ]/gi, '-')}-indice-revision.pdf`;
      document.body.appendChild(link);
      link.click();
      link.remove();
      URL.revokeObjectURL(url);
    } catch (err) {
      setDownloadOutlinePdfError(err instanceof Error ? err.message : t('newStructuredLearning.downloadOutlinePdfError'));
    } finally {
      setDownloadingOutlinePdf(false);
    }
  }

  async function handleSubmit() {
    const sessionTenantId = user?.tenantId?.trim();
    if (!sessionTenantId) {
      setSubmitError(t('newStructuredLearning.errorMissingTenant'));
      return;
    }

    if (!outline || outline.length === 0) {
      setSubmitError(t('newStructuredLearning.errorMissingOutline'));
      return;
    }

    if (!contentOwnershipDisclosureAccepted) {
      setSubmitError(t('newStructuredLearning.errorMissingDisclosure'));
      return;
    }

    setSubmitting(true);
    setSubmitError(null);
    try {
      const basePayload = {
        tenantId: sessionTenantId,
        createdByOid: user?.oid ?? null,
        createdByEmail: user?.email ?? null,
        isGlobal,
        documentName: documentName.trim(),
        authorName: authorName.trim() || null,
        contentOwnershipDisclosureAccepted,
        languageCode,
        strictSyllabusMode,
        approvedOutline: outline,
        preExpandedDocumentText: sourceType === 'text' ? expandedDocumentText : null,
        subjectId: courseType === 'academic' ? (subjectId || null) : null,
        topicId: courseType === 'academic' ? (topicId || null) : null,
        category: courseType === 'enterprise' ? (careerCategory || null) : null,
        targetSkill: courseType === 'enterprise' ? (targetSkill.trim() || null) : null,
        ownerDepartment: courseType === 'enterprise' ? (ownerDepartment.trim() || null) : null,
        pedagogicalAudience,
        courseLevel,
        maxDeepDiveCardsPerNode: Math.max(1, Math.min(3, maxDeepDiveCardsPerNode)),
        useScenedLecture,
        includeProductionStep,
        includeHypothesisStep,
        includeRecallStep,
        recallItemsRequired: recallItemsRequired.trim() === '' ? null : Number.parseInt(recallItemsRequired, 10),
        includeAssessmentStep,
        assessmentQuestionType,
        assessmentQuestionsPerRound:
          assessmentQuestionsPerRound.trim() === '' ? null : Number.parseInt(assessmentQuestionsPerRound, 10),
        includeKnowledgeGraphEntities,
        includeKnowledgeGraphConnections: includeKnowledgeGraphEntities && includeKnowledgeGraphConnections,
        showQaProfessorStep,
        showDeepDiveAgentChat,
        enableQaProfessorVoice,
        enableDeepDiveAgentVoice,
        includeWorkplaceApplicationStep: includeProductionStep,
        recallGenerationMode,
        assessmentGenerationMode,
        confirmedDocumentType,
        expandSparseContent,
        contentExpansionModel,
        useWebGroundingForExpansion,
        usePerplexitySearch,
      };

      let run: StructuredLearningExtractionRunStatus;
      if (sourceType === 'pdf' && file) {
        run = await startStructuredLearningExtraction({
          ...basePayload,
          fileName: file.name,
          contentBase64: await readFileAsBase64(file),
        });
      } else {
        run = await startStructuredLearningExtraction({
          ...basePayload,
          description: ideaText.trim(),
        });
      }

      navigate(`/structured-learning-runs/${run.RunId}`);
    } catch (err) {
      setSubmitError(
        err instanceof Error && err.message.includes('409')
          ? t('newStructuredLearning.errorAlreadyGenerating')
          : err instanceof Error
            ? err.message
            : t('newStructuredLearning.errorGenericStart'),
      );
      setSubmitting(false);
    }
  }

  const steps = t(STEPS_KEY, { returnObjects: true }) as string[];

  return (
    <div className="mx-auto max-w-3xl px-6 py-12">
      {lightboxImage && (
        <div
          className="fixed inset-0 z-50 flex items-center justify-center bg-black/80 p-6"
          onClick={() => setLightboxImage(null)}
        >
          <img
            src={lightboxImage}
            alt="Imagen del documento original en tamaño completo"
            className="max-h-[90vh] max-w-[90vw] rounded-xl border border-white/10 object-contain shadow-2xl"
          />
          <button
            type="button"
            onClick={() => setLightboxImage(null)}
            className="absolute right-6 top-6 rounded-full bg-white/10 p-2 text-white hover:bg-white/20"
            title="Cerrar"
          >
            <X className="h-5 w-5" />
          </button>
        </div>
      )}
      {isTecDeMonterrey && (
        <div className="mb-6 flex items-center gap-4 rounded-2xl border border-brand-500/20 bg-gradient-to-r from-brand-500/10 via-transparent to-transparent p-4">
          <img
            src="/TecDeMonterreyLogo.png"
            alt="Tecnológico de Monterrey"
            className="h-12 w-12 shrink-0 rounded-full bg-[#fff] p-0.5"
          />
          <div>
            <p className="font-bold text-white">
              Bienvenido, profesor del Tecnológico de Monterrey
            </p>
            <p className="text-sm text-slate-300">
              Esta es tu herramienta para crear contenido de tus cursos: sube un PDF y EngramsIQ genera la lección estructurada por ti.
            </p>
          </div>
        </div>
      )}
      <h1 className="mb-8 whitespace-nowrap bg-gradient-to-r from-emerald-300 via-sky-400 to-violet-400 bg-clip-text text-2xl font-extrabold tracking-tight text-transparent sm:text-3xl">
        {t('newStructuredLearning.studioBuilderTitle')}
      </h1>
      <div className="mb-10">
        <StepIndicator steps={steps} currentStep={step} />
      </div>

      {step === 1 && (
        <div className="animate-fade-in space-y-6">
          <div>
            <h2 className="text-2xl font-bold text-white">{t('newStructuredLearning.courseTypeHeader')}</h2>
            <p className="mt-1 text-slate-400">
              {t('newStructuredLearning.step2Subtitle')}
            </p>
          </div>

          {/* Type Selector Cards */}
          <div className={`grid grid-cols-1 gap-4 ${isEnterpriseSource || isUniversitySource ? '' : 'sm:grid-cols-2'}`}>
            {!isUniversitySource && (
              <button
                type="button"
                onClick={() => {
                  if (isCompanyAccount && !lockedFromEnterprise) {
                    setCourseType('enterprise');
                  }
                }}
                disabled={!isCompanyAccount || lockedFromEnterprise}
                className={`flex flex-col items-start gap-3 rounded-2xl border p-5 text-left transition-all ${
                  courseType === 'enterprise'
                    ? 'border-brand-400 bg-brand-500/10 shadow-lg shadow-brand-500/10'
                    : 'border-white/10 bg-white/[0.02] text-slate-400 hover:border-white/20 hover:bg-white/[0.04]'
                } ${!isCompanyAccount || lockedFromEnterprise ? 'opacity-50 cursor-not-allowed' : ''}`}
              >
                <div className="flex h-10 w-10 items-center justify-center rounded-xl bg-brand-500/20 text-brand-300">
                  <Building2 className="h-5 w-5" />
                </div>
                <div>
                  <p className="font-semibold text-white">{t('newStructuredLearning.enterpriseCourseTitle')}</p>
                  <p className="mt-1 text-xs text-slate-400">
                    {t('newStructuredLearning.enterpriseCourseDesc')}
                  </p>
                </div>
              </button>
            )}

            {!isEnterpriseSource && (
              <button
                type="button"
                onClick={() => {
                  if (lockedFromEnterprise) return;
                  setCourseType('academic');
                  setTargetSkill('');
                  setCareerCategory('');
                }}
                disabled={lockedFromEnterprise}
                className={`flex flex-col items-start gap-3 rounded-2xl border p-5 text-left transition-all ${lockedFromEnterprise ? 'opacity-50 cursor-not-allowed' : ''} ${
                  courseType === 'academic'
                    ? 'border-cyan-400 bg-cyan-500/10 shadow-lg shadow-cyan-500/10'
                    : 'border-white/10 bg-white/[0.02] text-slate-400 hover:border-white/20 hover:bg-white/[0.04]'
                }`}
              >
                <div className="flex h-10 w-10 items-center justify-center rounded-xl bg-cyan-500/20 text-cyan-300">
                  <GraduationCap className="h-5 w-5" />
                </div>
                <div>
                  <p className="font-semibold text-white">{t('newStructuredLearning.academicCourseTitle')}</p>
                  <p className="mt-1 text-xs text-slate-400">
                    {t('newStructuredLearning.academicCourseDesc')}
                  </p>
                </div>
              </button>
            )}
          </div>

          {/* MODE 1: ENTERPRISE SKILL COURSE */}
          {courseType === 'enterprise' && (
            <div className="space-y-5 rounded-2xl border border-brand-500/20 bg-brand-500/[0.03] p-5">
              <div className="flex items-center gap-2 text-brand-300">
                <Building2 className="h-4 w-4" />
                <h3 className="text-sm font-semibold">{t('newStructuredLearning.enterpriseSkillConfigTitle')}</h3>
              </div>

              {/* Category Filter Pills */}
              <div>
                <label className="mb-2 block text-xs font-medium text-slate-400">{t('newStructuredLearning.filterSkillsLabel')}</label>
                <div className="flex flex-wrap gap-2">
                  {[
                    { id: 'all', label: t('newStructuredLearning.categoryFilterAll') },
                    { id: 'job-skills', label: t('newStructuredLearning.categoryFilterTechnical') },
                    { id: 'soft-skills', label: t('newStructuredLearning.categoryFilterSoft') },
                    { id: 'department-processes', label: t('newStructuredLearning.categoryFilterDept') },
                    { id: 'hr-processes', label: t('newStructuredLearning.categoryFilterHR') },
                  ].map((filter) => (
                    <button
                      key={filter.id}
                      type="button"
                      onClick={() => {
                        if (!lockedFromEnterprise) setSelectedCategoryFilter(filter.id);
                      }}
                      disabled={lockedFromEnterprise}
                      className={`rounded-full px-3 py-1 text-xs font-medium transition-colors ${
                        selectedCategoryFilter === filter.id
                          ? 'bg-brand-500/20 text-brand-300 border border-brand-400/40'
                          : 'bg-white/5 text-slate-400 hover:bg-white/10 hover:text-white border border-transparent'
                      } ${lockedFromEnterprise ? 'opacity-50 cursor-not-allowed' : ''}`}
                    >
                      {filter.label}
                    </button>
                  ))}
                </div>
              </div>

              <Field label={t('newStructuredLearning.companyCatalogSkillLabel')} hint={t('newStructuredLearning.companyCatalogSkillHint')} required>
                <SearchableCombobox
                  value={targetSkill}
                  disabled={lockedFromEnterprise}
                  emphasized={lockedFromEnterprise && Boolean(targetSkill)}
                  leadingIcon={<Briefcase className="h-4 w-4" />}
                  onChange={(val) => setTargetSkill(val)}
                  onSelect={(option) => {
                    const skill = allCompanySkills.find((s) => s.SkillId === option.id || s.Name === option.label);
                    if (skill) {
                      setTargetSkill(skill.Name);
                      setCareerCategory(skill.Category);
                      if (!documentName.trim() || documentName === autoSetDocumentNameRef.current) {
                        setDocumentName(skill.Name);
                        autoSetDocumentNameRef.current = skill.Name;
                      }
                    }
                  }}
                  options={filteredCompanySkills.map((s) => ({
                    id: s.SkillId,
                    label: s.Name,
                    meta: getCategoryBadgeText(s.Category),
                  }))}
                  placeholder={t('newStructuredLearning.companyCatalogSkillPlaceholder')}
                  emptyOptionsText={t('newStructuredLearning.companyCatalogSkillEmpty')}
                />
              </Field>

              {(careerCategory || lockedFromEnterprise) && (
                <div className="flex flex-wrap items-center justify-center gap-x-4 gap-y-2 rounded-xl bg-white/5 px-3.5 py-2.5 text-center text-xs text-slate-300">
                  <div className="flex flex-wrap items-center justify-center gap-2">
                    <span className="font-medium text-white">{t('newStructuredLearning.assignedCategoryLabel')}</span>
                    <span className="inline-flex items-center gap-1.5 rounded-full border border-cyan-400/35 bg-gradient-to-r from-indigo-500/20 to-cyan-500/20 px-2.5 py-1 font-semibold text-cyan-200 shadow-sm shadow-cyan-500/10">
                      {careerCategory === 'job-skills' ? <Wrench className="h-3.5 w-3.5 text-cyan-300" /> : <Building2 className="h-3.5 w-3.5 text-cyan-300" />}
                      {getCategoryBadgeText(careerCategory)}
                    </span>
                    {ownerDepartment && (
                      <>
                        <span className="font-medium text-white">{t('newStructuredLearning.summaryOwnerDepartment')}:</span>
                        <span className="rounded-full bg-emerald-500/20 px-2.5 py-0.5 font-medium text-emerald-700 border border-emerald-500/30">
                          {ownerDepartment}
                        </span>
                      </>
                    )}
                  </div>
                  <span className="text-[11px] text-emerald-400 font-medium">{t('newStructuredLearning.domainSubjectNotRequired')}</span>
                </div>
              )}
            </div>
          )}

          {/* MODE 2: ACADEMIC GENERAL COURSE */}
          {courseType === 'academic' && (
            <div className="space-y-5 rounded-2xl border border-white/10 bg-white/[0.02] p-5">
              <div className="flex items-center gap-2 text-cyan-300">
                <GraduationCap className="h-4 w-4" />
                <h3 className="text-sm font-semibold">{t('newStructuredLearning.academicClassificationTitle')}</h3>
              </div>

              <Field label={t('newCapability.domainLabel')} required>
                <SearchableCombobox
                  value={subjects.find((subject) => subject.SubjectId === subjectId)?.Name ?? ''}
                  onChange={(value) => {
                    if (!value) {
                      setSubjectId('');
                      setTopicId('');
                    }
                  }}
                  onSelect={(option) => {
                    if (option.id !== subjectId) setTopicId('');
                    setSubjectId(option.id);
                  }}
                  options={subjects.map((subject) => ({ id: subject.SubjectId, label: subject.Name }))}
                  placeholder={t('newStructuredLearning.domainPlaceholder')}
                  emptyOptionsText={t('newStructuredLearning.domainNoOptions')}
                />
              </Field>

              {subjectId && (
                <Field
                  label={t('newStructuredLearning.domainTypeLabel')}
                  hint={t('newStructuredLearning.domainTypeHint')}
                  required
                >
                  <SearchableCombobox
                    value={topics.find((topic) => topic.StructuredLearningTopicId === topicId)?.Name ?? ''}
                    onChange={(value) => {
                      if (!value) setTopicId('');
                    }}
                    onSelect={(option) => setTopicId(option.id)}
                    options={topics.map((topic) => ({ id: topic.StructuredLearningTopicId, label: topic.Name }))}
                    placeholder={t('newStructuredLearning.domainTypePlaceholder')}
                    emptyOptionsText={t('newStructuredLearning.domainTypeNoOptions')}
                  />
                </Field>
              )}
            </div>
          )}

          {/* COMMON FIELDS */}
          <Field label={t('newStructuredLearning.documentNameLabel')} required>
            <input
              type="text"
              value={documentName}
              onChange={(e) => setDocumentName(e.target.value)}
              placeholder={t('newStructuredLearning.documentNamePlaceholder')}
              className="input"
            />
          </Field>

          <Field label={t('newStructuredLearning.authorNameLabel')}>
            <input
              type="text"
              value={authorName}
              onChange={(e) => setAuthorName(e.target.value)}
              placeholder={t('newStructuredLearning.authorNamePlaceholder')}
              className="input"
            />
          </Field>

          <label className="flex items-start gap-2 rounded-lg border border-white/10 bg-white/[0.03] p-3 text-sm text-slate-300">
            <input
              type="checkbox"
              checked={contentOwnershipDisclosureAccepted}
              onChange={(e) => setContentOwnershipDisclosureAccepted(e.target.checked)}
              className="mt-0.5 h-4 w-4 flex-shrink-0 rounded border-white/20 bg-white/[0.02]"
            />
            <span>{t('newStructuredLearning.contentOwnershipDisclosureLabel')}</span>
          </label>

          <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
            <Field label={t('newStructuredLearning.contentLanguageLabel')}>
              <div className="grid grid-cols-2 gap-2">
                {[
                  { code: 'es' as const, label: t('common.languageSpanish') },
                  { code: 'en' as const, label: t('common.languageEnglish') },
                ].map((option) => {
                  const active = languageCode === option.code;
                  return (
                    <button
                      key={option.code}
                      type="button"
                      onClick={() => setLanguageCode(option.code)}
                      className={`rounded-xl border px-3 py-2.5 text-sm font-medium transition-colors ${
                        active
                          ? 'border-brand-400/60 bg-brand-500/10 text-white'
                          : 'border-white/10 bg-white/[0.02] text-slate-300 hover:border-white/20'
                      }`}
                    >
                      {option.label}
                    </button>
                  );
                })}
              </div>
            </Field>

            {isCompanyAccount && (
              <Field label={t('newCapability.visibilityLabel')} hint={t('newCapability.visibilityHint')}>
                <div className="grid grid-cols-2 gap-2">
                  {[
                    { value: false, label: t('newCapability.visibilityPersonal') },
                    { value: true, label: t('newCapability.visibilityGlobal') },
                  ].map((option) => {
                    const active = isGlobal === option.value;
                    return (
                      <button
                        key={String(option.value)}
                        type="button"
                        onClick={() => setIsGlobal(option.value)}
                        className={`flex items-center justify-center gap-2 rounded-xl border px-3 py-2.5 text-sm font-medium transition-colors ${
                          active
                            ? 'border-brand-400/60 bg-brand-500/10 text-white'
                            : 'border-white/10 bg-white/[0.02] text-slate-300 hover:border-white/20'
                        }`}
                      >
                        <Globe className="h-4 w-4 shrink-0" />
                        {option.label}
                      </button>
                    );
                  })}
                </div>
              </Field>
            )}
          </div>

          <WizardNav onNext={() => setStep(2)} nextDisabled={!canAdvanceFromStep1} />
        </div>
      )}

      {step === 2 && (
        <div className="animate-fade-in space-y-6">
          <div>
            <h2 className="text-2xl font-bold text-white">{t('newStructuredLearning.step4Title')}</h2>
            <p className="mt-1 text-slate-400">{t('newStructuredLearning.step4Subtitle')}</p>
          </div>

          {/* Course design tabs (2026-10-06) — one tab per pedagogical step
              instead of a long wall of mixed fields. */}
          <div className="flex flex-wrap gap-1.5 rounded-xl border border-white/10 bg-white/[0.02] p-1.5">
            {(
              [
                { value: 'general' as const, label: t('newStructuredLearning.tabGeneral'), Icon: Settings },
                { value: 'hypothesis' as const, label: t('newStructuredLearning.tabHypothesis'), Icon: Lightbulb },
                { value: 'learn' as const, label: t('newStructuredLearning.tabLearn'), Icon: BookOpenText },
                { value: 'inYourRole' as const, label: t('newStructuredLearning.tabInYourRole'), Icon: Briefcase },
                { value: 'recall' as const, label: t('newStructuredLearning.tabRecall'), Icon: RotateCcw },
                { value: 'assessment' as const, label: t('newStructuredLearning.tabAssessment'), Icon: ClipboardCheck },
              ]
            ).map((tab) => {
              const active = courseDesignTab === tab.value;
              const visited = visitedCourseDesignTabs.has(tab.value);
              return (
                <button
                  key={tab.value}
                  type="button"
                  onClick={() => {
                    setCourseDesignTab(tab.value);
                    setVisitedCourseDesignTabs((prev) => new Set(prev).add(tab.value));
                  }}
                  className={`flex items-center gap-1.5 rounded-lg px-3 py-2 text-xs font-semibold transition-colors ${
                    active
                      ? 'bg-gradient-to-r from-brand-500 to-indigo-500 text-white shadow-md shadow-brand-500/20'
                      : 'text-slate-400 hover:bg-white/[0.05] hover:text-white'
                  }`}
                >
                  <tab.Icon className="h-3.5 w-3.5" />
                  {tab.label}
                  {visited && <CheckCircle2 className="h-3 w-3 text-emerald-400" />}
                </button>
              );
            })}
          </div>

          {!hasVisitedAllCourseDesignTabs && (
            <div className="flex flex-wrap items-center justify-between gap-2">
              <p className="flex items-center gap-1.5 text-xs text-amber-300">
                <Sparkles className="h-3.5 w-3.5 shrink-0" />
                {t('newStructuredLearning.courseDesignVisitAllTabsHint')}
              </p>
              <button
                type="button"
                onClick={() => setVisitedCourseDesignTabs(new Set(ALL_COURSE_DESIGN_TABS))}
                className="shrink-0 rounded-full border border-emerald-400/40 bg-emerald-500/10 px-3 py-1.5 text-xs font-semibold text-emerald-200 transition-colors hover:bg-emerald-500/20"
              >
                {t('newStructuredLearning.useDefaultsButton')}
              </button>
            </div>
          )}

          {courseDesignTab === 'general' && (
            <div className="space-y-6 animate-fade-in">
              {courseType !== 'enterprise' && (
                <Field label={t('newCapability.pedagogicalAudienceLabel')} hint={t('newCapability.pedagogicalAudienceHint')}>
                  <div className="grid grid-cols-2 gap-2">
                    {[
                      { value: 'Standard' as const, label: t('newCapability.audienceStandard') },
                      { value: 'YoungLearner' as const, label: t('newCapability.audienceYoungLearner') },
                    ].map((option) => {
                      const active = pedagogicalAudience === option.value;
                      return (
                        <button
                          key={option.value}
                          type="button"
                          onClick={() => setPedagogicalAudience(option.value)}
                          className={`rounded-xl border px-3 py-2.5 text-sm font-medium transition-colors ${
                            active
                              ? 'border-brand-400/60 bg-brand-500/10 text-white'
                              : 'border-white/10 bg-white/[0.02] text-slate-300 hover:border-white/20'
                          }`}
                        >
                          {option.label}
                        </button>
                      );
                    })}
                  </div>
                </Field>
              )}

              <Field
                label={t('newStructuredLearning.learnNarrationLabel')}
                hint={t('newStructuredLearning.learnNarrationHint')}
              >
                <div className="grid grid-cols-2 gap-2">
                  {[
                    { value: false, label: t('newStructuredLearning.learnNarrationSingleLabel'), hint: t('newStructuredLearning.learnNarrationSingleHint') },
                    { value: true, label: t('newStructuredLearning.learnNarrationScenedLabel'), hint: t('newStructuredLearning.learnNarrationScenedHint') },
                  ].map((option) => {
                    const active = useScenedLecture === option.value;
                    return (
                      <button
                        key={String(option.value)}
                        type="button"
                        onClick={() => setUseScenedLecture(option.value)}
                        className={`rounded-xl border px-3 py-2.5 text-left text-sm font-medium transition-colors ${
                          active
                            ? 'border-brand-400/60 bg-brand-500/10 text-white'
                            : 'border-white/10 bg-white/[0.02] text-slate-300 hover:border-white/20'
                        }`}
                      >
                        <div>{option.label}</div>
                        <div className="mt-0.5 text-[11px] font-normal text-slate-400">{option.hint}</div>
                      </button>
                    );
                  })}
                </div>
              </Field>

              <div className="border-t border-white/10 pt-6">
                <h3 className="text-base font-semibold text-white">{t('newStructuredLearning.step6Title')}</h3>
                <p className="mt-1 text-sm text-slate-400">{t('newStructuredLearning.step6Subtitle')}</p>
              </div>

              <label className="flex items-center gap-2 text-sm text-slate-300">
                <input
                  type="checkbox"
                  checked={includeKnowledgeGraphEntities}
                  onChange={(e) => {
                    setIncludeKnowledgeGraphEntities(e.target.checked);
                    setIncludeKnowledgeGraphConnections(e.target.checked);
                  }}
                  className="h-4 w-4 shrink-0 rounded border-white/20 bg-white/[0.02] accent-brand-500 checked:!border-brand-500 checked:!bg-brand-500 focus:ring-2 focus:ring-brand-400/50"
                />
                {t('newStructuredLearning.knowledgeGraphToggle')}
              </label>

              <div className="border-t border-white/10 pt-6">
                <h3 className="text-base font-semibold text-white">{t('newStructuredLearning.perplexitySearchTitle')}</h3>
                <p className="mt-1 text-sm text-slate-400">{t('newStructuredLearning.perplexitySearchSubtitle')}</p>
              </div>

              <div className="space-y-4 rounded-xl border-2 border-emerald-500/40 bg-emerald-500/[0.06] p-4 shadow-[0_0_0_1px_rgba(16,185,129,0.15)]">
                <div className="flex items-center gap-2">
                  <Globe className="h-4 w-4 shrink-0 text-emerald-400" />
                  <p className="text-xs font-semibold uppercase tracking-wide text-emerald-300">
                    {t('newStructuredLearning.perplexitySearchBadge')}
                  </p>
                </div>
                <p className="text-xs text-slate-300 leading-relaxed">{t('newStructuredLearning.perplexitySearchHint')}</p>

                <Field label={t('newStructuredLearning.usePerplexitySearchLabel')}>
                  <label className="flex items-center gap-2.5 text-sm text-slate-200 cursor-pointer">
                    <input
                      type="checkbox"
                      checked={usePerplexitySearch}
                      onChange={(e) => setUsePerplexitySearch(e.target.checked)}
                      className="h-4 w-4 shrink-0 rounded border-emerald-400/40 bg-white/[0.02] accent-emerald-500 checked:!border-emerald-500 checked:!bg-emerald-500 text-emerald-500 focus:ring-2 focus:ring-emerald-400/50"
                    />
                    <span className="font-medium text-emerald-200">{t('newStructuredLearning.usePerplexitySearchToggle')}</span>
                  </label>
                </Field>
              </div>
            </div>
          )}

          {courseDesignTab === 'hypothesis' && (
            <div className="space-y-6 animate-fade-in">
              <Field label={t('newStructuredLearning.includeHypothesisStepLabel')} hint={t('newStructuredLearning.includeHypothesisStepHint')}>
                <label className="flex items-center gap-2 text-sm text-slate-300">
                  <input
                    type="checkbox"
                    checked={includeHypothesisStep}
                    onChange={(e) => setIncludeHypothesisStep(e.target.checked)}
                    className="h-4 w-4 shrink-0 rounded border-white/20 bg-white/[0.02] accent-brand-500 checked:!border-brand-500 checked:!bg-brand-500 focus:ring-2 focus:ring-brand-400/50"
                  />
                  {t('newStructuredLearning.includeHypothesisStepToggle')}
                </label>
              </Field>
            </div>
          )}

          {courseDesignTab === 'learn' && (
            <div className="space-y-6 animate-fade-in">
              {/* Deep Dive card/agent-chat options removed (2026-11-30): generation
                  already hardcodes includeDeepDiveStep=false (replaced by "Apply Your
                  Knowledge"), so these controls did nothing — see
                  StructuredLearningPedagogyService.cs. State vars kept and still sent
                  in the payload for backend compatibility, just no longer offered here. */}
              <Field label={t('newStructuredLearning.showQaProfessorStepLabel')} hint={t('newStructuredLearning.showQaProfessorStepHint')}>
                <label className="flex items-center gap-2 text-sm text-slate-300">
                  <input
                    type="checkbox"
                    checked={showQaProfessorStep}
                    onChange={(e) => setShowQaProfessorStep(e.target.checked)}
                    className="h-4 w-4 shrink-0 rounded border-white/20 bg-white/[0.02] accent-brand-500 checked:!border-brand-500 checked:!bg-brand-500 focus:ring-2 focus:ring-brand-400/50"
                  />
                  {t('newStructuredLearning.showQaProfessorStepToggle')}
                </label>
                <label className={`mt-2 flex items-center gap-2 pl-6 text-xs ${showQaProfessorStep ? 'text-slate-400' : 'text-slate-600'}`}>
                  <input
                    type="checkbox"
                    checked={enableQaProfessorVoice}
                    disabled={!showQaProfessorStep}
                    onChange={(e) => setEnableQaProfessorVoice(e.target.checked)}
                    className="h-3.5 w-3.5 shrink-0 rounded border-white/20 bg-white/[0.02] accent-accent-500 checked:!border-accent-500 checked:!bg-accent-500 focus:ring-2 focus:ring-accent-400/50 disabled:opacity-40"
                  />
                  {t('newStructuredLearning.enableQaProfessorVoiceToggle')}
                </label>
              </Field>
            </div>
          )}

          {courseDesignTab === 'inYourRole' && (
            <div className="space-y-6 animate-fade-in">
              <Field label={t('newStructuredLearning.includeWorkplaceApplicationStepLabel')} hint={t('newCapability.includeProductionStepHint')}>
                <label className="flex items-center gap-2 text-sm text-slate-300">
                  <input
                    type="checkbox"
                    checked={includeProductionStep}
                    onChange={(e) => setIncludeProductionStep(e.target.checked)}
                    className="h-4 w-4 shrink-0 rounded border-white/20 bg-white/[0.02] accent-brand-500 checked:!border-brand-500 checked:!bg-brand-500 focus:ring-2 focus:ring-brand-400/50"
                  />
                  {t('newStructuredLearning.includeWorkplaceApplicationStepToggle')}
                </label>
              </Field>
            </div>
          )}

          {courseDesignTab === 'recall' && (
            <div className="space-y-6 animate-fade-in">
              <Field label={t('newStructuredLearning.includeRecallStepLabel')} hint={t('newStructuredLearning.includeRecallStepHint')}>
                <label className="flex items-center gap-2 text-sm text-slate-300">
                  <input
                    type="checkbox"
                    checked={includeRecallStep}
                    onChange={(e) => setIncludeRecallStep(e.target.checked)}
                    className="h-4 w-4 shrink-0 rounded border-white/20 bg-white/[0.02] accent-brand-500 checked:!border-brand-500 checked:!bg-brand-500 focus:ring-2 focus:ring-brand-400/50"
                  />
                  {t('newStructuredLearning.includeRecallStepToggle')}
                </label>
              </Field>

              <Field label={t('newCapability.recallItemsRequiredLabel')} hint={t('newCapability.recallItemsRequiredHint')}>
                <input
                  type="number"
                  min={1}
                  max={recallGenerationMode === 'Static' ? 3 : 10}
                  step={1}
                  placeholder={t('newCapability.useDefaultPlaceholder')}
                  value={recallItemsRequired}
                  onChange={(e) => setRecallItemsRequired(e.target.value)}
                  disabled={!includeRecallStep}
                  className="input"
                />
              </Field>

              <Field label={t('newStructuredLearning.recallGenerationModeLabel')} hint={t('newStructuredLearning.recallGenerationModeHint')}>
                <div className="grid grid-cols-2 gap-2" style={includeRecallStep ? undefined : { opacity: 0.5, pointerEvents: 'none' }}>
                  {(
                    [
                      { value: 'Dynamic' as const, label: t('newStructuredLearning.generationModeDynamic') },
                      { value: 'Static' as const, label: t('newStructuredLearning.generationModeStatic') },
                    ]
                  ).map((option) => {
                    const active = recallGenerationMode === option.value;
                    return (
                      <button
                        key={option.value}
                        type="button"
                        onClick={() => {
                          setRecallGenerationMode(option.value);
                          if (option.value === 'Static' && recallItemsRequired.trim() !== '' && Number.parseInt(recallItemsRequired, 10) > 3) {
                            setRecallItemsRequired('3');
                          }
                        }}
                        className={`rounded-xl border px-3 py-2.5 text-sm font-medium transition-colors ${
                          active
                            ? 'border-brand-400/60 bg-brand-500/10 text-white'
                            : 'border-white/10 bg-white/[0.02] text-slate-300 hover:border-white/20'
                        }`}
                      >
                        {option.label}
                      </button>
                    );
                  })}
                </div>
              </Field>
            </div>
          )}

          {courseDesignTab === 'assessment' && (
            <div className="space-y-6 animate-fade-in">
              <Field label={t('newStructuredLearning.includeAssessmentStepLabel')}>
                <label className="flex items-center gap-2 text-sm text-slate-300">
                  <input
                    type="checkbox"
                    checked={includeAssessmentStep}
                    onChange={(e) => setIncludeAssessmentStep(e.target.checked)}
                    className="h-4 w-4 shrink-0 rounded border-white/20 bg-white/[0.02] accent-brand-500 checked:!border-brand-500 checked:!bg-brand-500 focus:ring-2 focus:ring-brand-400/50"
                  />
                  {t('newStructuredLearning.includeAssessmentStepToggle')}
                </label>
              </Field>

              <Field label={t('newStructuredLearning.assessmentQuestionTypeLabel')}>
                <div className="grid grid-cols-2 gap-2" style={includeAssessmentStep ? undefined : { opacity: 0.5, pointerEvents: 'none' }}>
                  {(
                    [
                      { value: 'MultipleChoice' as const, label: t('newStructuredLearning.assessmentQuestionTypeMultipleChoice') },
                      { value: 'OpenEnded' as const, label: t('newStructuredLearning.assessmentQuestionTypeOpenEnded') },
                    ]
                  ).map((option) => {
                    const active = assessmentQuestionType === option.value;
                    return (
                      <button
                        key={option.value}
                        type="button"
                        onClick={() => setAssessmentQuestionType(option.value)}
                        className={`rounded-xl border px-3 py-2.5 text-sm font-medium transition-colors ${
                          active
                            ? 'border-brand-400/60 bg-brand-500/10 text-white'
                            : 'border-white/10 bg-white/[0.02] text-slate-300 hover:border-white/20'
                        }`}
                      >
                        {option.label}
                      </button>
                    );
                  })}
                </div>
              </Field>

              <Field
                label={t('newCapability.assessmentQuestionsPerRoundLabel')}
                hint={t('newCapability.assessmentQuestionsPerRoundHint')}
              >
                <input
                  type="number"
                  min={1}
                  max={assessmentGenerationMode === 'Static' ? 3 : 10}
                  step={1}
                  placeholder={t('newCapability.useDefaultPlaceholder')}
                  value={assessmentQuestionsPerRound}
                  onChange={(e) => setAssessmentQuestionsPerRound(e.target.value)}
                  disabled={!includeAssessmentStep}
                  className="input"
                />
              </Field>

              <Field label={t('newStructuredLearning.assessmentGenerationModeLabel')} hint={t('newStructuredLearning.assessmentGenerationModeHint')}>
                <div className="grid grid-cols-2 gap-2" style={includeAssessmentStep ? undefined : { opacity: 0.5, pointerEvents: 'none' }}>
                  {(
                    [
                      { value: 'Dynamic' as const, label: t('newStructuredLearning.generationModeDynamic') },
                      { value: 'Static' as const, label: t('newStructuredLearning.generationModeStatic') },
                    ]
                  ).map((option) => {
                    const active = assessmentGenerationMode === option.value;
                    return (
                      <button
                        key={option.value}
                        type="button"
                        onClick={() => {
                          setAssessmentGenerationMode(option.value);
                          if (option.value === 'Static' && assessmentQuestionsPerRound.trim() !== '' && Number.parseInt(assessmentQuestionsPerRound, 10) > 3) {
                            setAssessmentQuestionsPerRound('3');
                          }
                        }}
                        className={`rounded-xl border px-3 py-2.5 text-sm font-medium transition-colors ${
                          active
                            ? 'border-brand-400/60 bg-brand-500/10 text-white'
                            : 'border-white/10 bg-white/[0.02] text-slate-300 hover:border-white/20'
                        }`}
                      >
                        {option.label}
                      </button>
                    );
                  })}
                </div>
              </Field>
            </div>
          )}

          <WizardNav onBack={() => setStep(1)} onNext={() => setStep(3)} nextDisabled={!hasVisitedAllCourseDesignTabs} />
        </div>
      )}

      {step === 3 && (
        <div className="animate-fade-in space-y-6">
          <div>
            <h2 className="text-2xl font-bold text-white">{t('newStructuredLearning.step7Title')}</h2>
            <p className="mt-1 text-slate-400">{t('newStructuredLearning.step7Subtitle')}</p>
          </div>

          <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
            <TypeOptionCard
              icon={FileText}
              title={t('newStructuredLearning.materialTypes.pdfTitle')}
              description={t('newStructuredLearning.materialTypes.pdfDescription')}
              selected={sourceType === 'pdf'}
              onClick={() => setSourceType('pdf')}
            />
            <TypeOptionCard
              icon={MessageSquareText}
              title={t('newStructuredLearning.materialTypes.textTitle')}
              description={t('newStructuredLearning.materialTypes.textDescription')}
              selected={sourceType === 'text'}
              onClick={() => setSourceType('text')}
            />
          </div>

          <WizardNav onBack={() => setStep(2)} onNext={() => setStep(4)} />
        </div>
      )}

      {step === 4 && (
        <div className="animate-fade-in space-y-6">
          <div>
            <h2 className="text-2xl font-bold text-white">{t('newStructuredLearning.step8Title')}</h2>
            <p className="mt-1 text-slate-400">
              {sourceType === 'pdf'
                ? t('newStructuredLearning.step8SubtitlePdf')
                : t('newStructuredLearning.step8SubtitleText')}
            </p>
          </div>

          {autoLoadedPdfStatus && sourceType === 'pdf' && (
            <div className="flex items-center justify-between gap-3 rounded-xl border border-emerald-500/30 bg-emerald-500/10 p-4 text-xs text-emerald-300">
              <div className="flex items-center gap-2.5">
                <CheckCircle2 className="h-5 w-5 shrink-0 text-emerald-400" />
                <div>
                  <p className="font-semibold text-white">Documento PDF cargado automáticamente</p>
                  <p className="mt-0.5 text-emerald-300/80">{autoLoadedPdfStatus}</p>
                </div>
              </div>
              <div className="flex shrink-0 items-center gap-2">
                {file && (
                  <a
                    href={URL.createObjectURL(file)}
                    download={file.name}
                    target="_blank"
                    rel="noreferrer"
                    className="flex items-center gap-1.5 rounded-full border border-emerald-400/40 bg-emerald-500/10 px-3 py-1 font-semibold text-emerald-200 transition-colors hover:bg-emerald-500/20"
                  >
                    <Download className="h-3.5 w-3.5" />
                    Descargar PDF
                  </a>
                )}
                <span className="rounded-full bg-emerald-400/20 px-3 py-1 font-mono text-[11px] font-semibold text-emerald-200">
                  Data Lake
                </span>
              </div>
            </div>
          )}

          {replacingDocument && (
            <div className="flex items-center gap-2.5 rounded-xl border border-amber-500/30 bg-amber-500/10 p-4 text-xs font-medium text-amber-300">
              <RefreshCw className="h-4 w-4 shrink-0 animate-spin" />
              Reemplazando el documento en el Data Lake…
            </div>
          )}

          {replaceDocumentError && (
            <div className="flex items-start gap-2.5 rounded-xl border border-rose-500/30 bg-rose-500/10 p-4 text-xs font-medium text-rose-300">
              <AlertTriangle className="h-4 w-4 shrink-0" />
              {replaceDocumentError}
            </div>
          )}

          {sourceType === 'pdf' && <FileDropzone file={file} onFileSelected={handleReplaceFile} />}

          {sourceType === 'text' && (
            <Field label={t('newStructuredLearning.ideaLabel')}>
              <textarea
                value={ideaText}
                onChange={(e) => setIdeaText(e.target.value)}
                rows={8}
                placeholder={t('newStructuredLearning.ideaPlaceholder')}
                className="input resize-none"
              />
            </Field>
          )}

          {sourceType === 'text' && (
            <Field
              label={t('newStructuredLearning.strictSyllabusModeLabel')}
              hint={t('newStructuredLearning.strictSyllabusModeHint')}
            >
              <label className="flex items-center gap-2 text-sm text-slate-300">
                <input
                  type="checkbox"
                  checked={strictSyllabusMode}
                  onChange={(e) => setStrictSyllabusMode(e.target.checked)}
                  className="h-4 w-4 rounded border-white/20 bg-white/[0.02]"
                />
                {t('newStructuredLearning.strictSyllabusModeToggle')}
              </label>
            </Field>
          )}

          <WizardNav onBack={() => setStep(3)} onNext={() => setStep(5)} nextDisabled={!canAdvanceFromStep8} />
        </div>
      )}

      {step === 5 && (
        <div className="animate-fade-in space-y-6">
          <div>
            <h2 className="text-2xl font-bold text-white">{t('newStructuredLearning.step9Title')}</h2>
            <p className="mt-1 text-slate-400">{t('newStructuredLearning.step9Subtitle')}</p>
          </div>

          <div className="space-y-2 rounded-2xl border border-white/10 bg-white/[0.03] p-4">
            <SummaryRow label={t('newStructuredLearning.summaryDocumentName')} value={documentName} />
            {authorName.trim() && (
              <SummaryRow label={t('newStructuredLearning.authorNameLabel')} value={authorName.trim()} />
            )}
            <SummaryRow
              label={t('newStructuredLearning.summaryCourseType')}
              value={courseType === 'enterprise' ? t('newStructuredLearning.courseTypeEnterprise') : t('newStructuredLearning.courseTypeAcademic')}
            />
            {courseType === 'enterprise' && targetSkill && (
              <>
                <SummaryRow label={t('newStructuredLearning.companyCatalogSkillLabel')} value={targetSkill} />
                <SummaryRow label={t('newStructuredLearning.summarySkillCategory')} value={getCategoryBadgeText(careerCategory)} />
                {ownerDepartment && (
                  <SummaryRow label={t('newStructuredLearning.summaryOwnerDepartment')} value={ownerDepartment} />
                )}
              </>
            )}
            {courseType === 'academic' && (
              <>
                <SummaryRow
                  label={t('newStructuredLearning.summaryDomainSubject')}
                  value={subjects.find((s) => s.SubjectId === subjectId)?.Name ?? t('structuredLearningDetail.unassigned')}
                />
                <SummaryRow
                  label={t('newStructuredLearning.summaryDomainType')}
                  value={topics.find((t) => t.StructuredLearningTopicId === topicId)?.Name ?? t('structuredLearningDetail.unassigned')}
                />
              </>
            )}
            <SummaryRow
              label={t('newStructuredLearning.summaryLanguage')}
              value={languageCode === 'en' ? t('common.languageEnglish') : t('common.languageSpanish')}
            />
            <SummaryRow
              label={t('newStructuredLearning.summarySource')}
              value={
                sourceType === 'pdf'
                  ? `${t('newStructuredLearning.sourcePdf')}${file ? ` — ${file.name}` : ''}`
                  : t('newStructuredLearning.sourceText')
              }
            />
            {sourceType === 'pdf' && autoLoadedPdfStatus && (
              <p className="pt-1 text-xs text-emerald-300/80">{autoLoadedPdfStatus}</p>
            )}
            <SummaryRow
              label={t('newStructuredLearning.summaryPerplexitySearch')}
              value={usePerplexitySearch ? t('common.yes') : t('common.no')}
            />
          </div>

          <WizardNav onBack={() => setStep(4)} onNext={goToDesignStep} />
        </div>
      )}

      {step === 6 && (
        <div className="animate-fade-in space-y-6">
          <div>
            <div className="flex flex-wrap items-center justify-between gap-2">
              <h2 className="text-2xl font-bold text-white">{t('newStructuredLearning.step10Title')}</h2>
              <div className="inline-flex max-w-full items-center gap-1.5 rounded-full border border-white/10 bg-white/[0.04] px-2.5 py-1 text-xs text-slate-400">
                <FileText className="h-3.5 w-3.5 shrink-0 text-brand-300" />
                <span className="font-medium text-slate-300">
                  {sourceType === 'pdf' ? t('newStructuredLearning.sourcePdf') : t('newStructuredLearning.sourceText')}
                </span>
                {sourceType === 'pdf' && file && (
                  <>
                    <span className="text-slate-600">/</span>
                    <span className="truncate" title={file.name}>{file.name}</span>
                  </>
                )}
              </div>
            </div>
            <p className="mt-1 text-slate-400">{t('newStructuredLearning.step10Subtitle')}</p>
          </div>

          {outlineLoading && (
            <div className="flex items-start gap-3 rounded-2xl border border-white/10 bg-white/[0.03] p-6 text-sm text-slate-300">
              <RefreshCw className="mt-0.5 h-4 w-4 flex-shrink-0 animate-spin text-brand-400" />
              <div className="space-y-1">
                <p className="font-medium text-white">{t('newStructuredLearning.outlineLoading')}</p>
                <p className="text-slate-400">{t(outlineLoadingPhaseKeys[outlineLoadingPhaseIndex])}</p>
                <p className="text-xs text-slate-500">{t('newStructuredLearning.outlineLoadingHint')}</p>
              </div>
            </div>
          )}

          {!outlineLoading && outline && outline.length > 0 && (
            <>
              {outlineTotalTokens !== null && (
                <div className="rounded-xl border border-white/10 bg-white/[0.03] px-3 py-2 text-xs text-slate-400">
                  {t('newStructuredLearning.documentSizeLabel')}: {outlineTotalCharacters?.toLocaleString()}{' '}
                  {t('newStructuredLearning.documentSizeCharacters')} · {outlineTotalTokens.toLocaleString()}{' '}
                  {t('newStructuredLearning.documentSizeTokens')}
                </div>
              )}

              {outlineCoverageReport && (
                <div
                  className={`rounded-xl border p-3 text-xs font-medium ${
                    outlineCoverageReport.IsComplete
                      ? 'border-emerald-500/20 bg-emerald-500/5 text-emerald-300'
                      : 'border-amber-500/20 bg-amber-500/5 text-amber-300'
                  }`}
                >
                  <div className="flex items-center gap-2 font-bold">
                    <span>{outlineCoverageReport.IsComplete ? '✅' : '⚠️'}</span>
                    <span>
                      {outlineCoverageReport.IsComplete
                        ? t('newStructuredLearning.coverageGuardrailCompleteTitle')
                        : t('newStructuredLearning.coverageGuardrailIncompleteTitle', { count: outlineCoverageReport.UnverifiedEngrams })}
                    </span>
                  </div>
                  <div className="mt-1 text-slate-300">
                    {t('newStructuredLearning.coverageGuardrailSummary', {
                      total: outlineCoverageReport.TotalEngrams,
                      verbatim: outlineCoverageReport.VerbatimEngrams,
                      corrected: outlineCoverageReport.CorrectedEngrams,
                      unverified: outlineCoverageReport.UnverifiedEngrams,
                      coverage: Math.round(outlineCoverageReport.CoverageRatio * 100),
                    })}
                  </div>
                  {outlineCoverageReport.RecoveredEngrams > 0 && (
                    <div className="mt-1 text-emerald-300">
                      {t('newStructuredLearning.coverageGuardrailRecovered', {
                        count: outlineCoverageReport.RecoveredEngrams,
                      })}
                    </div>
                  )}
                  {outlineCoverageReport.MissingSegments.length > 0 && (
                    <div className="mt-2 space-y-1.5 border-t border-amber-500/20 pt-2">
                      <div className="font-bold text-amber-200">
                        {t('newStructuredLearning.coverageGuardrailMissingTitle', {
                          count: outlineCoverageReport.MissingSegments.length,
                        })}
                      </div>
                      {outlineCoverageReport.MissingSegments.map((segment, index) => (
                        <div key={index} className="rounded-lg bg-black/20 p-2 text-[11px] leading-relaxed">
                          <div className="text-slate-300">"{segment.Snippet}" ({segment.WordCount} {t('newStructuredLearning.coverageGuardrailWords')})</div>
                          <div className="mt-0.5 text-amber-300">{t('newStructuredLearning.coverageGuardrailReasonLabel')}: {segment.Reason}</div>
                        </div>
                      ))}
                    </div>
                  )}
                </div>
              )}

              <div className="flex flex-wrap items-center gap-3">
                <button
                  type="button"
                  onClick={() => loadOutlinePreview()}
                  disabled={outlineLoading}
                  className="inline-flex items-center gap-2 rounded-xl bg-amber-500 px-5 py-3 text-sm font-bold text-slate-950 shadow-lg shadow-amber-500/30 transition hover:bg-amber-400 hover:shadow-amber-400/40 disabled:cursor-not-allowed disabled:opacity-50"
                >
                  <RefreshCw className="h-5 w-5" />
                  {t('newStructuredLearning.outlineRegenerate')}
                </button>
                <button
                  type="button"
                  onClick={handleDownloadOutlinePdf}
                  disabled={downloadingOutlinePdf || outlineLoading}
                  className="inline-flex items-center gap-2 rounded-xl border border-emerald-500/30 bg-emerald-500/10 px-5 py-3 text-sm font-bold text-emerald-300 shadow-lg shadow-emerald-500/10 transition hover:bg-emerald-500/20 disabled:cursor-not-allowed disabled:opacity-50"
                >
                  {downloadingOutlinePdf ? <RefreshCw className="h-5 w-5 animate-spin" /> : <FileText className="h-5 w-5" />}
                  {t('newStructuredLearning.downloadOutlinePdf')}
                </button>
                <button
                  type="button"
                  onClick={() => openOptimizer('Course')}
                  disabled={outlineLoading}
                  className="inline-flex items-center gap-2 rounded-xl border border-brand-400/30 bg-brand-500/10 px-5 py-3 text-sm font-bold text-brand-300 shadow-lg shadow-brand-500/10 transition hover:bg-brand-500/20 disabled:cursor-not-allowed disabled:opacity-50"
                >
                  <Wrench className="h-5 w-5" />
                  {t('newStructuredLearning.optimizeCourseButton')}
                </button>
              </div>
              {downloadOutlinePdfError && <div className="text-xs text-red-300">{downloadOutlinePdfError}</div>}
              <div className="flex flex-col gap-2">
                <textarea
                  value={refineTitlesInstruction}
                  onChange={(e) => setRefineTitlesInstruction(e.target.value)}
                  placeholder={t('newStructuredLearning.refineTitlesPlaceholder')}
                  rows={4}
                  className="w-full resize-y rounded-lg border border-white/10 bg-white/[0.03] px-2.5 py-2 text-xs text-white placeholder:text-slate-500"
                />
                <button
                  type="button"
                  onClick={handleRefineTitles}
                  disabled={refiningTitles}
                  className="inline-flex w-fit shrink-0 items-center gap-1.5 text-xs font-medium text-brand-300 hover:text-brand-200 disabled:opacity-50"
                >
                  {refiningTitles ? <RefreshCw className="h-3.5 w-3.5 animate-spin" /> : <Sparkles className="h-3.5 w-3.5" />}
                  {t('newStructuredLearning.refineTitlesButton')}
                </button>
              </div>
              {refineTitlesError && <div className="text-xs text-red-300">{refineTitlesError}</div>}

              {outline.some((chapter) => chapter.Nodes.some((node) => node.HasSparseContent)) && (
                <div className="space-y-2 rounded-xl border border-amber-500/20 bg-amber-500/5 p-3 text-xs text-amber-200">
                  <div>
                    ⚠️ {outline.reduce((sum, c) => sum + c.Nodes.filter((n) => n.HasSparseContent).length, 0)}{' '}
                    {t('newStructuredLearning.sparseContentWarning')}
                  </div>
                  <label className="flex items-center gap-2">
                    <input
                      type="checkbox"
                      checked={expandSparseContent}
                      onChange={(e) => setExpandSparseContent(e.target.checked)}
                    />
                    {t('newStructuredLearning.expandSparseContentLabel')}
                  </label>
                  {expandSparseContent && (
                    <div className="flex flex-wrap items-center gap-4 pl-6">
                      <label className="flex items-center gap-2">
                        {t('newStructuredLearning.contentExpansionModelLabel')}:
                        <select
                          value={contentExpansionModel}
                          onChange={(e) => setContentExpansionModel(e.target.value as 'Main' | 'Economy')}
                          className="rounded-lg border border-white/10 bg-slate-800 px-2 py-1 text-white"
                        >
                          <option value="Main" className="bg-slate-800 text-white">
                            {t('newStructuredLearning.contentExpansionModelMain')}
                          </option>
                          <option value="Economy" className="bg-slate-800 text-white">
                            {t('newStructuredLearning.contentExpansionModelEconomy')}
                          </option>
                        </select>
                      </label>
                      <label className="flex items-center gap-2">
                        <input
                          type="checkbox"
                          checked={useWebGroundingForExpansion}
                          onChange={(e) => setUseWebGroundingForExpansion(e.target.checked)}
                        />
                        {t('newStructuredLearning.useWebGroundingLabel')}
                      </label>
                    </div>
                  )}
                </div>
              )}

              <div className="space-y-4">
                {outline.map((chapter, chapterIndex) => (
                  <div key={chapterIndex} className="rounded-2xl border border-white/10 bg-white/[0.03] p-4">
                    <div className="flex items-center gap-2">
                      <input
                        type="text"
                        value={chapter.Title}
                        onChange={(e) => updateChapterTitle(chapterIndex, e.target.value)}
                        className="w-full bg-transparent font-semibold text-white outline-none focus:underline"
                      />
                      <span className="shrink-0 text-xs text-slate-500">{chapter.TotalTokens.toLocaleString()} tok</span>
                      <button
                        type="button"
                        onClick={() => openOptimizer(chapterIndex)}
                        title={t('newStructuredLearning.optimizeChapterButton')}
                        className="shrink-0 text-slate-500 hover:text-brand-300"
                      >
                        <Wrench className="h-3.5 w-3.5" />
                      </button>
                      <button
                        type="button"
                        onClick={() => deleteChapter(chapterIndex)}
                        title={t('newStructuredLearning.deleteChapterButton')}
                        className="shrink-0 text-slate-500 hover:text-red-400"
                      >
                        <Trash2 className="h-3.5 w-3.5" />
                      </button>
                    </div>
                    <div className="mt-3 space-y-2 pl-4">
                      {chapter.Nodes.map((node, nodeIndex) => {
                        const contentKey = `${chapterIndex}-${nodeIndex}`;
                        const isExpanded = expandedContentNodes.has(contentKey);
                        return (
                          <div key={nodeIndex} className="rounded-lg border border-transparent hover:border-white/10">
                            <div className="flex items-center gap-2 text-sm text-slate-300">
                              <span className="h-1.5 w-1.5 shrink-0 rounded-full bg-brand-400" />
                              <input
                                type="text"
                                value={node.Title}
                                onChange={(e) => updateNodeTitle(chapterIndex, nodeIndex, e.target.value)}
                                className="w-full bg-transparent text-sm text-slate-300 outline-none focus:underline"
                              />
                              {node.HasSparseContent && (
                                <span className="shrink-0 rounded-full bg-amber-500/10 px-2 py-0.5 text-[10px] text-amber-300" title={t('newStructuredLearning.sparseContentBadge')}>
                                  ⚠️
                                </span>
                              )}
                              {node.IsDidacticContent === false && (
                                <span
                                  className="shrink-0 rounded-full bg-orange-500/10 px-2 py-0.5 text-[10px] text-orange-300"
                                  title={`${t('newStructuredLearning.nonDidacticBadge')}${node.NonDidacticReason ? ` — ${node.NonDidacticReason}` : ''}`}
                                >
                                  ⚠️ {t('newStructuredLearning.nonDidacticBadgeShort')}
                                </span>
                              )}
                              {node.ImageDataUrls && node.ImageDataUrls.length > 0 && (
                                <span
                                  className="shrink-0 rounded-full bg-sky-500/10 px-2 py-0.5 text-[10px] text-sky-300"
                                  title="Esta sección tiene imagen(es) real(es) del documento original — se describen al agente generador"
                                >
                                  🖼️ {node.ImageDataUrls.length}
                                </span>
                              )}
                              {node.Content !== undefined && (
                                <button
                                  type="button"
                                  onClick={() => toggleNodeContent(chapterIndex, nodeIndex)}
                                  className="shrink-0 text-[11px] font-medium text-brand-300 hover:text-brand-200"
                                >
                                  {isExpanded ? 'Ocultar texto fuente' : 'Ver texto fuente'}
                                </button>
                              )}
                              <button
                                type="button"
                                onClick={() => {
                                  const selection = { chapterIndex, nodeIndex };
                                  sessionStorage.setItem('humanos.editingEngram', JSON.stringify(selection));
                                  setEditingEngram(selection);
                                }}
                                title={languageCode === 'en' ? 'Edit or improve Engram' : 'Editar o mejorar Engram'}
                                className="shrink-0 rounded-md p-1 text-brand-300 hover:bg-brand-500/10 hover:text-brand-200"
                              >
                                <PencilLine className="h-3.5 w-3.5" />
                              </button>
                              <button
                                type="button"
                                onClick={() => deleteNode(chapterIndex, nodeIndex)}
                                title={t('newStructuredLearning.deleteNodeButton')}
                                className="shrink-0 text-slate-500 hover:text-red-400"
                              >
                                <Trash2 className="h-3 w-3" />
                              </button>
                            </div>
                            {isExpanded && node.Content !== undefined && (
                              <div className="ml-3.5 mt-1.5 mb-2">
                                <p className="mb-1 text-[11px] text-slate-500">
                                  Texto extraído del proceso en HumanOS para esta sección — revísalo y corrígelo antes de aprobar; esto es lo que se usará para generar la clase (en vez de que la IA lo invente).
                                </p>
                                {node.IsDidacticContent === false && (
                                  <p className="mb-2 rounded-lg border border-orange-500/30 bg-orange-500/10 px-2 py-1 text-[11px] text-orange-300">
                                    ⚠️ {t('newStructuredLearning.nonDidacticContentNote')}
                                    {node.NonDidacticReason ? ` ${node.NonDidacticReason}` : ''}
                                  </p>
                                )}
                                {node.ImageDataUrls && node.ImageDataUrls.length > 0 && (
                                  <div className="mb-2 flex flex-wrap gap-2">
                                    {node.ImageDataUrls.map((dataUrl, imgIndex) => (
                                      <button
                                        key={imgIndex}
                                        type="button"
                                        onClick={() => setLightboxImage(dataUrl)}
                                        title="Imagen real del documento original — ver tamaño completo"
                                      >
                                        <img
                                          src={dataUrl}
                                          alt={`Imagen ${imgIndex + 1} de ${node.Title}`}
                                          className="h-20 w-20 rounded-lg border border-white/10 object-cover transition-opacity hover:opacity-80"
                                        />
                                      </button>
                                    ))}
                                  </div>
                                )}
                                <textarea
                                  value={node.Content}
                                  onChange={(e) => updateNodeContent(chapterIndex, nodeIndex, e.target.value)}
                                  rows={6}
                                  className="w-full rounded-lg border border-white/10 bg-black/20 p-2 text-xs text-slate-200 outline-none focus:border-brand-400"
                                />
                              </div>
                            )}
                          </div>
                        );
                      })}
                    </div>
                  </div>
                ))}
              </div>
            </>
          )}


          {!outlineLoading && (!outline || outline.length === 0) && (
            <div className="space-y-3 rounded-2xl border border-white/10 bg-white/[0.03] p-6 text-sm text-slate-300">
              <p>{outlineError ?? t('newStructuredLearning.outlineNotFound')}</p>
              <button
                type="button"
                onClick={() => loadOutlinePreview()}
                className="inline-flex items-center gap-1.5 rounded-lg border border-white/10 bg-white/[0.02] px-3 py-1.5 text-xs font-medium text-slate-300 hover:border-white/20"
              >
                <RefreshCw className="h-3.5 w-3.5" />
                {t('newStructuredLearning.outlineRetry')}
              </button>
            </div>
          )}

          {submitError && (
            <div className="rounded-xl border border-red-500/20 bg-red-500/5 p-4 text-sm text-red-300">{submitError}</div>
          )}

          <WizardNav
            onBack={() => setStep(5)}
            onNext={handleSubmit}
            nextDisabled={outlineLoading || !outline || outline.length === 0 || submitting}
            nextLabel={submitting ? t('newStructuredLearning.starting') : t('newStructuredLearning.extractSections')}
            nextIcon={Sparkles}
          />
        </div>
      )}

      {editingEngram && outline?.[editingEngram.chapterIndex] && (
        <EngramImprovementModal
          courseName={documentName.trim()}
          courseSummary={[
            searchParams.get('description')?.trim(),
            documentName.trim(),
            outline.map((chapter) => chapter.Title).join(' → '),
          ].filter(Boolean).join('\n')}
          chapter={outline[editingEngram.chapterIndex]}
          chapterIndex={editingEngram.chapterIndex}
          selectedEngramIndex={editingEngram.nodeIndex}
          languageCode={languageCode}
          onClose={() => {
            sessionStorage.removeItem('humanos.editingEngram');
            setEditingEngram(null);
          }}
          onSaveManual={(content) => {
            updateNodeContent(editingEngram.chapterIndex, editingEngram.nodeIndex, content);
            sessionStorage.removeItem('humanos.editingEngram');
            setEditingEngram(null);
          }}
          onApplyProposal={(content, images) => {
            setOutline((current) =>
              current?.map((chapter, chapterIndex) =>
                chapterIndex !== editingEngram.chapterIndex
                  ? chapter
                  : {
                      ...chapter,
                      Nodes: chapter.Nodes.map((node, nodeIndex) =>
                        nodeIndex !== editingEngram.nodeIndex
                          ? node
                          : {
                              ...node,
                              Content: content,
                              ImageDataUrls: [
                                ...(node.ImageDataUrls ?? []),
                                ...images.map((image) => image.ImageDataUrl),
                              ],
                            },
                      ),
                    },
              ) ?? null,
            );
            sessionStorage.removeItem('humanos.editingEngram');
            setEditingEngram(null);
          }}
        />
      )}

      {pendingReplaceFile && (
        <div
          className="fixed inset-0 z-50 flex items-center justify-center bg-slate-950/70 p-4 backdrop-blur-sm animate-fade-in"
          role="dialog"
          aria-modal="true"
          onClick={cancelReplaceDocument}
        >
          <div
            className="w-full max-w-md rounded-2xl border border-amber-400/30 bg-gradient-to-b from-slate-900 to-slate-950 p-6 shadow-2xl shadow-amber-500/10"
            onClick={(e) => e.stopPropagation()}
          >
            <div className="flex items-center gap-3">
              <div className="flex h-12 w-12 shrink-0 items-center justify-center rounded-full bg-amber-400/15 text-amber-300">
                <RefreshCw className="h-6 w-6" />
              </div>
              <div>
                <h3 className="text-lg font-bold text-white">¿Reemplazar el documento?</h3>
                <p className="text-xs text-slate-400">Se actualizará el Data Lake de esta capacidad</p>
              </div>
            </div>

            <div className="mt-4 space-y-3 rounded-xl border border-white/10 bg-white/[0.03] p-4 text-sm text-slate-300">
              <p>
                Vas a reemplazar el documento actual con{' '}
                <span className="font-semibold text-emerald-300">"{pendingReplaceFile.name}"</span>.
              </p>
              <div className="flex items-start gap-2 rounded-lg border border-amber-400/20 bg-amber-400/5 p-3 text-xs text-amber-200">
                <AlertTriangle className="mt-0.5 h-4 w-4 shrink-0" />
                <span>El documento anterior se eliminará permanentemente del Data Lake y no podrá recuperarse.</span>
              </div>
            </div>

            <div className="mt-5 flex items-center justify-end gap-3">
              <button
                type="button"
                onClick={cancelReplaceDocument}
                className="rounded-xl px-4 py-2.5 text-sm font-medium text-slate-300 transition hover:bg-white/5 hover:text-white"
              >
                Cancelar
              </button>
              <button
                type="button"
                onClick={confirmReplaceDocument}
                className="flex items-center gap-2 rounded-xl bg-gradient-to-r from-amber-500 to-orange-500 px-5 py-2.5 text-sm font-bold text-slate-950 shadow-lg shadow-amber-500/30 transition hover:scale-[1.02]"
              >
                <RefreshCw className="h-4 w-4" />
                Sí, reemplazar
              </button>
            </div>
          </div>
        </div>
      )}

      {optimizerScope !== null && (
        <div
          className="fixed inset-0 z-50 flex items-center justify-center bg-slate-950/70 p-4 backdrop-blur-sm animate-fade-in"
          role="dialog"
          aria-modal="true"
          onClick={() => setOptimizerScope(null)}
        >
          <div
            className="max-h-[85vh] w-full max-w-2xl overflow-y-auto rounded-2xl border border-brand-400/30 bg-gradient-to-b from-slate-900 to-slate-950 p-6 shadow-2xl shadow-brand-500/10"
            onClick={(e) => e.stopPropagation()}
          >
            <div className="flex items-center justify-between">
              <div className="flex items-center gap-3">
                <div className="flex h-10 w-10 shrink-0 items-center justify-center rounded-full bg-brand-400/15 text-brand-300">
                  <Wrench className="h-5 w-5" />
                </div>
                <h3 className="text-lg font-bold text-white">
                  {optimizerScope === 'Course'
                    ? t('newStructuredLearning.optimizeCourseButton')
                    : t('newStructuredLearning.optimizeChapterButton')}
                </h3>
              </div>
              <button type="button" onClick={() => setOptimizerScope(null)} className="text-slate-500 hover:text-white">
                <X className="h-5 w-5" />
              </button>
            </div>

            {!optimizerProposal && (
              <div className="mt-5 space-y-4">
                <div className="rounded-xl border border-white/10 bg-white/[0.03] p-4 text-sm text-slate-300">
                  <div className="font-semibold text-white">{t('newStructuredLearning.optimizerCurrentStructure')}</div>
                  {optimizerScope === 'Course' ? (
                    <div className="mt-1 text-slate-400">
                      {t('newStructuredLearning.optimizerChaptersCount', { count: (outline ?? []).length })} ·{' '}
                      {t('newStructuredLearning.optimizerEngramsCount', {
                        count: (outline ?? []).reduce((sum, c) => sum + c.Nodes.length, 0),
                      })}
                    </div>
                  ) : (
                    <div className="mt-1 text-slate-400">
                      {t('newStructuredLearning.optimizerEngramsCount', {
                        count: outline?.[optimizerScope]?.Nodes.length ?? 0,
                      })}
                    </div>
                  )}
                </div>

                <Field label={t('newStructuredLearning.optimizerTargetEngramCount')}>
                  <input
                    type="number"
                    min={1}
                    value={optimizerTargetCount}
                    onChange={(e) => setOptimizerTargetCount(Math.max(1, Number(e.target.value) || 1))}
                    className="w-full rounded-lg border border-white/10 bg-white/[0.03] px-3 py-2 text-sm text-white"
                  />
                </Field>

                {optimizerScope === 'Course' && (
                  <div className="space-y-2 text-sm text-slate-300">
                    <label className="flex items-center gap-2">
                      <input
                        type="checkbox"
                        checked={optimizerPreserveChapters}
                        onChange={(e) => setOptimizerPreserveChapters(e.target.checked)}
                      />
                      {t('newStructuredLearning.optimizerPreserveChapters')}
                    </label>
                    <label className="flex items-center gap-2">
                      <input
                        type="checkbox"
                        checked={optimizerAllowConsolidation}
                        onChange={(e) => setOptimizerAllowConsolidation(e.target.checked)}
                      />
                      {t('newStructuredLearning.optimizerAllowConsolidation')}
                    </label>
                    <label className="flex items-center gap-2">
                      <input
                        type="checkbox"
                        checked={optimizerAllowExpansion}
                        onChange={(e) => setOptimizerAllowExpansion(e.target.checked)}
                      />
                      {t('newStructuredLearning.optimizerAllowExpansion')}
                    </label>
                  </div>
                )}

                <Field label={t('newStructuredLearning.optimizerGranularity')}>
                  <div className="flex gap-4 text-sm text-slate-300">
                    {(['Detailed', 'Balanced', 'Condensed'] as const).map((g) => (
                      <label key={g} className="flex items-center gap-1.5">
                        <input
                          type="radio"
                          name="optimizerGranularity"
                          checked={optimizerGranularity === g}
                          onChange={() => setOptimizerGranularity(g)}
                        />
                        {t(`newStructuredLearning.optimizerGranularity${g}`)}
                      </label>
                    ))}
                  </div>
                </Field>

                {optimizerError && <div className="text-xs text-red-300">{optimizerError}</div>}

                <button
                  type="button"
                  onClick={handleGenerateOptimizationProposal}
                  disabled={optimizerLoading}
                  className="inline-flex w-full items-center justify-center gap-2 rounded-xl bg-brand-500 px-5 py-3 text-sm font-bold text-slate-950 shadow-lg transition hover:bg-brand-400 disabled:cursor-not-allowed disabled:opacity-50"
                >
                  {optimizerLoading ? <RefreshCw className="h-5 w-5 animate-spin" /> : <Sparkles className="h-5 w-5" />}
                  {t('newStructuredLearning.optimizerGenerateProposal')}
                </button>
              </div>
            )}

            {optimizerProposal && (
              <div className="mt-5 space-y-4">
                <div
                  className={`rounded-xl border p-4 text-sm ${
                    optimizerProposal.Decision === 'Rejected'
                      ? 'border-red-500/30 bg-red-500/5 text-red-200'
                      : 'border-emerald-500/30 bg-emerald-500/5 text-emerald-200'
                  }`}
                >
                  <div className="font-bold">{optimizerProposal.Decision}</div>
                  <div className="mt-2 text-sm leading-relaxed opacity-90">{optimizerProposal.Rationale}</div>
                </div>

                {optimizerProposal.ValidationErrors?.length > 0 && (
                  <div className="rounded-xl border border-red-500/30 bg-red-950/20 p-4 text-sm text-red-200">
                    <div className="font-semibold text-red-300">{t('newStructuredLearning.optimizerValidationErrors')}</div>
                    <ul className="mt-2 list-disc space-y-1.5 pl-5 leading-relaxed">
                      {optimizerProposal.ValidationErrors.map((err, idx) => (
                        <li key={idx}>{err}</li>
                      ))}
                    </ul>
                  </div>
                )}

                <div className="rounded-xl border border-brand-400/30 bg-brand-500/10 p-4 text-sm text-brand-200">
                  <div className="font-semibold">{t('newStructuredLearning.optimizerRecommendedCount')}</div>
                  <div className="mt-1 text-2xl font-bold text-white">{optimizerProposal.RecommendedEngramCount}</div>
                </div>

                <div className="grid grid-cols-2 gap-3 text-sm text-slate-300">
                  <div className="rounded-lg border border-white/10 bg-white/[0.03] p-3">
                    <div className="text-xs text-slate-500">{t('newStructuredLearning.optimizerCurrentStructure')}</div>
                    <div className="mt-1 font-semibold text-white">
                      {optimizerProposal.CurrentChapterCount} cap. · {optimizerProposal.CurrentEngramCount} engrams
                    </div>
                  </div>
                  <div className="rounded-lg border border-white/10 bg-white/[0.03] p-3">
                    <div className="text-xs text-slate-500">{t('newStructuredLearning.optimizerProposedStructure')}</div>
                    <div className="mt-1 font-semibold text-white">
                      {optimizerProposal.ProposedChapterCount} cap. · {optimizerProposal.ProposedEngramCount} engrams
                    </div>
                  </div>
                </div>

                <div className="flex flex-wrap gap-3 text-xs">
                  <span className="rounded-full bg-white/[0.05] px-3 py-1 text-slate-300">
                    {t('newStructuredLearning.optimizerCoveragePreserved')}: {optimizerProposal.CoveragePercent.toFixed(1)}%
                  </span>
                  <span className="rounded-full bg-white/[0.05] px-3 py-1 text-slate-300">
                    {t('newStructuredLearning.optimizerContentModified')}: {optimizerProposal.ContentModified ? t('common.yes') : t('common.no')}
                  </span>
                  <span className="rounded-full bg-white/[0.05] px-3 py-1 text-slate-300">
                    {t('newStructuredLearning.optimizerContentRemoved')}: {optimizerProposal.ContentRemoved ? t('common.yes') : t('common.no')}
                  </span>
                </div>

                {optimizerProposal.ValidationErrors.length > 0 && (
                  <div className="space-y-1 rounded-lg border border-amber-500/20 bg-amber-500/5 p-3 text-xs text-amber-200">
                    {optimizerProposal.ValidationErrors.map((err, i) => (
                      <div key={i}>⚠️ {err}</div>
                    ))}
                  </div>
                )}

                <div className="flex items-center justify-end gap-3">
                  <button
                    type="button"
                    onClick={() => setOptimizerProposal(null)}
                    className="rounded-xl px-4 py-2.5 text-sm font-medium text-slate-300 transition hover:bg-white/5 hover:text-white"
                  >
                    {t('newStructuredLearning.optimizerDiscard')}
                  </button>
                  <button
                    type="button"
                    onClick={handleApplyOptimizationProposal}
                    disabled={!optimizerProposal.ProposedChapters || optimizerProposal.Decision === 'Rejected'}
                    className="flex items-center gap-2 rounded-xl bg-gradient-to-r from-brand-500 to-emerald-500 px-5 py-2.5 text-sm font-bold text-slate-950 shadow-lg transition hover:scale-[1.02] disabled:cursor-not-allowed disabled:opacity-50"
                  >
                    <CheckCircle2 className="h-4 w-4" />
                    {t('newStructuredLearning.optimizerApply')}
                  </button>
                </div>
              </div>
            )}
          </div>
        </div>
      )}
    </div>
  );
}

function Field({ label, hint, required, children }: { label: string; hint?: string; required?: boolean; children: ReactNode }) {
  return (
    <div>
      <label className="mb-1.5 block text-sm font-medium text-slate-300">
        {label}{required && <span className="ml-1 text-red-400" aria-hidden="true">*</span>}
      </label>
      {hint && <p className="mb-1.5 text-xs text-slate-500">{hint}</p>}
      {children}
    </div>
  );
}

function SummaryRow({ label, value }: { label: string; value: string }) {
  return (
    <div className="flex items-start justify-between gap-4 text-sm">
      <span className="text-slate-400">{label}</span>
      <span className="text-right font-medium text-white">{value}</span>
    </div>
  );
}

function WizardNav({
  onBack,
  onNext,
  nextDisabled,
  nextLabel,
  nextIcon: NextIcon = ArrowRight,
}: {
  onBack?: () => void;
  onNext: () => void;
  nextDisabled?: boolean;
  nextLabel?: string;
  nextIcon?: typeof ArrowRight;
}) {
  const { t } = useTranslation();
  const resolvedNextLabel = nextLabel ?? t('common.continue');
  return (
    <div className="flex items-center justify-between pt-4">
      {onBack ? (
        <button
          type="button"
          onClick={onBack}
          className="flex items-center gap-1.5 rounded-xl px-4 py-2.5 text-sm font-medium text-slate-400 hover:text-white"
        >
          <ArrowLeft className="h-4 w-4" />
          {t('common.back')}
        </button>
      ) : (
        <span />
      )}
      <button
        type="button"
        onClick={onNext}
        disabled={nextDisabled}
        className="flex items-center gap-2 rounded-xl bg-gradient-to-r from-brand-500 to-accent-500 px-5 py-2.5 text-sm font-semibold text-[#fff] shadow-lg shadow-brand-500/25 transition-transform enabled:hover:scale-[1.02] disabled:cursor-not-allowed disabled:opacity-40"
      >
        {resolvedNextLabel}
        <NextIcon className="h-4 w-4" />
      </button>
    </div>
  );
}
