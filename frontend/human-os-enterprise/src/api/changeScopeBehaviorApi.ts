import { apiClient } from '@/api/index';

// ── Change Scope (cm.ChangeScope) ──────────────────────────────────────

export interface ChangeScopeDto {
  changeScopeId: string;
  tenantId: string;
  narrativeVersionId: string;
  scopeTypeId: number;
  scopeTypeCode: string;
  referenceId: string | null;
  inclusionTypeId: number;
  inclusionTypeCode: string;
  changeTypeId: number | null;
  changeTypeCode: string | null;
  scopeStatement: string;
  /** Human-authored "as-is" statement for this Process/Policy scope element (null
   * for other scope types). Always human-authored, never AI-suggested. The
   * "future state" is the existing `scopeStatement` field. */
  currentStateStatement: string | null;
  informationConfidenceTypeId: number;
  informationConfidenceCode: string;
  contributorRoleTypeId: number | null;
  contributorRoleTypeCode: string | null;
  /** Optional traceability link to the ChangeItem (Process/Application/Tool/
   * Job role/etc.) this scope row stems from. Null when not yet attributed. */
  changeItemId: string | null;
  createdAtUtc: string;
  updatedAtUtc: string;
}

export interface SaveChangeScopeRequest {
  scopeTypeId: number;
  referenceId?: string | null;
  inclusionTypeId?: number | null;
  changeTypeId?: number | null;
  scopeStatement: string;
  currentStateStatement?: string | null;
  informationConfidenceTypeId?: number | null;
  contributorRoleTypeId?: number | null;
  /** Optional traceability link to the ChangeItem this row stems from. */
  changeItemId?: string | null;
}

export async function listChangeScopes(initiativeId: string): Promise<ChangeScopeDto[]> {
  const { data } = await apiClient.get<ChangeScopeDto[]>(`/enterprise-evolution/initiatives/${initiativeId}/scope`);
  return data;
}

export async function createChangeScope(initiativeId: string, body: SaveChangeScopeRequest): Promise<ChangeScopeDto> {
  const { data } = await apiClient.post<ChangeScopeDto>(`/enterprise-evolution/initiatives/${initiativeId}/scope`, body);
  return data;
}

export async function updateChangeScope(changeScopeId: string, body: SaveChangeScopeRequest): Promise<ChangeScopeDto> {
  const { data } = await apiClient.put<ChangeScopeDto>(`/enterprise-evolution/scope/${changeScopeId}`, body);
  return data;
}

export async function deleteChangeScope(changeScopeId: string): Promise<void> {
  await apiClient.delete(`/enterprise-evolution/scope/${changeScopeId}`);
}

// ── Change Item (cm.ChangeItem) ──────────────────────────────────────────
// One discrete change originated by the narrative (Process/Application/Tool/
// Job role/Mindset/Reporting/Performance review/Compensation/Location) — the
// traceability anchor Scope rows can optionally link back to.

export type ChangeItemTypeCode =
  | 'PROCESS'
  | 'APPLICATION'
  | 'TOOL'
  | 'JOB_ROLE'
  | 'BEHAVIOR'
  | 'MINDSET'
  | 'REPORTING'
  | 'PERFORMANCE_REVIEW'
  | 'COMPENSATION'
  | 'LOCATION';

export type ChangeItemStatusCode = 'DRAFT' | 'CONFIRMED' | 'REJECTED';

export interface ChangeItemDto {
  changeItemId: string;
  tenantId: string;
  narrativeVersionId: string;
  changeTypeCode: ChangeItemTypeCode;
  title: string;
  reasonStatement: string;
  statusCode: ChangeItemStatusCode;
  createdAtUtc: string;
  updatedAtUtc: string;
}

export interface SaveChangeItemRequest {
  changeTypeCode: ChangeItemTypeCode;
  title: string;
  reasonStatement: string;
  statusCode?: ChangeItemStatusCode | null;
}

export interface ProposedChangeItemDto {
  changeCode: string;
  changeTypeCode: ChangeItemTypeCode;
  title: string;
  reasonStatement: string;
  matchedReferenceId: string | null;
  matchedTitle: string | null;
  matchedModuleName: string | null;
  departmentName: string | null;
  causedByChangeCode: string | null;
}

export interface ChangeDiscoveryProposalDto {
  changes: ProposedChangeItemDto[];
}

export async function listChangeItems(initiativeId: string): Promise<ChangeItemDto[]> {
  const { data } = await apiClient.get<ChangeItemDto[]>(`/enterprise-evolution/initiatives/${initiativeId}/change-items`);
  return data;
}

