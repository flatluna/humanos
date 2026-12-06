import { apiClient } from '@/api/index';

// ── Types (mirrors backend EnterpriseEvolution/Technology models + Functions) ──

export type TechnologyCategory =
  | 'ERP'
  | 'CRM'
  | 'HRIS'
  | 'Communication'
  | 'Finance'
  | 'Productivity'
  | 'CustomInHouse'
  | 'Infrastructure'
  | 'Other';

export type TechnologyCriticality = 'Low' | 'Medium' | 'High' | 'Critical';

export type TechnologyStatus = 'Active' | 'Deprecated' | 'PlannedReplacement' | 'UnderEvaluation';

export type TechnologyModuleAdoptionStatus = 'LicensedNotUsed' | 'InUse' | 'Planned';

export interface TechnologyApplicationSummaryDto {
  technologyApplicationId: string;
  tenantId: string;
  name: string;
  category: TechnologyCategory | string;
  vendor: string | null;
  isInternal: boolean;
  ownerPersonId: string | null;
  criticality: TechnologyCriticality;
  isSystemOfRecord: boolean;
  status: TechnologyStatus;
  lastReviewedDate: string | null;
  moduleCount: number;
  /** Registered modules of this application (id + name only) — lets callers
   * (e.g. the Scope & Behavior wizard step) narrow a scope item to a specific
   * module instead of the whole application. */
  modules: Array<{ technologyApplicationModuleId: string; name: string }>;
  updatedAt: string;
}

export interface TechnologyApplicationModuleDto {
  technologyApplicationModuleId: string;
  technologyApplicationId: string;
  name: string;
  description: string | null;
  ownerPersonId: string | null;
  criticality: TechnologyCriticality;
  status: TechnologyStatus;
  adoptionStatus: TechnologyModuleAdoptionStatus;
  createdAt: string;
  createdByPersonId: string | null;
  updatedAt: string;
  departmentIds: string[];
  jobRoleIds: string[];
  processDocumentIds: string[];
  skillIds: string[];
}

export interface TechnologyApplicationDetailDto {
  technologyApplicationId: string;
  tenantId: string;
  name: string;
  category: TechnologyCategory | string;
  vendor: string | null;
  isInternal: boolean;
  description: string | null;
  ownerPersonId: string | null;
  criticality: TechnologyCriticality;
  isSystemOfRecord: boolean;
  status: TechnologyStatus;
  integrationNotes: string | null;
  replacementPlanNotes: string | null;
  lastReviewedDate: string | null;
  createdAt: string;
  createdByPersonId: string | null;
  updatedAt: string;
  rowVersion: string;
  modules: Array<{
    technologyApplicationModuleId: string;
    name: string;
    description: string | null;
    ownerPersonId: string | null;
    criticality: TechnologyCriticality;
    status: TechnologyStatus;
    adoptionStatus: TechnologyModuleAdoptionStatus;
    updatedAt: string;
    departmentIds: string[];
    jobRoleIds: string[];
    processDocumentIds: string[];
    skillIds: string[];
  }>;
  departmentIds: string[];
  jobRoleIds: string[];
  processDocumentIds: string[];
  skillIds: string[];
}

export interface SaveTechnologyApplicationRequest {
  tenantId?: string;
  name: string;
  category: TechnologyCategory | string;
  vendor?: string | null;
  isInternal?: boolean;
  description?: string | null;
  ownerPersonId?: string | null;
  criticality?: TechnologyCriticality;
  isSystemOfRecord?: boolean;
  status?: TechnologyStatus;
  integrationNotes?: string | null;
  replacementPlanNotes?: string | null;
  lastReviewedDate?: string | null;
  createdByPersonId?: string | null;
  departmentIds?: string[];
  jobRoleIds?: string[];
  processDocumentIds?: string[];
  skillIds?: string[];
  rowVersion?: string;
}

export interface SaveTechnologyApplicationModuleRequest {
  name: string;
  description?: string | null;
  ownerPersonId?: string | null;
  criticality?: TechnologyCriticality;
  status?: TechnologyStatus;
  adoptionStatus?: TechnologyModuleAdoptionStatus;
  createdByPersonId?: string | null;
  departmentIds?: string[];
  jobRoleIds?: string[];
  processDocumentIds?: string[];
  skillIds?: string[];
}

export interface TechnologyCatalogTemplateModuleDto {
  name: string;
  description: string | null;
}

export interface TechnologyCatalogTemplateDto {
  technologyCatalogTemplateId: string;
  name: string;
  category: TechnologyCategory | string;
  vendor: string | null;
  industry: string | null;
  description: string | null;
  isVerified: boolean;
  modules: TechnologyCatalogTemplateModuleDto[];
}

export async function getTechnologyCatalogTemplates(search?: string): Promise<TechnologyCatalogTemplateDto[]> {
  const { data } = await apiClient.get<{ templates: TechnologyCatalogTemplateDto[] }>(
    '/enterprise-evolution/technology/catalog',
    { params: search ? { search } : undefined },
  );
  return data.templates;
}

export async function getTechnologyApplications(
  tenantId: string,
  filters?: { category?: string; status?: string },
): Promise<TechnologyApplicationSummaryDto[]> {
  const { data } = await apiClient.get<{ applications: TechnologyApplicationSummaryDto[] }>(
    '/enterprise-evolution/technology/applications',
    { params: { tenantId, ...filters } },
  );
  return data.applications;
}

export async function getTechnologyApplicationById(applicationId: string): Promise<TechnologyApplicationDetailDto> {
  const { data } = await apiClient.get<TechnologyApplicationDetailDto>(
    `/enterprise-evolution/technology/applications/${applicationId}`,
  );
  return data;
}

export async function createTechnologyApplication(
  body: SaveTechnologyApplicationRequest,
): Promise<TechnologyApplicationDetailDto> {
  const { data } = await apiClient.post<TechnologyApplicationDetailDto>(
    '/enterprise-evolution/technology/applications',
    body,
  );
  return data;
}

export async function updateTechnologyApplication(
  applicationId: string,
  body: SaveTechnologyApplicationRequest,
): Promise<TechnologyApplicationDetailDto> {
  const { data } = await apiClient.put<TechnologyApplicationDetailDto>(
    `/enterprise-evolution/technology/applications/${applicationId}`,
    body,
  );
  return data;
}

export async function deleteTechnologyApplication(applicationId: string): Promise<void> {
  await apiClient.delete(`/enterprise-evolution/technology/applications/${applicationId}`);
}

export async function createTechnologyApplicationModule(
  applicationId: string,
  body: SaveTechnologyApplicationModuleRequest,
): Promise<TechnologyApplicationModuleDto> {
  const { data } = await apiClient.post<TechnologyApplicationModuleDto>(
    `/enterprise-evolution/technology/applications/${applicationId}/modules`,
    body,
  );
  return data;
}

export async function updateTechnologyApplicationModule(
  applicationId: string,
  moduleId: string,
  body: SaveTechnologyApplicationModuleRequest,
): Promise<TechnologyApplicationModuleDto> {
  const { data } = await apiClient.put<TechnologyApplicationModuleDto>(
    `/enterprise-evolution/technology/applications/${applicationId}/modules/${moduleId}`,
    body,
  );
  return data;
}

export async function deleteTechnologyApplicationModule(applicationId: string, moduleId: string): Promise<void> {
  await apiClient.delete(`/enterprise-evolution/technology/applications/${applicationId}/modules/${moduleId}`);
}
