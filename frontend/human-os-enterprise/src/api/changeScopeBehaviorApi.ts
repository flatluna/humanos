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
  informationConfidenceTypeId: number;
  informationConfidenceCode: string;
  contributorRoleTypeId: number | null;
  contributorRoleTypeCode: string | null;
  createdAtUtc: string;
  updatedAtUtc: string;
}

export interface SaveChangeScopeRequest {
  scopeTypeId: number;
  referenceId?: string | null;
  inclusionTypeId?: number | null;
  changeTypeId?: number | null;
  scopeStatement: string;
  informationConfidenceTypeId?: number | null;
  contributorRoleTypeId?: number | null;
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
  confidenceLevel: string;
  reasoningStatement: string;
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
  expectedOutput: string | null;
  standardStatement: string | null;
  antiBehaviorStatement: string | null;
  evidenceRule: string;
  requiredProficiencyLevel: number | null;
  contributorRoleTypeId: number | null;
  contributorRoleTypeCode: string | null;
  createdAtUtc: string;
  updatedAtUtc: string;
}

export interface SaveTargetBehaviorRequest {
  behaviorCode: string;
  actorRoleId?: string | null;
  relatedImpactId?: string | null;
  triggerStatement: string;
  behaviorStatement: string;
  expectedOutput?: string | null;
  standardStatement?: string | null;
  antiBehaviorStatement?: string | null;
  evidenceRule: string;
  requiredProficiencyLevel?: number | null;
  contributorRoleTypeId?: number | null;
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

// ── Orchestrator assist proposal shape (reuses /orchestrator/assist) ───

export interface ProposedChangeScopeDto {
  scopeCode: string;
  scopeTypeCode: string;
  inclusionTypeCode: string;
  scopeStatement: string;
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
