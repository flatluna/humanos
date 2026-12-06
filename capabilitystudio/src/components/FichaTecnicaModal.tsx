import { useEffect, useMemo, useState } from 'react';
import { createPortal } from 'react-dom';
import { GraduationCap, X, Loader2, Download, Copy, Check, Plus, Trash2, Sparkles, Printer } from 'lucide-react';
import {
  generateStructuredLearningFichaTecnica,
  getStructuredLearningFichaTecnica,
  suggestStructuredLearningFichaTecnicaFields,
  type StructuredLearningDocumentDetail,
  type StructuredLearningFichaTecnicaAcademicCoordinator,
  type StructuredLearningFichaTecnicaCompetitorProgram,
  type StructuredLearningFichaTecnicaRequest,
} from '../lib/api/structuredLearningApi';
import FichaTecnicaDocumentView from './FichaTecnicaDocumentView';

interface FichaTecnicaModalProps {
  document: StructuredLearningDocumentDetail;
  onClose: () => void;
}

type FormState = Omit<
  StructuredLearningFichaTecnicaRequest,
  'courseName' | 'sourceDocumentFileName' | 'executiveSummary' | 'totalEngrams' | 'totalChapters' | 'totalImages' | 'totalEstimatedHours' | 'chapterTitles'
>;

// ---- Official Tecnológico de Monterrey catalogs (fixed, do not invent values) ----

const NATIONAL_SCHOOLS = [
  'Escuela de Arquitectura y Diseño',
  'Escuela de Ciencias Sociales y Gobierno',
  'Escuela de Humanidades y Educación',
  'Escuela de Ingeniería y Ciencias',
  'Escuela de Medicina y Ciencias de la Salud',
  'Escuela de Negocios',
  'Multiescuela',
];

const THEMATIC_AREAS_ADMIN_FINANZAS = [
  'Animación y Arte Digital', 'Ciencia Política', 'Transparencia y Combate a la Corrupción', 'Nutrición',
  'Arquitectura e Inmobiliaria', 'Ciudadanía', 'Administración de Proyectos y Desarrollo de Nuevos Productos',
  'Psicología', 'Design Thinking', 'Derecho', 'Agua Energía y Medio Ambiente', 'Salud', 'Diseño',
  'Desarrollo Económico', 'Alimentos', 'Capital Humano', 'Gestión y Planeación Urbana', 'Finanzas Públicas',
  'Calidad y Excelencia Operacional', 'Emprendimiento', 'Historia y Arte', 'Gestión Pública', 'Ciberseguridad',
  'Empresas Familiares', 'Resiliencia y Desarrollo Sostenible', 'Gobernanza Metropolitana', 'Diseño y Construcción',
  'Finanzas', 'Tecnología Aplicada al Diseño', 'Política Energética', 'Industria 4.0', 'Inteligencia de Negocios',
  'Comunicación', 'Política Pública', 'Innovación y Pensamiento Exponencial', 'Liderazgo y Gestión', 'Educación',
  'Prevención y Seguridad', 'TI Big Data y Data Analytics', 'Mercadotecnia', 'Ética', 'Relaciones Internacionales',
  'Negocios Internacionales', 'Idiomas', 'Ventas',
];

const THEMATIC_AREAS_SEA = [
  'Business', 'Excelencia Operacional', 'Tecnologías Digitales', 'Farmacéutica', 'Capital Humano',
  'Project Management', 'Arquitectura e Inmobiliaria', 'Comunicación', 'Liderazgo', 'Sustentabilidad', 'Diseño',
  'Humanidades', 'Marketing', 'Data Science', 'Gobierno', 'Educación', 'Ventas', 'Ciberseguridad', 'Derecho',
  'Transformación Digital', 'Finanzas', 'Inteligencia Artificial', 'Salud', 'Bienestar Integral',
];

const ORGANIZATIONAL_AREAS = ['Administración', 'Capital Humano', 'Finanzas', 'Mercadotecnia', 'Procesos', 'Sistemas', 'Ventas'];

const LEADERSHIP_LEVELS = [
  'Contribuidor Individual',
  'First Time Manager / High Potential',
  'Executive Manager',
  'Senior Manager / Líder de Líderes',
  'Top Manager',
];

const SPECIALIZATION_LEVELS = ['Principiante', 'Intermedio', 'Avanzado'];

