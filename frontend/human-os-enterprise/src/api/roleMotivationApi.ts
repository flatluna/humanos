import { apiClient } from '@/api/index';

export interface RoleMotivationContextDto {
  initiativeName: string;
  roleName: string;
  changeSummary: string;
  unchangedSummary: string;
  expectedWorkChanges: string[];
  applicableResources: string[];
  practiceContext: string;
  successContext: string;
}

export interface RoleMotivationQuestionDto {
  factorCode: string;
  prompt: string;
  options: string[];
  clarityGate: boolean;
  lowScoreCommentPrompt: string;
  highScoreCommentPrompt: string;
  actionOwner: string;
}

export interface RoleMotivationAnswerDto {
  factorCode: string;
  score: number;
  comment: string | null;
}

export interface RoleMotivationResultDto {
  clarityScore: number | null;
  meaningfulnessScore: number | null;
  willingnessScore: number | null;
  motivationScore: number | null;
  factorScores: Record<string, number>;
  actions: Array<{ factorCode: string; ownerType: string; summary: string }>;
  deferredFactors: string[];
}

export interface RoleMotivationResultSummaryDto {
  responseId: string;
  questionnaireId: string;
  communicationAssignmentId: string;
  personId: string;
  personName: string;
  roleName: string;
  managerId: string | null;
  managerName: string | null;
  status: 'InProgress' | 'ClarityRequired' | 'Completed';
  questions: RoleMotivationQuestionDto[];
  answers: RoleMotivationAnswerDto[];
  result: RoleMotivationResultDto | null;
  startedAtUtc: string;
  completedAtUtc: string | null;
}

export interface RoleMotivationQuestionnaireDto {
  questionnaireId: string;
  initiativeId: string;
  roleCardId: string;
  roleName: string;
  roleCardVersion: number;
  templateVersion: number;
  status: 'Draft' | 'Approved' | 'Retired';
  languageCode: string;
  context: RoleMotivationContextDto;
  questions: RoleMotivationQuestionDto[];
  generatedAtUtc: string;
  approvedAtUtc: string | null;
  approvedByName: string | null;
  approvalNotes: string | null;
}

export async function listMotivationQuestionnaires(initiativeId: string) {
  const { data } = await apiClient.get<RoleMotivationQuestionnaireDto[]>(
    `/enterprise-evolution/initiatives/${initiativeId}/motivation-questionnaires`,
  );
  return data;
}

export async function listMotivationResults(initiativeId: string) {
  const { data } = await apiClient.get<RoleMotivationResultSummaryDto[]>(
    `/enterprise-evolution/initiatives/${initiativeId}/motivation-results`,
  );
  return data;
}

export async function generateMotivationQuestionnaire(roleCardId: string, language: string) {
  try {
    const { data } = await apiClient.post<RoleMotivationQuestionnaireDto>(
      `/enterprise-evolution/role-cards/${roleCardId}/motivation-questionnaire`,
      undefined,
      { params: { language } },
    );
    return data;
  } catch (error) {
    const message = (error as { response?: { data?: { message?: string } } }).response?.data?.message;
    throw new Error(message || 'Could not generate the Motivation questionnaire.');
  }
}

export async function approveMotivationQuestionnaire(questionnaireId: string, notes?: string) {
  try {
    const { data } = await apiClient.post<RoleMotivationQuestionnaireDto>(
      `/enterprise-evolution/motivation-questionnaires/${questionnaireId}/approve`,
      { notes },
    );
    return data;
  } catch (error) {
    const message = (error as { response?: { data?: { message?: string } } }).response?.data?.message;
    throw new Error(message || 'Could not approve the Motivation questionnaire.');
  }

}

export async function updateMotivationQuestionnaire(
  questionnaireId: string,
  questions: RoleMotivationQuestionDto[],
) {
  try {
    const { data } = await apiClient.put<RoleMotivationQuestionnaireDto>(
      `/enterprise-evolution/motivation-questionnaires/${questionnaireId}`,
      { questions },
    );
    return data;
  } catch (error) {
    const message = (error as { response?: { data?: { message?: string } } }).response?.data?.message;
    throw new Error(message || 'Could not update the Motivation questionnaire.');
  }
}