export async function createChangeItem(initiativeId: string, body: SaveChangeItemRequest): Promise<ChangeItemDto> {
  const { data } = await apiClient.post<ChangeItemDto>(`/enterprise-evolution/initiatives/${initiativeId}/change-items`, body);
  return data;
}

export async function updateChangeItem(changeItemId: string, body: SaveChangeItemRequest): Promise<ChangeItemDto> {
  const { data } = await apiClient.put<ChangeItemDto>(`/enterprise-evolution/change-items/${changeItemId}`, body);
  return data;
}

export async function setChangeItemStatus(changeItemId: string, statusCode: ChangeItemStatusCode): Promise<ChangeItemDto> {
  const { data } = await apiClient.put<ChangeItemDto>(`/enterprise-evolution/change-items/${changeItemId}/status`, { statusCode });
  return data;
}

export async function deleteChangeItem(changeItemId: string): Promise<void> {
  await apiClient.delete(`/enterprise-evolution/change-items/${changeItemId}`);
}

export async function discoverChangeItems(initiativeId: string, language: string): Promise<ChangeDiscoveryProposalDto> {
  const { data } = await apiClient.post<ChangeDiscoveryProposalDto>(
    `/enterprise-evolution/initiatives/${initiativeId}/change-items/discover`,
    {},
    { params: { language } },
  );
  return data;
}

// ── Change Impact (cm.ChangeImpact) ─────────────────────────────────────

export interface ChangeImpactDto {
  changeImpactId: string;
  tenantId: string;
  narrativeVersionId: string;
  changeScopeId: string;
  impactTypeId: number;
  impactTypeCode: string;
  impactStatement: string;
  sourceNarrativeElement: string | null;
  contributorRoleTypeId: number | null;
  contributorRoleTypeCode: string | null;
  confidenceLevel: string | null;
  reasoningStatement: string | null;
  createdAtUtc: string;
  updatedAtUtc: string;
}

export interface SaveChangeImpactRequest {
  changeScopeId: string;
  impactTypeId: number;
  impactStatement: string;
  sourceNarrativeElement?: string | null;
  contributorRoleTypeId?: number | null;
  confidenceLevel?: string | null;
  reasoningStatement?: string | null;
}

export async function listChangeImpacts(initiativeId: string): Promise<ChangeImpactDto[]> {
  const { data } = await apiClient.get<ChangeImpactDto[]>(`/enterprise-evolution/initiatives/${initiativeId}/impact`);
  return data;
}

export async function createChangeImpact(initiativeId: string, body: SaveChangeImpactRequest): Promise<ChangeImpactDto> {
  const { data } = await apiClient.post<ChangeImpactDto>(`/enterprise-evolution/initiatives/${initiativeId}/impact`, body);
  return data;
}

export async function updateChangeImpact(changeImpactId: string, body: SaveChangeImpactRequest): Promise<ChangeImpactDto> {
  const { data } = await apiClient.put<ChangeImpactDto>(`/enterprise-evolution/impact/${changeImpactId}`, body);
  return data;
}

export async function deleteChangeImpact(changeImpactId: string): Promise<void> {
  await apiClient.delete(`/enterprise-evolution/impact/${changeImpactId}`);
}

// ── Per-scope "Analyze Impact with AI" (candidate impacts, not persisted) ──

export interface ScopeImpactCandidateDto {
  impactTypeCode: string;
  impactStatement: string;
  confidenceLevel: string | null;
  reasoningStatement: string;
  validationStatus: string | null;
  validationQuestion: string | null;
  sourceNarrativeElement: string | null;
}

export interface AnalyzeScopeImpactResponseDto {
  changeScopeId: string;
  candidates: ScopeImpactCandidateDto[];
}

export async function analyzeScopeImpact(changeScopeId: string, language: string): Promise<AnalyzeScopeImpactResponseDto> {
  const { data } = await apiClient.post<AnalyzeScopeImpactResponseDto>(
    `/enterprise-evolution/scope/${changeScopeId}/analyze-impact?language=${encodeURIComponent(language)}`,
  );
  return data;
}

// ── Target Behavior (cm.TargetBehavior) ────────────────────────────────

