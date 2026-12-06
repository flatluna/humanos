import { apiClient } from '@/api/index';

export interface CapabilityBuildingMetricsDto {
  expectedActionCount: number;
  coveredExpectedActionCount: number;
  uncoveredExpectedActionCount: number;
  configuredCoveragePercentage: number | null;
  capabilityCount: number;
  capabilitiesWithEngram: number;
  capabilitiesWithoutEngram: number;
  roleCount: number;
  partiallyCoveredRoleCount: number;
  fullyCoveredRoleCount: number;
  uncoveredRoleCount: number;
}

export interface CapabilityRoleSummaryDto {
  jobRoleId: string;
  title: string;
}

export interface CapabilityExpectedActionSummaryDto {
  capabilityExpectedActionId: string;
  targetBehaviorId: string;
  behaviorCode: string;
  behaviorStatement: string;
  jobRoleId: string;
  jobRoleTitle: string;
  isAvailable: boolean;
}

export interface CapabilityExpectedActionOptionDto {
  targetBehaviorId: string;
  behaviorCode: string;
  behaviorStatement: string;
  jobRoleId: string;
  jobRoleTitle: string;
  isCovered: boolean;
  activeCapabilityCount: number;
}

export interface CapabilityEngramDto {
  capabilityEngramId: string;
  engramId: string;
  title: string;
  sourceCourseTitle: string;
  sourceCourseId: string;
  availableLearningExperiences: string[];
  relationshipPurpose: CapabilityEngramPurpose;
  isAvailable: boolean;
}

export interface CapabilityEngramOptionDto {
  engramId: string;
  title: string;
  sourceCourseTitle: string;
  sourceCourseId: string;
  availableLearningExperiences: string[];
  isAvailable: boolean;
}

export interface InitiativeCapabilityDto {
  initiativeCapabilityId: string;
  initiativeId: string;
  name: string;
  description: string;
  status: 'Draft' | 'Active' | 'Archived';
  roles: CapabilityRoleSummaryDto[];
  expectedActions: CapabilityExpectedActionSummaryDto[];
  engrams: CapabilityEngramDto[];
  createdAtUtc: string;
  createdByPersonId: string;
  updatedAtUtc: string;
  updatedByPersonId: string;
  archivedAtUtc: string | null;
  archivedByPersonId: string | null;
}

export interface CapabilityBuildingWorkspaceDto {
  initiativeId: string;
  metrics: CapabilityBuildingMetricsDto;
  expectedActions: CapabilityExpectedActionOptionDto[];
  engrams: CapabilityEngramOptionDto[];
  capabilities: InitiativeCapabilityDto[];
}

export type CapabilityEngramPurpose =
  | 'Builds foundational knowledge'
  | 'Develops application'
  | 'Provides practice'
  | 'Supports assessment';

export interface SaveCapabilityEngramLinkRequest {
  engramId: string;
  relationshipPurpose: CapabilityEngramPurpose;
}

export interface SaveInitiativeCapabilityRequest {
  name: string;
  description: string;
  status: 'Draft' | 'Active';
  expectedActionIds: string[];
  engrams: SaveCapabilityEngramLinkRequest[];
}

export async function getCapabilityBuildingWorkspace(
  initiativeId: string,
): Promise<CapabilityBuildingWorkspaceDto> {
  const { data } = await apiClient.get<CapabilityBuildingWorkspaceDto>(
    `/enterprise-evolution/initiatives/${initiativeId}/capability-building`,
  );
  return data;
}

export async function createInitiativeCapability(
  initiativeId: string,
  body: SaveInitiativeCapabilityRequest,
): Promise<InitiativeCapabilityDto> {
  const { data } = await apiClient.post<InitiativeCapabilityDto>(
    `/enterprise-evolution/initiatives/${initiativeId}/capabilities`,
    body,
  );
  return data;
}

export async function updateInitiativeCapability(
  capabilityId: string,
  body: SaveInitiativeCapabilityRequest,
): Promise<InitiativeCapabilityDto> {
  const { data } = await apiClient.put<InitiativeCapabilityDto>(
    `/enterprise-evolution/capabilities/${capabilityId}`,
    body,
  );
  return data;
}

export async function archiveInitiativeCapability(capabilityId: string): Promise<InitiativeCapabilityDto> {
  const { data } = await apiClient.post<InitiativeCapabilityDto>(
    `/enterprise-evolution/capabilities/${capabilityId}/archive`,
  );
  return data;
}

export async function restoreInitiativeCapability(capabilityId: string): Promise<InitiativeCapabilityDto> {
  const { data } = await apiClient.post<InitiativeCapabilityDto>(
    `/enterprise-evolution/capabilities/${capabilityId}/restore`,
  );
  return data;
}
