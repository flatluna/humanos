import { useState, useEffect, useMemo } from 'react';
import { useTranslation } from 'react-i18next';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import { useAuth } from '@/auth/AuthContext';
import { getTenantPeople, getDepartments } from '@/api/orgStructureApi';
import {
  UploadCloud,
  FileText,
  RefreshCw,
  AlertTriangle,
  CheckCircle2,
  Layers,
  ListTree,
  Table,
  Sparkles,
  ArrowRight,
  Eye,
  FileDiff,
  Trash2,
} from 'lucide-react';
import {
  uploadProcessDocument,
  getProcessDocumentStructure,
  getProcessDocuments,
  compareProcessDocumentNewVersion,
  listProcessDocumentVersions,
  listProcessDocumentVersionDiffs,
  getProcessDocumentVersion,
  deleteProcessDocumentVersion,
  type ProcessDocumentUploadResponse,
  type ProcessDocumentStructureDto,
  type ProcessVersionCompareResponseDto,
  type ProcessDocumentVersionDiffRecordDto,
} from '@/api/processDocumentsApi';
import { ProcessVersionReviewModal } from './ProcessVersionReviewModal';
import { VersionDiffViewerModal } from './VersionDiffViewerModal';

export interface ProcessUploadStepProps {
  tenantId?: string;
  onStructureLoaded: (result: ProcessDocumentUploadResponse, structure: ProcessDocumentStructureDto) => void;
  onNext: () => void;
  initialUploadResult?: ProcessDocumentUploadResponse | null;
  initialStructure?: ProcessDocumentStructureDto | null;
  isEditMode?: boolean;
  /** Notifies the parent page that a new version was applied, so it can update the version badge
   * shown across every wizard step (e.g. "V2.0"). */
  onVersionApplied?: (newVersion: string) => void;
  /** Current version label (e.g. "1.0", "2.0") of the loaded process, shown prominently in this step
   * plus used to drive the version-history panel below. Undefined for a brand-new, not-yet-saved process. */
  currentVersion?: string | null;
  /** Notifies the parent page that the current version was deleted/undone and the document reverted to
   * an older structure+version, so it can update its in-memory structure WITHOUT navigating away from
   * whatever step the user is currently on (unlike onStructureLoaded, which jumps to Step 2). */
  onVersionReverted?: (structure: ProcessDocumentStructureDto, revertedVersion: string) => void;
}