export interface TargetBehaviorDto {
  targetBehaviorId: string;
  tenantId: string;
  narrativeVersionId: string;
  behaviorCode: string;
  actorRoleId: string | null;
  actorRoleName: string | null;
  relatedImpactId: string | null;
  relatedImpactStatement: string | null;
  triggerStatement: string;
  behaviorStatement: string;
  /** How the actor performs this today, before the change. Only meaningful when occurrence is Tomorrow or Both. */
  currentStateStatement: string | null;
  expectedOutput: string | null;
  standardStatement: string | null;
  antiBehaviorStatement: string | null;
  evidenceRule: string;
  requiredProficiencyLevel: number | null;
  contributorRoleTypeId: number | null;
  contributorRoleTypeCode: string | null;
  /** Today, Tomorrow, or Both. */
  occurrence: 'Today' | 'Tomorrow' | 'Both' | null;
  soundsLike: string | null;
  /** Evolve, Redeploy, or Emerge. Only meaningful when occurrence is Tomorrow or Both. */
  transitionType: 'Evolve' | 'Redeploy' | 'Emerge' | null;
  /** True when a Today-only behavior does not carry forward. */
  isLeftBehind: boolean;
  /** Discriminates which of the 7 Role Card dimensions this row captures
   * (DAY_TO_DAY, BEHAVIOR, MINDSET, REPORTING, PERFORMANCE_REVIEW,
   * COMPENSATION, LOCATION). Null for legacy/general rows predating the
   * Scope + Metrics dimension checklist. */
  dimensionTypeCode?: string | null;
  releaseMilestoneId: string | null;
  releaseMilestoneName: string | null;
  relatedOutcomeMetricId: string | null;
  relatedOutcomeMetricName: string | null;
  /** Studio Engram section that teaches/builds this behavior. */
  relatedEngramSectionId: string | null;
  relatedEngramSectionTitle: string | null;
  createdAtUtc: string;
  updatedAtUtc: string;
}

export interface SaveTargetBehaviorRequest {
  behaviorCode: string;
  actorRoleId?: string | null;
  relatedImpactId?: string | null;
  triggerStatement: string;
  behaviorStatement: string;
  /** How the actor performs this today, before the change. Only meaningful when occurrence is Tomorrow or Both. */
  currentStateStatement?: string | null;
  expectedOutput?: string | null;
  standardStatement?: string | null;
  antiBehaviorStatement?: string | null;
  evidenceRule: string;
  requiredProficiencyLevel?: number | null;
  contributorRoleTypeId?: number | null;
  occurrence?: 'Today' | 'Tomorrow' | 'Both' | null;
  soundsLike?: string | null;
  transitionType?: 'Evolve' | 'Redeploy' | 'Emerge' | null;
  isLeftBehind?: boolean;
  /** Discriminates which of the 7 Role Card dimensions this row captures. */
  dimensionTypeCode?: string | null;
  releaseMilestoneId?: string | null;
  relatedOutcomeMetricId?: string | null;
  relatedEngramSectionId?: string | null;
}

export async function listTargetBehaviors(initiativeId: string): Promise<TargetBehaviorDto[]> {
  const { data } = await apiClient.get<TargetBehaviorDto[]>(`/enterprise-evolution/initiatives/${initiativeId}/behavior`);
  return data;
}

export async function createTargetBehavior(initiativeId: string, body: SaveTargetBehaviorRequest): Promise<TargetBehaviorDto> {
  const { data } = await apiClient.post<TargetBehaviorDto>(`/enterprise-evolution/initiatives/${initiativeId}/behavior`, body);
  return data;
}

export async function updateTargetBehavior(targetBehaviorId: string, body: SaveTargetBehaviorRequest): Promise<TargetBehaviorDto> {
  const { data } = await apiClient.put<TargetBehaviorDto>(`/enterprise-evolution/behavior/${targetBehaviorId}`, body);
  return data;
}

export async function deleteTargetBehavior(targetBehaviorId: string): Promise<void> {
  await apiClient.delete(`/enterprise-evolution/behavior/${targetBehaviorId}`);
}

// ── Success Metrics (cm.OutcomeMetric) ──────────────────────────────────

export type OutcomeMetricCategoryCode = 'BUSINESS' | 'ADOPTION';
export type OutcomeMetricAdoptionDimensionCode = 'SPEED' | 'UTILIZATION' | 'PROFICIENCY';
export type OutcomeMetricDirectionCode = 'INCREASE' | 'DECREASE' | 'MAINTAIN' | 'RANGE';
export type OutcomeMetricFrequencyCode = 'DAILY' | 'WEEKLY' | 'MONTHLY' | 'QUARTERLY' | 'MILESTONE';
export type OutcomeMetricApprovalStatusCode = 'DRAFT' | 'APPROVED';

