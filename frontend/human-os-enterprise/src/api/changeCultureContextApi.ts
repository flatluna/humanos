import { apiClient } from '@/api/index';

export type ChangeCultureContextInfluence = 'Enabler' | 'Friction' | 'Both';

export interface ChangeCultureContextDto {
  changeCultureContextId: string;
  tenantId: string;
  narrativeVersionId: string;
  culturePrincipleId: string;
  principleCode: string;
  principleNameEn: string;
  principleNameEs: string | null;
  principleStatus: string;
  influence: ChangeCultureContextInfluence;
  changeImpactSummary: string;
  createdAtUtc: string;
  updatedAtUtc: string;
}

export interface SaveChangeCultureContextRequest {
  culturePrincipleId?: string | null;
  influence: ChangeCultureContextInfluence;
  changeImpactSummary: string;
}

export interface CultureAgentSuggestionDto {
  culturePrincipleId: string;
  principleCode: string;
  principleNameEn: string;
  principleNameEs: string | null;
  whyItMatters: string;
  suggestedInfluence: ChangeCultureContextInfluence;
  suggestedChangeImpactSummary: string;
}

export async function listChangeCultureContexts(initiativeId: string): Promise<ChangeCultureContextDto[]> {
  const { data } = await apiClient.get<ChangeCultureContextDto[]>(
    `/enterprise-evolution/initiatives/${initiativeId}/culture-context`,
  );
  return data;
}

export async function createChangeCultureContext(
  initiativeId: string,
  body: SaveChangeCultureContextRequest,
): Promise<ChangeCultureContextDto> {
  const { data } = await apiClient.post<ChangeCultureContextDto>(
    `/enterprise-evolution/initiatives/${initiativeId}/culture-context`,
    body,
  );
  return data;
}

export async function updateChangeCultureContext(
  changeCultureContextId: string,
  body: SaveChangeCultureContextRequest,
): Promise<ChangeCultureContextDto> {
  const { data } = await apiClient.put<ChangeCultureContextDto>(
    `/enterprise-evolution/culture-context/${changeCultureContextId}`,
    body,
  );
  return data;
}

export async function deleteChangeCultureContext(changeCultureContextId: string): Promise<void> {
  await apiClient.delete(`/enterprise-evolution/culture-context/${changeCultureContextId}`);
}

export async function suggestChangeCultureContexts(
  initiativeId: string,
  language?: string,
): Promise<CultureAgentSuggestionDto[]> {
  const { data } = await apiClient.post<{ suggestions: CultureAgentSuggestionDto[] }>(
    `/enterprise-evolution/initiatives/${initiativeId}/culture-context/suggestions`,
    undefined,
    { params: language ? { language } : undefined },
  );
  return data.suggestions;
}