const ALTERNATIVE_CREDENTIAL_TYPES = [
  'Microcertificado (20-49h) → Certificado Bronce',
  'Certificado de competencias (50-95h) → Certificado Plata',
  'Certificado de competencias (96-719h) → Certificado Oro',
  'Certificación (Certificado + 40h de PIDA) → Certificación Diamante',
];

const EMPTY_COORDINATOR: StructuredLearningFichaTecnicaAcademicCoordinator = { name: '', highestDegree: '', bio: '' };
const EMPTY_COMPETITOR: StructuredLearningFichaTecnicaCompetitorProgram = {
  name: '', programType: '', university: '', differentiator: '',
};

const EMPTY_FORM: FormState = {
  certificateName: '',
  alternativeCredentialName: '',
  modality: 'En línea',
  language: 'Español',
  level: 'Intermedio',
  knowledgeArea: '',
  alternativeCredentialType: '',
  nationalSchool: '',
  thematicAreaCatalog: 'SEA',
  thematicArea: '',
  targetPositions: '',
  yearsOfExperience: '',
  recommendedAcademicLevel: '',
  admissionRequirements: '',
  distinctiveTraits: '',
  organizationalAreas: [],
  industrySector: '',
  leadershipLevels: [],
  specializationLevels: [],
  academicCoordinators: [],
  syncHours: 0,
  asyncHours: 0,
  competitorPrograms: [],
  additionalNotes: '',
};

/** Counts every image attached to a section: real source illustrations
 * (extracted frames/photos) plus any illustration id referenced inside a
 * step's StepDataJson (AI-generated step illustrations). This is an
 * approximation shown to the reviewer, not an exact backend count. */
function countSectionImages(section: StructuredLearningDocumentDetail['Sections'][number]): number {
  const sourceCount = section.SourceIllustrations?.length ?? 0;
  const stepIllustrations = section.Steps.reduce((acc, step) => {
    if (!step.StepDataJson) return acc;
    const matches = step.StepDataJson.match(/IllustrationId/g);
    return acc + (matches?.length ?? 0);
  }, 0);
  return sourceCount + stepIllustrations;
}

/**
 * "Generar Ficha Técnica (Tec de Monterrey)" button's modal (2026-12-01) —
 * auto-computes the "Document summary" (Engrams/chapters/images/hours) from
 * the already-loaded document, then asks only for the fields that genuinely
 * cannot be derived from it, constraining the official fixed catalogs
 * (Escuela Nacional, Área Temática, Área Organizacional, Niveles) to
 * dropdowns/checkboxes so the agent never has to invent values.
 */
