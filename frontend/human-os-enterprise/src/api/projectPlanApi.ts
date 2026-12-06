import { apiClient } from '@/api/index';

export type ProjectDeliveryApproachCode = 'Sequential' | 'Iterative' | 'Hybrid';
export type ProjectActionItemSourceTypeCode = 'BehaviorReadiness' | 'ImpactRemediation';
export type ProjectActionItemStatusCode = 'Draft' | 'Open' | 'InProgress' | 'Completed';
export type ProjectActionItemPhaseCode = 'Initiate' | 'Design' | 'Develop' | 'Deploy' | 'Stabilize';

export interface ProjectActionItemDto {
  projectActionItemId: string;
  milestoneId: string;
  sourceTypeCode: ProjectActionItemSourceTypeCode;
  relatedTargetBehaviorId: string | null;
  relatedTargetBehaviorStatement: string | null;
  relatedChangeImpactId: string | null;
  relatedChangeImpactStatement: string | null;
  relatedScopeTypeCode: string | null;
  relatedScopeReferenceName: string | null;
  relatedScopeReferenceId: string | null;
  actionStatement: string;
  ownerPersonId: string | null;
  ownerPersonName: string | null;
  ownerRoleCode: string | null;
  expectedResult: string | null;
  isCapabilityEnablement: boolean;
  linkedCapabilityId: string | null;
  linkedCapabilityName: string | null;
  phaseCode: ProjectActionItemPhaseCode;
  statusCode: ProjectActionItemStatusCode;
  isLateWarning: boolean;
  impactedRoleNames: string[] | null;
  impactedDepartmentNames: string[] | null;
  executionNotes: string | null;
  executedByPersonId: string | null;
  executedByPersonName: string | null;
  executedAtUtc: string | null;
  approvedByPersonId: string | null;
  approvedByPersonName: string | null;
  approvedAtUtc: string | null;
  approvalNotes: string | null;
}

export interface SaveProjectActionItemRequest {
  milestoneId: string;
  sourceTypeCode: ProjectActionItemSourceTypeCode;
  relatedTargetBehaviorId?: string | null;
  relatedChangeImpactId?: string | null;
  actionStatement: string;
  ownerPersonId?: string | null;
  ownerRoleCode?: string | null;
  expectedResult?: string | null;
  isCapabilityEnablement?: boolean;
  phaseCode?: ProjectActionItemPhaseCode | null;
  statusCode?: ProjectActionItemStatusCode | null;
}

export interface ProjectMilestoneDto {
  projectMilestoneId: string;
  initiativeId: string;
  name: string;
  sequenceOrder: number;
  targetDate: string | null;
  ownerPersonId: string | null;
  ownerPersonName: string | null;
  isGoLive: boolean;
  whatWillBeDelivered: string | null;
  whoWillBeImpacted: string | null;
  artifactName: string | null;
  artifactTypeCode: string | null;
  artifacts: ProjectMilestoneArtifactDto[];
  isDraft: boolean;
  actionItems: ProjectActionItemDto[];
}

export type ProjectMilestoneArtifactTypeCode =
  | 'ProcessDocument'
  | 'SystemChangeEvidence'
  | 'RoleDescription'
  | 'OrgChart'
  | 'PolicyDocument'
  | 'Other';

export interface ProjectMilestoneArtifactDto {
  projectMilestoneArtifactId: string;
  label: string;
  artifactTypeCode: ProjectMilestoneArtifactTypeCode;
  description: string;
  fileName: string;
  contentType: string;
  uploadedByPersonId: string;
  uploadedByName: string | null;
  uploadedAtUtc: string;
}

export interface SaveProjectMilestoneRequest {
  name: string;
  sequenceOrder: number;
  targetDate?: string | null;
  ownerPersonId?: string | null;
  isGoLive: boolean;
  whatWillBeDelivered?: string | null;
  whoWillBeImpacted?: string | null;
}

export interface SaveProjectPlanHeaderRequest {
  deliveryApproachCode?: ProjectDeliveryApproachCode | null;
  projectOwnerPersonId?: string | null;
  projectStartDate?: string | null;
  targetCompletionDate?: string | null;
  primaryGoLiveDate?: string | null;
}

