import { useEffect, useState, type FormEvent, type ChangeEvent } from 'react';
import { useTranslation } from 'react-i18next';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useNavigate, useParams, useSearchParams } from 'react-router';
import {
  ArrowLeft,
  GraduationCap,
  Heart,
  Building2,
  ShieldCheck,
  FileText,
  Upload,
  Trash2,
  ExternalLink,
  X,
  Loader2,
  CheckCircle2,
  PlayCircle,
} from 'lucide-react';
import { useAuth } from '@/auth/AuthContext';
import { getDepartments, getJobRoles } from '@/api/orgStructureApi';
import {
  createSkill,
  getSkills,
  getSkillLinkedProcesses,
  updateSkill,
  uploadSkillDocument,
  deleteSkillDocument,
  type SaveSkillRequest,
  type SkillCategory,
  type SkillAssignmentScope,
  type SkillDto,
} from '@/api/skillsApi';
import {
  getProcessDocumentStructure,
  getProcessDocumentDetail,
  getProcessSkillRequirements,
  type ProcessSkillRequirementDto,
} from '@/api/processDocumentsApi';
import { BookOpen, ListChecks } from 'lucide-react';

const CATEGORY_OPTIONS: { id: SkillCategory; labelKey: string; icon: typeof GraduationCap }[] = [
  { id: 'job-skills', labelKey: 'skills.categoryTabs.job-skills.label', icon: GraduationCap },
  { id: 'soft-skills', labelKey: 'skills.categoryTabs.soft-skills.label', icon: Heart },
  { id: 'department-processes', labelKey: 'skills.categoryTabs.department-processes.label', icon: Building2 },
  { id: 'hr-processes', labelKey: 'skills.categoryTabs.hr-processes.label', icon: ShieldCheck },
];

const inputClass =
  'mt-1 w-full rounded-lg border border-slate-200 bg-white px-3 py-2 text-sm text-slate-900 outline-none focus:border-brand-500 dark:border-white/10 dark:bg-white/5 dark:text-white';
const labelClass = 'block text-xs font-medium text-slate-500 dark:text-white/50';

const ASSIGNMENT_SCOPE_OPTIONS: { value: SkillAssignmentScope; label: string; description: string }[] = [
  { value: 'COMPANY_WIDE_ESSENTIAL', label: 'HR & Compliance Essentials', description: 'Required for all employees.' },
  { value: 'DEPARTMENT_ESSENTIAL', label: 'Human Capabilities Essentials', description: 'Required for employees in selected departments.' },
  { value: 'JOB_ROLE_ESSENTIAL', label: 'Role Essentials', description: 'Required for employees in selected job roles.' },
];