export default function FichaTecnicaModal({ document, onClose }: FichaTecnicaModalProps) {
  const [form, setForm] = useState<FormState>(EMPTY_FORM);
  const [generating, setGenerating] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [resultMarkdown, setResultMarkdown] = useState<string | null>(null);
  const [copied, setCopied] = useState(false);
  const [suggesting, setSuggesting] = useState(false);
  const [suggestError, setSuggestError] = useState<string | null>(null);
  const [loadingPersisted, setLoadingPersisted] = useState(true);
  const [generatedAtUtc, setGeneratedAtUtc] = useState<string | null>(null);

  // Load any previously saved Ficha Técnica (inputs + result) the moment the
  // modal opens, so closing/reopening it or reloading the page never loses
  // what the reviewer already entered or generated.
  useEffect(() => {
    let cancelled = false;
    (async () => {
      try {
        const persisted = await getStructuredLearningFichaTecnica(document.StructuredLearningDocumentId);
        if (cancelled || !persisted.HasData) return;
        if (persisted.InputsJson) {
          try {
            const savedInputs = JSON.parse(persisted.InputsJson) as Partial<StructuredLearningFichaTecnicaRequest>;
            // Only merge keys that belong to FormState (whitelisted via
            // EMPTY_FORM) — older persisted payloads may contain stray
            // PascalCase duplicates (e.g. from a previous server-side
            // re-serialization bug) that must never be spread into state,
            // or they'd silently ride along into every future submission.
            const whitelisted: Partial<FormState> = {};
            for (const key of Object.keys(EMPTY_FORM) as (keyof FormState)[]) {
              if (key in savedInputs) {
                (whitelisted as Record<string, unknown>)[key] = (savedInputs as Record<string, unknown>)[key];
              }
            }
            setForm((prev) => ({ ...prev, ...whitelisted }));
          } catch {
            // Ignore malformed saved inputs — keep the empty form.
          }
        }
        setResultMarkdown(persisted.MarkdownDocument ?? null);
        setGeneratedAtUtc(persisted.GeneratedAtUtc ?? null);
      } catch {
        // No saved Ficha Técnica yet, or load failed — start from a blank form.
      } finally {
        if (!cancelled) setLoadingPersisted(false);
      }
    })();
    return () => {
      cancelled = true;
    };
  }, [document.StructuredLearningDocumentId]);

  const summary = useMemo(() => {
    const sections = document.Sections ?? [];
    const chapterTitles = Array.from(new Set(sections.map((s) => s.ChapterTitle))).filter(Boolean);
    const totalImages = sections.reduce((acc, s) => acc + countSectionImages(s), 0);
    const totalMinutes = sections.reduce((acc, s) => acc + (s.EstimatedMinutesToComplete ?? 0), 0);
    return {
      totalEngrams: sections.length,
      totalChapters: chapterTitles.length,
      totalImages,
      totalEstimatedHours: Math.round((totalMinutes / 60) * 10) / 10,
      chapterTitles,
    };
  }, [document]);

  const updateField = <K extends keyof FormState>(key: K, value: FormState[K]) => {
    setForm((prev) => ({ ...prev, [key]: value }));
  };

  const toggleListValue = (key: 'organizationalAreas' | 'leadershipLevels' | 'specializationLevels', value: string, max?: number) => {
    setForm((prev) => {
      const current = prev[key];
      const has = current.includes(value);
      if (has) {
        return { ...prev, [key]: current.filter((v) => v !== value) };
      }
      if (max && current.length >= max) {
        return prev;
      }
      return { ...prev, [key]: [...current, value] };
    });
  };

  const thematicAreaOptions = form.thematicAreaCatalog === 'SEA' ? THEMATIC_AREAS_SEA : THEMATIC_AREAS_ADMIN_FINANZAS;

  const handleSuggest = async () => {
    if (suggesting) return;
    setSuggesting(true);
    setSuggestError(null);
    try {
      const suggestion = await suggestStructuredLearningFichaTecnicaFields(document.StructuredLearningDocumentId, {
        courseName: document.DocumentName,
        sourceDocumentFileName: document.SourceDocumentFileName,
        executiveSummary: document.ExecutiveSummary,
        totalEngrams: summary.totalEngrams,
        totalChapters: summary.totalChapters,
        totalEstimatedHours: summary.totalEstimatedHours,
        chapterTitles: summary.chapterTitles,
      });
      setForm((prev) => ({
        ...prev,
        certificateName: suggestion.CertificateName || prev.certificateName,
        alternativeCredentialName: suggestion.AlternativeCredentialName || prev.alternativeCredentialName,
        knowledgeArea: suggestion.KnowledgeArea || prev.knowledgeArea,
        level: suggestion.Level || prev.level,
        alternativeCredentialType: suggestion.AlternativeCredentialType || prev.alternativeCredentialType,
        nationalSchool: suggestion.NationalSchool || prev.nationalSchool,
        thematicAreaCatalog: suggestion.ThematicAreaCatalog || prev.thematicAreaCatalog,
        thematicArea: suggestion.ThematicArea || prev.thematicArea,
        targetPositions: suggestion.TargetPositions || prev.targetPositions,
        yearsOfExperience: suggestion.YearsOfExperience || prev.yearsOfExperience,
        recommendedAcademicLevel: suggestion.RecommendedAcademicLevel || prev.recommendedAcademicLevel,
        admissionRequirements: suggestion.AdmissionRequirements || prev.admissionRequirements,
        distinctiveTraits: suggestion.DistinctiveTraits || prev.distinctiveTraits,
        organizationalAreas: suggestion.OrganizationalAreas?.length ? suggestion.OrganizationalAreas : prev.organizationalAreas,
        industrySector: suggestion.IndustrySector || prev.industrySector,
        leadershipLevels: suggestion.LeadershipLevels?.length ? suggestion.LeadershipLevels : prev.leadershipLevels,
        specializationLevels: suggestion.SpecializationLevels?.length ? suggestion.SpecializationLevels : prev.specializationLevels,
        syncHours: suggestion.SyncHours || prev.syncHours,
        asyncHours: suggestion.AsyncHours || prev.asyncHours,
      }));
    } catch (err) {
      setSuggestError(err instanceof Error ? err.message : 'No se pudieron sugerir los campos.');
    } finally {
      setSuggesting(false);
    }
  };

  const addCoordinator = () => updateField('academicCoordinators', [...form.academicCoordinators, { ...EMPTY_COORDINATOR }]);
  const removeCoordinator = (i: number) => updateField('academicCoordinators', form.academicCoordinators.filter((_, idx) => idx !== i));
  const updateCoordinator = (i: number, patch: Partial<StructuredLearningFichaTecnicaAcademicCoordinator>) =>
    updateField('academicCoordinators', form.academicCoordinators.map((c, idx) => (idx === i ? { ...c, ...patch } : c)));

  const addCompetitor = () => updateField('competitorPrograms', [...form.competitorPrograms, { ...EMPTY_COMPETITOR }]);
  const removeCompetitor = (i: number) => updateField('competitorPrograms', form.competitorPrograms.filter((_, idx) => idx !== i));
  const updateCompetitor = (i: number, patch: Partial<StructuredLearningFichaTecnicaCompetitorProgram>) =>
    updateField('competitorPrograms', form.competitorPrograms.map((c, idx) => (idx === i ? { ...c, ...patch } : c)));

  const requiredFieldsMissing =
    !form.certificateName.trim() ||
    !form.knowledgeArea.trim() ||
    !form.nationalSchool.trim() ||
    !form.thematicArea.trim() ||
    form.syncHours + form.asyncHours <= 0;

  const handleGenerate = async () => {
    if (requiredFieldsMissing || generating) return;
    setGenerating(true);
    setError(null);
    try {
      const result = await generateStructuredLearningFichaTecnica(document.StructuredLearningDocumentId, {
        ...form,
        courseName: document.DocumentName,
        sourceDocumentFileName: document.SourceDocumentFileName,
        executiveSummary: document.ExecutiveSummary,
        totalEngrams: summary.totalEngrams,
        totalChapters: summary.totalChapters,
        totalImages: summary.totalImages,
        totalEstimatedHours: summary.totalEstimatedHours,
        chapterTitles: summary.chapterTitles,
      });
      setResultMarkdown(result.MarkdownDocument);
      setGeneratedAtUtc(new Date().toISOString());
    } catch (err) {
      setError(err instanceof Error ? err.message : 'No se pudo generar la Ficha Técnica.');
    } finally {
      setGenerating(false);
    }
  };

  const handleDownload = () => {
    if (!resultMarkdown) return;
    const blob = new Blob([resultMarkdown], { type: 'text/markdown;charset=utf-8' });
    const url = URL.createObjectURL(blob);
    const link = window.document.createElement('a');
    link.href = url;
    link.download = `ficha-tecnica-${(form.certificateName || 'certificado').toLowerCase().replace(/\s+/g, '-')}.md`;
    link.click();
    URL.revokeObjectURL(url);
  };

  const handleCopy = async () => {
    if (!resultMarkdown) return;
    await navigator.clipboard.writeText(resultMarkdown);
    setCopied(true);
    setTimeout(() => setCopied(false), 2000);
  };

  const handlePrint = () => window.print();

  return createPortal(
    // Rendered via a portal directly on document.body (2026-12-01) — this
    // makes `.ficha-modal-backdrop` a top-level sibling of the rest of the
    // app instead of being nested deep inside the page's layout tree, which
    // is required for the `@media print` CSS to cleanly hide everything
    // else with a simple `body > :not(.ficha-modal-backdrop)` rule (hiding
    // ancestors via visibility alone left their reserved layout space
    // behind, pushing the printable content thousands of pixels down).
    <div className="fixed inset-0 z-50 flex items-center justify-center bg-black/50 p-4 ficha-modal-backdrop" role="dialog" aria-modal="true">
      <div
        className={`rounded-2xl border-2 border-indigo-600 bg-slate-900 shadow-2xl w-full max-h-[90vh] flex flex-col ficha-modal-shell ${
          resultMarkdown ? 'max-w-5xl' : 'max-w-4xl'
        }`}
      >
        <div className="flex items-start justify-between gap-3 p-6 border-b border-white/10 ficha-modal-header ficha-no-print">
          <div className="flex items-start gap-3">
            <div className="flex-shrink-0 w-12 h-12 rounded-full bg-indigo-500/10 flex items-center justify-center border border-indigo-500/30">
              <GraduationCap className="text-indigo-400" size={28} />
            </div>
            <div>
              <h2 className="text-xl font-bold text-white">Generar Ficha Técnica Académica</h2>
              <p className="text-sm text-slate-400 mt-1">
                Formato institucional Tecnológico de Monterrey (Catálogo U4P LIVE), generado por un agente de IA a partir de este curso.
              </p>
            </div>
          </div>
          <button onClick={onClose} className="text-slate-400 hover:text-white cursor-pointer">
            <X size={22} />
          </button>
        </div>

        <div className="overflow-y-auto p-6 space-y-6 ficha-modal-body">
          {loadingPersisted && (
            <div className="flex items-center gap-2 text-sm text-slate-400">
              <Loader2 className="animate-spin" size={16} /> Cargando datos guardados…
            </div>
          )}
          {!loadingPersisted && !resultMarkdown && (
            <>
              <section>
                <h3 className="text-sm font-semibold text-indigo-300 mb-2">Resumen del documento (calculado automáticamente)</h3>
                <div className="grid grid-cols-2 sm:grid-cols-4 gap-3">
                  <SummaryStat label="Engrams" value={summary.totalEngrams} />
                  <SummaryStat label="Capítulos" value={summary.totalChapters} />
                  <SummaryStat label="Imágenes" value={summary.totalImages} />
                  <SummaryStat label="Horas estimadas" value={summary.totalEstimatedHours} />
                </div>
              </section>

              <section className="space-y-3">
                <div className="flex items-center justify-between">
                  <h3 className="text-sm font-semibold text-indigo-300">Nombre y Generalidades</h3>
                  <button
                    onClick={handleSuggest}
                    disabled={suggesting}
                    className="flex items-center gap-1 text-xs px-3 py-1.5 rounded-lg border border-indigo-500/40 text-indigo-300 hover:bg-indigo-500/10 cursor-pointer disabled:opacity-40 disabled:cursor-not-allowed"
                  >
                    {suggesting ? <Loader2 className="animate-spin" size={14} /> : <Sparkles size={14} />}
                    {suggesting ? 'Sugiriendo...' : 'Sugerir con IA'}
                  </button>
                </div>
                {suggestError && <p className="text-xs text-red-400">{suggestError}</p>}
                <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
                  <TextField label="Nombre del Certificado *" value={form.certificateName} onChange={(v) => updateField('certificateName', v)} placeholder="Certificado en..." />
                  <TextField label="Nombre de la Credencial Alternativa" value={form.alternativeCredentialName} onChange={(v) => updateField('alternativeCredentialName', v)} placeholder="Badge/insignia asociada" />
                  <TextField label="Modalidad" value={form.modality} onChange={(v) => updateField('modality', v)} />
                  <TextField label="Idioma" value={form.language} onChange={(v) => updateField('language', v)} />
                  <TextField label="Nivel" value={form.level} onChange={(v) => updateField('level', v)} placeholder="Básico / Intermedio / Avanzado" />
                  <TextField label="Área de Conocimiento *" value={form.knowledgeArea} onChange={(v) => updateField('knowledgeArea', v)} placeholder="Ej. Ciencia de Datos" />
                </div>
                <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
                  <NumberField label="Horas académicas síncronas *" value={form.syncHours} onChange={(v) => updateField('syncHours', v)} />
                  <NumberField label="Horas académicas asíncronas *" value={form.asyncHours} onChange={(v) => updateField('asyncHours', v)} />
                </div>
                <SelectField
                  label="Tipo de Credencial Alternativa (vacío = el agente elige por horas)"
                  value={form.alternativeCredentialType}
                  onChange={(v) => updateField('alternativeCredentialType', v)}
                  options={ALTERNATIVE_CREDENTIAL_TYPES}
                  allowEmpty
                />
              </section>

              <section className="space-y-3">
                <h3 className="text-sm font-semibold text-indigo-300">Escuela Nacional y Área Temática</h3>
                <SelectField label="Escuela Nacional *" value={form.nationalSchool} onChange={(v) => updateField('nationalSchool', v)} options={NATIONAL_SCHOOLS} />
                <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
                  <SelectField
                    label="Catálogo de Área Temática"
                    value={form.thematicAreaCatalog}
                    onChange={(v) => {
                      updateField('thematicAreaCatalog', v as 'AdministracionFinanzas' | 'SEA');
                      updateField('thematicArea', '');
                    }}
                    options={['SEA', 'AdministracionFinanzas']}
                  />
                  <SelectField label="Área Temática *" value={form.thematicArea} onChange={(v) => updateField('thematicArea', v)} options={thematicAreaOptions} />
                </div>
              </section>

              <section className="space-y-3">
                <h3 className="text-sm font-semibold text-indigo-300">Perfil Meta</h3>
                <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
                  <TextField label="Ocupa un puesto de" value={form.targetPositions} onChange={(v) => updateField('targetPositions', v)} />
                  <TextField label="Años de experiencia laboral" value={form.yearsOfExperience} onChange={(v) => updateField('yearsOfExperience', v)} />
                  <TextField label="Nivel académico recomendado" value={form.recommendedAcademicLevel} onChange={(v) => updateField('recommendedAcademicLevel', v)} />
                  <TextField label="Requisitos de admisión" value={form.admissionRequirements} onChange={(v) => updateField('admissionRequirements', v)} />
                </div>
                <TextField label="Otras características distintivas" value={form.distinctiveTraits} onChange={(v) => updateField('distinctiveTraits', v)} />
              </section>

              <section className="space-y-3">
                <h3 className="text-sm font-semibold text-indigo-300">Área Organizacional, Sector Industrial y Desarrollo Profesional</h3>
                <CheckboxGroup label="Área Organizacional (cualquier número)" options={ORGANIZATIONAL_AREAS} selected={form.organizationalAreas} onToggle={(v) => toggleListValue('organizationalAreas', v)} />
                <TextField label="Sector Industrial" value={form.industrySector} onChange={(v) => updateField('industrySector', v)} />
                <CheckboxGroup label="Nivel de Liderazgo (máx. 2)" options={LEADERSHIP_LEVELS} selected={form.leadershipLevels} onToggle={(v) => toggleListValue('leadershipLevels', v, 2)} />
                <CheckboxGroup label="Nivel de Especialización (1-2)" options={SPECIALIZATION_LEVELS} selected={form.specializationLevels} onToggle={(v) => toggleListValue('specializationLevels', v, 2)} />
              </section>

              <section className="space-y-3">
                <div className="flex items-center justify-between">
                  <h3 className="text-sm font-semibold text-indigo-300">Coordinadores Académicos (opcional)</h3>
                  <button onClick={addCoordinator} className="flex items-center gap-1 text-xs px-2 py-1 rounded-lg border border-white/10 text-slate-300 hover:bg-white/5 cursor-pointer">
                    <Plus size={14} /> Agregar
                  </button>
                </div>
                {form.academicCoordinators.map((coord, i) => (
                  <div key={i} className="border border-white/10 rounded-lg p-3 space-y-2 relative">
                    <button onClick={() => removeCoordinator(i)} className="absolute top-2 right-2 text-slate-500 hover:text-red-400 cursor-pointer">
                      <Trash2 size={14} />
                    </button>
                    <div className="grid grid-cols-1 sm:grid-cols-2 gap-2 pr-6">
                      <TextField label="Nombre" value={coord.name} onChange={(v) => updateCoordinator(i, { name: v })} />
                      <TextField label="Mayor grado académico" value={coord.highestDegree} onChange={(v) => updateCoordinator(i, { highestDegree: v })} />
                    </div>
                    <TextAreaField label="Semblanza" value={coord.bio} onChange={(v) => updateCoordinator(i, { bio: v })} rows={2} />
                  </div>
                ))}
              </section>

              <section className="space-y-3">
                <div className="flex items-center justify-between">
                  <h3 className="text-sm font-semibold text-indigo-300">Programas Competidores (opcional)</h3>
                  <button onClick={addCompetitor} className="flex items-center gap-1 text-xs px-2 py-1 rounded-lg border border-white/10 text-slate-300 hover:bg-white/5 cursor-pointer">
                    <Plus size={14} /> Agregar
                  </button>
                </div>
                {form.competitorPrograms.map((comp, i) => (
                  <div key={i} className="border border-white/10 rounded-lg p-3 space-y-2 relative">
                    <button onClick={() => removeCompetitor(i)} className="absolute top-2 right-2 text-slate-500 hover:text-red-400 cursor-pointer">
                      <Trash2 size={14} />
                    </button>
                    <div className="grid grid-cols-1 sm:grid-cols-2 gap-2 pr-6">
                      <TextField label="Nombre" value={comp.name} onChange={(v) => updateCompetitor(i, { name: v })} />
                      <TextField label="Tipo" value={comp.programType} onChange={(v) => updateCompetitor(i, { programType: v })} placeholder="Diplomado / Certificación / Curso" />
                      <TextField label="Universidad" value={comp.university} onChange={(v) => updateCompetitor(i, { university: v })} />
                      <TextField label="Diferenciador" value={comp.differentiator} onChange={(v) => updateCompetitor(i, { differentiator: v })} />
                    </div>
                  </div>
                ))}
              </section>

              <section>
                <TextAreaField
                  label="Notas adicionales (opcional)"
                  value={form.additionalNotes ?? ''}
                  onChange={(v) => updateField('additionalNotes', v)}
                  rows={3}
                  placeholder="Cualquier contexto adicional para el agente (costos sugeridos, acreditación de posgrado, etc.)"
                />
              </section>

              {error && <p className="text-sm text-red-400">{error}</p>}
            </>
          )}

          {resultMarkdown && (
            <section id="ficha-printable">
              <div className="flex items-center justify-between mb-3 ficha-no-print">
                <div>
                  <h3 className="text-sm font-semibold text-indigo-300">Ficha Técnica generada</h3>
                  {generatedAtUtc && (
                    <p className="text-xs text-slate-500 mt-0.5">
                      Guardada {new Date(generatedAtUtc).toLocaleString('es-MX')}
                    </p>
                  )}
                </div>
                <div className="flex gap-2">
                  <button onClick={() => setResultMarkdown(null)} className="flex items-center gap-1 text-xs px-3 py-1.5 rounded-lg border border-white/10 text-slate-300 hover:bg-white/5 cursor-pointer">
                    Editar datos / Regenerar
                  </button>
                  <button onClick={handleCopy} className="flex items-center gap-1 text-xs px-3 py-1.5 rounded-lg border border-white/10 text-slate-300 hover:bg-white/5 cursor-pointer">
                    {copied ? <Check size={14} /> : <Copy size={14} />} {copied ? 'Copiado' : 'Copiar'}
                  </button>
                  <button onClick={handlePrint} className="flex items-center gap-1 text-xs px-3 py-1.5 rounded-lg border border-white/10 text-slate-300 hover:bg-white/5 cursor-pointer">
                    <Printer size={14} /> Imprimir / PDF
                  </button>
                  <button onClick={handleDownload} className="flex items-center gap-1 text-xs px-3 py-1.5 rounded-lg border border-white/10 text-slate-300 hover:bg-white/5 cursor-pointer">
                    <Download size={14} /> Descargar .md
                  </button>
                </div>
              </div>
              <div className="max-h-[65vh] overflow-y-auto rounded-xl ficha-scroll-area">
                <FichaTecnicaDocumentView
                  markdown={resultMarkdown}
                  certificateName={form.certificateName || document.DocumentName}
                  generatedAtUtc={generatedAtUtc}
                />
              </div>
            </section>
          )}
        </div>

        <div className="flex justify-end gap-3 p-6 border-t border-white/10 ficha-no-print">
          <button onClick={onClose} className="px-4 py-2 rounded-lg font-medium text-slate-300 hover:bg-white/5 transition-all cursor-pointer">
            {resultMarkdown ? 'Cerrar' : 'Cancelar'}
          </button>
          {!resultMarkdown && !loadingPersisted && (
            <button
              onClick={handleGenerate}
              disabled={requiredFieldsMissing || generating}
              className="flex items-center gap-2 px-4 py-2 rounded-lg font-medium bg-indigo-600 text-white hover:bg-indigo-700 transition-all cursor-pointer disabled:opacity-40 disabled:cursor-not-allowed"
            >
              {generating ? <Loader2 className="animate-spin" size={16} /> : <GraduationCap size={16} />}
              {generating ? 'Generando...' : 'Generar Ficha Técnica'}
            </button>
          )}
        </div>
      </div>
    </div>,
    window.document.body,
  );
}