export interface ProjectPlanDto {
  initiativeId: string;
  deliveryApproachCode: ProjectDeliveryApproachCode | null;
  projectOwnerPersonId: string | null;
  projectOwnerPersonName: string | null;
  projectStartDate: string | null;
  targetCompletionDate: string | null;
  primaryGoLiveDate: string | null;
  milestones: ProjectMilestoneDto[];
}

export interface ProposedProjectActionItemDto {
  sourceTypeCode: ProjectActionItemSourceTypeCode;
  relatedTargetBehaviorId: string | null;
  relatedTargetBehaviorStatement: string | null;
  relatedChangeImpactId: string | null;
  relatedChangeImpactStatement: string | null;
  relatedScopeReferenceName: string | null;
  relatedScopeTypeCode: string | null;
  actionStatement: string;
  ownerPersonId: string | null;
  ownerPersonName: string | null;
  ownerRoleCode: string | null;
  expectedResult: string | null;
  isCapabilityEnablement: boolean;
  phaseCode: ProjectActionItemPhaseCode;
  isLateWarning: boolean;
}

export interface ProposedProjectMilestoneDto {
  name: string;
  sequenceOrder: number;
  targetDate: string | null;
  isGoLive: boolean;
  whatWillBeDelivered: string | null;
  whoWillBeImpacted: string | null;
  ownerPersonId: string | null;
  ownerPersonName: string | null;
  artifactName: string | null;
  artifactTypeCode: string | null;
  actionItems: ProposedProjectActionItemDto[];
}

export interface ProjectPlanningAgentSuggestionsDto {
  suggestedDeliveryApproachCode: ProjectDeliveryApproachCode | null;
  milestones: ProposedProjectMilestoneDto[];
}

export async function getProjectPlan(initiativeId: string, language?: string): Promise<ProjectPlanDto> {
  const { data } = await apiClient.get<ProjectPlanDto>(`/enterprise-evolution/initiatives/${initiativeId}/project-plan`, {
    params: language ? { language } : undefined,
  });
  return data;
}

export async function saveProjectPlanHeader(
  initiativeId: string,
  body: SaveProjectPlanHeaderRequest,
): Promise<ProjectPlanDto> {
  const { data } = await apiClient.put<ProjectPlanDto>(
    `/enterprise-evolution/initiatives/${initiativeId}/project-plan`,
    body,
  );
  return data;
}

export async function createProjectMilestone(
  initiativeId: string,
  body: SaveProjectMilestoneRequest,
): Promise<ProjectMilestoneDto> {
  const { data } = await apiClient.post<ProjectMilestoneDto>(
    `/enterprise-evolution/initiatives/${initiativeId}/project-plan/milestones`,
    body,
  );
  return data;
}

export async function updateProjectMilestone(
  projectMilestoneId: string,
  body: SaveProjectMilestoneRequest,
): Promise<ProjectMilestoneDto> {
  const { data } = await apiClient.put<ProjectMilestoneDto>(
    `/enterprise-evolution/project-plan/milestones/${projectMilestoneId}`,
    body,
  );
  return data;
}

export async function deleteProjectMilestone(projectMilestoneId: string): Promise<void> {
  await apiClient.delete(`/enterprise-evolution/project-plan/milestones/${projectMilestoneId}`);
}

export async function createProjectActionItem(body: SaveProjectActionItemRequest): Promise<ProjectActionItemDto> {
  const { data } = await apiClient.post<ProjectActionItemDto>(`/enterprise-evolution/project-plan/action-items`, body);
  return data;
}

export async function updateProjectActionItem(
  projectActionItemId: string,
  body: SaveProjectActionItemRequest,
): Promise<ProjectActionItemDto> {
  const { data } = await apiClient.put<ProjectActionItemDto>(
    `/enterprise-evolution/project-plan/action-items/${projectActionItemId}`,
    body,
  );
  return data;
}

export async function deleteProjectActionItem(projectActionItemId: string): Promise<void> {
  await apiClient.delete(`/enterprise-evolution/project-plan/action-items/${projectActionItemId}`);
}

/// Records the real-world evidence of what was done to execute this step; this
/// is what moves the action item's statusCode to Completed.
export async function recordProjectActionItemExecution(
  projectActionItemId: string,
  executionNotes: string,
): Promise<ProjectActionItemDto> {
  const { data } = await apiClient.put<ProjectActionItemDto>(
    `/enterprise-evolution/project-plan/action-items/${projectActionItemId}/execution`,
    { executionNotes },
  );
  return data;
}