export interface OutcomeMetricDto {
  outcomeMetricId: string;
  narrativeVersionId: string;
  outcomeCode: string;
  categoryCode: OutcomeMetricCategoryCode;
  outcomeStatement: string;
  metricName: string;
  formula: string;
  unitOfMeasure: string;
  directionCode: OutcomeMetricDirectionCode;
  baselineStatusTypeId: number;
  baselineStatusTypeCode: string;
  baselineNumericValue: number | null;
  baselineTextValue: string | null;
  targetTextValue: string | null;
  targetNumericValue: number | null;
  frequencyCode: OutcomeMetricFrequencyCode;
  measurementTiming: string | null;
  populationDescription: string | null;
  adoptionDimensionCode: OutcomeMetricAdoptionDimensionCode | null;
  sourceSystemTypeId: number;
  sourceRecordKey: string | null;
  dataOwnerPersonId: string;
  metricOwnerPersonId: string | null;
  validationOwnerPersonId: string | null;
  isGuardrail: boolean;
  guardrailMinValue: string | null;
  guardrailMaxValue: string | null;
  informationConfidenceTypeId: number;
  informationConfidenceTypeCode: string;
  approvalStatusCode: OutcomeMetricApprovalStatusCode;
  /** The ChangeImpact this metric measures the success of. Null for business-wide metrics. */
  relatedChangeImpactId: string | null;
  relatedChangeScopeId: string | null;
  /** Resolved live — the organizational effect this metric evidences. Null when not linked. */
  relatedImpactStatement: string | null;
  /** Resolved live from the linked impact's parent Change Scope — the process/policy/etc. that changed. */
  relatedScopeStatement: string | null;
  createdAtUtc: string;
  updatedAtUtc: string;
}

export interface SaveOutcomeMetricRequest {
  categoryCode: OutcomeMetricCategoryCode;
  outcomeStatement: string;
  metricName: string;
  formula: string;
  unitOfMeasure: string;
  directionCode: OutcomeMetricDirectionCode;
  baselineStatusTypeId: number;
  baselineNumericValue?: number | null;
  baselineTextValue?: string | null;
  targetTextValue?: string | null;
  targetNumericValue?: number | null;
  frequencyCode: OutcomeMetricFrequencyCode;
  measurementTiming?: string | null;
  populationDescription?: string | null;
  adoptionDimensionCode?: OutcomeMetricAdoptionDimensionCode | null;
  sourceSystemTypeId?: number | null;
  sourceRecordKey?: string | null;
  dataOwnerPersonId: string;
  metricOwnerPersonId?: string | null;
  validationOwnerPersonId?: string | null;
  isGuardrail: boolean;
  guardrailMinValue?: string | null;
  guardrailMaxValue?: string | null;
  informationConfidenceTypeId?: number | null;
  approvalStatusCode?: OutcomeMetricApprovalStatusCode | null;
  /** The ChangeImpact this metric measures the success of. Null for business-wide metrics. */
  relatedChangeImpactId?: string | null;
}

export async function listOutcomeMetrics(initiativeId: string): Promise<OutcomeMetricDto[]> {
  const { data } = await apiClient.get<OutcomeMetricDto[]>(`/enterprise-evolution/initiatives/${initiativeId}/metrics`);
  return data;
}

export async function createOutcomeMetric(initiativeId: string, body: SaveOutcomeMetricRequest): Promise<OutcomeMetricDto> {
  const { data } = await apiClient.post<OutcomeMetricDto>(`/enterprise-evolution/initiatives/${initiativeId}/metrics`, body);
  return data;
}

export async function updateOutcomeMetric(outcomeMetricId: string, body: SaveOutcomeMetricRequest): Promise<OutcomeMetricDto> {
  const { data } = await apiClient.put<OutcomeMetricDto>(`/enterprise-evolution/metrics/${outcomeMetricId}`, body);
  return data;
}

export async function deleteOutcomeMetric(outcomeMetricId: string): Promise<void> {
  await apiClient.delete(`/enterprise-evolution/metrics/${outcomeMetricId}`);
}

// ── Per-role "Ask Behavior Agent" (candidate behaviors, not persisted) ──

export interface TargetBehaviorCandidateDto {
  behaviorStatement: string;
  /** How the actor performs this today, before the change, if the agent could infer it. */
  currentStateStatement?: string | null;
  relatedImpactId: string | null;
  relatedImpactStatement: string | null;
  reasoningStatement: string;
}

export interface AnalyzeRoleBehaviorResponseDto {
  changeScopeId: string;
  candidates: TargetBehaviorCandidateDto[];
}

export async function analyzeRoleBehavior(changeScopeId: string, language: string): Promise<AnalyzeRoleBehaviorResponseDto> {
  const { data } = await apiClient.post<AnalyzeRoleBehaviorResponseDto>(
    `/enterprise-evolution/scope/${changeScopeId}/analyze-behavior?language=${encodeURIComponent(language)}`,
  );
  return data;
}

