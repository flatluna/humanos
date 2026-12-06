import { apiClient } from '@/api/index';

// ── Role Card (Organization module, matrix layer 4) ────────────────────

export interface RoleCardBehaviorSummaryDto {
  targetBehaviorId: string;
  behaviorCode: string;
  behaviorStatement: string;
  /** How the actor performs this today, before the change. Only meaningful when occurrence is Tomorrow or Both. */
  currentStateStatement: string | null;
  occurrence: 'Today' | 'Tomorrow' | 'Both' | null;
  transitionType: 'Evolve' | 'Redeploy' | 'Emerge' | null;
  isLeftBehind: boolean;
  activeCapabilityCount: number;
}

export interface RoleCardPersonProgressDto {
  roleCardPersonProgressId: string;
  targetBehaviorId: string;
  status: 'NotStarted' | 'InProgress' | 'Completed';
  completedAtUtc: string | null;
}

export interface RoleCardScopeSummaryDto {
  changeScopeId: string;
  scopeTypeCode: 'PROCESS' | 'POLICY';
  scopeTypeName: string;
  /** How this process/policy works today, before the change. */
  currentStateStatement: string | null;
  /** How this process/policy will work after the change. */
  futureStateStatement: string;
  /** Resolved title of the governed Process/Policy document this scope points at
   * (via ChangeScope.ReferenceId -> ProcessDocumentRecord), read live — null when
   * not registered in HumanOS. */
  processName: string | null;
}

export interface RoleCardWhatChangedItemDto {
  scopeTypeCode: string;
  scopeTypeName: string;
  /** Name of the governed item this points at (Process title, Technology name, Department name, Role title), when resolved. */
  referenceName: string | null;
}

export interface RoleCardOutcomeMetricOptionDto {
  outcomeMetricId: string;
  outcomeCode: string;
  metricName: string;
  outcomeStatement: string;
}

export interface RoleCardOutcomeMetricSummaryDto {
  roleCardOutcomeMetricId: string;
  outcomeMetricId: string;
  outcomeCode: string;
  metricName: string;
  outcomeStatement: string;
  /** Narrative chain for display: the Scope/Impact text this metric measures the success of. */
  relatedImpactStatement: string | null;
  relatedScopeStatement: string | null;
}

export interface SelectRoleCardOutcomeMetricRequest {
  outcomeMetricId: string;
}

export interface RoleCardAssignmentDto {
  roleCardPersonAssignmentId: string;
  personId: string;
  personDisplayName: string | null;
  tenureStartUtc: string;
  endedAtUtc: string | null;
  isActive: boolean;
  progress: RoleCardPersonProgressDto[];
}

export interface RoleCardDto {
  roleCardId: string;
  tenantId: string;
  narrativeVersionId: string;
  jobRoleId: string;
  jobRoleTitle: string | null;
  status: 'Draft' | 'Published' | 'Retired';
  version: number;
  roleChangeSummary: string | null;
  aiDraft: RoleCardAiDraftDto | null;
  hasApprovedRoleImpacts: boolean;
  approvedImpactSources: Array<{
    projectRoleImpactId: string;
    milestoneId: string;
    milestoneName: string;
    sourceType: string;
    sourceName: string;
  }>;
  todayBehaviors: RoleCardBehaviorSummaryDto[];
  tomorrowBehaviors: RoleCardBehaviorSummaryDto[];
  relatedScopes: RoleCardScopeSummaryDto[];
  /** Generic "what changed" overview across all scope types (Process, Policy, Technology,
   * Organization, Department, Role, Location, Population) for this role. */
  whatChanged: RoleCardWhatChangedItemDto[];
  /** Accepted ChangeImpact statements enriching the Tomorrow narrative — "how the work changes". */
  acceptedImpactStatements: string[];
  /** Observable actions the role must adopt (same rows as tomorrowBehaviors; prefer this field). */
  expectedActions: RoleCardBehaviorSummaryDto[];
  /** Today-only behaviors that do not carry forward. */
  leftBehindBehaviors: RoleCardBehaviorSummaryDto[];
  /** Count of people who currently hold this JobRole in the tenant — scope of who is affected,
   * independent of who is actively being tracked (see assignments). */
  peopleAffectedCount: number;
  /** All of the initiative's approved Success Metrics, for the selection combo/list. */
  availableOutcomeMetrics: RoleCardOutcomeMetricOptionDto[];
  /** Success Metrics selected for this specific role — pointers (OutcomeMetricId), resolved live. */
  successMetrics: RoleCardOutcomeMetricSummaryDto[];
  assignments: RoleCardAssignmentDto[];
  createdAtUtc: string;
  updatedAtUtc: string;
}

export interface RoleCardAiDraftActionDto {
  actionStatement: string;
  expectedEvidence: string;
  relatedChangeTopics: string[];
  suggestedCapabilityIds: string[];
  suggestedEngramTitles: string[];
  learningUpdates: Array<{
    milestoneId: string;
    milestoneName: string;
    sourceType: string;
    sourceName: string;
    studioDocumentId: string | null;
    action: 'New' | 'Modified' | string;
    title: string;
    relatedChangeTopics: string[];
  }>;
  coverageStatus: 'Covered' | 'Partial' | 'Missing';
}