function SummaryStat({ label, value }: { label: string; value: number }) {
  return (
    <div className="rounded-lg border border-white/10 bg-white/5 px-3 py-2 text-center">
      <div className="text-lg font-bold text-white">{value}</div>
      <div className="text-xs text-slate-400">{label}</div>
    </div>
  );
}

function TextField({
  label,
  value,
  onChange,
  placeholder,
}: {
  label: string;
  value: string;
  onChange: (value: string) => void;
  placeholder?: string;
}) {
  return (
    <div>
      <label className="block text-xs font-medium text-slate-400 mb-1">{label}</label>
      <input
        type="text"
        value={value}
        onChange={(e) => onChange(e.target.value)}
        placeholder={placeholder}
        className="w-full px-3 py-2 border border-white/10 rounded-lg bg-white/5 text-white text-sm placeholder-slate-500 focus:outline-none focus:ring-2 focus:ring-indigo-500/50"
      />
    </div>
  );
}

function NumberField({ label, value, onChange }: { label: string; value: number; onChange: (value: number) => void }) {
  return (
    <div>
      <label className="block text-xs font-medium text-slate-400 mb-1">{label}</label>
      <input
        type="number"
        min={0}
        value={value}
        onChange={(e) => onChange(Number(e.target.value))}
        className="w-full px-3 py-2 border border-white/10 rounded-lg bg-white/5 text-white text-sm focus:outline-none focus:ring-2 focus:ring-indigo-500/50"
      />
    </div>
  );
}

