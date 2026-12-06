import { useRef, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { useMutation, useQueryClient } from '@tanstack/react-query';
import { FileText, Loader2, Trash2, Upload } from 'lucide-react';
import {
  addProjectMilestoneArtifact,
  deleteProjectMilestoneArtifact,
  getProjectMilestoneArtifactUrl,
  type ProjectMilestoneArtifactTypeCode,
  type ProjectMilestoneDto,
} from '@/api/projectPlanApi';

function artifactTypeOptions(isEnglish: boolean): { value: ProjectMilestoneArtifactTypeCode; label: string }[] {
  return isEnglish
    ? [
        { value: 'ProcessDocument', label: 'Process document' },
        { value: 'SystemChangeEvidence', label: 'System change evidence (e.g. SAP screenshot)' },
        { value: 'RoleDescription', label: 'Role description' },
        { value: 'OrgChart', label: 'Org chart' },
        { value: 'PolicyDocument', label: 'Policy document' },
        { value: 'Other', label: 'Other' },
      ]
    : [
        { value: 'ProcessDocument', label: 'Documento de proceso' },
        { value: 'SystemChangeEvidence', label: 'Evidencia de cambio en sistema (ej. captura SAP)' },
        { value: 'RoleDescription', label: 'Descripción de rol' },
        { value: 'OrgChart', label: 'Organigrama' },
        { value: 'PolicyDocument', label: 'Documento de política' },
        { value: 'Other', label: 'Otro' },
      ];
}

/** Full evidence ("artifact") management panel for a milestone — shown inside
 * each step's page (not as a standalone card outside the steps) so it's clear
 * the evidence belongs to the step you're working on, even though the list
 * itself is shared and accumulates across every step of the milestone. */
export function ProjectMilestoneArtifactsPanel({ milestone }: { milestone: ProjectMilestoneDto }) {
  const { i18n } = useTranslation();
  const isEnglish = Boolean(i18n.language?.startsWith('en'));
  const ARTIFACT_TYPE_OPTIONS = artifactTypeOptions(isEnglish);
  const queryClient = useQueryClient();
  const fileInputRef = useRef<HTMLInputElement>(null);
  const [error, setError] = useState<string | null>(null);
  const [label, setLabel] = useState('');
  const [artifactTypeCode, setArtifactTypeCode] = useState<ProjectMilestoneArtifactTypeCode>('ProcessDocument');
  const [description, setDescription] = useState('');
  const [pendingFile, setPendingFile] = useState<File | null>(null);

  const invalidate = () => queryClient.invalidateQueries({ queryKey: ['project-plan', milestone.initiativeId] });

  const addMutation = useMutation({
    mutationFn: () => {
      if (!pendingFile) throw new Error(isEnglish ? 'Choose a file.' : 'Selecciona un archivo.');
      return addProjectMilestoneArtifact(milestone.projectMilestoneId, {
        label,
        artifactTypeCode,
        description,
        file: pendingFile,
      });
    },
    onSuccess: () => {
      setError(null);
      setLabel('');
      setDescription('');
      setArtifactTypeCode('ProcessDocument');
      setPendingFile(null);
      if (fileInputRef.current) fileInputRef.current.value = '';
      invalidate();
    },
    onError: () => setError(isEnglish ? 'Could not upload the artifact. Please try again.' : 'No se pudo subir el artifact. Intenta de nuevo.'),
  });

  const deleteMutation = useMutation({
    mutationFn: (projectMilestoneArtifactId: string) => deleteProjectMilestoneArtifact(projectMilestoneArtifactId),
    onSuccess: () => {
      setError(null);
      invalidate();
    },
    onError: () => setError(isEnglish ? 'Could not delete the artifact. Please try again.' : 'No se pudo eliminar el artifact. Intenta de nuevo.'),
  });

  const handleSubmit = (e: React.FormEvent) => {
    e.preventDefault();
    if (!pendingFile) {
      setError(isEnglish ? 'Choose a file.' : 'Selecciona un archivo.');
      return;
    }
    if (!label.trim() || !description.trim()) {
      setError(isEnglish ? 'Label and description are required.' : 'Label y descripción son obligatorios.');
      return;
    }
    addMutation.mutate();
  };

  return (
    <div className="rounded-2xl border border-indigo-200 bg-indigo-50/50 p-5 dark:border-indigo-400/20 dark:bg-indigo-500/5">
      <div className="flex items-center gap-2 text-sm font-semibold uppercase tracking-[0.12em] text-indigo-700 dark:text-indigo-300">
        <FileText className="h-4 w-4" /> {isEnglish ? 'Milestone artifacts' : 'Artifacts del milestone'}
      </div>
      <p className="mt-1.5 text-sm text-slate-600 dark:text-white/60">
        {isEnglish
          ? 'The evidence (documents, screenshots, org charts, etc.) that accumulates at any step of this milestone and serves as the basis for creating the Capability at the end. Each step can produce a different artifact — none replaces another, all remain visible here and can be deleted if added by mistake.'
          : 'La evidencia (documentos, capturas, organigramas, etc.) que se va acumulando en cualquier paso de este milestone y que sirve de base para crear la Capability al final. Cada paso puede producir un artifact distinto — ninguno reemplaza a otro, todos quedan visibles aquí y se pueden eliminar si fue un error.'}
      </p>

      <div className="mt-4 space-y-2">
        {milestone.artifacts.length === 0 ? (
          <span className="text-sm text-slate-500 dark:text-white/50">
            {isEnglish ? 'No artifact has been uploaded yet.' : 'Aún no se ha subido ningún artifact.'}
          </span>
        ) : (
          milestone.artifacts.map((artifact) => (
            <div
              key={artifact.projectMilestoneArtifactId}
              className="flex flex-col gap-1 rounded-lg border border-indigo-200 bg-white p-3 text-sm dark:border-indigo-400/30 dark:bg-white/10"
            >
              <div className="flex flex-wrap items-center justify-between gap-2">
                <a
                  href={getProjectMilestoneArtifactUrl(artifact.projectMilestoneArtifactId)}
                  target="_blank"
                  rel="noreferrer"
                  className="inline-flex items-center gap-2 font-medium text-indigo-700 hover:underline dark:text-indigo-200"
                >
                  <FileText className="h-4 w-4" /> {artifact.label}
                </a>
                <div className="flex items-center gap-2">
                  <span className="rounded-full bg-indigo-100 px-2 py-0.5 text-xs font-medium text-indigo-700 dark:bg-indigo-400/20 dark:text-indigo-200">
                    {ARTIFACT_TYPE_OPTIONS.find((o) => o.value === artifact.artifactTypeCode)?.label ?? artifact.artifactTypeCode}
                  </span>
                  <button
                    type="button"
                    onClick={() => deleteMutation.mutate(artifact.projectMilestoneArtifactId)}
                    disabled={deleteMutation.isPending}
                    className="text-slate-400 hover:text-rose-600 disabled:opacity-60"
                    aria-label={isEnglish ? 'Delete artifact' : 'Eliminar artifact'}
                  >
                    <Trash2 className="h-4 w-4" />
                  </button>
                </div>
              </div>
              <p className="text-slate-600 dark:text-white/60">{artifact.description}</p>
              <p className="text-xs text-slate-500 dark:text-white/40">
                {isEnglish
                  ? `Uploaded by ${artifact.uploadedByName ?? 'unknown'}`
                  : `Subido por ${artifact.uploadedByName ?? 'desconocido'}`}
                {artifact.uploadedAtUtc
                  ? isEnglish
                    ? ` on ${new Date(artifact.uploadedAtUtc).toLocaleString()}`
                    : ` el ${new Date(artifact.uploadedAtUtc).toLocaleString()}`
                  : ''}
              </p>
            </div>
          ))
        )}
      </div>

      <form onSubmit={handleSubmit} className="mt-4 space-y-3 rounded-lg border border-dashed border-indigo-300 p-3 dark:border-indigo-400/30">
        <div className="grid gap-3 sm:grid-cols-2">
          <label className="block text-sm">
            <span className="mb-1 block font-medium text-slate-700 dark:text-white/70">Label</span>
            <input
              type="text"
              value={label}
              onChange={(e) => setLabel(e.target.value)}
              placeholder={isEnglish ? 'E.g. Updated process design' : 'Ej. Diseño actualizado del proceso'}
              className="w-full rounded-lg border border-slate-300 px-3 py-2 text-sm dark:border-white/20 dark:bg-white/5"
            />
          </label>
          <label className="block text-sm">
            <span className="mb-1 block font-medium text-slate-700 dark:text-white/70">
              {isEnglish ? 'Artifact type' : 'Tipo de artifact'}
            </span>
            <select
              value={artifactTypeCode}
              onChange={(e) => setArtifactTypeCode(e.target.value as ProjectMilestoneArtifactTypeCode)}
              className="w-full rounded-lg border border-slate-300 px-3 py-2 text-sm dark:border-white/20 dark:bg-white/5"
            >
              {ARTIFACT_TYPE_OPTIONS.map((o) => (
                <option key={o.value} value={o.value}>
                  {o.label}
                </option>
              ))}
            </select>
          </label>
        </div>
        <label className="block text-sm">
          <span className="mb-1 block font-medium text-slate-700 dark:text-white/70">
            {isEnglish ? 'Full description' : 'Descripción completa'}
          </span>
          <textarea
            value={description}
            onChange={(e) => setDescription(e.target.value)}
            rows={2}
            placeholder={
              isEnglish
                ? 'Explain exactly what this artifact contains (e.g. updated commercial onboarding process with the new checkpoints and manager handoffs)'
                : 'Explica qué contiene exactamente este artifact (ej. proceso de onboarding comercial actualizado con los nuevos checkpoints y handoffs de manager)'
            }
            className="w-full rounded-lg border border-slate-300 px-3 py-2 text-sm dark:border-white/20 dark:bg-white/5"
          />
        </label>

        <div className="flex flex-wrap items-center gap-3">
          <button
            type="button"
            onClick={() => fileInputRef.current?.click()}
            className="inline-flex items-center gap-2 rounded-lg border border-indigo-300 bg-white px-3 py-2 text-sm font-medium text-indigo-700 hover:bg-indigo-50 dark:border-indigo-400/30 dark:bg-white/10 dark:text-indigo-200"
          >
            <Upload className="h-4 w-4" /> {pendingFile ? pendingFile.name : isEnglish ? 'Choose file' : 'Elegir archivo'}
          </button>
          <input
            ref={fileInputRef}
            type="file"
            accept=".pdf,.docx,.png,.jpg,.jpeg"
            className="hidden"
            onChange={(e) => setPendingFile(e.target.files?.[0] ?? null)}
          />
          <button
            type="submit"
            disabled={addMutation.isPending}
            className="inline-flex items-center gap-2 rounded-lg bg-indigo-600 px-3 py-2 text-sm font-semibold text-white hover:bg-indigo-700 disabled:opacity-60"
          >
            {addMutation.isPending ? <Loader2 className="h-4 w-4 animate-spin" /> : null}
            {isEnglish ? 'Add artifact' : 'Agregar artifact'}
          </button>
        </div>
      </form>

      {error ? <p className="mt-2 text-xs text-rose-600">{error}</p> : null}
    </div>
  );
}
