import { apiClient } from '@/api/index';

export interface TransformationInitiativeDto {
  initiativeId: string;
  tenantId: string;
  initiativeNumber: string;
  initiativeName: string;
  summary: string | null;
  statusTypeId: number;
  statusCode: string;
  statusName: string;
  lifecycleStageTypeId: number;
  lifecycleStageCode: string;
  lifecycleStageName: string;
  priorityTypeId: number | null;
  priorityCode: string | null;
  sponsorPersonId: string | null;
  sponsorDisplayName: string | null;
  transformationLeadPersonId: string | null;
  transformationLeadDisplayName: string | null;
  requestingDepartmentId: string | null;
  requestingDepartmentName: string | null;
  proposedStartDate: string | null;
  targetEffectiveDate: string | null;
  benefitRealizationDate: string | null;
  sourceSystemTypeId: number;
  sourceRecordKey: string | null;
  currentDraftNarrativeVersionId: string | null;
  currentApprovedNarrativeVersionId: string | null;
  createdAtUtc: string;
  updatedAtUtc: string;
}

export interface SaveTransformationInitiativeRequest {
  initiativeName: string;
  summary?: string | null;
  priorityTypeId?: number | null;
  sponsorPersonId?: string | null;
  transformationLeadPersonId?: string | null;
  requestingDepartmentId?: string | null;
  proposedStartDate?: string | null;
  targetEffectiveDate?: string | null;
  benefitRealizationDate?: string | null;
  sourceSystemTypeId?: number | null;
  sourceRecordKey?: string | null;
}

export async function getTransformationInitiatives(tenantId: string): Promise<TransformationInitiativeDto[]> {
  const { data } = await apiClient.get<TransformationInitiativeDto[]>(
    `/tenants/${tenantId}/enterprise-evolution/initiatives`,
  );
  return data;
}

export async function getTransformationInitiativeById(initiativeId: string): Promise<TransformationInitiativeDto> {
  const { data } = await apiClient.get<TransformationInitiativeDto>(
    `/enterprise-evolution/initiatives/${initiativeId}`,
  );
  return data;
}

export async function createTransformationInitiative(
  tenantId: string,
  body: SaveTransformationInitiativeRequest,
): Promise<TransformationInitiativeDto> {
  const { data } = await apiClient.post<TransformationInitiativeDto>(
    `/tenants/${tenantId}/enterprise-evolution/initiatives`,
    body,
  );
  return data;
}

export async function updateTransformationInitiative(
  initiativeId: string,
  body: SaveTransformationInitiativeRequest,
): Promise<TransformationInitiativeDto> {
  const { data } = await apiClient.put<TransformationInitiativeDto>(
    `/enterprise-evolution/initiatives/${initiativeId}`,
    body,
  );
  return data;
}

export async function deleteTransformationInitiative(initiativeId: string): Promise<void> {
  await apiClient.delete(`/enterprise-evolution/initiatives/${initiativeId}`);
}
