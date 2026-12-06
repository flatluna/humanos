import { apiClient } from '@/api';

export type RoleCommunicationStatus =
  | 'ReadyToSend' | 'Sent' | 'Opened' | 'Acknowledged' | 'ManagerFollowUpRequired' | 'FailedDelivery' | 'Superseded' | 'Cancelled';

export interface MyRoleCommunication {
  communicationAssignmentId: string;
  roleCardId: string;
  roleCardVersion: number;
  roleName: string;
  sourceType: string | null;
  sourceName: string | null;
  milestoneName: string | null;
  scopeSummary: string | null;
  status: RoleCommunicationStatus;
  sentAtUtc: string | null;
  openedAtUtc: string | null;
  acknowledgedAtUtc: string | null;
  communicationVersion: number;
  motivationEligible: boolean;
  motivationQuestionnaireId: string | null;
  languageCode: string | null;
  content: {
    title: string;
    initiativeName: string;
    initiativeNumber: string;
    roleName: string;
    sourceType: string | null;
    sourceName: string | null;
    milestoneName: string | null;
    whatIsChanging: string;
    whatIsNotChanging: string | null;
    newEngramCount: number;
    modifiedEngramCount: number;
    lessonsImpacted: number;
    newEngramTitles: string[];
    modifiedEngramTitles: string[];
    publishedCourseUrl: string | null;
    managerName: string | null;
    effectiveTiming: string | null;
  };
  managerMessage: string | null;
  openClarification: { requestId: string; optionalQuestion: string | null; status: string } | null;
}

export async function getMyRoleCommunications() {
  const { data } = await apiClient.get<MyRoleCommunication[]>('/me/role-communications');
  return data;
}

export async function openRoleCommunication(id: string) {
  const { data } = await apiClient.post<MyRoleCommunication>(`/me/role-communications/${id}/open`);
  return data;
}

export async function acknowledgeRoleCommunication(id: string) {
  const { data } = await apiClient.post<MyRoleCommunication>(`/me/role-communications/${id}/acknowledge`, {
    deviceOrSessionInfo: navigator.userAgent,
  });
  return data;
}

export async function requestCommunicationClarification(id: string, question?: string) {
  const { data } = await apiClient.post(`/me/role-communications/${id}/clarification`, {
    optionalQuestion: question?.trim() || null,
  });
  return data;
}
