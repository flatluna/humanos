import { useEffect, useMemo, useState, type FormEvent } from 'react';
import { useTranslation } from 'react-i18next';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useNavigate, useParams } from 'react-router';
import {
  ArrowLeft,
  Cpu,
  Boxes,
  Building2,
  ShieldCheck,
  Plus,
  Pencil,
  Trash2,
  Info,
  Workflow,
  Users,
  GraduationCap,
  Search,
  Sparkles,
  X,
} from 'lucide-react';
import { clsx } from 'clsx';
import { useAuth } from '@/auth/AuthContext';
import { getDepartments, getJobRoles, getTenantPeople } from '@/api/orgStructureApi';
import { getSkills } from '@/api/skillsApi';
import { getProcessDocuments } from '@/api/processDocumentsApi';
import {
  createTechnologyApplication,
  createTechnologyApplicationModule,
  deleteTechnologyApplication,
  deleteTechnologyApplicationModule,
  getTechnologyApplicationById,
  getTechnologyCatalogTemplates,
  updateTechnologyApplication,
  updateTechnologyApplicationModule,
  type SaveTechnologyApplicationModuleRequest,
  type SaveTechnologyApplicationRequest,
  type TechnologyCatalogTemplateDto,
  type TechnologyCategory,
  type TechnologyCriticality,
  type TechnologyModuleAdoptionStatus,
  type TechnologyStatus,
} from '@/api/technologyApi';

const inputClass =
  'mt-1 w-full rounded-lg border border-slate-200 bg-white px-3 py-2 text-sm text-slate-900 outline-none focus:border-brand-500 dark:border-white/10 dark:bg-white/5 dark:text-white';
const labelClass = 'block text-xs font-medium text-slate-500 dark:text-white/50';

const CATEGORY_OPTIONS: TechnologyCategory[] = [
  'ERP',
  'CRM',
  'HRIS',
  'Communication',
  'Finance',
  'Productivity',
  'CustomInHouse',
  'Infrastructure',
  'Other',
];
const CRITICALITY_OPTIONS: TechnologyCriticality[] = ['Low', 'Medium', 'High', 'Critical'];
const STATUS_OPTIONS: TechnologyStatus[] = ['Active', 'Deprecated', 'PlannedReplacement', 'UnderEvaluation'];
const ADOPTION_OPTIONS: TechnologyModuleAdoptionStatus[] = ['LicensedNotUsed', 'InUse', 'Planned'];

const CRITICALITY_STYLES: Record<string, string> = {
  Low: 'bg-slate-100 text-slate-600 dark:bg-white/10 dark:text-white/60',
  Medium: 'bg-sky-100 text-sky-700 dark:bg-sky-500/15 dark:text-sky-300',
  High: 'bg-amber-100 text-amber-700 dark:bg-amber-500/15 dark:text-amber-300',
  Critical: 'bg-rose-100 text-rose-700 dark:bg-rose-500/15 dark:text-rose-300',
};

const STATUS_STYLES: Record<string, string> = {
  Active: 'bg-emerald-100 text-emerald-700 dark:bg-emerald-500/15 dark:text-emerald-300',
  Deprecated: 'bg-slate-100 text-slate-500 dark:bg-white/10 dark:text-white/50',
  PlannedReplacement: 'bg-violet-100 text-violet-700 dark:bg-violet-500/15 dark:text-violet-300',
  UnderEvaluation: 'bg-amber-100 text-amber-700 dark:bg-amber-500/15 dark:text-amber-300',
};

const ADOPTION_STYLES: Record<string, string> = {
  LicensedNotUsed: 'bg-rose-100 text-rose-700 dark:bg-rose-500/15 dark:text-rose-300',
  InUse: 'bg-emerald-100 text-emerald-700 dark:bg-emerald-500/15 dark:text-emerald-300',
  Planned: 'bg-sky-100 text-sky-700 dark:bg-sky-500/15 dark:text-sky-300',
};

const emptyModuleForm = {
  moduleId: null as string | null,
  name: '',
  description: '',
  ownerPersonId: '',
  criticality: 'Medium' as TechnologyCriticality,
  status: 'Active' as TechnologyStatus,
  adoptionStatus: 'InUse' as TechnologyModuleAdoptionStatus,
  departmentIds: [] as string[],
  jobRoleIds: [] as string[],
  processDocumentIds: [] as string[],
  skillIds: [] as string[],
};

type TabKey = 'overview' | 'modules' | 'impact';