// ── "Ask Insights Agent" (candidate success metrics, not persisted) ───

export interface OutcomeMetricCandidateDto {
  categoryCode: OutcomeMetricCategoryCode;
  outcomeStatement: string;
  metricName: string;
  formula: string;
  unitOfMeasure: string;
  directionCode: OutcomeMetricDirectionCode;
  frequencyCode: OutcomeMetricFrequencyCode;
  measurementTiming: string | null;
  populationDescription: string | null;
  suggestedDataSource: string | null;
  adoptionDimensionCode: OutcomeMetricAdoptionDimensionCode | null;
  isGuardrail: boolean;
  reasoningStatement: string;
  /** The ChangeImpact this candidate measures the success of, when the agent could ground it in one. */
  sourceChangeImpactId: string | null;
}

export interface AnalyzeSuccessMetricsResponseDto {
  initiativeId: string;
  candidates: OutcomeMetricCandidateDto[];
}

export async function analyzeSuccessMetrics(
  initiativeId: string,
  language: string,
  changeScopeId?: string,
): Promise<AnalyzeSuccessMetricsResponseDto> {
  const { data } = await apiClient.post<AnalyzeSuccessMetricsResponseDto>(
    `/enterprise-evolution/initiatives/${initiativeId}/analyze-metrics?language=${encodeURIComponent(language)}`,
    null,
    {
      params: changeScopeId ? { changeScopeId } : undefined,
    },
  );
  return data;
}

// ── Orchestrator assist proposal shape (reuses /orchestrator/assist) ───

export interface ProposedChangeScopeDto {
  scopeCode: string;
  scopeTypeCode: string;
  inclusionTypeCode: string;
  scopeStatement: string;
  /** Set by the agent when scopeStatement matches a real, already-governed
   * Business Process/Policy/Technology Application record exactly. */
  matchedReferenceId?: string | null;
  matchedTitle?: string | null;
}

export interface ProposedChangeImpactDto {
  impactCode: string;
  scopeCode: string;
  impactTypeCode: string;
  impactStatement: string;
  sourceNarrativeElement: string;
}

export interface ProposedTargetBehaviorDto {
  behaviorCode: string;
  relatedImpactCode: string;
  triggerStatement: string;
  behaviorStatement: string;
  expectedOutput: string;
  evidenceRule: string;
}

export interface ProcessRoleImpactProposalDto {
  scopeElements: ProposedChangeScopeDto[];
  impactElements: ProposedChangeImpactDto[];
  targetBehaviors: ProposedTargetBehaviorDto[];
}

export interface ScopeCascadeProposalDto {
  processes: ProcessPolicyCandidateProposalDto['candidates'];
  applications: TechnologyCandidateProposalDto['candidates'];
  departments: DepartmentCandidateProposalDto['candidates'];
  roles: RoleCandidateProposalDto['candidates'];
}

/** Narrower proposal returned by the "scope-processes" assist step — only
 * existing Business Process/Policy records the agent believes are candidates
 * to change, each with a reason. Used by the Processes & Policies sub-tab. */
export interface ProcessPolicyCandidateDto {
  referenceId: string;
  title: string;
  typeCode: 'BusinessProcess' | 'Policy';
  reasonStatement: string;
  /** Why this specific process/policy is affected (the business driver/BEFORE state). */
  whyItChanges?: string;
  /** What the process/policy actually becomes (the concrete new/AFTER state). */
  whatChanges?: string;
}

export interface ProcessPolicyCandidateProposalDto {
  candidates: ProcessPolicyCandidateDto[];
}

/** "Ask Technology/Applications Agent" (Applications sub-tab) result — only
 * existing Technology Application records the agent believes are candidates
 * to be affected, each with a reason. */
export interface TechnologyCandidateDto {
  referenceId: string;
  title: string;
  reasonStatement: string;
  /** Exact name of the specific registered module affected (from that
   * application's Modules list), or null when the application has no
   * registered modules yet. */
  moduleName: string | null;
  assessmentStatusCode?: 'ConfirmedChange' | 'ReviewRequired';
}

export interface TechnologyCandidateProposalDto {
  candidates: TechnologyCandidateDto[];
}

/** "Ask Departments Agent" (Departments sub-tab) result — only existing
 * Department records the agent believes are likely affected, each with a
 * reason, grounded in the Processes/Applications already in scope. */
export interface DepartmentCandidateDto {
  referenceId: string;
  title: string;
  reasonStatement: string;
  departmentRelationshipTypeCode?: string;
}