/// Records who reviewed/authorized the execution evidence already captured on
/// this step. Informational only — does not change statusCode.
export async function approveProjectActionItem(
  projectActionItemId: string,
  approvedByPersonId: string,
  approvalNotes?: string | null,
): Promise<ProjectActionItemDto> {
  const { data } = await apiClient.put<ProjectActionItemDto>(
    `/enterprise-evolution/project-plan/action-items/${projectActionItemId}/approval`,
    { approvedByPersonId, approvalNotes: approvalNotes ?? null },
  );
  return data;
}

/// Adds a new evidence file ("artifact") to the milestone's accumulating
/// evidence list — can be called from any unlocked step; the result is
/// visible/usable from every step and is part of the evidence basis for
/// creating the Capability at the end of the milestone.
export async function addProjectMilestoneArtifact(
  projectMilestoneId: string,
  options: { label: string; artifactTypeCode: ProjectMilestoneArtifactTypeCode; description: string; file: File },
): Promise<ProjectMilestoneDto> {
  const contentBase64 = await fileToBase64(options.file);
  const { data } = await apiClient.post<ProjectMilestoneDto>(
    `/enterprise-evolution/project-plan/milestones/${projectMilestoneId}/artifacts`,
    {
      label: options.label,
      artifactTypeCode: options.artifactTypeCode,
      description: options.description,
      fileName: options.file.name,
      contentType: options.file.type,
      contentBase64,
    },
  );
  return data;
}

/// Soft-deletes one evidence file (e.g. uploaded by mistake or a duplicate).
export async function deleteProjectMilestoneArtifact(
  projectMilestoneArtifactId: string,
): Promise<ProjectMilestoneDto> {
  const { data } = await apiClient.delete<ProjectMilestoneDto>(
    `/enterprise-evolution/project-plan/milestones/artifacts/${projectMilestoneArtifactId}`,
  );
  return data;
}

export function getProjectMilestoneArtifactUrl(projectMilestoneArtifactId: string): string {
  return `/api/enterprise-evolution/project-plan/milestones/artifacts/${projectMilestoneArtifactId}/content`;
}

export type GapAnalysisChangeStatusCode = 'Added' | 'Removed' | 'Modified';

export interface GapAnalysisChangeDto {
  statusCode: GapAnalysisChangeStatusCode;
  topic: string;
  changeSummary: string;
}

export interface GapAnalysisImpactedRoleDto {
  roleId: string | null;
  roleName: string;
  /** What concretely changes for people in this role (1-2 direct sentences). */
  impactSummary: string;
  /** Exact Topic values (from this analysis' changes[]) that affect this role. */
  relatedChangeTopics: string[];
  /** Why these changes matter for this role/the organization. */
  whyItMatters: string;
  /** Computed server-side: count of relatedChangeTopics that are "Added" changes. */
  newStepsCount: number;
  /** Computed server-side: count of relatedChangeTopics that are "Modified" changes. */
  modifiedStepsCount: number;
}

export type ProjectRoleImpactStatusCode =
  | 'Proposed'
  | 'UnderReview'
  | 'Validated'
  | 'Approved'
  | 'Rejected';

export interface ProjectRoleImpactDto {
  projectRoleImpactId: string;
  projectActionItemGapAnalysisId: string;
  jobRoleId: string | null;
  roleName: string;
  impactSummary: string;
  relatedChangeTopics: string[];
  whyItMatters: string;
  newStepsCount: number;
  modifiedStepsCount: number;
  statusCode: ProjectRoleImpactStatusCode;
  consolidatedByPersonId: string | null;
  consolidatedByPersonName: string | null;
  consolidatedAtUtc: string | null;
  validatedByPersonId: string | null;
  validatedByPersonName: string | null;
  validatedAtUtc: string | null;
  validationNotes: string | null;
  approvedByPersonId: string | null;
  approvedByPersonName: string | null;
  approvedAtUtc: string | null;
  approvalNotes: string | null;
}

export interface GapAnalysisDto {
  projectActionItemGapAnalysisId: string;
  projectActionItemId: string;
  beforeArtifactId: string;
  beforeArtifactLabel: string;
  afterArtifactId: string;
  afterArtifactLabel: string;
  summaryText: string;
  changes: GapAnalysisChangeDto[];
  impactedRoles: GapAnalysisImpactedRoleDto[];
  roleImpacts: ProjectRoleImpactDto[];
  generatedAtUtc: string;
  generatedByPersonId: string;
  generatedByName: string | null;
}

