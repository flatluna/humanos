import { apiClient } from '@/api/index';

export type RoleCommunicationStatus =
  | 'NotPrepared' | 'ReadyToSend' | 'Sent' | 'Opened' | 'Acknowledged'
  | 'ManagerFollowUpRequired' | 'FailedDelivery' | 'Superseded' | 'Cancelled';

export interface RoleCommunicationSnapshotDto {
  title: string;
  initiativeName: string;
  initiativeNumber: string;
  roleName: string;
  sourceType: string | null;
  sourceName: string | null;
  sourceId: string | null;
  milestoneName: string | null;
  studioDocumentId: string | null;
  courseVersion: string | null;
  courseLastUpdatedBy: string | null;
  courseLastUpdatedAtUtc: string | null;
  capabilityChangeTitle: string | null;
  scopeSummary: string | null;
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
}

export interface CommunicationClarificationDto {
  requestId: string;
  personId: string;
  personName: string;
  managerId: string | null;
  managerName: string | null;
  optionalQuestion: string | null;
  status: string;
  createdAtUtc: string;
  completedAtUtc: string | null;
}

export interface RoleCommunicationAssignmentDto {
  communicationAssignmentId: string;
  initiativeId: string;
  personId: string;
  personName: string;
  roleId: string;
  roleName: string;
  roleCardId: string;
  roleCardVersion: number;
  managerId: string | null;
  managerName: string | null;
  status: RoleCommunicationStatus;
  deliveryChannel: string;
  preparedAtUtc: string;
  sentAtUtc: string | null;
  openedAtUtc: string | null;
  acknowledgedAtUtc: string | null;
  communicationVersion: number;
  motivationEligible: boolean;
  motivationQuestionnaireId: string | null;
  languageCode: string | null;
  content: RoleCommunicationSnapshotDto;
  managerMessage: string | null;
  openClarification: CommunicationClarificationDto | null;
  events: Array<{ eventId: string; eventType: string; eventAtUtc: string; actorName: string | null; metadata: string | null }>;
}

export interface RoleCommunicationWorkspaceDto {
  initiativeId: string;
  initiativeName: string;
  initiativeNumber: string;
  initiativeStatus: string;
  totalAffectedPeople: number;
  notPrepared: number;
  readyToSend: number;
  sent: number;
  opened: number;
  acknowledged: number;
  managerFollowUpRequired: number;
  failedDelivery: number;
  assignments: RoleCommunicationAssignmentDto[];
}

export async function getRoleCommunicationWorkspace(initiativeId: string) {
  const { data } = await apiClient.get<RoleCommunicationWorkspaceDto>(
    `/enterprise-evolution/initiatives/${initiativeId}/communications`,
  );
  return data;
}

export async function prepareRoleCommunications(initiativeId: string) {
  try {
    const { data } = await apiClient.post<{ createdCount: number; supersededCount: number; workspace: RoleCommunicationWorkspaceDto }>(
      `/enterprise-evolution/initiatives/${initiativeId}/communications/prepare`,
    );
    return data;
  } catch (error) {
    const message = (error as { response?: { data?: { message?: string } } }).response?.data?.message;
    throw new Error(message || 'Could not prepare role communications.');
  }
}

export async function sendRoleCommunication(assignmentId: string) {
  const { data } = await apiClient.post<RoleCommunicationAssignmentDto>(
    `/enterprise-evolution/communications/${assignmentId}/send`,
  );
  return data;
}

export async function cancelRoleCommunication(assignmentId: string, reason: string) {
  const { data } = await apiClient.post<RoleCommunicationAssignmentDto>(
    `/enterprise-evolution/communications/${assignmentId}/cancel`,
    { reason },
  );
  return data;
}

export async function completeCommunicationClarification(requestId: string) {
  const { data } = await apiClient.post<CommunicationClarificationDto>(
    `/enterprise-evolution/communication-clarifications/${requestId}/complete`,
  );
  return data;
}

export async function updateRoleCommunicationManagerMessage(assignmentId: string, managerMessage: string) {
  const { data } = await apiClient.put<RoleCommunicationAssignmentDto>(
    `/enterprise-evolution/communications/${assignmentId}/manager-message`,
    { managerMessage },
  );
  return data;
}