export interface DepartmentCandidateProposalDto {
  candidates: DepartmentCandidateDto[];
}

/** "Ask Roles Agent" (Roles affected sub-tab) result — only existing Job
 * Role records the agent believes are likely affected, each with a reason,
 * grounded in the Processes/Applications/Departments already in scope. */
export interface RoleCandidateDto {
  referenceId: string;
  title: string;
  reasonStatement: string;
  roleRelationshipTypeCode?: string;
}

export interface RoleCandidateProposalDto {
  candidates: RoleCandidateDto[];
}

// ── Adoption Plan (cm.AdoptionPlan) — MVP wizard Step 5 ─────────────────

export type AdoptionPlanSupportTypeCode =
  | 'role_specific_guidance'
  | 'manager_explanation'
  | 'practice_or_simulation'
  | 'job_aid'
  | 'process_walkthrough'
  | 'system_guidance'
  | 'manager_checkpoint'
  | 'peer_or_buddy_support'
  | 'no_additional_support_required'
  | 'to_be_determined';

export type AdoptionPlanResponseOwnerRoleCode =
  | 'manager'
  | 'process_owner'
  | 'change_lead'
  | 'department_leader'
  | 'application_owner'
  | 'learning_owner'
  | 'executive_sponsor'
  | 'sponsor_coalition';

export type AdoptionPlanReadinessStatusCode = 'ready' | 'needs_attention' | 'incomplete';

/** One row per accepted Target Behavior — AdoptionPlanId is null until the
 * plan has been saved for the first time (placeholder/incomplete card). */
export interface AdoptionPlanDto {
  adoptionPlanId: string | null;
  narrativeVersionId: string;
  targetBehaviorId: string;
  targetBehaviorStatement: string;
  targetBehaviorActorRoleName: string | null;
  targetBehaviorRelatedImpactStatement: string | null;
  adoptionMetricId: string | null;
  adoptionMetricName: string | null;
  adoptionMetricSourceRecordKey: string | null;
  supportTypeCode: AdoptionPlanSupportTypeCode;
  supportSummary: string | null;
  responseOwnerPersonId: string | null;
  responseOwnerPersonName: string | null;
  responseOwnerRoleCode: AdoptionPlanResponseOwnerRoleCode | null;
  readinessStatusCode: AdoptionPlanReadinessStatusCode;
  notes: string | null;
  plannedCapabilitySignal: string | null;
  plannedMotivationSignal: string | null;
  plannedBarrierSource: string | null;
  createdAtUtc: string | null;
  updatedAtUtc: string | null;
}

export interface AdoptionPlanListDto {
  totalCount: number;
  readyCount: number;
  needsAttentionCount: number;
  incompleteCount: number;
  rows: AdoptionPlanDto[];
}

export interface SaveAdoptionPlanRequest {
  adoptionMetricId?: string | null;
  supportTypeCode: AdoptionPlanSupportTypeCode;
  supportSummary?: string | null;
  responseOwnerPersonId?: string | null;
  responseOwnerRoleCode?: AdoptionPlanResponseOwnerRoleCode | null;
  readinessStatusCode: AdoptionPlanReadinessStatusCode;
  notes?: string | null;
  plannedCapabilitySignal?: string | null;
  plannedMotivationSignal?: string | null;
  plannedBarrierSource?: string | null;
}

export async function listAdoptionPlans(initiativeId: string): Promise<AdoptionPlanListDto> {
  const { data } = await apiClient.get<AdoptionPlanListDto>(`/enterprise-evolution/initiatives/${initiativeId}/adoption-plan`);
  return data;
}

export async function saveAdoptionPlan(
  initiativeId: string,
  targetBehaviorId: string,
  body: SaveAdoptionPlanRequest,
): Promise<AdoptionPlanDto> {
  const { data } = await apiClient.put<AdoptionPlanDto>(
    `/enterprise-evolution/initiatives/${initiativeId}/adoption-plan/behavior/${targetBehaviorId}`,
    body,
  );
  return data;
}

// ── Measurement & Evidence Plan (cm.MetricEvidencePlan) — MVP wizard Step 5 ──
// Organized by OutcomeMetric (Business Success, Adoption, or Guardrail), not by
// Target Behavior. Confirms collection method, expected evidence, and measurement
// readiness for metrics already defined in Step 4 — no actual evidence/results here.

export type MetricEvidencePlanCollectionMethodCode =
  | 'system_report'
  | 'dashboard_export'
  | 'manual_survey'
  | 'manager_observation'
  | 'interview'
  | 'other'
  | 'to_be_determined';