export interface RoleCardAiDraftDto {
  changeSummary: string;
  learningUpdates: Array<{
    milestoneId: string;
    milestoneName: string;
    sourceType: string;
    sourceName: string;
    studioDocumentId: string | null;
    action: 'New' | 'Modified' | 'Removed' | string;
    title: string;
    relatedChangeTopics: string[];
  }>;
  newLearningCount: number;
  modifiedLearningCount: number;
  removedLearningCount: number;
  today: string;
  tomorrow: string;
  expectedActions: RoleCardAiDraftActionDto[];
  missingInformation: string[];
  generatedAtUtc: string | null;
  generatedByPersonId: string | null;
  generatedByPersonName: string | null;
}

export interface SaveRoleCardRequest {
  jobRoleId: string;
  roleChangeSummary?: string | null;
  status?: 'Draft' | 'Published' | 'Retired' | null;
}

export interface SyncRoleCardsFromImpactsResponse {
  createdCount: number;
  updatedCount: number;
  roleCards: RoleCardDto[];
}

export interface AssignPersonToRoleCardRequest {
  personId: string;
  tenureStartUtc?: string | null;
}

export interface UpdateRoleCardPersonProgressRequest {
  targetBehaviorId: string;
  status: 'NotStarted' | 'InProgress' | 'Completed';
}

export async function listRoleCards(initiativeId: string): Promise<RoleCardDto[]> {
  const { data } = await apiClient.get<RoleCardDto[]>(`/enterprise-evolution/initiatives/${initiativeId}/role-cards`);
  return data;
}

export async function getRoleCard(roleCardId: string): Promise<RoleCardDto> {
  const { data } = await apiClient.get<RoleCardDto>(`/enterprise-evolution/role-cards/${roleCardId}`);
  return data;
}

export async function createRoleCard(initiativeId: string, body: SaveRoleCardRequest): Promise<RoleCardDto> {
  const { data } = await apiClient.post<RoleCardDto>(`/enterprise-evolution/initiatives/${initiativeId}/role-cards`, body);
  return data;
}

export async function syncRoleCardsFromApprovedImpacts(
  initiativeId: string,
): Promise<SyncRoleCardsFromImpactsResponse> {
  const { data } = await apiClient.post<SyncRoleCardsFromImpactsResponse>(
    `/enterprise-evolution/initiatives/${initiativeId}/role-cards/sync-from-approved-impacts`,
  );
  return data;
}

export async function generateRoleCardDraft(
  roleCardId: string,
  language: string,
): Promise<RoleCardDto> {
  try {
    const { data } = await apiClient.post<RoleCardDto>(
      `/enterprise-evolution/role-cards/${roleCardId}/draft`,
      undefined,
      { params: { language } },
    );
    return data;
  } catch (error) {
    const responseMessage = (error as { response?: { data?: { message?: string } } })
      ?.response?.data?.message;
    throw new Error(responseMessage || 'No se pudo generar el Role Card Draft.');
  }
}

export async function updateRoleCard(roleCardId: string, body: SaveRoleCardRequest): Promise<RoleCardDto> {
  const { data } = await apiClient.put<RoleCardDto>(`/enterprise-evolution/role-cards/${roleCardId}`, body);
  return data;
}

export async function deleteRoleCard(roleCardId: string): Promise<void> {
  await apiClient.delete(`/enterprise-evolution/role-cards/${roleCardId}`);
}

export async function assignPersonToRoleCard(
  roleCardId: string,
  body: AssignPersonToRoleCardRequest,
): Promise<RoleCardAssignmentDto> {
  const { data } = await apiClient.post<RoleCardAssignmentDto>(
    `/enterprise-evolution/role-cards/${roleCardId}/assignments`,
    body,
  );
  return data;
}

export async function unassignPersonFromRoleCard(assignmentId: string): Promise<void> {
  await apiClient.delete(`/enterprise-evolution/role-cards/assignments/${assignmentId}`);
}

export async function selectRoleCardOutcomeMetric(
  roleCardId: string,
  body: SelectRoleCardOutcomeMetricRequest,
): Promise<RoleCardOutcomeMetricSummaryDto> {
  const { data } = await apiClient.post<RoleCardOutcomeMetricSummaryDto>(
    `/enterprise-evolution/role-cards/${roleCardId}/outcome-metrics`,
    body,
  );
  return data;
}

export async function unselectRoleCardOutcomeMetric(roleCardOutcomeMetricId: string): Promise<void> {
  await apiClient.delete(`/enterprise-evolution/role-cards/outcome-metrics/${roleCardOutcomeMetricId}`);
}

export async function updateRoleCardPersonProgress(
  assignmentId: string,
  body: UpdateRoleCardPersonProgressRequest,
): Promise<RoleCardPersonProgressDto> {
  const { data } = await apiClient.put<RoleCardPersonProgressDto>(
    `/enterprise-evolution/role-cards/assignments/${assignmentId}/progress`,
    body,
  );
  return data;
}
