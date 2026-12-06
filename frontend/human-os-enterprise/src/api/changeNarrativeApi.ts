import { apiClient } from '@/api/index';

export interface ChangeNarrativeVersionDto {
  changeNarrativeVersionId: string;
  tenantId: string;
  initiativeId: string;
  versionNumber: number;
  statusTypeId: number;
  statusCode: string;
  statusName: string;
  changeStatement: string;
  notChangingStatement: string | null;
  whyNow: string;
  problemOpportunity: string;
  audienceMessage: string | null;
  assumptionsJson: string | null;
  constraintsJson: string | null;
  openQuestionsJson: string | null;
  informationConfidenceTypeId: number;
  informationConfidenceCode: string;
  createdAtUtc: string;
  updatedAtUtc: string;
}

export interface SaveChangeNarrativeVersionRequest {
  changeStatement: string;
  notChangingStatement?: string | null;
  whyNow: string;
  problemOpportunity: string;
  audienceMessage?: string | null;
  assumptionsJson?: string | null;
  constraintsJson?: string | null;
  openQuestionsJson?: string | null;
  informationConfidenceTypeId?: number | null;
}

export interface NarrativeArchitectProposalDto {
  changeStatement: string;
  notChangingStatement: string;
  whyNow: string;
  problemOpportunity: string;
  audienceMessage: string;
  assumptions: string[];
  constraints: string[];
  openQuestions: string[];
}

export interface OrchestratorAssistResultDto<TProposal = NarrativeArchitectProposalDto> {
  agentName: string;
  proposal: TProposal;
  tokenUsage: unknown;
}

export async function getChangeNarrativeDraft(initiativeId: string): Promise<ChangeNarrativeVersionDto | null> {
  try {
    const { data } = await apiClient.get<ChangeNarrativeVersionDto>(
      `/enterprise-evolution/initiatives/${initiativeId}/narrative-draft`,
    );
    return data;
  } catch (err: any) {
    if (err?.response?.status === 404) return null;
    throw err;
  }
}

export async function saveChangeNarrativeDraft(
  initiativeId: string,
  body: SaveChangeNarrativeVersionRequest,
): Promise<ChangeNarrativeVersionDto> {
  const { data } = await apiClient.put<ChangeNarrativeVersionDto>(
    `/enterprise-evolution/initiatives/${initiativeId}/narrative-draft`,
    body,
  );
  return data;
}

export async function assistWithOrchestrator<TProposal = NarrativeArchitectProposalDto>(
  initiativeId: string,
  step: string,
  language = 'es',
): Promise<OrchestratorAssistResultDto<TProposal>> {
  const { data } = await apiClient.post<OrchestratorAssistResultDto<TProposal>>(
    `/enterprise-evolution/initiatives/${initiativeId}/orchestrator/assist`,
    { step, language },
  );
  return data;
}

export interface NarrativeFieldSnapshotDto {
  label: string;
  text: string;
}

export interface ImprovedNarrativeFieldDto {
  improvedText: string;
}

/** Improves ONE narrative field in place (the user's current, possibly unsaved,
 * text) instead of regenerating the whole narrative — used by the small
 * "Improve" button next to each Story sub-tab. `otherFields` carries the rest of
 * the narrative already written by the user (label + text) so the agent keeps
 * the improved field consistent with the rest of the story. */
export async function improveNarrativeField(
  initiativeId: string,
  fieldLabel: string,
  currentText: string,
  language = 'es',
  otherFields: NarrativeFieldSnapshotDto[] = [],
): Promise<OrchestratorAssistResultDto<ImprovedNarrativeFieldDto>> {
  const { data } = await apiClient.post<OrchestratorAssistResultDto<ImprovedNarrativeFieldDto>>(
    `/enterprise-evolution/initiatives/${initiativeId}/orchestrator/assist`,
    { step: 'narrative-field', language, fieldLabel, currentText, otherFields },
  );
  return data;
}