export type MetricEvidencePlanReadinessStatusCode =
  | 'ready'
  | 'needs_setup'
  | 'needs_validation'
  | 'manual_collection_required'
  | 'source_not_identified'
  | 'not_measurable_yet';

/** One row per non-deleted Outcome Metric — MetricEvidencePlanId is null until the
 * plan has been saved for the first time (placeholder/needs-setup card). */
export interface MetricEvidencePlanDto {
  metricEvidencePlanId: string | null;
  narrativeVersionId: string;
  outcomeMetricId: string;
  outcomeName: string;
  metricName: string;
  categoryCode: OutcomeMetricCategoryCode;
  isGuardrail: boolean;
  unitOfMeasure: string;
  targetNumericValue: number | null;
  targetTextValue: string | null;
  measurementTiming: string | null;
  populationDescription: string | null;
  sourceSystemName: string | null;
  sourceRecordKey: string | null;
  metricOwnerPersonId: string | null;
  metricOwnerPersonName: string | null;
  linkedTargetBehaviorStatements: string[];
  collectionMethodCode: MetricEvidencePlanCollectionMethodCode;
  collectionMethodNotes: string | null;
  expectedEvidence: string | null;
  readinessStatusCode: MetricEvidencePlanReadinessStatusCode;
  readinessNotes: string | null;
  createdAtUtc: string | null;
  updatedAtUtc: string | null;
}

export interface MetricEvidencePlanListDto {
  totalCount: number;
  readyCount: number;
  needsSetupOrValidationCount: number;
  withoutSourceCount: number;
  rows: MetricEvidencePlanDto[];
}

export interface SaveMetricEvidencePlanRequest {
  collectionMethodCode: MetricEvidencePlanCollectionMethodCode;
  collectionMethodNotes?: string | null;
  expectedEvidence?: string | null;
  readinessStatusCode: MetricEvidencePlanReadinessStatusCode;
  readinessNotes?: string | null;
}

export async function listMetricEvidencePlans(initiativeId: string): Promise<MetricEvidencePlanListDto> {
  const { data } = await apiClient.get<MetricEvidencePlanListDto>(`/enterprise-evolution/initiatives/${initiativeId}/metric-evidence-plan`);
  return data;
}

export async function saveMetricEvidencePlan(
  initiativeId: string,
  outcomeMetricId: string,
  body: SaveMetricEvidencePlanRequest,
): Promise<MetricEvidencePlanDto> {
  const { data } = await apiClient.put<MetricEvidencePlanDto>(
    `/enterprise-evolution/initiatives/${initiativeId}/metric-evidence-plan/metric/${outcomeMetricId}`,
    body,
  );
  return data;
}

// ── "Ask Assessment & Evidence Agent" (candidate evidence plans, not persisted) ───

export interface MetricEvidencePlanCandidateDto {
  outcomeMetricId: string;
  collectionMethodCode: MetricEvidencePlanCollectionMethodCode;
  collectionMethodNotes: string | null;
  expectedEvidence: string | null;
  readinessStatusCode: MetricEvidencePlanReadinessStatusCode;
  readinessNotes: string | null;
  reasoningStatement: string;
}

export interface AnalyzeMetricEvidencePlanResponseDto {
  initiativeId: string;
  candidates: MetricEvidencePlanCandidateDto[];
}

export async function analyzeMetricEvidencePlan(initiativeId: string, language: string): Promise<AnalyzeMetricEvidencePlanResponseDto> {
  const { data } = await apiClient.post<AnalyzeMetricEvidencePlanResponseDto>(
    `/enterprise-evolution/initiatives/${initiativeId}/analyze-metric-evidence-plan?language=${encodeURIComponent(language)}`,
  );
  return data;
}

// ── Review & Decision (cm.ChangeDecision / cm.ChangeDecisionItem) ─────

export type ReviewReadinessCode = 'READY_FOR_DECISION' | 'READY_WITH_CONDITIONS' | 'NOT_READY_FOR_DECISION';
export type ReviewGapSeverity = 'BLOCKING' | 'CONDITION' | 'ADVISORY';
export type DecisionTypeCode = 'APPROVE' | 'CONDITIONALLY_APPROVE' | 'RETURN_FOR_CHANGES' | 'REJECT';
export type DecisionResolutionRequirementCode =
  | 'BEFORE_ACTIVATION'
  | 'BEFORE_MEASUREMENT'
  | 'BY_DATE'
  | 'BEFORE_NEXT_REVIEW';

export interface ReviewStepSummaryDto {
  statusCode: 'COMPLETE' | 'INCOMPLETE' | 'MISSING';
  details: string[];
}