export function TechnologyApplicationDetailPage() {
  const { t } = useTranslation();
  const { user } = useAuth();
  const tenantId = user!.tenantId;
  const navigate = useNavigate();
  const params = useParams<{ applicationId?: string }>();
  const queryClient = useQueryClient();

  const applicationId = params.applicationId;
  const isEditing = Boolean(applicationId);

  const [activeTab, setActiveTab] = useState<TabKey>('overview');

  const [name, setName] = useState('');
  const [category, setCategory] = useState<TechnologyCategory>('Other');
  const [vendor, setVendor] = useState('');
  const [isInternal, setIsInternal] = useState(false);
  const [description, setDescription] = useState('');
  const [ownerPersonId, setOwnerPersonId] = useState('');
  const [criticality, setCriticality] = useState<TechnologyCriticality>('Medium');
  const [isSystemOfRecord, setIsSystemOfRecord] = useState(false);
  const [status, setStatus] = useState<TechnologyStatus>('Active');
  const [integrationNotes, setIntegrationNotes] = useState('');
  const [replacementPlanNotes, setReplacementPlanNotes] = useState('');
  const [lastReviewedDate, setLastReviewedDate] = useState('');
  const [errorMessage, setErrorMessage] = useState<string | null>(null);

  const [departmentIds, setDepartmentIds] = useState<string[]>([]);
  const [jobRoleIds, setJobRoleIds] = useState<string[]>([]);
  const [processDocumentIds, setProcessDocumentIds] = useState<string[]>([]);
  const [skillIds, setSkillIds] = useState<string[]>([]);

  const [moduleForm, setModuleForm] = useState(emptyModuleForm);
  const [showModuleForm, setShowModuleForm] = useState(false);
  const [moduleError, setModuleError] = useState<string | null>(null);

  // Catalog "start from a template" picker — only relevant while creating a new
  // application. Selecting a template copies its fields into the form and
  // stages its suggested modules to be bulk-created right after the new
  // application is first saved (modules require an existing applicationId).
  const [catalogSearch, setCatalogSearch] = useState('');
  const [catalogDebouncedSearch, setCatalogDebouncedSearch] = useState('');
  const [showCatalogResults, setShowCatalogResults] = useState(false);
  const [selectedCatalogTemplate, setSelectedCatalogTemplate] = useState<TechnologyCatalogTemplateDto | null>(null);
  const [pendingCatalogModules, setPendingCatalogModules] = useState<TechnologyCatalogTemplateDto['modules']>([]);

  useEffect(() => {
    const handle = setTimeout(() => setCatalogDebouncedSearch(catalogSearch.trim()), 300);
    return () => clearTimeout(handle);
  }, [catalogSearch]);

  const catalogQuery = useQuery({
    queryKey: ['technology-catalog-templates', catalogDebouncedSearch],
    queryFn: () => getTechnologyCatalogTemplates(catalogDebouncedSearch || undefined),
    enabled: !isEditing && showCatalogResults,
  });

  const applicationQuery = useQuery({
    queryKey: ['technology-application', applicationId],
    queryFn: () => getTechnologyApplicationById(applicationId!),
    enabled: isEditing,
  });

  const peopleQuery = useQuery({ queryKey: ['tenant-people', tenantId], queryFn: () => getTenantPeople(tenantId) });
  const departmentsQuery = useQuery({ queryKey: ['departments', tenantId], queryFn: () => getDepartments(tenantId) });
  const jobRolesQuery = useQuery({ queryKey: ['job-roles', tenantId], queryFn: () => getJobRoles(tenantId) });
  const skillsQuery = useQuery({ queryKey: ['skills', tenantId], queryFn: () => getSkills(tenantId) });
  const processDocumentsQuery = useQuery({
    queryKey: ['process-documents', tenantId],
    queryFn: () => getProcessDocuments(tenantId),
  });

  useEffect(() => {
    const a = applicationQuery.data;
    if (a) {
      setName(a.name);
      setCategory(a.category as TechnologyCategory);
      setVendor(a.vendor ?? '');
      setIsInternal(a.isInternal);
      setDescription(a.description ?? '');
      setOwnerPersonId(a.ownerPersonId ?? '');
      setCriticality(a.criticality);
      setIsSystemOfRecord(a.isSystemOfRecord);
      setStatus(a.status);
      setIntegrationNotes(a.integrationNotes ?? '');
      setReplacementPlanNotes(a.replacementPlanNotes ?? '');
      setLastReviewedDate(a.lastReviewedDate ?? '');
      setDepartmentIds(a.departmentIds);
      setJobRoleIds(a.jobRoleIds);
      setProcessDocumentIds(a.processDocumentIds);
      setSkillIds(a.skillIds);
    }
  }, [applicationQuery.data]);

  const saveMutation = useMutation({
    mutationFn: (body: SaveTechnologyApplicationRequest) =>
      applicationId ? updateTechnologyApplication(applicationId, body) : createTechnologyApplication(body),
    onSuccess: async (saved) => {
      void queryClient.invalidateQueries({ queryKey: ['technology-applications', tenantId] });
      if (!applicationId) {
        // Bulk-create any modules staged from the selected catalog template
        // now that the application has an id. Best-effort: a failure here
        // shouldn't block navigation to the newly created application.
        for (const m of pendingCatalogModules) {
          try {
            await createTechnologyApplicationModule(saved.technologyApplicationId, {
              name: m.name,
              description: m.description,
              criticality: 'Medium',
              status: 'Active',
              adoptionStatus: 'InUse',
              createdByPersonId: user?.personId ?? null,
            });
          } catch {
            // Ignore individual module failures; the application itself was saved successfully.
          }
        }
        navigate(`/enterprise-evolution/foundations/technology-applications/${saved.technologyApplicationId}/edit`, {
          replace: true,
        });
      } else {
        void queryClient.invalidateQueries({ queryKey: ['technology-application', applicationId] });
      }
    },
    onError: (error: unknown) => {
      setErrorMessage(error instanceof Error ? error.message : t('common.unexpectedError'));
    },
  });

  const deleteModuleMutation = useMutation({
    mutationFn: (moduleId: string) => deleteTechnologyApplicationModule(applicationId!, moduleId),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['technology-application', applicationId] });
    },
  });

  const deleteApplicationMutation = useMutation({
    mutationFn: () => deleteTechnologyApplication(applicationId!),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['technology-applications', tenantId] });
      navigate('/enterprise-evolution/foundations/technology-applications');
    },
    onError: (error: unknown) => {
      setErrorMessage(error instanceof Error ? error.message : t('common.unexpectedError'));
    },
  });

  const handleDeleteApplication = () => {
    if (!window.confirm(t('enterpriseEvolution.technology.detail.confirmDeleteApplication', { name }))) return;
    deleteApplicationMutation.mutate();
  };

  const moduleMutation = useMutation({
    mutationFn: (body: SaveTechnologyApplicationModuleRequest) =>
      moduleForm.moduleId
        ? updateTechnologyApplicationModule(applicationId!, moduleForm.moduleId, body)
        : createTechnologyApplicationModule(applicationId!, body),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['technology-application', applicationId] });
      setShowModuleForm(false);
      setModuleForm(emptyModuleForm);
      setModuleError(null);
    },
    onError: (error: unknown) => {
      setModuleError(error instanceof Error ? error.message : t('common.unexpectedError'));
    },
  });

  const handleSubmit = (e: FormEvent) => {
    e.preventDefault();
    setErrorMessage(null);

    if (!name.trim()) {
      setErrorMessage(t('enterpriseEvolution.technology.detail.nameRequired'));
      return;
    }

    saveMutation.mutate({
      tenantId,
      name: name.trim(),
      category,
      vendor: isInternal ? null : vendor.trim() || null,
      isInternal,
      description: description.trim() || null,
      ownerPersonId: ownerPersonId || null,
      criticality,
      isSystemOfRecord,
      status,
      integrationNotes: integrationNotes.trim() || null,
      replacementPlanNotes: replacementPlanNotes.trim() || null,
      lastReviewedDate: lastReviewedDate || null,
      createdByPersonId: user?.personId ?? null,
      departmentIds,
      jobRoleIds,
      processDocumentIds,
      skillIds,
      rowVersion: applicationQuery.data?.rowVersion,
    });
  };

  const applyCatalogTemplate = (template: TechnologyCatalogTemplateDto) => {
    setSelectedCatalogTemplate(template);
    setPendingCatalogModules(template.modules);
    setName(template.name);
    setCategory((template.category as TechnologyCategory) ?? 'Other');
    setIsInternal(false);
    setVendor(template.vendor ?? '');
    setDescription(template.description ?? '');
    setCatalogSearch(template.name);
    setShowCatalogResults(false);
  };

  const clearCatalogTemplate = () => {
    setSelectedCatalogTemplate(null);
    setPendingCatalogModules([]);
    setCatalogSearch('');
  };

  const modules = applicationQuery.data?.modules ?? [];

  const catalogTemplateForAppQuery = useQuery({
    queryKey: ['technology-catalog-templates', 'for-app', applicationQuery.data?.name],
    queryFn: () => getTechnologyCatalogTemplates(applicationQuery.data!.name),
    enabled: isEditing && Boolean(applicationQuery.data?.name),
  });

  // The catalog template whose Name exactly matches this application's Name
  // (case-insensitive) — i.e. this application was likely created from (or
  // matches) a known catalog entry, so we can offer its known module list as
  // quick-pick suggestions instead of forcing free-text entry every time.
  const matchingCatalogTemplate = (catalogTemplateForAppQuery.data ?? []).find(
    (tpl) => tpl.name.trim().toLowerCase() === (applicationQuery.data?.name ?? '').trim().toLowerCase(),
  );
  const existingModuleNames = new Set(modules.map((m) => m.name.trim().toLowerCase()));
  const knownModuleOptions = matchingCatalogTemplate?.modules ?? [];
  const remainingKnownModuleOptions = knownModuleOptions.filter(
    (m) => !existingModuleNames.has(m.name.trim().toLowerCase()),
  );

  const openNewModuleForm = () => {
    setModuleForm(emptyModuleForm);
    setModuleError(null);
    setShowModuleForm(true);
  };

  const openEditModuleForm = (m: NonNullable<typeof applicationQuery.data>['modules'][number]) => {
    setModuleForm({
      moduleId: m.technologyApplicationModuleId,
      name: m.name,
      description: m.description ?? '',
      ownerPersonId: m.ownerPersonId ?? '',
      criticality: m.criticality,
      status: m.status,
      adoptionStatus: m.adoptionStatus,
      departmentIds: m.departmentIds ?? [],
      jobRoleIds: m.jobRoleIds ?? [],
      processDocumentIds: m.processDocumentIds ?? [],
      skillIds: m.skillIds ?? [],
    });
    setModuleError(null);
    setShowModuleForm(true);
  };

  const handleModuleSubmit = (e: FormEvent) => {
    e.preventDefault();
    setModuleError(null);
    if (!moduleForm.name.trim()) {
      setModuleError(t('enterpriseEvolution.technology.detail.moduleNameRequired'));
      return;
    }
    moduleMutation.mutate({
      name: moduleForm.name.trim(),
      description: moduleForm.description.trim() || null,
      ownerPersonId: moduleForm.ownerPersonId || null,
      criticality: moduleForm.criticality,
      status: moduleForm.status,
      adoptionStatus: moduleForm.adoptionStatus,
      createdByPersonId: user?.personId ?? null,
      departmentIds: moduleForm.departmentIds,
      jobRoleIds: moduleForm.jobRoleIds,
      processDocumentIds: moduleForm.processDocumentIds,
      skillIds: moduleForm.skillIds,
    });
  };

  const handleDeleteModule = (moduleId: string, moduleName: string) => {
    if (!window.confirm(t('enterpriseEvolution.technology.detail.confirmDeleteModule', { name: moduleName }))) return;
    deleteModuleMutation.mutate(moduleId);
  };

  const ownerName = (personId: string | null) =>
    peopleQuery.data?.find((p) => p.personId === personId)?.displayName ?? '—';

  return (
    <div className="mx-auto max-w-5xl space-y-6">
      <div>
        <a
          href="/enterprise-evolution/foundations/technology-applications"
          className="inline-flex items-center gap-1.5 text-xs font-medium text-slate-400 hover:text-slate-600 dark:text-white/40 dark:hover:text-white/70"
        >
          <ArrowLeft className="h-3.5 w-3.5" />
          {t('enterpriseEvolution.technology.detail.backToInventory')}
        </a>
      </div>

      {/* Hero header */}
      <div className="rounded-2xl border border-slate-200 bg-gradient-to-br from-violet-50 to-white p-6 shadow-sm dark:border-white/10 dark:from-violet-500/10 dark:to-transparent">
        <div className="flex flex-wrap items-start justify-between gap-4">
          <div className="flex items-center gap-4">
            <div className="flex h-14 w-14 shrink-0 items-center justify-center rounded-2xl bg-violet-100 text-violet-600 dark:bg-violet-500/15 dark:text-violet-300">
              <Cpu className="h-7 w-7" />
            </div>
            <div>
              <h1 className="text-xl font-semibold text-slate-900 dark:text-white">
                {name || t('enterpriseEvolution.technology.detail.newApplicationTitle')}
              </h1>
              <p className="text-sm text-slate-500 dark:text-white/50">
                {isInternal ? t('enterpriseEvolution.technology.internalBuild') : vendor || t('enterpriseEvolution.technology.noVendor')}
              </p>
            </div>
          </div>
          {isEditing && (
            <div className="flex flex-wrap gap-2">
              <span className={clsx('inline-flex rounded-full px-3 py-1 text-xs font-medium', CRITICALITY_STYLES[criticality])}>
                {t(`enterpriseEvolution.technology.criticality.${criticality}`)}
              </span>
              <span className={clsx('inline-flex rounded-full px-3 py-1 text-xs font-medium', STATUS_STYLES[status])}>
                {t(`enterpriseEvolution.technology.status.${status}`)}
              </span>
              {isSystemOfRecord && (
                <span className="inline-flex items-center gap-1 rounded-full bg-emerald-100 px-3 py-1 text-xs font-medium text-emerald-700 dark:bg-emerald-500/15 dark:text-emerald-300">
                  <Building2 className="h-3 w-3" />
                  {t('enterpriseEvolution.technology.systemOfRecordBadge')}
                </span>
              )}
              <button
                type="button"
                onClick={handleDeleteApplication}
                disabled={deleteApplicationMutation.isPending}
                className="inline-flex items-center gap-1.5 rounded-full border border-rose-200 px-3 py-1 text-xs font-medium text-rose-600 hover:bg-rose-50 disabled:opacity-50 dark:border-rose-500/30 dark:text-rose-300 dark:hover:bg-rose-500/10"
              >
                <Trash2 className="h-3.5 w-3.5" />
                {t('enterpriseEvolution.technology.detail.deleteApplication')}
              </button>
            </div>
          )}
        </div>
      </div>

      {/* Tabs */}
      <div className="flex gap-1 border-b border-slate-200 dark:border-white/10">
        <TabButton
          icon={Info}
          label={t('enterpriseEvolution.technology.detail.tabs.overview')}
          active={activeTab === 'overview'}
          onClick={() => setActiveTab('overview')}
        />
        <TabButton
          icon={Boxes}
          label={t('enterpriseEvolution.technology.detail.tabs.modules', { count: modules.length })}
          active={activeTab === 'modules'}
          onClick={() => setActiveTab('modules')}
          disabled={!isEditing}
        />
        <TabButton
          icon={ShieldCheck}
          label={t('enterpriseEvolution.technology.detail.tabs.impact')}
          active={activeTab === 'impact'}
          onClick={() => setActiveTab('impact')}
          disabled={!isEditing}
        />
      </div>

      {activeTab === 'overview' && (
        <form onSubmit={handleSubmit} className="space-y-6 rounded-2xl border border-slate-200 bg-white p-6 shadow-sm dark:border-white/10 dark:bg-white/[0.03]">
          {errorMessage && (
            <div className="rounded-lg bg-rose-50 px-4 py-2.5 text-sm text-rose-700 dark:bg-rose-500/10 dark:text-rose-300">
              {errorMessage}
            </div>
          )}

          {!isEditing && (
            <div className="relative rounded-xl border border-dashed border-violet-300 bg-violet-50/60 p-4 dark:border-violet-500/30 dark:bg-violet-500/5">
              <label className="flex items-center gap-1.5 text-xs font-medium text-violet-700 dark:text-violet-300">
                <Sparkles className="h-3.5 w-3.5" />
                {t('enterpriseEvolution.technology.detail.catalog.label')}
              </label>
              <p className="mt-0.5 text-xs text-slate-500 dark:text-white/40">
                {t('enterpriseEvolution.technology.detail.catalog.hint')}
              </p>

              {selectedCatalogTemplate ? (
                <div className="mt-2 flex items-center justify-between gap-2 rounded-lg bg-white px-3 py-2 shadow-sm dark:bg-white/10">
                  <span className="text-sm font-medium text-slate-800 dark:text-white">
                    {selectedCatalogTemplate.name}
                  </span>
                  <button
                    type="button"
                    onClick={clearCatalogTemplate}
                    className="inline-flex items-center gap-1 rounded-md px-2 py-1 text-xs text-slate-400 hover:bg-slate-100 hover:text-slate-600 dark:text-white/40 dark:hover:bg-white/10"
                  >
                    <X className="h-3.5 w-3.5" />
                    {t('enterpriseEvolution.technology.detail.catalog.clear')}
                  </button>
                </div>
              ) : (
                <div className="relative mt-2">
                  <Search className="pointer-events-none absolute left-3 top-1/2 h-4 w-4 -translate-y-1/2 text-slate-400" />
                  <input
                    className={clsx(inputClass, 'pl-9')}
                    value={catalogSearch}
                    placeholder={t('enterpriseEvolution.technology.detail.catalog.searchPlaceholder')}
                    onFocus={() => setShowCatalogResults(true)}
                    onChange={(e) => {
                      setCatalogSearch(e.target.value);
                      setShowCatalogResults(true);
                    }}
                  />
                  {showCatalogResults && (
                    <div className="absolute z-10 mt-1 max-h-72 w-full overflow-y-auto rounded-lg border border-slate-200 bg-white shadow-lg dark:border-white/10 dark:bg-slate-900">
                      {catalogQuery.isLoading && (
                        <div className="px-3 py-2 text-xs text-slate-400">{t('common.loading')}</div>
                      )}
                      {!catalogQuery.isLoading && (catalogQuery.data ?? []).length === 0 && (
                        <div className="px-3 py-2 text-xs text-slate-400">
                          {t('enterpriseEvolution.technology.detail.catalog.noResults')}
                        </div>
                      )}
                      {(catalogQuery.data ?? []).map((template) => (
                        <button
                          type="button"
                          key={template.technologyCatalogTemplateId}
                          onClick={() => applyCatalogTemplate(template)}
                          className="flex w-full flex-col items-start gap-0.5 border-b border-slate-100 px-3 py-2 text-left last:border-0 hover:bg-violet-50 dark:border-white/5 dark:hover:bg-white/5"
                        >
                          <span className="text-sm font-medium text-slate-800 dark:text-white">{template.name}</span>
                          <span className="text-xs text-slate-400 dark:text-white/40">
                            {t(`enterpriseEvolution.technology.category.${template.category}`)}
                            {template.vendor ? ` · ${template.vendor}` : ''}
                            {' · '}
                            {t('enterpriseEvolution.technology.detail.catalog.moduleCount', { count: template.modules.length })}
                          </span>
                        </button>
                      ))}
                    </div>
                  )}
                </div>
              )}
            </div>
          )}

          <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
            <div>
              <label className={labelClass}>{t('enterpriseEvolution.technology.detail.name')}</label>
              <input className={inputClass} value={name} onChange={(e) => setName(e.target.value)} />
            </div>
            <div>
              <label className={labelClass}>{t('enterpriseEvolution.technology.detail.category')}</label>
              <select
                className={inputClass}
                value={category}
                onChange={(e) => setCategory(e.target.value as TechnologyCategory)}
              >
                {CATEGORY_OPTIONS.map((c) => (
                  <option key={c} value={c}>
                    {t(`enterpriseEvolution.technology.category.${c}`)}
                  </option>
                ))}
              </select>
            </div>

            <div className="sm:col-span-2">
              <label className="inline-flex items-center gap-2 text-sm text-slate-600 dark:text-white/60">
                <input
                  type="checkbox"
                  checked={isInternal}
                  onChange={(e) => setIsInternal(e.target.checked)}
                  className="h-4 w-4 rounded border-slate-300"
                />
                {t('enterpriseEvolution.technology.detail.isInternal')}
              </label>
            </div>

            {!isInternal && (
              <div className="sm:col-span-2">
                <label className={labelClass}>{t('enterpriseEvolution.technology.detail.vendor')}</label>
                <input className={inputClass} value={vendor} onChange={(e) => setVendor(e.target.value)} />
              </div>
            )}

            <div className="sm:col-span-2">
              <label className={labelClass}>{t('enterpriseEvolution.technology.detail.description')}</label>
              <textarea
                className={inputClass}
                rows={3}
                value={description}
                onChange={(e) => setDescription(e.target.value)}
              />
            </div>

            <div>
              <label className={labelClass}>{t('enterpriseEvolution.technology.detail.owner')}</label>
              <select className={inputClass} value={ownerPersonId} onChange={(e) => setOwnerPersonId(e.target.value)}>
                <option value="">{t('common.select')}</option>
                {(peopleQuery.data ?? []).map((p) => (
                  <option key={p.personId} value={p.personId}>
                    {p.displayName ?? p.email}
                  </option>
                ))}
              </select>
            </div>

            <div>
              <label className={labelClass}>{t('enterpriseEvolution.technology.detail.criticality')}</label>
              <select
                className={inputClass}
                value={criticality}
                onChange={(e) => setCriticality(e.target.value as TechnologyCriticality)}
              >
                {CRITICALITY_OPTIONS.map((c) => (
                  <option key={c} value={c}>
                    {t(`enterpriseEvolution.technology.criticality.${c}`)}
                  </option>
                ))}
              </select>
            </div>

            <div>
              <label className={labelClass}>{t('enterpriseEvolution.technology.detail.status')}</label>
              <select
                className={inputClass}
                value={status}
                onChange={(e) => setStatus(e.target.value as TechnologyStatus)}
              >
                {STATUS_OPTIONS.map((s) => (
                  <option key={s} value={s}>
                    {t(`enterpriseEvolution.technology.status.${s}`)}
                  </option>
                ))}
              </select>
            </div>

            <div>
              <label className={labelClass}>{t('enterpriseEvolution.technology.detail.lastReviewedDate')}</label>
              <input
                type="date"
                className={inputClass}
                value={lastReviewedDate}
                onChange={(e) => setLastReviewedDate(e.target.value)}
              />
            </div>

            <div className="sm:col-span-2">
              <label className="inline-flex items-center gap-2 text-sm text-slate-600 dark:text-white/60">
                <input
                  type="checkbox"
                  checked={isSystemOfRecord}
                  onChange={(e) => setIsSystemOfRecord(e.target.checked)}
                  className="h-4 w-4 rounded border-slate-300"
                />
                {t('enterpriseEvolution.technology.detail.isSystemOfRecord')}
              </label>
            </div>

            <div className="sm:col-span-2">
              <label className={labelClass}>{t('enterpriseEvolution.technology.detail.integrationNotes')}</label>
              <textarea
                className={inputClass}
                rows={2}
                value={integrationNotes}
                onChange={(e) => setIntegrationNotes(e.target.value)}
              />
            </div>

            {(status === 'PlannedReplacement' || status === 'UnderEvaluation') && (
              <div className="sm:col-span-2">
                <label className={labelClass}>{t('enterpriseEvolution.technology.detail.replacementPlanNotes')}</label>
                <textarea
                  className={inputClass}
                  rows={2}
                  value={replacementPlanNotes}
                  onChange={(e) => setReplacementPlanNotes(e.target.value)}
                />
              </div>
            )}
          </div>

          <div className="flex justify-end gap-3 border-t border-slate-100 pt-4 dark:border-white/10">
            <button
              type="submit"
              disabled={saveMutation.isPending}
              className="inline-flex items-center gap-1.5 rounded-full bg-gradient-to-r from-violet-500 to-indigo-500 px-5 py-2 text-sm font-semibold text-white shadow-md shadow-violet-500/20 transition hover:brightness-105 disabled:opacity-60"
            >
              {saveMutation.isPending ? t('common.saving') : t('common.save')}
            </button>
          </div>
        </form>
      )}

      {activeTab === 'modules' && isEditing && (
        <div className="space-y-4">
          <div className="flex items-center justify-between">
            <p className="text-sm text-slate-500 dark:text-white/50">
              {t('enterpriseEvolution.technology.detail.modulesIntro')}
            </p>
            <button
              type="button"
              onClick={openNewModuleForm}
              className="inline-flex items-center gap-1.5 rounded-full bg-violet-600 px-4 py-2 text-xs font-semibold text-white hover:bg-violet-700"
            >
              <Plus className="h-4 w-4" />
              {t('enterpriseEvolution.technology.detail.addModule')}
            </button>
          </div>

          <div className="space-y-2">
            {modules.map((m) => (
              <div
                key={m.technologyApplicationModuleId}
                className="flex flex-wrap items-center justify-between gap-3 rounded-xl border border-slate-200 bg-white p-4 shadow-sm dark:border-white/10 dark:bg-white/[0.03]"
              >
                <div>
                  <p className="font-medium text-slate-900 dark:text-white">{m.name}</p>
                  {m.description && <p className="text-xs text-slate-400 dark:text-white/40">{m.description}</p>}
                  <p className="mt-0.5 text-xs text-slate-400 dark:text-white/40">
                    {t('enterpriseEvolution.technology.detail.moduleOwner')}: {ownerName(m.ownerPersonId)}
                  </p>
                </div>
                <div className="flex flex-wrap items-center gap-2">
                  <span className={clsx('rounded-full px-2.5 py-1 text-xs font-medium', CRITICALITY_STYLES[m.criticality])}>
                    {t(`enterpriseEvolution.technology.criticality.${m.criticality}`)}
                  </span>
                  <span className={clsx('rounded-full px-2.5 py-1 text-xs font-medium', STATUS_STYLES[m.status])}>
                    {t(`enterpriseEvolution.technology.status.${m.status}`)}
                  </span>
                  <span className={clsx('rounded-full px-2.5 py-1 text-xs font-medium', ADOPTION_STYLES[m.adoptionStatus])}>
                    {t(`enterpriseEvolution.technology.adoption.${m.adoptionStatus}`)}
                  </span>
                  <button
                    type="button"
                    onClick={() => openEditModuleForm(m)}
                    className="rounded-lg p-1.5 text-slate-400 hover:bg-slate-100 hover:text-slate-700 dark:hover:bg-white/10 dark:hover:text-white"
                  >
                    <Pencil className="h-3.5 w-3.5" />
                  </button>
                  <button
                    type="button"
                    onClick={() => handleDeleteModule(m.technologyApplicationModuleId, m.name)}
                    className="rounded-lg p-1.5 text-slate-400 hover:bg-rose-50 hover:text-rose-600 dark:hover:bg-rose-500/10"
                  >
                    <Trash2 className="h-3.5 w-3.5" />
                  </button>
                </div>
              </div>
            ))}
            {modules.length === 0 && (
              <p className="rounded-xl border border-dashed border-slate-200 p-6 text-center text-sm text-slate-400 dark:border-white/10 dark:text-white/40">
                {t('enterpriseEvolution.technology.detail.noModules')}
              </p>
            )}
          </div>

          {showModuleForm && (
            <div
              className="fixed inset-0 z-50 flex items-start justify-center overflow-y-auto bg-slate-900/40 p-4 pt-10 backdrop-blur-sm dark:bg-black/60"
              onClick={() => setShowModuleForm(false)}
            >
              <form
                onSubmit={handleModuleSubmit}
                onClick={(e) => e.stopPropagation()}
                className="w-full max-w-2xl space-y-4 rounded-2xl border border-violet-200 bg-white p-5 shadow-xl dark:border-violet-500/20 dark:bg-slate-900"
              >
                <div className="flex items-center justify-between">
                  <h3 className="text-sm font-semibold text-slate-900 dark:text-white">
                    {moduleForm.moduleId
                      ? t('enterpriseEvolution.technology.detail.editModule')
                      : t('enterpriseEvolution.technology.detail.addModule')}
                  </h3>
                  <button
                    type="button"
                    onClick={() => setShowModuleForm(false)}
                    className="rounded-lg p-1 text-slate-400 hover:bg-slate-100 hover:text-slate-700 dark:hover:bg-white/10 dark:hover:text-white"
                  >
                    <X className="h-4 w-4" />
                  </button>
                </div>

                {moduleError && <p className="text-sm text-rose-600 dark:text-rose-300">{moduleError}</p>}

              {!moduleForm.moduleId && knownModuleOptions.length > 0 && (
                <div>
                  <label className={labelClass}>
                    {t('enterpriseEvolution.technology.detail.catalog.suggestedModuleLabel')}
                  </label>
                  {remainingKnownModuleOptions.length > 0 ? (
                    <select
                      className={inputClass}
                      value=""
                      onChange={(e) => {
                        const picked = remainingKnownModuleOptions.find((m) => m.name === e.target.value);
                        if (picked) {
                          setModuleForm((f) => ({ ...f, name: picked.name, description: picked.description ?? '' }));
                        }
                      }}
                    >
                      <option value="">{t('enterpriseEvolution.technology.detail.catalog.pickSuggestedModule')}</option>
                      {remainingKnownModuleOptions.map((m) => (
                        <option key={m.name} value={m.name}>
                          {m.name}
                        </option>
                      ))}
                    </select>
                  ) : (
                    <p className="mt-1 rounded-lg bg-slate-100 px-3 py-2 text-xs text-slate-500 dark:bg-white/5 dark:text-white/40">
                      {t('enterpriseEvolution.technology.detail.catalog.allKnownModulesAdded')}
                    </p>
                  )}
                </div>
              )}

              <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
                <div>
                  <label className={labelClass}>{t('enterpriseEvolution.technology.detail.name')}</label>
                  <input
                    className={inputClass}
                    value={moduleForm.name}
                    onChange={(e) => setModuleForm((f) => ({ ...f, name: e.target.value }))}
                  />
                </div>
                <div>
                  <label className={labelClass}>{t('enterpriseEvolution.technology.detail.moduleOwner')}</label>
                  <select
                    className={inputClass}
                    value={moduleForm.ownerPersonId}
                    onChange={(e) => setModuleForm((f) => ({ ...f, ownerPersonId: e.target.value }))}
                  >
                    <option value="">{t('enterpriseEvolution.technology.detail.inheritAppOwner')}</option>
                    {(peopleQuery.data ?? []).map((p) => (
                      <option key={p.personId} value={p.personId}>
                        {p.displayName ?? p.email}
                      </option>
                    ))}
                  </select>
                </div>
                <div className="sm:col-span-2">
                  <label className={labelClass}>{t('enterpriseEvolution.technology.detail.description')}</label>
                  <textarea
                    className={inputClass}
                    rows={2}
                    value={moduleForm.description}
                    onChange={(e) => setModuleForm((f) => ({ ...f, description: e.target.value }))}
                  />
                </div>
                <div>
                  <label className={labelClass}>{t('enterpriseEvolution.technology.detail.criticality')}</label>
                  <select
                    className={inputClass}
                    value={moduleForm.criticality}
                    onChange={(e) => setModuleForm((f) => ({ ...f, criticality: e.target.value as TechnologyCriticality }))}
                  >
                    {CRITICALITY_OPTIONS.map((c) => (
                      <option key={c} value={c}>
                        {t(`enterpriseEvolution.technology.criticality.${c}`)}
                      </option>
                    ))}
                  </select>
                </div>
                <div>
                  <label className={labelClass}>{t('enterpriseEvolution.technology.detail.status')}</label>
                  <select
                    className={inputClass}
                    value={moduleForm.status}
                    onChange={(e) => setModuleForm((f) => ({ ...f, status: e.target.value as TechnologyStatus }))}
                  >
                    {STATUS_OPTIONS.map((s) => (
                      <option key={s} value={s}>
                        {t(`enterpriseEvolution.technology.status.${s}`)}
                      </option>
                    ))}
                  </select>
                </div>
                <div>
                  <label className={labelClass}>{t('enterpriseEvolution.technology.detail.adoptionStatus')}</label>
                  <select
                    className={inputClass}
                    value={moduleForm.adoptionStatus}
                    onChange={(e) =>
                      setModuleForm((f) => ({ ...f, adoptionStatus: e.target.value as TechnologyModuleAdoptionStatus }))
                    }
                  >
                    {ADOPTION_OPTIONS.map((a) => (
                      <option key={a} value={a}>
                        {t(`enterpriseEvolution.technology.adoption.${a}`)}
                      </option>
                    ))}
                  </select>
                </div>
              </div>

              <div>
                <p className="mb-2 text-xs font-semibold uppercase tracking-wide text-slate-400 dark:text-white/40">
                  {t('enterpriseEvolution.technology.detail.moduleImpactScope')}
                </p>
                <p className="mb-3 text-xs text-slate-500 dark:text-white/50">
                  {t('enterpriseEvolution.technology.detail.moduleImpactScopeHint')}
                </p>
                <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
                  <ScopePicker
                    icon={Building2}
                    title={t('enterpriseEvolution.technology.detail.impact.departments')}
                    items={(departmentsQuery.data ?? []).map((d) => ({ id: d.departmentId, label: d.name }))}
                    selectedIds={moduleForm.departmentIds}
                    onChange={(ids) => setModuleForm((f) => ({ ...f, departmentIds: ids }))}
                  />
                  <ScopePicker
                    icon={Users}
                    title={t('enterpriseEvolution.technology.detail.impact.jobRoles')}
                    items={(jobRolesQuery.data ?? []).map((r) => ({ id: r.jobRoleId, label: r.title }))}
                    selectedIds={moduleForm.jobRoleIds}
                    onChange={(ids) => setModuleForm((f) => ({ ...f, jobRoleIds: ids }))}
                  />
                  <ScopePicker
                    icon={Workflow}
                    title={t('enterpriseEvolution.technology.detail.impact.processes')}
                    items={(processDocumentsQuery.data ?? []).map((p) => ({ id: p.processDocumentId, label: p.title }))}
                    selectedIds={moduleForm.processDocumentIds}
                    onChange={(ids) => setModuleForm((f) => ({ ...f, processDocumentIds: ids }))}
                  />
                  <ScopePicker
                    icon={GraduationCap}
                    title={t('enterpriseEvolution.technology.detail.impact.skills')}
                    items={(skillsQuery.data ?? []).map((s) => ({ id: s.skillId, label: s.name }))}
                    selectedIds={moduleForm.skillIds}
                    onChange={(ids) => setModuleForm((f) => ({ ...f, skillIds: ids }))}
                  />
                </div>
              </div>

              <div className="flex justify-end gap-2">
                <button
                  type="button"
                  onClick={() => setShowModuleForm(false)}
                  className="rounded-full px-4 py-2 text-xs font-semibold text-slate-500 hover:bg-slate-100 dark:text-white/50 dark:hover:bg-white/10"
                >
                  {t('common.cancel')}
                </button>
                <button
                  type="submit"
                  disabled={moduleMutation.isPending}
                  className="rounded-full bg-violet-600 px-4 py-2 text-xs font-semibold text-white hover:bg-violet-700 disabled:opacity-60"
                >
                  {t('common.save')}
                </button>
              </div>
            </form>
            </div>
          )}
        </div>
      )}

      {activeTab === 'impact' && isEditing && (
        <div className="grid grid-cols-1 gap-5 sm:grid-cols-2">
          <ScopePicker
            icon={Building2}
            title={t('enterpriseEvolution.technology.detail.impact.departments')}
            items={(departmentsQuery.data ?? []).map((d) => ({ id: d.departmentId, label: d.name }))}
            selectedIds={departmentIds}
            onChange={setDepartmentIds}
          />
          <ScopePicker
            icon={Users}
            title={t('enterpriseEvolution.technology.detail.impact.jobRoles')}
            items={(jobRolesQuery.data ?? []).map((r) => ({ id: r.jobRoleId, label: r.title }))}
            selectedIds={jobRoleIds}
            onChange={setJobRoleIds}
          />
          <ScopePicker
            icon={Workflow}
            title={t('enterpriseEvolution.technology.detail.impact.processes')}
            items={(processDocumentsQuery.data ?? []).map((p) => ({ id: p.processDocumentId, label: p.title }))}
            selectedIds={processDocumentIds}
            onChange={setProcessDocumentIds}
          />
          <ScopePicker
            icon={GraduationCap}
            title={t('enterpriseEvolution.technology.detail.impact.skills')}
            items={(skillsQuery.data ?? []).map((s) => ({ id: s.skillId, label: s.name }))}
            selectedIds={skillIds}
            onChange={setSkillIds}
          />
          <div className="sm:col-span-2">
            <button
              type="button"
              onClick={handleSubmit as unknown as () => void}
              disabled={saveMutation.isPending}
              className="inline-flex items-center gap-1.5 rounded-full bg-gradient-to-r from-violet-500 to-indigo-500 px-5 py-2 text-sm font-semibold text-white shadow-md shadow-violet-500/20 transition hover:brightness-105 disabled:opacity-60"
            >
              {saveMutation.isPending ? t('common.saving') : t('enterpriseEvolution.technology.detail.saveImpactScope')}
            </button>
          </div>
        </div>
      )}
    </div>
  );
}

