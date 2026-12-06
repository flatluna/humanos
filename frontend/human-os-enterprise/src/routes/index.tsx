import { createBrowserRouter } from 'react-router';
import { EnterpriseAppLayout } from '@/layouts/EnterpriseAppLayout';

export const router = createBrowserRouter([
  {
    element: <EnterpriseAppLayout />,
    children: [
      { index: true, lazy: () => import('@/pages/OverviewPage').then((m) => ({ Component: m.OverviewPage })) },
      {
        path: 'enterprise-evolution',
        lazy: () =>
          import('@/pages/enterprise-evolution/EnterpriseEvolutionPage').then((m) => ({
            Component: m.EnterpriseEvolutionPage,
          })),
      },
      {
        path: 'enterprise-evolution/foundations',
        lazy: () =>
          import('@/pages/enterprise-evolution/FoundationsPage').then((m) => ({ Component: m.FoundationsPage })),
      },
      {
        path: 'enterprise-evolution/foundations/business-processes',
        lazy: () =>
          import('@/pages/ProcessLearningWizardPage').then((m) => ({ Component: m.ProcessLearningWizardPage })),
      },
      {
        path: 'enterprise-evolution/foundations/culture-principles',
        lazy: () =>
          import('@/pages/enterprise-evolution/CulturePrinciplesPage').then((m) => ({
            Component: m.CulturePrinciplesPage,
          })),
      },
      {
        path: 'enterprise-evolution/foundations/culture-principles/nuevo',
        lazy: () =>
          import('@/pages/enterprise-evolution/CulturePrincipleDetailPage').then((m) => ({
            Component: m.CulturePrincipleDetailPage,
          })),
      },
      {
        path: 'enterprise-evolution/foundations/culture-principles/:principleId/edit',
        lazy: () =>
          import('@/pages/enterprise-evolution/CulturePrincipleDetailPage').then((m) => ({
            Component: m.CulturePrincipleDetailPage,
          })),
      },
      {
        path: 'enterprise-evolution/foundations/technology-applications',
        lazy: () =>
          import('@/pages/enterprise-evolution/TechnologyApplicationsPage').then((m) => ({
            Component: m.TechnologyApplicationsPage,
          })),
      },
      {
        path: 'enterprise-evolution/foundations/technology-applications/nuevo',
        lazy: () =>
          import('@/pages/enterprise-evolution/TechnologyApplicationDetailPage').then((m) => ({
            Component: m.TechnologyApplicationDetailPage,
          })),
      },
      {
        path: 'enterprise-evolution/foundations/technology-applications/:applicationId/edit',
        lazy: () =>
          import('@/pages/enterprise-evolution/TechnologyApplicationDetailPage').then((m) => ({
            Component: m.TechnologyApplicationDetailPage,
          })),
      },
      {
        path: 'enterprise-evolution/initiatives',
        lazy: () =>
          import('@/pages/enterprise-evolution/EvolutionInitiativesPage').then((m) => ({
            Component: m.EvolutionInitiativesPage,
          })),
      },
      {
        path: 'enterprise-evolution/initiatives/nuevo',
        lazy: () =>
          import('@/pages/enterprise-evolution/InitiativeWizardPage').then((m) => ({
            Component: m.InitiativeWizardPage,
          })),
      },
      {
        path: 'enterprise-evolution/initiatives/:initiativeId',
        lazy: () =>
          import('@/pages/enterprise-evolution/InitiativeJourneyOverviewPage').then((m) => ({
            Component: m.InitiativeJourneyOverviewPage,
          })),
      },
      {
        path: 'enterprise-evolution/initiatives/:initiativeId/culture',
        lazy: () =>
          import('@/pages/enterprise-evolution/InitiativeCultureContextPage').then((m) => ({
            Component: m.InitiativeCultureContextPage,
          })),
      },
      {
        path: 'enterprise-evolution/initiatives/:initiativeId/project-portfolio',
        lazy: () =>
          import('@/pages/enterprise-evolution/ProjectPlanPage').then((m) => ({
            Component: m.ProjectPlanPage,
          })),
      },
      {
        path: 'enterprise-evolution/initiatives/:initiativeId/organization',
        lazy: () =>
          import('@/pages/enterprise-evolution/RoleCardsPage').then((m) => ({
            Component: m.RoleCardsPage,
          })),
      },
      {
        path: 'enterprise-evolution/initiatives/:initiativeId/motivation',
        lazy: () =>
          import('@/pages/enterprise-evolution/MotivationPage').then((m) => ({
            Component: m.MotivationPage,
          })),
      },
      {
        path: 'enterprise-evolution/initiatives/:initiativeId/communication',
        lazy: () =>
          import('@/pages/enterprise-evolution/CommunicationPage').then((m) => ({
            Component: m.CommunicationPage,
          })),
      },
      {
        path: 'enterprise-evolution/initiatives/:initiativeId/change-tracking',
        lazy: () =>
          import('@/pages/enterprise-evolution/ChangeTrackingPage').then((m) => ({
            Component: m.ChangeTrackingPage,
          })),
      },
      {
        path: 'enterprise-evolution/initiatives/:initiativeId/change-tracking/:assignmentId',
        lazy: () =>
          import('@/pages/enterprise-evolution/EmployeeChangeDetailPage').then((m) => ({
            Component: m.EmployeeChangeDetailPage,
          })),
      },
      {
        path: 'enterprise-evolution/initiatives/:initiativeId/capabilities',
        lazy: () =>
          import('@/pages/enterprise-evolution/CapabilityBuildingPage').then((m) => ({
            Component: m.CapabilityBuildingPage,
          })),
      },
      {
        path: 'enterprise-evolution/initiatives/:initiativeId/capabilities/milestones/:milestoneId',
        lazy: () =>
          import('@/pages/enterprise-evolution/ProjectPlanMilestonePage').then((m) => ({
            Component: m.ProjectPlanMilestonePage,
          })),
      },
      {
        path: 'enterprise-evolution/initiatives/:initiativeId/capabilities/milestones/:milestoneId/actions/:actionItemId',
        lazy: () =>
          import('@/pages/enterprise-evolution/ProjectActionItemExecutionPage').then((m) => ({
            Component: m.ProjectActionItemExecutionPage,
          })),
      },
      {
        path: 'enterprise-evolution/initiatives/:initiativeId/wizard',
        lazy: () =>
          import('@/pages/enterprise-evolution/InitiativeWizardPage').then((m) => ({
            Component: m.InitiativeWizardPage,
          })),
      },
      {
        path: 'enterprise-evolution/human-evolution',
        lazy: () =>
          import('@/pages/enterprise-evolution/HumanEvolutionPage').then((m) => ({
            Component: m.HumanEvolutionPage,
          })),
      },
      {
        path: 'organizacion',
        lazy: () => import('@/pages/OrganizationPage').then((m) => ({ Component: m.OrganizationPage })),
      },
      {
        path: 'organizacion/editar',
        lazy: () => import('@/pages/CompanyProfilePage').then((m) => ({ Component: m.CompanyProfilePage })),
      },
      {
        path: 'organizacion/importar',
        lazy: () => import('@/pages/OrgChartImportPage').then((m) => ({ Component: m.OrgChartImportPage })),
      },
      {
        path: 'departamentos',
        lazy: () => import('@/pages/DepartmentsPage').then((m) => ({ Component: m.DepartmentsPage })),
      },
      {
        path: 'departamentos/nuevo',
        lazy: () => import('@/pages/DepartmentDetailPage').then((m) => ({ Component: m.DepartmentDetailPage })),
      },
      {
        path: 'departamentos/:departmentId',
        lazy: () => import('@/pages/DepartmentDetailPage').then((m) => ({ Component: m.DepartmentDetailPage })),
      },
      {
        path: 'objetivos',
        lazy: () => import('@/pages/BusinessGoalsPage').then((m) => ({ Component: m.BusinessGoalsPage })),
      },
      { path: 'personal', lazy: () => import('@/pages/PeoplePage').then((m) => ({ Component: m.PeoplePage })) },
      {
        path: 'personal/:personId',
        lazy: () => import('@/pages/EmployeeDetailPage').then((m) => ({ Component: m.EmployeeDetailPage })),
      },
      {
        path: 'personal/:personId/plan-capacitacion',
        lazy: () =>
          import('@/pages/EmployeeCareerPlanPage').then((m) => ({ Component: m.EmployeeCareerPlanPage })),
      },
      {
        path: 'personal/:personId/intereses',
        lazy: () => import('@/pages/EmployeeAcademicInterestsPage').then((m) => ({ Component: m.EmployeeAcademicInterestsPage })),
      },
      { path: 'roles', lazy: () => import('@/pages/RolesPage').then((m) => ({ Component: m.RolesPage })) },
      {
        path: 'roles/nuevo',
        lazy: () => import('@/pages/RoleDetailPage').then((m) => ({ Component: m.RoleDetailPage })),
      },
      {
        path: 'roles/:jobRoleId',
        lazy: () => import('@/pages/RoleDetailPage').then((m) => ({ Component: m.RoleDetailPage })),
      },
      { path: 'skills', lazy: () => import('@/pages/SkillsPage').then((m) => ({ Component: m.SkillsPage })) },
      {
        path: 'proceso-aprendizaje',
        lazy: () =>
          import('@/pages/ProcessLearningWizardPage').then((m) => ({ Component: m.ProcessLearningWizardPage })),
      },
      {
        path: 'programar-cursos',
        lazy: () => import('@/pages/LearningProgramsPage').then((m) => ({ Component: m.LearningProgramsPage })),
      },
      {
        path: 'procesos',
        lazy: () =>
          import('@/pages/ProcessLearningWizardPage').then((m) => ({ Component: m.ProcessLearningWizardPage })),
      },
      {
        path: 'process-documents',
        lazy: () =>
          import('@/pages/ProcessLearningWizardPage').then((m) => ({ Component: m.ProcessLearningWizardPage })),
      },
      {
        path: 'skills/nuevo',
        lazy: () => import('@/pages/SkillDetailPage').then((m) => ({ Component: m.SkillDetailPage })),
      },
      {
        path: 'skills/:skillId/edit',
        lazy: () => import('@/pages/SkillDetailPage').then((m) => ({ Component: m.SkillDetailPage })),
      },
      {
        path: 'skills/edit/:skillId',
        lazy: () => import('@/pages/SkillDetailPage').then((m) => ({ Component: m.SkillDetailPage })),
      },
      {
        path: 'skills/job-skills',
        lazy: () => import('@/pages/SkillsPage').then((m) => ({ Component: m.SkillsPage })),
      },
      {
        path: 'skills/soft-skills',
        lazy: () => import('@/pages/SkillsPage').then((m) => ({ Component: m.SkillsPage })),
      },
      {
        path: 'skills/department-processes',
        lazy: () => import('@/pages/SkillsPage').then((m) => ({ Component: m.SkillsPage })),
      },
      {
        path: 'skills/hr-processes',
        lazy: () => import('@/pages/SkillsPage').then((m) => ({ Component: m.SkillsPage })),
      },
      {
        path: 'skills/policies',
        lazy: () => import('@/pages/SkillsPage').then((m) => ({ Component: m.SkillsPage })),
      },
      {
        path: 'responsibilities',
        lazy: () => import('@/pages/ResponsibilitiesPage').then((m) => ({ Component: m.ResponsibilitiesPage })),
      },
      {
        path: 'responsibilities/nuevo',
        lazy: () =>
          import('@/pages/ResponsibilityDetailPage').then((m) => ({ Component: m.ResponsibilityDetailPage })),
      },
      {
        path: 'responsibilities/:responsibilityId/edit',
        lazy: () =>
          import('@/pages/ResponsibilityDetailPage').then((m) => ({ Component: m.ResponsibilityDetailPage })),
      },
      {
        path: 'certifications',
        lazy: () => import('@/pages/CertificationsPage').then((m) => ({ Component: m.CertificationsPage })),
      },
      {
        path: 'certifications/nuevo',
        lazy: () =>
          import('@/pages/CertificationDetailPage').then((m) => ({ Component: m.CertificationDetailPage })),
      },
      {
        path: 'certifications/:certificationId/edit',
        lazy: () =>
          import('@/pages/CertificationDetailPage').then((m) => ({ Component: m.CertificationDetailPage })),
      },
      { path: 'roadmaps', lazy: () => import('@/pages/RoadmapsPage').then((m) => ({ Component: m.RoadmapsPage })) },
      { path: 'reportes', lazy: () => import('@/pages/ReportsPage').then((m) => ({ Component: m.ReportsPage })) },
      {
        path: 'perfil',
        lazy: () =>
          import('@/pages/ProfileRedirectPage').then((m) => ({ Component: m.ProfileRedirectPage })),
      },
      {
        path: 'profile',
        lazy: () =>
          import('@/pages/ProfileRedirectPage').then((m) => ({ Component: m.ProfileRedirectPage })),
      },
    ],
  },
]);