export interface ReviewDecisionGapDto {
  severity: ReviewGapSeverity;
  title: string;
  explanation: string;
  sourceStepCode: 'change' | 'narrative' | 'scope' | 'metrics' | 'evidence';
  suggestedResolution: string;
  verificationSource: string | null;
  collectionMethod: string | null;
}

export interface ReviewDecisionReviewerDto {
  personId: string;
  displayName: string;
  role: string;
}

export interface ChangeDecisionItemDto {
  changeDecisionItemId?: string;
  itemTypeCode: 'CONDITION' | 'REQUESTED_CHANGE';
  description: string;
  sourceStepCode: string | null;
  assignedOwnerPersonId: string | null;
  assignedOwnerDisplayName: string | null;
  dueAtUtc: string | null;
  resolutionRequirementCode: DecisionResolutionRequirementCode | null;
  statusCode: 'OPEN' | 'RESOLVED' | 'WAIVED' | 'CANCELED';
}

export interface ChangeDecisionDto {
  changeDecisionId: string;
  narrativeVersionId: string;
  narrativeVersionNumber: number;
  decisionTypeCode: DecisionTypeCode | '';
  decisionTypeName: string;
  readinessStatusAtDecisionCode: ReviewReadinessCode | null;
  decisionOwnerPersonId: string | null;
  decisionOwnerDisplayName: string;
  decisionAtUtc: string;
  decisionReason: string;
  resubmissionAllowed: boolean | null;
  isDraft: boolean;
  items: ChangeDecisionItemDto[];
}

export interface ReviewDecisionSummaryDto {
  initiativeId: string;
  narrativeVersionId: string | null;
  narrativeVersionNumber: number;
  initiativeName: string;
  readinessCode: ReviewReadinessCode;
  readinessExplanation: string;
  change: ReviewStepSummaryDto;
  narrative: ReviewStepSummaryDto;
  scopeAndBehavior: ReviewStepSummaryDto;
  successMetrics: ReviewStepSummaryDto;
  measurementPlan: ReviewStepSummaryDto;
  metrics: {
    total: number;
    business: number;
    adoption: number;
    guardrail: number;
    ready: number;
    needsValidation: number;
    needsSetup: number;
    missingPlans: number;
  };
  gaps: ReviewDecisionGapDto[];
  authorizedReviewers: ReviewDecisionReviewerDto[];
  decisions: ChangeDecisionDto[];
  draft: ChangeDecisionDto | null;
  approvedVersionChanged: boolean;
}

export interface SaveChangeDecisionItemRequest {
  description: string;
  sourceStepCode?: string | null;
  assignedOwnerPersonId?: string | null;
  dueAtUtc?: string | null;
  resolutionRequirementCode?: DecisionResolutionRequirementCode | null;
}

export interface SaveChangeDecisionRequest {
  decisionTypeCode?: DecisionTypeCode | null;
  decisionOwnerPersonId?: string | null;
  notes?: string | null;
  resubmissionAllowed?: boolean | null;
  items: SaveChangeDecisionItemRequest[];
  isDraft: boolean;
}

export async function getChangeDecisionReview(initiativeId: string): Promise<ReviewDecisionSummaryDto> {
  const { data } = await apiClient.get<ReviewDecisionSummaryDto>(
    `/enterprise-evolution/initiatives/${initiativeId}/decision-review`,
  );
  return data;
}

export async function saveChangeDecision(
  initiativeId: string,
  body: SaveChangeDecisionRequest,
): Promise<ChangeDecisionDto> {
  const { data } = await apiClient.post<ChangeDecisionDto>(
    `/enterprise-evolution/initiatives/${initiativeId}/decision`,
    body,
  );
  return data;
}

export async function downloadEnterpriseEvolutionJourneyPdf(initiativeId: string): Promise<void> {
  const { data, headers } = await apiClient.get<Blob>(
    `/enterprise-evolution/initiatives/${initiativeId}/journey-pdf`,
    { responseType: 'blob' },
  );
  const disposition = headers['content-disposition'] as string | undefined;
  const match = disposition?.match(/filename="?([^"]+)"?/i);
  const fileName = match?.[1] ?? `enterprise-evolution-${initiativeId.slice(0, 8)}.pdf`;
  const url = URL.createObjectURL(data);
  const anchor = document.createElement('a');
  anchor.href = url;
  anchor.download = fileName;
  document.body.appendChild(anchor);
  anchor.click();
  anchor.remove();
  window.setTimeout(() => URL.revokeObjectURL(url), 10_000);
}