export function SkillDetailPage() {
  const { t } = useTranslation();
  const { user } = useAuth();
  const tenantId = user!.tenantId;
  const navigate = useNavigate();
  const params = useParams<{ skillId?: string }>();
  const [searchParams] = useSearchParams();
  const queryClient = useQueryClient();

  const skillId = params.skillId;
  const initialCategory = (searchParams.get('category') as SkillCategory) || 'job-skills';

  const [category, setCategory] = useState<SkillCategory>(initialCategory);
  const [name, setName] = useState('');
  const [description, setDescription] = useState('');
  const [assignmentScope, setAssignmentScope] = useState<SkillAssignmentScope>('COMPANY_WIDE_ESSENTIAL');
  const [departmentIds, setDepartmentIds] = useState<string[]>([]);
  const [departmentSearch, setDepartmentSearch] = useState('');
  const [jobRoleIds, setJobRoleIds] = useState<string[]>([]);
  // Content depth ("L100"/"L200"/"L300") required for THIS skill by each
  // selected role — e.g. "Python Programming" can be L100 for Jr, L300 for Sr.
  const [jobRoleLevels, setJobRoleLevels] = useState<Record<string, string>>({});
  const [currentSkill, setCurrentSkill] = useState<SkillDto | null>(null);
  const [errorMessage, setErrorMessage] = useState<string | null>(null);

  // PDF Upload Modal State
  const [uploadModalOpen, setUploadModalOpen] = useState(false);
  const [selectedPdf, setSelectedPdf] = useState<File | null>(null);
  const [uploadError, setUploadError] = useState<string | null>(null);
  const [uploadSuccess, setUploadSuccess] = useState<string | null>(null);

  const skillsQuery = useQuery({
    queryKey: ['skills', tenantId],
    queryFn: () => getSkills(tenantId),
  });

  const jobRolesQuery = useQuery({
    queryKey: ['job-roles', tenantId],
    queryFn: () => getJobRoles(tenantId),
  });
  const departmentsQuery = useQuery({
    queryKey: ['departments', tenantId],
    queryFn: () => getDepartments(tenantId),
  });

  // Reverse lookup (ProcessSkillRequirement.MatchedSkillId) so HR can see which
  // processes already rely on this catalog skill before editing/deleting it.
  const linkedProcessesQuery = useQuery({
    queryKey: ['skill-linked-processes', skillId],
    queryFn: () => getSkillLinkedProcesses(skillId!),
    enabled: !!skillId,
  });

  // When this skill IS a process capability (created via "Save to Capability Catalog"),
  // sourceProcessDocumentId points back at the source document. Pull its full index
  // (chapters/steps/executive summary) and the skill matrix so this page shows
  // everything that will be handed to Studio to generate the course.
  const sourceProcessDocumentId = currentSkill?.sourceProcessDocumentId || null;

  const processStructureQuery = useQuery({
    queryKey: ['process-document-structure', sourceProcessDocumentId],
    queryFn: () => getProcessDocumentStructure(sourceProcessDocumentId!),
    enabled: !!sourceProcessDocumentId,
  });

  const processDetailQuery = useQuery({
    queryKey: ['process-document-detail', sourceProcessDocumentId],
    queryFn: () => getProcessDocumentDetail(sourceProcessDocumentId!),
    enabled: !!sourceProcessDocumentId,
  });

  const processOverallSummary = processDetailQuery.data?.processWideLearningRecommendation?.overallSummary;

  const processSkillRequirementsQuery = useQuery({
    queryKey: ['process-skill-requirements', sourceProcessDocumentId],
    queryFn: () => getProcessSkillRequirements(sourceProcessDocumentId!),
    enabled: !!sourceProcessDocumentId,
  });

  const CATEGORY_LABELS: Record<string, string> = {
    'job-skills': 'Technical',
    'soft-skills': 'Soft Skill',
    'department-processes': 'Department Process',
    'hr-processes': 'HR Process',
  };

  function requirementBadgeLabel(req: ProcessSkillRequirementDto): string {
    if (req.isAiSkill) return 'AI Skill (Mandatory)';
    return CATEGORY_LABELS[req.category?.toLowerCase()] || req.category;
  }

  useEffect(() => {
    if (skillId && skillsQuery.data) {
      const skill = skillsQuery.data.find((s) => s.skillId === skillId);
      if (skill) {
        setCurrentSkill(skill);
        setCategory(skill.category);
        setName(skill.name);
        setDescription(skill.description ?? '');
        setAssignmentScope(
          skill.assignmentScope === 'DEPARTMENT_ESSENTIAL' || skill.assignmentScope === 'JOB_ROLE_ESSENTIAL'
            ? skill.assignmentScope
            : skill.jobRoles.length > 0
              ? 'JOB_ROLE_ESSENTIAL'
              : 'COMPANY_WIDE_ESSENTIAL',
        );
        setDepartmentIds(skill.applicableDepartmentIds ?? []);
        setJobRoleIds(skill.jobRoles.map((r) => r.jobRoleId));
        setJobRoleLevels(
          Object.fromEntries(skill.jobRoles.filter((r) => r.requiredLevel).map((r) => [r.jobRoleId, r.requiredLevel as string])),
        );
      }
    }
  }, [skillId, skillsQuery.data]);

  const saveMutation = useMutation({
    mutationFn: (body: SaveSkillRequest) =>
      skillId ? updateSkill(skillId, body) : createSkill(tenantId, body),
    onSuccess: (savedSkill) => {
      void queryClient.invalidateQueries({ queryKey: ['skills', tenantId] });
      void queryClient.invalidateQueries({ queryKey: ['job-roles', tenantId] });
      if (!skillId) {
        // Redirect to edit page so user can upload document if creating new
        navigate(`/skills/${savedSkill.skillId}/edit`);
      } else {
        navigate(`/skills/${category}`);
      }
    },
    onError: (error: unknown) => {
      setErrorMessage(error instanceof Error ? error.message : t('common.unexpectedError'));
    },
  });

  const uploadPdfMutation = useMutation({
    mutationFn: ({ id, file }: { id: string; file: File }) => uploadSkillDocument(id, file),
    onSuccess: (updatedSkill) => {
      setCurrentSkill(updatedSkill);
      void queryClient.invalidateQueries({ queryKey: ['skills', tenantId] });
      setUploadModalOpen(false);
      setSelectedPdf(null);
      setUploadError(null);
      setUploadSuccess('El documento PDF fue subido correctamente al Data Lake.');
      setTimeout(() => setUploadSuccess(null), 4000);
    },
    onError: (error: unknown) => {
      setUploadError(error instanceof Error ? error.message : 'No se pudo subir el archivo PDF.');
    },
  });

  const deletePdfMutation = useMutation({
    mutationFn: (id: string) => deleteSkillDocument(id),
    onSuccess: (updatedSkill) => {
      setCurrentSkill(updatedSkill);
      void queryClient.invalidateQueries({ queryKey: ['skills', tenantId] });
    },
    onError: (error: unknown) => {
      setErrorMessage(error instanceof Error ? error.message : 'No se pudo eliminar el archivo.');
    },
  });

  function handleFileChange(e: ChangeEvent<HTMLInputElement>) {
    const file = e.target.files?.[0];
    if (!file) return;

    if (file.type !== 'application/pdf' && !file.name.toLowerCase().endsWith('.pdf')) {
      setUploadError('Por favor selecciona únicamente archivos en formato PDF (.pdf).');
      setSelectedPdf(null);
      return;
    }

    setUploadError(null);
    setSelectedPdf(file);
  }

  function handlePdfUploadSubmit() {
    if (!skillId || !selectedPdf) return;
    setUploadError(null);
    uploadPdfMutation.mutate({ id: skillId, file: selectedPdf });
  }

  function toggleJobRole(jobRoleId: string) {
    setJobRoleIds((prev) =>
      prev.includes(jobRoleId) ? prev.filter((id) => id !== jobRoleId) : [...prev, jobRoleId]
    );
  }

  function setJobRoleLevel(jobRoleId: string, level: string) {
    setJobRoleLevels((prev) => ({ ...prev, [jobRoleId]: level }));
  }

  function toggleSelectAllJobRoles() {
    const allIds = (jobRolesQuery.data ?? []).map((r) => r.jobRoleId);
    const allSelected = allIds.length > 0 && allIds.every((id) => jobRoleIds.includes(id));
    setJobRoleIds(allSelected ? [] : allIds);
  }

  function handleSubmit(event: FormEvent) {
    event.preventDefault();
    if (!name.trim()) return;
    if (assignmentScope === 'DEPARTMENT_ESSENTIAL' && departmentIds.length === 0) {
      setErrorMessage('Select at least one applicable department.');
      return;
    }
    if (assignmentScope === 'JOB_ROLE_ESSENTIAL' && jobRoleIds.length === 0) {
      setErrorMessage('Select at least one applicable job role.');
      return;
    }
    setErrorMessage(null);

    saveMutation.mutate({
      category,
      name: name.trim(),
      description: description.trim() || null,
      assignmentScope,
      applicableDepartmentIds: departmentIds,
      jobRoleLinks: jobRoleIds.map((jobRoleId) => ({
        jobRoleId,
        requiredLevel: jobRoleLevels[jobRoleId] || null,
      })),
    });
  }

  const allJobRoles = jobRolesQuery.data ?? [];
  const allSelected = allJobRoles.length > 0 && allJobRoles.every((r) => jobRoleIds.includes(r.jobRoleId));
  const filteredDepartments = (departmentsQuery.data ?? []).filter((department) =>
    department.name.toLowerCase().includes(departmentSearch.trim().toLowerCase()),
  );
  const showDepartments = assignmentScope !== 'COMPANY_WIDE_ESSENTIAL';
  const showJobRoles = assignmentScope !== 'COMPANY_WIDE_ESSENTIAL' && assignmentScope !== 'DEPARTMENT_ESSENTIAL';

  return (
    <div className="mx-auto max-w-3xl space-y-6">
      <div className="flex items-center gap-3">
        <button
          type="button"
          onClick={() => navigate(`/skills/${category}`)}
          className="flex h-9 w-9 items-center justify-center rounded-full border border-slate-200 bg-white text-slate-600 shadow-sm transition hover:bg-slate-50 dark:border-white/10 dark:bg-white/5 dark:text-white/70 dark:hover:bg-white/10"
        >
          <ArrowLeft className="h-4 w-4" />
        </button>
        <div>
          <div className="flex items-center gap-3">
            <h1 className="text-2xl font-semibold text-slate-900 dark:text-white">
              {skillId ? t('skills.editSkill') : t('skills.newSkill')}
            </h1>
            {skillId && (
              <span className="rounded-full bg-slate-100 px-3 py-1 font-mono text-xs text-slate-600 dark:bg-white/10 dark:text-white/60">
                ID: {skillId}
              </span>
            )}
          </div>
          <p className="text-xs text-slate-500 dark:text-white/50">
            {t('skills.title')}
          </p>
        </div>
      </div>

      {uploadSuccess && (
        <div className="flex items-center gap-2 rounded-xl border border-emerald-200 bg-emerald-50 px-4 py-3 text-xs text-emerald-800 dark:border-emerald-500/20 dark:bg-emerald-500/10 dark:text-emerald-300">
          <CheckCircle2 className="h-4 w-4 text-emerald-600 dark:text-emerald-400" />
          <span>{uploadSuccess}</span>
        </div>
      )}

      {currentSkill?.matchedCapabilityId && (
        <div className="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-3 rounded-2xl border border-emerald-200 bg-emerald-50 p-4 dark:border-emerald-500/20 dark:bg-emerald-500/10">
          <div className="flex items-center gap-3">
            <span className="flex h-9 w-9 shrink-0 items-center justify-center rounded-xl bg-emerald-600 text-white">
              <PlayCircle className="h-5 w-5" />
            </span>
            <div>
              <p className="text-xs font-semibold text-emerald-950 dark:text-emerald-200">
                Curso creado en Capability Studio: {currentSkill.matchedCapabilityName || currentSkill.name}
              </p>
              <p className="text-[11px] text-emerald-700 dark:text-emerald-300">
                Esta habilidad ya cuenta con un curso interactivo generado en Studio.
              </p>
            </div>
          </div>
          <a
            href={(() => {
              const studioPath =
                currentSkill.matchedCourseType === 'graph'
                  ? `/capabilities/${currentSkill.matchedCapabilityId}`
                  : `/structured-learning/${currentSkill.matchedCapabilityId}`;
              // Studio no longer supports being opened with a bare URL (2026-08-19) —
              // it requires a signed launch session minted by this endpoint, same
              // pattern as enterprise-evolution/ProjectPlanPage.tsx's CapabilityLink.
              return user
                ? `http://localhost:7071/api/humanos/studio-launch?oid=${encodeURIComponent(user.oid)}&tid=${encodeURIComponent(user.tid)}&email=${encodeURIComponent(user.email)}&returnTo=${encodeURIComponent(studioPath)}`
                : `http://localhost:3010${studioPath}`;
            })()}
            target="_blank"
            rel="noreferrer"
            className="inline-flex shrink-0 items-center gap-1.5 self-start sm:self-auto rounded-full bg-emerald-600 px-4 py-2 text-xs font-semibold text-white shadow-sm transition hover:bg-emerald-500"
          >
            <PlayCircle className="h-4 w-4" />
            Abrir curso en Studio
            <ExternalLink className="h-3 w-3" />
          </a>
        </div>
      )}

      <form onSubmit={handleSubmit} className="space-y-6 rounded-2xl border border-slate-200 bg-white p-6 shadow-sm dark:border-white/10 dark:bg-white/5">
        {errorMessage && (
          <div className="rounded-xl border border-red-200 bg-red-50 px-4 py-3 text-xs text-red-700 dark:border-red-500/20 dark:bg-red-500/10 dark:text-red-300">
            {errorMessage}
          </div>
        )}

        <div>
          <label className={labelClass}>Categoría</label>
          <div className="mt-2 grid grid-cols-2 gap-2 sm:grid-cols-4">
            {CATEGORY_OPTIONS.map((cat) => {
              const Icon = cat.icon;
              const isSelected = category === cat.id;
              return (
                <button
                  key={cat.id}
                  type="button"
                  onClick={() => setCategory(cat.id)}
                  className={`flex items-center gap-2 rounded-xl border p-3 text-xs font-medium transition ${
                    isSelected
                      ? 'border-brand-500 bg-brand-50 text-brand-700 dark:border-brand-500/50 dark:bg-brand-500/10 dark:text-brand-300'
                      : 'border-slate-200 bg-white text-slate-600 hover:bg-slate-50 dark:border-white/10 dark:bg-white/5 dark:text-white/70 dark:hover:bg-white/10'
                  }`}
                >
                  <Icon className="h-4 w-4 shrink-0" />
                  <span className="truncate">{t(cat.labelKey as any)}</span>
                </button>
              );
            })}
          </div>
        </div>

        <div>
          <label className={labelClass}>{t('skills.nameLabel')}</label>
          <input
            className={inputClass}
            value={name}
            onChange={(e) => setName(e.target.value)}
            required
            autoFocus
          />
        </div>

        <div>
          <label className={labelClass}>{t('skills.descriptionLabel')}</label>
          <textarea
            className={inputClass}
            rows={3}
            value={description}
            onChange={(e) => setDescription(e.target.value)}
          />
        </div>

        <div>
          <label className={labelClass}>Assignment Scope</label>
          <p className="mt-1 text-[11px] text-slate-500 dark:text-white/50">Defines who should develop this skill and where it appears in the employee learning journey.</p>
          <select
            className={inputClass}
            value={assignmentScope}
            onChange={(event) => setAssignmentScope(event.target.value as SkillAssignmentScope)}
          >
            {ASSIGNMENT_SCOPE_OPTIONS.map((option) => <option key={option.value} value={option.value}>{option.label}</option>)}
          </select>
          <p className="mt-1 text-xs text-slate-500 dark:text-white/50">
            {ASSIGNMENT_SCOPE_OPTIONS.find((option) => option.value === assignmentScope)?.description}
          </p>
        </div>

        {showDepartments ? (
          <div>
            <label className={labelClass}>Applicable Departments</label>
            <p className="mt-1 text-[11px] text-slate-500 dark:text-white/50">
              {assignmentScope === 'EXPLORATORY'
                ? 'Leave both empty to make this skill available for exploration across the organization, or select an audience to limit its visibility.'
                : 'Select the departments whose employees require or should be recommended this skill.'}
            </p>
            <input
              className={inputClass}
              value={departmentSearch}
              onChange={(event) => setDepartmentSearch(event.target.value)}
              placeholder="Search departments"
            />
            <div className="mt-2 max-h-44 space-y-1 overflow-y-auto rounded-xl border border-slate-200 p-3 dark:border-white/10">
              {filteredDepartments.map((department) => (
                <label key={department.departmentId} className="flex cursor-pointer items-center gap-2 rounded-lg px-2 py-1.5 text-sm text-slate-700 hover:bg-slate-50 dark:text-white/70 dark:hover:bg-white/5">
                  <input
                    type="checkbox"
                    checked={departmentIds.includes(department.departmentId)}
                    onChange={() => setDepartmentIds((current) => current.includes(department.departmentId) ? current.filter((id) => id !== department.departmentId) : [...current, department.departmentId])}
                    className="h-4 w-4 rounded border-slate-300 text-brand-600 focus:ring-brand-500"
                  />
                  <span>{department.name}</span>
                </label>
              ))}
              {filteredDepartments.length === 0 && <p className="text-xs text-slate-400">No departments found.</p>}
            </div>
          </div>
        ) : (
          <p className="rounded-xl border border-slate-200 bg-slate-50 px-3 py-2 text-xs text-slate-500 dark:border-white/10 dark:bg-white/5 dark:text-white/60">This skill applies to all employees.</p>
        )}

        {/* PDF Document Attachment Section */}
        <div className="rounded-xl border border-slate-200 bg-slate-50/50 p-4 dark:border-white/10 dark:bg-white/5">
          <div className="flex items-center justify-between">
            <div>
              <label className="text-xs font-semibold text-slate-800 dark:text-white/90">Documento PDF en Data Lake</label>
              <p className="text-[11px] text-slate-500 dark:text-white/50">
                Almacenado en contenedor <span className="font-mono text-slate-700 dark:text-white/70">{tenantId}</span> bajo <span className="font-mono text-slate-700 dark:text-white/70">skills/{skillId ?? '...'} / Documents/ document.pdf</span>
              </p>
            </div>
            {skillId && (
              <button
                type="button"
                onClick={() => {
                  setSelectedPdf(null);
                  setUploadError(null);
                  setUploadModalOpen(true);
                }}
                className="inline-flex items-center gap-1.5 rounded-full border border-brand-500/30 bg-brand-500/10 px-3 py-1.5 text-xs font-medium text-brand-600 hover:bg-brand-500/20 dark:text-brand-300"
              >
                <Upload className="h-3.5 w-3.5" />
                {currentSkill?.documentStoragePath ? 'Reemplazar PDF' : 'Subir PDF'}
              </button>
            )}
          </div>

          {!skillId ? (
            <p className="mt-3 text-xs text-amber-600 dark:text-amber-400">
              Guarda primero la skill para habilitar la carga del documento PDF al Data Lake.
            </p>
          ) : currentSkill?.documentStoragePath ? (
            <div className="mt-3 flex items-center justify-between gap-3 rounded-lg border border-slate-200 bg-white p-3 dark:border-white/10 dark:bg-white/5">
              <div className="flex items-center gap-2.5 min-w-0">
                <FileText className="h-5 w-5 shrink-0 text-red-500" />
                <div className="min-w-0">
                  <p className="truncate text-xs font-medium text-slate-900 dark:text-white">
                    {currentSkill.documentFileName || 'document.pdf'}
                  </p>
                  <p className="truncate font-mono text-[10px] text-slate-400 dark:text-white/40">
                    {currentSkill.documentStoragePath}
                  </p>
                </div>
              </div>
              <div className="flex items-center gap-2 shrink-0">
                <a
                  href={`http://localhost:7071/api/skills/${skillId}/document`}
                  target="_blank"
                  rel="noreferrer"
                  className="inline-flex items-center gap-1 rounded-lg border border-slate-200 bg-slate-50 px-2.5 py-1 text-xs font-medium text-slate-700 hover:bg-slate-100 dark:border-white/10 dark:bg-white/10 dark:text-white/80 dark:hover:bg-white/20"
                >
                  <ExternalLink className="h-3 w-3" />
                  Ver PDF
                </a>
                <button
                  type="button"
                  onClick={() => deletePdfMutation.mutate(skillId)}
                  disabled={deletePdfMutation.isPending}
                  className="inline-flex items-center gap-1 rounded-lg border border-red-200 bg-red-50 px-2.5 py-1 text-xs font-medium text-red-600 hover:bg-red-100 dark:border-red-500/20 dark:bg-red-500/10 dark:text-red-300"
                >
                  <Trash2 className="h-3 w-3" />
                  Eliminar
                </button>
              </div>
            </div>
          ) : (
            <p className="mt-2 text-xs text-slate-400 dark:text-white/40">
              No hay ningún documento PDF adjunto actualmente para esta skill.
            </p>
          )}
        </div>

        {showJobRoles && <div>
          <div className="flex items-center justify-between">
            <div>
              <label className={labelClass}>Applicable Job Roles</label>
              <p className="mt-1 text-[11px] text-slate-500 dark:text-white/50">Select the job roles for which this skill is required, recommended, or available, based on the selected assignment scope.</p>
            </div>
            <button
              type="button"
              onClick={toggleSelectAllJobRoles}
              className="text-xs font-medium text-brand-600 hover:underline dark:text-brand-400"
            >
              {allSelected ? t('skills.selectNone') : t('skills.selectAll')}
            </button>
          </div>
          <div className="mt-2 max-h-60 space-y-1 overflow-y-auto rounded-xl border border-slate-200 p-3 dark:border-white/10">
            {allJobRoles.length === 0 && (
              <p className="px-1 py-1 text-xs text-slate-400">{t('skills.noRolesYet')}</p>
            )}
            {allJobRoles.map((role) => (
              <label
                key={role.jobRoleId}
                className="flex cursor-pointer items-center gap-2 rounded-lg px-2 py-1.5 text-sm text-slate-700 hover:bg-slate-50 dark:text-white/70 dark:hover:bg-white/5"
              >
                <input
                  type="checkbox"
                  checked={jobRoleIds.includes(role.jobRoleId)}
                  onChange={() => toggleJobRole(role.jobRoleId)}
                  className="h-4 w-4 rounded border-slate-300 text-brand-600 focus:ring-brand-500"
                />
                <span className="flex-1">
                  {role.title} <span className="text-xs text-slate-400">· {role.departmentName}</span>
                </span>
                {jobRoleIds.includes(role.jobRoleId) && (
                  <select
                    value={jobRoleLevels[role.jobRoleId] ?? ''}
                    onChange={(e) => setJobRoleLevel(role.jobRoleId, e.target.value)}
                    onClick={(e) => e.stopPropagation()}
                    className="rounded-lg border border-slate-200 bg-white px-2 py-1 text-xs text-slate-600 dark:border-white/10 dark:bg-white/5 dark:text-white/70"
                    title="Nivel de contenido requerido para este rol"
                  >
                    <option value="">Sin nivel</option>
                    <option value="L100">L100 · Fundacional</option>
                    <option value="L200">L200 · Intermedio</option>
                    <option value="L300">L300 · Avanzado</option>
                  </select>
                )}
              </label>
            ))}
          </div>
        </div>}

        {currentSkill?.sourceCourseTitle && (
          <div className="rounded-xl border border-slate-200 p-4 dark:border-white/10">
            <label className={labelClass}>{t('skills.sourceCourseTitle')}</label>
            <p className="mt-1 text-[11px] text-slate-500 dark:text-white/50">
              {t('skills.sourceCourseDescription')}
            </p>

            <div className="mt-2 rounded-lg bg-slate-50 p-3 text-sm dark:bg-white/5">
              <div className="flex items-center justify-between gap-2">
                {currentSkill.sourceCourseUrl ? (
                  <a
                    href={currentSkill.sourceCourseUrl}
                    target="_blank"
                    rel="noreferrer"
                    className="font-medium text-brand-600 hover:underline dark:text-brand-400"
                  >
                    {currentSkill.sourceCourseTitle}
                  </a>
                ) : (
                  <span className="font-medium">{currentSkill.sourceCourseTitle}</span>
                )}
                {currentSkill.sourceCourseProvider && (
                  <span className="text-xs text-slate-400">({currentSkill.sourceCourseProvider})</span>
                )}
              </div>

              {!!currentSkill.sourceOutlineModules?.length && (
                <div className="mt-3 border-t border-slate-200 pt-2 dark:border-white/10">
                  <p className="text-[11px] font-medium text-slate-500 dark:text-white/50">
                    {currentSkill.sourceOutlineSource === 'scraped'
                      ? t('skills.outlineScraped')
                      : t('skills.outlineAiSuggested')}
                  </p>
                  <ol className="mt-1 list-decimal space-y-1 pl-5 text-xs text-slate-600 dark:text-white/70">
                    {currentSkill.sourceOutlineModules.map((mod, i) => (
                      <li key={i}>
                        {mod.title}
                        {!!mod.lessons?.length && (
                          <ul className="mt-0.5 list-disc space-y-0.5 pl-4 text-slate-500 dark:text-white/50">
                            {mod.lessons.map((lesson, j) => (
                              <li key={j}>{lesson}</li>
                            ))}
                          </ul>
                        )}
                      </li>
                    ))}
                  </ol>
                </div>
              )}
            </div>
          </div>
        )}

        {skillId && (
          <div className="rounded-xl border border-slate-200 p-4 dark:border-white/10">
            <label className={labelClass}>{t('skills.linkedProcessesTitle')}</label>
            <p className="mt-1 text-[11px] text-slate-500 dark:text-white/50">
              {t('skills.linkedProcessesDescription')}
            </p>

            {linkedProcessesQuery.isLoading && (
              <p className="mt-2 inline-flex items-center gap-1 text-xs text-slate-400">
                <Loader2 className="h-3 w-3 animate-spin" />
                {t('skills.linkedProcessesLoading')}
              </p>
            )}

            {!linkedProcessesQuery.isLoading && (linkedProcessesQuery.data?.length ?? 0) === 0 && (
              <p className="mt-2 text-xs text-slate-400 dark:text-white/40">
                {t('skills.linkedProcessesEmpty')}
              </p>
            )}

            {!!linkedProcessesQuery.data?.length && (
              <ul className="mt-2 space-y-1">
                {linkedProcessesQuery.data.map((lp) => (
                  <li
                    key={lp.processSkillRequirementId}
                    className="flex items-center justify-between gap-2 rounded-lg bg-slate-50 px-3 py-1.5 text-sm dark:bg-white/5"
                  >
                    <button
                      type="button"
                      onClick={() => navigate(`/enterprise-evolution/foundations/business-processes?id=${lp.processDocumentId}`)}
                      className="text-left font-medium text-brand-600 hover:underline dark:text-brand-400"
                    >
                      {lp.processTitle}
                    </button>
                    <span className="text-xs text-slate-400">
                      {lp.isRequired ? t('skills.linkedProcessRequired') : t('skills.linkedProcessRecommended')}
                      {' · '}
                      {lp.appliesToAllDepartments
                        ? t('skills.linkedProcessCompanyWide')
                        : t('skills.linkedProcessScopeDetail', {
                            departments: lp.departmentCount,
                            roles: lp.jobRoleCount,
                          })}
                    </span>
                  </li>
                ))}
              </ul>
            )}
          </div>
        )}

        {sourceProcessDocumentId && (
          <div className="rounded-xl border border-brand-200 bg-brand-50/40 p-4 space-y-5 dark:border-brand-500/20 dark:bg-brand-500/5">
            <div className="flex items-center justify-between">
              <div>
                <label className={labelClass}>Process Capability — Source Data</label>
                <p className="mt-1 text-[11px] text-slate-500 dark:text-white/50">
                  This capability was generated from a business process. The data below (executive summary,
                  index and skill matrix) is what gets handed to Studio to generate the course.
                </p>
              </div>
              <button
                type="button"
                onClick={() => navigate(`/enterprise-evolution/foundations/business-processes?id=${sourceProcessDocumentId}`)}
                className="inline-flex shrink-0 items-center gap-1.5 rounded-lg border border-brand-300 bg-white px-3 py-1.5 text-xs font-semibold text-brand-700 hover:bg-brand-50 dark:border-brand-500/30 dark:bg-white/5 dark:text-brand-300"
              >
                <ExternalLink className="h-3.5 w-3.5" />
                View process
              </button>
            </div>

            {(processStructureQuery.isLoading || processSkillRequirementsQuery.isLoading) && (
              <p className="inline-flex items-center gap-1.5 text-xs text-slate-400">
                <Loader2 className="h-3.5 w-3.5 animate-spin" />
                Loading process data…
              </p>
            )}

            {processStructureQuery.data && (
              <>
                {/* Executive summary / process-wide training summary */}
                {(processOverallSummary || processStructureQuery.data.executive_summary) && (
                  <div>
                    <p className="text-xs font-bold uppercase text-slate-500 dark:text-white/50">Process Summary</p>
                    <p className="mt-1 text-sm text-slate-700 dark:text-white/80">
                      {processOverallSummary || processStructureQuery.data.executive_summary}
                    </p>
                  </div>
                )}

                {/* Owning department(s) */}
                <div>
                  <p className="text-xs font-bold uppercase text-slate-500 dark:text-white/50">Owning Department</p>
                  <div className="mt-1.5 flex flex-wrap gap-1.5">
                    {currentSkill?.sourceProcessDepartmentName ? (
                      <span className="rounded-full bg-brand-100 px-2.5 py-1 text-[11px] font-semibold text-brand-700 dark:bg-brand-500/20 dark:text-brand-300">
                        {currentSkill.sourceProcessDepartmentName}
                      </span>
                    ) : processStructureQuery.data.applies_to_all_departments ? (
                      <span className="rounded-full bg-slate-200 px-2.5 py-1 text-[11px] font-semibold text-slate-700 dark:bg-white/10 dark:text-white/70">
                        Applies to the entire company
                      </span>
                    ) : processStructureQuery.data.department_ids.length > 0 ? (
                      processStructureQuery.data.department_ids.map((depId) => {
                        const dep = (departmentsQuery.data ?? []).find((d) => d.departmentId === depId);
                        return (
                          <span
                            key={depId}
                            className="rounded-full bg-brand-100 px-2.5 py-1 text-[11px] font-semibold text-brand-700 dark:bg-brand-500/20 dark:text-brand-300"
                          >
                            {dep?.name || depId}
                          </span>
                        );
                      })
                    ) : (
                      <span className="text-[11px] text-slate-400">Not set</span>
                    )}
                  </div>
                </div>

                {/* Skill matrix */}
                <div>
                  <p className="inline-flex items-center gap-1.5 text-xs font-bold uppercase text-slate-500 dark:text-white/50">
                    <ListChecks className="h-3.5 w-3.5" />
                    Required Skills ({processSkillRequirementsQuery.data?.length ?? 0})
                  </p>
                  {(processSkillRequirementsQuery.data?.length ?? 0) === 0 ? (
                    <p className="mt-1.5 text-[11px] text-slate-400">No skills saved for this process yet.</p>
                  ) : (
                    <div className="mt-1.5 flex flex-wrap gap-1.5">
                      {processSkillRequirementsQuery.data!.map((req) => (
                        <span
                          key={req.processSkillRequirementId}
                          title={req.reason || undefined}
                          className="inline-flex items-center gap-1 rounded-full border border-slate-200 bg-white px-2.5 py-1 text-[11px] font-medium text-slate-700 dark:border-white/10 dark:bg-white/5 dark:text-white/80"
                        >
                          {req.skillName}
                          <span className="text-slate-400">· {requirementBadgeLabel(req)}</span>
                        </span>
                      ))}
                    </div>
                  )}
                </div>

                {/* Document index: chapters / steps */}
                <div>
                  <p className="inline-flex items-center gap-1.5 text-xs font-bold uppercase text-slate-500 dark:text-white/50">
                    <BookOpen className="h-3.5 w-3.5" />
                    Process Index ({processStructureQuery.data.chapters.length} chapters)
                  </p>
                  <div className="mt-1.5 space-y-2">
                    {processStructureQuery.data.chapters.map((chapter) => (
                      <div
                        key={chapter.chapter_id}
                        className="rounded-lg border border-slate-200 bg-white p-2.5 dark:border-white/10 dark:bg-white/[0.02]"
                      >
                        <p className="text-xs font-bold text-slate-800 dark:text-white">
                          {chapter.chapter_number ? `C${chapter.chapter_number}. ` : ''}
                          {chapter.title}
                        </p>
                        <ul className="mt-1 space-y-0.5">
                          {chapter.steps.map((step) => (
                            <li
                              key={step.step_id}
                              className="flex items-center justify-between gap-2 text-[11px] text-slate-600 dark:text-white/60"
                            >
                              <span>
                                {step.step_number}. {step.step_name}
                              </span>
                              <span className="shrink-0 text-slate-400">
                                {step.business_requirements_analyzed ? 'Requirements ready' : 'Pending'}
                                {step.source_pages?.length ? ` · p.${step.source_pages[0]}` : ''}
                              </span>
                            </li>
                          ))}
                        </ul>
                      </div>
                    ))}
                  </div>
                </div>
              </>
            )}
          </div>
        )}

        <div className="flex justify-end gap-3 pt-4 border-t border-slate-200 dark:border-white/10">
          <button
            type="button"
            onClick={() => navigate(`/skills/${category}`)}
            className="rounded-full border border-slate-200 px-5 py-2 text-sm font-medium text-slate-600 hover:bg-slate-50 dark:border-white/10 dark:text-white/60 dark:hover:bg-white/5"
          >
            {t('common.cancel')}
          </button>
          <button
            type="submit"
            disabled={saveMutation.isPending}
            className="rounded-full bg-gradient-to-r from-brand-600 to-brand-500 px-5 py-2 text-sm font-medium text-white shadow-md shadow-brand-500/30 transition hover:brightness-105 disabled:opacity-50"
          >
            {saveMutation.isPending ? t('common.saving') : t('common.save')}
          </button>
        </div>
      </form>

      {/* Modal Dialog for PDF Upload */}
      {uploadModalOpen && (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-slate-900/50 p-4 backdrop-blur-sm dark:bg-black/70">
          <div className="w-full max-w-lg rounded-2xl bg-white p-6 shadow-2xl dark:bg-[#0b0c12]">
            <div className="flex items-center justify-between border-b border-slate-100 pb-4 dark:border-white/10">
              <div className="flex items-center gap-2.5">
                <span className="flex h-9 w-9 items-center justify-center rounded-xl bg-red-100 text-red-600 dark:bg-red-500/10 dark:text-red-400">
                  <FileText className="h-5 w-5" />
                </span>
                <div>
                  <h3 className="text-base font-semibold text-slate-900 dark:text-white">
                    Subir documento PDF en Data Lake
                  </h3>
                  <p className="text-xs text-slate-500 dark:text-white/50">
                    Únicamente archivos en formato PDF (.pdf)
                  </p>
                </div>
              </div>
              <button
                type="button"
                onClick={() => setUploadModalOpen(false)}
                className="flex h-7 w-7 items-center justify-center rounded-full text-slate-400 hover:bg-slate-100 dark:hover:bg-white/10"
              >
                <X className="h-4 w-4" />
              </button>
            </div>

            <div className="my-5 space-y-4">
              <div className="rounded-xl border border-dashed border-slate-300 bg-slate-50/50 p-6 text-center dark:border-white/20 dark:bg-white/5">
                <Upload className="mx-auto h-8 w-8 text-slate-400 dark:text-white/40" />
                <p className="mt-2 text-xs font-medium text-slate-700 dark:text-white/80">
                  Selecciona el archivo PDF de referencia para esta skill
                </p>
                <p className="mt-1 text-[11px] text-slate-400 dark:text-white/40">
                  Se guardará en contenedor: <span className="font-mono text-brand-600 dark:text-brand-300">{tenantId}</span>
                </p>
                <p className="text-[11px] font-mono text-slate-500 dark:text-white/50">
                  Ruta: skills/{skillId}/Documents/{selectedPdf ? selectedPdf.name : 'document.pdf'}
                </p>

                <input
                  type="file"
                  accept=".pdf,application/pdf"
                  onChange={handleFileChange}
                  className="mt-4 block w-full text-xs text-slate-500 file:mr-4 file:rounded-full file:border-0 file:bg-brand-50 file:px-4 file:py-2 file:text-xs file:font-semibold file:text-brand-700 hover:file:bg-brand-100 dark:file:bg-brand-500/20 dark:file:text-brand-300"
                />
              </div>

              {uploadError && (
                <div className="rounded-xl border border-red-200 bg-red-50 p-3 text-xs text-red-700 dark:border-red-500/20 dark:bg-red-500/10 dark:text-red-300">
                  {uploadError}
                </div>
              )}

              {selectedPdf && (
                <div className="flex items-center justify-between rounded-lg border border-emerald-200 bg-emerald-50/50 p-3 text-xs dark:border-emerald-500/20 dark:bg-emerald-500/10">
                  <div className="flex items-center gap-2 truncate">
                    <FileText className="h-4 w-4 text-red-500 shrink-0" />
                    <span className="font-medium text-slate-800 dark:text-white/90 truncate">{selectedPdf.name}</span>
                    <span className="text-slate-400 text-[11px]">({(selectedPdf.size / 1024).toFixed(1)} KB)</span>
                  </div>
                  <span className="rounded bg-emerald-200/50 px-2 py-0.5 text-[10px] font-semibold text-emerald-800 dark:bg-emerald-500/20 dark:text-emerald-300">
                    PDF Válido
                  </span>
                </div>
              )}
            </div>

            <div className="flex justify-end gap-2 border-t border-slate-100 pt-4 dark:border-white/10">
              <button
                type="button"
                onClick={() => setUploadModalOpen(false)}
                className="rounded-full border border-slate-200 px-4 py-2 text-xs font-medium text-slate-600 hover:bg-slate-50 dark:border-white/10 dark:text-white/60 dark:hover:bg-white/5"
              >
                Cancelar
              </button>
              <button
                type="button"
                onClick={handlePdfUploadSubmit}
                disabled={!selectedPdf || uploadPdfMutation.isPending}
                className="inline-flex items-center gap-1.5 rounded-full bg-gradient-to-r from-brand-600 to-brand-500 px-5 py-2 text-xs font-medium text-white shadow-md shadow-brand-500/30 transition hover:brightness-105 disabled:opacity-50"
              >
                {uploadPdfMutation.isPending ? (
                  <>
                    <Loader2 className="h-3.5 w-3.5 animate-spin" />
                    Subiendo al Data Lake...
                  </>
                ) : (
                  <>
                    <Upload className="h-3.5 w-3.5" />
                    Subir a Data Lake
                  </>
                )}
              </button>
            </div>
          </div>
        </div>
      )}
    </div>
  );
}