export function ProcessUploadStep({
  tenantId,
  onStructureLoaded,
  onNext,
  initialUploadResult,
  initialStructure,
  isEditMode = false,
  onVersionApplied,
  currentVersion,
  onVersionReverted,
}: ProcessUploadStepProps) {
  const { t } = useTranslation();
  const { user } = useAuth();

  const [selectedFile, setSelectedFile] = useState<File | null>(null);
  const [processName, setProcessName] = useState('');
  const [processDescription, setProcessDescription] = useState('');
  const [processLanguage, setProcessLanguage] = useState('es');
  const [documentType, setDocumentType] = useState<'BusinessProcess' | 'Policy'>('BusinessProcess');
  const [authorPersonId, setAuthorPersonId] = useState(user?.personId ?? '');
  const [departmentId, setDepartmentId] = useState('');
  const [isUploading, setIsUploading] = useState(false);
  const [uploadError, setUploadError] = useState<string | null>(null);
  const [uploadResult, setUploadResult] = useState<ProcessDocumentUploadResponse | null>(initialUploadResult || null);
  const [structure, setStructure] = useState<ProcessDocumentStructureDto | null>(initialStructure || null);
  const [showFullStructureModal, setShowFullStructureModal] = useState(false);

  // "Mega reto": upload a new PDF version for an already-approved process (edit mode only).
  const [isComparingVersion, setIsComparingVersion] = useState(false);
  const [versionCompareError, setVersionCompareError] = useState<string | null>(null);
  const [compareResult, setCompareResult] = useState<ProcessVersionCompareResponseDto | null>(null);
  const [newVersionFile, setNewVersionFile] = useState<File | null>(null);
  const [newVersionAppliedLabel, setNewVersionAppliedLabel] = useState<string | null>(null);
  const [isDeletingVersion, setIsDeletingVersion] = useState(false);
  const [deleteVersionError, setDeleteVersionError] = useState<string | null>(null);
  const queryClient = useQueryClient();


  // Load existing processes in the organization to validate unique process name
  const { data: existingProcesses = [] } = useQuery({
    queryKey: ['processDocuments', tenantId],
    queryFn: () => getProcessDocuments(tenantId),
    enabled: !!tenantId,
  });

  const { data: tenantPeople = [] } = useQuery({
    queryKey: ['tenant-people', tenantId],
    queryFn: () => getTenantPeople(tenantId ?? ''),
    enabled: !!tenantId,
  });

  const { data: departments = [] } = useQuery({
    queryKey: ['departments', tenantId],
    queryFn: () => getDepartments(tenantId ?? ''),
    enabled: !!tenantId,
  });

  // Version history ("documentos pasados"): archived structure snapshots + the diffs applied between
  // them, so HR can see every version ever uploaded for this process, not just the current one.
  const { data: versionHistory = [] } = useQuery({
    queryKey: ['processDocumentVersions', structure?.document_id, tenantId],
    queryFn: () => listProcessDocumentVersions(structure!.document_id, tenantId),
    enabled: isEditMode && !!structure?.document_id,
  });
  const { data: versionDiffs = [] } = useQuery({
    queryKey: ['processDocumentVersionDiffs', structure?.document_id, tenantId],
    queryFn: () => listProcessDocumentVersionDiffs(structure!.document_id, tenantId),
    enabled: isEditMode && !!structure?.document_id,
  });
  const [viewingVersionBlobName, setViewingVersionBlobName] = useState<string | null>(null);
  const [viewingDiff, setViewingDiff] = useState<ProcessDocumentVersionDiffRecordDto | null>(null);
  const { data: viewedVersionStructure, isFetching: isLoadingViewedVersion } = useQuery({
    queryKey: ['processDocumentVersionContent', structure?.document_id, viewingVersionBlobName, tenantId],
    queryFn: () => getProcessDocumentVersion(structure!.document_id, viewingVersionBlobName!, tenantId),
    enabled: isEditMode && !!structure?.document_id && !!viewingVersionBlobName,
  });

  const trimmedName = processName.trim();
  const isDuplicateName = useMemo(() => {
    if (!trimmedName) return false;
    const lower = trimmedName.toLowerCase();
    return existingProcesses.some((p) => p.title.trim().toLowerCase() === lower);
  }, [trimmedName, existingProcesses]);

  useEffect(() => {
    if (initialUploadResult) setUploadResult(initialUploadResult);
  }, [initialUploadResult]);

  useEffect(() => {
    if (initialStructure) setStructure(initialStructure);
  }, [initialStructure]);

  useEffect(() => {
    if (!authorPersonId && user?.personId) {
      setAuthorPersonId(user.personId);
    }
  }, [authorPersonId, user?.personId]);

  const handleFileChange = (e: React.ChangeEvent<HTMLInputElement>) => {
    const file = e.target.files?.[0];
    if (file) {
      if (!file.name.toLowerCase().endsWith('.pdf') && file.type !== 'application/pdf') {
        setUploadError(t('processLearning.uploadStep.fileTypesNotice'));
        setSelectedFile(null);
        return;
      }
      setSelectedFile(file);
      setUploadError(null);
      if (!processName) {
        setProcessName(file.name.replace(/\.pdf$/i, ''));
      }
    }
  };

  const handleUpload = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!selectedFile) {
      setUploadError(t('processLearning.uploadStep.dropPrompt'));
      return;
    }

    if (!trimmedName) {
      setUploadError(t('processLearning.uploadStep.processNameRequiredError', 'El nombre del proceso es obligatorio y debe ser único.'));
      return;
    }

    if (isDuplicateName) {
      setUploadError(t('processLearning.uploadStep.duplicateNameError', 'Ya existe un proceso registrado con este nombre en tu organización. Elige un nombre único.'));
      return;
    }

    if (!authorPersonId) {
      setUploadError(t('processLearning.uploadStep.authorRequiredError'));
      return;
    }

    if (!departmentId) {
      setUploadError(t('processLearning.uploadStep.departmentRequiredError'));
      return;
    }

    setIsUploading(true);
    setUploadError(null);

    try {
      const result = await uploadProcessDocument(selectedFile, {
        processName: trimmedName,
        processDescription: processDescription.trim() || undefined,
        documentType,
        authorPersonId,
        departmentId: departmentId || undefined,
        organizationId: tenantId,
      });

      setUploadResult(result);

      // Fetch the full structured extraction. The upload response can arrive slightly before the
      // structured JSON is fully durable in storage, so retry a few times with a short backoff
      // instead of failing the whole step on a single transient 404.
      const maxAttempts = 5;
      let fullStructure: ProcessDocumentStructureDto | null = null;
      let lastError: unknown = null;
      for (let attempt = 1; attempt <= maxAttempts; attempt++) {
        try {
          fullStructure = await getProcessDocumentStructure(result.document_id, tenantId);
          break;
        } catch (fetchErr: any) {
          lastError = fetchErr;
          const isNotFound = fetchErr?.response?.status === 404;
          if (!isNotFound || attempt === maxAttempts) throw fetchErr;
          await new Promise((resolve) => setTimeout(resolve, attempt * 1000));
        }
      }
      if (!fullStructure) throw lastError;

      setStructure(fullStructure);
      onStructureLoaded(result, fullStructure);
    } catch (err: any) {
      console.error('Error uploading process document:', err);
      const msg = err.response?.data?.message || err.message || 'Error al procesar el documento PDF.';
      setUploadError(msg);
    } finally {
      setIsUploading(false);
    }
  };

  // Edit mode loads an existing process via GetProcessDocumentStructure, never via a real "upload"
  // response — synthesize a display-only summary from the structure so the completion card (with the
  // "Subir nueva versión" button) still renders instead of a blank upload form.
  const displaySummary = useMemo(() => {
    if (uploadResult) return uploadResult;
    if (!structure) return null;
    const stepsCount = structure.chapters.reduce((sum, c) => sum + c.steps.length, 0);
    return {
      document_id: structure.document_id,
      file_name: structure.source_file?.file_name || structure.document_title,
      process_name: structure.process_name,
      status: 'completed' as const,
      source_storage_path: structure.source_file?.storage_path || '',
      structured_result_path: '',
      chapters_identified: structure.chapters.length,
      steps_identified: stepsCount,
      tables_extracted: structure.tables?.length ?? 0,
      warnings: structure.warnings ?? [],
    };
  }, [uploadResult, structure]);

  const handleNewVersionFileChange = async (e: React.ChangeEvent<HTMLInputElement>) => {
    const file = e.target.files?.[0];
    e.target.value = '';
    if (!file || !structure) return;

    setVersionCompareError(null);
    setIsComparingVersion(true);
    try {
      const result = await compareProcessDocumentNewVersion(structure.document_id, file, tenantId);
      setCompareResult(result);
      setNewVersionFile(file);
    } catch (err: any) {
      setVersionCompareError(err?.response?.data?.message || err?.message || 'Error al comparar la nueva versión del documento.');
    } finally {
      setIsComparingVersion(false);
    }
  };

  const handleVersionApplied = (mergedStructure: ProcessDocumentStructureDto, newVersion: string) => {
    setStructure(mergedStructure);
    setCompareResult(null);
    setNewVersionFile(null);
    setNewVersionAppliedLabel(newVersion);
    onVersionApplied?.(newVersion);
    if (displaySummary) {
      onStructureLoaded(displaySummary, mergedStructure);
    }
  };

  const handleDeleteCurrentVersion = async () => {
    if (!structure || !currentVersion) return;
    const confirmed = window.confirm(
      `¿Eliminar la versión actual (V${currentVersion})? El proceso regresará a la versión anterior. Esta acción no se puede deshacer.`,
    );
    if (!confirmed) return;

    setDeleteVersionError(null);
    setIsDeletingVersion(true);
    try {
      const result = await deleteProcessDocumentVersion(structure.document_id, currentVersion, tenantId);
      const restoredStructure = await getProcessDocumentStructure(structure.document_id, tenantId);
      setStructure(restoredStructure);
      setNewVersionAppliedLabel(null);
      onVersionReverted?.(restoredStructure, result.revertedToVersion);
      onVersionApplied?.(result.revertedToVersion);
      queryClient.invalidateQueries({ queryKey: ['processDocumentVersions', structure.document_id, tenantId] });
      queryClient.invalidateQueries({ queryKey: ['processDocumentVersionDiffs', structure.document_id, tenantId] });
    } catch (err: any) {
      setDeleteVersionError(err?.response?.data?.message || err?.message || 'Error al eliminar la versión actual.');
    } finally {
      setIsDeletingVersion(false);
    }
  };

  const handleReset = () => {
    setSelectedFile(null);
    setUploadResult(null);
    setStructure(null);
    setUploadError(null);
  };

  return (
    <div className="space-y-6">
      {/* Upload card if not yet uploaded */}
      {!displaySummary ? (
        <div className="rounded-2xl border border-slate-200 bg-white p-6 shadow-sm dark:border-white/10 dark:bg-slate-900/40">
          <div className="mb-4">
            <h3 className="text-base font-bold text-slate-900 dark:text-white">
              {t('processLearning.uploadStep.title')}
            </h3>
            <p className="text-xs text-slate-500 dark:text-white/60">
              {t('processLearning.uploadStep.subtitle')}
            </p>
          </div>

          <form onSubmit={handleUpload} className="space-y-5">
            {/* File dropzone */}
            <div className="relative flex flex-col items-center justify-center rounded-xl border-2 border-dashed border-slate-300 p-8 text-center transition hover:border-brand-500 dark:border-white/20 dark:hover:border-brand-400">
              <input
                type="file"
                accept=".pdf,application/pdf"
                onChange={handleFileChange}
                disabled={isUploading}
                aria-label="Seleccionar archivo PDF"
                className="absolute inset-0 h-full w-full cursor-pointer opacity-0"
              />
              <div className="flex h-12 w-12 items-center justify-center rounded-full bg-brand-50 text-brand-600 dark:bg-brand-500/10 dark:text-brand-400">
                <UploadCloud className="h-6 w-6" />
              </div>
              <p className="mt-3 text-sm font-medium text-slate-900 dark:text-white">
                {selectedFile ? (
                  <span className="flex items-center gap-2 text-brand-600 dark:text-brand-400 font-semibold">
                    <FileText className="h-4 w-4" />
                    {selectedFile.name} ({(selectedFile.size / 1024 / 1024).toFixed(2)} MB)
                  </span>
                ) : (
                  t('processLearning.uploadStep.dropPrompt')
                )}
              </p>
              <p className="mt-1 text-xs text-slate-400 dark:text-white/40">
                {t('processLearning.uploadStep.fileTypesNotice')}
              </p>
            </div>

            {/* Form Fields */}
            <div className="grid grid-cols-1 gap-4 md:grid-cols-3">
              <div className="md:col-span-2">
                <div className="flex items-center justify-between">
                  <label className="block text-xs font-semibold uppercase tracking-wider text-slate-700 dark:text-white/70">
                    {t(documentType === 'Policy'
                      ? 'processLearning.uploadStep.policyNameLabel'
                      : 'processLearning.uploadStep.processNameLabel')} <span className="text-rose-500 font-bold">*</span>
                  </label>
                  <span className="text-[10px] font-bold text-rose-500 uppercase tracking-wider">
                    Obligatorio & Único
                  </span>
                </div>
                <input
                  type="text"
                  required
                  value={processName}
                  onChange={(e) => {
                    setProcessName(e.target.value);
                    if (uploadError) setUploadError(null);
                  }}
                  placeholder={t(documentType === 'Policy'
                    ? 'processLearning.uploadStep.policyNamePlaceholder'
                    : 'processLearning.uploadStep.processNamePlaceholder')}
                  disabled={isUploading}
                  className={`mt-1.5 w-full rounded-xl border px-3.5 py-2.5 text-sm shadow-sm focus:outline-none focus:ring-2 transition-colors ${
                    isDuplicateName
                      ? 'border-rose-400 bg-rose-50/20 text-rose-900 focus:border-rose-500 focus:ring-rose-500/20 dark:border-rose-500 dark:bg-rose-950/20 dark:text-white'
                      : 'border-slate-200 bg-white text-slate-900 focus:border-brand-500 focus:ring-brand-500/20 dark:border-white/10 dark:bg-white/5 dark:text-white'
                  }`}
                />
                {isDuplicateName ? (
                  <p className="mt-1 flex items-center gap-1 text-[11px] font-semibold text-rose-600 dark:text-rose-400">
                    <AlertTriangle className="h-3.5 w-3.5 shrink-0" />
                    <span>{t('processLearning.uploadStep.duplicateNameError', 'Ya existe un proceso registrado con este nombre en tu organización. Elige un nombre único.')}</span>
                  </p>
                ) : (
                  <p className="mt-1 text-[11px] text-slate-400 dark:text-white/40">
                    {t(documentType === 'Policy'
                      ? 'processLearning.uploadStep.policyNameHelp'
                      : 'processLearning.uploadStep.processNameHelp')}
                  </p>
                )}
              </div>

              <div>
                <label className="block text-xs font-semibold uppercase tracking-wider text-slate-500 dark:text-white/50">
                  {t('processLearning.uploadStep.languageLabel')}
                </label>
                <select
                  value={processLanguage}
                  onChange={(e) => setProcessLanguage(e.target.value)}
                  disabled={isUploading}
                  className="mt-1.5 w-full rounded-xl border border-slate-200 bg-white px-3.5 py-2.5 text-sm text-slate-900 shadow-sm focus:border-brand-500 focus:outline-none focus:ring-2 focus:ring-brand-500/20 dark:border-white/10 dark:bg-white/5 dark:text-white"
                >
                  <option value="es">Español (es)</option>
                  <option value="en">English (en)</option>
                </select>
              </div>

              <div>
                <label className="block text-xs font-semibold uppercase tracking-wider text-slate-500 dark:text-white/50">
                  {t('processLearning.uploadStep.departmentLabel')} <span className="font-bold text-rose-500">*</span>
                </label>
                <select
                  value={departmentId}
                  onChange={(e) => setDepartmentId(e.target.value)}
                  disabled={isUploading || departments.length === 0}
                  required
                  className="mt-1.5 w-full rounded-xl border border-slate-200 bg-white px-3.5 py-2.5 text-sm text-slate-900 shadow-sm focus:border-brand-500 focus:outline-none focus:ring-2 focus:ring-brand-500/20 dark:border-white/10 dark:bg-white/5 dark:text-white"
                >
                  <option value="">{t('processLearning.uploadStep.departmentPlaceholder')}</option>
                  {departments.map((dept) => (
                    <option key={dept.departmentId} value={dept.departmentId}>
                      {dept.name}
                    </option>
                  ))}
                </select>
                <p className="mt-1 text-[11px] text-slate-400 dark:text-white/40">
                  {t('processLearning.uploadStep.departmentHelp')}
                </p>
              </div>

              <div>
                <label className="block text-xs font-semibold uppercase tracking-wider text-slate-500 dark:text-white/50">
                  {t('processLearning.uploadStep.documentTypeLabel')} <span className="font-bold text-rose-500">*</span>
                </label>
                <select
                  value={documentType}
                  onChange={(e) => setDocumentType(e.target.value as 'BusinessProcess' | 'Policy')}
                  disabled={isUploading}
                  className="mt-1.5 w-full rounded-xl border border-slate-200 bg-white px-3.5 py-2.5 text-sm text-slate-900 shadow-sm focus:border-brand-500 focus:outline-none focus:ring-2 focus:ring-brand-500/20 dark:border-white/10 dark:bg-white/5 dark:text-white"
                >
                  <option value="BusinessProcess">{t('processLearning.documentTypes.businessProcess')}</option>
                  <option value="Policy">{t('processLearning.documentTypes.policy')}</option>
                </select>
              </div>

              <div className="md:col-span-2">
                <label className="block text-xs font-semibold uppercase tracking-wider text-slate-500 dark:text-white/50">
                  {t('processLearning.uploadStep.authorLabel')} <span className="font-bold text-rose-500">*</span>
                </label>
                <select
                  value={authorPersonId}
                  onChange={(e) => setAuthorPersonId(e.target.value)}
                  disabled={isUploading || tenantPeople.length === 0}
                  required
                  className="mt-1.5 w-full rounded-xl border border-slate-200 bg-white px-3.5 py-2.5 text-sm text-slate-900 shadow-sm focus:border-brand-500 focus:outline-none focus:ring-2 focus:ring-brand-500/20 dark:border-white/10 dark:bg-white/5 dark:text-white"
                >
                  <option value="">{t('processLearning.uploadStep.authorPlaceholder')}</option>
                  {tenantPeople.filter((person) => person.isActive).map((person) => (
                    <option key={person.personId} value={person.personId}>
                      {person.displayName || person.email || person.personId}
                    </option>
                  ))}
                </select>
                <p className="mt-1 text-[11px] text-slate-400 dark:text-white/40">
                  {t('processLearning.uploadStep.authorHelp')}
                </p>
              </div>

              <div className="md:col-span-3">
                <label className="block text-xs font-semibold uppercase tracking-wider text-slate-500 dark:text-white/50">
                  {t('processLearning.uploadStep.processDescLabel')}
                </label>
                <input
                  type="text"
                  value={processDescription}
                  onChange={(e) => setProcessDescription(e.target.value)}
                  placeholder={t('processLearning.uploadStep.processDescPlaceholder')}
                  disabled={isUploading}
                  className="mt-1.5 w-full rounded-xl border border-slate-200 bg-white px-3.5 py-2.5 text-sm text-slate-900 shadow-sm focus:border-brand-500 focus:outline-none focus:ring-2 focus:ring-brand-500/20 dark:border-white/10 dark:bg-white/5 dark:text-white"
                />
              </div>
            </div>

            {/* Error banner */}
            {uploadError && (
              <div className="flex items-center gap-2 rounded-xl bg-rose-50 p-3.5 text-sm text-rose-700 dark:bg-rose-500/10 dark:text-rose-400">
                <AlertTriangle className="h-4 w-4 shrink-0" />
                <span>{uploadError}</span>
              </div>
            )}

            {/* Submit Action */}
            <div className="flex justify-end">
              <button
                type="submit"
                disabled={!selectedFile || isUploading || !trimmedName || !authorPersonId || !departmentId || isDuplicateName}
                className="inline-flex min-h-11 items-center gap-2 rounded-xl bg-gradient-to-r from-brand-600 to-indigo-600 px-6 py-2.5 text-sm font-semibold text-white shadow-md shadow-brand-500/25 transition hover:from-brand-500 hover:to-indigo-500 disabled:cursor-not-allowed disabled:opacity-50"
              >
                {isUploading ? (
                  <>
                    <RefreshCw className="h-4 w-4 animate-spin" />
                    <span>{t('processLearning.uploadStep.uploadingText')}</span>
                  </>
                ) : (
                  <>
                    <Sparkles className="h-4 w-4" />
                    <span>{t('processLearning.uploadStep.uploadBtn')}</span>
                  </>
                )}
              </button>
            </div>
          </form>
        </div>
      ) : (
        /* Completion Summary Card */
        <div className="space-y-6">
          <div className="rounded-2xl border border-emerald-200 bg-emerald-50/50 p-6 dark:border-emerald-500/20 dark:bg-emerald-500/5">
            <div className="flex flex-col gap-4 md:flex-row md:items-center md:justify-between">
              <div className="flex items-start gap-3">
                <CheckCircle2 className="mt-0.5 h-6 w-6 text-emerald-600 dark:text-emerald-400" />
                <div>
                  <div className="flex items-center gap-2">
                    <h3 className="text-lg font-bold text-slate-900 dark:text-white">
                      {displaySummary.process_name || displaySummary.file_name}
                    </h3>
                    {currentVersion && (
                      <span
                        title="Versión actualmente cargada en este wizard"
                        className="rounded-md border border-brand-300 bg-brand-50 px-2 py-0.5 text-[11px] font-bold text-brand-700 dark:border-brand-500/30 dark:bg-brand-500/10 dark:text-brand-400"
                      >
                        Versión actual: V{currentVersion}
                      </span>
                    )}
                  </div>
                  <p className="text-xs text-slate-500 dark:text-white/60">
                    {t('processLearning.uploadStep.documentId')}{' '}
                    <code className="rounded bg-slate-200/60 px-1.5 py-0.5 font-mono text-slate-800 dark:bg-white/10 dark:text-white">
                      {displaySummary.document_id}
                    </code>
                  </p>
                </div>
              </div>

              <div className="flex items-center gap-2">
                {isEditMode ? (
                  <label className="relative inline-flex cursor-pointer items-center gap-2 rounded-xl border border-brand-300 bg-brand-50 px-4 py-2 text-xs font-semibold text-brand-700 transition hover:bg-brand-100 dark:border-brand-500/30 dark:bg-brand-500/10 dark:text-brand-400">
                    {isComparingVersion ? <RefreshCw className="h-4 w-4 animate-spin" /> : <FileDiff className="h-4 w-4" />}
                    <span>{isComparingVersion ? 'Comparando...' : 'Subir nueva versión'}</span>
                    <input
                      type="file"
                      accept=".pdf,application/pdf"
                      onChange={handleNewVersionFileChange}
                      disabled={isComparingVersion}
                      className="absolute inset-0 h-full w-full cursor-pointer opacity-0"
                    />
                  </label>
                ) : (
                  <button
                    type="button"
                    onClick={handleReset}
                    className="rounded-xl border border-slate-300 bg-white px-4 py-2 text-xs font-semibold text-slate-700 transition hover:bg-slate-50 dark:border-white/10 dark:bg-white/5 dark:text-white"
                  >
                    {t('processLearning.uploadStep.replaceFileBtn')}
                  </button>
                )}
                <button
                  type="button"
                  onClick={onNext}
                  className="inline-flex items-center gap-2 rounded-xl bg-gradient-to-r from-brand-600 to-indigo-600 px-5 py-2 text-xs font-semibold text-white shadow-sm hover:from-brand-500 hover:to-indigo-500"
                >
                  <span>{t('processLearning.uploadStep.reviewProcessBtn')}</span>
                  <ArrowRight className="h-4 w-4" />
                </button>
              </div>
            </div>

            {versionCompareError && (
              <div className="mt-3 flex items-center gap-2 rounded-xl bg-rose-50 p-3 text-xs text-rose-700 dark:bg-rose-500/10 dark:text-rose-400">
                <AlertTriangle className="h-4 w-4 shrink-0" />
                <span>{versionCompareError}</span>
              </div>
            )}

            {newVersionAppliedLabel && (
              <div className="mt-3 flex items-center gap-2 rounded-xl bg-emerald-50 p-3 text-xs text-emerald-700 dark:bg-emerald-500/10 dark:text-emerald-400">
                <CheckCircle2 className="h-4 w-4 shrink-0" />
                <span>Nueva versión ({newVersionAppliedLabel}) aplicada. Revisa los pasos siguientes y vuelve a aprobar el proceso para guardar los cambios.</span>
              </div>
            )}

            {/* Metrics Grid */}
            <div className="mt-6 grid grid-cols-2 gap-3 sm:grid-cols-4 lg:grid-cols-6">
              <div className="rounded-xl bg-white p-3.5 shadow-sm dark:bg-white/5 border border-slate-200/60 dark:border-white/5 text-center">
                <div className="flex items-center justify-center gap-1.5 text-brand-600 dark:text-brand-400">
                  <Layers className="h-4 w-4" />
                  <span className="text-[10px] font-bold uppercase tracking-wider">{t('processLearning.uploadStep.chapters')}</span>
                </div>
                <p className="mt-1 text-2xl font-bold text-slate-900 dark:text-white">
                  {displaySummary.chapters_identified}
                </p>
              </div>

              <div className="rounded-xl bg-white p-3.5 shadow-sm dark:bg-white/5 border border-slate-200/60 dark:border-white/5 text-center">
                <div className="flex items-center justify-center gap-1.5 text-indigo-600 dark:text-indigo-400">
                  <ListTree className="h-4 w-4" />
                  <span className="text-[10px] font-bold uppercase tracking-wider">{t('processLearning.uploadStep.steps')}</span>
                </div>
                <p className="mt-1 text-2xl font-bold text-slate-900 dark:text-white">
                  {displaySummary.steps_identified}
                </p>
              </div>

              <div className="rounded-xl bg-white p-3.5 shadow-sm dark:bg-white/5 border border-slate-200/60 dark:border-white/5 text-center">
                <div className="flex items-center justify-center gap-1.5 text-teal-600 dark:text-teal-400">
                  <Table className="h-4 w-4" />
                  <span className="text-[10px] font-bold uppercase tracking-wider">{t('processLearning.uploadStep.tables')}</span>
                </div>
                <p className="mt-1 text-2xl font-bold text-slate-900 dark:text-white">
                  {displaySummary.tables_extracted}
                </p>
              </div>

              <div className="rounded-xl bg-white p-3.5 shadow-sm dark:bg-white/5 border border-slate-200/60 dark:border-white/5 text-center">
                <div className="flex items-center justify-center gap-1.5 text-violet-600 dark:text-violet-400">
                  <FileText className="h-4 w-4" />
                  <span className="text-[10px] font-bold uppercase tracking-wider">{t('processLearning.uploadStep.appendices')}</span>
                </div>
                <p className="mt-1 text-2xl font-bold text-slate-900 dark:text-white">
                  {structure?.appendices.length ?? 0}
                </p>
              </div>

              <div className="rounded-xl bg-white p-3.5 shadow-sm dark:bg-white/5 border border-slate-200/60 dark:border-white/5 text-center">
                <div className="flex items-center justify-center gap-1.5 text-amber-600 dark:text-amber-400">
                  <AlertTriangle className="h-4 w-4" />
                  <span className="text-[10px] font-bold uppercase tracking-wider">{t('processLearning.uploadStep.warnings')}</span>
                </div>
                <p className="mt-1 text-2xl font-bold text-slate-900 dark:text-white">
                  {displaySummary.warnings?.length ?? 0}
                </p>
              </div>

              <div className="rounded-xl bg-white p-3.5 shadow-sm dark:bg-white/5 border border-slate-200/60 dark:border-white/5 flex flex-col justify-center items-center">
                <button
                  type="button"
                  onClick={() => setShowFullStructureModal(true)}
                  className="inline-flex items-center gap-1 text-xs font-semibold text-brand-600 hover:text-brand-700 dark:text-brand-400"
                >
                  <Eye className="h-3.5 w-3.5" />
                  <span>{t('processLearning.common.viewFullStructure')}</span>
                </button>
              </div>
            </div>
          </div>

          {/* Warnings notice if any */}
          {Boolean(displaySummary.warnings?.length) && (
            <div className="rounded-xl border border-amber-200 bg-amber-50/50 p-4 text-xs text-amber-800 dark:border-amber-500/20 dark:bg-amber-500/5 dark:text-amber-300">
              <p className="font-semibold">{t('processLearning.uploadStep.warnings')}:</p>
              <ul className="mt-1 list-inside list-disc space-y-1">
                {displaySummary.warnings!.map((w, idx) => (
                  <li key={idx}>{w}</li>
                ))}
              </ul>
            </div>
          )}

          {/* Version history: every past PDF version uploaded for this process, with what changed
             between each one, so HR can always answer "¿en qué versión estoy y qué cambió?" without
             guessing. The current (live) version is always the first row and links to the live PDF;
             archived rows are read-only snapshots of the STRUCTURE only (see note below). */}
          {isEditMode && (
            <div className="rounded-2xl border border-slate-200 bg-white p-5 shadow-sm dark:border-white/10 dark:bg-slate-900/40">
              <div className="mb-3 flex items-center gap-2">
                <FileDiff className="h-4 w-4 text-brand-600 dark:text-brand-400" />
                <h4 className="text-sm font-bold text-slate-900 dark:text-white">Historial de versiones</h4>
              </div>

              <ul className="divide-y divide-slate-100 dark:divide-white/5">
                {/* Current / live version — always the latest, links straight to the original source PDF. */}
                <li className="flex flex-wrap items-center justify-between gap-2 py-2.5">
                  <div className="flex items-center gap-2">
                    <span className="rounded-md bg-emerald-50 px-2 py-0.5 text-xs font-bold text-emerald-700 dark:bg-emerald-500/10 dark:text-emerald-400">
                      V{currentVersion ?? '1.0'} (actual)
                    </span>
                    <span className="text-[11px] text-slate-500 dark:text-white/50">
                      {displaySummary.process_name || displaySummary.file_name}
                    </span>
                  </div>
                  <div className="flex items-center gap-3">
                    <a
                      href={`/api/process-documents/${displaySummary.document_id}/source-pdf?organizationId=${encodeURIComponent(tenantId ?? '')}`}
                      target="_blank"
                      rel="noreferrer"
                      className="inline-flex items-center gap-1 text-[11px] font-semibold text-slate-600 underline hover:text-slate-800 dark:text-white/70"
                    >
                      <FileDiff className="h-3.5 w-3.5" />
                      <span>PDF original (lo subido)</span>
                    </a>
                    {versionHistory.length > 0 && (
                      <button
                        type="button"
                        onClick={handleDeleteCurrentVersion}
                        disabled={isDeletingVersion}
                        title="Deshace la última versión aplicada y regresa a la anterior. Solo se puede eliminar la versión más reciente, una a la vez (nunca la original)."
                        className="inline-flex items-center gap-1 text-[11px] font-semibold text-rose-600 underline hover:text-rose-800 disabled:opacity-50 dark:text-rose-400"
                      >
                        <Trash2 className="h-3.5 w-3.5" />
                        <span>{isDeletingVersion ? 'Eliminando…' : 'Eliminar esta versión'}</span>
                      </button>
                    )}
                  </div>
                </li>

                {deleteVersionError && (
                  <li className="flex items-center gap-2 py-2 text-[11px] font-semibold text-rose-600 dark:text-rose-400">
                    <AlertTriangle className="h-3.5 w-3.5 shrink-0" />
                    <span>{deleteVersionError}</span>
                  </li>
                )}

                {versionHistory.map((v) => {
                  const diff = versionDiffs.find((d) => d.fromVersion === v.versionLabel);
                  return (
                    <li key={v.blobName} className="flex flex-wrap items-center justify-between gap-2 py-2.5">
                      <div className="flex items-center gap-2">
                        <span className="rounded-md bg-slate-100 px-2 py-0.5 text-xs font-bold text-slate-700 dark:bg-white/10 dark:text-white/80">
                          V{v.versionLabel}
                        </span>
                        <span className="text-[11px] text-slate-500 dark:text-white/50">
                          {new Date(v.archivedAtUtc).toLocaleString()}
                        </span>
                        {diff && (
                          <span className="flex items-center gap-1.5 text-[11px] text-slate-500 dark:text-white/50">
                            <span className="text-emerald-600 dark:text-emerald-400">+{diff.changes.filter((c) => c.status === 'added').length}</span>
                            <span className="text-amber-600 dark:text-amber-400">~{diff.changes.filter((c) => c.status === 'modified').length}</span>
                            <span className="text-rose-600 dark:text-rose-400">-{diff.changes.filter((c) => c.status === 'removed').length}</span>
                          </span>
                        )}
                      </div>
                      <div className="flex items-center gap-3">
                        <a
                          href={`/api/process-documents/${displaySummary.document_id}/versions/${encodeURIComponent(v.versionLabel)}/source-pdf?organizationId=${encodeURIComponent(tenantId ?? '')}`}
                          target="_blank"
                          rel="noreferrer"
                          className="inline-flex items-center gap-1 text-[11px] font-semibold text-slate-600 underline hover:text-slate-800 dark:text-white/70"
                          title={`PDF original tal como estaba en V${v.versionLabel} (si no aparece, esta versión fue aplicada antes de que esta función existiera)`}
                        >
                          <FileDiff className="h-3.5 w-3.5" />
                          <span>PDF original (V{v.versionLabel})</span>
                        </a>
                        {diff && (
                          <button
                            type="button"
                            onClick={() => setViewingDiff(diff)}
                            className="inline-flex items-center gap-1 text-[11px] font-semibold text-brand-600 underline hover:text-brand-700 dark:text-brand-400"
                          >
                            <FileDiff className="h-3.5 w-3.5" />
                            <span>Ver cambios (V{diff.fromVersion} → V{diff.toVersion})</span>
                          </button>
                        )}
                      </div>
                    </li>
                  );
                })}
              </ul>

              {versionHistory.length === 0 && (
                <p className="mt-2 text-[11px] text-slate-400 dark:text-white/40">
                  Todavía no se ha aplicado ninguna versión nueva sobre este proceso.
                </p>
              )}

              <p className="mt-3 text-[11px] text-slate-400 dark:border-white/5 dark:text-white/40">
                Nota: cada versión archivada guarda su ESTRUCTURA (capítulos/pasos) y su PDF original tal
                como estaban en ese momento (las versiones aplicadas antes de esta función no tendrán PDF
                archivado). Las skills/asignaciones vinculadas no se versionan — esas siempre reflejan el
                estado actual en base de datos.
              </p>
            </div>
          )}
        </div>
      )}

      {/* Full Structure Modal */}
      {showFullStructureModal && structure && (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-black/60 p-4 backdrop-blur-sm">
          <div className="flex max-h-[85vh] w-full max-w-4xl flex-col rounded-2xl border border-slate-200 bg-white shadow-2xl dark:border-white/10 dark:bg-slate-900">
            <div className="flex items-center justify-between border-b border-slate-200 p-4 dark:border-white/10">
              <h3 className="text-sm font-bold text-slate-900 dark:text-white">
                {structure.document_title}
              </h3>
              <button
                type="button"
                onClick={() => setShowFullStructureModal(false)}
                className="rounded-lg p-1.5 text-slate-400 hover:bg-slate-100 dark:hover:bg-white/10"
              >
                ✕
              </button>
            </div>
            <div className="flex-1 overflow-auto p-4">
              <pre className="rounded-xl bg-slate-900 p-4 font-mono text-xs text-slate-100 dark:bg-black/80 max-h-96">
                {JSON.stringify(structure, null, 2)}
              </pre>
            </div>
            <div className="flex justify-end border-t border-slate-200 p-3 dark:border-white/10">
              <button
                type="button"
                onClick={() => setShowFullStructureModal(false)}
                className="rounded-xl bg-slate-900 px-4 py-2 text-xs font-semibold text-white dark:bg-white dark:text-slate-900"
              >
                {t('processLearning.common.close')}
              </button>
            </div>
          </div>
        </div>
      )}

      {/* Archived-version viewer modal — read-only snapshot of a past version's structure. */}
      {viewingVersionBlobName && (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-black/60 p-4 backdrop-blur-sm">
          <div className="flex max-h-[85vh] w-full max-w-4xl flex-col rounded-2xl border border-slate-200 bg-white shadow-2xl dark:border-white/10 dark:bg-slate-900">
            <div className="flex items-center justify-between border-b border-slate-200 p-4 dark:border-white/10">
              <h3 className="text-sm font-bold text-slate-900 dark:text-white">
                {isLoadingViewedVersion ? 'Cargando versión...' : (viewedVersionStructure?.document_title ?? 'Versión archivada')}
              </h3>
              <button
                type="button"
                onClick={() => setViewingVersionBlobName(null)}
                className="rounded-lg p-1.5 text-slate-400 hover:bg-slate-100 dark:hover:bg-white/10"
              >
                ✕
              </button>
            </div>
            <div className="flex-1 overflow-auto p-4">
              {isLoadingViewedVersion ? (
                <div className="flex items-center justify-center gap-2 py-10 text-xs text-slate-500 dark:text-white/50">
                  <RefreshCw className="h-4 w-4 animate-spin" />
                  <span>Cargando contenido de la versión archivada...</span>
                </div>
              ) : (
                <pre className="rounded-xl bg-slate-900 p-4 font-mono text-xs text-slate-100 dark:bg-black/80 max-h-96">
                  {JSON.stringify(viewedVersionStructure, null, 2)}
                </pre>
              )}
            </div>
            <div className="flex justify-end border-t border-slate-200 p-3 dark:border-white/10">
              <button
                type="button"
                onClick={() => setViewingVersionBlobName(null)}
                className="rounded-xl bg-slate-900 px-4 py-2 text-xs font-semibold text-white dark:bg-white dark:text-slate-900"
              >
                {t('processLearning.common.close')}
              </button>
            </div>
          </div>
        </div>
      )}

      {/* Read-only per-version-diff viewer (text + real images, added/modified/removed). */}
      {viewingDiff && (
        <VersionDiffViewerModal diff={viewingDiff} onClose={() => setViewingDiff(null)} />
      )}

      {/* "Mega reto" new-version review modal */}
      {compareResult && structure && (
        <ProcessVersionReviewModal
          documentId={structure.document_id}
          tenantId={tenantId}
          compareResult={compareResult}
          currentStructure={structure}
          sourceFile={newVersionFile}
          onClose={() => {
            setCompareResult(null);
            setNewVersionFile(null);
          }}
          onApplied={handleVersionApplied}
        />
      )}
    </div>
  );
}