/// Triggers the AI "before vs. after" comparison between two already-uploaded
/// milestone artifacts for this action item. Works for any phase/step.
export async function generateGapAnalysis(
  projectActionItemId: string,
  options: { beforeArtifactId: string; afterArtifactId: string; language?: string },
): Promise<GapAnalysisDto> {
  const { data } = await apiClient.post<GapAnalysisDto>(
    `/enterprise-evolution/project-plan/action-items/${projectActionItemId}/gap-analysis`,
    { beforeArtifactId: options.beforeArtifactId, afterArtifactId: options.afterArtifactId },
    { params: options.language ? { language: options.language } : undefined },
  );
  return data;
}

/// Returns the latest Gap Analysis for this action item, or null if none has
/// been generated yet (404 from the API).
export async function getGapAnalysis(projectActionItemId: string): Promise<GapAnalysisDto | null> {
  try {
    const { data } = await apiClient.get<GapAnalysisDto>(
      `/enterprise-evolution/project-plan/action-items/${projectActionItemId}/gap-analysis`,
    );
    return data;
  } catch (error: any) {
    if (error?.response?.status === 404) {
      return null;
    }
    throw error;
  }
}

/// Lets the reviewer adjust the agent-suggested impacted roles.
export async function updateGapAnalysisImpactedRoles(
  projectActionItemGapAnalysisId: string,
  impactedRoles: GapAnalysisImpactedRoleDto[],
): Promise<GapAnalysisDto> {
  const { data } = await apiClient.put<GapAnalysisDto>(
    `/enterprise-evolution/project-plan/gap-analysis/${projectActionItemGapAnalysisId}/impacted-roles`,
    { impactedRoles },
  );
  return data;
}

export async function validateProjectRoleImpact(
  projectRoleImpactId: string,
  notes?: string | null,
): Promise<ProjectRoleImpactDto> {
  try {
    const { data } = await apiClient.post<ProjectRoleImpactDto>(
      `/enterprise-evolution/project-plan/role-impacts/${projectRoleImpactId}/validate`,
      { notes: notes ?? null },
    );
    return data;
  } catch (error) {
    const message = (error as { response?: { data?: { message?: string } } }).response?.data?.message;
    throw new Error(message || 'No se pudo validar el impacto del rol.');
  }
}

export async function approveProjectRoleImpact(
  projectRoleImpactId: string,
  notes?: string | null,
): Promise<ProjectRoleImpactDto> {
  try {
    const { data } = await apiClient.post<ProjectRoleImpactDto>(
      `/enterprise-evolution/project-plan/role-impacts/${projectRoleImpactId}/approve`,
      { notes: notes ?? null },
    );
    return data;
  } catch (error) {
    const message = (error as { response?: { data?: { message?: string } } }).response?.data?.message;
    throw new Error(message || 'No se pudo aprobar el impacto del rol.');
  }
}

export async function rejectProjectRoleImpact(
  projectRoleImpactId: string,
  notes?: string | null,
): Promise<ProjectRoleImpactDto> {
  try {
    const { data } = await apiClient.post<ProjectRoleImpactDto>(
      `/enterprise-evolution/project-plan/role-impacts/${projectRoleImpactId}/reject`,
      { notes: notes ?? null },
    );
    return data;
  } catch (error) {
    const message = (error as { response?: { data?: { message?: string } } }).response?.data?.message;
    throw new Error(message || 'No se pudo rechazar el impacto del rol.');
  }
}

function fileToBase64(file: File): Promise<string> {
  return new Promise((resolve, reject) => {
    const reader = new FileReader();
    reader.onload = () => {
      const result = reader.result as string;
      // Strip the "data:<mime>;base64," prefix FileReader adds.
      resolve(result.substring(result.indexOf(',') + 1));
    };
    reader.onerror = () => reject(reader.error);
    reader.readAsDataURL(file);
  });
}

export async function suggestProjectPlan(
  initiativeId: string,
  language?: string,
): Promise<ProjectPlanningAgentSuggestionsDto> {
  const { data } = await apiClient.post<ProjectPlanningAgentSuggestionsDto>(
    `/enterprise-evolution/initiatives/${initiativeId}/project-plan/suggestions`,
    undefined,
    { params: language ? { language } : undefined },
  );
  return data;
}