function TextAreaField({
  label,
  value,
  onChange,
  rows,
  placeholder,
}: {
  label: string;
  value: string;
  onChange: (value: string) => void;
  rows?: number;
  placeholder?: string;
}) {
  return (
    <div>
      <label className="block text-xs font-medium text-slate-400 mb-1">{label}</label>
      <textarea
        value={value}
        onChange={(e) => onChange(e.target.value)}
        rows={rows ?? 3}
        placeholder={placeholder}
        className="w-full px-3 py-2 border border-white/10 rounded-lg bg-white/5 text-white text-sm placeholder-slate-500 focus:outline-none focus:ring-2 focus:ring-indigo-500/50"
      />
    </div>
  );
}

function SelectField({
  label,
  value,
  onChange,
  options,
  allowEmpty,
}: {
  label: string;
  value: string;
  onChange: (value: string) => void;
  options: string[];
  allowEmpty?: boolean;
}) {
  return (
    <div>
      <label className="block text-xs font-medium text-slate-400 mb-1">{label}</label>
      <select
        value={value}
        onChange={(e) => onChange(e.target.value)}
        className="w-full px-3 py-2 border border-white/10 rounded-lg bg-slate-800 text-white text-sm focus:outline-none focus:ring-2 focus:ring-indigo-500/50"
      >
        {allowEmpty && <option value="">— Selecciona —</option>}
        {!allowEmpty && !value && <option value="">— Selecciona —</option>}
        {options.map((o) => (
          <option key={o} value={o}>
            {o}
          </option>
        ))}
      </select>
    </div>
  );
}

function CheckboxGroup({
  label,
  options,
  selected,
  onToggle,
}: {
  label: string;
  options: string[];
  selected: string[];
  onToggle: (value: string) => void;
}) {
  return (
    <div>
      <label className="block text-xs font-medium text-slate-400 mb-1">{label}</label>
      <div className="flex flex-wrap gap-2">
        {options.map((o) => {
          const isSelected = selected.includes(o);
          return (
            <button
              key={o}
              type="button"
              onClick={() => onToggle(o)}
              className={`text-xs px-2.5 py-1 rounded-full border cursor-pointer transition-colors ${
                isSelected
                  ? 'bg-indigo-600 border-indigo-500 text-white'
                  : 'border-white/10 text-slate-300 hover:bg-white/5'
              }`}
            >
              {o}
            </button>
          );
        })}
      </div>
    </div>
  );
}