function TabButton({
  icon: Icon,
  label,
  active,
  onClick,
  disabled,
}: {
  icon: typeof Info;
  label: string;
  active: boolean;
  onClick: () => void;
  disabled?: boolean;
}) {
  return (
    <button
      type="button"
      onClick={onClick}
      disabled={disabled}
      className={clsx(
        'flex items-center gap-1.5 border-b-2 px-4 py-2.5 text-sm font-medium transition disabled:cursor-not-allowed disabled:opacity-40',
        active
          ? 'border-violet-500 text-violet-600 dark:text-violet-300'
          : 'border-transparent text-slate-400 hover:text-slate-600 dark:text-white/40 dark:hover:text-white/70',
      )}
    >
      <Icon className="h-4 w-4" />
      {label}
    </button>
  );
}

function ScopePicker({
  icon: Icon,
  title,
  items,
  selectedIds,
  onChange,
}: {
  icon: typeof Building2;
  title: string;
  items: Array<{ id: string; label: string }>;
  selectedIds: string[];
  onChange: (ids: string[]) => void;
}) {
  const { t } = useTranslation();
  const [search, setSearch] = useState('');

  const filtered = useMemo(
    () => items.filter((i) => i.label.toLowerCase().includes(search.toLowerCase())),
    [items, search],
  );

  const toggle = (id: string) => {
    onChange(selectedIds.includes(id) ? selectedIds.filter((x) => x !== id) : [...selectedIds, id]);
  };

  return (
    <div className="rounded-2xl border border-slate-200 bg-white p-4 shadow-sm dark:border-white/10 dark:bg-white/[0.03]">
      <div className="mb-2 flex items-center justify-between gap-2">
        <div className="flex items-center gap-1.5 text-sm font-semibold text-slate-700 dark:text-white/80">
          <Icon className="h-4 w-4 text-violet-500" />
          {title}
        </div>
        <span className="text-xs text-slate-400 dark:text-white/40">{selectedIds.length}</span>
      </div>
      <input
        type="text"
        value={search}
        onChange={(e) => setSearch(e.target.value)}
        placeholder={t('common.search')}
        className="mb-2 w-full rounded-lg border border-slate-200 bg-white px-2.5 py-1.5 text-xs outline-none dark:border-white/10 dark:bg-white/5 dark:text-white"
      />
      <div className="max-h-48 space-y-1 overflow-y-auto pr-1">
        {filtered.map((i) => (
          <label
            key={i.id}
            className="flex cursor-pointer items-center gap-2 rounded-lg px-2 py-1.5 text-xs text-slate-600 hover:bg-slate-50 dark:text-white/60 dark:hover:bg-white/5"
          >
            <input
              type="checkbox"
              checked={selectedIds.includes(i.id)}
              onChange={() => toggle(i.id)}
              className="h-3.5 w-3.5 rounded border-slate-300"
            />
            {i.label}
          </label>
        ))}
        {filtered.length === 0 && (
          <p className="px-2 py-1.5 text-xs text-slate-400 dark:text-white/40">
            {t('enterpriseEvolution.technology.detail.noScopeResults')}
          </p>
        )}
      </div>
    </div>
  );
}
