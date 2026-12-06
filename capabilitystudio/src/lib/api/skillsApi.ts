import { apiGet, apiPostFile } from './httpClient';

/**
 * Read-only client for the tenant's reusable Skill catalog (2026-08-01
 * "cierra el ciclo" feature) — GET /tenants/{tenantId}/skills is
 * Anonymous (see backend's GetSkillsFunction) and shared across all
 * Human OS frontends, so Capability Studio can call it directly against
 * the same backend (localhost:7071/api) without needing its own auth/
 * tenant context. Powers the "target skill" combobox in
 * NewCapabilityPage.tsx: once HR picks a career category (e.g. "Soft
 * Skills"), this lists every reusable skill/process HR has already
 * authored for that category — across ALL job roles, not just one —
 * so HR can pick exactly which one this new course covers.
 *
 * Response fields mirror backend Contracts/OrgStructure/SkillResponse.cs,
 * but PascalCase — see httpClient.ts's own doc comment: every response
 * body is recursively converted from the backend's camelCase to
 * PascalCase before reaching consumers in this app.
 */
export interface SkillJobRoleLinkDto {
  JobRoleId: string;
  JobRoleTitle: string;
  DepartmentName: string;
}

export interface SkillDto {
  SkillId: string;
  TenantId: string;
  Category: string;
  Name: string;
  Description: string | null;
  IsActive: boolean;
  JobRoles: SkillJobRoleLinkDto[];
  CreatedDate: string;
  UpdatedDate: string;
  /** Set only for process-generated Capabilities (HumanOS Enterprise "Save as Capability") —
   * the ProcessDocument this Skill was derived from. When present, Capability Studio should
   * reuse that process's already-extracted chapter/step index (source_content/source_pages)
   * instead of re-running its own AI outline-detection on the raw PDF. */
  SourceProcessDocumentId?: string | null;
  /** The department that authored the source process (e.g. "Finanzas") — only set
   * alongside SourceProcessDocumentId. */
  SourceProcessDepartmentName?: string | null;
}

/// Lightweight projection — SkillId/Name/JobRoleCount only — for the
/// target-skill picker below, which just needs to render "{Name} ({N})"
/// and doesn't manage the catalog (2026-08-03: the full SkillDto payload,
/// with every linked Job Role's title/department plus Description/
/// timestamps, was overkill for a combobox). See backend's
/// GetSkillsFunction/SkillSummaryResponse.
export interface SkillSummaryDto {
  SkillId: string;
  Name: string;
  JobRoleCount: number;
}

export function getSkills(tenantId: string, category?: string): Promise<SkillDto[]> {
  const query = category ? `?category=${encodeURIComponent(category)}` : '';
  return apiGet<SkillDto[]>(`/tenants/${tenantId}/skills${query}`);
}

export function getSkillsSummary(tenantId: string, category?: string): Promise<SkillSummaryDto[]> {
  const params = new URLSearchParams({ summary: 'true' });
  if (category) params.set('category', category);
  return apiGet<SkillSummaryDto[]>(`/tenants/${tenantId}/skills?${params.toString()}`);
}

/** (2026-11-26) Replaces the reference PDF stored in the Data Lake for a
 * Capability/Skill — see backend's UploadSkillDocumentFunction. The
 * backend itself deletes whatever document previously occupied this
 * skill's storage path once the new one is safely uploaded, so this
 * never leaves an orphaned old file behind. Returns the updated SkillDto
 * (with the new DocumentStoragePath/DocumentFileName). */
export function replaceSkillDocument(skillId: string, file: File): Promise<SkillDto> {
  return apiPostFile<SkillDto>(`/skills/${skillId}/document?fileName=${encodeURIComponent(file.name)}`, file);
}
